// unity/Port/Assets/Port/Runtime/PortBattleHost.cs
//
// 运行时战斗宿主：装载数据 → 建棋盘 → 建 Battle → 每帧按 30Hz 推进模拟 → 同步单位标记。
// 默认直接开战（只读观战）；prepMode 打开时先停在准备阶段，玩家把干员逐个放到合法地块（`Placement.TileAllows`），
// 按 Enter 才真正开战——这是客户端准备阶段的本地简化层（原工程这一段在 match/room 里，模拟器只收最终摆放）。
using System;
using System.Collections.Generic;
using System.IO;
using Spine.Unity;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public sealed class PortBattleHost : MonoBehaviour
    {
        public float speed = 1f;
        public bool autoRun = true;
        public bool paused;
        /// <summary>要装载的版本数据目录（`StreamingAssets/stronghold-data/versions/&lt;slug&gt;`）；留空 = 默认版本。</summary>
        public string dataVersion = "";

        /// <summary>
        /// 可选：外部 BattleSpec（JSON 文本）。留空时依次尝试 StreamingAssets/stronghold-data/spec.json，
        /// 再回落到 `PortDemoSpec.BuildWaves`（同一条 `Spec.BuildBattleSpec` 通道）。
        /// </summary>
        [TextArea(4, 20)] public string specJson;

        public Battle Battle { get; private set; }
        /// <summary>这一场所用的 BattleSpec（`Spec.BuildBattleSpec` / 外部 JSON 解析后的对象）。</summary>
        public Dictionary<string, object> CurrentSpec { get; private set; }
        /// <summary>spec 的来源：`inline` / `file` / `demo`（HUD 与冒烟断言用）。</summary>
        public string SpecSource { get; private set; }
        /// <summary>结束后的结算（`Battle.Result()`）；未结束为 null。</summary>
        public Dictionary<string, object> Result { get; private set; }
        /// <summary>结束后的 `Spec.ResultDigest(Result)`；未结束为 null。</summary>
        public Dictionary<string, object> ResultDigest { get; private set; }
        /// <summary>结算摘要串里的 hash（与 Node 对拍用；未结束为空串）。</summary>
        public string ResultHash => ResultDigest != null ? Convert.ToString(KitShared.Get(ResultDigest, "hash")) ?? "" : "";
        public int TileCount { get; private set; }
        /// <summary>路线点 / 可部署格数量（数据驱动，冒烟断言用）。</summary>
        public int PathTiles { get; private set; }
        public int DeployTiles { get; private set; }
        /// <summary>3D 棋盘上画出的地形块 / 门 / 装置数量（数据驱动的冒烟断言用）。</summary>
        public int TerrainTiles { get; private set; }
        public int GateCount { get; private set; }
        public int DeviceCount { get; private set; }
        /// <summary>棋盘侧面 / 崖面数量（高低差与岛缘）。</summary>
        public int WallFaces { get; private set; }
        /// <summary>是否铺上了棋盘底图（`local/map` 的 TX_autochessi_BG；没有资源树时为 false）。</summary>
        public bool GroundDrawn { get; private set; }

        /// <summary>主题天空球（`bgMesh`）的顶点数 / 主题自发光层（`atlas.e`）的顶点数（冒烟断言用）。</summary>
        public int BackdropVerts { get; private set; }
        public int EmissiveVerts { get; private set; }
        /// <summary>岛缘渐隐四边形（主题 `atlas.fade`）的顶点数；没有主题蒙版为 0。</summary>
        public int FadeVerts { get; private set; }
        /// <summary>主题飘雪的雪花片数（themes.js `snow`；没有飘雪为 0）。</summary>
        public int SnowFlakes { get; private set; }
        /// <summary>官方场景这次按哪个取景种类建的分区（`boardArea`：prep / normal / unite / boss）。</summary>
        public string SceneKind { get; private set; }
        /// <summary>官方场景真正建出来的具名组（`HIDDEN@n`；冒烟断言用）。</summary>
        public List<string> SceneGroups => _sceneGroups;
        List<string> _sceneGroups = new List<string>();
        Transform _sceneRoot;
        readonly List<Material> _sceneMats = new List<Material>();
        string _stageId;
        PortThemeSnow _snow;
        PortTerrainFlow _terrain;
        PortGatePulse _gatePulse;
        PortBoardFlow _flow;
        PortBoardAnim _anim;
        PortBoardBoxes _boxes;
        /// <summary>是否用官方棋盘网格（`VfxBoardLayout` 的 atlas 贴图桶）而不是顶点色棋盘。</summary>
        public bool OfficialBoard { get; private set; }
        /// <summary>准备阶段 pen 里的敌人预览棋子数。</summary>
        public int PenFigures { get; private set; }
        /// <summary>本次装载的工坊包（已归一化 + 合并）与装载错误。</summary>
        public List<object> WorkshopPacks { get; private set; } = new List<object>();
        public List<object> WorkshopErrors { get; private set; } = new List<object>();
        public List<string> WorkshopIds { get; private set; } = new List<string>();
        /// <summary>这一场使用的合并后数据（官方 + 工坊包）。</summary>
        public Dictionary<string, object> Tables => _tables;
        public PortFx Fx { get; private set; }
        /// <summary>官方特效索引（`local/fx/index.json`；事件接线按它取键）。</summary>
        public PortFxIndex FxIndex { get; private set; }
        /// <summary>官方特效的 Unity 绘制层（每帧由宿主驱动；冒烟断言用）。</summary>
        public PortFxOfficialView OfficialFx { get; private set; }
        /// <summary>这一帧画出的 FxSim 精灵数（冒烟断言用）。</summary>
        public int FxSprites => Fx != null ? Fx.LiveSprites : 0;
        /// <summary>这一帧画出的伤害数字（字体网格）数（冒烟断言用）。</summary>
        public int FxTexts => Fx != null ? Fx.LiveTexts : 0;
        /// <summary>FxSim 里存活的粒子数（表现层冒烟断言用）。</summary>
        public int FxParticles => Fx != null ? Fx.LiveCount : 0;
        /// <summary>累计出现过的投射物标记数（冒烟断言用）。</summary>
        public int ProjectilesSeen { get; private set; }
        /// <summary>单位根节点下 `proj_*` 小点物体的数量（JS 没有这条通道，应为 0；冒烟断言用）。</summary>
        public int ProjectileDotMarkers
        {
            get
            {
                if (_unitRoot == null) return 0;
                int n = 0;
                foreach (Transform c in _unitRoot)
                    if (c != null && c.name.StartsWith("proj_", StringComparison.Ordinal)) n++;
                return n;
            }
        }

        /// <summary>render/interp.js 的快照插值缓冲（20Hz 快照 → 平滑坐标）。</summary>
        public SnapshotBuffer Buffer { get; private set; }
        public bool useInterp = true;
        public int SampleCount => _samples.Count;
        public readonly Dictionary<int, GameObject> Markers = new Dictionary<int, GameObject>();

        /// <summary>3D 战斗里的装置单位视图（units.js DeviceView 的 3D 分支）：单位 id → 盒 / 炮台头 / 碎裂进度。</summary>
        sealed class Device3D
        {
            public PortBoard3D.DeviceBoxHandle box;
            public PortBoard3D.DeviceHeadHandle head;
            public PortBoard3D.DeviceSpec spec;
            public double x, y, ground;
            /// <summary>碎裂剩余秒数（0.45 → 0；> 0 时盒子按 k 收缩）。</summary>
            public double dying;
            /// <summary>已经触发过碎裂（crateBreak 只放一次）。</summary>
            public bool breaking;
            /// <summary>命中抖动剩余秒数 / 瞄准角与目标角 / 开火衰减。</summary>
            public double shake, aim, aimTo, fire;
            /// <summary>碎裂时的淡出材质（`Port/BoardLitFade`，按 `k` 写 `_Color.a`）。</summary>
            public Material fadeMat;
        }
        readonly Dictionary<int, Device3D> _deviceViews = new Dictionary<int, Device3D>();
        /// <summary>建过的 3D 装置单位视图数（冒烟断言用）。</summary>
        public int DeviceUnits { get; private set; }
        /// <summary>装置盒的顶点数合计（冒烟断言用）。</summary>
        public int DeviceBoxVerts { get; private set; }
        /// <summary>开始碎裂的装置数（冒烟断言用）。</summary>
        public int DeviceBreaks { get; private set; }
        /// <summary>画过炮台头的装置数（冒烟断言用）。</summary>
        public int DeviceTurretHeads { get; private set; }
        /// <summary>开战矩形内、由装置单位取代的静态箱子（开战时隐藏；JS `setBattleRect`）。</summary>
        GameObject _battleCrates;
        /// <summary>建过开战矩形内的静态箱子网格（冒烟断言用）。</summary>
        public bool HasBattleCrates => _battleCrates != null;
        /// <summary>矩形内的静态箱子在开战后已隐藏（冒烟断言用）。</summary>
        public bool BattleCratesHidden => _battleCrates != null && !_battleCrates.activeSelf;

        /// <summary>准备阶段 pen 里的敌人预览（每个 figure 是一套敌人骨架的 idle；冒烟断言用）。</summary>
        Transform _penRoot;
        readonly List<Transform> _penFigureRoots = new List<Transform>();
        /// <summary>pen 棋子用骨架画出来的数量 / 退回图标的数量（冒烟断言用）。</summary>
        public int PenSpines { get; private set; }
        public int PenIcons { get; private set; }
        /// <summary>pen 层当前可见（准备阶段为真，战斗为假）。</summary>
        public bool PenVisible => _penRoot != null && _penRoot.gameObject.activeSelf;
        double _lastSyncClock;

        readonly Dictionary<int, Unit> _unitsById = new Dictionary<int, Unit>();
        /// <summary>这一场已经见过的模拟投射物 id（`ProjectilesSeen` 的计数用；只统计、不画）。</summary>
        readonly HashSet<int> _projSeenIds = new HashSet<int>();
        readonly Dictionary<object, UnitSample> _samples = new Dictionary<object, UnitSample>();
        Dictionary<string, object> _tables;
        PortAudio _audio;
        /// <summary>单位 id → 当前形态（`render/units.js` 的 FORMS：掠海漂移体爬行、重生、替身……）。</summary>
        readonly Dictionary<int, string> _form = new Dictionary<int, string>();
        /// <summary>单位 id → 这一场用过的技能槽（敌人 `cast` 事件给的 0 基索引；多技能 Boss 的 Skill_01..04）。</summary>
        readonly Dictionary<int, int> _skillSlot = new Dictionary<int, int>();
        /// <summary>单位 id → 当前形态的 clip set 覆盖（`roles`，叠在 manifest 的 anims 上）。</summary>
        readonly Dictionary<int, Dictionary<string, object>> _formRoles = new Dictionary<int, Dictionary<string, object>>();
        /// <summary>流形（`token_10030_mlyss_wtrman`）当前是否走 combat 循环（`units.js _manifoldCombat`：近战 + 被阻挡）。</summary>
        readonly HashSet<int> _manifoldCombat = new HashSet<int>();
        /// <summary>形态的结束片段该在什么时候播（`end` + fx 的 `dur`），以及播完后落到的下一套 roles。</summary>
        readonly Dictionary<int, double> _formEndAt = new Dictionary<int, double>();
        readonly Dictionary<int, string> _formNextName = new Dictionary<int, string>();
        readonly Dictionary<int, Dictionary<string, object>> _formNextRoles = new Dictionary<int, Dictionary<string, object>>();
        /// <summary>形态切换次数 / 变过形态的单位数（冒烟断言用）。</summary>
        public int FormSwitches { get; private set; }
        public int FormUnits => _form.Count;

        /// <summary>没有骨架数据而退回色块棋子的次数（冒烟断言用）。</summary>
        public int SpineMisses { get; private set; }
        readonly Dictionary<int, double> _ghostHp = new Dictionary<int, double>();
        /// <summary>单位 id → 受击闪光剩余量（`units.js` 的 `flash`，1 → 0，按 6/s 衰减）。</summary>
        readonly Dictionary<int, float> _flash = new Dictionary<int, float>();
        /// <summary>单位 id → Boss 血条抖动的剩余秒数（`units.js` 的 `shake`：掉血 ≥ 0.5 时置 0.25，按帧衰减）。</summary>
        readonly Dictionary<int, float> _hudShake = new Dictionary<int, float>();
        /// <summary>单位 id → 这一帧实际用到的 HUD 横向抖动（像素，`sin(t·90)·shake·10`；冒烟断言用）。</summary>
        readonly Dictionary<int, float> _hudShakePx = new Dictionary<int, float>();
        /// <summary>单位 id → 上一次同步看到的 HP（`units.js` `this.hp`，用来抓 Boss 掉血的那一跳）。</summary>
        readonly Dictionary<int, double> _hpSeen = new Dictionary<int, double>();
        /// <summary>这一帧 HUD 各行要加的横向偏移（本地单位；JS 的 `sx` 像素 × HUD_PX）。</summary>
        float _hudDx;
        /// <summary>Boss HUD 的侧移锚点（本地单位，`units.js` 的 `hudDx` 投影；状态图标行只跟这个、不跟抖动）。</summary>
        float _hudAnchorDx;
        /// <summary>单位 id → 当前 Boss HUD 侧移（冒烟断言用）。</summary>
        readonly Dictionary<int, float> _hudAnchor = new Dictionary<int, float>();
        /// <summary>单位 id → 这一帧算出的模型 tint（冒烟断言用）。</summary>
        readonly Dictionary<int, Color> _tint = new Dictionary<int, Color>();
        /// <summary>单位 id → 骨架淡入进度（`units.js` 的 `swapT`：0 → 1，5/s）。</summary>
        readonly Dictionary<int, float> _swap = new Dictionary<int, float>();

        /// <summary>单位 id → 骨架实例（挂上后取代头像图标）。</summary>
        readonly Dictionary<int, Spine.Unity.SkeletonAnimation> _spines = new Dictionary<int, Spine.Unity.SkeletonAnimation>();
        /// <summary>单位 id → 骨骼读数适配器（官方特效的挂点位置 / 挂点旋转要读它）。</summary>
        readonly Dictionary<int, PortSpineBoneView> _boneViews = new Dictionary<int, PortSpineBoneView>();
        /// <summary>单位 id → 水平绘制符号（−1 左 / +1 右；敌人按速度翻面，干员按 dir）。</summary>
        readonly Dictionary<int, int> _spineFacing = new Dictionary<int, int>();
        /// <summary>单位 id → 当前画的是哪一层骨架（`front` / `back`；干员朝上时换 back，见 render/units.js 的 Front/Back 规则）。</summary>
        readonly Dictionary<int, string> _spineLayer = new Dictionary<int, string>();
        /// <summary>单位 id → 当前播放的基础动作（`idle` / `move` / `stun` / `deploy`；快照动画变了才重播）。</summary>
        readonly Dictionary<int, string> _spineBase = new Dictionary<int, string>();
        /// <summary>正被眩晕的单位（`spine.js` 的 `mode === 'stun'`：眩晕压过技能持姿 / 攻击窗口）。</summary>
        readonly HashSet<int> _spineStunned = new HashSet<int>();
        /// <summary>眩晕里开始、起手还没播的技能（`spine.js` 的 `skillBeginPending`；离开眩晕时补播）。</summary>
        readonly HashSet<int> _skillBeginPending = new HashSet<int>();
        /// <summary>骨架被冻住的单位（`spine.js` 的 `frozen`：没有 stun / Die / idle 片段时 `spine.update(0)`）。</summary>
        readonly HashSet<int> _spineFrozen = new HashSet<int>();
        /// <summary>进入眩晕的次数 / 冻住的骨架数 / 眩晕里挂起的技能起手数（冒烟断言用）。</summary>
        public int StunEnters { get; private set; }
        public int FrozenSpines => _spineFrozen.Count;
        public int PendingSkillBegins => _skillBeginPending.Count;
        /// <summary>上一帧 UF.SKILL 为真的单位（用来抓技能开始 / 结束的跳变）。</summary>
        readonly HashSet<int> _skillFlag = new HashSet<int>();
        /// <summary>正在技能站姿上的单位（`skill.begin → loop` 播过；这期间不切基础动作）。</summary>
        readonly HashSet<int> _skillHeld = new HashSet<int>();
        /// <summary>单位 id → 攻击动作播到什么时候（宿主时钟秒），这期间不切基础动作。</summary>
        readonly Dictionary<int, double> _attackUntil = new Dictionary<int, double>();
        /// <summary>
        /// 攻击窗口结束时还没落地的单位（`spine.js update` 的 `attack` 支）：窗口走完由 `RestAfterAttack`
        /// 按**当时**的技能状态决定落到技能 loop / 技能 idle / `end` / 基础动作（与 JS 一样在落地时重算）。
        /// </summary>
        readonly HashSet<int> _attackRest = new HashSet<int>();
        /// <summary>单位 id → 最近一次攻击落地的种类 / 片段（冒烟断言用）。</summary>
        readonly Dictionary<int, string> _restKind = new Dictionary<int, string>();
        readonly Dictionary<int, string> _restClip = new Dictionary<int, string>();
        /// <summary>技能起手 / 收尾窗口的结束时刻（`spine.js` 的 `skillBeginUntil` / `skillEndUntil`）。</summary>
        readonly Dictionary<int, double> _skillBeginUntil = new Dictionary<int, double>();
        readonly Dictionary<int, double> _skillEndUntil = new Dictionary<int, double>();
        /// <summary>正在整遍播 `skill.loop` 的瞬发技能 / 在自己的片段里关掉、等收尾的技能（`spine.js` 的两个标志）。</summary>
        readonly HashSet<int> _skillClipOnce = new HashSet<int>();
        readonly HashSet<int> _skillEndPending = new HashSet<int>();
        /// <summary>`spine.js SKILL_CLIP_MIN`：瞬发技能片段至少留在屏幕上的秒数。</summary>
        const double SKILL_CLIP_MIN = 0.2;
        /// <summary>瞬发技能整遍播（`skillClipOnce`）过几次 / 收尾挂起（`skillEndPending`）过几次（冒烟日志用）。</summary>
        public int SkillOnceClips { get; private set; }
        public int SkillEndPendingHits { get; private set; }
        /// <summary>单位 id → 开始播 Die 的时刻（宿主时钟秒）；只在死亡动作的播放窗口内保留。</summary>
        readonly Dictionary<int, double> _dieAt = new Dictionary<int, double>();
        /// <summary>单位 id → 死亡的整段窗口（Die 片段 + 淡出尾巴；`units.js` 的 `dying`）。</summary>
        readonly Dictionary<int, float> _dieDur = new Dictionary<int, float>();
        /// <summary>死亡淡出的尾巴（render/units.js `DIE_FADE_TAIL`，秒）。</summary>
        public const float DIE_FADE_TAIL = 0.55f;
        /// <summary>死亡窗口里 Die 片段的上限（`DIE_CLIP_MAX`）。</summary>
        public const float DIE_CLIP_MAX = 8f;
        /// <summary>漏怪 / 离开快照（隐匿）的淡出窗口（`render/app.js` 的 `v.dying = v.dieDur = 0.25`）。</summary>
        public const float VANISH_FADE = 0.25f;
        /// <summary>攻击前冲的长度（`units.js` `sync` 的 `sin(lunge·π)·0.12` 格；只有没有骨架的单位画出来）。</summary>
        public const double LUNGE_TILES = 0.12;
        /// <summary>单位 id → 攻击前冲的剩余量（`units.js` 的 `lunge`：1 → 0，按 5/s 衰减）。</summary>
        readonly Dictionary<int, double> _lunge = new Dictionary<int, double>();
        /// <summary>单位 id → 攻击前冲的方向（`units.js` 的 `lungeDir`，指向目标）。</summary>
        readonly Dictionary<int, (double x, double y)> _lungeDir = new Dictionary<int, (double x, double y)>();
        /// <summary>单位 id → 出场淡入进度（0 → 1，`units.js` 的 `fadeIn`，4/s）。</summary>
        readonly Dictionary<int, float> _fade = new Dictionary<int, float>();
        /// <summary>单位 id → 这一帧的根透明度（`units.js` 的 `root.alpha`；冒烟断言用）。</summary>
        readonly Dictionary<int, float> _alpha = new Dictionary<int, float>();
        /// <summary>单位 id → 骨架材质的属性块（`_Color` 的 alpha 做淡出）。</summary>
        readonly Dictionary<int, MaterialPropertyBlock> _alphaBlocks = new Dictionary<int, MaterialPropertyBlock>();
        /// <summary>单位标记上的色块 / 头像图标 / 血条（透明度每帧写，先缓存引用免得反复 Find）。</summary>
        sealed class AlphaParts
        {
            public SpriteRenderer block;
            public SpriteRenderer icon;
            public Color blockBase = Color.white;
            public Color iconBase = Color.white;
            public SpriteRenderer[] hud;
            /// <summary>各 HUD 条自身的基础 alpha（`units.js` 的 bar(…, 0.85 / 0.9 / 0.95)），乘在单位透明度上。</summary>
            public float[] hudAlpha;
        }
        readonly Dictionary<int, AlphaParts> _alphaParts = new Dictionary<int, AlphaParts>();

        /// <summary>倒地干员的 `down` 条目（`b.snap` 的 `[id, until, total, state, row?, col?]`；render/interp.js `downAt`）。</summary>
        readonly Dictionary<int, List<object>> _down = new Dictionary<int, List<object>>();
        /// <summary>倒地时视图被摆到的格（`setDown` 的 row/col；没有就跟着快照）。</summary>
        readonly Dictionary<int, (double x, double y)> _downPos = new Dictionary<int, (double, double)>();
        /// <summary>倒地干员头上的重新部署环（`_updateDownRing`）：暗色圆盘 + 轨道 + 进度弧。</summary>
        sealed class DownRing
        {
            public GameObject go;
            public Mesh arcMesh;
            public Material arcMat;
            /// <summary>进度弧的暗色描边（`hudRings` 每帧弧都是「黑边 + 白弧」两次描边；这里单独一个 mesh，黑色不随状态染）。</summary>
            public Mesh arcEdgeMesh;
            public Material arcEdgeMat;
            public TextMesh label;
            public TextMesh[] strokes;
            public string labelText;
            public int step = -1;
            public int state = -1;
        }
        readonly Dictionary<int, DownRing> _downRings = new Dictionary<int, DownRing>();

        /// <summary>推拉滑行（`units.js slideTo`）：单位 id → 正在进行的滑动。</summary>
        sealed class Slide
        {
            public double x0, y0, x1, y1, ux, uy, D, done, v, a, t, dur, at, wait;
            public double ox, oy;
            public bool live, run, keepFacing;
        }
        readonly Dictionary<int, Slide> _slide = new Dictionary<int, Slide>();
        /// <summary>单位 id → 这一帧画到的格坐标（滑行的起点从这里取）。</summary>
        readonly Dictionary<int, (double x, double y)> _viewPos = new Dictionary<int, (double, double)>();
        /// <summary>上一帧画到的位置：没有插值样本的单位（刚出生）位移后这一帧已经到了目标格，滑动要从上一帧起步。</summary>
        readonly Dictionary<int, (double x, double y)> _viewPosPrev = new Dictionary<int, (double, double)>();
        /// <summary>推拉滑行的时间系数（render/units.js `DISPLACE_SLIDE`）。</summary>
        public const double DISPLACE_SLIDE = 0.14;
        /// <summary>飞行单位的悬浮高度（`units.js FLY_HOVER`，格）。</summary>
        public const float FLY_HOVER = 1.3f;
        /// <summary>单位 id → 当前的悬浮高度（0 → 1.3，按 6/s 缓动；`units.js` 的 `hover`）。</summary>
        readonly Dictionary<int, float> _hover = new Dictionary<int, float>();
        /// <summary>单位 id → 贴在地面上的影子（`units.js` 的 `shadow` 精灵；3D 棋盘上是一张软边椭圆）。</summary>
        readonly Dictionary<int, GameObject> _shadows = new Dictionary<int, GameObject>();
        /// <summary>重新部署环的状态色（`DOWN_LOOK.ring`：倒计时 / 等 DP / 等格）。</summary>
        static readonly Color[] DOWN_RING_COLORS =
        {
            new Color32(0x4e, 0xd8, 0xaf, 255), new Color32(0xff, 0xc6, 0x00, 255), new Color32(0xff, 0x4b, 0x3e, 255),
        };
        Dictionary<string, object> _stage;
        DeploySets _deploySets;
        PlacementCtx _placeCtx;
        Transform _boardRoot;
        Transform _unitRoot;
        double _acc;
        double _clock;
        /// <summary>服务端快照流的间隔（20 Hz）。</summary>
        const double SNAPSHOT_DT = 0.05;
        double _snapAcc;

        /// <summary>按单位 id 查当前单位（飘字等表现层用）。</summary>
        public Unit UnitById(int id) => _unitsById.TryGetValue(id, out var u) ? u : null;

        /// <summary>这个单位的骨骼读数（没有骨架返回 null）；朝向或模型比例变了会重建适配器。</summary>
        public PortSpineBoneView BoneView(int id)
        {
            if (!_spines.TryGetValue(id, out var anim) || anim == null) return null;
            var u = UnitById(id);
            float k = ModelScale(u), ky = ModelScaleY(u);
            int flip = _spineFacing.TryGetValue(id, out var f) ? f : 1;
            if (MirrorX(u)) flip = -flip;   // 官方左右翻过来画的模型（units.js `modelFlip`）
            if (_boneViews.TryGetValue(id, out var hit) && hit != null && ReferenceEquals(hit.Anim, anim)
                && hit.Flip == (flip < 0 ? -1 : 1)
                && Math.Abs(hit.ScaleX - k) < 1e-6f && Math.Abs(hit.ScaleY - ky) < 1e-6f)
                return hit;
            hit = new PortSpineBoneView(anim, flip, k, ky);
            _boneViews[id] = hit;
            return hit;
        }

        /// <summary>manifest 里某段动作的首个打击时刻（`hits[anim][0]`）；没有返回 -1。</summary>
        public double HitTime(Unit u, string anim)
        {
            if (u == null || string.IsNullOrEmpty(anim)) return -1;
            var entry = SpineEntry(u, _spineLayer.TryGetValue(u.id, out var layer) ? layer : "front");
            var hits = entry != null ? KitShared.Get(entry, "hits") as Dictionary<string, object> : null;
            if (hits == null || !hits.TryGetValue(anim, out var raw) || !(raw is List<object> list) || list.Count == 0) return -1;
            return KitShared.Num(list[0], -1);
        }

        /// <summary>官方特效索引里的单位键：干员 / 召唤物用 chess.charId（没有则 defId），敌人用 defId。</summary>
        public string FxUnitKey(Unit u)
        {
            if (u == null) return null;
            if (u.side != "enemy")
            {
                var charId = KitShared.Get(TableRecord("chess", u.defId), "charId") as string;
                if (!string.IsNullOrEmpty(charId)) return charId;
            }
            return u.defId;
        }

        /// <summary>单位的数据记录（技能 / 天赋接线要读的那个：chess / tokens / enemies）。</summary>
        public Dictionary<string, object> UnitRecord(Unit u)
        {
            if (u == null) return null;
            if (u.kind == "token") return TableRecord("tokens", u.defId) ?? TableRecord("chess", u.defId);
            if (u.side == "enemy") return TableRecord("enemies", u.defId) ?? TableRecord("chess", u.defId);
            return TableRecord("chess", u.defId);
        }

        /// <summary>取插值后的单位样本（没有则 false）。</summary>
        public bool TrySample(int id, out UnitSample sample) => _samples.TryGetValue((double)id, out sample);

        /// <summary>3D 棋盘（官方 30° 俯视，移植的 projection.js）还是 2D 俯视。</summary>
        public bool use3D = true;
        /// <summary>棋盘主题（`VfxBoardThemes.BOARD_THEME_IDS`：autochess / skymirror / suilingcave；决定底图与配色）。</summary>
        public string boardTheme = VfxBoardThemes.DEFAULT_BOARD_THEME;
        /// <summary>
        /// 画质（设置 `quality`：high / medium / low）。`low`：关主光阴影（`scene.js setQuality`）、
        /// 特效走低画质档（粒子 / 火花减半）、拥挤（> 90 个视图）时不画敌人骨架（`units.js _buildSpine`）。
        /// </summary>
        public string quality = "high";

        /// <summary>
        /// 设置「官方特效」档位（`settings.officialFx`：auto / off / lite / full；auto 在桌面 = full）。
        /// 3D 棋盘才跑官方特效（JS `board3d ? resolveOfficialFx(...) : 'off'`）。
        /// </summary>
        public string officialFx = "auto";

        /// <summary>把 `quality` 应用到棋盘主光与特效层（Start 自动调一次；运行时改画质也走这里）。</summary>
        public void ApplyQuality()
        {
            if (Fx != null) Fx.SetQuality(quality);
            if (use3D && _boardRoot != null) PortBoard3D.SetShadows(_boardRoot, quality != "low");
            if (OfficialFx != null)
            {
                OfficialFx.EnsureReady();
                OfficialFx.SetTier(use3D ? PortFxOfficialView.Resolve(officialFx, OfficialFx.Available) : "off");
            }
        }

        /// <summary>
        /// 单位脚底高度（`units.js` 的 `this.z` / `zTarget`）：我方与召唤物踩在地块顶面（`groundZ`），敌人恒在路面 0；
        /// 换格时按 12/s 缓动，第一次同步直接落在目标高度（`zTarget == null` 的那一支）。
        /// </summary>
        readonly Dictionary<int, double> _zAt = new Dictionary<int, double>();
        readonly Dictionary<int, double> _zTargetAt = new Dictionary<int, double>();
        /// <summary>
        /// 飞行敌人的影子高度（`units.js` 的 `shadowZ`）：身体浮在路面上、影子贴着飞越地块的顶面，同样 12/s 缓动。
        /// 非飞行单位没有这一项（`shadowZ = null`），影子直接跟脚底同高。
        /// </summary>
        readonly Dictionary<int, double> _shadowZAt = new Dictionary<int, double>();
        readonly HashSet<int> _shadowZOn = new HashSet<int>();
        public Camera ViewCamera { get; private set; }
        /// <summary>当前视口尺寸（PickAt / 相机重取景都用它）。</summary>
        public int ViewWidth { get; private set; }
        public int ViewHeight { get; private set; }
        /// <summary>与 ViewCamera 同参数的投影相机（移植的 render/projection.js）。</summary>
        public ProjCamera Proj { get; private set; }
        /// <summary>取景用的战斗种类（`prep` / `normal` / `boss` / `hidden` / `unite`；决定 camera preset）。</summary>
        public string ViewKind { get; private set; } = "normal";
        /// <summary>取景变化时是否做插值过渡（`Projection.LerpCamera`；准备 → 开战这类切换）。</summary>
        public bool cameraLerp = true;
        /// <summary>相机过渡进度 0..1（1 = 已到位）。</summary>
        public double CameraBlend => _camT;
        public bool CameraLerpActive => _camT < 1;
        ProjCamera _camFrom, _camTo;
        double _camT = 1;
        /// <summary>最近一次过渡用的缓动值（`Projection.EaseInOutCubic(_camT)`；冒烟断言用）。</summary>
        double _camE = 1;
        /// <summary>普通相机飞行时长（`render/app/tune.js` 的 `CAMERA_MS = 750`，秒）。</summary>
        const double CAM_LERP_SECONDS = 0.75;
        /// <summary>过渡进度 0…1（冒烟断言用）。</summary>
        public double CameraLerpT => _camT;
        /// <summary>过渡的缓动值（冒烟断言用）。</summary>
        public double CameraLerpEase => _camE;
        /// <summary>boss / hidden 场才有共享血池；否则 hp = NaN、max = 0。</summary>
        public bool BossLike => ViewKind == "boss" || ViewKind == "hidden";
        public double BossHp => Battle != null && Battle.sharedBoss != null ? Battle.sharedBoss.hp : double.NaN;
        public double BossMax => Battle != null && Battle.sharedBoss != null ? Battle.sharedBoss.maxHp : 0;
        public Stronghold.Sim.Grid Board { get; private set; }
        /// <summary>这一场的关卡数据（地形 / 部署区 / 出怪点；外部 UI 与冒烟用）。</summary>
        public Dictionary<string, object> Stage => _stage;
        public int BoardRows { get; private set; }
        public int BoardCols { get; private set; }
        /// <summary>鼠标悬停 / 选中的单位（render/pick.js 的拾取结果）。</summary>
        public PickUnit Hover { get; private set; }
        public PickUnit Selected { get; private set; }
        /// <summary>鼠标下的地块（`Projection.PickTile` 的结果；空格 / 单位点击后仍保留最后一块地）。</summary>
        public PickGround HoverGround { get; private set; }
        /// <summary>悬停地块的可部署档位：`melee` / `ranged` / null（不可部署）。</summary>
        public string HoverDeploy { get; private set; }
        /// <summary>
        /// 准备阶段（本地简化层，默认开）：不自动开战，玩家先把手牌干员放到合法地块，按 Enter 再 `Battle.Start()`。
        /// 只读观战 / 批量跑图时置 false 让宿主直接开战。
        /// </summary>
        public bool prepMode = true;
        /// <summary>还没上场的干员（准备阶段的手牌，按 id 顺序）。</summary>
        public List<Unit> Hand { get; } = new List<Unit>();
        /// <summary>当前选中的手牌干员（Tab 轮换）。</summary>
        public Unit HandUnit { get; private set; }
        /// <summary>准备阶段进行中（已 `Start` 但战斗还没开始）。</summary>
        public bool PrepActive => prepMode && Battle != null && !Battle.started;
        /// <summary>当前画出的攻击范围预览格数（冒烟断言用）。</summary>
        public int RangePreviewCount { get; private set; }
        Transform _rangeRoot;
        string _rangeKey = "";
        /// <summary>准备阶段的部署上限（原工程在 match 层，这里按最小自研给个可调值）。</summary>
        public int deployCap = 8;
        /// <summary>准备阶段的金币（买卖棋子的最小经济层；原工程由 match 层结算）。</summary>
        public int gold = 10;
        /// <summary>最近一次出售得到的价格（冒烟断言用；0 = 没卖成）。</summary>
        public int LastSellPrice { get; private set; }
        /// <summary>商店等级 / 刷新费 / 当前货架（棋子 id；match 层的最小自研）。</summary>
        public int shopLevel = 1;
        public int shopRefreshCost = 1;
        public List<string> ShopOffers { get; } = new List<string>();
        int _shopCursor;
        int _shopSeq;
        readonly HashSet<int> _shopUnits = new HashSet<int>();
        readonly HashSet<int> _sold = new HashSet<int>();
        /// <summary>准备阶段的指针状态机（移植的 render/drag.js）；开战后置不可编辑。</summary>
        public DragController DragCtl { get; private set; }
        /// <summary>已经上场的干员数（部署上限判定用）。</summary>
        public int DeployedCount
        {
            get
            {
                int n = 0;
                if (Battle != null)
                    foreach (var u in Battle.allyUnits) if (u.kind == "op" && u.deployed) n++;
                return n;
            }
        }
        /// <summary>当前画出的合法部署格高亮数量（冒烟断言用）。</summary>
        public int DeployHighlightCount { get; private set; }
        Transform _deployRoot;
        string _deployKey = "";
        public Unit SelectedUnit => Selected != null ? UnitById(Convert.ToInt32(Selected.id)) : null;
        /// <summary>代码里直接选中（冒烟 / 外部 UI 用）。</summary>
        public void Select(PickUnit pick) => Selected = pick;
        /// <summary>选中 / 悬停的地面高亮（冒烟断言用）。</summary>
        public GameObject SelectionRing { get; private set; }
        public GameObject HoverRing { get; private set; }

        public void Start()
        {
            var version = string.IsNullOrEmpty(dataVersion) ? Environment.GetEnvironmentVariable("SP_DATA_VERSION") : dataVersion;
            _tables = PortData.LoadStreaming(version);
            var workshop = PortWorkshop.LoadAndApply(_tables);
            _tables = workshop.Data;
            WorkshopPacks = workshop.Packs;
            WorkshopErrors = workshop.Errors;
            WorkshopIds = workshop.Ids;
            _audio = gameObject.AddComponent<PortAudio>();
            FxIndex = new PortFxIndex(_tables);
            Result = null;
            ResultDigest = null;
            CurrentSpec = ResolveSpec();
            var stageId = KitShared.Get(CurrentSpec, "stageId") as string;
            if (string.IsNullOrEmpty(stageId)) stageId = PortDemoSpec.WavesStage;
            var stage = PortData.Stage(_tables, stageId);
            _stage = stage;
            _stageId = stageId;
            _deploySets = Placement.DeploySetsOf(stage);
            _boardRoot = new GameObject("Board").transform;
            _boardRoot.SetParent(transform, false);
            if (use3D)
            {
                // 官方场景包（scene.js `setScenePack` / `_buildScene`）：这张 stage 有自己的烘焙网格时，
                // 棋盘 / 底图 / 主题背景都让位给场景（门 / 装置 / 地形覆盖层 / 光带仍然另外画）。
                bool officialScene = PortScenePack.Exists(stageId);
                if (officialScene)
                {
                    // 场景没有装置台板：`raised` / `raisedDecal`（水上平台 / 封印地面）仍由棋盘材质画（JS 的 else 分支）
                    PortBoard3D.BuildOfficialBoard(stage, _tables, _boardRoot, out _, boardTheme, true);
                    BuildSceneMeshes(prepMode ? "prep" : (KitShared.Get(CurrentSpec, "kind") as string ?? "normal"));
                    int sceneMeshes = PortBoard3D.LastSceneMeshes;
                    Board = PortBoard3D.LastSceneGrid;
                    int tiles = 0;
                    if (Board != null)
                        for (int r = Board.r0; r <= Board.r1; r++)
                            for (int c = Board.c0; c <= Board.c1; c++)
                                if (Board.Tile(r, c) != null) tiles++;
                    TileCount = tiles > 0 ? tiles : sceneMeshes;
                    WallFaces = 0;   // 岛缘在场景网格里，程序化崖面不画
                    // 场景的几何来自 scene.bin（不再画程序化棋盘 / 底图 / 主题层）
                    OfficialBoard = false;
                    GroundDrawn = false;
                    BackdropVerts = 0;
                    FadeVerts = 0;
                    SnowFlakes = PortBoard3D.BuildThemeSnow(_tables, boardTheme, stage, _boardRoot);
                    PortBoard3D.BuildBgScene(_tables, boardTheme, stage, _boardRoot);
                    _snow = PortBoard3D.LastSnow;
                    EmissiveVerts = PortBoard3D.LastEmissiveVerts;
                }
                else
                {
                    TileCount = PortBoard3D.BuildOfficialBoard(stage, _tables, _boardRoot, out var grid3d, boardTheme);
                    if (TileCount > 0)
                    {
                        Board = grid3d;
                        WallFaces = PortBoard3D.LastWallCount;
                        OfficialBoard = true;
                        // 主题图集（skymirror / suilingcave 会换棋盘格材质），由 `boardTheme` 决定
                    }
                    else
                    {
                        TileCount = PortBoard3D.BuildBoard(stage, _boardRoot, out var fallback);
                        Board = fallback;
                        WallFaces = PortBoard3D.LastWallCount;
                        OfficialBoard = false;
                    }
                    // scene.js `_buildBackground`：主题有背景球（`bgMesh`）时画球，否则画远景地面
                    BackdropVerts = PortBoard3D.BuildThemeBackdrop(_tables, boardTheme, stage, _boardRoot);
                    GroundDrawn = BackdropVerts > 0 ? false
                        : PortBoard3D.BuildBackground(_tables, stage, _boardRoot, boardTheme) > 0;
                    FadeVerts = PortBoard3D.BuildThemeFade(_tables, boardTheme, stage, _boardRoot);
                    SnowFlakes = PortBoard3D.BuildThemeSnow(_tables, boardTheme, stage, _boardRoot);
                    PortBoard3D.BuildBgScene(_tables, boardTheme, stage, _boardRoot);
                    _snow = PortBoard3D.LastSnow;
                    EmissiveVerts = PortBoard3D.LastEmissiveVerts;
                }
                var ov = PortBoard3D.BuildOverlays(stage, _boardRoot);
                PathTiles = ov.paths;
                DeployTiles = ov.deploys;
                var extras = PortBoard3D.BuildExtras(stage, _tables, _boardRoot, BattleRectOf(), boardTheme);
                TerrainTiles = extras.terrain;
                _terrain = PortBoard3D.LastTerrain;
                _gatePulse = PortBoard3D.LastGatePulse;
                _flow = PortBoard3D.LastFlow;
                _anim = PortBoard3D.LastAnim;
                _boxes = PortBoard3D.LastBoxes;
                GateCount = extras.gates;
                DeviceCount = extras.devices;
                // 开战矩形内的静态箱子在战斗里是模拟器装置单位（SA 在开战时会被隐藏）
                _battleCrates = PortBoard3D.LastBattleCrates;
                if (_battleCrates != null && !prepMode) _battleCrates.SetActive(false);
                var enemyTable = _tables.TryGetValue("enemies", out var ev) ? ev as Dictionary<string, object> : null;
                PenFigures = BuildPenViews(stage, KitShared.Get(CurrentSpec, "spawns"),
                    key => enemyTable != null && enemyTable.TryGetValue(key, out var rec) ? rec as Dictionary<string, object> : null);
            }
            else
            {
                TileCount = PortBoardView.Build(stage, _boardRoot, out var grid2d);
                Board = grid2d;
                PathTiles = PortBoardView.BuildPaths(stage, _boardRoot);
                DeployTiles = PortBoardView.BuildDeployTiles(stage, _boardRoot);
            }
            _unitRoot = new GameObject("Units").transform;
            _unitRoot.SetParent(transform, false);
            var rows = stage.TryGetValue("rows", out var rv) && rv is List<object> rl ? rl : new List<object>();
            int lineLen = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            BoardRows = rows.Count > 0 ? rows.Count : 19;
            BoardCols = lineLen;
            ViewCamera = PortBoardView.EnsureCamera(lineLen, rows.Count > 0 ? rows.Count : 19);

            if (GetComponent<PortHud>() == null) gameObject.AddComponent<PortHud>().host = this;
            Fx = GetComponent<PortFx>();
            if (Fx == null) Fx = gameObject.AddComponent<PortFx>();
            Fx.host = this;
            OfficialFx = GetComponent<PortFxOfficialView>();
            if (OfficialFx == null) OfficialFx = gameObject.AddComponent<PortFxOfficialView>();
            OfficialFx.host = this;
            OfficialFx.index = FxIndex;
            Battle = Spec.CreateBattleFromSpec(CurrentSpec, _tables);
            BuildPlacementCtx();
            ViewKind = BattleViewKind();
            if (prepMode)
            {
                PrepareHand();
                FillShop();
                BuildDragController();
            }
            else Battle.Start();
            SetViewport(Math.Max(1, Screen.width), Math.Max(1, Screen.height));
            ApplyQuality();
            // pen 只在准备阶段可见（开战切换时由 StartBattle 隐藏）
            SetPenVisible(prepMode && Battle != null && !Battle.started);
            Buffer = new SnapshotBuffer(KitShared.M("delay", 0.1, "rate", 1.0));
            _clock = 0;
            _snapAcc = 0;
            PushSnapshot();
            SampleSnapshot();
            SyncUnits();
            // 开局事件（t=0 的技能/召唤物）也要走一遍 FxSim，否则第一帧的表现是缺的
            if (Fx != null)
            {
                Fx.Consume();
                Fx.Advance(0f);
            }
            PlayMusic(prepMode ? "prep" : BossLike ? "boss" : "combat");
        }

        /// <summary>
        /// 按取景种类重建官方场景的分区（scene.js `setArea` → `setStage` 的 `_buildScene`）：换网格时旧的场景材质
        /// 要从棋盘 lit 表里摘掉并销毁，否则每次换场都会多登记一份。
        /// </summary>
        void BuildSceneMeshes(string viewKind)
        {
            if (_stage == null || string.IsNullOrEmpty(_stageId) || _boardRoot == null) return;
            var lit = _boardRoot.GetComponent<PortBoardLit>();
            if (lit != null)
                foreach (var m in _sceneMats) lit.Materials.Remove(m);
            foreach (var m in _sceneMats) if (m != null) Destroy(m);
            _sceneMats.Clear();
            if (_sceneRoot != null) Destroy(_sceneRoot.gameObject);
            var go = new GameObject("SceneMeshes");
            _sceneRoot = go.transform;
            _sceneRoot.SetParent(_boardRoot, false);
            SceneKind = viewKind;
            PortBoard3D.BuildScenePack(_stage, _stageId, _sceneRoot, _tables, viewKind, _sceneMats);
            _sceneGroups = new List<string>(PortBoard3D.LastSceneGroups);
        }

        /// <summary>按 `assets.json` 的 `audio.bgm` 切背景音乐（无音频设备时只记 URL）；`fade` &gt; 0 时淡入。</summary>
        void PlayMusic(string key, float fade = 0f)
        {
            _feverBgm = null;
            if (_audio == null) return;
            _audio.PlayBgm(PortAudio.BgmLoop(_tables, key), true, fade);
        }

        string _feverBgm;

        /// <summary>
        /// 颂乐人偶：Fever 期间切 KiLLKiSS 20 秒片段，结束后恢复当前战斗曲（对应工坊 `ui/fever.js` 的选曲）：
        /// 场上五名成员齐全 → 人声（`killkiss_vocal.mp3`），缺任意一名 → 伴奏（`killkiss_inst.mp3`）。
        /// 两首片段都是 0 秒起、20 秒长（与 Fever 时长一致）⇒ 直接从头播，不需要 seek；片段不循环，淡入 1 秒。
        /// </summary>
        public void SyncFeverBgm()
        {
            var b = Battle;
            if (b == null || _audio == null || b.players.Count == 0) return;
            var p = b.players[0];
            if (p.hasFever && p.feverActive)
            {
                string url = p.feverFull
                    ? "/assets/audio/bgm/killkiss_vocal.mp3"
                    : "/assets/audio/bgm/killkiss_inst.mp3";
                if (_feverBgm != url)
                {
                    _feverBgm = url;
                    _audio.PlayBgm(url, false, 1f);
                }
            }
            else if (_feverBgm != null)
            {
                _feverBgm = null;
                PlayMusic(prepMode ? "prep" : BossLike ? "boss" : b.kind == "unite" ? "unite" : "combat", 1f);
            }
        }

        /// <summary>单位的角色音效（`audio.sfx.units[charId][key]`；召唤物走 owner 的 charId）。</summary>
        public void PlayUnitSfx(Unit u, string key)
        {
            if (_audio == null || u == null) return;
            var chess = TableRecord("chess", u.defId);
            var charId = KitShared.Get(chess, "charId") as string ?? u.defId;
            _audio.PlaySfx(PortAudio.SfxUnit(_tables, charId, key));
        }

        /// <summary>已挂上 Spine 骨架的单位数（冒烟断言用）。</summary>
        public int SpineUnits => _spines.Count;
        /// <summary>基础动作（idle / move / stun）切换过的次数（冒烟断言「敌人真的走起来了」用）。</summary>
        public int SpineBaseSwitches { get; private set; }
        /// <summary>进入技能站姿（`skill.begin → loop`）的次数。</summary>
        public int SpineSkillClips { get; private set; }
        /// <summary>播放攻击动作的次数。</summary>
        public int SpineAttackClips { get; private set; }
        /// <summary>其中从打击帧起播的（一次普通攻击一遍片段，见 `PortSpine.PlanAttack`）。</summary>
        public int SpineAttackFromHit { get; private set; }
        /// <summary>其中从第 0 帧整遍播的（敌人 / 声明 `clipPerAttack` 的干员）。</summary>
        public int SpineAttackWhole { get; private set; }
        /// <summary>当前停在技能站姿上的单位数（冒烟断言「技能结束后退了回来」用）。</summary>
        public int SpineSkillHeld => _skillHeld.Count;
        /// <summary>攻击结束后回技能自己的 `idle`（`_skillIdle()`）的次数。</summary>
        public int SpineRestSkillIdle { get; private set; }
        /// <summary>攻击结束后回 `hold: true` 技能休息姿的次数。</summary>
        public int SpineRestHold { get; private set; }
        /// <summary>攻击结束后播 `end` 片段（技能 `end` / `anims.attack.end`）的次数。</summary>
        public int SpineRestEnd { get; private set; }

        /// <summary>track 0 当前片段名（冒烟断言用）。</summary>
        public string SpineClipOf(int id)
        {
            if (!_spines.TryGetValue(id, out var animation) || animation == null || animation.state == null) return null;
            var track = animation.state.GetCurrent(0);
            return track != null && track.Animation != null ? track.Animation.Name : null;
        }

        /// <summary>
        /// 干员现在该画哪一层：朝上（UP）且有 `back` 骨架时用 back，其余用 front
        /// （render/units.js 的 Front/Back 规则；敌人与召唤物只有一层）。
        /// 倒地时如果 back 没有 Die 动作就退回 front —— 官方 135 套 back 里只有 4 套有倒地动作。
        /// </summary>
        string SpineLayer(Unit u)
        {
            if (u == null || u.side == "enemy" || u.kind == "token" || u.dir != "UP") return "front";
            var chess = TableRecord("chess", u.defId);
            var charId = KitShared.Get(chess, "charId") as string ?? u.defId;
            var back = PortSpine.Load("/assets/spine/op/" + charId + "/back", charId);
            if (back == null) return "front";
            if (!u.alive && !PortSpine.HasAnimation(back, "Die")) return "front";
            return "back";
        }

        /// <summary>
        /// 单位的骨架数据（敌人 / 召唤物 / 干员 front|back）；没有资源时 null。
        /// 敌人的 `spineAliasOf`（本体只有本地客户端才有的模型）改用替身模型的目录（`units.js` `_loadSpine`）。
        /// </summary>
        SkeletonDataAsset SpineData(Unit u, string layer)
        {
            if (u == null || _tables == null) return null;
            string dir, name;
            if (u.side == "enemy")
            {
                name = SpineAliasOf(u) ?? u.defId;
                dir = "/assets/spine/enemy/" + name;
            }
            else if (u.kind == "token")
            {
                // 召唤物的模型可能是一个**变体**（`assets.json` 的 `spineVariant`：流形是
                // `token_10030_mlyss_wtrman_ambienceSynesthesia_6`），文件名的后缀不是 defId：
                // 用条目里显式给的 `spine.skel` 反推目录 / 名字，没有才回落到 `/assets/spine/token/<defId>/<defId>`。
                string skel = KitShared.Get(SpineEntry(u, "front"), "skel") as string;
                int slash = !string.IsNullOrEmpty(skel) ? skel.LastIndexOf('/') : -1;
                if (slash > 0)
                {
                    dir = skel.Substring(0, slash);
                    name = skel.Substring(slash + 1);
                    int dot = name.LastIndexOf('.');
                    if (dot > 0) name = name.Substring(0, dot);
                }
                else { name = u.defId; dir = "/assets/spine/token/" + name; }
            }
            else
            {
                var chess = TableRecord("chess", u.defId);
                name = KitShared.Get(chess, "charId") as string ?? u.defId;
                dir = "/assets/spine/op/" + name + "/" + (layer == "back" ? "back" : "front");
            }
            return PortSpine.Load(dir, name);
        }

        /// <summary>给单位标记挂骨架（成功时藏掉头像子对象，血条/护盾/状态点保留）。</summary>
        void AttachSpine(Unit u, GameObject marker)
        {
            // units.js `_buildSpine`：低画质 + 敌人 + 非 Boss + 拥挤（views > 90）时不画骨架
            if (quality == "low" && u != null && u.side == "enemy" && !u.isBoss && Markers.Count > 90) return;
            var layer = SpineLayer(u);
            var data = SpineData(u, layer);
            if (data == null)
            {
                SpineMisses++;
                if (SpineMisses <= 5) Debug.LogWarning("[spine] missing " + u.defId + " layer=" + layer);
                return;
            }
            // Front ⇄ Back 是换一套模型（不是叠两层）：先把旧骨架拆掉
            for (int i = marker.transform.childCount - 1; i >= 0; i--)
            {
                var child = marker.transform.GetChild(i);
                if (child.GetComponent<Spine.Unity.SkeletonAnimation>() != null) Destroy(child.gameObject);
            }
            var go = PortSpine.Spawn(data, marker.transform);
            if (go == null) return;
            var animation = go.GetComponent<Spine.Unity.SkeletonAnimation>();
            if (animation == null) return;
            bool hadSpine = _spines.ContainsKey(u.id);
            _spines[u.id] = animation;
            _spineLayer[u.id] = layer;
            // 骨架 ⇄ 色块 / 头像的交叉淡入（units.js `swapT`）：首次挂上从 0 起，换层（旧模型已存在）直接 1
            _swap[u.id] = hadSpine ? 1f : 0f;
            // 朝向 / 基础动作由 SyncUnits 在同一帧里按快照重设（换层后旧值不适用）
            _spineFacing.Remove(u.id);
            _spineBase.Remove(u.id);
            // 换层 / 重建不能把「冻住」丢掉（眩晕、没有 Die 的倒地）：新骨架也停在原姿态
            if (_spineFrozen.Contains(u.id)) animation.timeScale = 0f;
            // 换层 / 重建后把正在进行的技能姿态补回来（units.js 装载完会 `setSkill(true)` / `setBase`）
            if (_skillFlag.Contains(u.id)) ApplySkillClip(u, true);
            // 官方比例（1/320）× 敌方 prefab 的尺寸系数与纵向拉伸（units.js `enemyModelScale` / `enemyModelScaleY`：
            // 威龙只有标准大小的 0.16…0.27，帝国炮火先兆者还被纵向拉高 26%）；标记本身是 0.58 倍，这里先除回去
            float k = ModelScale(u), ky = ModelScaleY(u);
            float baseScale = PortSpine.WORLD_SCALE / 0.58f;
            go.transform.localScale = new Vector3(baseScale * k, baseScale * k * ky, baseScale);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 6;
            // 色块 / 头像不在这里关：由 ApplyUnitAlpha 按 `swapT` 淡出并隐藏（JS 的 fallback.visible = swapT < 1）
            PortBoardView.RaiseHpBar(marker.transform, BarTiles(u) / 0.58f);
            _barAnchor[u.id] = BarTiles(u) / 0.58f;
        }

        /// <summary>敌方的数据记录（`enemies.json` 的那条；干员 / 召唤物没有）。</summary>
        Dictionary<string, object> EnemyRecord(Unit u)
            => u != null && u.side == "enemy" ? TableRecord("enemies", u.defId) : null;

        /// <summary>官方 prefab 的尺寸系数（units.js `enemyModelScale`，夹 0.05…20；干员 / 召唤物恒 1）。</summary>
        float ModelScale(Unit u) => (float)VfxUnits.EnemyModelScale(EnemyRecord(u));
        /// <summary>官方 prefab 的纵向拉伸（units.js `enemyModelScaleY`，夹 0.2…5）。</summary>
        float ModelScaleY(Unit u) => (float)VfxUnits.EnemyModelScaleY(EnemyRecord(u));

        /// <summary>官方把这一套模型左右翻过来画（enemies.json `mirrorX`：木制瑞印的 Graphic sx 是负的）。</summary>
        bool MirrorX(Unit u) => KitShared.Get(EnemyRecord(u), "mirrorX") is bool b && b;

        /// <summary>`units.js` ALIAS_TINT：本体只在本地客户端里的敌人用替身模型时，朝自己的熔岩色偏一下。</summary>
        static readonly Dictionary<string, int> ALIAS_TINT = new Dictionary<string, int>
        {
            ["enemy_1305_mhslim"] = 0xffc48a,
            ["enemy_1305_mhslim_2"] = 0xff9070,
        };

        /// <summary>敌方资产条目（`assets.json` 的 `enemies[defId]`）。</summary>
        Dictionary<string, object> EnemyAssetEntry(Unit u)
        {
            if (u == null || u.side != "enemy" || _tables == null) return null;
            if (!(_tables.TryGetValue("assets", out var raw) && raw is Dictionary<string, object> assets)
                || !(assets.TryGetValue("enemies", out var es) && es is Dictionary<string, object> en)
                || !en.TryGetValue(u.defId, out var er)) return null;
            return er as Dictionary<string, object>;
        }

        /// <summary>
        /// 这一个敌人画的是不是替身模型（`spineAliasOf` 指向另一套骨架；`spineLocal` 是本地客户端的模型描述，
        /// 资源树里有它的骨架时就用本地模型，此时不算替身）。返回替身的资产键；正常模型返回 null。
        /// </summary>
        string SpineAliasOf(Unit u)
        {
            var entry = EnemyAssetEntry(u);
            string alias = KitShared.Get(entry, "spineAliasOf") as string;
            if (string.IsNullOrEmpty(alias)) return null;
            // 本地客户端的模型（data/local-assets）：骨架在资源树里就直接用它
            if (PortAssets.Exists("/assets/spine/enemy/" + u.defId + "/" + u.defId + ".skel")) return null;
            return alias;
        }

        /// <summary>替身模型的乘色（`units.js` `baseTint`：`!entry.local && ALIAS_TINT[id]`，否则白色）。</summary>
        Color AliasTintOf(Unit u)
        {
            if (u == null || u.side != "enemy") return Color.white;
            if (!ALIAS_TINT.TryGetValue(u.defId, out var rgb)) return Color.white;
            return SpineAliasOf(u) != null ? PortBoardView.FromRgb(rgb) : Color.white;
        }

        /// <summary>单位当前用的替身资产键（冒烟断言用；正常模型返回 null）。</summary>
        public string SpineAliasKeyOf(int id)
        {
            var u = UnitById(id);
            return u != null ? SpineAliasOf(u) : null;
        }
        /// <summary>没有骨架而退回色块棋子的次数（冒烟断言用）。</summary>
        public int SpineMissCount => SpineMisses;

        /// <summary>
        /// 血条离地高度（格）—— `units.js` 的 `headTilesForUnit`：干员 / 召唤物用统一的 chibi 头顶
        /// （`UNIT.headroom = 1.18`）；敌人按 manifest `bounds` 里「模型高出原点多少」（top = y + height，夹 20…900）
        /// × 1/320 × 尺寸系数 × 纵向拉伸 × 0.92，夹在 0.55…2.2（Boss 3.2）；没有 bounds 时退回 chibi 头顶 × 系数。
        /// </summary>
        float BarTiles(Unit u)
        {
            if (u == null) return 1.18f;
            var entry = SpineEntry(u, u.side == "enemy" ? "front" : (_spineLayer.TryGetValue(u.id, out var layer) ? layer : "front"));
            var o = KitShared.M(
                "isEnemy", u.side == "enemy",
                "isBoss", u.isBoss,
                "spineShown", _spines.ContainsKey(u.id),
                "bounds", entry != null ? KitShared.Get(entry, "bounds") : null,
                "modelK", (double)ModelScale(u),
                "modelKY", (double)ModelScaleY(u));
            return (float)VfxUnits.HeadTilesForUnit(o);
        }

        /// <summary>`units.js` FIXED_FACING：这些领袖永远按原画朝右（不自转，也不随推拉翻面）。</summary>
        static readonly HashSet<string> FIXED_FACING = new HashSet<string>(StringComparer.Ordinal)
        {
            "enemy_9013_acstmk", "enemy_9013_acstmk_2", "enemy_9021_acduml", "enemy_9021_acduml_2",
        };
        /// <summary>`units.js` BOSS_HUD_DX：官方 prefab 的 `_bossHudOffset.x`（格）。</summary>
        static readonly Dictionary<string, float> BOSS_HUD_DX = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            ["enemy_9021_acduml_2"] = 1.4f,
        };
        /// <summary>单位标记根节点的缩放（`PortBoardView.UnitMarker`；HUD 的本地单位约定：1 本地单位 = 0.58 格）。</summary>
        public const float MARKER_SCALE = 0.58f;

        /// <summary>
        /// 这一帧该用哪个水平符号：干员按部署朝向（LEFT ⇒ −1），敌人按插值速度的符号
        /// （render/units.js `visFacing`：|vx| &lt; 0.08 时保持上一次，初始朝左）；`FIXED_FACING` 恒为朝右。
        /// </summary>
        int FacingOf(Unit u, bool hasSample, UnitSample s)
        {
            if (u.side == "enemy")
            {
                if (hasSample && Math.Abs(s.vx) > 0.08) return s.vx < 0 ? -1 : 1;
                return _spineFacing.TryGetValue(u.id, out var was) ? was : -1;
            }
            return u.dir == "LEFT" ? -1 : 1;
        }

        /// <summary>按符号翻面（Spine 的 ScaleX；翻完要重算一次世界变换）。`mirrorX` 的敌人取反（units.js `modelFlip`）。</summary>
        void ApplySpineFacing(Unit u, int sign)
        {
            if (u == null) return;
            if (FIXED_FACING.Contains(u.defId ?? "")) sign = 1;   // 领袖固定朝右（units.js 的 `fixedFacing`）
            bool changed = !_spineFacing.TryGetValue(u.id, out var was) || was != sign;
            _spineFacing[u.id] = sign;
            if (!changed || !_spines.TryGetValue(u.id, out var animation)) return;
            if (animation.Skeleton != null)
            {
                int draw = MirrorX(u) ? -sign : sign;
                animation.Skeleton.ScaleX = draw < 0 ? -1f : 1f;
                animation.Update(0f);
                animation.LateUpdate();
            }
        }

        /// <summary>单位当前模型的 manifest 条目（`assets.chars[charId].spine[layer]` / `enemies` / `tokens`）。</summary>
        Dictionary<string, object> SpineEntry(Unit u, string layer)
        {
            if (u == null || _tables == null || !(_tables.TryGetValue("assets", out var raw) && raw is Dictionary<string, object> assets))
                return null;
            if (u.side == "enemy")
            {
                return assets.TryGetValue("enemies", out var es) && es is Dictionary<string, object> en
                    && en.TryGetValue(u.defId, out var er) ? KitShared.Get(er, "spine") as Dictionary<string, object> : null;
            }
            if (u.kind == "token")
            {
                return assets.TryGetValue("tokens", out var ts) && ts is Dictionary<string, object> tn
                    && tn.TryGetValue(u.defId, out var tr) ? KitShared.Get(tr, "spine") as Dictionary<string, object> : null;
            }
            var chess = TableRecord("chess", u.defId);
            var charId = KitShared.Get(chess, "charId") as string ?? u.defId;
            if (!(assets.TryGetValue("chars", out var cs) && cs is Dictionary<string, object> chars)
                || !chars.TryGetValue(charId, out var cr)) return null;
            var spine = KitShared.Get(cr, "spine") as Dictionary<string, object>;
            if (spine == null) return null;
            if (layer == "back" && spine.TryGetValue("back", out var b)) return b as Dictionary<string, object>;
            return spine.TryGetValue("front", out var f) ? f as Dictionary<string, object> : null;
        }

        /// <summary>单位在 FORMS 表里的键（snapshot 的 `info.spine`：敌人 / 召唤物是 defId，干员是 charId）。</summary>
        string SpineIdOf(Unit u)
        {
            if (u == null) return null;
            var rec = UnitRecord(u);
            return KitShared.Get(rec, "spine") as string ?? KitShared.Get(rec, "charId") as string ?? u.defId;
        }

        /// <summary>
        /// 这一帧要用的角色表：manifest 的 `anims`，先叠上装备技能的独立剪辑组（`spine.js _applyRoles`：
        /// `anims.skills[skillIndex]` 覆盖 `skill`）、快速敌人的 `run` 循环（`units.js moveFast`），
        /// 再叠当前形态的 `roles`（`render/spine.js` 的 `roles = {...base, ...formRoles}`）。
        /// </summary>
        Dictionary<string, object> AnimsOf(Unit u)
        {
            var entry = SpineEntry(u, _spineLayer.TryGetValue(u.id, out var layer) ? layer : "front");
            var anims = entry != null ? KitShared.Get(entry, "anims") as Dictionary<string, object> : null;
            if (anims == null) return null;
            Dictionary<string, object> merged = null;
            // 装备技能 / 敌人多技能槽的剪辑组（没有就是 principal skill 的片段）
            int slot = SkillSlotOf(u);
            var skills = KitShared.Get(anims, "skills") as Dictionary<string, object>;
            if (slot >= 0 && skills != null && skills.TryGetValue(slot.ToString(), out var clip) && clip != null)
            {
                merged = new Dictionary<string, object>(anims, StringComparer.Ordinal);
                merged["skill"] = clip;
            }
            // 快速敌人走自己的 Run 循环（`moveFast`：enemies stats.moveSpeed > 1）
            if (MoveFast(u) && anims.TryGetValue("run", out var run) && run != null)
            {
                merged = merged ?? new Dictionary<string, object>(anims, StringComparer.Ordinal);
                merged["move"] = run;
            }
            if (_formRoles.TryGetValue(u.id, out var roles) && roles != null)
            {
                merged = merged ?? new Dictionary<string, object>(anims, StringComparer.Ordinal);
                foreach (var kv in roles) merged[kv.Key] = kv.Value;   // null 也算覆盖（形态关掉某个角色）
            }
            return merged ?? anims;
        }

        /// <summary>`units.js` 的 `moveFast`：敌人的 `stats.moveSpeed > 1` 时走模型自己的 Run 循环。</summary>
        bool MoveFast(Unit u)
            => u != null && u.side == "enemy"
                && KitShared.Num(KitShared.Get(KitShared.Get(EnemyRecord(u), "stats"), "moveSpeed"), 0) > 1;

        /// <summary>
        /// 这一帧的技能槽（spine.js 的 `skillIndex`，0 基）：敌人 `cast` 事件给的槽优先（多技能 Boss），
        /// 否则用单位实际装备的技能索引（没有技能 = −1）。
        /// </summary>
        int SkillSlotOf(Unit u)
        {
            if (u == null) return -1;
            if (_skillSlot.TryGetValue(u.id, out var slot)) return slot;
            return SkillIndex0(u);
        }

        /// <summary>单位实际装备技能的 0 基索引（`skill.def.index`，没有技能返回 −1）。</summary>
        int SkillIndex0(Unit u)
        {
            if (u == null) return -1;
            var def = u.skill != null ? u.skill.def : null;
            if (def == null) def = KitShared.Get(u.def, "skill") as Dictionary<string, object>;
            var idx = KitShared.Get(def, "index");
            return idx is double d ? (int)d : -1;
        }

        /// <summary>`units.js setSkillSlot`（敌人的 `cast` 事件）：换到这个槽的 `anims.skills[index]`；同一个槽不重设。</summary>
        public void SetSkillSlot(int id, int slot)
        {
            if (slot < 0) return;
            if (_skillSlot.TryGetValue(id, out var was) && was == slot) return;
            _skillSlot[id] = slot;
        }

        /// <summary>单位当前技能槽的角色片段（`anims.skills[slot].loop`；冒烟断言用）。</summary>
        public string SkillClipOf(int id) => RoleClip(UnitById(id), "skill");

        /// <summary>单位当前移动角色的循环片段（快速敌人是 `Run_Loop`；冒烟断言用）。</summary>
        public string MoveClipOf(int id) => RolePart(UnitById(id), "move", "loop");

        /// <summary>骨架里一段动作的时长（秒）；找不到返回 0。</summary>
        float ClipDuration(Unit u, string clip)
        {
            if (u == null || string.IsNullOrEmpty(clip) || !_spines.TryGetValue(u.id, out var animation)
                || animation == null || animation.Skeleton == null || animation.Skeleton.Data == null) return 0f;
            var anim = animation.Skeleton.Data.FindAnimation(clip);
            return anim != null ? anim.Duration : 0f;
        }

        /// <summary>单位当前形态（没有 = null）。</summary>
        public string FormOf(int id) => _form.TryGetValue(id, out var f) ? f : null;

        /// <summary>单位现在该播的 idle 片段（冒烟断言形态切换用）。</summary>
        public string FormClipOf(int id)
        {
            var u = UnitById(id);
            return u != null ? RoleClip(u, "idle") : null;
        }

        /// <summary>骨架当前第 0 轨上真正在播的片段名（冒烟断言形态切换用）。</summary>
        public string PlayingClipOf(int id)
        {
            if (!_spines.TryGetValue(id, out var animation) || animation == null || animation.state == null) return null;
            var track = animation.state.GetCurrent(0);
            return track != null && track.Animation != null ? track.Animation.Name : null;
        }

        /// <summary>
        /// 形态切换（`render/units.js setForm` + `render/spine.js setForm`）：`formsFor(FORMS, spine)` 里没有这套剪辑就什么都不做；
        /// 有 `change` 先播一次变更片段（攻击 / 基础动作等它播完），有 `end` 且 fx 给了 `dur` 就在 `dur − end 时长` 后排一次收尾
        /// 片段并落到 `next` 形态；null 回到 manifest 的剪辑（走上一套的 `leave`）。
        /// </summary>
        public void ApplyForm(int id, string form, Dictionary<string, object> fx = null)
        {
            var u = UnitById(id);
            if (u == null || form == FormOf(id)) return;
            var forms = PackForms.FormsFor(VfxUnits.FORMS, SpineIdOf(u));
            Dictionary<string, object> f = null;
            if (form != null)
            {
                if (forms == null || !forms.TryGetValue(form, out var raw) || !(raw is Dictionary<string, object> fd)) return;
                f = fd;
            }
            var prev = FormOf(id);
            var prevDef = prev != null && forms != null && forms.TryGetValue(prev, out var pv) ? pv as Dictionary<string, object> : null;
            _form[id] = form;
            Dictionary<string, object> roles = null;
            if (f != null && f.TryGetValue("roles", out var rv) && rv is Dictionary<string, object> rd) roles = rd;
            roles = CombatRoles(id, f, roles);
            if (roles != null) _formRoles[id] = roles;
            else _formRoles.Remove(id);
            FormSwitches++;

            double dur = fx != null ? KitShared.Num(KitShared.Get(fx, "dur"), 0) : 0;
            // `late` 可能是一个「已经晚了无穷久」的值（units.js `setForm(form, {late: Infinity})`：跳过变更片段），
            // KitShared.Num 会把 ∞ 吃掉，这里按 JS 的 `Number(fx.late) > 0` 保留 ∞
            double late = 0;
            if (fx != null && fx.TryGetValue("late", out var lateRaw))
            {
                double lv = lateRaw is double ld ? ld : KitShared.Num(lateRaw, 0);
                if (lv > 0) late = lv;
            }
            // 收尾片段落到下一套形态（die 留在这套里）
            if (f != null && f.TryGetValue("next", out var nv) && nv is string nextName
                && forms != null && forms.TryGetValue(nextName, out var nraw) && nraw is Dictionary<string, object> nd)
            {
                var nextRoles = nd.TryGetValue("roles", out var nrv) && nrv is Dictionary<string, object> nrd
                    ? new Dictionary<string, object>(nrd, StringComparer.Ordinal) : new Dictionary<string, object>(StringComparer.Ordinal);
                if (roles != null && roles.TryGetValue("die", out var diev) && diev is string dieClip) nextRoles["die"] = dieClip;
                _formNextName[id] = nextName;
                _formNextRoles[id] = nextRoles;
            }
            else { _formNextName.Remove(id); _formNextRoles.Remove(id); }
            string endClip = f != null ? KitShared.Get(f, "end") as string : null;
            if (!string.IsNullOrEmpty(endClip) && dur > 0 && ClipDuration(u, endClip) > 0)
                _formEndAt[id] = _clock + Math.Max(0, dur - ClipDuration(u, endClip));
            else _formEndAt.Remove(id);

            string change = f != null ? KitShared.Get(f, "change") as string : null;
            if (!string.IsNullOrEmpty(change) && late > 0 && late >= ClipDuration(u, change)) change = null;
            string leave = prevDef != null ? KitShared.Get(prevDef, "leave") as string : null;
            if (!string.IsNullOrEmpty(leave) && late > 0 && late >= ClipDuration(u, leave)) leave = null;
            PlayFormTransition(u, change ?? leave);
        }

        /// <summary>
        /// 流形（`token_10030_mlyss_wtrman`）的 combat 覆盖（`render/units.js _formSpec`）：近战 + 被阻挡时
        /// `attack` / `skill.loop` 换成形态的 `combat` 片段（A_Combat / B_Combat）。
        /// </summary>
        Dictionary<string, object> CombatRoles(int id, Dictionary<string, object> formDef, Dictionary<string, object> roles)
        {
            if (roles == null || formDef == null || !_manifoldCombat.Contains(id)) return roles;
            string combat = KitShared.Get(formDef, "combat") as string;
            if (string.IsNullOrEmpty(combat)) return roles;
            var copy = new Dictionary<string, object>(roles, StringComparer.Ordinal)
            {
                ["attack"] = KitShared.M("begin", null, "loop", combat, "end", null),
            };
            if (roles.TryGetValue("skill", out var skv) && skv is Dictionary<string, object> sk)
            {
                var sc = new Dictionary<string, object>(sk, StringComparer.Ordinal) { ["loop"] = combat };
                copy["skill"] = sc;
            }
            return copy;
        }

        /// <summary>`units.js _formSpec().roles`：当前形态的剪辑组（含 combat 覆盖）；没有形态返回 null。</summary>
        Dictionary<string, object> FormSpecRoles(Unit u)
        {
            string form = FormOf(u.id);
            if (form == null) return null;
            var forms = PackForms.FormsFor(VfxUnits.FORMS, SpineIdOf(u));
            if (forms == null || !forms.TryGetValue(form, out var raw) || !(raw is Dictionary<string, object> fd)) return null;
            var roles = KitShared.Get(fd, "roles") as Dictionary<string, object>;
            return CombatRoles(u.id, fd, roles);
        }

        /// <summary>
        /// 流形的复制形态（`render/units.js copyFrom` → `manifold.js`）：`copy` fx 带 `{id, src}`，复制体按**原干员站位**
        /// 换成 Melee / Range 的剪辑组（A_* / B_*）；不是流形就什么都不做。
        /// </summary>
        public void CopyForm(int id, int srcId)
        {
            var u = UnitById(id);
            var src = UnitById(srcId);
            if (u == null || src == null) return;
            var info = Snapshot.UnitInfo(u);
            info["spine"] = FxUnitKey(u);
            if (!Manifold.IsManifold(info)) return;
            string form = Manifold.ManifoldCopyForm(UnitRecord(src));
            if (!string.IsNullOrEmpty(form)) ApplyForm(id, form, null);
        }

        /// <summary>
        /// 流形的攻击形态（`render/units.js _attackForm`）：从 atk 的 kind 反推漏掉的复制（分裂克隆没有 copy 事件：
        /// `none` = 近战 → Melee，别的非空 = 远程 → Range），并跟阻挡切 combat；`late = ∞` 跳过变更片段。
        /// </summary>
        public void AttackForm(int id, string kind)
        {
            var u = UnitById(id);
            if (u == null) return;
            var info = Snapshot.UnitInfo(u);
            info["spine"] = FxUnitKey(u);
            if (!Manifold.IsManifold(info)) return;
            string form = Manifold.ManifoldAttackForm(kind);
            bool combat = kind == "none" && (Snapshot.FlagsOf(u) & Snapshot.UF.BLOCKED) != 0;
            bool changed = combat != _manifoldCombat.Contains(id);
            if (combat) _manifoldCombat.Add(id); else _manifoldCombat.Remove(id);
            if (!string.IsNullOrEmpty(form) && form != FormOf(id))
            {
                // JS `setForm(form, { late: Infinity })`：变更片段已经「播完」，不重播
                ApplyForm(id, form, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["late"] = double.PositiveInfinity,
                });
            }
            else if (changed)
            {
                // 形态没变、只是 combat 开关变了：把当前形态的 roles 重算一遍并就地重放基础动作
                var roles = FormSpecRoles(u);
                if (roles != null) _formRoles[id] = roles; else _formRoles.Remove(id);
                PlayFormTransition(u, null);
            }
        }

        /// <summary>单位当前形态名（`render/units.js` 的 `this.form`；冒烟断言用）。</summary>
        public string FormOfUnit(int id) => FormOf(id);

        /// <summary>形态切换后在原地重摆（`spine.js syncFormPose`）：攻击中按「同一打击帧相对位置」换到新剪辑组，
        /// 眩晕按新剪辑组的 stun / 基础动作重摆（冻结的仍停在那一帧），基础动作直接重放；
        /// 技能起手 / 收尾 / 站姿不重摆（JS 的 mode 不是 attack / stun / base）。潜行形态（`STEALTH_FORMS`）用它。
        /// </summary>
        void SyncFormPose(Unit u)
        {
            if (u == null || _dieAt.ContainsKey(u.id)) return;
            if (!_spines.TryGetValue(u.id, out var animation) || animation == null || animation.state == null) return;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            if (data == null) return;
            // 攻击中：新剪辑组里同一条攻击片段，仍从「同一打击帧」那一侧起播
            if (_attackRest.Contains(u.id) && _attackUntil.TryGetValue(u.id, out var until) && _clock < until)
            {
                var track = animation.state.GetCurrent(0);
                if (track == null || track.Animation == null) return;
                var attack = AttackClip(u, data, out _);
                if (attack == null) return;
                float dur = attack.Duration;
                float oldHit = StrikeTime(u, track.Animation.Name, track.Animation.Duration);
                float hit = StrikeTime(u, attack.Name, dur);
                float start = Mathf.Clamp(track.TrackTime + hit - oldHit, 0f, dur);
                float ts = track.TimeScale > 0f ? track.TimeScale : 1f;
                bool loop = track.Loop;
                animation.state.ClearTracks();
                var next = animation.state.SetAnimation(0, attack, loop);
                if (next != null) { next.TimeScale = ts; next.TrackTime = start; }
                animation.Update(0f);
                animation.LateUpdate();
                _attackUntil[u.id] = _clock + Mathf.Max(0f, dur - start) / ts;
                return;
            }
            // 眩晕：新剪辑组有 stun loop 就用它，否则按新的基础动作重摆（冻结状态保持不变）
            if (_spineStunned.Contains(u.id))
            {
                string loop = RolePart(u, "stun", "loop");
                PlayClip(u, !string.IsNullOrEmpty(loop) ? loop : BaseClipName(u, "idle"), true);
                return;
            }
            if (_skillHeld.Contains(u.id) || _skillBeginUntil.ContainsKey(u.id) || _skillEndUntil.ContainsKey(u.id)) return;
            // 基础动作：按新的剪辑组重放一次
            PlayBase(u, _spineBase.TryGetValue(u.id, out var st) ? st : "idle");
        }

        /// <summary>变形态后播一次过渡片段（没有就直接把当前基础动作按新剪辑组重套）。</summary>
        void PlayFormTransition(Unit u, string clip)
        {
            if (!_spines.TryGetValue(u.id, out var animation) || animation == null || animation.state == null) return;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            if (data == null) return;
            var anim = string.IsNullOrEmpty(clip) ? null : data.FindAnimation(clip);
            if (anim != null)
            {
                animation.state.ClearTracks();
                animation.state.SetAnimation(0, anim, false);
                var next = BaseClipName(u, _spineBase.TryGetValue(u.id, out var st) ? st : "idle");
                if (!string.IsNullOrEmpty(next)) animation.state.AddAnimation(0, next, true, 0);
                animation.Update(0f);
                animation.LateUpdate();
                _attackUntil[u.id] = _clock + anim.Duration;
                _spineBase.Remove(u.id);
                return;
            }
            // 立即生效：不打断攻击 / 技能，只把基础动作按新的剪辑组重播一次
            if (_skillHeld.Contains(u.id)) return;
            if (_attackUntil.TryGetValue(u.id, out var until) && _clock < until) return;
            var state = _spineBase.TryGetValue(u.id, out var baseState) ? baseState : "idle";
            _spineBase.Remove(u.id);
            PlayBase(u, state);
        }

        /// <summary>形态的收尾片段到点了：播一次 `end`，role 落到 `next` 那套（`render/spine.js setForm` 的 endAt）。</summary>
        void TickFormEnd(Unit u)
        {
            if (!_formEndAt.TryGetValue(u.id, out var at)) return;
            if (_clock < at) return;
            _formEndAt.Remove(u.id);
            var forms = PackForms.FormsFor(VfxUnits.FORMS, SpineIdOf(u));
            var cur = FormOf(u.id);
            var def = cur != null && forms != null && forms.TryGetValue(cur, out var raw) ? raw as Dictionary<string, object> : null;
            // 收尾片段属于正在离开的那套，播完再按新角色表重套
            var endClip = KitShared.Get(def, "end") as string;
            if (_formNextName.TryGetValue(u.id, out var nextName))
            {
                _form[u.id] = nextName;
                if (_formNextRoles.TryGetValue(u.id, out var nextRoles)) _formRoles[u.id] = nextRoles;
                else _formRoles.Remove(u.id);
                _formNextName.Remove(u.id);
                _formNextRoles.Remove(u.id);
            }
            PlayFormTransition(u, endClip);
        }

        /// <summary>潜行驱动的形态（`STEALTH_FORMS`：假想敌：骨刺）：跟随快照的潜行位立即切换。</summary>
        void SyncStealthForm(Unit u)
        {
            if (u == null || u.side != "enemy" || !u.alive) return;
            if (!VfxUnits.STEALTH_FORMS.TryGetValue(SpineIdOf(u), out var stealthForm)) return;
            int flags = Snapshot.FlagsOf(u);
            var want = (flags & Snapshot.UF.STEALTH) != 0 ? null : stealthForm;
            if (want != FormOf(u.id))
            {
                ApplyForm(u.id, want);
                // `units.js sync`：潜行位变了立刻按新剪辑组重摆（攻击 / 眩晕 / 基础动作都算）
                SyncFormPose(u);
            }
        }

        /// <summary>
        /// manifest 里某个动作角色的一段片段名（`anims.move.begin|loop|end`）；字符串形式的角色（`idle` / `die` / `deploy`）
        /// 只在 `part == "loop"` 时返回它自己。没有返回 null。
        /// </summary>
        string RolePart(Unit u, string role, string part)
        {
            var anims = AnimsOf(u);
            if (anims == null || !anims.TryGetValue(role, out var v)) return null;
            if (v is string s) return part == "loop" && !string.IsNullOrEmpty(s) ? s : null;
            if (v is Dictionary<string, object> o) return KitShared.Get(o, part) as string;
            return null;
        }

        /// <summary>角色默认片段：优先 `loop`，没有就用 `begin`（字符串角色直接返回自己）。</summary>
        string RoleClip(Unit u, string role)
            => RolePart(u, role, "loop") ?? RolePart(u, role, "begin");

        /// <summary>manifest 里这个单位的技能角色（`anims.skill`：begin / loop / end / idle / via）。</summary>
        Dictionary<string, object> SkillRole(Unit u)
        {
            var anims = AnimsOf(u);
            return anims != null ? KitShared.Get(anims, "skill") as Dictionary<string, object> : null;
        }

        /// <summary>抓 UF.SKILL 的跳变（开始 / 结束各一次），交给 ApplySkillClip。</summary>
        void SyncSkillClip(Unit u)
        {
            if (u == null || !u.alive) return;
            bool on = (Snapshot.FlagsOf(u) & Snapshot.UF.SKILL) != 0;
            bool was = _skillFlag.Contains(u.id);
            if (on == was) return;
            if (on) _skillFlag.Add(u.id); else _skillFlag.Remove(u.id);
            // 眩晕 / 倒地里不切姿态（`spine.js setSkill` 的前两支）：眩晕里开始的技能把起手挂起，离开眩晕再补播；
            // 技能在眩晕里结束就丢掉挂起
            if (_spineStunned.Contains(u.id) || _dieAt.ContainsKey(u.id))
            {
                if (!on) _skillBeginPending.Remove(u.id);
                else if (_spineStunned.Contains(u.id) && SkillLoopHeld(u)) _skillBeginPending.Add(u.id);
                return;
            }
            ApplySkillClip(u, on);
        }

        /// <summary>
        /// 技能动作（`spine.js setSkill(on)`）：有 `begin` 就播一遍再排队（`via != "attack"` 时独立 `idle` 优先，否则 `loop`）；
        /// 没有 `begin`、没有独立 `idle`、有 `loop` 的非攻击技能把 `loop` **整遍播一次**（`skillClipOnce`，至少
        /// `SKILL_CLIP_MIN` 秒）；关：整遍播的窗口里先挂起（`skillEndPending`），否则有 `end` 播一次、没有就回基础动作。
        /// `via == "attack"` 的技能只播 `begin` / `end`（攻击本体交给攻击路径，不占技能持姿）。
        /// </summary>
        void ApplySkillClip(Unit u, bool on)
        {
            var skill = SkillRole(u);
            if (skill == null) return;
            string via = KitShared.Get(skill, "via") as string;
            bool attackSkill = via == "attack";
            string begin = KitShared.Get(skill, "begin") as string;
            string loop = KitShared.Get(skill, "loop") as string;
            string end = KitShared.Get(skill, "end") as string;
            string stance = KitShared.Get(skill, "idle") as string;
            if (!_spines.TryGetValue(u.id, out var animation) || animation == null || animation.state == null) return;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            if (data == null) return;
            if (on)
            {
                _skillEndPending.Remove(u.id);
                _skillClipOnce.Remove(u.id);
                var beginAnim = !string.IsNullOrEmpty(begin) ? data.FindAnimation(begin) : null;
                var loopAnim = !string.IsNullOrEmpty(loop) ? data.FindAnimation(loop) : null;
                var stanceAnim = !attackSkill && !string.IsNullOrEmpty(stance) && stance != loop
                    ? data.FindAnimation(stance) : null;
                if (beginAnim != null)
                {
                    _attackRest.Remove(u.id);
                    animation.state.ClearTracks();
                    animation.state.SetAnimation(0, beginAnim, false);
                    // `spine.js` 的 `next = _skillIdle() || loop`：站姿只在「这次攻击就是技能角色」时才排队
                    string stanceIdle = SkillIdleName(u);
                    var next = (!string.IsNullOrEmpty(stanceIdle) ? data.FindAnimation(stanceIdle) : null) ?? loopAnim;
                    if (next != null) animation.state.AddAnimation(0, next, true, 0);
                    animation.Update(0f);
                    animation.LateUpdate();
                    _skillBeginUntil[u.id] = _clock + beginAnim.Duration;
                }
                else if (stanceAnim == null && loopAnim != null && !attackSkill
                    && loop != RolePart(u, "attack", "loop") && !SkillIsBuffOnly(u))
                {
                    // 没有 begin 也没有独立 idle：这个技能片段本身就是它的动画，整遍播一次（瞬发技能只开一帧）
                    _attackRest.Remove(u.id);
                    animation.state.ClearTracks();
                    animation.state.SetAnimation(0, loopAnim, false);
                    animation.Update(0f);
                    animation.LateUpdate();
                    _skillClipOnce.Add(u.id);
                    SkillOnceClips++;
                    _skillBeginUntil[u.id] = _clock + Math.Max(SKILL_CLIP_MIN, loopAnim.Duration);
                }
                else
                {
                    // `spine.js setSkill` 的最后一支：没有起手就直接回基础动作（技能站姿由 `_idleName` 决定）。
                    // 有独立站姿的技能同样要占住「技能持姿」，攻击才走技能角色（`_attackClip() === sk`）。
                    // 正在攻击的（`mode === 'attack'`）不重播基础动作，等 `RestAfterAttack` 落地。
                    bool inAttack = _attackUntil.TryGetValue(u.id, out var atkUntil) && _clock < atkUntil;
                    if (!attackSkill && stanceAnim != null) _skillHeld.Add(u.id);
                    if (!inAttack)
                    {
                        PlayBase(u, Snapshot.AnimOf(u, Battle != null ? Battle.time : 0) == Snapshot.Anim.MOVE ? "move" : "idle");
                        if (!attackSkill && stanceAnim != null)
                        {
                            _spineBase.Remove(u.id);
                            _attackUntil.Remove(u.id);
                            SpineSkillClips++;
                        }
                    }
                    return;
                }
                if (attackSkill)
                {
                    // 攻击类技能不占持姿：起手窗口里只挡住基础动作（与 `_attackUntil` 同一套），攻击路径照旧
                    if (beginAnim != null) _attackUntil[u.id] = _clock + beginAnim.Duration;
                }
                else
                {
                    _skillHeld.Add(u.id);
                    _spineBase.Remove(u.id);
                    _attackUntil.Remove(u.id);
                }
                SpineSkillClips++;
            }
            else
            {
                // 整遍播的窗口里关掉：等它播完再收（`spine.js setSkill(false)` 的第一支）
                if (_skillClipOnce.Contains(u.id)
                    && _skillBeginUntil.TryGetValue(u.id, out var until) && _clock < until)
                {
                    _skillEndPending.Add(u.id);
                    SkillEndPendingHits++;
                    return;
                }
                _skillClipOnce.Remove(u.id);
                _attackRest.Remove(u.id);
                _spineBase.Remove(u.id);
                var endAnim = !string.IsNullOrEmpty(end) ? data.FindAnimation(end) : null;
                if (endAnim != null)
                {
                    // `end` 的窗口里仍然压着基础动作（`spine.js mode='skillEnd'`），窗口走完在 `UpdateSkillTimers` 里放开
                    animation.state.ClearTracks();
                    animation.state.SetAnimation(0, endAnim, false);
                    animation.Update(0f);
                    animation.LateUpdate();
                    _skillEndUntil[u.id] = _clock + endAnim.Duration;
                    if (attackSkill) _attackUntil[u.id] = _clock + endAnim.Duration;
                }
                else
                {
                    _skillHeld.Remove(u.id);
                    _attackUntil.Remove(u.id);
                    // 技能关掉的落地是当前基础动作（JS `_baseName()`：move 时就是移动循环）
                    string st = Snapshot.AnimOf(u, Battle != null ? Battle.time : 0) == Snapshot.Anim.MOVE ? "move" : "idle";
                    _spineBase[u.id] = st;
                    PlayBase(u, st);
                }
            }
        }

        /// <summary>
        /// 技能起手 / 收尾的时钟（`spine.js update` 的 `skillBegin` / `skillEnd` 两支）：
        /// 起手窗口走完时，技能在自己的片段里关掉了就播 `end`，否则（瞬发 / 没有 loop）回基础动作。
        /// </summary>
        void UpdateSkillTimers(Unit u)
        {
            if (u == null || !u.alive || _dieAt.ContainsKey(u.id) || _spineStunned.Contains(u.id)) return;
            if (_skillBeginUntil.TryGetValue(u.id, out var beginUntil) && _clock >= beginUntil)
            {
                _skillBeginUntil.Remove(u.id);
                bool once = _skillClipOnce.Remove(u.id);
                bool pending = _skillEndPending.Remove(u.id);
                var skill = SkillRole(u);
                string end = KitShared.Get(skill, "end") as string;
                if (pending && AnimationHas(u, end))
                {
                    if (_spines.TryGetValue(u.id, out var animation) && animation != null && animation.state != null)
                    {
                        var clip = animation.Skeleton.Data.FindAnimation(end);
                        animation.state.ClearTracks();
                        animation.state.SetAnimation(0, clip, false);
                        animation.Update(0f);
                        animation.LateUpdate();
                        _skillEndUntil[u.id] = _clock + clip.Duration;
                    }
                    return;
                }
                if (once || pending || !AnimationHas(u, KitShared.Get(skill, "loop") as string))
                {
                    _skillHeld.Remove(u.id);
                    string st = Snapshot.AnimOf(u, Battle != null ? Battle.time : 0) == Snapshot.Anim.MOVE ? "move" : "idle";
                    _spineBase[u.id] = st;
                    PlayBase(u, st);
                }
            }
            if (_skillEndUntil.TryGetValue(u.id, out var endUntil) && _clock >= endUntil)
            {
                _skillEndUntil.Remove(u.id);
                _skillHeld.Remove(u.id);
                string st = Snapshot.AnimOf(u, Battle != null ? Battle.time : 0) == Snapshot.Anim.MOVE ? "move" : "idle";
                _spineBase[u.id] = st;
                PlayBase(u, st);
            }
        }

        /// <summary>`spine.js _skillIsBuffOnly`：技能片段就是 idle（纯增益，不换姿势）。</summary>
        bool SkillIsBuffOnly(Unit u)
        {
            var skill = SkillRole(u);
            return skill != null && (KitShared.Get(skill, "loop") as string) == (KitShared.Get(u != null ? AnimsOf(u) : null, "idle") as string);
        }

        /// <summary>
        /// 切基础动作（只在状态变化时重播）：眩晕 &gt; 移动 &gt; 待机（刚上场是 deploy）。
        /// 眩晕是 spine.js 的独立 mode（`setBase('stun')`）：压过技能持姿与攻击窗口，先 `begin → loop`，
        /// 没有 stun 片段就把骨架冻在当前帧；离开时补播眩晕期间开始的技能起手，否则回基础动作。
        /// 移动用 `Move_Begin → Move_Loop`，停下先播一次 `Move_End` 再进目标动作。
        /// </summary>
        void ApplyBaseClip(Unit u, int anim)
        {
            if (u == null || !u.alive || _dieAt.ContainsKey(u.id)) return;
            int flags = Snapshot.FlagsOf(u);
            bool stunned = anim == Snapshot.Anim.STUN
                || (flags & (Snapshot.UF.STUNNED | Snapshot.UF.FROZEN | Snapshot.UF.SLEEP)) != 0;
            if (stunned)
            {
                if (_spineStunned.Add(u.id)) EnterStun(u);
                return;
            }
            if (_spineStunned.Remove(u.id)) { LeaveStun(u, anim); return; }
            // 攻击窗口走完：先按 `spine.js update` 的 `attack` 支落地（技能 loop / 技能 idle / end / 基础动作）
            if (_attackRest.Contains(u.id)
                && (!_attackUntil.TryGetValue(u.id, out var atkUntil) || _clock >= atkUntil))
            {
                RestAfterAttack(u, anim);
                return;
            }
            if (_skillHeld.Contains(u.id)) return;
            if (_attackUntil.TryGetValue(u.id, out var until) && _clock < until) return;
            ChangeBase(u, anim);
        }

        /// <summary>非眩晕的基础动作切换（idle / move / deploy）。</summary>
        void ChangeBase(Unit u, int anim)
        {
            string state = anim == Snapshot.Anim.MOVE ? "move"
                : anim == Snapshot.Anim.DEPLOY && RoleClip(u, "deploy") != null ? "deploy"
                : "idle";
            bool had = _spineBase.TryGetValue(u.id, out var was);
            if (had && was == state) return;
            _spineBase[u.id] = state;
            SpineBaseSwitches++;
            // 离开移动：先播 Move_End，链到目标动作
            if (had && was == "move" && state == "idle" && PlayMoveEnd(u, state)) return;
            if (state == "move" && PlayMoveBegin(u)) return;
            if (state == "deploy" && PlayOnceThen(u, RoleClip(u, "deploy"), "idle")) return;
            PlayBase(u, state);
        }

        /// <summary>
        /// 进入眩晕（`spine.js _enterStun`）：`roles.stun` 有 loop 就播（有 begin 先播一遍再循环），
        /// 否则 `frozen = true`——骨架停住（`spine.update(0)`）。
        /// </summary>
        void EnterStun(Unit u)
        {
            StunEnters++;
            _spineBase[u.id] = "stun";
            _skillHeld.Remove(u.id);
            _attackUntil.Remove(u.id);
            _attackRest.Remove(u.id);
            var animation = _spines.TryGetValue(u.id, out var a) ? a : null;
            var data = animation != null && animation.Skeleton != null ? animation.Skeleton.Data : null;
            string loop = RolePart(u, "stun", "loop");
            var loopAnim = data != null && !string.IsNullOrEmpty(loop) ? data.FindAnimation(loop) : null;
            if (loopAnim == null)
            {
                FreezeSpine(u);
                return;
            }
            UnfreezeSpine(u);
            string begin = RolePart(u, "stun", "begin");
            var beginAnim = !string.IsNullOrEmpty(begin) && data != null ? data.FindAnimation(begin) : null;
            animation.state.ClearTracks();
            if (beginAnim != null)
            {
                animation.state.SetAnimation(0, beginAnim, false);
                animation.state.AddAnimation(0, loopAnim, true, 0);
            }
            else animation.state.SetAnimation(0, loopAnim, true);
            animation.Update(0f);
            animation.LateUpdate();
        }

        /// <summary>
        /// 离开眩晕（`spine.js _leaveStun`）：眩晕里开始的技能（有独立 begin / loop / end）现在补播一遍起手，
        /// 否则回基础动作；两种情况都先解冻。
        /// </summary>
        void LeaveStun(Unit u, int anim)
        {
            UnfreezeSpine(u);
            if (_skillBeginPending.Remove(u.id) && SkillLoopHeld(u))
            {
                _spineBase.Remove(u.id);
                ApplySkillClip(u, true);
                return;
            }
            string state = anim == Snapshot.Anim.MOVE ? "move" : "idle";
            if (anim == Snapshot.Anim.DEPLOY && RoleClip(u, "deploy") != null) state = "deploy";
            _spineBase[u.id] = state;
            SpineBaseSwitches++;
            PlayBase(u, state);
        }

        /// <summary>骨架冻住 / 解冻（`spine.js` 的 `frozen`：更新时传 0，姿态保持）。</summary>
        void FreezeSpine(Unit u)
        {
            if (u == null) return;
            _spineFrozen.Add(u.id);
            if (_spines.TryGetValue(u.id, out var a) && a != null) a.timeScale = 0f;
        }

        void UnfreezeSpine(Unit u)
        {
            if (u == null) return;
            _spineFrozen.Remove(u.id);
            if (_spines.TryGetValue(u.id, out var a) && a != null) a.timeScale = 1f;
        }

        /// <summary>某个单位身上有没有这个片段。</summary>
        bool AnimationHas(Unit u, string clip)
        {
            if (u == null || string.IsNullOrEmpty(clip)) return false;
            if (!_spines.TryGetValue(u.id, out var a) || a == null || a.Skeleton == null || a.Skeleton.Data == null) return false;
            return a.Skeleton.Data.FindAnimation(clip) != null;
        }

        /// <summary>冒烟探针：直接让某个单位进入 / 离开眩晕（不经过快照 flags，用来验 `roles.stun` 与冻结）。</summary>
        public void StunProbe(int id, bool on)
        {
            var u = UnitById(id);
            if (u == null) return;
            if (on) { if (_spineStunned.Add(id)) EnterStun(u); }
            else if (_spineStunned.Remove(id)) LeaveStun(u, Snapshot.AnimOf(u, Battle != null ? Battle.time : 0));
        }

        /// <summary>冒烟探针：直接切技能态（不经过快照 flags，用来验 `setSkill` 一族）。</summary>
        public void SkillProbe(int id, bool on)
        {
            var u = UnitById(id);
            if (u == null || !u.alive || _dieAt.ContainsKey(id)) return;
            if (on) { if (_skillFlag.Add(id)) ApplySkillClip(u, true); }
            else if (_skillFlag.Remove(id)) ApplySkillClip(u, false);
        }

        /// <summary>冒烟探针：立刻走一次攻击并当场落地（不推进时钟，用来验 `RestAfterAttack` 的分支）。返回落地结果。</summary>
        public string AttackRestProbe(int id)
        {
            var u = UnitById(id);
            if (u == null || !u.alive) return "nounit";
            int n = SpineAttackClips;
            PlayUnitAttack(u);
            if (SpineAttackClips == n) return "noattack";
            if (!_attackRest.Contains(id)) return "norest";
            RestAfterAttack(u, Snapshot.AnimOf(u, Battle != null ? Battle.time : 0));
            return RestKindOf(id) + "/" + RestClipOf(id);
        }

        /// <summary>冒烟探针：技能态的中间量（技能标志 / 技能 idle / 攻击角色 / 持姿）。</summary>
        public string SkillStateReport(int id)
        {
            var u = UnitById(id);
            if (u == null) return "nounit";
            return (_skillFlag.Contains(id) ? "on" : "off")
                + " idle=" + (SkillIdleName(u) ?? "null")
                + " role=" + AttackIsSkillRole(u)
                + " held=" + _skillHeld.Contains(id)
                + " loopHeld=" + SkillLoopHeld(u)
                + " clip=" + SpineClipOf(id);
        }

        /// <summary>这个单位有没有骨架 / 骨架是否冻住（冒烟断言用）。</summary>
        public bool HasSpine(int id) => _spines.ContainsKey(id);
        public bool SpineFrozen(int id) => _spineFrozen.Contains(id);

        /// <summary>
        /// `spine.js _skillLoopHeld`：技能开着、不是 via=attack、begin / loop / end 三个片段都有、
        /// 且没有独立的 skill.idle——这种技能在眩晕里开始时，起手要等眩晕结束再补播。
        /// </summary>
        bool SkillLoopHeld(Unit u)
        {
            var sk = SkillRole(u);
            if (sk == null || !_skillFlag.Contains(u.id)) return false;
            if ((KitShared.Get(sk, "via") as string) == "attack") return false;
            if (!AnimationHas(u, KitShared.Get(sk, "begin") as string)
                || !AnimationHas(u, KitShared.Get(sk, "loop") as string)
                || !AnimationHas(u, KitShared.Get(sk, "end") as string)) return false;
            var idle = KitShared.Get(sk, "idle") as string;
            if (!string.IsNullOrEmpty(idle) && idle != (KitShared.Get(sk, "loop") as string) && AnimationHas(u, idle)) return false;
            return true;
        }

        /// <summary>基础循环（idle / stun；没有片段就退回 idle）。</summary>
        void PlayBase(Unit u, string state) => PlayClip(u, BaseClipName(u, state), true);

        /// <summary>按名字循环 / 播一次一条片段（`spine.js _play`：先清轨再放，播完停在末帧）。</summary>
        bool PlayClip(Unit u, string clip, bool loop)
        {
            if (string.IsNullOrEmpty(clip)) return false;
            if (!_spines.TryGetValue(u.id, out var animation) || animation == null || animation.state == null) return false;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            var anim = data != null ? data.FindAnimation(clip) : null;
            if (anim == null) return false;
            animation.state.ClearTracks();
            animation.state.SetAnimation(0, anim, loop);
            animation.Update(0f);
            animation.LateUpdate();
            return true;
        }

        /// <summary>
        /// 技能自己的站姿（`spine.js _skillIdle`）：技能开着、有独立 `idle`、且这次攻击就是技能角色
        /// （`_attackClip() === sk`）时返回 `idle`，否则 null。
        /// </summary>
        string SkillIdleName(Unit u)
        {
            if (!_skillFlag.Contains(u.id)) return null;
            var sk = SkillRole(u);
            if (sk == null) return null;
            string loop = KitShared.Get(sk, "loop") as string;
            string idle = KitShared.Get(sk, "idle") as string;
            if (string.IsNullOrEmpty(idle) || idle == loop || !AnimationHas(u, idle)) return null;
            return AttackIsSkillRole(u) ? idle : null;
        }

        /// <summary>骨架数据（没有骨架返回 null）。</summary>
        Spine.SkeletonData SpineDataOf(Unit u)
            => u != null && _spines.TryGetValue(u.id, out var a) && a != null && a.Skeleton != null
                ? a.Skeleton.Data : null;

        static readonly Dictionary<string, object> PreserveMode = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["preserve"] = true,
        };

        /// <summary>
        /// 技能形态下的攻击动画键（`render/units.js _acquireSpine` 注入的 `skillAttackMode` → `skillAttack.js`，
        /// 调用已移植的 `VfxSkillAttack.SkillAttackMode`）：只有干员走这条，敌人 / 召唤物 / 装置一律 `{preserve}`；
        /// 结果再叠上 `down = dir === "DOWN"`（攻击键是 `Attack` 时换成 `attackDown`）。
        /// </summary>
        Dictionary<string, object> SkillAttackModeOf(Unit u)
        {
            if (u == null || u.kind != "op") return PreserveMode;
            var info = Snapshot.UnitInfo(u);
            info["spine"] = FxUnitKey(u);
            int slot = SkillSlotOf(u);
            if (slot >= 0) info["skillIndex"] = (double)slot;
            var mode = VfxSkillAttack.SkillAttackMode(FxIndex != null ? FxIndex.Document : null, new VfxSkillAttack.Opts
            {
                info = info,
                rec = UnitRecord(u),
                skillIndex = slot >= 0 ? (double?)slot : null,
            });
            if (mode != null) mode["down"] = u.dir == "DOWN";
            return mode;
        }

        /// <summary>
        /// 这次攻击用的片段是不是技能角色本身（`spine.js _attackClip() === sk`）：与 `_attackClip` 同一条判定——
        /// 技能切到的模式键是 `Attack` / 别的片段时都不是技能角色；模式键等于技能 `loop` 或没有模式映射时按
        /// 「技能开着、有 `loop`、不是 `via: "attack"`、不是纯增益」判。落地时按当前状态重算。
        /// </summary>
        bool AttackIsSkillRole(Unit u)
        {
            if (!_skillFlag.Contains(u.id)) return false;
            var sk = SkillRole(u);
            if (sk == null) return false;
            string loop = KitShared.Get(sk, "loop") as string;
            var data = SpineDataOf(u);
            var mode = SkillAttackModeOf(u);
            string animKey = mode != null ? KitShared.Get(mode, "animKey") as string : null;
            if (!SkillLoopHeld(u, data, sk))
            {
                if (animKey == "Attack") return false;
                if (HasClip(data, animKey)) return animKey == loop;
            }
            if (string.IsNullOrEmpty(loop) || !HasClip(data, loop)) return false;
            if ((KitShared.Get(sk, "via") as string) == "attack") return false;
            if (SkillIsBuffOnly(u)) return false;
            return true;
        }

        /// <summary>
        /// 攻击窗口结束后的落地（`spine.js update` 的 `attack` 支）：持姿技能回 `loop`；`hold: true` 回技能休息姿；
        /// 技能有自己的 `idle` 就回那个 `idle`；否则播一次 `end`（技能的或 `anims.attack` 的）再排基础动作。
        /// </summary>
        void RestAfterAttack(Unit u, int anim)
        {
            if (!_attackRest.Remove(u.id)) return;
            string state = anim == Snapshot.Anim.MOVE ? "move" : "idle";
            var skill = SkillRole(u);
            string loop = skill != null ? KitShared.Get(skill, "loop") as string : null;
            // 1) begin / loop / end 齐全的持姿技能：攻击完回 loop（`_skillLoopHeld` 先判）
            if (SkillLoopHeld(u) && AnimationHas(u, loop))
            {
                if (PlayClip(u, loop, true)) MarkRest(u, "loop", loop);
                return;
            }
            bool skillRole = AttackIsSkillRole(u);
            string skillIdle = SkillIdleName(u);
            // 2) `hold: true`：技能整段期间 loop 就是站姿，每次攻击后回自己的 idle（没有就回 loop）
            if (skillRole && skill != null && KitShared.Get(skill, "hold") is bool hold && hold)
            {
                string target = skillIdle;
                if (string.IsNullOrEmpty(target) && AnimationHas(u, loop)) target = loop;
                if (string.IsNullOrEmpty(target)) target = BaseClipName(u, state);
                if (PlayClip(u, target, true))
                {
                    SpineRestHold++;
                    MarkRest(u, "hold", target);
                    return;
                }
            }
            // 3) 技能有自己的 idle：攻击后回那个 idle（`end` 留给技能结束，不每次播）
            if (skillRole && !string.IsNullOrEmpty(skillIdle))
            {
                string target = BaseClipName(u, state);
                if (PlayClip(u, target, true))
                {
                    SpineRestSkillIdle++;
                    MarkRest(u, "skillIdle", target);
                    return;
                }
            }
            // 4) end 片段：播一遍再排队基础动作（技能角色用技能的 end，普通攻击用 anims.attack.end）
            string endClip = null;
            if (skillRole) endClip = KitShared.Get(skill, "end") as string;
            else if (KitShared.Get(AnimsOf(u), "attack") is Dictionary<string, object> atkRole)
                endClip = KitShared.Get(atkRole, "end") as string;
            if (AnimationHas(u, endClip))
            {
                if (PlayOnceThen(u, endClip, state))
                {
                    _spineBase[u.id] = state;
                    SpineRestEnd++;
                    MarkRest(u, "end", endClip);
                    return;
                }
            }
            // 5) 基础动作
            string baseClip = BaseClipName(u, state);
            PlayClip(u, baseClip, true);
            _spineBase[u.id] = state;
            MarkRest(u, "base", baseClip);
        }

        /// <summary>记录某个单位最近一次攻击落地的种类 / 片段（冒烟断言用）。</summary>
        void MarkRest(Unit u, string kind, string clip)
        {
            _restKind[u.id] = kind;
            _restClip[u.id] = clip;
        }

        /// <summary>某个单位最近一次攻击落地的种类（`loop` / `hold` / `skillIdle` / `end` / `base`）与片段名。</summary>
        public string RestKindOf(int id) => _restKind.TryGetValue(id, out var k) ? k : null;
        public string RestClipOf(int id) => _restClip.TryGetValue(id, out var c) ? c : null;

        /// <summary>冒烟探针：这个单位当前技能自己的 idle（`_skillIdle()`）片段名；没有返回 null。</summary>
        public string SkillIdleClipOf(int id) => SkillIdleName(UnitById(id));

        /// <summary>冒烟探针：这个单位普通攻击的 `end` 片段名（`anims.attack.end`）。</summary>
        public string AttackEndClipOf(int id)
        {
            var u = UnitById(id);
            return u != null && KitShared.Get(AnimsOf(u), "attack") is Dictionary<string, object> atk
                ? KitShared.Get(atk, "end") as string : null;
        }

        /// <summary>某个基础状态该播的片段名（含 idle 回落；`spine.js _idleName`：持姿技能的 loop / 技能自己的 idle 优先）。</summary>
        string BaseClipName(Unit u, string state)
        {
            if (!_spines.TryGetValue(u.id, out var animation) || animation == null) return null;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            // `_idleName()`：持姿技能回 loop；技能开着且有独立 idle → 那个 idle；否则 roles.idle
            string idleClip = null;
            if (_skillFlag.Contains(u.id))
            {
                var sk = SkillRole(u);
                string loop = sk != null ? KitShared.Get(sk, "loop") as string : null;
                string idle = sk != null ? KitShared.Get(sk, "idle") as string : null;
                if (!string.IsNullOrEmpty(loop) && SkillLoopHeld(u) && HasClip(data, loop)) idleClip = loop;
                else if (HasClip(data, idle)) idleClip = idle;
            }
            if (string.IsNullOrEmpty(idleClip)) idleClip = RoleClip(u, "idle");
            // `_baseName()`：移动优先 move.loop（缺片段时退回 idle），其余就是 idle
            string clip = state == "move" ? (RoleClip(u, "move") ?? idleClip) : idleClip;
            if (string.IsNullOrEmpty(clip))
                clip = PortSpine.FirstAnimation(animation.skeletonDataAsset, "Idle", "Default", "idle");
            return data != null && !string.IsNullOrEmpty(clip) && data.FindAnimation(clip) != null ? clip : null;
        }

        /// <summary>播一次 `clip`，再循环 `then` 状态的动作。</summary>
        bool PlayOnceThen(Unit u, string clip, string then)
        {
            if (string.IsNullOrEmpty(clip) || !_spines.TryGetValue(u.id, out var animation)
                || animation == null || animation.state == null) return false;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            if (data == null) return false;
            var once = data.FindAnimation(clip);
            if (once == null) return false;
            animation.state.ClearTracks();
            animation.state.SetAnimation(0, once, false);
            var next = BaseClipName(u, then);
            if (!string.IsNullOrEmpty(next)) animation.state.AddAnimation(0, next, true, 0);
            animation.Update(0f);
            animation.LateUpdate();
            return true;
        }

        /// <summary>进入移动：`Move_Begin` 播一次接 `Move_Loop`（缺 begin 就直接循环）。</summary>
        bool PlayMoveBegin(Unit u)
        {
            var begin = RolePart(u, "move", "begin");
            var loop = RolePart(u, "move", "loop") ?? begin;
            if (string.IsNullOrEmpty(loop) || !_spines.TryGetValue(u.id, out var animation)
                || animation == null || animation.state == null) return false;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            if (data == null || data.FindAnimation(loop) == null) return false;
            animation.state.ClearTracks();
            if (!string.IsNullOrEmpty(begin) && begin != loop && data.FindAnimation(begin) != null)
            {
                animation.state.SetAnimation(0, begin, false);
                animation.state.AddAnimation(0, loop, true, 0);
            }
            else animation.state.SetAnimation(0, loop, true);
            animation.Update(0f);
            animation.LateUpdate();
            return true;
        }

        /// <summary>停下：播一次 `Move_End` 并链到 `then` 的基础动作；这期间不做基础动作切换。</summary>
        bool PlayMoveEnd(Unit u, string then)
        {
            var end = RolePart(u, "move", "end");
            if (string.IsNullOrEmpty(end) || !_spines.TryGetValue(u.id, out var animation)
                || animation == null || animation.state == null) return false;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            var clip = data != null ? data.FindAnimation(end) : null;
            if (clip == null) return false;
            animation.state.ClearTracks();
            animation.state.SetAnimation(0, clip, false);
            var next = BaseClipName(u, then);
            if (!string.IsNullOrEmpty(next)) animation.state.AddAnimation(0, next, true, 0);
            animation.Update(0f);
            animation.LateUpdate();
            _attackUntil[u.id] = _clock + clip.Duration;
            return true;
        }

        /// <summary>方向变了就 Front ⇄ Back 换模型（朝上换 back；敌人 / 召唤物只有一层）。</summary>
        void SyncSpineModel(Unit u)
        {
            if (u == null || !_spines.ContainsKey(u.id)) return;
            if (!Markers.TryGetValue(u.id, out var marker) || marker == null) return;
            if (_spineLayer.TryGetValue(u.id, out var was) && was == SpineLayer(u)) return;
            AttachSpine(u, marker);
        }

        /// <summary>
        /// 倒地：播一次 Die 并停在最后一帧，`_dieDur` 之后标记再消失。
        /// 没有 Die 片段时按 `spine.js die()`：停在 idle 的第一帧（不循环、`timeScale = 0`），连 idle 都没有就冻住。
        /// </summary>
        void StartDie(Unit u)
        {
            float dur = 0.8f;
            _spineStunned.Remove(u.id);
            _skillBeginPending.Remove(u.id);
            _skillBeginUntil.Remove(u.id);
            _skillEndUntil.Remove(u.id);
            _skillClipOnce.Remove(u.id);
            _skillEndPending.Remove(u.id);
            _attackRest.Remove(u.id);
            if (_spines.TryGetValue(u.id, out var animation) && animation != null && animation.state != null
                && animation.Skeleton != null && animation.Skeleton.Data != null)
            {
                var data = animation.Skeleton.Data;
                var die = data.FindAnimation(RoleClip(u, "die") ?? "Die");
                if (die != null)
                {
                    UnfreezeSpine(u);
                    animation.state.ClearTracks();
                    animation.state.SetAnimation(0, die, false);
                    animation.Update(0f);
                    animation.LateUpdate();
                    dur = Mathf.Max(0.3f, die.Duration);
                }
                else
                {
                    string idle = RoleClip(u, "idle")
                        ?? PortSpine.FirstAnimation(animation.skeletonDataAsset, "Idle", "Default", "idle");
                    var idleAnim = !string.IsNullOrEmpty(idle) ? data.FindAnimation(idle) : null;
                    if (idleAnim != null)
                    {
                        animation.state.ClearTracks();
                        animation.state.SetAnimation(0, idleAnim, false);
                        animation.Update(0f);
                        animation.LateUpdate();
                    }
                    FreezeSpine(u);
                }
            }
            _dieAt[u.id] = _clock;
            // 死亡窗口 = clamp(片段长度) + 淡出尾巴（render/units.js `die()`；没有片段时按 0.8 秒）
            _dieDur[u.id] = Mathf.Min(Mathf.Max(dur, 0.35f), DIE_CLIP_MAX) + DIE_FADE_TAIL;
            _skillHeld.Remove(u.id);
            _skillFlag.Remove(u.id);
        }

        /// <summary>复活 / 重新上场：清掉倒地状态，回到 idle（朝向与层在 SyncUnits 里会再同步）。</summary>
        void ReviveSpine(Unit u)
        {
            _dieAt.Remove(u.id);
            _dieDur.Remove(u.id);
            _attackUntil.Remove(u.id);
            _skillHeld.Remove(u.id);
            _skillFlag.Remove(u.id);
            _spineStunned.Remove(u.id);
            _skillBeginPending.Remove(u.id);
            _skillBeginUntil.Remove(u.id);
            _skillEndUntil.Remove(u.id);
            _skillClipOnce.Remove(u.id);
            _skillEndPending.Remove(u.id);
            _attackRest.Remove(u.id);
            UnfreezeSpine(u);
            _spineBase[u.id] = "idle";
            PlayBase(u, "idle");
        }

        /// <summary>普攻是不是「一次攻击整遍播」（`anims.clipPerAttack`，包侧声明；敌人一律如此，见 units.js）。</summary>
        bool ClipPerAttack(Unit u)
        {
            var anims = AnimsOf(u);
            return anims != null && KitShared.Get(anims, "clipPerAttack") is bool b && b;
        }

        /// <summary>
        /// 打击帧（`hits[anim][0]`，夹在 [0, 片段长度]；没有就用片段一半 —— render/spine.js `_hitTime`）。
        /// </summary>
        float StrikeTime(Unit u, string anim, float dur)
        {
            double hit = HitTime(u, anim);
            return hit >= 0 ? Mathf.Clamp((float)hit, 0f, dur) : dur * 0.5f;
        }

        /// <summary>骨架里有没有这条片段（null / 空名算没有）。</summary>
        static bool HasClip(Spine.SkeletonData data, string name)
            => data != null && !string.IsNullOrEmpty(name) && data.FindAnimation(name) != null;

        /// <summary>
        /// 技能站姿的循环（spine.js `_skillLoopHeld`）：begin / loop / end 都在，且没有自己的站姿 `idle`
        /// （`via: "attack"` 的技能不算站姿）。
        /// </summary>
        bool SkillLoopHeld(Unit u, Spine.SkeletonData data, Dictionary<string, object> skill)
        {
            if (skill == null || (KitShared.Get(skill, "via") as string) == "attack") return false;
            string begin = KitShared.Get(skill, "begin") as string;
            string loop = KitShared.Get(skill, "loop") as string;
            string end = KitShared.Get(skill, "end") as string;
            string idle = KitShared.Get(skill, "idle") as string;
            if (!HasClip(data, begin) || !HasClip(data, loop) || !HasClip(data, end)) return false;
            if (!string.IsNullOrEmpty(idle) && idle != loop && HasClip(data, idle)) return false;
            return true;
        }

        /// <summary>
        /// 这一帧用哪条攻击片段（render/spine.js `_attackClip`，按 JS 的判定顺序）：
        /// ① 技能开着且不是持姿：技能切到的模式键（`skillAttackMode`）——`Attack` 用 `anims.attack`（`down` 时
        ///    `attackDown`）、别的键有片段就用它（等于技能 `loop` 时就是技能角色）；
        /// ② begin / loop / end 齐全的持姿技能：优先技能自己的打击片段（`<prefix>_Attack`），循环本身带打击帧就用循环，
        ///    纯持姿（循环没有打击帧）不重拉；
        /// ③ 其余用 `anims.attack`，都没有时退回骨架自己的 `Attack` / `Attack_A`。返回 null 表示这次攻击不动骨架。
        /// `skillRole` = 返回的就是技能角色本身（JS `_attackClip() === sk`），攻击结束的落地据此判 `hold` / 技能 idle / `end`。
        /// </summary>
        Spine.Animation AttackClip(Unit u, Spine.SkeletonData data, out bool skillRole)
        {
            skillRole = false;
            bool skillOn = _skillFlag.Contains(u.id);
            var skill = SkillRole(u);
            var mode = skillOn ? SkillAttackModeOf(u) : null;
            string animKey = mode != null ? KitShared.Get(mode, "animKey") as string : null;
            if (skillOn && !SkillLoopHeld(u, data, skill))
            {
                if (animKey == "Attack")
                {
                    bool down = KitShared.Get(mode, "down") is bool db && db;
                    string atkLoop = down ? RolePart(u, "attackDown", "loop") : RoleClip(u, "attack");
                    if (HasClip(data, atkLoop)) return data.FindAnimation(atkLoop);
                }
                else if (HasClip(data, animKey))
                {
                    // JS：模式键就是技能 loop 时返回技能角色（保住它的 idle / End），否则是一条临时的 loop 片段
                    if (animKey == (KitShared.Get(skill, "loop") as string)) skillRole = true;
                    return data.FindAnimation(animKey);
                }
                // 造型骨架缺官方片段：保留自己的角色（JS 的 [ASSUMED] 注释）
            }
            if (skillOn && skill != null)
            {
                string loop = KitShared.Get(skill, "loop") as string;
                string via = KitShared.Get(skill, "via") as string;
                bool buffOnly = !string.IsNullOrEmpty(loop) && loop == RoleClip(u, "idle");
                if (!string.IsNullOrEmpty(loop) && via != "attack" && !buffOnly && HasClip(data, loop))
                {
                    if (SkillLoopHeld(u, data, skill))
                    {
                        var names = new List<string>();
                        foreach (var a in data.Animations) names.Add(a.Name);
                        string own = PortSpine.SkillOwnAttackName(names,
                            KitShared.Get(skill, "begin") as string, loop,
                            KitShared.Get(skill, "end") as string, KitShared.Get(skill, "idle") as string,
                            n => HitTime(u, n) >= 0);
                        if (own != null) return data.FindAnimation(own);
                        if (HitTime(u, loop) >= 0) { skillRole = true; return data.FindAnimation(loop); }
                        return null;
                    }
                    skillRole = true;   // JS `return sk`：技能角色整体当攻击片段
                    return data.FindAnimation(loop);
                }
            }
            string name = RoleClip(u, "attack");
            var clip = !string.IsNullOrEmpty(name) ? data.FindAnimation(name) : null;
            return clip ?? data.FindAnimation("Attack") ?? data.FindAnimation("Attack_A");
        }

        /// <summary>
        /// 攻击动作（render/spine.js 的 `attack()`）：从**打击帧**起播、按攻击节奏压/拉，站台窗口到片段剩余部分走完
        /// （一次攻击整遍播的单位从第 0 帧播完整条，见 `PortSpine.PlanAttack`）。窗口走完由 `RestAfterAttack`
        /// 落地（技能 loop / 技能 idle / `end` / 基础动作）。
        /// </summary>
        public void PlayUnitAttack(Unit u, Unit target = null)
        {
            if (u == null || !u.alive) return;
            // units.js `onAttack` 的前两段：敌人按目标方向转身（|dx| > 0.1），并记下朝目标的攻击前冲
            // （`lungeDir` / `lunge = 1`；装置没有这一段，走 DeviceView.onAttack）
            if (target != null && u.kind != "device")
            {
                if (u.side == "enemy")
                {
                    double dx = target.x - u.x;
                    if (Math.Abs(dx) > 0.1)
                    {
                        int sign = dx < 0 ? -1 : 1;
                        _spineFacing[u.id] = sign;
                        ApplySpineFacing(u, sign);
                    }
                }
                double ddx = target.x - u.x, ddy = target.y - u.y;
                double len = Math.Sqrt(ddx * ddx + ddy * ddy);
                if (len <= 0) len = 1;
                _lungeDir[u.id] = (ddx / len, ddy / len);
                _lunge[u.id] = 1;
            }
            if (_dieAt.ContainsKey(u.id)) return;
            // 眩晕 / 冻结 / 睡眠里不重拉攻击（spine.js `attack()` 在 `mode === 'stun'` 时直接返回）
            if (_spineBase.TryGetValue(u.id, out var baseState) && baseState == "stun") return;
            if (!_spines.TryGetValue(u.id, out var animation) || animation.state == null) return;
            var data = animation.Skeleton != null ? animation.Skeleton.Data : null;
            if (data == null) return;
            var attack = AttackClip(u, data, out _);
            if (attack == null) return;
            float loopDur = attack.Duration;
            float hit = StrikeTime(u, attack.Name, loopDur);
            bool per = u.side == "enemy" || ClipPerAttack(u);
            var plan = PortSpine.PlanAttack(loopDur, hit, (float)(u.s != null ? u.s.interval : 0),
                per, per && u.side != "enemy");
            animation.state.ClearTracks();
            var track = animation.state.SetAnimation(0, attack, false);
            if (track != null)
            {
                track.TimeScale = plan.ts;
                if (plan.start > 0f) track.TrackTime = plan.start;
            }
            // 打击帧姿态（JS `strikePose` → `_hitTime`）：弹道从这里离开枪口
            var boneView = BoneView(u.id);
            if (boneView != null) boneView.SetStrike(attack.Name, hit);
            animation.Update(0f);
            animation.LateUpdate();
            _attackUntil[u.id] = _clock + plan.window;
            _attackRest.Add(u.id);     // 窗口走完由 RestAfterAttack 落地（JS 不预排下一条片段）
            _spineBase.Remove(u.id);   // 攻击播完后按快照重新套一次基础动作
            SpineAttackClips++;
            if (plan.whole) SpineAttackWhole++;
            else SpineAttackFromHit++;
        }

        /// <summary>战斗通用音效（`audio.sfx.battle[key]`）。</summary>
        public void PlayBattleSfx(string key)
        {
            if (_audio == null) return;
            _audio.PlaySfx(PortAudio.SfxBattle(_tables, key));
        }

        /// <summary>棋子的出售价（chess 记录的 `sellPrice`；HUD 的「+N」）。</summary>
        public int SellPrice(Unit u)
        {
            var rec = u != null ? TableRecord("chess", u.defId) : null;
            return Math.Max(0, (int)Math.Floor(KitShared.Num(KitShared.Get(rec, "sellPrice"), 0)));
        }

        /// <summary>单位图标的素材（干员头像 / 召唤物头像 / 敌人图标）；没有资源树时返回 null（退回色块）。</summary>
        public Sprite UnitIcon(Unit u)
        {
            if (u == null || _tables == null || !_tables.TryGetValue("assets", out var a)
                || !(a is Dictionary<string, object> assets)) return null;
            string url;
            if (u.side == "enemy") url = AssetUrls.EnemyIconUrl(assets, u.defId);
            else if (u.kind == "token") url = AssetUrls.TokenAvatarUrl(assets, u.defId);
            else url = AssetUrls.ChessAvatarUrl(assets, TableRecord("chess", u.defId));
            return PortAssets.SpriteOf(url);
        }

        /// <summary>`Placement.PiecePosition` / `TileAllows` 需要一个只有部署集合与查表回调的最小上下文。</summary>
        void BuildPlacementCtx()
        {
            _placeCtx = new PlacementCtx
            {
                deploy = _deploySets,
                field = "normal",
                getChess = id => TableRecord("chess", id),
                getToken = id => TableRecord("tokens", id),
                getItem = _ => null,
                getEffect = _ => null,
            };
        }

        Dictionary<string, object> TableRecord(string table, object id)
            => _tables != null && id is string s
               && _tables.TryGetValue(table, out var t) && t is Dictionary<string, object> d
               && d.TryGetValue(s, out var rec) ? rec as Dictionary<string, object> : null;

        /// <summary>准备阶段：所有干员先进手牌，等玩家摆放（`StartBattle` 时未摆的按 spec 原位自动上场）。</summary>
        void PrepareHand()
        {
            foreach (var u in Battle.allyUnits) u.deferDeploy = true;
            RefreshHand();
        }

        /// <summary>重算手牌（未上场的干员）。</summary>
        public void RefreshHand()
        {
            Hand.Clear();
            if (Battle == null) return;
            foreach (var u in Battle.allyUnits)
                if (u.kind == "op" && !u.deployed && !_sold.Contains(u.id)) Hand.Add(u);
            if (HandUnit == null || !Hand.Contains(HandUnit)) HandUnit = Hand.Count > 0 ? Hand[0] : null;
        }

        /// <summary>准备阶段把手牌选中项与相邻槽位交换（整备区排序；[ / ]）。</summary>
        public bool MoveHand(int delta)
        {
            if (!PrepActive || HandUnit == null) return false;
            int i = Hand.IndexOf(HandUnit);
            int j = i + delta;
            if (i < 0 || j < 0 || j >= Hand.Count) return false;
            Hand[i] = Hand[j];
            Hand[j] = HandUnit;
            return true;
        }

        /// <summary>Tab 轮换手牌选中项。</summary>
        public void CycleHand(int delta)
        {
            Selected = null;   // 轮换手牌时不再沿用场上选中
            if (Hand.Count == 0) { HandUnit = null; return; }
            int i = HandUnit != null ? Hand.IndexOf(HandUnit) : -1;
            i = ((i + delta) % Hand.Count + Hand.Count) % Hand.Count;
            HandUnit = Hand[i];
        }

        /// <summary>手牌干员的部署位（`MELEE` / `RANGED` / `ALL` / `HIGH`），HUD 与合法性判定共用。</summary>
        public string HandPosition(Unit u)
            => u == null || _placeCtx == null ? null : Placement.PiecePosition(_placeCtx, PieceOf(u));

        static Dictionary<string, object> PieceOf(Unit u)
            => KitShared.M("kind", u.kind == "token" ? "token" : "chess", "id", u.defId);

        /// <summary>该格能不能放下当前选中的手牌干员（`Placement.TileAllows`）。</summary>
        public bool CanDeployAt(int row, int col)
            => PrepActive && HandUnit != null && _placeCtx != null
               && Placement.TileAllows(_placeCtx, PieceOf(HandUnit), row, col);

        /// <summary>把当前选中的手牌干员放到 (row, col)；不合法 / 被占 / 超出部署上限都返回 false。</summary>
        public bool TryDeployAt(int row, int col)
        {
            var u = HandUnit;
            if (!PrepActive || u == null || !CanDeployAt(row, col)) return false;
            if (u.kind == "op" && DeployedCount >= deployCap) return false;
            bool ok = Battle.Deploy(u, new DeployOpts
            {
                tile = new List<object> { (double)row, (double)col },
            });
            if (!ok) return false;
            Hand.Remove(u);
            HandUnit = Hand.Count > 0 ? Hand[0] : null;
            SyncUnits();
            return true;
        }

        /// <summary>准备阶段把选中的已上场干员撤回到手牌（右键）；撤销本次部署的落地状态。</summary>
        public bool WithdrawSelected() => WithdrawUnit(PrepActive ? SelectedUnit : null);

        /// <summary>把某个已上场干员撤回到手牌（拖到整备区 / X 键）。</summary>
        public bool WithdrawUnit(Unit u)
        {
            if (!PrepActive || u == null || !u.deployed || u.kind != "op") return false;
            Battle.Retreat(u, "retreat");
            if (u.alive || u.deployed) return false;
            // 准备阶段没有“再部署计时”：撤回的人直接回手牌，等玩家重新摆
            u.respawnAt = double.PositiveInfinity;
            u.deferDeploy = true;
            if (!Hand.Contains(u)) Hand.Add(u);
            if (HandUnit == null) HandUnit = u;
            Selected = null;
            SyncUnits();
            return true;
        }

        /// <summary>
        /// 准备阶段卖掉选中的已上场干员（G）：棋子离场（不进手牌、不再上场），按数据里的 `sellPrice` 加金币。
        /// </summary>
        public int SellSelected()
        {
            LastSellPrice = 0;
            var u = PrepActive ? SelectedUnit : null;
            if (u == null || !u.deployed || u.kind != "op") return 0;
            var rec = TableRecord("chess", u.defId);
            int price = Math.Max(0, (int)Math.Floor(KitShared.Num(KitShared.Get(rec, "sellPrice"), 0)));
            Battle.Retreat(u, "retreat");
            if (u.alive || u.deployed) return 0;
            u.respawnAt = double.PositiveInfinity;
            u.deferDeploy = true;
            _sold.Add(u.id);
            gold += price;
            LastSellPrice = price;
            Selected = null;
            SyncUnits();
            return price;
        }

        /// <summary>货架上第 idx 件的名字（HUD 用）。</summary>
        public string OfferName(int idx)
        {
            if (idx < 0 || idx >= ShopOffers.Count) return "";
            var name = Convert.ToString(KitShared.Get(TableRecord("chess", ShopOffers[idx]), "name"));
            return string.IsNullOrEmpty(name) ? ShopOffers[idx] : name;
        }

        /// <summary>货架上第 idx 件的价格（数据里的 `price`）。</summary>
        public int OfferPrice(int idx)
        {
            if (idx < 0 || idx >= ShopOffers.Count) return 0;
            return Math.Max(0, (int)Math.Floor(KitShared.Num(
                KitShared.Get(TableRecord("chess", ShopOffers[idx]), "price"), 0)));
        }

        /// <summary>当前商店等级的干员货位数（官方缺省 shopSlots：1 级 3，2–3 级 4，4–6 级 5）。</summary>
        public int ShopSlotCount => shopLevel <= 1 ? 3 : shopLevel <= 3 ? 4 : 5;

        /// <summary>按 `shopSortId` 顺序从当前等级可买的棋子里补满货位（确定性，不用战斗 RNG）。</summary>
        public void FillShop()
        {
            ShopOffers.Clear();
            var pool = ShopPool();
            if (pool.Count == 0) return;
            int n = Math.Min(ShopSlotCount, pool.Count);
            for (int i = 0; i < n; i++)
            {
                ShopOffers.Add(pool[_shopCursor % pool.Count]);
                _shopCursor++;
            }
        }

        List<string> ShopPool()
        {
            var outp = new List<string>();
            if (_tables == null || !_tables.TryGetValue("chess", out var t)
                || !(t is Dictionary<string, object> chess)) return outp;
            var rows = new List<Dictionary<string, object>>();
            foreach (var kv in chess)
            {
                if (!(kv.Value is Dictionary<string, object> r)) continue;
                if (Json.Truthy(KitShared.Get(r, "isHidden")) || Json.Truthy(KitShared.Get(r, "isGolden"))) continue;
                if (KitShared.Get(r, "visible") is bool vis && !vis) continue;
                if (KitShared.Num(KitShared.Get(r, "tier"), 99) > shopLevel) continue;
                rows.Add(r);
            }
            rows.Sort((a, b) =>
            {
                int c = KitShared.Num(KitShared.Get(a, "shopSortId"), 0)
                    .CompareTo(KitShared.Num(KitShared.Get(b, "shopSortId"), 0));
                return c != 0 ? c : string.CompareOrdinal(
                    Convert.ToString(KitShared.Get(a, "chessId")), Convert.ToString(KitShared.Get(b, "chessId")));
            });
            foreach (var r in rows) outp.Add(Convert.ToString(KitShared.Get(r, "chessId")));
            return outp;
        }

        /// <summary>花 `shopRefreshCost` 金币刷新货架（准备阶段）。</summary>
        public bool RefreshShop()
        {
            if (!PrepActive || gold < shopRefreshCost) return false;
            gold -= shopRefreshCost;
            FillShop();
            return true;
        }

        /// <summary>商店最高等级（`config.maxShopLevel` 的官方缺省值）。</summary>
        public const int SHOP_MAX_LEVEL = 6;

        /// <summary>升到下一级的金币价（官方缺省 `upgradePrices`：5 / 8 / 11 / 12 / 13）。</summary>
        static readonly int[] SHOP_UPGRADE_PRICES = { 5, 8, 11, 12, 13 };

        /// <summary>升到下一级的价格；满级返回 0。</summary>
        public int UpgradeShopPrice
            => shopLevel >= SHOP_MAX_LEVEL ? 0 : SHOP_UPGRADE_PRICES[Math.Min(shopLevel - 1, SHOP_UPGRADE_PRICES.Length - 1)];

        /// <summary>花 `UpgradeShopPrice` 升一级商店并重摇货架（准备阶段；本地简化层）。</summary>
        public bool LevelUpShop()
        {
            if (!PrepActive || shopLevel >= SHOP_MAX_LEVEL) return false;
            int price = UpgradeShopPrice;
            if (gold < price) return false;
            gold -= price;
            shopLevel++;
            FillShop();
            return true;
        }

        /// <summary>买下货位 idx 的棋子（自动合并同 id 的两个基础复制品）。</summary>
        public bool BuyOffer(int idx)
        {
            if (!PrepActive || idx < 0 || idx >= ShopOffers.Count) return false;
            if (gold < OfferPrice(idx)) return false;
            if (BuyChess(ShopOffers[idx]) == null) return false;
            ShopOffers.RemoveAt(idx);
            return true;
        }

        /// <summary>
        /// 花数据里的 `price` 买一个指定棋子进手牌；手牌里已有同 id 的基础复制品时，
        /// 两个复制品合成 `upgradeChessId`（精锐）并返回它（自动棋的正常合成规则）。
        /// </summary>
        public Unit BuyChess(string chessId)
        {
            if (!PrepActive || string.IsNullOrEmpty(chessId) || Hand.Count >= 8) return null;
            var rec = TableRecord("chess", chessId);
            if (rec == null) return null;
            int price = Math.Max(0, (int)Math.Floor(KitShared.Num(KitShared.Get(rec, "price"), 0)));
            if (gold < price) return null;
            var u = ShopCreate(chessId);
            if (u == null) return null;
            gold -= price;
            Hand.Add(u);
            if (HandUnit == null) HandUnit = u;
            var merged = TryMergeCopy(u);
            SyncUnits();
            return merged ?? u;
        }

        /// <summary>按 chessId 在场上侧建一个待部署的干员（不扣钱、不进手牌）。</summary>
        Unit ShopCreate(string chessId)
        {
            var ps = Battle != null && Battle.players.Count > 0 ? Battle.players[0] : null;
            if (ps == null) return null;
            var u = Battle.CreateAllyFromInput(ps, KitShared.M(
                "chessId", chessId, "uid", "shop_" + (++_shopSeq),
                "row", 0.0, "col", 0.0, "dir", "RIGHT"));
            if (u == null) return null;
            u.deferDeploy = true;
            _shopUnits.Add(u.id);
            return u;
        }

        /// <summary>手牌里两份同 id 基础复制品 → 一份精锐（`upgradeChessId`）；不适用返回 null。</summary>
        Unit TryMergeCopy(Unit u)
        {
            var rec = TableRecord("chess", u.defId);
            var goldenId = Convert.ToString(KitShared.Get(rec, "upgradeChessId"));
            if (string.IsNullOrEmpty(goldenId) || goldenId == u.defId) return null;
            Unit other = null;
            foreach (var h in Hand)
                if (h != u && h.kind == "op" && h.defId == u.defId && !h.deployed) { other = h; break; }
            if (other == null) return null;
            Hand.Remove(other);
            Hand.Remove(u);
            _sold.Add(other.id);
            _sold.Add(u.id);
            other.deferDeploy = true;
            u.deferDeploy = true;
            var g = ShopCreate(goldenId);
            if (g == null) return null;
            Hand.Add(g);
            if (HandUnit == null || HandUnit == u || HandUnit == other) HandUnit = g;
            return g;
        }

        /// <summary>建立准备阶段的指针状态机（`render/drag.js`）：悬停 / 点击 / 右键详情 / 拖拽落子。</summary>
        void BuildDragController()
        {
            DragCtl = Drag.CreateDragController(new DragHooks
            {
                hitPiece = (x, y) =>
                {
                    var pick = PickAt(new Vector2((float)x, (float)y));
                    var u = pick != null ? UnitById(Convert.ToInt32(pick.id)) : null;
                    if (u == null || !u.deployed) return null;
                    return KitShared.M("uid", (double)u.id, "area", "board",
                        "row", (double)u.tileR, "col", (double)u.tileC,
                        "kind", u.kind, "side", u.side, "draggable", u.side == "ally");
                },
                pickTile = (x, y) =>
                {
                    PickAt(new Vector2((float)x, (float)y));
                    return HoverGround != null
                        ? KitShared.M("row", (double)HoverGround.row, "col", (double)HoverGround.col) : null;
                },
                canPlace = (piece, row, col, target) =>
                {
                    var u = piece != null && piece.TryGetValue("uid", out var idv)
                        ? UnitById(Convert.ToInt32(idv)) : null;
                    return u != null && CanMoveTo(u, (int)Math.Round(row), (int)Math.Round(col));
                },
                emit = OnDragEvent,
            });
        }

        /// <summary>drag.js 事件的接线：点击/右键 = 选中，落子 = 场上移动或撤回手牌。</summary>
        void OnDragEvent(string name, Dictionary<string, object> payload)
        {
            if (name == "pieceClick" || name == "pieceDetail")
            {
                var uid = payload != null && payload.TryGetValue("uid", out var idv) ? idv : null;
                if (uid == null) { Selected = null; return; }
                var u = UnitById(Convert.ToInt32(uid));
                if (u != null) Selected = new PickUnit { id = u.id, x = u.x, y = u.y };
            }
            else if (name == "pieceDrop")
            {
                var uid = payload != null && payload.TryGetValue("uid", out var idv) ? idv : null;
                var target = payload != null ? KitShared.Get(payload, "target") as Dictionary<string, object> : null;
                var u = uid != null ? UnitById(Convert.ToInt32(uid)) : null;
                if (u == null || target == null) return;
                var area = Convert.ToString(KitShared.Get(target, "area"));
                if (area == "board")
                    MoveDeployed(u, (int)Math.Round(KitShared.Num(KitShared.Get(target, "row"), 0)),
                        (int)Math.Round(KitShared.Num(KitShared.Get(target, "col"), 0)));
                else if (area == "hand")
                    WithdrawUnit(u);
            }
        }

        /// <summary>准备阶段把一个已上场干员挪到 (row, col)（拖拽落子）：先离场再部署。</summary>
        public bool MoveDeployed(Unit u, int row, int col)
        {
            if (!CanMoveTo(u, row, col)) return false;
            if (u.tileR == row && u.tileC == col) return true;   // 自己的格：原地不动（朝向由方向键）
            var dir = u.dir;
            Battle.Retreat(u, "retreat");
            if (u.alive || u.deployed) return false;
            u.dir = dir;
            bool ok = Battle.Deploy(u, new DeployOpts { tile = new List<object> { (double)row, (double)col } });
            if (!ok)
            {
                u.respawnAt = double.PositiveInfinity;
                u.deferDeploy = true;
                if (!Hand.Contains(u)) Hand.Add(u);
                if (HandUnit == null) HandUnit = u;
            }
            SyncUnits();
            return ok;
        }

        /// <summary>准备阶段该干员能否挪到这一格（部署区位 + 没被别的己方干员占着）。</summary>
        public bool CanMoveTo(Unit u, int row, int col)
        {
            if (!PrepActive || u == null || !u.deployed || u.kind != "op" || _placeCtx == null) return false;
            if (u.tileR == row && u.tileC == col) return true;
            if (!Placement.TileAllows(_placeCtx, PieceOf(u), row, col)) return false;
            foreach (var o in Battle.units)
                if (o != u && o.alive && o.deployed && o.side == "ally" && o.tileR == row && o.tileC == col)
                    return false;
            return true;
        }

        /// <summary>准备阶段旋转手牌 / 选中单位的朝向（方向键）；已上场的单位会顺带重算攻击范围。</summary>
        public bool RotateFacing(string dir)
        {
            // 选中的场上单位优先（选中后方向键转它），否则转手牌里的当前项
            var u = PrepActive ? (SelectedUnit ?? HandUnit) : null;
            if (u == null || string.IsNullOrEmpty(dir)) return false;
            var d = Dir.Norm(dir, null);
            if (d == null || d == u.dir) return false;
            u.dir = d;
            if (u.deployed) Battle.RefreshRangeUnchecked(u);
            return true;
        }

        /// <summary>
        /// 手牌 / 选中单位站在 (row, col) 时的作用范围格（`Facing.PreviewGrid` + `Facing.RangeTiles`，含朝向旋转）。
        /// </summary>
        public List<object> RangeCells(int row, int col, Unit u = null)
        {
            u = u ?? SelectedUnit ?? HandUnit;
            if (u == null || _placeCtx == null) return null;
            var lookups = new FacingLookups
            {
                getChess = id => TableRecord("chess", id),
                getToken = id => TableRecord("tokens", id),
                getItem = _ => null,
            };
            var grid = Facing.PreviewGrid(lookups, PieceOf(u));
            if (grid == null || grid.Count == 0) return null;
            var cells = Facing.RangeTiles(grid, row, col, u.dir);
            // 已部署干员的复合范围（祥子「毋畏遗忘」把其他成员基础范围并进 extraRangeKeys）：
            // 详情卡 / 选中高亮也画出来，否则只看得见定义表里的基础网格。
            if (u.deployed && u.extraRangeKeys != null && u.extraRangeKeys.Count > 0)
            {
                var seen = new HashSet<string>();
                foreach (var raw in cells)
                    if (raw is List<object> rc && rc.Count >= 2)
                        seen.Add((double)rc[0] + "," + (double)rc[1]);
                foreach (var k in u.extraRangeKeys)
                {
                    int rr = k / Constants.COLS, cc = k % Constants.COLS;
                    if (seen.Add(rr + "," + cc)) cells.Add(new List<object> { (double)rr, (double)cc });
                }
            }
            return cells;
        }

        /// <summary>
        /// 重画攻击范围预览（同一批格不会重建 mesh）。row &lt; 0 时清空。
        /// 默认是准备阶段的旋转预览（`ui/facingWheel.js` 的 `FACING_STYLE`，fill 0.36 / line 1.0）。
        /// </summary>
        public void RefreshRangePreview(int row, int col, Unit u = null) => RefreshRangePreview(row, col, u, true);

        /// <summary>选中单位 / 详情卡片的范围（`screens/game/marks.js` 的 `SEL_RANGE`，fill 0.30 / line 0.95）。</summary>
        public void RefreshUnitRange(int row, int col, Unit u) => RefreshRangePreview(row, col, u, false);

        void RefreshRangePreview(int row, int col, Unit u, bool facing)
        {
            if (_rangeRoot == null)
            {
                _rangeRoot = new GameObject("RangePreview").transform;
                _rangeRoot.SetParent(transform, false);
            }
            var cells = row < 0 || col < 0 ? null : RangeCells(row, col, u);
            var sb = new System.Text.StringBuilder();
            sb.Append(facing ? "f|" : "s|");
            sb.Append((u ?? SelectedUnit ?? HandUnit) is Unit su2 ? Convert.ToString(su2.id) : "-").Append('|');
            if (cells != null)
                foreach (var raw in cells)
                    if (raw is List<object> rc && rc.Count >= 2) sb.Append((double)rc[0]).Append(',').Append((double)rc[1]).Append(';');
            var key = sb.ToString();
            if (key == _rangeKey) return;
            _rangeKey = key;
            for (int i = _rangeRoot.childCount - 1; i >= 0; i--) Destroy(_rangeRoot.GetChild(i).gameObject);
            RangePreviewCount = 0;
            if (cells == null || cells.Count == 0) return;
            RangePreviewCount = facing
                ? PortBoard3D.BuildFacingPreview(cells, (r, c) => (float)HeightAt(r, c), _rangeRoot, ViewCamera, ViewHeight)
                : PortBoard3D.BuildRangePreview(cells, (r, c) => (float)HeightAt(r, c), _rangeRoot, ViewCamera, ViewHeight);
        }

        /// <summary>准备阶段：把当前手牌干员的所有合法格高亮出来（同一批格不会重建 mesh）。</summary>
        public void RefreshDeployHighlight()
        {
            if (_deployRoot == null)
            {
                _deployRoot = new GameObject("DeployHighlight").transform;
                _deployRoot.SetParent(transform, false);
            }
            var u = PrepActive ? HandUnit : null;
            var cells = new List<object>();
            if (u != null && DeployedCount < deployCap)
                for (int r = 0; r < BoardRows; r++)
                    for (int c = 0; c < BoardCols; c++)
                        if (CanDeployAt(r, c)) cells.Add(new List<object> { (double)r, (double)c });
            var sb = new System.Text.StringBuilder();
            sb.Append(u != null ? Convert.ToString(u.id) : "-").Append('|');
            foreach (var raw in cells)
                if (raw is List<object> rc && rc.Count >= 2) sb.Append((double)rc[0]).Append(',').Append((double)rc[1]).Append(';');
            var key = sb.ToString();
            if (key == _deployKey) return;
            _deployKey = key;
            for (int i = _deployRoot.childCount - 1; i >= 0; i--) Destroy(_deployRoot.GetChild(i).gameObject);
            DeployHighlightCount = 0;
            if (cells.Count == 0) return;
            DeployHighlightCount = PortBoard3D.BuildDeployHighlight(cells, (r, c) => (float)HeightAt(r, c), _deployRoot,
                ViewCamera, ViewHeight);
        }

        /// <summary>结束准备阶段：没摆的干员按 spec 的原位自动上场，然后开战。</summary>
        public void StartBattle()
        {
            if (Battle == null || Battle.started) return;
            // 卖掉的不复活；商店买的没摆就不自动上场（没有 spec 原位）
            foreach (var u in Battle.allyUnits)
                if (!_sold.Contains(u.id) && !_shopUnits.Contains(u.id)) u.deferDeploy = false;
            Hand.Clear();
            HandUnit = null;
            Battle.Start();
            // 开战：矩形内的静态箱子交给装置单位画（JS `setBattleRect`）；pen 的预览棋子只在准备阶段显示
            if (_battleCrates != null) _battleCrates.SetActive(false);
            SetPenVisible(false);
            PlayMusic(BossLike ? "boss" : Battle.kind == "unite" ? "unite" : "combat");
            if (DragCtl != null) { DragCtl.Reset(); DragCtl.SetEditable(false); }
            var from = Proj;
            ViewKind = BattleViewKind();
            // 官方场景的分区跟着取景走（JS `setArea`）：准备场 → 战斗场（boss / 联防 各自换半场）
            if (_sceneRoot != null && SceneKind != ViewKind)
            {
                BuildSceneMeshes(ViewKind);
                Board = PortBoard3D.LastSceneGrid;
            }
            SetViewport(ViewWidth, ViewHeight);
            BeginCameraLerp(from);
            PushSnapshot();
            SampleSnapshot();
            SyncUnits();
        }

        /// <summary>取景种类：准备阶段用 `prep`（自己的整备区），开战后用这一场的战斗种类。</summary>
        string BattleViewKind()
        {
            if (Battle != null && !Battle.started && prepMode) return "prep";
            return Battle != null ? Battle.kind ?? (KitShared.Get(CurrentSpec, "kind") as string) ?? "normal"
                : (KitShared.Get(CurrentSpec, "kind") as string) ?? "normal";
        }

        /// <summary>这一场的开战矩形（shared/constants.js GEO.NORMAL_RECT 一族；spec 里给了 rect 就用它）。</summary>
        Stronghold.Sim.Rect BattleRectOf()
        {
            if (KitShared.Get(CurrentSpec, "rect") is Dictionary<string, object> rd) return Projection.NormRect(rd);
            var kind = KitShared.Get(CurrentSpec, "kind") as string ?? "normal";
            if (kind == "boss" || kind == "hidden") return Geo.BOSS_RECT;
            if (kind == "unite") return Geo.UNITE_RECT;
            return Geo.NORMAL_RECT;
        }

        /// <summary>
        /// 这一场的 BattleSpec：内联 JSON → StreamingAssets 的 spec.json → 演示波次（同一份 `Spec.BuildBattleSpec`）。
        /// </summary>
        Dictionary<string, object> ResolveSpec()
        {
            if (!string.IsNullOrEmpty(specJson))
            {
                SpecSource = "inline";
                return (Dictionary<string, object>)Json.Parse(specJson);
            }
            var path = Path.Combine(PortData.StreamingDir, "spec.json");
            if (File.Exists(path))
            {
                SpecSource = "file";
                return (Dictionary<string, object>)Json.Parse(File.ReadAllText(path));
            }
            SpecSource = "demo";
            return PortDemoSpec.BuildWaves(_tables);
        }

        void FixedUpdate()
        {
            if (Battle == null || !autoRun || paused) return;
            Tick(Time.fixedDeltaTime);
        }

        /// <summary>按墙钟秒数推进模拟（内部换算成整 TICK，保证与 Node 完全相同的步进序列）。</summary>
        public void Tick(double dt)
        {
            // 准备阶段不推进模拟（开战由 StartBattle 触发）
            if (Battle == null || Battle.finished || !Battle.started) return;
            _acc += dt * speed;
            int guard = 0;
            while (_acc >= Constants.TICK && !Battle.finished && guard++ < 600)
            {
                _acc -= Constants.TICK;
                Battle.Step();
            }
            _clock += dt;
            _snapAcc += dt;
            if (_snapAcc >= SNAPSHOT_DT)
            {
                _snapAcc %= SNAPSHOT_DT;
                PushSnapshot();
            }
            SampleSnapshot();
            SyncUnits();
            SyncProjectiles();
            if (Fx != null)
            {
                Fx.Consume();
                Fx.Advance((float)dt);
            }
            if (OfficialFx != null) OfficialFx.Sync((float)dt);
            if (_snow != null) _snow.SetTime((float)_clock);
            if (_terrain != null) _terrain.SetTime((float)_clock);
            if (_gatePulse != null) { _gatePulse.SetTime((float)_clock); _gatePulse.Tick((float)dt); }
            if (_boxes != null && ViewCamera != null)
                _boxes.SetTime((float)_clock, _gatePulse, ViewCamera, ViewHeight);
            if (_flow != null) _flow.SetTime((float)_clock);
            if (_anim != null && Proj != null && ViewCamera != null)
                _anim.SetTime((float)_clock, Proj, ViewCamera.transform.rotation);
            CaptureResult();
        }

        /// <summary>结束的那一帧把 Result / ResultDigest 收下来（只算一次）。</summary>
        void CaptureResult()
        {
            if (Result != null || Battle == null || !Battle.finished) return;
            Result = Battle.Result();
            ResultDigest = Spec.ResultDigest(Result);
        }

        /// <summary>回到初始状态重开一场（同一 spec / 同一 seed）。</summary>
        public void Restart()
        {
            foreach (var kv in Markers)
                if (kv.Value != null) Destroy(kv.Value);
            Markers.Clear();
            _spines.Clear();
            _boneViews.Clear();
            _spineFacing.Clear();
            _skillSlot.Clear();
            _spineLayer.Clear();
            _spineBase.Clear();
            _spineStunned.Clear();
            _skillBeginPending.Clear();
            _spineFrozen.Clear();
            _skillBeginUntil.Clear();
            _skillEndUntil.Clear();
            _skillClipOnce.Clear();
            _skillEndPending.Clear();
            StunEnters = 0;
            _form.Clear();
            _formRoles.Clear();
            _manifoldCombat.Clear();
            _formEndAt.Clear();
            _formNextName.Clear();
            _formNextRoles.Clear();
            FormSwitches = 0;
            _skillFlag.Clear();
            _skillHeld.Clear();
            _attackUntil.Clear();
            _attackRest.Clear();
            _restKind.Clear();
            _restClip.Clear();
            _dieAt.Clear();
            _dieDur.Clear();
            _fade.Clear();
            _alpha.Clear();
            _alphaBlocks.Clear();
            _alphaParts.Clear();
            _down.Clear();
            _downPos.Clear();
            _slide.Clear();
            _viewPos.Clear();
            _viewPosPrev.Clear();
            _hover.Clear();
            _zAt.Clear();
            _zTargetAt.Clear();
            _shadowZAt.Clear();
            _shadowZOn.Clear();
            foreach (var sh in _shadows.Values)
                if (sh != null) Destroy(sh);
            _shadows.Clear();
            foreach (var ch in _chips.Values)
                if (ch != null && ch.go != null) Destroy(ch.go);
            _chips.Clear();
            _elBars.Clear();   // 视图随标记一起销毁，这里只清引用
            _wolfPips.Clear();
            _coinRows.Clear();
            _spBars.Clear();
            _spOverrides.Clear();
            _ghostHp.Clear();
            _flash.Clear();
            _lunge.Clear();
            _lungeDir.Clear();
            _tint.Clear();
            _swap.Clear();
            _blockIcons.Clear();
            _facings.Clear();
            _auras.Clear();
            _statusRows.Clear();
            _ammoCountRows.Clear();
            _energyRows.Clear();
            foreach (var ring in _downRings.Values)
                if (ring != null && ring.go != null) Destroy(ring.go);
            _downRings.Clear();
            SpineBaseSwitches = 0;
            SpineSkillClips = 0;
            SkillOnceClips = 0;
            SkillEndPendingHits = 0;
            SpineAttackClips = 0;
            SpineAttackFromHit = 0;
            SpineAttackWhole = 0;
            SpineRestSkillIdle = 0;
            SpineRestHold = 0;
            SpineRestEnd = 0;
            _restKind.Clear();
            _restClip.Clear();
            _attackRest.Clear();
            // 投射物只统计（见 `SyncProjectiles`）
            _projSeenIds.Clear();
            // 装置盒 / 炮台头随旧的一场一起拆掉
            foreach (var dv in _deviceViews.Values)
            {
                if (dv.box?.root != null) Destroy(dv.box.root);
                if (dv.head?.root != null) Destroy(dv.head.root.gameObject);
                if (dv.fadeMat != null) Destroy(dv.fadeMat);
            }
            _deviceViews.Clear();
            DeviceUnits = 0;
            DeviceBoxVerts = 0;
            DeviceBreaks = 0;
            DeviceTurretHeads = 0;
            _lastSyncClock = 0;
            if (_battleCrates != null && !prepMode) _battleCrates.SetActive(false);
            if (Fx != null) Fx.Clear();
            if (OfficialFx != null) OfficialFx.Clear();
            _acc = 0;
            _clock = 0;
            paused = false;
            Result = null;
            ResultDigest = null;
            Hand.Clear();
            HandUnit = null;
            _shopUnits.Clear();
            _sold.Clear();
            _shopSeq = 0;
            _shopCursor = 0;
            Battle = Spec.CreateBattleFromSpec(CurrentSpec ?? ResolveSpec(), _tables);
            BuildPlacementCtx();
            ViewKind = BattleViewKind();
            if (prepMode)
            {
                PrepareHand();
                FillShop();
                BuildDragController();
            }
            else Battle.Start();
            SetViewport(ViewWidth, ViewHeight);
            SetPenVisible(prepMode && Battle != null && !Battle.started);
            Buffer.Reset();
            _snapAcc = 0;
            PushSnapshot();
            SampleSnapshot();
            SyncUnits();
            PlayMusic(prepMode ? "prep" : BossLike ? "boss" : "combat");
            if (Fx != null)
            {
                Fx.Consume();
                Fx.Advance(0f);
            }
        }

        /// <summary>把当前战斗快照推进插值缓冲（等价于服务端 20Hz 的 b.snap 流）。</summary>
        void PushSnapshot()
        {
            if (!useInterp || Buffer == null || Battle == null || !Battle.started) return;
            Buffer.Push(Battle.SnapshotAll(), _clock);
        }

        /// <summary>按渲染时钟更新插值并重新采样（每帧都要做，快照只在 20Hz 到达）。</summary>
        void SampleSnapshot()
        {
            if (!useInterp || Buffer == null || Battle == null || !Battle.started) return;
            Buffer.Update(_clock);
            Buffer.Sample(double.NaN, _samples);
        }

        /// <summary>
        /// 准备阶段 pen 里的敌人预览（`render/app.js setPenList`：每个 figure 是一个 `prep: true, lod: 'idle'` 的 UnitView ——
        /// 敌人骨架的 idle、朝左、`fadeIn = 0`、不画血条）。位置取 `VfxPen.LayoutPen` 的 X/Y（含同格聚簇与抖动）；
        /// 没有骨架时退回敌人图标，再没有就退回色块。
        /// </summary>
        int BuildPenViews(Dictionary<string, object> stage, object spawns, Func<string, Dictionary<string, object>> getEnemy)
        {
            PenSpines = 0;
            PenIcons = 0;
            if (!(spawns is List<object> spawnList) || spawnList.Count == 0 || stage == null) return 0;
            var entries = new List<object>();
            foreach (var raw in spawnList)
            {
                if (!(raw is Dictionary<string, object> s)) continue;
                var key = KitShared.Get(s, "enemyKey") as string ?? KitShared.Get(s, "key") as string;
                if (string.IsNullOrEmpty(key)) continue;
                entries.Add(KitShared.M("enemyKey", key, "tag", null, "count", 1.0,
                    "t", KitShared.Get(s, "time") ?? 0.0, "gate", KitShared.Get(s, "gate")));
            }
            if (entries.Count == 0) return 0;
            var layout = VfxPen.LayoutPen(entries, new VfxPen.LayoutOpts { stage = stage });
            if (_penRoot == null)
            {
                _penRoot = new GameObject("PenFigures").transform;
                _penRoot.SetParent(transform, false);
            }
            foreach (var f in layout.Figures)
            {
                var root = new GameObject("pen_" + f.Key).transform;
                root.SetParent(_penRoot, false);
                root.position = PortCameraRig.WorldOf(f.X, f.Y, GroundZ(f.X, f.Y));
                var rec = getEnemy != null && f.EnemyKey != null ? getEnemy(f.EnemyKey) : null;
                var data = f.EnemyKey != null ? PortSpine.Load("/assets/spine/enemy/" + f.EnemyKey, f.EnemyKey) : null;
                var go = data != null ? PortSpine.Spawn(data, root) : null;
                if (go != null)
                {
                    var anim = go.GetComponent<Spine.Unity.SkeletonAnimation>();
                    if (anim != null && anim.Skeleton != null)
                    {
                        anim.Skeleton.ScaleX = -1;   // facing: -1（朝左）
                        anim.Update(0f);
                        anim.LateUpdate();
                    }
                    float k = (float)VfxUnits.EnemyModelScale(rec);
                    float ky = (float)VfxUnits.EnemyModelScaleY(rec);
                    go.transform.localScale = new Vector3(PortSpine.WORLD_SCALE * k,
                        PortSpine.WORLD_SCALE * k * ky, PortSpine.WORLD_SCALE);
                    PenSpines++;
                }
                else
                {
                    var sr = root.gameObject.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = 5;
                    var icon = EnemyIcon(f.EnemyKey);
                    if (icon != null)
                    {
                        sr.sprite = icon;
                        var b = icon.bounds.size;
                        float ks = 0.88f / Mathf.Max(Mathf.Max(b.x, b.y), 1e-4f);
                        root.localScale = new Vector3(ks, ks, 1f);
                        PenIcons++;
                    }
                    else
                    {
                        sr.sprite = PortBoardView.White;
                        sr.color = f.Boss ? new Color(0.92f, 0.32f, 0.32f, 0.85f)
                            : f.Elite ? new Color(0.95f, 0.68f, 0.25f, 0.85f)
                            : new Color(0.72f, 0.48f, 0.92f, 0.85f);
                        root.localScale = new Vector3(0.3f, 0.3f, 1f);
                    }
                }
                _penFigureRoots.Add(root);
            }
            SyncPenToCamera();
            return layout.Figures.Count;
        }

        /// <summary>敌人的图标（`assets.enemies[key].icon`）。</summary>
        Sprite EnemyIcon(string key)
        {
            if (string.IsNullOrEmpty(key) || _tables == null
                || !_tables.TryGetValue("assets", out var a) || !(a is Dictionary<string, object> assets)) return null;
            return PortAssets.SpriteOf(AssetUrls.EnemyIconUrl(assets, key));
        }

        /// <summary>pen 棋子跟着相机转（与单位标记同一种 billboard）。</summary>
        void SyncPenToCamera()
        {
            if (ViewCamera == null) return;
            var rot = ViewCamera.transform.rotation;
            foreach (var t in _penFigureRoots)
                if (t != null) t.rotation = rot;
        }

        /// <summary>pen 只在准备阶段画（JS `setPenHidden(mode === 'battle')`）。</summary>
        void SetPenVisible(bool visible)
        {
            if (_penRoot != null) _penRoot.gameObject.SetActive(visible);
        }

        /// <summary>格子的地面高度（`units.js groundZ` = tiles.js `heightAt`，含高台）。</summary>
        float GroundZ(double x, double y)
        {
            int r = (int)Math.Floor(y + 0.5), c = (int)Math.Floor(x + 0.5);
            var grid = OfficialBoard ? PortBoard3D.LastBuild?.grid : null;
            if (grid != null) return (float)VfxBoardLayout.HeightOf(grid, r, c);
            // 顶点色棋盘（没有资源树时的兜底）也按同一份字形高度起墙
            return (float)HeightAt(r, c);
        }

        /// <summary>
        /// 建一个装置单位的 3D 视图（units.js `DeviceView`）：按 `deviceBoxOf` 的 spec 建盒、藏掉棋子色块与头像，
        /// 血条抬到盒顶 + 0.35（JS 的 hud 高度）；炮台再挂一个可转的头。
        /// </summary>
        void MakeDeviceView(Unit u, GameObject marker)
        {
            var spec = PortBoard3D.SpecOf(u.defId);
            var box = PortBoard3D.CreateDeviceBox(_tables, _unitRoot, spec.size, spec.height, boardTheme);
            if (box == null || box.root == null) return;
            var dv = new Device3D { box = box, spec = spec, x = u.x, y = u.y };
            dv.ground = GroundZ(u.x, u.y);
            dv.aim = u.facing < 0 ? Math.PI : 0;
            dv.aimTo = dv.aim;
            box.root.transform.position = PortCameraRig.WorldOf(dv.x, dv.y, dv.ground);
            if (spec.turret)
            {
                dv.head = PortBoard3D.CreateTurretHead(_unitRoot);
                dv.head.root.position = PortCameraRig.WorldOf(dv.x, dv.y, dv.ground + spec.height);
                DeviceTurretHeads++;
            }
            _deviceViews[u.id] = dv;
            DeviceUnits++;
            DeviceBoxVerts += box.verts;
            var block = marker.transform.Find("block");
            var blockSr = block != null ? block.GetComponent<SpriteRenderer>() : marker.GetComponent<SpriteRenderer>();
            if (blockSr != null) blockSr.enabled = false;
            var icon = marker.transform.Find("icon");
            if (icon != null) icon.gameObject.SetActive(false);
            // HUD 锚点：单位标记本身摆在盒顶 + 0.35 的世界点上（`units.js` DeviceView 的
            // `cam.project(x, y, z + spec.height + 0.35)`），血条在标记本地不再额外抬升
            PortBoardView.RaiseHpBar(marker.transform, 0f);
            // 装置血条的填充色（units.js DeviceView：炮台用 hpAlly，箱子等用 0xe0b877 的土黄）
            var fill = marker.transform.Find("hpfill");
            var fsr = fill != null ? fill.GetComponent<SpriteRenderer>() : null;
            if (fsr != null) fsr.color = spec.turret ? PortBoardView.Palette("hpAlly") : PortBoardView.FromRgb(0xe0b877);
        }

        /// <summary>
        /// 每帧同步装置盒：位置（插值坐标 + 命中抖动）、碎裂收缩（`dying` 0.45 秒）、炮台头的转向 / 后坐 / 炮口闪光，
        /// 血条与标记同步。返回标记是否还看得见。
        /// </summary>
        bool SyncDeviceView(Unit u, Device3D dv, GameObject marker, float dt)
        {
            UnitSample s = null;
            bool hasSample = useInterp && _samples.TryGetValue((double)u.id, out s);
            double px = hasSample ? s.x : u.x, py = hasSample ? s.y : u.y;
            dv.x = px; dv.y = py; dv.ground = GroundZ(px, py);
            // 标记只剩血条：摆在盒顶 + 0.35 的世界点上并跟着相机（与其它单位标记同一种 billboard；
            // JS 的 hud 位置就是这一点的屏幕投影）
            marker.transform.position = PortCameraRig.WorldOf(px, py, dv.ground + dv.spec.height + 0.35f);
            if (ViewCamera != null) marker.transform.rotation = ViewCamera.transform.rotation;
            // 死亡：收缩 0.45 秒，碎裂粒子只放一次
            if (!u.alive && !dv.breaking)
            {
                dv.breaking = true;
                dv.dying = 0.45;
                DeviceBreaks++;
                if (Fx != null) Fx.CrateBreak(px, py, dv.ground, dv.spec.turret ? 0x6c777d : (double?)null);
            }
            double k = 1;
            if (dv.dying > 0)
            {
                k = Math.Max(0, dv.dying / 0.45);
                dv.dying -= dt;
                if (dv.dying <= 0)
                {
                    if (dv.box?.root != null) Destroy(dv.box.root);
                    if (dv.head?.root != null) Destroy(dv.head.root.gameObject);
                    if (dv.fadeMat != null) Destroy(dv.fadeMat);
                    dv.fadeMat = null;
                    dv.box = null; dv.head = null;
                    _deviceViews.Remove(u.id);
                    return false;
                }
            }
            // 命中抖动（units.js `onHit`：0.2 秒、±0.05 格的横向摆）
            double shake = 0;
            if (dv.shake > 0)
            {
                shake = Math.Sin(_clock * 80) * dv.shake * 0.05;
                dv.shake = Math.Max(0, dv.shake - dt);
            }
            if (dv.box?.root != null)
            {
                // 盒网格按 spec 尺寸建好：x/z 缩放 0.6+0.4k、y 缩放 k（units.js 的 size / height）
                float kk = (float)k;
                dv.box.root.transform.position = PortCameraRig.WorldOf(px + shake, py, dv.ground);
                dv.box.root.transform.localScale = new Vector3(0.6f + 0.4f * kk, kk, 0.6f + 0.4f * kk);
                // 碎裂窗口里换成透明的淡出材质（`box.update(..., { alpha: k })`）
                if (dv.dying > 0) ApplyDeviceFade(dv, kk);
            }
            if (dv.head?.root != null)
            {
                bool on = dv.spec.height * k > 0.05;
                dv.head.root.gameObject.SetActive(on);
                if (on)
                {
                    double d = dv.aimTo - dv.aim;
                    while (d > Math.PI) d -= Math.PI * 2;
                    while (d < -Math.PI) d += Math.PI * 2;
                    dv.aim += d * Math.Min(1, dt * 10);
                    dv.fire = Math.Max(0, dv.fire - dt * 5);
                    dv.head.root.position = PortCameraRig.WorldOf(px + shake, py, dv.ground + dv.spec.height * k);
                    // 棋盘 +x（列）在 Unity 是 +x：绕 Y 转 −aim 让 +x 指向 (cos aim, sin aim)
                    dv.head.pivot.localRotation = Quaternion.Euler(0f, -(float)(dv.aim * 180.0 / Math.PI), 0f);
                    float recoil = (float)dv.fire * 0.06f;
                    float len = dv.head.barrelLength - recoil;
                    if (dv.head.barrel != null)
                        dv.head.barrel.localScale = new Vector3(len / dv.head.barrelLength, 1f, 1f);
                    var muzzleAt = new Vector3(len, 0.02f, 0f);
                    if (dv.head.muzzleDim != null)
                    {
                        dv.head.muzzleDim.transform.localPosition = muzzleAt;
                        float ms = 0.8f + 0.9f * (float)dv.fire;
                        dv.head.muzzleDim.transform.localScale = new Vector3(ms, ms, ms);
                    }
                    bool hot = dv.fire > 0.2;
                    if (dv.head.muzzleHot != null)
                    {
                        dv.head.muzzleHot.SetActive(hot);
                        dv.head.muzzleHot.transform.localPosition = muzzleAt;
                        float ms = 0.4f + 1.4f * (float)dv.fire;
                        dv.head.muzzleHot.transform.localScale = new Vector3(ms, ms, ms);
                    }
                    if (dv.head.muzzleDim != null) dv.head.muzzleDim.SetActive(!hot);
                }
            }
            double hpNow = hasSample ? s.hp : u.hp, maxHpNow = hasSample ? s.maxHp : u.maxHp;
            // 装置血条（units.js DeviceView.update）：只有掉血后才画，尺寸 `bw = clamp(s·0.7, 24, 90)`、
            // `bh = clamp(s·0.06, 3, 6)`，s 取盒顶 + 0.35 处的像素/格
            float pad = use3D && ViewCamera != null
                ? HudPxAt((float)px, (float)py, (float)(dv.ground + dv.spec.height + 0.35))
                : HUD_PAD;
            _hudPx = pad;
            _hudPxById[u.id] = pad;
            ApplyDeviceBarSize(marker, pad);
            PortBoardView.SetHpVisible(marker, u.alive && hpNow < maxHpNow - 0.5);
            PortBoardView.SyncHealth(marker, hpNow, maxHpNow);
            PortBoardView.SyncShield(marker, u, false);
            PortBoardView.SyncHpGhost(marker, 0);   // 装置盒没有受伤残影 / 负血池
            PortBoardView.SyncNegFill(marker, 0);
            return u.alive || dv.dying > 0;
        }

        /// <summary>装置开火（`DeviceView.onAttack`）：炮台转向目标、炮口闪一下。</summary>
        public void DeviceAttack(int id, int? targetId)
        {
            if (!_deviceViews.TryGetValue(id, out var dv) || dv == null || dv.head == null) return;
            if (targetId.HasValue)
            {
                var t = UnitById(targetId.Value);
                if (t != null)
                {
                    double tx = t.x, ty = t.y;
                    if (useInterp && _samples.TryGetValue((double)t.id, out var ts)) { tx = ts.x; ty = ts.y; }
                    dv.aimTo = Math.Atan2(ty - dv.y, tx - dv.x);
                }
            }
            dv.fire = 1;
        }

        /// <summary>装置受击（`DeviceView.onHit`）：抖一下。</summary>
        public void DeviceHit(int id)
        {
            if (_deviceViews.TryGetValue(id, out var dv) && dv != null) dv.shake = 0.2;
        }

        /// <summary>装置单位当前画着的盒（冒烟断言用；没有返回 null）。</summary>
        public GameObject DeviceBoxOf(int id)
            => _deviceViews.TryGetValue(id, out var dv) && dv?.box != null ? dv.box.root : null;

        /// <summary>炮台头的炮口闪光强度（冒烟断言用；0 = 没开火）。</summary>
        public double DeviceTurretFire(int id)
            => _deviceViews.TryGetValue(id, out var dv) && dv?.head != null ? dv.fire : 0;

        /// <summary>装置盒子当前的透明度（碎裂淡出；没在碎裂时返回 1；冒烟断言用）。</summary>
        public float DeviceBoxAlpha(int id)
        {
            if (!_deviceViews.TryGetValue(id, out var dv) || dv?.fadeMat == null) return 1f;
            return dv.fadeMat.color.a;
        }

        /// <summary>碎裂淡出材质已就位（换了 `Port/BoardLitFade` 且带着主题贴图；冒烟断言用）。</summary>
        public bool DeviceFadeReady(int id)
            => _deviceViews.TryGetValue(id, out var dv) && dv?.fadeMat != null
               && dv.fadeMat.shader != null && dv.fadeMat.shader.name == "Port/BoardLitFade"
               && dv.fadeMat.mainTexture != null;

        /// <summary>碎裂时的淡出：0.45 秒窗口内把盒子换成 `Port/BoardLitFade` 并按 `k` 淡出（`box.update` 的 alpha）。</summary>
        void ApplyDeviceFade(Device3D dv, float k)
        {
            if (dv.box?.root == null) return;
            if (dv.fadeMat == null)
            {
                var shader = Shader.Find("Port/BoardLitFade");
                if (shader == null) return;
                var src = dv.box.material;
                dv.fadeMat = new Material(shader) { mainTexture = src != null ? src.mainTexture : null };
                var mr = dv.box.root.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = dv.fadeMat;
            }
            var c = dv.fadeMat.color;
            c.a = Mathf.Clamp01(k);
            dv.fadeMat.color = c;
        }

        /// <summary>按模拟器当前状态同步所有单位标记。</summary>
        public void SyncUnits()
        {
            float dt = (float)Math.Max(0.0, Math.Min(0.5, _clock - _lastSyncClock));
            _lastSyncClock = _clock;
            var alive = new HashSet<int>();
            _unitsById.Clear();
            // 上一帧画到的位置（滑动起点用；见 SlideTo）
            _viewPosPrev.Clear();
            foreach (var kv in _viewPos) _viewPosPrev[kv.Key] = kv.Value;
            // 倒地干员（b.snap `down`）：视图留在场上、停在 Die 最后一帧，头上一个重新部署环
            Dictionary<int, List<object>> downs = null;
            if (useInterp && Buffer != null && !double.IsNaN(Buffer.renderT))
            {
                var list = Buffer.DownAt(Buffer.renderT);
                if (list != null)
                    foreach (var raw in list)
                    {
                        if (!(raw is List<object> e) || e.Count == 0) continue;
                        (downs ?? (downs = new Dictionary<int, List<object>>()))[Convert.ToInt32(e[0])] = e;
                    }
            }
            foreach (var u in Battle.units)
            {
                alive.Add(u.id);
                _unitsById[u.id] = u;
                bool isDevice = u.kind == "device";
                if (!Markers.TryGetValue(u.id, out var go) || go == null)
                {
                    var icon = UnitIcon(u);
                    var diamond = FallbackDiamond(u, icon);
                    go = PortBoardView.UnitMarker(_unitRoot, u, icon, diamond, DiamondScale(u, diamond));
                    if (diamond == null)
                    {
                        // 没有钻石贴图时退回色块，框色仍按 `units.js` `_frameColor`
                        var blockSr0 = go.transform.Find("block");
                        var bsr0 = blockSr0 != null ? blockSr0.GetComponent<SpriteRenderer>() : null;
                        if (bsr0 != null) bsr0.color = FrameColor(u);
                    }
                    Markers[u.id] = go;
                    if (isDevice && use3D) MakeDeviceView(u, go);
                    else AttachSpine(u, go);
                }
                // 3D 装置单位：真实盒子代替棋子色块（units.js DeviceView 的 3D 分支）
                if (isDevice && use3D && _deviceViews.TryGetValue(u.id, out var dv) && dv != null)
                {
                    go.SetActive(SyncDeviceView(u, dv, go, dt));
                    continue;
                }
                List<object> dn = null;
                bool down = !isDevice && downs != null && downs.TryGetValue(u.id, out dn);
                if (down)
                {
                    if (!_down.ContainsKey(u.id))
                    {
                        _down[u.id] = dn;
                        // 朝上的干员倒地：Back 没有 Die 就换回 Front（`_wantsBack` 的「倒下换模型」）
                        SyncSpineModel(u);
                        EnterDown(u, dn);
                        if (dn.Count > 5 && dn[4] is double && dn[5] is double)
                            _downPos[u.id] = (Convert.ToDouble(dn[5]), Convert.ToDouble(dn[4]));
                    }
                    else _down[u.id] = dn;
                }
                else if (_down.ContainsKey(u.id))
                {
                    _down.Remove(u.id);
                    _downPos.Remove(u.id);
                    RemoveDownRing(u.id);
                    if (!u.alive)
                    {
                        // 离开 down 列表又没复活：只走 0.55 秒的淡出尾巴（`setDown(null)`）
                        if (!_dieAt.ContainsKey(u.id)) { _dieAt[u.id] = _clock; _dieDur[u.id] = DIE_FADE_TAIL; }
                    }
                    else ReviveSpine(u);
                }
                if (!down)
                {
                    SyncSpineModel(u);
                    // 形态：潜行位的即时切换 + 收尾片段的落地（`render/units.js` sync / spine.js setForm）
                    SyncStealthForm(u);
                    TickFormEnd(u);
                    // 倒地播一次 Die，播完这段窗口再让标记消失；复活 / 重新上场回到 idle
                    // （只在上一帧还看得见时播，避免没上场的单位在手里倒地也弹一次）
                    // 离开了快照的活单位（`b.snap.units` 只收 alive && deployed && !hidden）按 `syncBattle` 的
                    // 「left the snapshot」分支处理：只写 `v.alive = false; v.dying = v.dieDur = 0.25`，
                    // 模型停在当前剪辑上淡出；重新进入快照时 JS 重建视图（`fadeIn = 0`），端口复用标记补一次淡入
                    bool onField = u.alive && u.deployed && !u.hidden;
                    if (!onField)
                    {
                        if (go.activeSelf && !_dieAt.ContainsKey(u.id))
                        {
                            if (!u.alive)
                            {
                                // 漏怪（`leak`）不播 Die（leak 分支只写 dying / dieDur），其余阵亡播一次 Die
                                if (u.removeReason == "leak")
                                {
                                    _dieAt[u.id] = _clock;
                                    _dieDur[u.id] = VANISH_FADE;
                                }
                                else StartDie(u);
                            }
                            else
                            {
                                // 隐匿 / 未上场：0.25 秒淡出，不碰剪辑
                                _dieAt[u.id] = _clock;
                                _dieDur[u.id] = VANISH_FADE;
                            }
                        }
                    }
                    else if (_dieAt.ContainsKey(u.id))
                    {
                        ReviveSpine(u);
                        _fade[u.id] = 0f;
                    }
                }
                bool visible = down || (u.alive && u.deployed && !u.hidden);
                if (!visible && _dieAt.TryGetValue(u.id, out var dieAt))
                    visible = _clock - dieAt < (_dieDur.TryGetValue(u.id, out var dieDur) ? dieDur : 0.8f);
                go.SetActive(visible);
                // 有插值样本就按渲染时钟的平滑坐标摆（否则退化为模拟器瞬时坐标）
                UnitSample s = null;
                bool hasSample = useInterp && _samples.TryGetValue((double)u.id, out s);
                if (!down)
                {
                    // 朝向（敌人看速度符号）、技能跳变、基础动作（idle / move / stun）跟着快照走
                    int facing = FacingOf(u, hasSample, s);
                    bool sliding = _slide.TryGetValue(u.id, out var sl0) && sl0 != null;
                    // 滑行期间：敌人按滑动方向定朝向；`keepFacing`（推拉的默认）保持被打之前的方向
                    if (sliding && !sl0.keepFacing && u.side == "enemy") facing = sl0.ux < 0 ? -1 : 1;
                    if (!(sliding && sl0.keepFacing)) ApplySpineFacing(u, facing);
                    SyncSkillClip(u);
                    UpdateSkillTimers(u);
                    ApplyBaseClip(u, Snapshot.AnimOf(u, Battle.time));
                }
                double px = hasSample ? s.x : u.x, py = hasSample ? s.y : u.y;
                if (down) _slide.Remove(u.id);
                else if (_slide.TryGetValue(u.id, out var sl)) TickSlide(u.id, sl, dt, ref px, ref py, hasSample ? s.x : u.x, hasSample ? s.y : u.y);
                if (down && _downPos.TryGetValue(u.id, out var dp)) { px = dp.x; py = dp.y; }
                _viewPos[u.id] = (px, py);
                // 攻击前冲（units.js `sync` 的 `lunge`）：没有骨架的单位沿 `lungeDir` 扑 0.12 格 × sin(π·lunge)，
                // 每帧按 5/s 衰减；只有画出来的根位置偏移，`_viewPos` / 影子 / HUD 的像素换算仍用真实坐标
                double bx = px, by = py;
                if (_lunge.TryGetValue(u.id, out var lungeV) && lungeV > 0)
                {
                    bool lungeSpine = _spines.TryGetValue(u.id, out var lungeAnim) && lungeAnim != null;
                    if (!lungeSpine && _lungeDir.TryGetValue(u.id, out var lungeDirV))
                    {
                        double lungeK = Math.Sin(lungeV * Math.PI) * LUNGE_TILES;
                        bx += lungeDirV.x * lungeK;
                        by += lungeDirV.y * lungeK;
                    }
                    _lunge[u.id] = Math.Max(0, lungeV - dt * 5);
                }
                float hover = 0f;
                float z = 0f;
                if (use3D)
                {
                    // 脚底高度（`units.js sync`）：`floor = groundZ(s.x, s.y)`，`gz = isEnemy ? 0 : floor`——
                    // 我方 / 召唤物踩地块顶面，敌人恒在路面（round 步上高台边也不弹起）；换格按 12/s 缓动
                    float zFloor = GroundZ(px, py);
                    float zTarget = u.side == "enemy" ? 0f : zFloor;
                    if (down) _zAt[u.id] = zTarget;   // 倒地被摆到格上时 JS 直接落位（`setDown` 写 z = zTarget）
                    else if (!_zAt.ContainsKey(u.id)) _zAt[u.id] = zTarget;
                    else
                    {
                        float zPrev = (float)_zAt[u.id];
                        _zAt[u.id] = Mathf.Abs(zPrev - zTarget) < 1e-3f ? zTarget
                            : zPrev + (zTarget - zPrev) * Mathf.Min(1f, dt * 12f);
                    }
                    _zTargetAt[u.id] = zTarget;
                    z = (float)_zAt[u.id];
                    // 飞行敌人的影子留在地块顶面（`shadowZTarget = isEnemy && flying ? floor : null`），同样 12/s
                    if (u.side == "enemy" && u.motion == "FLY")
                    {
                        if (!_shadowZAt.ContainsKey(u.id)) _shadowZAt[u.id] = z;
                        float shPrev = (float)_shadowZAt[u.id];
                        _shadowZAt[u.id] = Mathf.Abs(shPrev - zFloor) < 1e-3f ? zFloor
                            : shPrev + (zFloor - shPrev) * Mathf.Min(1f, dt * 12f);
                        _shadowZOn.Add(u.id);
                    }
                    else { _shadowZOn.Remove(u.id); _shadowZAt.Remove(u.id); }
                    // 飞行单位悬浮（units.js `hover`：FLY 的怪浮 1.3 格，按 6/s 缓动；倒地时落地）
                    bool falling = _dieAt.TryGetValue(u.id, out var hoverDieAt)
                        && _clock - hoverDieAt < (_dieDur.TryGetValue(u.id, out var hoverDie) ? hoverDie : 0.8f) - DIE_FADE_TAIL;
                    float hoverTo = u.motion == "FLY" && !down && (u.alive || falling) ? FLY_HOVER : 0f;
                    hover = _hover.TryGetValue(u.id, out var hv) ? hv : 0f;
                    hover = Mathf.Abs(hoverTo - hover) < 1e-3f ? hoverTo : hover + (hoverTo - hover) * Mathf.Min(1f, dt * 6f);
                    _hover[u.id] = hover;
                    go.transform.position = PortCameraRig.WorldOf(bx, by, z + hover);
                    if (ViewCamera != null) go.transform.rotation = ViewCamera.transform.rotation;
                }
                else PortBoardView.SyncMarker(go, bx, by);
                // 1px 的长度按**这个单位处**的像素/格换算（`units.js` 的 `p.s`），HUD 行距 / 抖动像素才不会随纵深漂移
                _hudPx = use3D && ViewCamera != null
                    ? HudPxAt((float)px, (float)py, z + hover)
                    : HUD_PAD;
                _hudPxById[u.id] = _hudPx;
                double hpNow = hasSample ? s.hp : u.hp, maxHpNow = hasSample ? s.maxHp : u.maxHp;
                // Boss 血条抖动（`units.js` sync：`hp < this.hp - 0.5 && isBoss` → `shake = 0.25`）
                double hpClamped = Math.Max(0, Math.Min(hpNow, maxHpNow));
                if (_hpSeen.TryGetValue(u.id, out var prevHp))
                {
                    if (u.isBoss && hpClamped < prevHp - 0.5) _hudShake[u.id] = HUD_SHAKE_TIME;
                }
                else _hpSeen[u.id] = u.maxHp;
                _hpSeen[u.id] = hpClamped;
                // Boss HUD 的侧移（`units.js` 的 `hudDx`：`hx = project(x + hudDx, …).x`，官方 prefab 的
                // `_bossHudOffset`）——整条 HUD 往模型侧面挪，不受 `sx` 抖动影响的是锚点本身
                _hudAnchorDx = HudAnchorDx(u, px, py, z, use3D ? hover : 0f);
                // HUD 的横向抖动（`_updateHud` 的 `sx`）：先按剩余 shake 算位移，再衰减
                _hudDx = _hudAnchorDx + TickHudShake(u.id, dt);
                // HUD 的可见性与标记本身不同：`units.js` 的 `hud.alpha = down ? fadeIn : dying > 0 ? 0 : alpha`，
                // 而各行另按 `showBars = !prep && alive && kind !== 'item'` 判定——倒地（down，alive 已 false）只剩
                // 重新部署环；死亡淡出窗口里也整条透明。所以这里只要求「活着在场上」。
                bool hudVisible = u.alive && u.deployed && !u.hidden;
                // 血条可见性（units.js `showHp`）：敌人满血不画（Boss 例外），`NO_HP_BAR` 整条不画
                bool showHp = hudVisible && u.kind != "item"
                    && (u.side != "enemy" || hpNow < maxHpNow - 0.5 || u.isBoss)
                    && u.defId != NO_HP_BAR_ID;
                PortBoardView.SetHpVisible(go, showHp);
                // 血条 / Boss 条的尺寸按该单位的 s 重算（units.js `bw = clamp(s·barWidth, 24, 96)`），
                // 内尺寸与逐单位 1px 写进 `BarMetrics`，各子条 / 后续行都从那里读
                ApplyBarSize(go, u, _hudPx);
                PortBoardView.SyncHealth(go, hpNow, maxHpNow, _hudDx, HpFillColor(u, hpNow, maxHpNow));
                // 受伤残影（hpGhost：掉血后按 0.9·maxHp/秒 回落）+ 负血池（negFill）
                SyncHpGhost(u, go, hpNow, maxHpNow, dt, _hudDx);
                PortBoardView.SyncNegFill(go, showHp && hasSample ? s.neg : 0, _hudDx);
                int flags = Snapshot.FlagsOf(u);
                PortBoardView.SyncShield(go, u, showHp && (flags & Snapshot.UF.SHIELD) != 0, _hudDx);
                // 透明度（render/units.js 的 alpha 链）：出场淡入 → 死亡淡出尾巴 → 倒地 0.92 → 潜行 0.45；
                // 血条在死亡窗口里直接隐藏
                if (visible) ApplyUnitAlpha(u, go, flags, dt, down);
                else _alpha[u.id] = 0f;
                if (use3D) SyncUnitShadow(u, px, py, visible, z);
                if (down) SyncDownRing(u, go, dn);
                float spRow = SyncUnitSpBar(u, go, hasSample ? s : null, hudVisible, (flags & Snapshot.UF.SKILL) != 0);
                // `units.js` 的 chip y：`cy + (showSp ? spH/2 : 0)`；SP 条已排完才知道它的高度
                SyncUnitChip(u, go, hudVisible, SpBarVisible(u.id) ? SpBarHeight(u.id) : 0f);
                float ammoH = SyncUnitAmmoCount(u, go, hasSample ? s : null, hudVisible, spRow);
                float wolfH = SyncUnitWolfPips(u, go, hasSample ? s : null, hudVisible, spRow + ammoH);
                float coinH = SyncUnitCoins(u, go, hasSample ? s : null, hudVisible, spRow + ammoH + wolfH);
                float energyH = SyncUnitEnergy(u, go, hasSample ? s : null, hudVisible, spRow + ammoH + wolfH + coinH);
                SyncUnitElementBar(u, go, hasSample ? s : null, hudVisible, spRow + ammoH + wolfH + coinH + energyH);
                SyncUnitBlockIcon(u, go, visible);
                SyncUnitFacing(u, go, visible, px, py);
                SyncUnitAura(u, go, visible);
                SyncUnitBob(u, go, visible);
                SyncUnitStatusIcons(u, go, hasSample ? s : null, hudVisible);
            }
            foreach (var kv in Markers)
                if (kv.Value != null && !alive.Contains(kv.Key)) kv.Value.SetActive(false);
            SyncRings();
        }

        /// <summary>单位标记这一帧的根透明度（`units.js` 的 `root.alpha`；冒烟断言用）。</summary>
        public float UnitAlpha(int id) => _alpha.TryGetValue(id, out var a) ? a : 1f;

        /// <summary>单位当前的死亡窗口长度（`units.js` 的 `dieDur`；漏怪是 0.25，其余是 Die 片段 + 尾巴）。</summary>
        public float DieWindowOf(int id) => _dieDur.TryGetValue(id, out var d) ? d : 0f;

        /// <summary>重新开始出场淡入（`units.js onDeploy` 的 `fadeIn = 0`；每次 `deploy` 事件都调）。</summary>
        public void ResetUnitFade(int id) => _fade[id] = 0f;

        /// <summary>攻击前冲的剩余量（`units.js` 的 `lunge`，1 → 0；冒烟断言用）。</summary>
        public double LungeOf(int id) => _lunge.TryGetValue(id, out var v) ? v : 0.0;

        /// <summary>受伤残影显示的 HP（`units.js` 的 `ghostHp`；冒烟断言用）。</summary>
        public double HpGhostOf(int id) => _ghostHp.TryGetValue(id, out var g) ? g : double.NaN;

        /// <summary>
        /// Boss 血条抖动（`units.js` `_updateHud`）：`sx = sin(t·90)·shake·10` 像素，随后 `shake -= dt`；
        /// 返回值换算成标记本地空间（`× HUD_PX`），血条 / SP 条 / 小牌 / 狼影 / 金币 / 元素行都按它横移。
        /// </summary>
        float TickHudShake(int id, float dt)
        {
            float sh = _hudShake.TryGetValue(id, out var v) ? v : 0f;
            float px = sh > 0f ? Mathf.Sin((float)_clock * HUD_SHAKE_HZ) * sh * HUD_SHAKE_PX : 0f;
            _hudShakePx[id] = px;
            if (sh > 0f) _hudShake[id] = Mathf.Max(0f, sh - dt);
            return px * HUD_PX;
        }

        /// <summary>Boss 血条抖动的剩余秒数（`units.js` 的 `shake`；冒烟断言用）。</summary>
        public float HudShakeLeft(int id) => _hudShake.TryGetValue(id, out var v) ? v : 0f;

        /// <summary>某个单位这一帧的 HUD 横向抖动（像素；冒烟断言用）。</summary>
        public float HudShakePx(int id) => _hudShakePx.TryGetValue(id, out var v) ? v : 0f;

        /// <summary>某个单位当前的骨架水平符号（`units.js` 的 `visFacing`；冒烟断言用）。</summary>
        public int SpineFacingOf(int id) => _spineFacing.TryGetValue(id, out var f) ? f : 0;

        /// <summary>
        /// 官方特效视图用的朝向（`units.js` 的 `visFacing`）：有画过的符号就取它（敌人按速度、领袖固定朝右），
        /// 否则退回部署朝向（`Unit.facing`）。
        /// </summary>
        public int UnitFacingView(int id)
        {
            if (_spineFacing.TryGetValue(id, out var f)) return f < 0 ? -1 : 1;
            var u = UnitById(id);
            return u != null && u.facing < 0 ? -1 : 1;
        }

        /// <summary>某个单位当前的 Boss HUD 侧移（本地单位；冒烟断言用）。</summary>
        public float HudAnchorDxOf(int id) => _hudAnchor.TryGetValue(id, out var v) ? v : 0f;

        /// <summary>官方 prefab 的 `_bossHudOffset.x`（`BOSS_HUD_DX`，格；冒烟断言用）。</summary>
        public float BossHudDxOf(string defId) => defId != null && BOSS_HUD_DX.TryGetValue(defId, out var v) ? v : 0f;

        /// <summary>
        /// Boss HUD 的侧移（`units.js` 的 `this.hudDx` / `BOSS_HUD_DX`）：HUD 锚点从单位中心挪到官方 prefab 的
        /// `_bossHudOffset.x` 处。JS 的 HUD 是屏幕坐标（`hx = cam.project(x + hudDx, …).x`），所以 3D 下取
        /// 「x 与 x+hudDx 两次投影的**像素差**」，再按该点「1 世界单位 = 多少屏幕像素」换回标记本地单位；
        /// 2D 正交下两次投影只差格数，直接用 `hudDx`。
        /// </summary>
        float HudAnchorDx(Unit u, double px, double py, float z, float hover)
        {
            if (u == null || u.side != "enemy" || u.defId == null
                || !BOSS_HUD_DX.TryGetValue(u.defId, out var dx)) return 0f;
            float local = dx;
            if (use3D && ViewCamera != null)
            {
                float wz = z + hover;
                var p0 = PortCameraRig.WorldOf(px, py, wz);
                var p1 = PortCameraRig.WorldOf(px + dx, py, wz);
                var s0 = ViewCamera.WorldToScreenPoint(p0);
                var s1 = ViewCamera.WorldToScreenPoint(p1);
                // 该点处沿相机右轴 1 个世界单位在屏幕 x 上占多少像素；标记根缩放 0.58（HUD 的本地单位约定）⇒
                // 本地 1 单位 = 0.58 个世界单位，所以每本地单位的像素数要乘 0.58
                var sr = ViewCamera.WorldToScreenPoint(p0 + ViewCamera.transform.right);
                float pxPerLocal = Mathf.Abs(sr.x - s0.x) * MARKER_SCALE;
                if (s0.z > 0f && sr.z > 0f && pxPerLocal > 1e-4f)
                    local = (s1.x - s0.x) / pxPerLocal;
            }
            _hudAnchor[u.id] = local;
            return local;
        }

        /// <summary>
        /// 血条填充色（`units.js` `_buildHud`：敌方 Boss `hpBoss`、普通敌人 `hpEnemy`；我方 30% 以下换 `hpAllyLow`）。
        /// </summary>
        static Color HpFillColor(Unit u, double hp, double maxHp)
        {
            if (u != null && u.side == "enemy")
                return PortBoardView.Palette(u.isBoss ? "hpBoss" : "hpEnemy");
            double k = maxHp > 0 ? Math.Max(0, Math.Min(1, hp / maxHp)) : 0;
            return PortBoardView.Palette(k < 0.3 ? "hpAllyLow" : "hpAlly");
        }

        /// <summary>
        /// 受伤残影（`units.js` 的 `ghostHp`）：掉血时钉在旧血量，再按 `0.9·maxHp/秒` 回落到当前 HP；
        /// 回血时直接跟上。画在血条填充下面。
        /// </summary>
        void SyncHpGhost(Unit u, GameObject marker, double hp, double maxHp, float dt, float dx = 0f)
        {
            double ghost = _ghostHp.TryGetValue(u.id, out var g) ? g : hp;
            if (ghost < hp) ghost = hp;
            else ghost = Math.Max(hp, ghost - maxHp * dt * 0.9);
            _ghostHp[u.id] = ghost;
            PortBoardView.SyncHpGhost(marker, maxHp > 0 ? ghost / maxHp : 0, dx);
        }

        /// <summary>当前处于倒地（等再部署）状态的单位数 / 画了重新部署环的数量（冒烟断言用）。</summary>
        public int DownUnits => _down.Count;

        /// <summary>这个单位这一帧是否在倒地（等再部署）名单里（`units.js` 的 `down`；官方特效的视图要用）。</summary>
        public bool UnitDown(int id) => _down.ContainsKey(id);
        public int DownRings => _downRings.Count;

        /// <summary>某个单位的重新部署环进度（0…1，按 `_updateDownRing` 的 48 档量化；没有环返回 −1）。</summary>
        public float DownRingProgress(int id)
            => _downRings.TryGetValue(id, out var r) && r != null ? Mathf.Max(0f, r.step / 48f) : -1f;

        /// <summary>某个单位当前画的骨架层（`front` / `back`；没有骨架返回 null；冒烟断言用）。</summary>
        public string SpineLayerOf(int id) => _spineLayer.TryGetValue(id, out var l) ? l : null;

        /// <summary>这个单位当前是否在推拉滑行里（冒烟断言用）。</summary>
        public bool Sliding(int id) => _slide.ContainsKey(id);

        /// <summary>单位这一帧的悬浮高度（`units.js` 的 `hover`；冒烟断言用）。</summary>
        public float UnitHover(int id) => _hover.TryGetValue(id, out var h) ? h : 0f;

        /// <summary>单位这一帧的脚底高度（`units.js` 的 `z`；冒烟断言用）。</summary>
        public float UnitZOf(int id) => _zAt.TryGetValue(id, out var z) ? (float)z : 0f;

        /// <summary>单位这一帧的目标脚底高度（`units.js` 的 `zTarget`；冒烟断言用）。</summary>
        public float UnitZTargetOf(int id) => _zTargetAt.TryGetValue(id, out var z) ? (float)z : 0f;

        /// <summary>单位脚下的影子（冒烟断言用）。</summary>
        public GameObject ShadowOf(int id) => _shadows.TryGetValue(id, out var g) ? g : null;

        static Sprite _shadowSprite;

        /// <summary>软边椭圆影子贴图（中心 alpha 0.5 → 边缘 0；`units.js` 的 shadow 纹理在本工程资源里没有）。</summary>
        static Sprite ShadowSprite()
        {
            if (_shadowSprite != null && _shadowSprite != null) return _shadowSprite;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float nx = (x + 0.5f) / N * 2f - 1f, ny = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a;   // 二次衰减，边缘不要再出现硬边
                    px[y * N + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            // 1 世界单位 = 贴图整宽（pixelsPerUnit = N），这样 localScale 就是影子的格数
            _shadowSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            return _shadowSprite;
        }

        /// <summary>
        /// 单位脚下的影子（`units.js` 每帧给 shadow 定位并设 `0.5 × alpha`）：贴在地块顶面、跟着单位的格坐标；
        /// 飞行单位身体悬浮 1.3 格时影子仍留在地面（`shadowZ`）。影子尺寸 boss 1.6 格、其它 0.95 格。
        /// </summary>
        void SyncUnitShadow(Unit u, double px, double py, bool visible, float z)
        {
            if (!_shadows.TryGetValue(u.id, out var sh) || sh == null)
            {
                sh = new GameObject("shadow_" + u.id);
                sh.transform.SetParent(_unitRoot, false);
                var sr = sh.AddComponent<SpriteRenderer>();
                sr.sprite = ShadowSprite();
                sr.color = new Color(0f, 0f, 0f, 0.5f);
                sr.sortingOrder = 2;
                sh.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                _shadows[u.id] = sh;
            }
            sh.SetActive(visible);
            if (!visible) return;
            float size = u.isBoss ? 1.6f : 0.95f;
            // `units.js` 的 `shz = shadowZ ?? this.z`：飞行敌人的影子贴着飞越地块的顶面，其余跟脚底同高
            float shz = _shadowZOn.Contains(u.id) && _shadowZAt.TryGetValue(u.id, out var shadowZ) ? (float)shadowZ : z;
            sh.transform.position = PortCameraRig.WorldOf(px, py, shz + 0.015f);
            sh.transform.localScale = new Vector3(size, size, 1f);
            var sr2 = sh.GetComponent<SpriteRenderer>();
            var c = sr2.color;
            c.a = Mathf.Clamp01(0.5f * UnitAlpha(u.id));
            sr2.color = c;
        }

        /// <summary>阶级小牌（`units.js` 的 tier chip）：暗色 / 金色圆角底 + 罗马数字。</summary>
        sealed class ChipView
        {
            public GameObject go;
            public SpriteRenderer plate;
            public TextMesh label;
            public string labelText;
            public bool golden;
        }
        readonly Dictionary<int, ChipView> _chips = new Dictionary<int, ChipView>();
        static readonly Dictionary<bool, Sprite> _chipPlates = new Dictionary<bool, Sprite>();
        static readonly string[] TIER_ROMAN = { "", "I", "II", "III", "IV", "V", "VI", "VII" };

        /// <summary>单位的阶级与金卡标记（`render/app.js` 的 `tier` / `golden`：敌人按 rank，干员看 chess）。</summary>
        (int tier, bool golden) ChipOf(Unit u)
        {
            if (u.side == "enemy")
            {
                string rank = Convert.ToString(KitShared.Get(EnemyRecord(u), "rank"));
                return (rank == "BOSS" ? 3 : rank == "ELITE" ? 2 : 1, false);
            }
            var chess = TableRecord("chess", u.defId);
            int tier = Mathf.Clamp((int)Math.Round(KitShared.Num(KitShared.Get(chess, "tier"), 1)), 1, 6);
            return (tier, Json.Truthy(KitShared.Get(chess, "isGolden")));
        }

        /// <summary>`units.js` ICE_TOKENS：圣聆初雪 S2 的冻结保护点，兜底色块用冰蓝框。</summary>
        const string ICE_TOKEN_ID = "token_10058_sbell2_icetgt";

        /// <summary>
        /// 兜底色块 / 头像的框色（`units.js` `_frameColor`）：敌人按 rank（Boss / 精英 / 普通），
        /// 冻结门冰蓝、金卡 `0xffc600`、其余按 chess 的 tier（`TIER_COLORS[tier]`，缺省 tier 1）。
        /// </summary>
        Color FrameColor(Unit u)
        {
            if (u == null) return Color.white;
            var (tier, golden) = ChipOf(u);
            if (u.side == "enemy")
            {
                string key = u.isBoss ? "boss" : tier >= 2 ? "elite" : "normal";
                return PortBoardView.FromRgb((int)(Style.ENEMY_FRAME.TryGetValue(key, out var c) ? c : Style.ENEMY_FRAME["normal"]));
            }
            if (u.defId == ICE_TOKEN_ID) return PortBoardView.FromRgb(0x9fe6ff);
            if (golden) return PortBoardView.FromRgb(0xffc600);
            int t = Mathf.Clamp(tier, 1, Style.TIER_COLORS.Length - 1);
            return PortBoardView.FromRgb((int)Style.TIER_COLORS[t]);
        }

        /// <summary>某个单位兜底色块的框色（冒烟断言用）。</summary>
        public Color UnitFrameColorOf(int id) => FrameColor(UnitById(id));

        /// <summary>兜底钻石贴图（`textures.js diamondTexture`；没有可用头像时画冰晶 / 程序化字形）。</summary>
        Sprite FallbackDiamond(Unit u, Sprite icon)
        {
            var (_, golden) = ChipOf(u);
            bool ice = u != null && u.defId == ICE_TOKEN_ID;
            bool enemy = u != null && u.side == "enemy";
            var tex = icon != null ? icon.texture : null;
            string key = (u != null ? u.defId ?? "?" : "?") + "|" + (enemy ? 1 : 0) + "|" + (golden ? 1 : 0)
                + "|" + (u != null && u.isBoss ? 1 : 0) + "|" + (ice ? 1 : 0) + "|"
                + (tex != null ? tex.GetInstanceID().ToString() : "0");
            return PortBoardView.DiamondSprite(key, FrameColor(u), enemy, golden, ice, tex);
        }

        /// <summary>
        /// 兜底钻石的底边高度（标记本地单位）：JS 的锚点 (0.5,1) 让**贴图底边**在脚上 0.08 格，
        /// 而这里的贴图底部多 16px 透明留白 ⇒ 留白底边 = `0.08 − 16/160·0.78·(Boss?1.5:1)` 格。
        /// </summary>
        static float DiamondBase(Unit u)
        {
            float tiles = 0.78f * (u != null && u.isBoss ? 1.5f : 1f);
            return (0.08f - 16f / 160f * tiles) / 0.58f;
        }

        /// <summary>钻石贴图（160px 画布 = `tiles` 格）在标记本地空间里的缩放。</summary>
        static float DiamondScale(Unit u, Sprite diamond)
        {
            if (diamond == null) return 1f;
            float tiles = 0.78f * (u != null && u.isBoss ? 1.5f : 1f);
            float bx = diamond.bounds.size.x;
            return bx > 1e-4f ? tiles / (0.58f * bx) : 1f;
        }

        /// <summary>
        /// 兜底钻石的上下浮（`units.js` 1744-1747）：活着的单位 `sin(t·2.4 + bob)·s·0.03`（0.03 格），
        /// 倒地 / 死亡时为 0；`bob` 用单位 id 的确定相位。
        /// </summary>
        void SyncUnitBob(Unit u, GameObject marker, bool visible)
        {
            if (marker == null) return;
            var block = marker.transform.Find("block");
            if (block == null) return;
            float bob = visible && u.alive ? Mathf.Sin((float)_clock * 2.4f + u.id * 0.7f) * 0.03f / 0.58f : 0f;
            block.localPosition = new Vector3(0f, DiamondBase(u) + bob, 0f);
        }

        /// <summary>阶级小牌的文字（`I`…`VII`；冒烟断言用）。</summary>
        public string ChipTextOf(int id) => _chips.TryGetValue(id, out var c) ? c.labelText ?? "" : "";

        /// <summary>阶级小牌是否在画（`units.js` 的 `hud.alpha`；冒烟断言用）。</summary>
        public bool ChipVisible(int id) => _chips.TryGetValue(id, out var c) && c != null && c.go != null && c.go.activeSelf;

        /// <summary>
        /// 阶级小牌（`units.js` 的 chip）：血条左侧一张 0.19 格高的小圆角牌，暗色 / 金色底 + 罗马数字；
        /// 只在活着时显示，透明度跟着根 alpha。
        /// </summary>
        void SyncUnitChip(Unit u, GameObject marker, bool visible, float spH = 0f)
        {
            // `units.js` 只在干员身上建 chip（`!isEnemy && !isToken && kind !== 'device'`）
            bool hasChip = u.side != "enemy" && u.kind != "token" && u.kind != "device" && u.kind != "item";
            if (!hasChip)
            {
                if (_chips.TryGetValue(u.id, out var old) && old?.go != null) old.go.SetActive(false);
                return;
            }
            var (tier, golden) = ChipOf(u);
            if (!_chips.TryGetValue(u.id, out var chip) || chip == null)
            {
                var go = new GameObject("chip");
                go.transform.SetParent(marker.transform, false);
                // 血条左边缘再往外一张牌宽 + 1px（JS 的 `x0 - chip.width/2 - 1`）
                go.transform.localPosition = new Vector3(-0.758f, 0.52f, 0f);
                go.transform.localScale = new Vector3(0.328f, 0.328f, 1f);
                var plate = go.AddComponent<SpriteRenderer>();
                plate.sortingOrder = 7;
                var labelGo = new GameObject("label");
                labelGo.transform.SetParent(go.transform, false);
                labelGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                var tm = labelGo.AddComponent<TextMesh>();
                tm.font = HudFont();
                tm.fontSize = 48;
                // 牌高 0.19 格、字高约 0.10 世界单位（48 号字下 0.088 → 0.045，按量到的比例放大 2.2 倍）
                tm.characterSize = 0.196f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.richText = false;
                var tmMr = labelGo.GetComponent<MeshRenderer>();
                if (tmMr != null && tm.font != null) tmMr.sharedMaterial = tm.font.material;
                chip = new ChipView { go = go, plate = plate, label = tm, golden = golden };
                _chips[u.id] = chip;
            }
            chip.go.SetActive(visible && u.alive);
            if (!visible) return;
            // 贴在血条左侧（`x0 − 牌宽/2 − 1`，y = 血条中心）；血条被骨架抬到头顶时小牌跟着走
            float hpY = 0.52f, bw = 0.92f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out bw, out _, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            // 牌高 = `clamp(s·0.19, 11, 28)` 像素（`units.js` 的 `cs = clamp(s * 0.19, 11, 28) / 44`）；
            // 纹理 64×44、pixelsPerUnit = 44，所以本地 scale 就是「牌高 ÷ 0.58」
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float hLocal = Mathf.Clamp(sPx * 0.19f, 11f, 28f) / (sPx * 0.58f);
            chip.go.transform.localScale = new Vector3(hLocal, hLocal, 1f);
            float chipW = 64f / 44f * hLocal;
            chip.go.transform.localPosition = new Vector3(-bw * 0.5f - chipW * 0.5f - HUD_PX + _hudDx,
                hpY + (spH > 0f ? spH * 0.5f : 0f), 0f);
            if (chip.golden != golden || chip.labelText != TIER_ROMAN[tier])
            {
                chip.golden = golden;
                chip.labelText = TIER_ROMAN[tier];
                chip.plate.sprite = ChipPlate(golden);
                chip.label.text = chip.labelText;
                chip.label.color = golden ? new Color(0.165f, 0.102f, 0f) : new Color(0.949f, 0.949f, 0.949f);
            }
            float alpha = UnitAlpha(u.id);
            var pc = chip.plate.color;
            pc.a = alpha;
            chip.plate.color = pc;
            var lc = chip.label.color;
            lc.a = alpha;
            chip.label.color = lc;
        }

        /// <summary>阶级小牌的圆角底（`drawChips` 的渐变 + 描边；64×44，pixelsPerUnit = 高，scale 就是格数）。</summary>
        static Sprite ChipPlate(bool golden)
        {
            if (_chipPlates.TryGetValue(golden, out var hit) && hit != null) return hit;
            const int W = 64, H = 44;
            const float R = 7f, STROKE = 1.25f;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            Color top = golden ? new Color(1f, 0.886f, 0.478f) : new Color(0.173f, 0.2f, 0.208f);
            Color bottom = golden ? new Color(0.851f, 0.604f, 0f) : new Color(0.067f, 0.082f, 0.086f);
            Color stroke = golden ? new Color(1f, 0.953f, 0.722f) : new Color(0.824f, 0.882f, 0.863f, 0.55f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float cx = W * 0.5f, cy = H * 0.5f;
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - cx) - (W * 0.5f - R), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - cy) - (H * 0.5f - R), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - R;
                    Color c;
                    if (dist > 0f) c = new Color(0, 0, 0, 0);
                    else if (dist > -STROKE * 2f) c = stroke;
                    else c = Color.Lerp(bottom, top, (y + 0.5f) / H);
                    px[y * W + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), H);
            _chipPlates[golden] = sprite;
            return sprite;
        }

        // ---- SP 条 / 弹药格（render/units.js `_updateHud` 的 SP 段 + `_updateAmmoCuts`） ----

        /// <summary>`units.js` AMMO_BAR：弹药格条的厚度（相对血条）与最窄格宽（px）。</summary>
        const float AMMO_BAR_HEIGHT = 0.85f;
        const float AMMO_MIN_CELL = 2f;

        /// <summary>SP 条：暗底 + 填充（白 / 琥珀 / 金色随技能状态）+ 弹药格分隔线 + 充满时的加色光晕。</summary>
        sealed class SpBarView
        {
            public GameObject go;
            public SpriteRenderer bg, fill;
            public GameObject glowGo;
            public SpriteRenderer glow;
            public readonly List<SpriteRenderer> cuts = new List<SpriteRenderer>();
            public float h, k = -1f;
            public int want;
            public Color tint;
        }
        readonly Dictionary<int, SpBarView> _spBars = new Dictionary<int, SpBarView>();
        /// <summary>
        /// 单位 id → 包侧面板下发的技力条替换（`units.js setSpBar` 的 `spOverride`：`{ tint, fill }`）。
        /// 面板每帧无状态下发（不调用即保持上一帧的值），`null` 清掉；Fever 的全员共用条就走这条路。
        /// </summary>
        readonly Dictionary<int, Dictionary<string, object>> _spOverrides = new Dictionary<int, Dictionary<string, object>>();

        /// <summary>替换一条单位的技力条（`units.js setSpBar`）：`fill` 0…1、`tint` 0xRRGGBB，缺的字段按原样。</summary>
        public void SetSpBar(int id, Dictionary<string, object> spec)
        {
            if (spec == null) _spOverrides.Remove(id);
            else _spOverrides[id] = spec;
        }
        static Sprite _spGlowSprite;
        static Material _spGlowMat;

        /// <summary>SP 条是否在画 / 填充比例 / 条高（本地） / 弹药格分隔线数 / 光晕是否在画（冒烟断言用）。</summary>
        public bool SpBarVisible(int id)
            => _spBars.TryGetValue(id, out var b) && b != null && b.go != null && b.go.activeSelf;
        public float SpBarFill(int id) => _spBars.TryGetValue(id, out var b) && b != null ? b.k : -1f;
        public float SpBarHeight(int id) => _spBars.TryGetValue(id, out var b) && b != null ? b.h : -1f;
        public int SpBarCuts(int id) => _spBars.TryGetValue(id, out var b) && b != null ? b.want : -1;
        public bool SpGlowVisible(int id)
            => _spBars.TryGetValue(id, out var b) && b != null && b.glowGo != null && b.glowGo.activeSelf;
        public Color SpBarTint(int id) => _spBars.TryGetValue(id, out var b) && b != null ? b.tint : Color.clear;

        /// <summary>
        /// SP 条（`units.js` `_updateHud` 的 SP 段）：血条下方一条，`sp / spMax`（有 `ammo` 行时换成弹匣：
        /// `left / max`、黄色、按发数画分隔线）；技能中琥珀色、满格金色、并画一枚 `0.55 + 0.35·sin(6t)` 的加色光晕。
        /// 返回这一行占的高度（`spH + 1.5px`；没有 SP 条时为 0），下面的狼影 / 金币 / 元素行都按它下移。
        /// </summary>
        float SyncUnitSpBar(Unit u, GameObject marker, UnitSample s, bool visible, bool skillActive)
        {
            bool show = visible && u != null && u.alive && u.side != "enemy"
                && s != null && (s.spMax > 0 || s.ammo != null);
            if (!show)
            {
                if (_spBars.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return 0f;
            }
            if (!_spBars.TryGetValue(u.id, out var bar) || bar == null || bar.go == null)
                bar = MakeSpBar(marker, u.id);
            bar.go.SetActive(true);
            float hpY = 0.52f, bw = 0.92f, bh = 0.14f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out bw, out bh, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            bool hasAmmo = s.ammo != null && s.ammo.Count >= 2;
            double ammoLeft = hasAmmo ? Convert.ToDouble(s.ammo[0]) : 0;
            double ammoMax = hasAmmo ? Convert.ToDouble(s.ammo[1]) : 0;
            hasAmmo = hasAmmo && ammoMax >= 1;
            float spH = Mathf.Max(2f * HUD_PX, bh * (hasAmmo ? AMMO_BAR_HEIGHT : 0.6f));
            // 包侧面板整条替换（`units.js` 的 `spOverride`）：有有限的 `fill` / `tint` 就接管，
            // 否则照常按 ammo / sp 画。替换时不亮满技力光晕。
            var ov = _spOverrides.TryGetValue(u.id, out var ovSpec) ? ovSpec : null;
            double ovFillV = 0, ovTintV = 0;
            bool ovFill = ov != null && Fin(ov, "fill", out ovFillV);
            bool ovTint = ov != null && Fin(ov, "tint", out ovTintV);
            bool over = ovFill || ovTint;
            float k = over
                ? Mathf.Clamp01(ovFill ? (float)ovFillV : 1f)
                : (hasAmmo
                    ? Mathf.Clamp01((float)(ammoLeft / ammoMax))
                    : (s.spMax > 0 ? Mathf.Clamp01((float)(s.sp / s.spMax)) : 0f));
            bool ready = !over && !skillActive && k >= 0.999f;
            float sy = hpY - bh * 0.5f - spH * 0.5f - 1.5f * HUD_PX;
            float x0 = -bw * 0.5f + _hudDx;
            float alpha = UnitAlpha(u.id);
            bar.h = spH;
            bar.k = k;
            var bgc = PortBoardView.Palette("hpBack");
            bar.bg.transform.localPosition = new Vector3(x0 + bw * 0.5f, sy, 0f);
            bar.bg.transform.localScale = new Vector3(bw + 2f * HUD_PX, spH + 2f * HUD_PX, 1f);
            bar.bg.color = new Color(bgc.r, bgc.g, bgc.b, 0.85f * alpha);   // `units.js` spBg = bar(…, hpBack, 0.85)
            bar.fill.transform.localPosition = new Vector3(x0 + bw * k * 0.5f, sy, 0f);
            bar.fill.transform.localScale = new Vector3(bw * k, spH, 1f);
            var tint = ovTint ? Rgb((int)ovTintV)
                : hasAmmo ? PortBoardView.Palette("ammo")
                : skillActive ? PortBoardView.Palette("spActive")
                : ready ? PortBoardView.Palette("spReady")
                : PortBoardView.Palette("sp");
            bar.tint = tint;
            bar.fill.color = new Color(tint.r, tint.g, tint.b, alpha);
            // 弹药格分隔线：每发一条（格宽 < 2px 时不画）
            int n = hasAmmo ? Mathf.Max(0, Mathf.RoundToInt((float)ammoMax)) : 0;
            float step = n > 1 ? bw / n : 0f;
            int want = n > 1 && step >= AMMO_MIN_CELL * HUD_PX ? n - 1 : 0;
            bar.want = want;
            while (bar.cuts.Count < want)
            {
                var cutGo = new GameObject("cut" + bar.cuts.Count);
                cutGo.transform.SetParent(bar.go.transform, false);
                var cut = cutGo.AddComponent<SpriteRenderer>();
                cut.sprite = PortBoardView.White;
                cut.sortingOrder = 9;
                bar.cuts.Add(cut);
            }
            for (int i = 0; i < bar.cuts.Count; i++)
            {
                var cut = bar.cuts[i];
                bool on = i < want;
                if (cut != null) cut.gameObject.SetActive(on);
                if (!on) continue;
                cut.transform.localPosition = new Vector3(x0 + (i + 1) * step - 0.5f * HUD_PX, sy, 0f);
                cut.transform.localScale = new Vector3(HUD_PX, spH, 1f);
                cut.color = new Color(bgc.r, bgc.g, bgc.b, 0.9f * alpha);
            }
            // 满技力光晕（加色）：`0.55 + 0.35·sin(6t)`，大小 `spH·5`
            bar.glowGo.SetActive(ready);
            if (ready)
            {
                bar.glowGo.transform.localPosition = new Vector3(x0 + bw, sy, -0.01f);
                float gs = spH * 5f;
                bar.glowGo.transform.localScale = new Vector3(gs, gs, 1f);
                var gc = PortBoardView.Palette("spReady");
                float pulse = 0.55f + 0.35f * Mathf.Sin((float)_clock * 6f);
                bar.glow.color = new Color(gc.r, gc.g, gc.b, pulse * alpha);
            }
            return spH + 1.5f * HUD_PX;
        }

        SpBarView MakeSpBar(GameObject marker, int id)
        {
            var root = new GameObject("spbar");
            root.transform.SetParent(marker.transform, false);
            var bgGo = new GameObject("spbg");
            bgGo.transform.SetParent(root.transform, false);
            var bg = bgGo.AddComponent<SpriteRenderer>();
            bg.sprite = PortBoardView.White;
            bg.sortingOrder = 7;
            var fillGo = new GameObject("spfill");
            fillGo.transform.SetParent(root.transform, false);
            var fill = fillGo.AddComponent<SpriteRenderer>();
            fill.sprite = PortBoardView.White;
            fill.sortingOrder = 8;
            var glowGo = new GameObject("spglow");
            glowGo.transform.SetParent(root.transform, false);
            var glow = glowGo.AddComponent<SpriteRenderer>();
            glow.sprite = SpGlowSprite();
            if (_spGlowMat == null)
            {
                var sh = Shader.Find("Port/Additive");
                if (sh != null) _spGlowMat = new Material(sh) { name = "SpGlowAdditive" };
            }
            if (_spGlowMat != null) glow.sharedMaterial = _spGlowMat;
            glow.sortingOrder = 9;
            var view = new SpBarView { go = root, bg = bg, fill = fill, glowGo = glowGo, glow = glow };
            _spBars[id] = view;
            return view;
        }

        /// <summary>
        /// `textures.js` fxAtlas 的径向帧（`radial`）：白色，alpha 按 stops（offset, a）线性插值，
        /// 归一化半径 1 = 单元边界。`glow` / `orb` / `dot` 都是这一族。
        /// </summary>
        static Sprite RadialSprite(int n, (float at, float a)[] stops, string name)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f - n * 0.5f) / (n * 0.5f);
                    float dy = (y + 0.5f - n * 0.5f) / (n * 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r <= stops[0].at ? stops[0].a : stops[stops.Length - 1].a;
                    for (int i = 1; i < stops.Length; i++)
                    {
                        if (r > stops[i].at) continue;
                        float t = (r - stops[i - 1].at) / Mathf.Max(1e-6f, stops[i].at - stops[i - 1].at);
                        a = Mathf.Lerp(stops[i - 1].a, stops[i].a, t);
                        break;
                    }
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            tex.name = name;
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        /// <summary>SP 光晕贴图（`fxAtlas` 的 `glow`：128²，alpha 1 → 0.6 @ 0.25 → 0）。冒烟断言用。</summary>
        public static Sprite SpGlowIcon() => SpGlowSprite();

        static Sprite SpGlowSprite()
        {
            if (_spGlowSprite != null) return _spGlowSprite;
            // textures.js FX_DRAW.glow：[[0, 1], [0.25, 0.6], [1, 0]]
            _spGlowSprite = RadialSprite(128, new[] { (0f, 1f), (0.25f, 0.6f), (1f, 0f) }, "fx_glow");
            return _spGlowSprite;
        }

        // ---- 狼影 pips（render/units.js `_updateWolfPips`） ----

        /// <summary>`units.js` WOLF_PIPS：菱形对角线（格）、像素下限 / 上限、间距 / 上边距（px）、暗态 alpha。</summary>
        const float WOLF_PIP_SIZE = 0.1f;
        const float WOLF_PIP_MIN = 5f;
        const float WOLF_PIP_MAX = 9f;
        const float WOLF_PIP_GAP = 2f;
        const float WOLF_PIP_PAD = 1.5f;
        const float WOLF_PIP_DIM = 0.25f;

        /// <summary>伺夜的狼影行：每枚狼影一个菱形，前 `left` 枚点亮，其余压暗。</summary>
        sealed class WolfView
        {
            public GameObject go;
            public readonly List<SpriteRenderer> back = new List<SpriteRenderer>();
            public readonly List<SpriteRenderer> lit = new List<SpriteRenderer>();
            public int left, max;
        }
        readonly Dictionary<int, WolfView> _wolfPips = new Dictionary<int, WolfView>();

        /// <summary>狼影行是否在画 / 一共几枚 / 点亮几枚（冒烟断言用）。</summary>
        public bool WolfPipsVisible(int id)
            => _wolfPips.TryGetValue(id, out var w) && w != null && w.go != null && w.go.activeSelf;
        public int WolfPipsMax(int id) => _wolfPips.TryGetValue(id, out var w) && w != null ? w.max : 0;
        public int WolfPipsLit(int id) => _wolfPips.TryGetValue(id, out var w) && w != null ? w.left : 0;

        /// <summary>
        /// 狼影行（`units.js` 的 `_updateWolfPips`，快照 `wolves` = `[left, max]`）：血条正下方一排菱形，
        /// 前 `left` 枚是冷白色（`COLORS.wolf`），其余 0.25 alpha；暗底比亮面大 2px。返回这一行占的高度（本地空间），
        /// 元素量表要排在它下面。
        /// </summary>
        float SyncUnitWolfPips(Unit u, GameObject marker, UnitSample s, bool visible, float above = 0f)
        {
            bool show = visible && u != null && u.alive && u.side != "enemy"
                && s != null && s.wolves != null && s.wolves.Count >= 2;
            if (!show)
            {
                if (_wolfPips.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return 0f;
            }
            int max = Mathf.Clamp((int)Math.Round(Convert.ToDouble(s.wolves[1])), 0, 32);
            int left = Mathf.Clamp((int)Math.Round(Convert.ToDouble(s.wolves[0])), 0, max);
            if (!_wolfPips.TryGetValue(u.id, out var view) || view == null || view.go == null)
                view = MakeWolfPips(marker, u.id);
            view.go.SetActive(true);
            view.left = left;
            view.max = max;
            while (view.lit.Count < max)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    var child = new GameObject((pass == 0 ? "back" : "lit") + view.lit.Count);
                    child.transform.SetParent(view.go.transform, false);
                    child.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);   // 正方形转 45° = 菱形
                    var sr = child.AddComponent<SpriteRenderer>();
                    sr.sprite = PortBoardView.White;
                    sr.sortingOrder = pass == 0 ? 7 : 8;
                    (pass == 0 ? view.back : view.lit).Add(sr);
                }
            }
            float hpY = 0.52f, bw = 0.92f, bh = 0.14f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out bw, out bh, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            float top = hpY - bh * 0.5f - above;
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float d = Mathf.Clamp(sPx * WOLF_PIP_SIZE, WOLF_PIP_MIN, WOLF_PIP_MAX) / (sPx * 0.58f);   // 菱形对角线
            float side = d / 1.41421356f;                    // 正方形边长
            float cy = top - (WOLF_PIP_PAD + 1f) * HUD_PX - d * 0.5f;
            float x0 = -bw * 0.5f + _hudDx;
            float alpha = UnitAlpha(u.id);
            var backCol = PortBoardView.Palette("hpBack");
            var litCol = PortBoardView.Palette("wolf");
            for (int i = 0; i < view.lit.Count; i++)
            {
                bool on = i < max;
                var b = view.back[i];
                var l = view.lit[i];
                if (b != null) b.gameObject.SetActive(on);
                if (l != null) l.gameObject.SetActive(on);
                if (!on) continue;
                float cx = x0 + d * 0.5f + HUD_PX + i * (d + 2f * HUD_PX + WOLF_PIP_GAP * HUD_PX);
                float bs = side + 2f * HUD_PX;
                if (b != null)
                {
                    b.transform.localPosition = new Vector3(cx, cy, 0f);
                    b.transform.localScale = new Vector3(bs, bs, 1f);
                    b.color = new Color(backCol.r, backCol.g, backCol.b, 0.85f * alpha);
                }
                if (l != null)
                {
                    l.transform.localPosition = new Vector3(cx, cy, 0f);
                    l.transform.localScale = new Vector3(side, side, 1f);
                    float la = (i < left ? 1f : WOLF_PIP_DIM) * alpha;
                    l.color = new Color(litCol.r, litCol.g, litCol.b, la);
                }
            }
            return d + 2f * HUD_PX + WOLF_PIP_PAD * HUD_PX;
        }

        WolfView MakeWolfPips(GameObject marker, int id)
        {
            var root = new GameObject("wolfpips");
            root.transform.SetParent(marker.transform, false);
            var view = new WolfView { go = root };
            _wolfPips[id] = view;
            return view;
        }

        // ---- 金币行（render/units.js `_updateCoins`） ----

        /// <summary>金币行：一枚金币图标 + `n/max` 金色数字（JS 的 `coins` 行，16px 图标 + PIXI.Text）。</summary>
        sealed class CoinRowView
        {
            public GameObject go;
            public SpriteRenderer icon;
            public TextMesh label;
            public TextMesh[] strokes;
            public string text;
        }
        readonly Dictionary<int, CoinRowView> _coinRows = new Dictionary<int, CoinRowView>();
        static Sprite _coinSprite;

        /// <summary>金币行是否在画 / 文字内容（冒烟断言用）。</summary>
        public bool CoinRowVisible(int id)
            => _coinRows.TryGetValue(id, out var c) && c != null && c.go != null && c.go.activeSelf;
        public string CoinRowText(int id) => _coinRows.TryGetValue(id, out var c) && c != null ? c.text ?? "" : "";
        /// <summary>金币图标中心的本地 y（元素量表的下移量靠它验证）。</summary>
        public float CoinRowY(int id)
            => _coinRows.TryGetValue(id, out var c) && c != null && c.icon != null ? c.icon.transform.localPosition.y : float.NaN;

        /// <summary>
        /// 金币行（`units.js` 的 `_updateCoins`，快照 `coins` = `[n, max]`）：血条下方一枚金币 + `n/max` 金色数字，
        /// 16px 图标缩放到 `clamp(s·0.2, 10, 16)` 像素。返回这一行占的高度（本地空间）。
        /// </summary>
        float SyncUnitCoins(Unit u, GameObject marker, UnitSample s, bool visible, float above)
        {
            bool show = visible && u != null && u.alive && u.side != "enemy"
                && s != null && s.coins != null && s.coins.Count >= 2;
            if (!show)
            {
                if (_coinRows.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return 0f;
            }
            int left = Mathf.Max(0, (int)Math.Round(Convert.ToDouble(s.coins[0])));
            int max = Mathf.Max(0, (int)Math.Round(Convert.ToDouble(s.coins[1])));
            if (max <= 0)
            {
                if (_coinRows.TryGetValue(u.id, out var zero) && zero != null && zero.go != null) zero.go.SetActive(false);
                return 0f;
            }
            if (!_coinRows.TryGetValue(u.id, out var row) || row == null || row.go == null)
                row = MakeCoinRow(marker, u.id);
            row.go.SetActive(true);
            float hpY = 0.52f, bw = 0.92f, bh = 0.14f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out bw, out bh, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            float top = hpY - bh * 0.5f - above;
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float size = Mathf.Clamp(sPx * 0.2f, 10f, 16f);   // `clamp(s·0.2, 10, 16)` 像素
            float icon = size * HUD_PX;
            float cy = top - (3f + size * 0.5f) * HUD_PX;
            float x0 = -bw * 0.5f + _hudDx;
            float alpha = UnitAlpha(u.id);
            float z = 19f * (size / 16f) * HUD_PX;   // 文字左缘离图标左边的距离（JS 的 x = 19，整体按 size/16 缩放）
            row.icon.transform.localPosition = new Vector3(x0 + icon * 0.5f, cy, 0f);
            row.icon.transform.localScale = new Vector3(icon, icon, 1f);
            row.icon.color = new Color(1f, 1f, 1f, alpha);
            row.label.transform.localPosition = new Vector3(x0 + z, cy, -0.01f);
            row.label.transform.localScale = new Vector3(size / 10f, size / 10f, 1f);   // 文字按 10px 标定、随 size 缩放
            var lc = row.label.color;
            lc.a = alpha;
            row.label.color = lc;
            SetStrokeAlpha(row.strokes, alpha);
            string text = left + "/" + max;
            if (row.text != text)
            {
                row.text = text;
                row.label.text = text;
                SetStrokeText(row.strokes, text);
            }
            return (size + 8f) * HUD_PX;
        }

        CoinRowView MakeCoinRow(GameObject marker, int id)
        {
            var root = new GameObject("coins");
            root.transform.SetParent(marker.transform, false);
            var iconGo = new GameObject("icon");
            iconGo.transform.SetParent(root.transform, false);
            var icon = iconGo.AddComponent<SpriteRenderer>();
            icon.sprite = CoinSprite();
            icon.sortingOrder = 8;
            var labelGo = new GameObject("label");
            labelGo.transform.SetParent(root.transform, false);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.font = HudFont();
            tm.fontSize = 48;
            tm.characterSize = 0.13f;   // 量到字高约 0.2 世界单位（16px 文字缩到 10px）
            tm.anchor = TextAnchor.MiddleLeft;
            tm.alignment = TextAlignment.Left;
            tm.color = new Color(1f, 0.816f, 0.290f);   // #ffd04a
            tm.richText = false;
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null && tm.font != null) mr.sharedMaterial = tm.font.material;
            // PIXI.Text 的 `stroke: '#0b0f0e', strokeThickness: 3`（16px 字）：本地偏移 ≈ 3/16 · 字高
            var strokes = AddTextStroke(tm, 0.0647f);
            var view = new CoinRowView { go = root, icon = icon, label = tm, strokes = strokes };
            _coinRows[id] = view;
            return view;
        }

        /// <summary>
        /// 金币图标（`textures.js` FX_DRAW.coin，48²）：金盘 r20 `#ffc600` + 偏移 (−4,−4) 的亮盘 r11 `#fff2a8` +
        /// 深金 `$` `#c98f00`（bold 22px 的近似：竖笔 + 两段圆弧的 S）。
        /// </summary>
        public Sprite CoinIcon() => CoinSprite();

        static Sprite CoinSprite()
        {
            if (_coinSprite != null) return _coinSprite;
            const int N = 48;
            const float cx = 24f, cy = 24f;
            var gold = Rgb(0xffc600);
            var light = Rgb(0xfff2a8);
            var dark = Rgb(0xc98f00);
            var buf = new Color[N * N];   // 画布坐标（y 向下，最后翻转）
            void Put(int x, int y, Color c, float a)
            {
                if (a <= 0f) return;
                var d = buf[y * N + x];
                float oa = a + d.a * (1f - a);
                if (oa <= 1e-5f) { buf[y * N + x] = new Color(0f, 0f, 0f, 0f); return; }
                float s = a / oa, k = d.a * (1f - a) / oa;
                buf[y * N + x] = new Color(c.r * s + d.r * k, c.g * s + d.g * k, c.b * s + d.b * k, oa);
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float d1 = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    Put(x, y, gold, Mathf.Clamp01(20.5f - d1));
                    float d2 = Mathf.Sqrt((px - (cx - 4f)) * (px - (cx - 4f)) + (py - (cy - 4f)) * (py - (cy - 4f)));
                    if (d2 < 11.5f) Put(x, y, light, Mathf.Clamp01(11.5f - d2));
                }
            // `$`：竖笔 + S（上半圆开口向右、下半圆开口向左），笔画宽 1.4
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float bar = Mathf.Clamp01(1.4f - Mathf.Abs(px - cx)) * (Mathf.Abs(py - cy) <= 10.5f ? 1f : 0f);
                    float sUp = ArcCover(px, py, cx, cy - 3.2f, 4.6f, 0.2f * Mathf.PI, 1.15f * Mathf.PI, 1.4f);
                    float sDn = ArcCover(px, py, cx, cy + 3.2f, 4.6f, 1.2f * Mathf.PI, 2.15f * Mathf.PI, 1.4f);
                    float cov = Mathf.Max(bar, Mathf.Max(sUp, sDn));
                    Put(x, y, dark, cov);
                }
            var px32 = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var c = buf[y * N + x];
                    px32[(N - 1 - y) * N + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f));
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.SetPixels32(px32);
            tex.Apply();
            tex.name = "fx_coin";
            _coinSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            return _coinSprite;
        }

        /// <summary>一段圆弧的覆盖（半径 r、角度区间 [a0, a1]、半宽 w），用于金币的 `$`。</summary>
        static float ArcCover(float px, float py, float ax, float ay, float r, float a0, float a1, float w)
        {
            float dx = px - ax, dy = py - ay;
            float ang = Mathf.Atan2(dy, dx);
            while (ang < a0) ang += Mathf.PI * 2f;
            while (ang > a1 + Mathf.PI * 2f) ang -= Mathf.PI * 2f;
            float clamped = Mathf.Clamp(ang, a0, a1);
            float qx = ax + Mathf.Cos(clamped) * r, qy = ay + Mathf.Sin(clamped) * r;
            float d = Mathf.Sqrt((px - qx) * (px - qx) + (py - qy) * (py - qy));
            return Mathf.Clamp01(w + 0.5f - d);
        }

        // ---- 元素量表（render/units.js `_updateElementBar`） ----

        /// <summary>`units.js` EL_BAR：圆盘直径（格）、像素下限 / 上限、敌人系数、冷却脉动下限 / 频率。</summary>
        const float EL_BAR_ICON = 0.15f;
        const float EL_BAR_MIN = 8f;
        const float EL_BAR_MAX = 15f;
        const float EL_BAR_ENEMY = 0.8f;
        const float EL_BAR_PULSE = 0.45f;
        const float EL_BAR_PULSE_HZ = 1.5f;
        /// <summary>圆盘直径占图集格的比例（textures.js `HUD_DISC = 2 * DISC_R / RC`，43/64）。</summary>
        const float HUD_DISC = 43f / 64f;
        /// <summary>血条 / 护盾条创建时烙进 localScale 的 1px 边距（读取内部尺寸时要用同一个值）。</summary>
        const float HUD_PAD = 0.034f;
        /// <summary>1px 在**本单位**标记本地空间里的长度（`1 / (s · 0.58)`；s = 该单位处的像素/格）。</summary>
        float HUD_PX => _hudPx;
        float _hudPx = HUD_PAD;
        /// <summary>该位置的 1px（标记本地单位）：`s` 像素/格 → 1/s 格 → ÷ 0.58（标记根缩放）。</summary>
        float HudPxAt(float c, float r, float z)
        {
            float s = PortBoard3D.PixelsPerTile(ViewCamera, c, r, z, ViewHeight);
            return s > 1f ? 1f / (s * 0.58f) : HUD_PAD;
        }
        /// <summary>最近一次 `SyncUnitHud` 用的 1px 长度（冒烟断言用）。</summary>
        public float HudPx => HUD_PX;
        /// <summary>
        /// 血条 / Boss 条的尺寸（`units.js` `_updateHud`）：`bw = clamp(s·barWidth, 24, 96)`、
        /// `bh = clamp(s·0.075, 3, 7)`；Boss 用 2.2 / 0.12 与 260 / 12 的上限。`pad` 是该单位的 1px，
        /// 边框也用它（JS 恒为 1 CSS px），内尺寸记在 `PortBoardView.BarMetrics` 里供各子条读取。
        /// </summary>
        void ApplyBarSize(GameObject go, Unit u, float pad)
        {
            if (go == null || !(pad > 0f)) return;
            var bg = go.transform.Find("hpbg");
            if (bg == null) return;
            float sPx = 1f / (pad * 0.58f);
            bool boss = u != null && u.isBoss;
            float wPx = Mathf.Clamp(sPx * (boss ? 2.2f : 0.64f), 24f, boss ? 260f : 96f);
            float hPx = Mathf.Clamp(sPx * (boss ? 0.12f : 0.075f), 3f, boss ? 12f : 7f);
            float bw = wPx / (sPx * 0.58f), bh = hPx / (sPx * 0.58f);
            PortBoardView.SetBarMetrics(go, bw, bh, pad);
            // 血条中心在头顶锚点下方 4px（`units.js` 的 `let cy = y - 4`）；其余行都从 hpbg.y 往下排
            if (!_barAnchor.TryGetValue(u != null ? u.id : 0, out var anchor))
            {
                anchor = bg.localPosition.y;
                _barAnchor[u != null ? u.id : 0] = anchor;
            }
            bg.localPosition = new Vector3(bg.localPosition.x, anchor - 4f * pad, bg.localPosition.z);
        }

        /// <summary>
        /// 装置血条的尺寸（`units.js` DeviceView.update）：`bw = clamp(s·0.7, 24, 90)`、`bh = clamp(s·0.06, 3, 6)`；
        /// 与普通单位不同，装置条没有 4px 下移（JS 的 hud 直接摆在盒顶 + 0.35 的投影点）。
        /// </summary>
        void ApplyDeviceBarSize(GameObject go, float pad)
        {
            if (go == null || !(pad > 0f)) return;
            var bg = go.transform.Find("hpbg");
            if (bg == null) return;
            float sPx = 1f / (pad * 0.58f);
            float wPx = Mathf.Clamp(sPx * 0.7f, 24f, 90f);
            float hPx = Mathf.Clamp(sPx * 0.06f, 3f, 6f);
            float bw = wPx / (sPx * 0.58f), bh = hPx / (sPx * 0.58f);
            PortBoardView.SetBarMetrics(go, bw, bh, pad);
        }
        readonly Dictionary<int, float> _hudPxById = new Dictionary<int, float>();
        /// <summary>血条锚点（头顶，标记本地 y；`units.js` 的 `headTiles`/`headroom`）。HUD 中心 = 锚点 − 4px。</summary>
        readonly Dictionary<int, float> _barAnchor = new Dictionary<int, float>();
        /// <summary>某个单位这一帧用的 1px 长度（冒烟断言用）。</summary>
        public float HudPxOf(int id) => _hudPxById.TryGetValue(id, out var v) ? v : HUD_PAD;
        /// <summary>`units.js` Boss 血条抖动：时长 0.25 秒、频率 90 rad/s、幅度 10px。</summary>
        const float HUD_SHAKE_TIME = 0.25f;
        const float HUD_SHAKE_HZ = 90f;
        const float HUD_SHAKE_PX = 10f;
        /// <summary>`units.js` NO_HP_BAR：这一件召唤物不画血条。</summary>
        const string NO_HP_BAR_ID = "token_10031_swire2_gdtrap";

        /// <summary>`textures.js` ELEMENT_RING：圆盘底色、爆发冷却 时回填条的亮色与字形色。</summary>
        static readonly Dictionary<string, (Color disc, Color tint, Color glyph)> ELEMENT_RING =
            new Dictionary<string, (Color disc, Color tint, Color glyph)>
            {
                ["neural"] = (Rgb(0x13806c), Rgb(0x1fae93), Rgb(0xbfe6df)),
                ["erosion"] = (Rgb(0x2d5d86), Rgb(0x4a8cc4), Rgb(0xcfdcea)),
                ["burn"] = (Rgb(0x8f3512), Rgb(0xe0632c), Rgb(0xf0cdbd)),
                ["apoptosis"] = (Rgb(0x363338), Rgb(0x9c8fb0), Rgb(0xbdb8c2)),
                ["necrosis"] = (Rgb(0x363338), Rgb(0x9c8fb0), Rgb(0xbdb8c2)),
            };

        static Color Rgb(int rgb) => PortBoardView.FromRgb(rgb);

        /// <summary>`Number.isFinite(v)`：只认真实的有限数字（数字串不算；构造出来的 int 也当数字）。</summary>
        static bool Fin(Dictionary<string, object> d, string key, out double value)
        {
            value = 0;
            if (d == null || !d.TryGetValue(key, out var v)) return false;
            if (v is int iv) { value = iv; return true; }
            if (!(v is double dv) || double.IsNaN(dv) || double.IsInfinity(dv)) return false;
            value = dv;
            return true;
        }

        /// <summary>元素量表的一个视图：圆盘 + 暗底条 + 回填条（`_updateElementBar` 的 r）。</summary>
        sealed class ElementBarView
        {
            public GameObject go;
            public SpriteRenderer bg, fill, disc;
            public string el;
            /// <summary>圆盘贴图的缓存键（元素 + 是否敌人；敌人盘没有字形）。</summary>
            public string discKey;
            /// <summary>这一帧画出的回填比例（0…1；`elementLeft()`）。</summary>
            public float k = -1f;
            public float discAlpha = 1f;
        }
        readonly Dictionary<int, ElementBarView> _elBars = new Dictionary<int, ElementBarView>();
        static readonly Dictionary<string, Sprite> _elDiscs = new Dictionary<string, Sprite>();

        /// <summary>元素量表是否在画（冒烟断言用）。</summary>
        public bool ElementBarVisible(int id)
            => _elBars.TryGetValue(id, out var b) && b != null && b.go != null && b.go.activeSelf;
        /// <summary>量表画出的回填比例（0…1；没有量表 −1；冒烟断言用）。</summary>
        public float ElementFill(int id) => _elBars.TryGetValue(id, out var b) && b != null ? b.k : -1f;
        /// <summary>量表当前用的元素（`neural` / `erosion` / `burn` / `apoptosis` / `necrosis`；没有返回 null）。</summary>
        public string ElementColorId(int id) => _elBars.TryGetValue(id, out var b) && b != null ? b.el : null;
        /// <summary>圆盘的最终 alpha（含冷却脉动；没有量表 −1）。</summary>
        public float ElementDiscAlpha(int id) => _elBars.TryGetValue(id, out var b) && b != null ? b.discAlpha : -1f;
        /// <summary>回填条的颜色（白色 = 剩余元素值；冷却中是元素的 tint）。</summary>
        public Color ElementFillColor(int id)
            => _elBars.TryGetValue(id, out var b) && b != null && b.fill != null ? b.fill.color : Color.clear;
        /// <summary>元素圆盘这一帧的直径（标记本地；冒烟断言用）。</summary>
        public float ElementDiscSize(int id)
            => _elBars.TryGetValue(id, out var b) && b?.disc != null ? b.disc.transform.localScale.x * HUD_DISC : -1f;

        /// <summary>
        /// 元素量表（`units.js` 的 `_updateElementBar`）：血条下方最左一枚元素圆盘，右边到血条右端一条回填条。
        /// 平时条是白色、长度 = 剩余元素值（1 − fill）；爆发冷却时条按元素亮色从 0 回填到满
        /// （`1 − (until − t) / dur`）、圆盘 alpha 在 0.45…1 之间脉动（`EL_BAR.pulse` / `pulseHz`，真实时钟）。
        /// 圆盘里是官方字形（靶心 / 水滴 / 火焰 / 眼形），见 `ElementGlyph`。
        /// `above` 是它上面已经占掉的行高（SP / 弹药 / 狼影 / 金币 / 能量）。
        /// </summary>
        void SyncUnitElementBar(Unit u, GameObject marker, UnitSample s, bool visible, float above = 0f)
        {
            bool show = visible && u != null && u.alive && s != null && !string.IsNullOrEmpty(s.el);
            if (!show)
            {
                if (_elBars.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return;
            }
            if (!_elBars.TryGetValue(u.id, out var bar) || bar == null || bar.go == null)
                bar = MakeElementBar(marker, u.id);
            bar.go.SetActive(true);
            // 血条的真实 y / 宽（挂上骨架后血条被抬到头顶，元素行跟着走）
            float hpY = 0.52f, bw = 0.92f, bh = 0.14f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out bw, out bh, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            // 行位置：血条底边下 1px，再让开上面已经占掉的行（SP 条 / 弹药 / 狼影 / 金币 / 能量）
            float top = hpY - bh * 0.5f - HUD_PX - above;
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float d = Mathf.Clamp(sPx * EL_BAR_ICON, EL_BAR_MIN, EL_BAR_MAX)
                      * (u.side == "enemy" ? EL_BAR_ENEMY : 1f) / (sPx * 0.58f);
            float cy = top - HUD_PX - d * 0.5f;
            float x0 = -bw * 0.5f + _hudDx;
            var discT = bar.disc.transform;
            discT.localPosition = new Vector3(x0 + d * 0.5f, cy, 0f);
            float quad = d / HUD_DISC;   // 圆盘只占图集格的 HUD_DISC，精灵方块要放大回去
            discT.localScale = new Vector3(quad, quad, 1f);
            float bx = x0 + d + 2f * HUD_PX;
            float w = Mathf.Max(4f * HUD_PX, x0 + bw - bx);
            float h = Mathf.Max(2f * HUD_PX, 0.6f * bh);   // 回填条与 SP 条同高
            bar.bg.transform.localPosition = new Vector3(bx + w * 0.5f, cy, 0f);
            bar.bg.transform.localScale = new Vector3(w + 2f * HUD_PX, h + 2f * HUD_PX, 1f);
            double gameT = useInterp && Buffer != null && !double.IsNaN(Buffer.renderT) ? Buffer.renderT : Battle.time;
            bool cooling = s.elDur > 0 && s.elUntil > 0;
            float k = cooling
                ? Mathf.Clamp01((float)(1 - (s.elUntil - gameT) / s.elDur))
                : Mathf.Clamp01((float)(1 - s.elFill));
            bar.k = k;
            bar.fill.enabled = k > 0f;
            bar.fill.transform.localPosition = new Vector3(bx + w * k * 0.5f, cy, 0f);
            bar.fill.transform.localScale = new Vector3(w * k, h, 1f);
            float alpha = UnitAlpha(u.id);
            float pulse = EL_BAR_PULSE + (1f - EL_BAR_PULSE)
                * (0.5f + 0.5f * Mathf.Cos((float)_clock * Mathf.PI * 2f * EL_BAR_PULSE_HZ));
            bar.discAlpha = cooling ? alpha * pulse : alpha;
            bar.disc.color = new Color(1f, 1f, 1f, bar.discAlpha);
            var el = ELEMENT_RING.TryGetValue(s.el, out var ring) ? ring : ELEMENT_RING["burn"];
            // 干员的圆盘带元素字形，敌人是纯色圆盘（hudRings 的 disc / discEnemy）
            string discKey = s.el + (u.side == "enemy" ? ":e" : ":a");
            if (bar.discKey != discKey)
            {
                bar.discKey = discKey;
                bar.el = s.el;
                bar.disc.sprite = ElementDisc(s.el, u.side == "enemy");
            }
            var bgc = PortBoardView.Palette("hpBack");
            bar.bg.color = new Color(bgc.r, bgc.g, bgc.b, 0.85f * alpha);
            var tint = cooling ? el.tint : Color.white;
            bar.fill.color = new Color(tint.r, tint.g, tint.b, alpha);
        }

        ElementBarView MakeElementBar(GameObject marker, int id)
        {
            var root = new GameObject("elbar");
            root.transform.SetParent(marker.transform, false);
            var bgGo = new GameObject("elbg");
            bgGo.transform.SetParent(root.transform, false);
            var bg = bgGo.AddComponent<SpriteRenderer>();
            bg.sprite = PortBoardView.White;
            bg.sortingOrder = 7;
            var fillGo = new GameObject("elfill");
            fillGo.transform.SetParent(root.transform, false);
            var fill = fillGo.AddComponent<SpriteRenderer>();
            fill.sprite = PortBoardView.White;
            fill.sortingOrder = 8;
            var discGo = new GameObject("eldisc");
            discGo.transform.SetParent(root.transform, false);
            var disc = discGo.AddComponent<SpriteRenderer>();
            disc.sortingOrder = 8;
            var view = new ElementBarView { go = root, bg = bg, fill = fill, disc = disc };
            _elBars[id] = view;
            return view;
        }

        /// <summary>
        /// 元素圆盘（textures.js `hudRings` 的 64×64 单元）：元素底色 + 官方字形（`drawElementGlyph` 的 canvas 路径
        /// 逐点重画：神经靶心 / 侵蚀水滴 + 浪 / 灼燃火焰（内焰挖空）/ 凋亡眼形）+ 内圈亮边 + 外圈暗边。
        /// 敌人是纯色盘（`discEnemy`）。
        /// </summary>
        static Sprite ElementDisc(string el, bool enemy = false)
        {
            string key = el + (enemy ? ":e" : ":a");
            if (_elDiscs.TryGetValue(key, out var hit) && hit != null) return hit;
            const int RC = 64;
            const float DISC_R = 21.5f, cx = RC * 0.5f, cy = RC * 0.5f;
            var ring = ELEMENT_RING.TryGetValue(el, out var r) ? r : ELEMENT_RING["burn"];
            var buf = new Color[RC * RC];   // 画布坐标（y 向下，最后翻转进贴图）
            for (int y = 0; y < RC; y++)
                for (int x = 0; x < RC; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float cover = Mathf.Clamp01(DISC_R + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    if (cover > 0f) buf[y * RC + x] = new Color(ring.disc.r, ring.disc.g, ring.disc.b, cover);
                }
            if (!enemy) ElementGlyph(buf, RC, el, ring.glyph);
            // discRim：内圈亮边（白色 0.5、3px、半径 DISC_R−2.5）+ 外圈暗边（黑色 0.55、1.5px、半径 DISC_R）
            for (int y = 0; y < RC; y++)
                for (int x = 0; x < RC; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Blend(buf, y * RC + x, Color.white, Mathf.Clamp01(2f - Mathf.Abs(dist - (DISC_R - 2.5f))) * 0.5f);
                    Blend(buf, y * RC + x, Color.black, Mathf.Clamp01(1.25f - Mathf.Abs(dist - DISC_R)) * 0.55f);
                }
            var px = new Color32[RC * RC];
            for (int y = 0; y < RC; y++)
                for (int x = 0; x < RC; x++)
                {
                    var c = buf[y * RC + x];
                    px[(RC - 1 - y) * RC + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f));
                }
            var tex = new Texture2D(RC, RC, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, RC, RC), new Vector2(0.5f, 0.5f), RC);
            _elDiscs[key] = sprite;
            return sprite;
        }

        /// <summary>元素圆盘字形里（内圈，不含边）接近字形色的像素数（冒烟断言用；敌人盘 0）。</summary>
        public int ElementGlyphPixels(string el, bool enemy = false)
        {
            int n = 0;
            foreach (var (x, y, c) in GlyphPixels(el, enemy)) n++;
            return n;
        }

        /// <summary>字形像素位置 + 颜色的 FNV 哈希（冒烟断言用：四种字形互不相同）。</summary>
        public int ElementGlyphHash(string el, bool enemy = false)
        {
            int h = unchecked((int)2166136261);
            foreach (var (x, y, c) in GlyphPixels(el, enemy))
            {
                h = unchecked((h ^ (x * 131 + y * 977 + c.r * 7 + c.g * 13 + c.b * 29)) * 16777619);
            }
            return h;
        }

        /// <summary>圆盘贴图里落在字形色容差内、且在内圈（半径 17.5，避开亮边）的像素。</summary>
        IEnumerable<(int, int, Color32)> GlyphPixels(string el, bool enemy)
        {
            var ring = ELEMENT_RING.TryGetValue(el, out var r) ? r : ELEMENT_RING["burn"];
            var px = ElementDisc(el, enemy).texture.GetPixels32();
            const int RC = 64;
            for (int y = 0; y < RC; y++)
                for (int x = 0; x < RC; x++)
                {
                    float dx = x + 0.5f - RC * 0.5f, dy = y + 0.5f - RC * 0.5f;
                    if (dx * dx + dy * dy > 17.5f * 17.5f) continue;
                    var c = px[y * RC + x];
                    if (c.a < 150) continue;
                    if (Mathf.Abs(c.r / 255f - ring.glyph.r) > 0.06f) continue;
                    if (Mathf.Abs(c.g / 255f - ring.glyph.g) > 0.06f) continue;
                    if (Mathf.Abs(c.b / 255f - ring.glyph.b) > 0.06f) continue;
                    yield return (x, y, c);
                }
        }

        // ---- 字形光栅（canvas 路径 → 像素；画布坐标 y 向下、圆盘中心 32,32） ----

        static void Blend(Color[] buf, int i, Color src, float a)
        {
            if (a <= 0f) return;
            var dst = buf[i];
            a = Mathf.Clamp01(a);
            float outA = a + dst.a * (1f - a);
            if (outA <= 1e-5f) { buf[i] = new Color(0f, 0f, 0f, 0f); return; }
            float s = a / outA, k = dst.a * (1f - a) / outA;
            buf[i] = new Color(src.r * s + dst.r * k, src.g * s + dst.g * k, src.b * s + dst.b * k, outA);
        }

        static void PathArc(List<Vector2> p, float cx, float cy, float r, float a0, float a1, int n = 64)
        {
            for (int i = 0; i <= n; i++)
            {
                float a = a0 + (a1 - a0) * i / n;
                p.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
        }

        static void PathQuad(List<Vector2> p, Vector2 a, Vector2 c, Vector2 b, int n = 16)
        {
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n, it = 1f - t;
                p.Add(it * it * a + 2f * it * t * c + t * t * b);
            }
        }

        static void PathCubic(List<Vector2> p, Vector2 a, Vector2 c1, Vector2 c2, Vector2 b, int n = 16)
        {
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n, it = 1f - t;
                p.Add(it * it * it * a + 3f * it * it * t * c1 + 3f * it * t * t * c2 + t * t * t * b);
            }
        }

        /// <summary>even-odd 规则的点在多边形内。</summary>
        static bool Inside(List<Vector2> poly, float x, float y)
        {
            bool hit = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                var a = poly[i];
                var b = poly[j];
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) hit = !hit;
            }
            return hit;
        }

        static float SegDist2(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            var q = a + ab * t;
            return (p - q).sqrMagnitude;
        }

        /// <summary>多边形填充（3×3 超采样；`clipR` 外跳过，对应 canvas 的圆盘裁剪）。</summary>
        static void FillPoly(Color[] buf, int rc, List<Vector2> poly, Color col)
        {
            const float cx = 32f, cy = 32f, clipR = 20.5f;
            for (int y = 0; y < rc; y++)
                for (int x = 0; x < rc; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy > clipR * clipR) continue;
                    int cov = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (Inside(poly, x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) cov++;
                    if (cov > 0) Blend(buf, y * rc + x, col, cov / 9f);
                }
        }

        /// <summary>折线描边（按到线段的距离做覆盖，圆头 / 圆角自然成立）。</summary>
        static void StrokePoly(Color[] buf, int rc, List<Vector2> poly, bool closed, float w, Color col)
        {
            const float cx = 32f, cy = 32f, clipR = 20.5f;
            float half = w * 0.5f;
            int segs = closed ? poly.Count : poly.Count - 1;
            for (int y = 0; y < rc; y++)
                for (int x = 0; x < rc; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float dx = p.x - cx, dy = p.y - cy;
                    if (dx * dx + dy * dy > clipR * clipR) continue;
                    float d2 = float.MaxValue;
                    for (int i = 0; i < segs; i++)
                    {
                        float dd = SegDist2(p, poly[i], poly[(i + 1) % poly.Count]);
                        if (dd < d2) d2 = dd;
                    }
                    float cov = Mathf.Clamp01(half + 0.5f - Mathf.Sqrt(d2));
                    if (cov > 0f) Blend(buf, y * rc + x, col, cov);
                }
        }

        /// <summary>destination-out：按多边形的覆盖率乘掉已有 alpha（火焰的内焰）。</summary>
        static void ErasePoly(Color[] buf, int rc, List<Vector2> poly)
        {
            for (int y = 0; y < rc; y++)
                for (int x = 0; x < rc; x++)
                {
                    int cov = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (Inside(poly, x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) cov++;
                    if (cov <= 0) continue;
                    var c = buf[y * rc + x];
                    c.a *= 1f - cov / 9f;
                    buf[y * rc + x] = c;
                }
        }

        /// <summary>`drawElementGlyph` 的四种元素字形（canvas 路径逐点重画）。</summary>
        static void ElementGlyph(Color[] buf, int rc, string el, Color col)
        {
            const float cx = 32f, cy = 32f;
            if (el == "neural")
            {
                // 同心靶心：两个圆环 + 中心实心点
                var p = new List<Vector2>(); PathArc(p, cx, cy, 12f, 0f, Mathf.PI * 2f);
                StrokePoly(buf, rc, p, true, 2.4f, col);
                p = new List<Vector2>(); PathArc(p, cx, cy, 7f, 0f, Mathf.PI * 2f);
                StrokePoly(buf, rc, p, true, 2.4f, col);
                p = new List<Vector2>(); PathArc(p, cx, cy, 2.6f, 0f, Mathf.PI * 2f);
                FillPoly(buf, rc, p, col);
            }
            else if (el == "erosion")
            {
                // 一大一小两滴水 + 底下的浪
                Drop(buf, rc, cx - 3f, cy - 1f, 5.6f, col);
                Drop(buf, rc, cx + 7.5f, cy + 2f, 3.1f, col);
                var p = new List<Vector2> { new Vector2(cx - 13f, cy + 11f) };
                PathQuad(p, new Vector2(cx - 13f, cy + 11f), new Vector2(cx - 6.5f, cy + 7f), new Vector2(cx, cy + 11f));
                PathQuad(p, new Vector2(cx, cy + 11f), new Vector2(cx + 6.5f, cy + 15f), new Vector2(cx + 13f, cy + 11f));
                StrokePoly(buf, rc, p, false, 2.2f, col);
            }
            else if (el == "burn")
            {
                var p = new List<Vector2> { new Vector2(cx, cy - 13f) };
                PathQuad(p, new Vector2(cx, cy - 13f), new Vector2(cx + 11f, cy - 1f), new Vector2(cx + 7f, cy + 9f));
                PathQuad(p, new Vector2(cx + 7f, cy + 9f), new Vector2(cx, cy + 14f), new Vector2(cx - 7f, cy + 9f));
                PathQuad(p, new Vector2(cx - 7f, cy + 9f), new Vector2(cx - 11f, cy - 1f), new Vector2(cx - 2f, cy - 5f));
                PathQuad(p, new Vector2(cx - 2f, cy - 5f), new Vector2(cx - 1f, cy - 9f), new Vector2(cx, cy - 13f));
                FillPoly(buf, rc, p, col);
                // 内焰：destination-out 挖空
                var q = new List<Vector2> { new Vector2(cx, cy - 1f) };
                PathQuad(q, new Vector2(cx, cy - 1f), new Vector2(cx + 5f, cy + 5f), new Vector2(cx + 2f, cy + 9f));
                PathQuad(q, new Vector2(cx + 2f, cy + 9f), new Vector2(cx - 2f, cy + 11f), new Vector2(cx - 4f, cy + 7f));
                PathQuad(q, new Vector2(cx - 4f, cy + 7f), new Vector2(cx - 4f, cy + 3f), new Vector2(cx, cy - 1f));
                ErasePoly(buf, rc, q);
            }
            else
            {
                // 凋亡：眼形菱形（描边 + 内芯实心）
                var p = new List<Vector2>
                {
                    new Vector2(cx - 13f, cy), new Vector2(cx, cy - 8f),
                    new Vector2(cx + 13f, cy), new Vector2(cx, cy + 8f),
                };
                StrokePoly(buf, rc, p, true, 2.2f, col);
                var q = new List<Vector2>
                {
                    new Vector2(cx - 6f, cy), new Vector2(cx, cy - 3.5f),
                    new Vector2(cx + 6f, cy), new Vector2(cx, cy + 3.5f),
                };
                FillPoly(buf, rc, q, col);
            }
        }

        /// <summary>erosion 的水滴：顶点 → 右侧三次曲线 → 底部半圆 → 左侧三次曲线。</summary>
        static void Drop(Color[] buf, int rc, float x, float y, float r, Color col)
        {
            var p = new List<Vector2> { new Vector2(x, y - r * 2.1f) };
            PathCubic(p, new Vector2(x, y - r * 2.1f), new Vector2(x + r * 0.5f, y - r * 1.2f),
                new Vector2(x + r, y - r * 0.5f), new Vector2(x + r, y + r * 0.1f));
            PathArc(p, x, y + r * 0.1f, r, 0f, Mathf.PI, 32);
            PathCubic(p, new Vector2(x - r, y + r * 0.1f), new Vector2(x - r, y - r * 0.5f),
                new Vector2(x - r * 0.5f, y - r * 1.2f), new Vector2(x, y - r * 2.1f));
            FillPoly(buf, rc, p, col);
        }

        // ---- 阻挡标记（render/units.js 的 blockIcon） ----
        /// <summary>`units.js` blockIcon：敌人被阻挡时脚下的一枚橙色箭头（无底盘）。</summary>
        sealed class BlockIconView
        {
            public GameObject go;
            public SpriteRenderer sr;
        }
        readonly Dictionary<int, BlockIconView> _blockIcons = new Dictionary<int, BlockIconView>();
        static Sprite _blockIconSprite;

        /// <summary>阻挡标记是否在画 / 它在标记本地空间里的 x（冒烟断言用）。</summary>
        public bool BlockIconVisible(int id)
            => _blockIcons.TryGetValue(id, out var b) && b != null && b.go != null && b.go.activeSelf;
        public float BlockIconX(int id)
            => _blockIcons.TryGetValue(id, out var b) && b != null && b.sr != null ? b.sr.transform.localPosition.x : float.NaN;

        /// <summary>
        /// 阻挡标记（`units.js` `_updateHud` 末段）：被阻挡的敌人在脚下画一枚橙色箭头，位置按绘制朝向偏 ±0.34 格
        /// （`visFacing`）、离地 0.04 格，大小 `clamp(s·0.22, 9, 22)` px（≈0.22 格），朝向为负时水平镜像，alpha 0.85。
        /// </summary>
        void SyncUnitBlockIcon(Unit u, GameObject marker, bool visible)
        {
            bool show = visible && u != null && u.alive && u.side == "enemy"
                && (Snapshot.FlagsOf(u) & Snapshot.UF.BLOCKED) != 0;
            if (!show)
            {
                if (_blockIcons.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return;
            }
            if (!_blockIcons.TryGetValue(u.id, out var view) || view == null || view.go == null)
            {
                var go = new GameObject("blocked");
                go.transform.SetParent(marker.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = BlockIconSprite();
                sr.sortingOrder = 9;
                view = new BlockIconView { go = go, sr = sr };
                _blockIcons[u.id] = view;
            }
            view.go.SetActive(true);
            int facing = _spineFacing.TryGetValue(u.id, out var f) ? f : -1;
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float size = Mathf.Clamp(sPx * 0.22f, 9f, 22f) / (sPx * 0.58f);   // `clamp(s·0.22, 9, 22)` px
            view.sr.transform.localPosition = new Vector3(facing * 0.34f / 0.58f, -0.04f / 0.58f, 0f);
            view.sr.transform.localScale = new Vector3(facing < 0 ? -size : size, size, 1f);
            view.sr.color = new Color(1f, 1f, 1f, 0.85f * UnitAlpha(u.id));
        }

        /// <summary>阻挡图标（textures.js `drawStatusIcon('blocked')`）：32² 透明底上的橙色箭头。</summary>
        static Sprite BlockIconSprite()
        {
            if (_blockIconSprite != null) return _blockIconSprite;
            const int N = 32;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            var col = new Color(1f, 0.612f, 0.2f);   // #ff9c33
            // 多边形（以中心为原点，JS 的坐标 y 向下 → Unity 的 y 向上取反）：(-12,-9)(-4,-9)(5,0)(-4,9)(-12,9)(-3,0)
            var poly = new[]
            {
                new Vector2(-12f, -9f), new Vector2(-4f, -9f), new Vector2(5f, 0f),
                new Vector2(-4f, 9f), new Vector2(-12f, 9f), new Vector2(-3f, 0f),
            };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // 2×2 超采样求覆盖，边缘不那么硬
                    float acc = 0f;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float fx = x + 0.25f + sx * 0.5f - N * 0.5f;
                            float fy = -(y + 0.25f + sy * 0.5f - N * 0.5f);
                            if (InPolygon(fx, fy, poly)) acc += 0.25f;
                        }
                    var c = col;
                    c.a = acc;
                    px[y * N + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            _blockIconSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            return _blockIconSprite;
        }

        static bool InPolygon(float px, float py, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > py) != (poly[j].y > py))
                    && (px < (poly[j].x - poly[i].x) * (py - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                    inside = !inside;
            }
            return inside;
        }

        // ---- 朝向楔形（render/units.js `facingArrow`） ----

        /// <summary>脚下的橙色朝向箭头（`units.js` 1753-1778 的 `facingArrow`）。</summary>
        sealed class FacingView
        {
            public GameObject go;
            public SpriteRenderer sr;
        }
        readonly Dictionary<int, FacingView> _facings = new Dictionary<int, FacingView>();
        static Sprite _chevronSprite;

        /// <summary>朝向楔形是否在画 / 它的本地旋转与缩放（冒烟断言用）。</summary>
        public bool FacingVisible(int id)
            => _facings.TryGetValue(id, out var f) && f != null && f.go != null && f.go.activeSelf;
        public float FacingRotation(int id)
            => _facings.TryGetValue(id, out var f) && f != null && f.sr != null
                ? f.sr.transform.localEulerAngles.z : float.NaN;
        public Vector3 FacingScale(int id)
            => _facings.TryGetValue(id, out var f) && f != null && f.sr != null
                ? f.sr.transform.localScale : Vector3.zero;
        public Vector3 FacingPosition(int id)
            => _facings.TryGetValue(id, out var f) && f != null && f.sr != null
                ? f.sr.transform.localPosition : Vector3.zero;

        /// <summary>
        /// 朝向楔形：我方干员（`hasDir && kind !== 'device'`）活着、没被抬起时，在脚下沿部署方向 0.36 格处画一枚橙色
        /// `chevron`（贴图朝右），按方向旋转；横向方向（LEFT / RIGHT）在垂直方向压到 0.8；alpha 0.9 × 单位透明度。
        /// 3D 机位按 JS 的做法用两次 `cam.project` 取屏幕方向 / 长度（UP / DOWN 会被压短 → `along`），
        /// 2D 俯视直接用棋盘方向（投影是正交的，两者等价）。准备阶段的 `_showFacing` 分支不适用。
        /// </summary>
        void SyncUnitFacing(Unit u, GameObject marker, bool visible, double px, double py)
        {
            bool show = visible && u != null && u.alive && u.side == "ally" && u.kind == "op"
                && UnitHover(u.id) <= 0f;
            if (!show)
            {
                if (_facings.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return;
            }
            if (!_facings.TryGetValue(u.id, out var view) || view == null || view.go == null)
            {
                var go = new GameObject("facing");
                go.transform.SetParent(marker.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ChevronSprite();
                sr.sortingOrder = 4;   // JS 的 groundFx 层：在单位色块 / 头像下面
                view = new FacingView { go = go, sr = sr };
                _facings[u.id] = view;
            }
            view.go.SetActive(true);
            float sx, sy;
            switch (u.dir)
            {
                case "UP": sx = 0f; sy = 1f; break;
                case "DOWN": sx = 0f; sy = -1f; break;
                case "LEFT": sx = -1f; sy = 0f; break;
                default: sx = 1f; sy = 0f; break;
            }
            float lx = sx * 0.36f / 0.58f, ly = sy * 0.36f / 0.58f;
            float ang = Mathf.Atan2(sy, sx) * Mathf.Rad2Deg;
            float along = 1f;
            if (use3D && Proj != null)
            {
                // units.js 1767-1776：中心与偏移点各投影一次，方向 / 长度都取屏幕上的
                var c0 = Proj.Project(px, py, 0.01);
                var fa = Proj.Project(px + 0.36 * sx, py + 0.36 * sy, 0.01);
                double perTile = Proj.ScaleAt(px, py, 0.01);
                if (perTile > 1e-4)
                {
                    double vx = fa.x - c0.x, vy = fa.y - c0.y;
                    double len = Math.Sqrt(vx * vx + vy * vy);
                    along = (float)Math.Max(0.35, Math.Min(1.2, len / (perTile * 0.36)));
                    ang = (float)(-Math.Atan2(vy, vx) * Mathf.Rad2Deg);   // JS 的屏幕 y 向下
                    lx = (float)(vx / perTile / 0.58);
                    ly = (float)(-vy / perTile / 0.58);
                }
            }
            float size = 0.22f / 0.58f;                 // fxAtlas 的 chevron 是 64²，`s · 0.22`
            float perp = sy != 0f ? 1f : 0.8f;
            view.sr.transform.localPosition = new Vector3(lx, ly, 0f);
            view.sr.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
            view.sr.transform.localScale = new Vector3(size * along, size * perp, 1f);
            var col = new Color(1f, 0.612f, 0.2f, 0.9f * UnitAlpha(u.id));   // #ff9c33
            view.sr.color = col;
        }

        /// <summary>朝向楔形贴图（textures.js FX_DRAW.chevron，64²，朝右）：(14,8)(30,8)(52,32)(30,56)(14,56)(36,32)。</summary>
        static Sprite ChevronSprite()
        {
            if (_chevronSprite != null) return _chevronSprite;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            var poly = new[]
            {
                new Vector2(14f, 8f), new Vector2(30f, 8f), new Vector2(52f, 32f),
                new Vector2(30f, 56f), new Vector2(14f, 56f), new Vector2(36f, 32f),
            };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float acc = 0f;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float fx = x + 0.25f + sx * 0.5f - N * 0.5f;
                            float fy = -(y + 0.25f + sy * 0.5f - N * 0.5f);
                            if (InPolygon(fx, fy, poly)) acc += 0.25f;
                        }
                    px[y * N + x] = new Color(1f, 1f, 1f, acc);   // 白色贴图，用时乘 #ff9c33
                }
            tex.SetPixels32(px);
            tex.Apply();
            tex.name = "fx_chevron";
            _chevronSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            return _chevronSprite;
        }

        // ---- 精英光环（render/units.js 的 `aura`） ----

        sealed class AuraView
        {
            public GameObject go;
            public SpriteRenderer sr;
        }
        readonly Dictionary<int, AuraView> _auras = new Dictionary<int, AuraView>();
        static Sprite _auraSprite;
        static Material _auraMat;

        /// <summary>精英光环是否在画（冒烟断言用）。</summary>
        public bool AuraVisible(int id)
            => _auras.TryGetValue(id, out var a) && a != null && a.go != null && a.go.activeSelf;

        /// <summary>
        /// 金卡干员的加色光晕（`units.js` 743-750 / 1780-1785）：`fxAtlas` 的 `glow`、tint `#ffc94a`、锚点 (0.5, 0.62)、
        /// 尺寸 `s·1.3` × `s·1.9`、alpha `0.35 + 0.12·sin(t·2.2 + bob)`（bob 用单位 id 的确定相位近似）、ADD 混合，
        /// 画在单位本体之下（JS 里是 `root` 的第一个子节点）。
        /// </summary>
        void SyncUnitAura(Unit u, GameObject marker, bool visible)
        {
            bool golden = visible && u != null && ChipOf(u).golden;
            if (!golden)
            {
                if (_auras.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return;
            }
            if (!_auras.TryGetValue(u.id, out var view) || view == null || view.go == null)
            {
                var go = new GameObject("aura");
                go.transform.SetParent(marker.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = AuraSprite();
                if (_auraMat == null)
                {
                    var sh = Shader.Find("Port/Additive");
                    if (sh != null) _auraMat = new Material(sh) { name = "EliteAuraAdditive" };
                }
                if (_auraMat != null) sr.sharedMaterial = _auraMat;
                sr.sortingOrder = 3;   // 单位色块（5）/ 朝向楔形（4）之下
                view = new AuraView { go = go, sr = sr };
                _auras[u.id] = view;
            }
            view.go.SetActive(true);
            float k = 0.35f + 0.12f * Mathf.Sin((float)_clock * 2.2f + u.id * 0.7f);
            view.sr.color = new Color(1f, 0.788f, 0.290f, k * UnitAlpha(u.id));   // #ffc94a
            view.sr.transform.localScale = new Vector3(1.3f / 0.58f, 1.9f / 0.58f, 1f);
            view.sr.transform.localPosition = Vector3.zero;
        }

        /// <summary>光环贴图：`fxAtlas` 的 `glow`（128²），锚点 (0.5, 0.62) → Unity 的 pivot (0.5, 0.38)。</summary>
        static Sprite AuraSprite()
        {
            if (_auraSprite != null) return _auraSprite;
            var tex = SpGlowIcon().texture;
            _auraSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.38f), 100f);
            return _auraSprite;
        }

        // ---- 弹药计数 / 能量行（设置「显示弹药与能量数量」，默认关） ----

        /// <summary>设置「显示弹药与能量数量」（`units.js` `ctx.settings.ammoEnergyCount`，默认 false）。</summary>
        public bool ammoEnergyCount;

        /// <summary>一条「图标 + 数字」的小行（弹药计数 / 秘术师能量）。</summary>
        sealed class CountRowView
        {
            public GameObject go;
            public TextMesh label;
            public TextMesh[] strokes;
            public SpriteRenderer icon;
            public string text;
            /// <summary>图标本身的颜色（能量球在 JS 里是白色 `orb` 贴图 × `COLORS.energy`）。</summary>
            public Color iconColor = Color.white;
        }
        readonly Dictionary<int, CountRowView> _ammoCountRows = new Dictionary<int, CountRowView>();
        readonly Dictionary<int, CountRowView> _energyRows = new Dictionary<int, CountRowView>();
        static Sprite _energyOrbSprite;

        /// <summary>弹药计数是否在画 / 文字；能量行是否在画 / 文字（冒烟断言用）。</summary>
        public bool AmmoCountVisible(int id)
            => _ammoCountRows.TryGetValue(id, out var r) && r != null && r.go != null && r.go.activeSelf;
        public string AmmoCountText(int id) => _ammoCountRows.TryGetValue(id, out var r) && r != null ? r.text ?? "" : "";
        public bool EnergyRowVisible(int id)
            => _energyRows.TryGetValue(id, out var r) && r != null && r.go != null && r.go.activeSelf;
        public string EnergyRowText(int id) => _energyRows.TryGetValue(id, out var r) && r != null ? r.text ?? "" : "";

        /// <summary>
        /// 弹药计数（`units.js` `_updateAmmoCount`，设置「弹药数量」默认关）：弹匣条下方居中的 `left/max`，
        /// 条同色（`COLORS.ammo`）。返回这一行的高度（本地空间），狼影 / 金币 / 元素行按它下移。
        /// </summary>
        float SyncUnitAmmoCount(Unit u, GameObject marker, UnitSample s, bool visible, float above)
        {
            bool show = visible && u != null && u.alive && u.side != "enemy" && ammoEnergyCount
                && s != null && s.ammo != null && s.ammo.Count >= 2;
            if (!show)
            {
                if (_ammoCountRows.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return 0f;
            }
            int left = Mathf.Max(0, (int)Math.Round(Convert.ToDouble(s.ammo[0])));
            int max = Mathf.Max(0, (int)Math.Round(Convert.ToDouble(s.ammo[1])));
            if (!_ammoCountRows.TryGetValue(u.id, out var row) || row == null || row.go == null)
                row = MakeCountRow(marker, u.id, "ammoCount", "ammoCount", TextAnchor.MiddleCenter, "ammo");
            row.go.SetActive(true);
            float hpY = 0.52f, bw = 0.92f, bh = 0.14f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out bw, out bh, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            float top = hpY - bh * 0.5f - above;
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float size = Mathf.Clamp(sPx * 0.2f, 10f, 16f);   // `text.scale = clamp(s·0.2, 10, 16) / 16`
            var lp = row.label.transform.localPosition;
            row.label.transform.localPosition = new Vector3(_hudDx, top - (3f + size * 0.5f) * HUD_PX, lp.z);
            row.label.transform.localScale = new Vector3(size / 10f, size / 10f, 1f);   // 文字按 10px 标定、随 size 缩放
            string text = left + "/" + max;
            if (row.text != text) { row.text = text; row.label.text = text; SetStrokeText(row.strokes, text); }
            var lc = row.label.color;
            lc.a = UnitAlpha(u.id);
            row.label.color = lc;
            SetStrokeAlpha(row.strokes, lc.a);
            return (size + 8f) * HUD_PX;
        }

        /// <summary>
        /// 秘术师能量行（`units.js` `_updateEnergy`，同一设置默认关）：紫色能量球 + `n/max`，排在金币行下面。
        /// </summary>
        float SyncUnitEnergy(Unit u, GameObject marker, UnitSample s, bool visible, float above)
        {
            bool show = visible && u != null && u.alive && u.side != "enemy" && ammoEnergyCount
                && s != null && s.energy != null && s.energy.Count >= 2;
            if (!show)
            {
                if (_energyRows.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return 0f;
            }
            int have = Mathf.Max(0, (int)Math.Round(Convert.ToDouble(s.energy[0])));
            int cap = Mathf.Max(0, (int)Math.Round(Convert.ToDouble(s.energy[1])));
            if (cap <= 0)
            {
                if (_energyRows.TryGetValue(u.id, out var zero) && zero != null && zero.go != null) zero.go.SetActive(false);
                return 0f;
            }
            if (!_energyRows.TryGetValue(u.id, out var row) || row == null || row.go == null)
                row = MakeCountRow(marker, u.id, "energy", "energy", TextAnchor.MiddleLeft, "energy");
            row.go.SetActive(true);
            float hpY = 0.52f, bw = 0.92f, bh = 0.14f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out bw, out bh, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            float top = hpY - bh * 0.5f - above;
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float size = Mathf.Clamp(sPx * 0.2f, 10f, 16f);   // `clamp(s·0.2, 10, 16)` 像素
            float icon = size * HUD_PX;
            float cy = top - (3f + size * 0.5f) * HUD_PX;
            float x0 = -bw * 0.5f + _hudDx;
            float alpha = UnitAlpha(u.id);
            if (row.icon != null)
            {
                row.icon.transform.localPosition = new Vector3(x0 + icon * 0.5f, cy, 0f);
                row.icon.transform.localScale = new Vector3(icon, icon, 1f);
                row.icon.color = new Color(row.iconColor.r, row.iconColor.g, row.iconColor.b, alpha);
            }
            row.label.transform.localPosition = new Vector3(x0 + 19f * (size / 16f) * HUD_PX, cy, -0.01f);
            row.label.transform.localScale = new Vector3(size / 10f, size / 10f, 1f);   // 文字按 10px 标定、随 size 缩放
            string text = have + "/" + cap;
            if (row.text != text) { row.text = text; row.label.text = text; SetStrokeText(row.strokes, text); }
            var lc = row.label.color;
            lc.a = alpha;
            row.label.color = lc;
            SetStrokeAlpha(row.strokes, alpha);
            return (size + 8f) * HUD_PX;
        }

        CountRowView MakeCountRow(GameObject marker, int id, string name, string kind, TextAnchor anchor, string colorKey)
        {
            var root = new GameObject(name);
            root.transform.SetParent(marker.transform, false);
            SpriteRenderer icon = null;
            if (kind == "energy")
            {
                var iconGo = new GameObject("icon");
                iconGo.transform.SetParent(root.transform, false);
                icon = iconGo.AddComponent<SpriteRenderer>();
                icon.sprite = EnergyOrbSprite();
                icon.sortingOrder = 8;
            }
            var labelGo = new GameObject("label");
            labelGo.transform.SetParent(root.transform, false);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.font = HudFont();
            tm.fontSize = 48;
            tm.characterSize = 0.13f;
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center;
            var col = PortBoardView.Palette(colorKey);
            tm.color = new Color(col.r, col.g, col.b);
            tm.richText = false;
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null && tm.font != null) mr.sharedMaterial = tm.font.material;
            // 同样是 PIXI.Text 的 3px 深色描边（16px 字）
            var view = new CountRowView { go = root, icon = icon, label = tm, strokes = AddTextStroke(tm, 0.0647f) };
            if (kind == "energy" && icon != null)
            {
                // JS `_updateEnergy`：白色 `orb` 贴图 × `COLORS.energy`
                view.iconColor = PortBoardView.Palette("energy");
                icon.color = view.iconColor;
            }
            if (kind == "energy") _energyRows[id] = view;
            else _ammoCountRows[id] = view;
            return view;
        }

        /// <summary>能量球贴图（`fxAtlas` 的 `orb`：64² 白色径向，用的时候乘 `COLORS.energy`）。冒烟断言用。</summary>
        public static Sprite EnergyOrbIcon() => EnergyOrbSprite();

        static Sprite EnergyOrbSprite()
        {
            if (_energyOrbSprite != null) return _energyOrbSprite;
            // textures.js FX_DRAW.orb：[[0, 1], [0.3, 0.85], [0.55, 0.3], [1, 0]]
            _energyOrbSprite = RadialSprite(64,
                new[] { (0f, 1f), (0.3f, 0.85f), (0.55f, 0.3f), (1f, 0f) }, "fx_orb");
            return _energyOrbSprite;
        }

        // ---- 状态图标行（render/units.js `_iconKeys` + `_updateHud` 的 icons 段） ----

        /// <summary>状态图标槽（最多 4 个，排在血条上方、以单位为中心的一行）。</summary>
        sealed class StatusRowView
        {
            public GameObject go;
            public readonly List<SpriteRenderer> icons = new List<SpriteRenderer>();
            public readonly List<string> keys = new List<string>();
        }
        readonly Dictionary<int, StatusRowView> _statusRows = new Dictionary<int, StatusRowView>();

        /// <summary>状态图标行是否在画 / 这一帧画出的图标键（冒烟断言用）。</summary>
        public bool StatusIconsVisible(int id)
            => _statusRows.TryGetValue(id, out var r) && r != null && r.go != null && r.go.activeSelf;
        public string StatusIconKeysOf(int id)
            => _statusRows.TryGetValue(id, out var r) && r != null ? string.Join(",", r.keys) : "";
        /// <summary>状态图标这一帧的本地尺寸（冒烟断言用；没有行 −1）。</summary>
        public float StatusIconScale(int id)
            => _statusRows.TryGetValue(id, out var r) && r != null && r.icons.Count > 0 && r.icons[0] != null
                ? r.icons[0].transform.localScale.x : -1f;

        /// <summary>
        /// 状态图标行（`units.js` 的 `_iconKeys`）：血条上方最多 4 枚图标，`clamp(s·0.26, 12, 26)` px（≈0.26 格）大小、
        /// 间距 2px、以单位为中心；优先级是标志位（冻结 / 眩晕 / 睡眠 / 寒冷 / 无敌 / 潜行）先、
        /// 再从 `status` 事件维护的状态键按加入顺序补（`skill` 与已有元素量表的 `*Burst` 跳过，被沉默的折射跳过）。
        /// </summary>
        void SyncUnitStatusIcons(Unit u, GameObject marker, UnitSample s, bool visible)
        {
            if (u == null) return;
            if (!u.alive && Fx != null) Fx.ResetStatusKeys(u.id);
            var keys = visible && u.alive ? IconKeys(u, s) : null;
            if (keys == null || keys.Count == 0)
            {
                if (_statusRows.TryGetValue(u.id, out var old) && old != null && old.go != null) old.go.SetActive(false);
                return;
            }
            if (!_statusRows.TryGetValue(u.id, out var row) || row == null || row.go == null)
            {
                var go = new GameObject("statusIcons");
                go.transform.SetParent(marker.transform, false);
                row = new StatusRowView { go = go };
                for (int i = 0; i < 4; i++)
                {
                    var iconGo = new GameObject("icon" + i);
                    iconGo.transform.SetParent(go.transform, false);
                    var sr = iconGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = 10;
                    row.icons.Add(sr);
                }
                _statusRows[u.id] = row;
            }
            row.go.SetActive(true);
            row.keys.Clear();
            row.keys.AddRange(keys);
            float hpY = 0.52f, bh = 0.14f;
            var hpBg = marker.transform.Find("hpbg");
            PortBoardView.BarMetrics(marker, out _, out bh, out _); if (hpBg != null) hpY = hpBg.localPosition.y;
            float sPx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float isz = Mathf.Clamp(sPx * 0.26f, 12f, 26f) / (sPx * 0.58f);   // `clamp(s·0.26, 12, 26)` px
            float step = isz + 2f * HUD_PX;
            float cy = hpY + bh * 0.5f + isz * 0.5f + 3f * HUD_PX;
            float alpha = UnitAlpha(u.id);
            int n = keys.Count;
            for (int i = 0; i < row.icons.Count; i++)
            {
                var sr = row.icons[i];
                bool on = i < n;
                if (sr == null) continue;
                sr.gameObject.SetActive(on);
                if (!on) continue;
                var sprite = PortStatusIcons.Get(keys[i]);
                if (sprite == null) { sr.gameObject.SetActive(false); continue; }
                sr.sprite = sprite;
                sr.transform.localPosition = new Vector3(_hudAnchorDx + (i - (n - 1) * 0.5f) * step, cy, 0f);
                sr.transform.localScale = new Vector3(isz, isz, 1f);
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        /// <summary>`units.js` 的 `_iconKeys`：标志位优先，再按 `status` 事件的加入顺序补到 4 枚。</summary>
        List<string> IconKeys(Unit u, UnitSample s)
        {
            var outp = new List<string>(4);
            void Push(string k)
            {
                if (!string.IsNullOrEmpty(k) && !outp.Contains(k) && outp.Count < 4) outp.Add(k);
            }
            int f = Snapshot.FlagsOf(u);
            if ((f & Snapshot.UF.FROZEN) != 0) Push("freeze");
            else if ((f & Snapshot.UF.STUNNED) != 0) Push("stun");
            if ((f & Snapshot.UF.SLEEP) != 0) Push("sleep");
            if ((f & Snapshot.UF.COLD) != 0 && (f & Snapshot.UF.FROZEN) == 0) Push("cold");
            if ((f & Snapshot.UF.INVULN) != 0) Push("invuln");
            if ((f & Snapshot.UF.STEALTH) != 0) Push("stealth");
            var statuses = Fx != null ? Fx.StatusKeysOf(u.id) : null;
            if (statuses == null) return outp;
            bool hasEl = s != null && !string.IsNullOrEmpty(s.el);
            foreach (var k in statuses)
            {
                if (outp.Count >= 4) break;
                if (k == "skill") continue;
                if (hasEl && k.EndsWith("Burst", StringComparison.Ordinal)) continue;
                if (Style.StatusIconSuppressed(k, statuses)) continue;
                string icon = Style.StatusIconKey(k);
                if (string.IsNullOrEmpty(icon)) continue;
                // 标志位驱动的状态以标志为准（陈旧的 status 不能盖过它）
                if (icon == "stun" || icon == "freeze" || icon == "sleep" || icon == "stealth" || icon == "invuln")
                    continue;
                if (icon == "cold" && (f & Snapshot.UF.FROZEN) != 0) continue;
                Push(icon);
            }
            return outp;
        }

        /// <summary>滑行的起点 / 目标（冒烟断言用；没有滑行返回 NaN）。</summary>
        public (double x0, double y0, double x1, double y1) SlideRangeOf(int id)
            => _slide.TryGetValue(id, out var s) ? (s.x0, s.y0, s.x1, s.y1) : (double.NaN, double.NaN, double.NaN, double.NaN);

        /// <summary>单位这一帧画到的格坐标（滑行会改写它；冒烟断言用）。</summary>
        public (double x, double y) ViewPositionOf(int id)
            => _viewPos.TryGetValue(id, out var p) ? p : (double.NaN, double.NaN);

        /// <summary>
        /// 推拉（`battle/displacement.js` 的 `displace` fx → `units.js slideTo`）：从当前画到的位置滑到目标格，
        /// 速度线性衰减到 0（`v0 = 2D/T`、`a = v0/T`）。`at` 是位移发生的模拟时刻：带目标格的快照到渲染时钟之前
        /// 先留在原地（`live`），之后才真正开始滑。
        /// </summary>
        public void SlideTo(int id, double x, double y, double dur, bool keepFacing, double at)
        {
            if (double.IsNaN(x) || double.IsNaN(y)) return;
            if (_slide.TryGetValue(id, out var cur) && cur.x1 == x && cur.y1 == y) return;
            if (_down.ContainsKey(id) || !Markers.ContainsKey(id)) return;
            var u = UnitById(id);
            if (u == null) return;
            if (!_viewPos.TryGetValue(id, out var vp)) vp = (u.x, u.y);
            double dx = x - vp.x, dy = y - vp.y;
            double D = Math.Sqrt(dx * dx + dy * dy);
            if (D <= 0.05 && _viewPosPrev.TryGetValue(id, out var prev))
            {
                // 这一帧已经画在目标格（没有样本、用的是模拟坐标）：从上一帧的位置起步
                vp = prev;
                dx = x - vp.x;
                dy = y - vp.y;
                D = Math.Sqrt(dx * dx + dy * dy);
            }
            if (!u.alive || D <= 0.05) { _slide.Remove(id); return; }
            // 滑行时长：有失衡时间就用它，否则按距离（`clamp(DISPLACE_SLIDE·√D, 0.12, 0.45)`）
            double T = Math.Max(0.05, dur > 0 ? dur : Math.Max(0.12, Math.Min(0.45, DISPLACE_SLIDE * Math.Sqrt(D))));
            if (u.side == "enemy" && !keepFacing) ApplySpineFacing(u, dx < 0 ? -1 : 1);
            double v0 = 2 * D / T;
            _slide[id] = new Slide
            {
                x0 = vp.x, y0 = vp.y, x1 = x, y1 = y, ux = dx / D, uy = dy / D, D = D,
                v = v0, a = v0 / T, dur = T, at = at, keepFacing = keepFacing,
                live = double.IsNaN(at) || double.IsInfinity(at),
            };
        }

        /// <summary>滑行的一帧（`units.js update` 的 slide 段）；结束时清掉并交还采样位置。</summary>
        void TickSlide(int id, Slide sl, float dt, ref double px, ref double py, double lx, double ly)
        {
            if (sl == null) return;
            if (!sl.live)
            {
                // 目标格还没进渲染时钟：先钉在起点，最多等 0.5 秒
                double gameT = useInterp && Buffer != null && !double.IsNaN(Buffer.renderT) ? Buffer.renderT : Battle.time;
                sl.wait += dt;
                if (gameT >= sl.at || sl.wait > 0.5) sl.live = true;
                px = sl.x0;
                py = sl.y0;
                return;
            }
            // 起点相对采样位置的偏移（`ox = sx - lx`；采样位置在这一帧就是 lx/ly）
            if (!sl.run) { sl.run = true; sl.ox = sl.x0 - lx; sl.oy = sl.y0 - ly; }
            double step = Math.Min(dt, 0.1);
            double v0 = sl.v;
            sl.v = Math.Max(0, sl.v - sl.a * step);
            sl.done = Math.Min(sl.D, sl.done + (v0 + sl.v) / 2 * step);
            sl.t += step;
            double k = 1 - sl.done / sl.D;
            px = lx + sl.ox * k;
            py = ly + sl.oy * k;
            if (sl.t >= sl.dur - 1e-9 || sl.done >= sl.D - 1e-9 || sl.v <= 1e-9)
            {
                px = lx;
                py = ly;
                _slide.Remove(id);
            }
        }

        /// <summary>某个单位的重新部署环文字（秒数 / `DP` / `!`；冒烟断言用）。</summary>
        public string DownRingLabel(int id)
            => _downRings.TryGetValue(id, out var r) && r != null ? r.labelText ?? "" : "";

        /// <summary>环心文字渲染出来的世界高度（冒烟用来核对字号是否与 0.42 格的环相称）。</summary>
        public float DownRingLabelHeight(int id)
        {
            if (!_downRings.TryGetValue(id, out var r) || r == null || r.label == null) return 0f;
            var mr = r.label.GetComponent<MeshRenderer>();
            return mr != null ? mr.bounds.size.y : 0f;
        }

        /// <summary>某个单位重新部署环画出来的顶点数（暗底 + 轨道 + 进度弧；冒烟断言用）。</summary>
        public int DownRingVerts(int id)
        {
            if (!_downRings.TryGetValue(id, out var r) || r == null || r.go == null) return 0;
            int n = 0;
            foreach (var mf in r.go.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) n += mf.sharedMesh.vertexCount;
            return n;
        }

        /// <summary>重新部署环进度弧的暗边顶点数（`hudRings` 的弧是黑边 + 白弧两次描边；冒烟断言用）。</summary>
        public int DownRingArcEdgeVerts(int id)
            => _downRings.TryGetValue(id, out var r) && r != null && r.arcEdgeMesh != null ? r.arcEdgeMesh.vertexCount : 0;

        /// <summary>骨架材质属性块里的 `_Color.a`（冒烟断言用：证明淡出真的写到模型材质上；没有骨架返回 1）。</summary>
        public float SpineAlpha(int id)
        {
            if (!_spines.TryGetValue(id, out var animation) || animation == null) return 1f;
            var mr = animation.GetComponent<MeshRenderer>();
            if (mr == null) return 1f;
            var mpb = new MaterialPropertyBlock();
            mr.GetPropertyBlock(mpb);
            return mpb.GetColor("_Color").a;
        }

        /// <summary>
        /// `render/units.js` 的 alpha 链：出场淡入（0 → 1，4/s）、死亡窗口最后 `DIE_FADE_TAIL` 秒按剩余时间淡到 0、
        /// 倒地 ×0.92（`DOWN_LOOK.alpha`，模型染灰 0xb4b4b4）、潜行位 ×0.45；
        /// 血条在死亡窗口里整体隐去（JS `hud.alpha = dying > 0 ? 0 : alpha`）。
        /// </summary>
        void ApplyUnitAlpha(Unit u, GameObject go, int flags, float dt, bool down)
        {
            float fade = _fade.TryGetValue(u.id, out var f) ? Mathf.Min(1f, f + dt * 4f) : 0f;
            _fade[u.id] = fade;
            float alpha = fade;
            bool dying = false;
            if (_dieAt.TryGetValue(u.id, out var dieAt))
            {
                double total = _dieDur.TryGetValue(u.id, out var dur) ? dur : 0.8f;
                double remain = total - (_clock - dieAt);
                dying = remain > 0;
                if (remain < DIE_FADE_TAIL) alpha *= Mathf.Max(0f, (float)(remain / DIE_FADE_TAIL));
            }
            if (down) alpha *= 0.92f;   // DOWN_LOOK.alpha：倒地不淡出，只是稍微压暗
            if ((flags & Snapshot.UF.STEALTH) != 0) alpha *= 0.45f;
            _alpha[u.id] = alpha;
            // 模型 tint（units.js update）：替身模型的乘色 → 倒地灰 > 冻结 / 寒冷偏蓝；受击闪红叠在最上面
            Color baseTint = AliasTintOf(u);
            Color tint = down ? new Color(0xB4 / 255f, 0xB4 / 255f, 0xB4 / 255f)
                : (flags & Snapshot.UF.FROZEN) != 0 ? new Color(0x9F / 255f, 0xD4 / 255f, 1f)
                : (flags & Snapshot.UF.COLD) != 0 ? new Color(0xCF / 255f, 0xE6 / 255f, 1f)
                : baseTint;
            float flash = _flash.TryGetValue(u.id, out var fl) ? fl : 0f;
            if (flash > 0f) tint = Color.Lerp(tint, new Color(1f, 0x8A / 255f, 0x80 / 255f), Mathf.Clamp01(flash * 0.8f));
            _flash[u.id] = Mathf.Max(0f, flash - dt * 6f);
            _tint[u.id] = tint;
            // 色块 / 头像的 tint 是**另一条规则**（`units.js update` 的 `fallback.tint`）：倒地灰优先，
            // 受击闪红从**白**混且用未乘 0.8 的 `flash`；冻结蓝；其余纯白——寒冷不染、替身暖色也不进 fallback
            Color fbTint = down ? new Color(0xB4 / 255f, 0xB4 / 255f, 0xB4 / 255f)
                : flash > 0f ? Color.Lerp(Color.white, new Color(1f, 0x8A / 255f, 0x80 / 255f), Mathf.Clamp01(flash))
                : (flags & Snapshot.UF.FROZEN) != 0 ? new Color(0x9F / 255f, 0xD4 / 255f, 1f)
                : Color.white;

            var parts = AlphaPartsOf(u.id, go);
            // 骨架 ⇄ 色块 / 头像的交叉淡入（units.js `swapT`：5/s 走到 1，之前 fallback 淡出、骨架淡入）
            bool hasSpine = _spines.TryGetValue(u.id, out var animation) && animation != null;
            float swap = 1f;
            if (hasSpine)
            {
                swap = _swap.TryGetValue(u.id, out var sw) ? Mathf.Min(1f, sw + dt * 5f) : 0f;
                _swap[u.id] = swap;
            }
            else _swap.Remove(u.id);
            if (parts.block != null)
            {
                parts.block.enabled = swap < 1f;
                SetAlpha(parts.block, alpha * (1f - swap), fbTint, parts.blockBase);
            }
            if (parts.icon != null)
            {
                parts.icon.gameObject.SetActive(swap < 1f);
                SetAlpha(parts.icon, alpha * (1f - swap), fbTint, parts.iconBase);
            }
            if (parts.hud != null)
                for (int i = 0; i < parts.hud.Length; i++)
                {
                    var sr = parts.hud[i];
                    if (sr == null) continue;
                    float baseA = parts.hudAlpha != null && i < parts.hudAlpha.Length ? parts.hudAlpha[i] : 1f;
                    SetAlpha(sr, dying ? 0f : alpha * baseA, Color.white, sr.color);
                }
            // 骨架：`Spine/Skeleton Tint` 的 `_Color` 乘到顶点色上（预乘 alpha，乘 a 就是整体淡出；rgb 是 tint）
            if (hasSpine)
            {
                var mr = animation.GetComponent<MeshRenderer>();
                if (mr == null) return;
                if (!_alphaBlocks.TryGetValue(u.id, out var mpb))
                {
                    mpb = new MaterialPropertyBlock();
                    _alphaBlocks[u.id] = mpb;
                }
                mpb.SetColor("_Color", new Color(tint.r, tint.g, tint.b, alpha * swap));
                mr.SetPropertyBlock(mpb);
            }
        }

        static void SetAlpha(SpriteRenderer sr, float alpha, Color tint, Color baseColor)
        {
            if (sr == null) return;
            sr.color = new Color(baseColor.r * tint.r, baseColor.g * tint.g, baseColor.b * tint.b, alpha);
        }

        /// <summary>单位模型这一帧的 tint（倒地灰 / 冻结蓝 / 受击闪红；冒烟断言用）。</summary>
        public Color UnitTintOf(int id) => _tint.TryGetValue(id, out var c) ? c : Color.white;

        /// <summary>色块 / 头像这一帧的 tint（`units.js` 的 `fallback.tint`；冒烟断言用）。</summary>
        public Color UnitBlockTint(int id)
        {
            if (!Markers.TryGetValue(id, out var go) || go == null) return Color.clear;
            var block = go.transform.Find("block");
            var sr = block != null ? block.GetComponent<SpriteRenderer>() : null;
            return sr != null ? sr.color : Color.clear;
        }

        /// <summary>`#0b0f0e`：PIXI.Text 的 `stroke` 色（`_updateCoins` / `_updateAmmoCount` / `DOWN_LABEL_STYLE`）。</summary>
        static readonly Color HUD_STROKE = new Color(0x0b / 255f, 0x0f / 255f, 0x0e / 255f, 1f);

        /// <summary>
        /// HUD / 世界空间标签的字体：JS 这些标签全是 `fontFamily: 'Bender, Oxanium, sans-serif'`
        /// （`_updateCoins` / `_updateAmmoCount` / `_updateEnergy` / `DOWN_LABEL_STYLE` / `textures.js drawChips`），
        /// 所以用第 499 批导入的 Bender（`Resources/fonts/bender-regular`）而不是内置 `LegacyRuntime.ttf`；
        /// 资源被裁剪时退回内置字体，标签至少还能画。
        /// </summary>
        static Font HudFont()
        {
            var f = PortDmgText.Font;
            if (f != null) return f;
            f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f != null ? f : Resources.GetBuiltinResource<Font>("Arial.runtime.ttf");
        }

        /// <summary>
        /// 给 TextMesh 加 8 向描边副本（PIXI.Text 的 `stroke` / `strokeThickness` 近似；Bender 字体本身没有描边）。
        /// `thick` 是标签本地单位里的偏移；副本挂在标签下，随它的缩放 / 旋转一起动，透明度由调用方同步。
        /// </summary>
        static TextMesh[] AddTextStroke(TextMesh label, float thick)
        {
            if (label == null || !(thick > 0f)) return null;
            var host = new GameObject("stroke");
            host.transform.SetParent(label.transform, false);
            var dirs = new[]
            {
                new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(0f, 1f),
                new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(1f, 1f),
            };
            var list = new List<TextMesh>(dirs.Length);
            for (int i = 0; i < dirs.Length; i++)
            {
                var go = new GameObject("s" + i);
                go.transform.SetParent(host.transform, false);
                go.transform.localPosition = new Vector3(dirs[i].x * thick, dirs[i].y * thick, 0f);
                var tm = go.AddComponent<TextMesh>();
                tm.font = label.font;
                tm.fontSize = label.fontSize;
                tm.characterSize = label.characterSize;
                tm.anchor = label.anchor;
                tm.alignment = label.alignment;
                tm.richText = false;
                tm.color = HUD_STROKE;
                tm.text = label.text;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null && tm.font != null)
                {
                    mr.sharedMaterial = tm.font.material;
                    mr.sortingOrder = -1;
                }
                list.Add(tm);
            }
            return list.ToArray();
        }

        static void SetStrokeText(TextMesh[] strokes, string text)
        {
            if (strokes == null) return;
            for (int i = 0; i < strokes.Length; i++) if (strokes[i] != null) strokes[i].text = text;
        }

        static void SetStrokeAlpha(TextMesh[] strokes, float a)
        {
            if (strokes == null) return;
            for (int i = 0; i < strokes.Length; i++)
            {
                if (strokes[i] == null) continue;
                var c = strokes[i].color;
                c.a = a;
                strokes[i].color = c;
            }
        }

        /// <summary>受击闪光（`units.js` `onHit`：`flash = 1`，随后按 6/s 衰减）。</summary>
        public void FlashUnit(int id)
        {
            _flash[id] = 1f;
            HitFlashes++;
        }
        /// <summary>触发过受击闪光的次数（冒烟断言用）。</summary>
        public int HitFlashes { get; private set; }
        /// <summary>受击闪光剩余量（1 → 0；冒烟断言用）。</summary>
        public float UnitFlashOf(int id) => _flash.TryGetValue(id, out var f) ? f : 0f;
        /// <summary>骨架淡入进度（`units.js` 的 `swapT`：0 → 1；没有骨架时 −1；冒烟断言用）。</summary>
        public float SwapOf(int id) => _swap.TryGetValue(id, out var v) ? v : -1f;

        AlphaParts AlphaPartsOf(int id, GameObject go)
        {
            if (_alphaParts.TryGetValue(id, out var hit) && hit != null && hit.hud != null) return hit;
            var parts = new AlphaParts();
            var blockGo = go.transform.Find("block");
            parts.block = blockGo != null ? blockGo.GetComponent<SpriteRenderer>() : go.GetComponent<SpriteRenderer>();
            if (parts.block != null) parts.blockBase = parts.block.color;
            var icon = go.transform.Find("icon");
            if (icon != null)
            {
                parts.icon = icon.GetComponent<SpriteRenderer>();
                if (parts.icon != null) parts.iconBase = parts.icon.color;
            }
            var hud = new List<SpriteRenderer>(5);
            var hudAlpha = new List<float>(5);
            foreach (var name in new[] { "hpbg", "hpghost", "hpfill", "hpneg", "shbg", "shfill" })
            {
                var child = go.transform.Find(name);
                if (child != null && child.TryGetComponent<SpriteRenderer>(out var sr))
                {
                    hud.Add(sr);
                    hudAlpha.Add(sr.color.a);
                }
            }
            parts.hud = hud.ToArray();
            parts.hudAlpha = hudAlpha.ToArray();
            _alphaParts[id] = parts;
            return parts;
        }

        /// <summary>
        /// 进入倒地（`units.js setDown`）：播一次 Die 并停在最后一帧（没有 Die 就保持当前姿态），
        /// 清掉死亡淡出的窗口——倒地期间视图一直留在场上，不淡出。
        /// </summary>
        void EnterDown(Unit u, List<object> dn)
        {
            if (_spines.TryGetValue(u.id, out var animation) && animation != null && animation.state != null
                && animation.Skeleton != null && animation.Skeleton.Data != null)
            {
                var die = animation.Skeleton.Data.FindAnimation(RoleClip(u, "die") ?? "Die");
                if (die != null)
                {
                    animation.state.ClearTracks();
                    animation.state.SetAnimation(0, die, false);
                    animation.Update(die.Duration);   // 直接推到片段末尾（Die 的最后一帧就是倒地姿势）
                    animation.LateUpdate();
                }
            }
            _dieAt.Remove(u.id);
            _dieDur.Remove(u.id);
            _attackUntil.Remove(u.id);
            _skillHeld.Remove(u.id);
            _skillFlag.Remove(u.id);
        }

        /// <summary>倒地干员的重新部署环：暗色圆盘 + 轨道 + 按状态染色的进度弧（`_updateDownRing`）。</summary>
        void SyncDownRing(Unit u, GameObject go, List<object> dn)
        {
            if (!_downRings.TryGetValue(u.id, out var ring) || ring == null || ring.go == null)
            {
                ring = MakeDownRing(go.transform);
                _downRings[u.id] = ring;
            }
            ring.go.SetActive(true);
            ring.go.transform.rotation = Quaternion.identity;   // 跟着标记的相机朝向（XY 平面 billboard）
            // 环直径 `clamp(s·0.42, 22, 52)` 像素（`DOWN_LOOK.size`），文字随根缩放同比
            float ringSpx = HUD_PX > 0f ? 1f / (HUD_PX * 0.58f) : 50f;
            float ringD = Mathf.Clamp(ringSpx * 0.42f, 22f, 52f) / (ringSpx * 0.58f);
            ring.go.transform.localScale = new Vector3(ringD, ringD, 1f);
            int state = dn.Count > 3 ? Convert.ToInt32(dn[3]) : 0;
            double total = dn.Count > 2 ? Convert.ToDouble(dn[2]) : 0;
            double until = dn.Count > 1 ? Convert.ToDouble(dn[1]) : 0;
            double gameT = useInterp && Buffer != null && !double.IsNaN(Buffer.renderT) ? Buffer.renderT : Battle.time;
            double left = Math.Max(0, until - gameT);
            bool counting = state == 0;
            float frac = counting ? (total > 0 ? Mathf.Clamp01((float)(1 - left / total)) : 1f) : 1f;
            int step = Mathf.RoundToInt(frac * 48);
            if (step == 0 && frac > 0) step = 1;
            if (step != ring.step || state != ring.state)
            {
                ring.step = step;
                ring.state = state;
                BuildRingArc(ring, step / 48f);
            }
            var color = DOWN_RING_COLORS[Mathf.Clamp(state, 0, DOWN_RING_COLORS.Length - 1)];
            // 不倒数（等 DP / 等格）时整圈脉冲：0.72 + 0.28·sin(5t)
            float pulse = counting ? 1f : 0.72f + 0.28f * Mathf.Sin((float)_clock * 5f);
            color.a = pulse;
            ring.arcMat.color = color;
            // 文字：倒计时是剩余秒数（白），等待状态是 `DP` / `!`（用状态色；`downLabel` 的 fill）
            string text = counting ? Mathf.CeilToInt((float)(left - 1e-6)).ToString()
                : state == 1 ? "DP" : "!";
            if (text != ring.labelText)
            {
                ring.labelText = text;
                if (ring.label != null) ring.label.text = text;
                SetStrokeText(ring.strokes, text);
            }
            if (ring.label != null)
            {
                var tc = counting ? Color.white : new Color(color.r, color.g, color.b, 1f);
                tc.a = pulse;
                ring.label.color = tc;
                SetStrokeAlpha(ring.strokes, pulse);
            }
        }

        /// <summary>建一个环（暗底圆盘 + 轨道 + 弧）挂在标记下，尺寸按 `_updateDownRing` 的 0.42 格。</summary>
        DownRing MakeDownRing(Transform parent)
        {
            var go = new GameObject("downRing");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.02f / 0.58f, 0f);
            go.transform.localScale = new Vector3(0.42f / 0.58f, 0.42f / 0.58f, 1f);
            var shader = Shader.Find("Sprites/Default");
            // 暗底圆盘 + 轨道：都不随时间变，建一次就够
            var baseMesh = new Mesh { name = "downRingBase" };
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            // `hudRings` 的 downDisc：径向渐变 r 2→(RING_R+3)=29.5，alpha 0.92 → 0.86@0.8 → 0
            AppendGradientDisc(verts, colors, tris, 29.5f / 64f,
                new Color(18f / 255f, 24f / 255f, 22f / 255f, 0.92f),
                new Color(10f / 255f, 14f / 255f, 13f / 255f, 0.86f));
            // 轨道：canvas 先描 `rgba(12,16,15,0.72)`（线宽 RING_W+2.5）再叠 `rgba(255,255,255,0.16)`（线宽 RING_W）
            AppendBand(verts, colors, tris, 21.5f / 64f, 30.5f / 64f, 0f, Mathf.PI * 2f,
                new Color(12f / 255f, 16f / 255f, 15f / 255f, 0.72f));
            AppendBand(verts, colors, tris, 22.75f / 64f, 29.25f / 64f, 0f, Mathf.PI * 2f,
                new Color(1f, 1f, 1f, 0.16f));
            ApplyRingMesh(baseMesh, verts, colors, tris);
            AddRingPart(go.transform, baseMesh, shader, null);
            var arcEdgeMesh = new Mesh { name = "downRingArcEdge" };
            var arcEdgeMat = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            AddRingPart(go.transform, arcEdgeMesh, shader, arcEdgeMat);
            var arcMesh = new Mesh { name = "downRingArc" };
            var arcMat = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            AddRingPart(go.transform, arcMesh, shader, arcMat);
            // 环心的文字（秒数 / `DP` / `!`）：JS 是 `DOWN_LABEL_STYLE` 的 PIXI.Text（Bender 32px / 700 / 6px 描边），
            // 这里是同一字体（`HudFont`）的世界空间 TextMesh
            var labelGo = new GameObject("label");
            labelGo.transform.SetParent(go.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            var label = labelGo.AddComponent<TextMesh>();
            label.font = HudFont();
            label.fontSize = 48;
            // 环心文字约占 0.42 格环直径的 0.44（`(d * 0.44) / 32`）；这里是量出来的等价 characterSize
            label.characterSize = 0.053f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;
            label.richText = false;
            var labelRenderer = labelGo.GetComponent<MeshRenderer>();
            if (labelRenderer != null && label.font != null) labelRenderer.sharedMaterial = label.font.material;
            // `DOWN_LABEL_STYLE`：strokeThickness 6 / fontSize 32 ⇒ 本地偏移 ≈ 0.1875 · 字高
            var ringStrokes = AddTextStroke(label, 0.0264f);
            return new DownRing
            {
                go = go, arcMesh = arcMesh, arcMat = arcMat, arcEdgeMesh = arcEdgeMesh, arcEdgeMat = arcEdgeMat,
                label = label, strokes = ringStrokes,
            };
        }

        static void AddRingPart(Transform parent, Mesh mesh, Shader shader, Material mat)
        {
            var part = new GameObject(mesh.name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = part.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat ?? new Material(shader) { mainTexture = Texture2D.whiteTexture };
        }

        /// <summary>进度弧：从正上方顺时针走到 `frac`（`ringArc` 的 48 档）。</summary>
        static void BuildRingArc(DownRing ring, float frac)
        {
            ring.arcMesh.Clear();
            ring.arcEdgeMesh.Clear();
            if (frac <= 0) return;
            float a0 = -Mathf.PI / 2f, a1 = -Mathf.PI / 2f - Mathf.PI * 2f * frac;
            // `hudRings` 的弧：先描黑边 `rgba(0,0,0,0.55)`（线宽 RING_W+2.5）再描白弧（线宽 RING_W，靠 tint 染色）
            var ev = new List<Vector3>();
            var ec = new List<Color>();
            var et = new List<int>();
            AppendBand(ev, ec, et, 21.5f / 64f, 30.5f / 64f, a0, a1, new Color(0f, 0f, 0f, 0.55f));
            ApplyRingMesh(ring.arcEdgeMesh, ev, ec, et);
            // 画在材质色里，顶点色恒白（进度弧的 tint 由 material.color 给）
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            AppendBand(verts, colors, tris, 22.75f / 64f, 29.25f / 64f, a0, a1, Color.white);
            ApplyRingMesh(ring.arcMesh, verts, colors, tris);
        }

        static void ApplyRingMesh(Mesh mesh, List<Vector3> verts, List<Color> colors, List<int> tris)
        {
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
        }

        /// <summary>径向渐变圆盘（canvas 渐变的两段：中心 → 0.8r、0.8r → r 到透明）。</summary>
        static void AppendGradientDisc(List<Vector3> verts, List<Color> colors, List<int> tris,
            float r, Color c0, Color cEdge)
        {
            var cOut = new Color(cEdge.r, cEdge.g, cEdge.b, 0f);
            int center = verts.Count;
            verts.Add(Vector3.zero);
            colors.Add(c0);
            const int SEG = 32;
            float rMid = r * 0.8f;
            for (int i = 0; i < SEG; i++)
            {
                float a = i * Mathf.PI * 2f / SEG;
                verts.Add(new Vector3(Mathf.Cos(a) * rMid, Mathf.Sin(a) * rMid, 0f));
                colors.Add(cEdge);
            }
            for (int i = 0; i < SEG; i++)
            {
                float a = i * Mathf.PI * 2f / SEG;
                verts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                colors.Add(cOut);
            }
            for (int i = 0; i < SEG; i++)
            {
                int m0 = center + 1 + i, m1 = center + 1 + (i + 1) % SEG;
                tris.Add(center); tris.Add(m0); tris.Add(m1);
                int o0 = center + 1 + SEG + i, o1 = center + 1 + SEG + (i + 1) % SEG;
                tris.Add(m0); tris.Add(o0); tris.Add(o1);
                tris.Add(m0); tris.Add(o1); tris.Add(m1);
            }
        }

        /// <summary>环形带（内径 / 外径 + 起止角；角度变小即顺时针）。</summary>
        static void AppendBand(List<Vector3> verts, List<Color> colors, List<int> tris,
            float inner, float outer, float a0, float a1, Color color)
        {
            int seg = Mathf.Max(1, Mathf.CeilToInt(48f * Mathf.Abs(a1 - a0) / (Mathf.PI * 2f)));
            int b0 = verts.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / seg);
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * inner, s * inner, 0f));
                verts.Add(new Vector3(c * outer, s * outer, 0f));
                colors.Add(color);
                colors.Add(color);
            }
            for (int i = 0; i < seg; i++)
            {
                int b = b0 + i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }
        }

        /// <summary>销毁某个单位的重新部署环（不再倒地时）。</summary>
        void RemoveDownRing(int id)
        {
            if (!_downRings.TryGetValue(id, out var ring)) return;
            _downRings.Remove(id);
            if (ring != null && ring.go != null) Destroy(ring.go);
        }

        /// <summary>选中 / 悬停格子高亮（地面上的半透明方块）。</summary>
        void SyncRings()        {
            SelectionRing = PlaceRing(SelectionRing, Selected, PortBoardView.Palette("rangeStand"), 0.94f, 0.30f);
            HoverRing = PlaceRing(HoverRing, Hover, PortBoardView.Palette("legal"), 0.86f, 0.18f);
        }

        GameObject PlaceRing(GameObject ring, PickUnit pick, Color color, float size, float alpha)
        {
            if (pick == null)
            {
                if (ring != null) ring.SetActive(false);
                return ring;
            }
            if (ring == null)
            {
                ring = new GameObject("ring");
                ring.transform.SetParent(_unitRoot, false);
                var sr = ring.AddComponent<SpriteRenderer>();
                sr.sprite = PortBoardView.White;
                sr.sortingOrder = 4;
                if (use3D) ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var sr2 = ring.GetComponent<SpriteRenderer>();
            var c = color; c.a = alpha;
            sr2.color = c;
            ring.transform.localScale = new Vector3(size, size, 1f);
            double x = pick.x ?? 0, y = pick.y ?? 0;
            if (TrySample(Convert.ToInt32(pick.id), out var s)) { x = s.x; y = s.y; }
            float h = use3D ? (float)Style.GlyphHeight(Board.Tile((int)Math.Round(y), (int)Math.Round(x)).glyph) : 0f;
            ring.transform.position = use3D
                ? PortCameraRig.WorldOf(x, y, h + 0.015)
                : new Vector3((float)x, (float)y, -0.5f);
            ring.SetActive(true);
            return ring;
        }

        /// <summary>
        /// 模拟器的投射物（`Battle.projectiles.list`）只用来计数：JS 的弹道全部由 `render/fx/projectiles.js`
        /// （程序化弹道 + 枪口火 / 拖尾）或官方接线器画，客户端**没有**「按模拟器列表画小点」的通道。
        /// 端口早先为 2D 预览加过 0.16 格的小黄块，会和真正的弹道叠在一起，这里只保留 `ProjectilesSeen`。
        /// </summary>
        void SyncProjectiles()
        {
            var live = new HashSet<int>();
            foreach (var p in Battle.projectiles.list)
            {
                live.Add(p.id);
                if (_projSeenIds.Add(p.id)) ProjectilesSeen++;
            }
            _projSeenIds.IntersectWith(live);
        }

        /// <summary>按新视口重取景（批处理里渲染到 RenderTexture 时手动指定）。</summary>
        public void SetViewport(int w, int h)
        {
            ViewWidth = Math.Max(1, w);
            ViewHeight = Math.Max(1, h);
            Proj = PortCameraRig.ViewCamera(ViewKind, ViewWidth, ViewHeight, ViewOptions());
            _camT = 1;
            if (use3D && ViewCamera != null) PortCameraRig.Apply(ViewCamera, Proj, ViewWidth, ViewHeight);
            SyncPenToCamera();
            ApplyThemeMood();
        }

        /// <summary>
        /// 主题 mood（`VfxBoardThemes` 的 `mood`）：清屏色 + 线性雾。默认主题没有 mood，保持中性深灰、不启用雾；
        /// 天镜阁/岁陵洞是夜间色，清屏与雾都按主题走（`mood.fog` 缺省取 `mood.clear`）。
        /// </summary>
        void ApplyThemeMood()
        {
            if (ViewCamera != null)
                ViewCamera.backgroundColor = PortBoard3D.MoodClear(boardTheme, new Color(0.06f, 0.07f, 0.09f));
            bool fog = PortBoard3D.MoodFog(boardTheme, out var fogColor);
            RenderSettings.fog = fog;
            if (!fog) return;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 64f;
        }

        /// <summary>
        /// 漏怪闪光（JS `leakFlash` → `board.flashObjective`）：在战斗区的目标格（'E'）里找离漏怪点最近的一个，
        /// 给终点盒推一条 1.2 秒的 `_Flash` 脉冲（`PortGatePulse`）。返回是否找到目标格。
        /// </summary>
        public bool BoardLeakFlash(double x, double y)
        {
            if (_gatePulse == null || _stage == null) return false;
            if (!(_stage.TryGetValue("rows", out var rv) && rv is List<object> rows)) return false;
            int r0 = 0, r1 = rows.Count - 1, c0 = 0, c1 = int.MaxValue;
            if (Battle != null && Battle.rect != null)
            {
                r0 = Battle.rect.r0; r1 = Battle.rect.r1;
                c0 = Battle.rect.c0; c1 = Battle.rect.c1;
            }
            int br = -1, bc = -1;
            double bd = double.MaxValue;
            for (int r = Math.Max(0, r0); r <= r1 && r < rows.Count; r++)
            {
                if (!(rows[r] is string line)) continue;
                for (int c = Math.Max(0, c0); c <= c1 && c < line.Length; c++)
                {
                    if (line[c] != 'E') continue;
                    double d = (r - y) * (r - y) + (c - x) * (c - x);
                    if (d < bd) { bd = d; br = r; bc = c; }
                }
            }
            if (br < 0) return false;
            _gatePulse.Flash(br, bc);
            GateFlashes++;
            return true;
        }

        /// <summary>最近一次漏怪闪光推了几次（冒烟断言用）。</summary>
        public int GateFlashes { get; private set; }

        /// <summary>从当前相机过渡到 `Proj`（`Projection.LerpCamera`；每帧由 `AdvanceCamera` 推进）。</summary>
        public void BeginCameraLerp(ProjCamera from)
        {
            if (!cameraLerp || !use3D || ViewCamera == null || from == null || Proj == null)
            {
                _camT = 1;
                _camE = 1;
                return;
            }
            _camFrom = from;
            _camTo = Proj;
            _camT = 0;
            _camE = 0;
            PortCameraRig.Apply(ViewCamera, Projection.LerpCamera(from, Proj, 0), ViewWidth, ViewHeight);
        }

        /// <summary>推进相机过渡（`render/app.js setCamera`：`CAMERA_MS` 750ms，`easeInOutCubic`）；到位后停在目标相机。</summary>
        public void AdvanceCamera(float dt)
        {
            if (!cameraLerp || _camT >= 1 || _camFrom == null || _camTo == null || ViewCamera == null) return;
            _camT = Math.Min(1, _camT + dt / CAM_LERP_SECONDS);
            _camE = Projection.EaseInOutCubic(_camT);
            PortCameraRig.Apply(ViewCamera, Projection.LerpCamera(_camFrom, _camTo, _camE), ViewWidth, ViewHeight);
        }

        /// <summary>取景选项：战斗矩形（boss / hidden / unite 的镜头会据此选 preset）。</summary>
        public Dictionary<string, object> ViewOptions()
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            // 准备阶段：用移植后的 `CameraLogic.PrepCamera` 给出自己整备区的取景矩形
            if (Battle != null && !Battle.started && prepMode)
            {
                var cam = CameraLogic.PrepCamera(PrepPub(), "p1");
                var opts = cam != null ? cam["opts"] as Dictionary<string, object> : null;
                if (opts != null)
                {
                    if (opts.TryGetValue("rect", out var pr)) o["rect"] = pr;
                    if (opts.TryGetValue("side", out var sd)) o["side"] = sd;
                }
                return o;
            }
            var r = Battle != null ? Battle.rect : null;
            if (r != null)
                o["rect"] = KitShared.M("r0", (double)r.r0, "r1", (double)r.r1, "c0", (double)r.c0, "c1", (double)r.c1);
            return o;
        }

        /// <summary>准备阶段的最小对局公开态（取景只用到 phase / players[].playerId,seat,alive）。</summary>
        static Dictionary<string, object> PrepPub() => KitShared.M(
            "phase", Phase.PREP,
            "players", KitShared.L(KitShared.M("playerId", "p1", "seat", 0.0, "alive", true)));

        /// <summary>鼠标悬停 / 点选（render/pick.js 的 pickBattle）。</summary>
        void Update()
        {
            if (!use3D || Battle == null || ViewCamera == null) return;
            AdvanceCamera(Time.unscaledDeltaTime);
            var m = Input.mousePosition;
            var sp = new Vector2(m.x, m.y);
            // 指针在商店栏上：这一帧的点击 / 落子都留给 HUD
            if (PrepActive && PortShopBar.Blocks(sp, true)) { Hover = null; return; }
            Hover = PickAt(sp);
            if (PrepActive)
            {
                // 准备阶段：指针事件交给移植的 drag 状态机（悬停 / 点击 / 右键详情 / 拖拽）
                if (DragCtl != null)
                {
                    DragCtl.SetEditable(true);
                    DragCtl.PointerMove(MousePointer(sp));
                    if (Input.GetMouseButtonDown(0))
                    {
                        bool consumed = DragCtl.PointerDown(MousePointer(sp));
                        // 没点在棋子上：左键落在合法格就把手牌干员放上去
                        if (!consumed && HandUnit != null && HoverGround != null)
                            TryDeployAt(HoverGround.row, HoverGround.col);
                    }
                    if (Input.GetMouseButtonUp(0)) DragCtl.PointerUp(MousePointer(sp));
                    if (Input.GetMouseButtonDown(1))
                    {
                        DragCtl.PointerDown(MousePointer(sp, 2));
                        DragCtl.PointerUp(MousePointer(sp, 2));
                    }
                }
            }
            else
            {
                if (DragCtl != null) DragCtl.SetEditable(false);
                if (Input.GetMouseButtonDown(0)) Selected = Hover;
                if (Input.GetMouseButtonDown(1)) Selected = null;
            }
            // 范围预览：准备阶段跟手牌 + 悬停格（facing 样式），其余时候跟选中单位（SEL_RANGE）
            var su = SelectedUnit;
            if (PrepActive && HandUnit != null && HoverGround != null)
                RefreshRangePreview(HoverGround.row, HoverGround.col, HandUnit);
            else if (su != null)
                RefreshUnitRange((int)Math.Round(su.y), (int)Math.Round(su.x), su);
            else
                RefreshRangePreview(-1, -1);
            RefreshDeployHighlight();
        }

        static DragPointer MousePointer(Vector2 sp, int? button = null)
            => new DragPointer
            {
                pointerId = 1, pointerType = "mouse", button = button,
                x = sp.x, y = sp.y, clientX = sp.x, clientY = sp.y,
            };

        /// <summary>屏幕点（Unity 坐标，左下原点）→ 命中的单位；空格 / 越界返回 null。</summary>
        public PickUnit PickAt(Vector2 screen)
        {
            if (Board == null || Proj == null) return null;
            double sy = ViewHeight - screen.y;   // 投影与拾取都用自上而下的屏幕 y
            var groundDict = Projection.PickTile(Proj, screen.x, sy, HeightAt,
                new[] { 0.55, 0.42, 0.3, 0.16, 0.0 }, BoardRows, BoardCols);
            PickGround ground = null;
            if (groundDict != null)
                ground = new PickGround
                {
                    row = (int)(double)groundDict["row"], col = (int)(double)groundDict["col"],
                    x = (double)groundDict["x"], y = (double)groundDict["y"],
                };
            HoverGround = ground;
            HoverDeploy = ground == null ? null : DeployKind(ground.row, ground.col);
            var units = new List<PickUnit>();
            foreach (var u in Battle.units)
            {
                // 倒地等再部署的干员留在场上、也能被点选（render/app/pick.js 的 pickUnitOf：`alive === false && !down` 才跳过）
                bool down = _down.ContainsKey(u.id);
                if ((!u.alive && !down) || (!u.deployed && !down)) continue;
                if (!down && Battle.started && UnitAlpha(u.id) < 0.05f) continue;   // 淡出到看不见的视图不参与拾取
                double x = u.x, y = u.y;
                if (down && _downPos.TryGetValue(u.id, out var dp)) { x = dp.x; y = dp.y; }
                else if (TrySample(u.id, out var s)) { x = s.x; y = s.y; }
                var pu = new PickUnit
                {
                    id = u.id, x = x, y = y,
                    // 绘制顺序（units.js `unitDepthKey`：-depth·100 + x·0.001），同距时取靠前的
                    depth = -Proj.DepthOf(x, y, 0) * 100 + x * 0.001,
                };
                if (u.side == "ally" || down)
                {
                    pu.tile = ((int)Math.Round(y), (int)Math.Round(x));
                }
                else
                {
                    pu.fly = u.motion == "FLY";
                    float uz = use3D ? UnitZOf(u.id) + UnitHover(u.id) : 0.1f;
                    var sp = ViewCamera.WorldToScreenPoint(PortCameraRig.WorldOf(x, y, uz));
                    double px = sp.x, py = ViewHeight - sp.y;
                    double scale = Math.Max(1e-6, Proj.ScaleAt(x, y, uz));
                    pu.body = new PickBody { x = px, top = py - 0.6 * scale, feet = py, s = scale };
                    // 巨型单位（data `hitArea`，sim body.js 的命中矩形）：地面矩形 + 与矩形同宽的身体框
                    // （render/app/pick.js 的 `hitArea` → `area` / `body.hw`）
                    var rec = EnemyRecord(u);
                    var areaRec = rec != null && rec.TryGetValue("hitArea", out var ha)
                        ? ha as Dictionary<string, object> : null;
                    pu.area = !pu.fly && areaRec != null ? Pick.HitRectAt(x, y, areaRec) : null;
                    if (pu.area != null)
                        pu.body.hw = KitShared.Num(KitShared.Get(areaRec, "w"), 0) / 2;
                }
                units.Add(pu);
            }
            return Pick.PickBattle(units, ground, screen.x, sy);
        }

        double HeightAt(int r, int c) => Style.GlyphHeight(Board.Tile(r, c).glyph);

        /// <summary>地块的可部署档位（与 `Placement.DeploySetsOf` 同一份集合）。</summary>
        string DeployKind(int r, int c)
        {
            if (_deploySets == null) return null;
            var key = GameLogicShared.TileKey(r, c);
            if (_deploySets.melee.Contains(key)) return "melee";
            if (_deploySets.ranged.Contains(key)) return "ranged";
            return null;
        }
    }
}
