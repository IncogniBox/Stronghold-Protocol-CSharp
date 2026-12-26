// unity/Port/Assets/Port/Runtime/PortFxOfficialView.cs
//
// 官方特效 prefab 的 Unity 绘制层。
// 数据链：PortFxLibrary（local-fx.json） → 已移植的 OfficialFx（Update / Prepare）→ `fd.quad / fd.mesh / fd.strip`
// 的绘制条目，这里把每个条目（材质 + 实例区间）展开成一块 Unity 网格：实例的 center/ax/ay 与四个角（±0.5）算顶点、
// uvr 算 UV、color 当顶点色；mesh 实例 = center + m0·x + m1·y + m2·z；strip 取顶点 + 索引区间。
// 坐标：Sim 的几何是客户端战斗帧 `(col−10, row−9, −height)`，这里在写顶点时换成渲染帧 `(col, height, row)`。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public sealed class PortFxOfficialView : MonoBehaviour
    {
        public PortBattleHost host;
        /// <summary>官方特效索引（挂点旋转要读它的 `skins`；宿主在 Start 里注入）。</summary>
        public PortFxIndex index;
        public int viewportWidth = 640;
        public int viewportHeight = 360;

        PortFxLibrary _lib;
        OfficialFx _sys;
        /// <summary>装配前设下的档位（`setTier`；`Init` 用它建系统）。</summary>
        string _pendingTier = "full";
        Func<ProjCamera> _cam;
        int _w = 640, _h = 360;

        readonly List<GameObject> _objects = new List<GameObject>();
        readonly List<Mesh> _meshes = new List<Mesh>();
        readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>(StringComparer.Ordinal);
        int _used;
        MaterialPropertyBlock _block;

        /// <summary>这一帧里 ay 与视线（渲染帧）平行的四边形数：坐标系错位时这些四边形会退化成一条线（冒烟断言用）。</summary>
        public int QuadsOnEdge { get; private set; }
        /// <summary>渲染帧的视线方向（`Sync` 每帧按相机俯角更新）。</summary>
        Vector3 _viewDir = new Vector3(0, -1, 0);

        public bool Active => _sys != null && _sys.Active;
        /// <summary>成功开始的官方特效数（累计；冒烟断言用）.</summary>
        public int Spawned { get; private set; }
        public int VisibleQuads { get; private set; }
        /// <summary>这一帧画出的网格粒子实例数 / 拖尾三角形数。</summary>
        public int VisibleMeshes { get; private set; }
        public int VisibleStrips { get; private set; }
        /// <summary>这一帧里带非默认 UV 变换 / tint / 家族增益的绘制条目数（材质 uniform 真的生效的证据）。</summary>
        public int StEntries { get; private set; }
        public int TintedEntries { get; private set; }
        public int GainEntries { get; private set; }
        /// <summary>这一帧里带 UV 旋转 / `_Opacity` / 溶解蒙版的绘制条目数（材质 uniform 真的生效的证据）。</summary>
        public int RotatedEntries { get; private set; }
        public int OpacityEntries { get; private set; }
        public int DissolveEntries { get; private set; }
        /// <summary>这一帧里走 Disturb Origin / Anchor（片元里按原始 UV 重采样）的绘制条目数。</summary>
        public int DisturbEntries { get; private set; }
        /// <summary>其中走 Disturb(CustomData) / Ram Disturb(CustomData)（uv3 / uv4 自定义顶点流）的条目数。</summary>
        public int DisturbCdEntries { get; private set; }
        /// <summary>走 Ram / Mask / Rim / Flipbook / Multiply 片元的条目数。</summary>
        public int SimpleEntries { get; private set; }
        public int SkippedMeshes { get; private set; }
        public int DrawEntries { get; private set; }
        public int Particles => _sys != null ? _sys.particles : 0;
        public int Effects => _sys != null ? _sys.effects.Count : 0;

        /// <summary>官方特效系统本体（wiring 适配层要读时刻 / 档位 / 定义）。</summary>
        public OfficialFx System => _sys;
        /// <summary>特效时钟（system.js 的 `ofx.time`，按战斗秒推进）。</summary>
        public double SystemTime => _sys != null ? _sys.time : 0;
        /// <summary>档位（`full` / `lite` / `off`）。</summary>
        public string Tier => _sys != null ? _sys.tier : _pendingTier;
        /// <summary>设置「官方特效」档位（system.js `setTier`；还没装配时记下来，`Init` 时用）。</summary>
        public void SetTier(string t)
        {
            _pendingTier = VfxSystem.IsTier(t) ? t : "off";
            if (_sys != null) _sys.SetTier(_pendingTier);
        }
        /// <summary>表里有没有解出来的官方特效（`ofx.available`）。</summary>
        public bool Available => _lib != null && _lib.Available;
        /// <summary>`render/vfx/tier.js resolveOfficialFx`：不可用 → off；off/lite/full 原样；auto → 触屏 lite，否则 full。</summary>
        public static string Resolve(string value, bool available, bool touch = false)
        {
            if (!available) return "off";
            if (value == "off" || value == "lite" || value == "full") return value;
            return touch ? "lite" : "full";
        }
        /// <summary>表里有没有这个 prefab（wiring 的 `lib.has`）。</summary>
        public bool LibHas(string key) => _lib != null && _lib.Has(key);
        /// <summary>prefab 的原始描述（wiring 的 `lib.def`）。</summary>
        public Dictionary<string, object> RawDef(string key) => _lib != null ? _lib.RawDef(key) : null;
        /// <summary>已经解析过的 prefab 键（wiring 的 `lib.defs`）。</summary>
        public HashSet<string> DefKeys => _lib != null ? _lib.DefKeys : new HashSet<string>(StringComparer.Ordinal);

        /// <summary>按 wiring 给的放置 / 选项播一个 prefab（track / skip / owner 原样交给系统）。</summary>
        public FxHandle SpawnPlaced(string key, FxPlace place, FxSpawnOpts opts)
        {
            Ensure();
            var handle = _sys != null ? _sys.Spawn(key, place, opts) : null;
            if (handle != null)
            {
                Spawned++;
                if (place != null && place.pos != null && place.pos.Length >= 3)
                    LastSpawn = RenderOf(place.pos[0], place.pos[1], place.pos[2]);
            }
            return handle;
        }

        /// <summary>直接注入数据与相机（冒烟用）；正常运行时由 `host` 自动装配。</summary>
        public void Init(Dictionary<string, object> tables, Func<ProjCamera> cam, int w, int h)
        {
            if (_sys != null) return;
            _cam = cam;
            _w = Math.Max(1, w);
            _h = Math.Max(1, h);
            _lib = new PortFxLibrary(tables);
            if (!_lib.Available) return;
            _sys = new OfficialFx(_lib, cam, _pendingTier);
        }

        void Ensure()
        {
            if (_sys != null || host == null) return;
            if (host.Tables == null || host.Proj == null) return;
            Init(host.Tables, () => host.Proj, Math.Max(1, host.ViewWidth), Math.Max(1, host.ViewHeight));
            if (_sys != null) _cam = () => host.Proj;
            if (index == null) index = host.FxIndex;
        }

        /// <summary>让特效系统立刻可用（接线的第一帧就要判断 `active`，不能等到第一次 Sync）。</summary>
        public void EnsureReady() => Ensure();

        /// <summary>
        /// 播一个官方 prefab 特效（**客户端战斗帧**的坐标）；表里没有返回 null。
        /// </summary>
        public FxHandle Spawn(string key, double x, double y, double z = 0)
        {
            Ensure();
            var handle = _sys != null ? _sys.Spawn(key, new FxPlace { pos = new[] { x, y, z } }) : null;
            if (handle != null)
            {
                Spawned++;
                LastSpawn = RenderOf(x, y, z);
            }
            return handle;
        }

        // ---- 坐标系边界 --------------------------------------------------------------------------------------------
        //
        // Sim 的 vfx 管线全程用**客户端战斗帧** `(x = col−10, y = row−9, z = −height)`：`VfxSystem.Prepare` 的
        // `camU` / `CameraBasis`、`FxEffect.Gather` 的 `nearGround`、`VfxGeom` 的四边形 / 网格 / 丝带都在这个帧里，
        // 并且被 `VfxSystemParity` / `VfxGeomParity` 逐值锁死。Unity 世界是渲染帧 `(x = col, y = height, z = row)`，
        // 两者的换算只在这一层做（写顶点 / 落点）：位置 `(x, y, z) → (x+10, −z, y+9)`，方向 `(x, −z, y)`。

        /// <summary>客户端战斗帧 → 渲染帧。</summary>
        public static Vector3 RenderOf(double x, double y, double z)
            => new Vector3((float)(x + 10), (float)(-z), (float)(y + 9));

        /// <summary>渲染帧 → 客户端战斗帧。</summary>
        public static double[] ClientOf(double x, double y, double z)
            => new[] { x - 10, z - 9, -y };

        /// <summary>客户端帧的方向 → 渲染帧（同一个旋转）。</summary>
        static Vector3 DirOf(double x, double y, double z)
            => new Vector3((float)x, (float)(-z), (float)y);

        /// <summary>一次特效的朝向结果（JS `_orient` 的 place.yaw / mirror / flipY）。</summary>
        public struct FxOrient
        {
            public double yaw;
            public bool mirror;
            public bool flipY;
        }

        /// <summary>单位的骨骼姿态（挂点前后 / 左右；`unitKey` 取索引里的 skin，`view` 读骨骼实时位移）。</summary>
        public struct FxPose
        {
            public string unitKey;
            public bool back;
            public bool left;
            public IFxBoneView view;
            /// <summary>读骨骼时用打击帧姿态（施放行是 `strike`，命中行不用）。</summary>
            public bool strike;
        }

        static readonly Dictionary<string, object> PoseTmp = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x"] = 0.0, ["y"] = 0.0, ["z"] = 0.0, ["back"] = false, ["left"] = false, ["strike"] = false,
        };

        /// <summary>挂点 / 骨骼读数要的 pose（板坐标 + 朝向 + 骨骼适配器；每次播放前覆写）。</summary>
        static readonly Dictionary<string, object> MountPose = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x"] = 0.0, ["y"] = 0.0, ["z"] = 0.0, ["back"] = false, ["left"] = false, ["strike"] = false,
            ["view"] = null, ["scale"] = 1.0,
        };

        /// <summary>
        /// 挂点 / 根旋转（JS `_rotate`）：FOOT / HIT / HEAD（spawn 1 / 2 / 4）用单位的 Graphic 旋转当 `rootRot`；
        /// MUZZLE 与 Special 点用挂点旋转当 `mountRot`（随单位朝向 / 骨骼前后）；其余用单位阵 `rootRot`。
        /// 皮肤缺失时两个都是 null（保持 prefab 自己的根旋转）。`pose` 里带 `view` 时读骨骼实时角度。
        /// </summary>
        public static void RotateOf(int spawn, Dictionary<string, object> skin, Dictionary<string, object> pose,
            out double[] rootRot, out double[] mountRot)
        {
            rootRot = null;
            mountRot = null;
            if (skin == null) return;
            string kind = VfxMounts.SpawnRotation(spawn);
            if (kind == "graphic")
            {
                rootRot = VfxMounts.GraphicRotation(skin);
            }
            else if (!string.IsNullOrEmpty(kind))
            {
                mountRot = VfxMounts.MountRotation(skin, kind, pose);
            }
            else
            {
                rootRot = new[] { 0.0, 0.0, 0.0, 1.0 };
            }
        }

        /// <summary>只要朝向与左右（没有骨骼读数时）。</summary>
        public static void RotateOf(int spawn, Dictionary<string, object> skin, bool back, bool left,
            out double[] rootRot, out double[] mountRot)
        {
            PoseTmp["back"] = back;
            PoseTmp["left"] = left;
            PoseTmp["view"] = null;
            RotateOf(spawn, skin, PoseTmp, out rootRot, out mountRot);
        }

        /// <summary>
        /// 挂点位置（JS `SpawnPoint` → Unity 世界）：`VfxMounts` 给的是客户端的战斗帧 `(col-10, row-9, -height)`，
        /// 这里换回 Unity 的 `(col, height, row)`；没有皮肤时就是格子中心。
        /// </summary>
        public static Vector3 SpawnPosOf(int spawn, Dictionary<string, object> skin, Dictionary<string, object> pose,
            double col, double row, double height)
        {
            if (skin == null) return new Vector3((float)col, (float)height, (float)row);
            pose["x"] = col;
            pose["y"] = row;
            pose["z"] = height;
            var p = VfxMounts.SpawnPoint(skin, spawn, pose);
            return p == null
                ? new Vector3((float)col, (float)height, (float)row)
                : new Vector3((float)(p[0] + 10), (float)(-p[2]), (float)(p[1] + 9));
        }

        /// <summary>挂点位置（FollowMountPoint 的 MountPointType → Unity 世界），与 `SpawnPosOf` 同一套换算。</summary>
        public static Vector3 MountPosOf(int mount, Dictionary<string, object> skin, Dictionary<string, object> pose,
            double col, double row, double height)
        {
            if (skin == null) return new Vector3((float)col, (float)height, (float)row);
            pose["x"] = col;
            pose["y"] = row;
            pose["z"] = height;
            var p = VfxMounts.MountPoint(skin, mount, pose);
            return p == null
                ? new Vector3((float)col, (float)height, (float)row)
                : new Vector3((float)(p[0] + 10), (float)(-p[2]), (float)(p[1] + 9));
        }

        /// <summary>最近一次 `SpawnOriented` 实际落点（跟随逻辑拿它算保持偏移）。</summary>
        public Vector3 LastSpawn { get; private set; }

        /// <summary>
        /// 这个 prefab 要不要跟随：`follow`（非 owner 的 FollowMountPoint）→ `mount`/`rotFollow`；
        /// `_holdByOwner` → `hold`（保持相对脚底的偏移）。
        /// </summary>
        public bool FollowInfo(string key, out int mount, out bool rotFollow, out bool hold)
        {
            mount = -1;
            rotFollow = false;
            hold = false;
            var def = _lib != null ? _lib.Def(key) : null;
            if (def == null) return false;
            if (def.follow != null && !def.follow.owner)
            {
                mount = def.follow.mount;
                rotFollow = !def.follow.keepRot;
                return true;
            }
            if (def.holdByOwner) { hold = true; return true; }
            return false;
        }

        /// <summary>跟随时的挂点位置（骨骼实时读数 + 皮肤挂点）。</summary>
        public Vector3 MountAt(int mount, string unitKey, double col, double row, double height, bool back, bool left, IFxBoneView view)
        {
            var skin = index != null ? index.Skin(unitKey) : null;
            MountPose["back"] = back;
            MountPose["left"] = left;
            MountPose["view"] = view;
            MountPose["strike"] = false;
            MountPose["scale"] = 1.0;
            return MountPosOf(mount, skin, MountPose, col, row, height);
        }

        /// <summary>出生点位置（`def.spawn` 的挂点），「stick」每帧跟着单位的出生点。</summary>
        public Vector3 SpawnAt(int spawn, string unitKey, double col, double row, double height, bool back, bool left)
        {
            var skin = index != null ? index.Skin(unitKey) : null;
            MountPose["back"] = back;
            MountPose["left"] = left;
            MountPose["view"] = null;
            MountPose["strike"] = false;
            MountPose["scale"] = 1.0;
            return SpawnPosOf(spawn, skin, MountPose, col, row, height);
        }

        /// <summary>prefab 的编译定义（运行期读 `spawn` / `direction` / `pause`）；没有返回 null。</summary>
        public FxEffectDef Def(string key)
        {
            Ensure();
            return _lib != null ? _lib.Def(key) : null;
        }

        /// <summary>跟随时的挂点旋转（`rotFollow`：枪口随骨骼转）。</summary>
        public double[] MountRotAt(int mount, string unitKey, double col, double row, double height, bool back, bool left, IFxBoneView view)
        {
            var skin = index != null ? index.Skin(unitKey) : null;
            if (skin == null) return null;
            string kind = VfxMounts.MountKind(mount);
            if (string.IsNullOrEmpty(kind)) return null;
            MountPose["back"] = back;
            MountPose["left"] = left;
            MountPose["view"] = view;
            MountPose["strike"] = false;
            MountPose["scale"] = 1.0;
            MountPose["x"] = col;
            MountPose["y"] = row;
            MountPose["z"] = height;
            return VfxMounts.MountRotation(skin, kind, MountPose);
        }
        /// <summary>
        /// 朝向规则（JS `_orient` 的纯函数版本，便于门槛断言）：
        /// rotateType 1（FLIP_TWO_SIDE）按 `flipFromLeft` 与 `leftIsDefault` 翻（有 `rotY` 翻 Y，否则镜像）；
        /// 2（FOUR_DIRECTION）取 aim 或身体朝向并吸附 90°；4（ANY_DIRECTION）取 aim 或身体朝向；
        /// `fourFace` / `useBodyRotation` / 无 aim 时一律用身体朝向。
        /// </summary>
        public static FxOrient OrientOf(int rotateType, bool leftIsDefault, int rotY, bool useBodyRotation,
            double poseX, double poseY, double aimX, double aimY, bool aimValid, bool fourFace, double bodyYaw, bool flipFromLeft)
        {
            var o = new FxOrient();
            if (rotateType == 1)
            {
                bool flip = flipFromLeft != leftIsDefault;
                if (rotY >= 0) o.flipY = flip; else o.mirror = flip;
            }
            else if (rotateType == 2 || rotateType == 4)
            {
                double a;
                if (fourFace || useBodyRotation || !aimValid) a = bodyYaw;
                else
                {
                    double dx = aimX - poseX, dy = aimY - poseY;
                    a = Math.Abs(dx) + Math.Abs(dy) > 1e-4 ? Math.Atan2(dy, dx) : bodyYaw;
                }
                // JS 的 Math.round（半值向 +∞）→ floor(x + 0.5)
                if (rotateType == 2) a = Math.Floor(a / (Math.PI / 2) + 0.5) * (Math.PI / 2);
                o.yaw = a;
            }
            return o;
        }

        /// <summary>
        /// 带朝向与挂点的播放：`col` / `row` / `height` 是单位所在的格子（板坐标），`aim` 是「朝向点」
        /// （施放行 = 目标位置，命中行 = 攻击者→目标的延长点），`bodyYaw` 是单位自身朝向，
        /// `flipFromLeft` = 攻击者在效果位置右侧（旋转类型 1 的翻面来源），`pose` 提供皮肤键 + 骨骼姿态。
        /// 位置与旋转都按 `def.spawn` 走 `VfxMounts`（HIT 点 / 枪口 / 脚底）。
        /// </summary>
        public FxHandle SpawnOriented(string key, double col, double row, double height,
            double aimX, double aimY, bool aimValid, bool fourFace, double bodyYaw, bool flipFromLeft, FxPose pose)
        {
            Ensure();
            if (_sys == null) return null;
            var def = _lib != null ? _lib.Def(key) : null;
            var skin = index != null ? index.Skin(pose.unitKey) : null;
            MountPose["x"] = col;
            MountPose["y"] = row;
            MountPose["z"] = height;
            MountPose["back"] = pose.back;
            MountPose["left"] = pose.left;
            MountPose["view"] = pose.view;
            MountPose["strike"] = pose.strike;
            MountPose["scale"] = 1.0;
            var at = SpawnPosOf(def != null ? def.spawn : 2, skin, MountPose, col, row, height);
            LastSpawn = at;
            var place = new FxPlace { pos = ClientOf(at.x, at.y, at.z) };
            if (def != null)
            {
                RotateOf(def.spawn, skin, MountPose, out var rootRot, out var mountRot);
                if (rootRot != null) place.rootRot = rootRot;
                if (mountRot != null) place.mountRot = mountRot;
                var o = OrientOf(def.rotateType, def.leftIsDefault, def.rotY, def.useBodyRotation,
                    col, row, aimX, aimY, aimValid, fourFace, bodyYaw, flipFromLeft);
                place.yaw = o.yaw;
                if (o.mirror) place.mirror = true;
                if (o.flipY) place.flipY = true;
            }
            var handle = _sys.Spawn(key, place);
            if (handle != null) Spawned++;
            return handle;
        }

        /// <summary>重开：丢掉所有在播的特效（池保留）。</summary>
        public void Clear()
        {
            if (_sys != null) _sys.Clear();
            for (int i = 0; i < _objects.Count; i++)
                if (_objects[i] != null) _objects[i].SetActive(false);
            VisibleQuads = 0;
            VisibleMeshes = 0;
            VisibleStrips = 0;
            StEntries = 0;
            TintedEntries = 0;
            GainEntries = 0;
            RotatedEntries = 0;
            OpacityEntries = 0;
            DissolveEntries = 0;
            DisturbEntries = 0;
            DisturbCdEntries = 0;
            SimpleEntries = 0;
            DrawEntries = 0;
        }

        /// <summary>`dt` 是战斗秒；每帧调用（批处理里手动调）。</summary>
        public void Sync(float dt)
        {
            Ensure();
            if (_sys == null || !_sys.Active) return;
            if (host != null)
            {
                _w = Math.Max(1, host.ViewWidth);
                _h = Math.Max(1, host.ViewHeight);
            }
            _sys.Update(dt);
            _sys.Prepare(_w, _h);
            _used = 0;
            QuadsOnEdge = 0;
            {
                double t = _cam().tilt * Math.PI / 180;
                _viewDir = new Vector3(0f, -(float)Math.Cos(t), (float)Math.Sin(t));
            }
            VisibleQuads = 0;
            VisibleMeshes = 0;
            VisibleStrips = 0;
            StEntries = 0;
            TintedEntries = 0;
            GainEntries = 0;
            RotatedEntries = 0;
            OpacityEntries = 0;
            DissolveEntries = 0;
            DisturbEntries = 0;
            DisturbCdEntries = 0;
            SimpleEntries = 0;
            SkippedMeshes = 0;
            DrawEntries = 0;
            DrawList(_sys.ground, 4);
            DrawList(_sys.over, 20);
            for (int i = _used; i < _objects.Count; i++)
                if (_objects[i] != null) _objects[i].SetActive(false);
        }

        void DrawList(List<FxEntry> list, int order)
        {
            for (int i = 0; i < list.Count; i++) Draw(list[i], order);
        }

        void Draw(FxEntry e, int order)
        {
            if (e == null || e.count <= 0) return;
            switch (e.kind)
            {
                case "quad": DrawQuads(e, order); break;
                case "mesh": DrawMeshes(e, order); break;
                case "strip": DrawStrips(e, order); break;
            }
        }

        void DrawQuads(FxEntry e, int order)
        {
            var fd = _sys.fd;
            var look = Look(e);
            int n = e.count;
            var verts = new Vector3[n * 4];
            var uvs = new Vector2[n * 4];
            var uvs2 = new Vector2[n * 4];
            var cols = new Color32[n * 4];
            var tris = new int[n * 6];
            // Disturb(CustomData) 家族要自定义顶点流（uv3 = t0 + t1.xy，uv4 = t1.zw + t2.xy）
            bool custom = look.family >= 3;
            var uvs3 = custom ? new Vector4[n * 4] : null;
            var uvs4 = custom ? new Vector4[n * 4] : null;
            int vi = 0, ti = 0;
            var cx = new[] { -0.5f, 0.5f, 0.5f, -0.5f };
            var cy = new[] { -0.5f, -0.5f, 0.5f, 0.5f };
            var norms = new Vector3[n * 4];
            for (int i = 0; i < n; i++)
            {
                int o = (e.first + i) * FrameData.QUAD_STRIDE;
                var center = RenderOf(fd.quad[o], fd.quad[o + 1], fd.quad[o + 2]);
                var axV = DirOf(fd.quad[o + 3], fd.quad[o + 4], fd.quad[o + 5]);
                var ayV = DirOf(fd.quad[o + 6], fd.quad[o + 7], fd.quad[o + 8]);
                float r = fd.quad[o + 9], g = fd.quad[o + 10], b = fd.quad[o + 11], a = fd.quad[o + 12];
                float u0 = fd.quad[o + 13], v0 = fd.quad[o + 14];
                float du = fd.quad[o + 15], dv = fd.quad[o + 16];
                var col = Tinted(r, g, b, a, look);
                // 面法线 = 两条边的叉积（glsl.js 顶点着色器；Rim 家族要它）
                var nrm = Vector3.Cross(axV, ayV);
                nrm = nrm.sqrMagnitude > 1e-12f ? nrm.normalized : new Vector3(0, 0, -1);
                if (Math.Abs(ayV.sqrMagnitude) > 1e-12f && _viewDir.sqrMagnitude > 1e-6f
                    && Math.Abs(Vector3.Dot(ayV, _viewDir)) > 0.99f * ayV.magnitude) QuadsOnEdge++;
                var c3 = custom ? new Vector4(fd.quad[o + 17], fd.quad[o + 18], fd.quad[o + 19], fd.quad[o + 20]) : Vector4.zero;
                var c4 = custom ? new Vector4(fd.quad[o + 21], fd.quad[o + 22], fd.quad[o + 23], fd.quad[o + 24]) : Vector4.zero;
                for (int k = 0; k < 4; k++)
                {
                    verts[vi] = center + axV * cx[k] + ayV * cy[k];
                    float uu = u0 + (cx[k] + 0.5f) * du;
                    float vv = v0 + (cy[k] + 0.5f) * dv;
                    uvs[vi] = UvOf(uu, vv, look, false);
                    uvs2[vi] = UvOf(uu, vv, look, true);
                    cols[vi] = col;
                    norms[vi] = nrm;
                    if (custom) { uvs3[vi] = c3; uvs4[vi] = c4; }
                    vi++;
                }
                int b0 = i * 4;
                tris[ti++] = b0; tris[ti++] = b0 + 1; tris[ti++] = b0 + 2;
                tris[ti++] = b0; tris[ti++] = b0 + 2; tris[ti++] = b0 + 3;
            }

            var mesh = new Mesh { name = "fxquad" };
            if (verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            if (look.dissolve > 0) mesh.uv2 = uvs2;
            if (custom) { mesh.SetUVs(3, new List<Vector4>(uvs3)); mesh.SetUVs(4, new List<Vector4>(uvs4)); }
            mesh.colors32 = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            Emit(order, mesh, e.mat, look);
            VisibleQuads += n;
        }

        /// <summary>
        /// 网格粒子（renderer 模式 mesh）：实例 = center + m0·x + m1·y + m2·z（GLSL 的 mesh 顶点着色），
        /// UV = uvr.xy + uv0·uvr.zw，颜色 = 实例色 × 顶点色。每个条目合成一块网格。
        /// </summary>
        void DrawMeshes(FxEntry e, int order)
        {
            var data = _lib != null ? _lib.Mesh(e.meshKey) : null;
            if (data == null || data.positions == null || data.positions.Length < 3)
            {
                SkippedMeshes += e.count;
                return;
            }
            int vc = data.positions.Length / 3;
            int[] sub = null;
            if (data.submeshes != null && data.submeshes.Count > 0)
                sub = data.submeshes[Mathf.Clamp(e.submesh, 0, data.submeshes.Count - 1)];
            if (sub == null || sub.Length == 0)
            {
                SkippedMeshes += e.count;
                return;
            }

            int n = e.count;
            var fd = _sys.fd;
            var look = Look(e);
            var verts = new Vector3[vc * n];
            var norms = new Vector3[vc * n];
            var uvs = new Vector2[vc * n];
            var uvs2 = new Vector2[vc * n];
            var cols = new Color32[vc * n];
            var tris = new int[sub.Length * n];
            bool custom = look.family >= 3;
            var uvs3 = custom ? new Vector4[vc * n] : null;
            var uvs4 = custom ? new Vector4[vc * n] : null;
            bool hasNrm = data.normals != null && data.normals.Length >= vc * 3;
            bool hasUv = data.uv0 != null && data.uv0.Length >= vc * 2;
            bool hasCol = data.colors != null && data.colors.Length >= vc * 4;

            for (int i = 0; i < n; i++)
            {
                int o = (e.first + i) * FrameData.MESH_STRIDE;
                var center = RenderOf(fd.mesh[o], fd.mesh[o + 1], fd.mesh[o + 2]);
                var m0 = DirOf(fd.mesh[o + 3], fd.mesh[o + 4], fd.mesh[o + 5]);
                var m1 = DirOf(fd.mesh[o + 6], fd.mesh[o + 7], fd.mesh[o + 8]);
                var m2 = DirOf(fd.mesh[o + 9], fd.mesh[o + 10], fd.mesh[o + 11]);
                float cr = fd.mesh[o + 12], cg = fd.mesh[o + 13], cb = fd.mesh[o + 14], ca = fd.mesh[o + 15];
                float u0 = fd.mesh[o + 16], v0 = fd.mesh[o + 17];
                float du = fd.mesh[o + 18], dv = fd.mesh[o + 19];
                var c3 = custom ? new Vector4(fd.mesh[o + 20], fd.mesh[o + 21], fd.mesh[o + 22], fd.mesh[o + 23]) : Vector4.zero;
                var c4 = custom ? new Vector4(fd.mesh[o + 24], fd.mesh[o + 25], fd.mesh[o + 26], fd.mesh[o + 27]) : Vector4.zero;
                int vb = i * vc, tb = i * sub.Length;
                for (int v = 0; v < vc; v++)
                {
                    float px = (float)data.positions[v * 3];
                    float py = (float)data.positions[v * 3 + 1];
                    float pz = (float)data.positions[v * 3 + 2];
                    verts[vb + v] = center + m0 * px + m1 * py + m2 * pz;
                    if (custom) { uvs3[vb + v] = c3; uvs4[vb + v] = c4; }
                    if (hasNrm)
                    {
                        var nrm = m0 * (float)data.normals[v * 3]
                            + m1 * (float)data.normals[v * 3 + 1]
                            + m2 * (float)data.normals[v * 3 + 2];
                        norms[vb + v] = nrm.sqrMagnitude > 1e-12f ? nrm.normalized : new Vector3(0, 0, -1);
                    }
                    float uu, vv;
                    if (hasUv)
                    {
                        uu = u0 + (float)data.uv0[v * 2] * du;
                        vv = v0 + (float)data.uv0[v * 2 + 1] * dv;
                    }
                    else { uu = u0; vv = v0; }
                    uvs[vb + v] = UvOf(uu, vv, look, false);
                    uvs2[vb + v] = UvOf(uu, vv, look, true);
                    float vr = hasCol ? (float)data.colors[v * 4] : 1f;
                    float vg = hasCol ? (float)data.colors[v * 4 + 1] : 1f;
                    float vbcol = hasCol ? (float)data.colors[v * 4 + 2] : 1f;
                    float va = hasCol ? (float)data.colors[v * 4 + 3] : 1f;
                    cols[vb + v] = Tinted(cr * vr, cg * vg, cb * vbcol, ca * va, look);
                }
                for (int k = 0; k < sub.Length; k++) tris[tb + k] = sub[k] + vb;
            }

            var mesh = new Mesh { name = "fxmesh" };
            if (verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            if (hasNrm) mesh.normals = norms;
            mesh.uv = uvs;
            if (look.dissolve > 0) mesh.uv2 = uvs2;
            if (custom) { mesh.SetUVs(3, new List<Vector4>(uvs3)); mesh.SetUVs(4, new List<Vector4>(uvs4)); }
            mesh.colors32 = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            Emit(order, mesh, e.mat, look);
            VisibleMeshes += n;
        }

        /// <summary>拖尾 / 丝带（kind=strip）：顶点来自 fd.strip（pos/uv/color/normal），索引取 fd.index 的区间。</summary>
        void DrawStrips(FxEntry e, int order)
        {
            var fd = _sys.fd;
            if (fd.ns <= 0 || fd.index == null) return;
            if (e.first < 0 || e.first + e.count > fd.ni || e.count < 3) return;
            int nv = fd.ns;
            var look = Look(e);
            var verts = new Vector3[nv];
            var norms = new Vector3[nv];
            var uvs = new Vector2[nv];
            var uvs2 = new Vector2[nv];
            var cols = new Color32[nv];
            for (int v = 0; v < nv; v++)
            {
                int o = v * FrameData.STRIP_STRIDE;
                verts[v] = RenderOf(fd.strip[o], fd.strip[o + 1], fd.strip[o + 2]);
                uvs[v] = UvOf(fd.strip[o + 3], fd.strip[o + 4], look, false);
                uvs2[v] = UvOf(fd.strip[o + 3], fd.strip[o + 4], look, true);
                cols[v] = Tinted(fd.strip[o + 5], fd.strip[o + 6], fd.strip[o + 7], fd.strip[o + 8], look);
                norms[v] = DirOf(fd.strip[o + 9], fd.strip[o + 10], fd.strip[o + 11]);
            }
            var tris = new int[e.count];
            for (int k = 0; k < e.count; k++) tris[k] = (int)fd.index[e.first + k];

            var mesh = new Mesh { name = "fxstrip" };
            if (nv > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            if (look.dissolve > 0) mesh.uv2 = uvs2;
            mesh.colors32 = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            Emit(order, mesh, e.mat, look);
            VisibleStrips += e.count / 3;
        }

        /// <summary>把一个绘制条目落到对象池里的槽位（材质 + 深度顺序 + 逐条目的溶解参数）。</summary>
        void Emit(int order, Mesh mesh, VfxCompiledMaterial mat, FxLook look)
        {
            var slot = Slot(_used++);
            var mf = slot.GetComponent<MeshFilter>();
            if (mf.sharedMesh != null) DestroyObj(mf.sharedMesh);
            mf.sharedMesh = mesh;
            var mr = slot.GetComponent<MeshRenderer>();
            var m = MaterialFor(mat);
            if (m != null) mr.sharedMaterial = m;
            mr.sortingOrder = order;
            if (m != null)
            {
                if (look.dissolve > 0 || look.family != 0)
                {
                    if (_block == null) _block = new MaterialPropertyBlock();
                    mr.GetPropertyBlock(_block);
                    _block.SetFloat("_EnableDissolve", look.dissolve);
                    _block.SetFloat("_Amount", look.amount);
                    _block.SetFloat("_BorderWidth", look.border);
                    _block.SetFloat("_Amount2", look.amount2);
                    _block.SetFloat("_BorderWidth2", look.border2);
                    _block.SetFloat("_DissolveChannel", look.dissolveChannel);
                    _block.SetFloat("_UseDissolveTex", look.useDissolve);
                    _block.SetFloat("_DissolveIntensity", look.intensity);
                    var t1 = TextureOf(look.dissolveTex);
                    var t2 = TextureOf(look.dissolveTex2);
                    if (t1 != null) _block.SetTexture("_DissolveTex", t1);
                    if (t2 != null) _block.SetTexture("_DissolveTex2", t2);
                    if (look.family != 0) SetDisturbBlock(_block, look, mat);
                    mr.SetPropertyBlock(_block);
                }
                else mr.SetPropertyBlock(null);
            }
            slot.SetActive(true);
            DrawEntries++;
        }

        /// <summary>Disturb 家族的片元参数：家族号、四组 `_ST`、强度 / 锚点、开关与两张扭曲图 / 权重图。</summary>
        void SetDisturbBlock(MaterialPropertyBlock block, FxLook look, VfxCompiledMaterial mat)
        {
            block.SetFloat("_Family", look.family);
            block.SetVector("_MainTex_ST", look.mainSt);
            block.SetVector("_DisturTex_ST", look.disturSt);
            block.SetVector("_DisturTex2_ST", look.distur2St);
            block.SetVector("_WeightTex_ST", look.weightSt);
            block.SetVector("_DissolveTex_ST", look.dissolveSt);
            block.SetFloat("_IntensityU", look.intensityU);
            block.SetFloat("_IntensityV", look.intensityV);
            block.SetFloat("_AnchorU", look.anchorU);
            block.SetFloat("_AnchorV", look.anchorV);
            block.SetFloat("_IntensityU2", look.intensityU2);
            block.SetFloat("_IntensityV2", look.intensityV2);
            block.SetFloat("_AnchorU2", look.anchorU2);
            block.SetFloat("_AnchorV2", look.anchorV2);
            block.SetFloat("_UseDisturb2", look.useDisturb2);
            block.SetFloat("_UseWeight", look.useWeight);
            block.SetFloat("_UseDissolve2", look.useDissolve2);
            block.SetFloat("_ACtrl", look.aCtrl);
            block.SetVector("_TweenXY", new Vector4(look.tweenX, look.tweenY, 0f, 0f));
            block.SetVector("_TweenZW", new Vector4(look.tweenZ, look.tweenW, 0f, 0f));
            var d1 = TextureNamed(mat, look.disturTex);
            var d2 = TextureNamed(mat, look.disturTex2);
            var w = TextureNamed(mat, look.weightTex);
            if (d1 != null) block.SetTexture("_DisturTex", d1);
            if (d2 != null) block.SetTexture("_DisturTex2", d2);
            if (w != null) block.SetTexture("_WeightTex", w);
            // Disturb(CustomData) / Ram Disturb(CustomData)
            if (look.family < 2.5) return;
            if (look.family < 4.5)
            {
                block.SetVector("_DisturbTex_ST", look.disturbSt);
                block.SetVector("_RamTex_ST", look.ramSt);
                block.SetFloat("_DisturbTexChannel", look.disturbChannel);
                block.SetFloat("_DissolvTexChannel", look.dissolveTexChannel);
                block.SetFloat("_RamTexChannel", look.ramChannel);
                block.SetFloat("_MainUSpeed", look.mainUSpeed);
                block.SetFloat("_MainVSpeed", look.mainVSpeed);
                block.SetFloat("_DissolveUSpeed", look.dissUSpeed);
                block.SetFloat("_DissolveVSpeed", look.dissVSpeed);
                block.SetFloat("_DisturbUSpeed", look.distUSpeed);
                block.SetFloat("_DisturbVSpeed", look.distVSpeed);
                block.SetFloat("_DisturbScale", look.disturbScale);
                block.SetFloat("_DisturbInfluenceDissolveUV", look.influenceDissolve);
                block.SetFloat("_DisturbInfluenceMainUV", look.influenceMain);
                block.SetFloat("_HG_UV_ROTATION", look.rotOn);
                block.SetVector("_Rotation0", look.rot);
                block.SetVector("_Rotation1", look.rotD);
                block.SetVector("_Rotation2", look.rot2);
                block.SetVector("_Rotation3", look.rot3);
                block.SetFloat("_Cvs", look.cvs);
                block.SetFloat("_PremultiplyAlpha", look.premul);
                block.SetFloat("_TimeY", (float)(_sys != null ? _sys.time : 0));
                var ram = TextureNamed(mat, look.ramTex);
                if (ram != null) block.SetTexture("_RamTex", ram);
                return;
            }
            // Ram / Mask / Rim / Flipbook / Multiply
            block.SetVector("_RamTex_ST", look.ramSt);
            block.SetVector("_AddTex_ST", look.addSt);
            block.SetFloat("_AddFactor", look.addFactor);
            block.SetFloat("_RimPower", look.rimPower);
            block.SetFloat("_TintA", look.tintA);
            block.SetFloat("_Rows", look.rows);
            block.SetFloat("_Columns", look.columns);
            block.SetFloat("_Speed", look.speed);
            block.SetFloat("_AlphaIntensity", look.alphaIntensity);
            block.SetFloat("_TimeY", (float)(_sys != null ? _sys.time : 0));
            var ramTex = TextureNamed(mat, look.ramTex);
            if (ramTex != null) block.SetTexture("_RamTex", ramTex);
            var add = TextureNamed(mat, look.addTex);
            if (add != null) block.SetTexture("_AddTex", add);
            var mask = TextureNamed(mat, look.maskTex);
            if (mask != null) block.SetTexture("_MaskTex", mask);
        }

        /// <summary>材质里某个名字的纹理（没有文件时返回 null，片元就用 shader 里的默认值）。</summary>
        Texture TextureNamed(VfxCompiledMaterial mat, string name)
        {
            if (mat == null || string.IsNullOrEmpty(name)) return null;
            foreach (var t in mat.textures)
                if (t != null && t.name == name && !string.IsNullOrEmpty(t.key)) return TextureOf(t.key);
            return null;
        }

        Texture TextureOf(string key)
        {
            if (string.IsNullOrEmpty(key) || _lib == null) return null;
            var url = _lib.TextureUrl(key);
            return url != null ? PortAssets.Texture(url) : null;
        }

        /// <summary>批处理（编辑模式）里用 DestroyImmediate，Play 模式用 Destroy（延迟到帧末）。</summary>
        static void DestroyObj(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        GameObject Slot(int i)
        {
            while (_objects.Count <= i)
            {
                var go = new GameObject("fx_" + _objects.Count);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
                _objects.Add(go);
            }
            return _objects[i];
        }

        /// <summary>0…1 的浮点色 → 字节（超过 1 的（家族 ×2 后）按白截断，与 8 位 framebuffer 一致）。</summary>
        static byte Byte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        /// <summary>一个绘制条目的外观：UV 变换 / 旋转 / 滚动、tint、家族增益、`_Opacity` 与溶解参数。</summary>
        sealed class FxLook
        {
            public Vector4 st = new Vector4(1, 1, 0, 0);
            public Vector4 tint = Vector4.one;
            public float gain = 1f;      // RGB 的家族 ×2
            public float gainA = 1f;     // alpha 的 ×2（dissolveVc 不乘）
            public float opacity = 1f;
            public bool spin;
            public Vector4 rot = new Vector4(1, 0, 0, 1);
            public Vector4 rotD = new Vector4(1, 0, 0, 1);
            public float scrollU, scrollV, dScrollU, dScrollV;
            public bool wrap;
            public Vector4 dissolveSt = new Vector4(1, 1, 0, 0);
            public int dissolve;         // 0 关 / 1 AB·Add / 2 VertexColor Major / 3 Double / 4 CustomData
            public string dissolveTex, dissolveTex2;
            public float amount, border = 0.1f, amount2, border2 = 0.1f;
            public float dissolveChannel, useDissolve = 1f, intensity;
            // Disturb 家族（glsl.js disturbOrigin / disturbAnchor）：片元里按原始 UV 重采样
            public int family;           // 0 关 / 1 Origin / 2 Anchor
            public Vector4 mainSt = new Vector4(1, 1, 0, 0);
            public Vector4 disturSt = new Vector4(1, 1, 0, 0), distur2St = new Vector4(1, 1, 0, 0);
            public Vector4 weightSt = new Vector4(1, 1, 0, 0);
            public float intensityU, intensityV, anchorU = 0.5f, anchorV = 0.5f;
            public float intensityU2, intensityV2, anchorU2 = 0.5f, anchorV2 = 0.5f;
            public float useDisturb2, useWeight, useDissolve2, aCtrl = 1f;
            public float tweenX, tweenY, tweenZ, tweenW;
            public string disturTex, disturTex2, weightTex;
            // Disturb(CustomData) / Ram Disturb(CustomData)：滚动 / 旋转的 UV、权重图扭曲、自定义顶点流
            public Vector4 disturbSt = new Vector4(1, 1, 0, 0), ramSt = new Vector4(1, 1, 0, 0);
            public float disturbChannel, dissolveTexChannel, ramChannel;
            public float mainUSpeed, mainVSpeed, dissUSpeed, dissVSpeed, distUSpeed, distVSpeed;
            public float disturbScale = 1f, influenceDissolve, influenceMain;
            public float rotOn;
            public Vector4 rot2 = new Vector4(1, 0, 0, 1), rot3 = new Vector4(1, 0, 0, 1);
            public float cvs, premul = 5f;
            public string ramTex;
            // Ram / Mask / Rim / Flipbook / Multiply
            public string addTex, maskTex;
            public Vector4 addSt = new Vector4(1, 1, 0, 0);
            public float addFactor = 0.5f, rimPower = 3f, tintA = 1f;
            public float rows = 1f, columns = 1f, speed = 1f, alphaIntensity = 1f;
        }

        /// <summary>
        /// 条目的 UV 变换、tint 与家族增益（JS 顶点着色器之后的 `u_&lt;tex&gt;_ST` / `u_TintColor` / 片元里的 `×2`），
        /// 以及 Dissolve 家族（`_Amount` / `_BorderWidth` / 通道 / 双溶解 / CustomData 的滚动）与 `_Opacity`。
        /// </summary>
        FxLook Look(FxEntry e)
        {
            var look = new FxLook();
            var mat = e.mat;
            if (mat == null) return look;
            string fam = mat.family ?? "";
            bool dissolveFam = fam.StartsWith("dissolve", StringComparison.Ordinal);
            look.gain = mat.family == "basic" || mat.family == "legacyAlpha" || dissolveFam ? 2f : 1f;
            if (fam == "dissolveVc") look.gainA = 1f;
            var tex = MainTexture(mat);
            if (tex != null && mat.vecs.TryGetValue(tex.name + "_ST", out var stv) && ToVec4(stv, out var s))
                look.st = s;
            if (!TryVec4(e.ov, "_TintColor", out var t)
                && !(mat.vecs.TryGetValue("_TintColor", out var tv) && ToVec4(tv, out t))
                && !(mat.vecs.TryGetValue("_Color", out var cv) && ToVec4(cv, out t))
                && !(mat.vecs.TryGetValue("_MainColor", out var mv) && ToVec4(mv, out t)))
                t = Vector4.one;
            look.tint = t;
            look.opacity = FloatOf(e.ov, mat, "_Opacity", 1f);

            // Disturb Origin / Anchor / (CustomData)：扭曲家族的决定权交给 `LookDisturb`（后面还要用到 tint 的 alpha）
            if (fam == "disturbOrigin" || fam == "disturbAnchor") LookDisturb(look, fam, e.ov, mat);
            else if (fam == "disturbCd" || fam == "ramDisturbCd") LookDisturbCd(look, fam, e.ov, mat);
            else if (fam == "ram" || fam == "mask" || fam == "rimTex" || fam == "rimTint"
                || fam == "flipbook" || fam == "multiply") LookSimple(look, fam, e.ov, mat);

            // UV 旋转（FxUVRotation 写进 matOv）：主纹理用 _Rotation0，溶解纹理用 _Rotation1
            if (e.ov != null && TryFloat(e.ov, "_HG_UV_ROTATION", out var rotOn) && rotOn > 0.5)
            {
                look.spin = true;
                if (TryVec4(e.ov, "_Rotation0", out var r0)) look.rot = r0;
                if (TryVec4(e.ov, "_Rotation1", out var r1)) look.rotD = r1;
            }
            if (TryVec4(mat.vecs, "_DissolveTex_ST", out var dst)) look.dissolveSt = dst;
            if (TryVec4(e.ov, "_DissolveTex_ST", out var dst2)) look.dissolveSt = dst2;

            if (dissolveFam)
            {
                if (fam == "dissolveVc") look.dissolve = 2;
                else if (fam == "dissolveDouble") look.dissolve = 3;
                else if (fam == "dissolveCd") look.dissolve = 4;
                else look.dissolve = 1;
                look.dissolveTex = fam == "dissolveDouble" ? "_DissolveTex_01" : "_DissolveTex";
                if (fam == "dissolveDouble") look.dissolveTex2 = "_DissolveTex_02";
                look.amount = FloatOf(e.ov, mat, "_Amount", 0f);
                look.border = FloatOf(e.ov, mat, "_BorderWidth", 0.1f);
                look.amount2 = FloatOf(e.ov, mat, "_Amount_01", 0f);
                look.border2 = FloatOf(e.ov, mat, "_BorderWidth_01", 0.1f);
                if (fam == "dissolveDouble")
                {
                    // Double：两个蒙版各一组 amount / border（`_Amount_01` 与 `_Amount_02`）
                    look.amount = FloatOf(e.ov, mat, "_Amount_01", 0f);
                    look.border = FloatOf(e.ov, mat, "_BorderWidth_01", 0.1f);
                    look.amount2 = FloatOf(e.ov, mat, "_Amount_02", 0f);
                    look.border2 = FloatOf(e.ov, mat, "_BorderWidth_02", 0.1f);
                }
                look.dissolveChannel = FloatOf(e.ov, mat, "_DissolveTexChannel",
                    FloatOf(e.ov, mat, "_DissolvTexChannel", 0f));
                look.useDissolve = FloatOf(e.ov, mat, "_UseDissolveTex", 1f);
                look.intensity = FloatOf(e.ov, mat, "_DissolveIntensity", 0f);
                if (fam == "dissolveTween")
                {
                    // `fract(st + _Time × _UVTween)`：xy 主纹理、zw 溶解
                    look.wrap = true;
                    if (TryVec4(e.ov, "_UVTween", out var tw) || TryVec4(mat.vecs, "_UVTween", out tw))
                    {
                        double time = _sys != null ? _sys.time : 0;
                        look.scrollU = (float)(time * tw.x);
                        look.scrollV = (float)(time * tw.y);
                        look.dScrollU = (float)(time * tw.z);
                        look.dScrollV = (float)(time * tw.w);
                    }
                }
                else if (fam == "dissolveCd")
                {
                    look.wrap = true;
                    double time = _sys != null ? _sys.time : 0;
                    look.scrollU = (float)(time * FloatOf(e.ov, mat, "_MainUSpeed", 0f));
                    look.scrollV = (float)(time * FloatOf(e.ov, mat, "_MainVSpeed", 0f));
                    look.dScrollU = (float)(time * FloatOf(e.ov, mat, "_DissolveUSpeed", 0f));
                    look.dScrollV = (float)(time * FloatOf(e.ov, mat, "_DissolveVSpeed", 0f));
                }
            }

            if (look.st.x != 1 || look.st.y != 1 || look.st.z != 0 || look.st.w != 0) StEntries++;
            if (look.tint.x != 1 || look.tint.y != 1 || look.tint.z != 1 || look.tint.w != 1) TintedEntries++;
            if (look.gain != 1) GainEntries++;
            if (look.spin) RotatedEntries++;
            if (look.opacity != 1) OpacityEntries++;
            if (look.dissolve > 0) DissolveEntries++;
            if (look.family != 0) DisturbEntries++;
            if (look.family >= 3 && look.family <= 4) DisturbCdEntries++;
            if (look.family >= 5) SimpleEntries++;
            return look;
        }

        /// <summary>
        /// Disturb Origin / Disturb Anchor（glsl.js）：主 UV 被扭曲图推开，所以这两个家族在片元里按**原始 UV**
        /// 重采样，`_MainTex_ST` / `_DisturTex_ST` / … 与强度 / 锚点都逐条目写进 `MaterialPropertyBlock`。
        /// 顶点色里的 tint 还是 `_MainColor`：Origin 再乘一次 `_MainColor.a`（JS `c * u_MainColor.a * 2`），
        /// Anchor 乘 `1 + _MainColorACtrl·(_MainColor.a − 1)`（JS 的 `c.rgb/a *= …`），两者最终都 ×2。
        /// </summary>
        void LookDisturb(FxLook look, string fam, Dictionary<string, object> ov, VfxCompiledMaterial mat)
        {
            bool anchor = fam == "disturbAnchor";
            look.family = anchor ? 2 : 1;
            look.mainSt = look.st;
            look.aCtrl = FloatOf(ov, mat, "_MainColorACtrl", 1f);
            float q = anchor ? 1f + look.aCtrl * (look.tint.w - 1f) : look.tint.w;
            look.gain = 2f * q;
            look.gainA = 2f * q;
            look.disturTex = "_DisturTex";
            look.disturSt = StOf(ov, mat, "_DisturTex_ST");
            look.intensityU = FloatOf(ov, mat, "_IntensityU", 0f);
            look.intensityV = FloatOf(ov, mat, "_IntensityV", 0f);
            look.useWeight = mat.defsWeight ? 1f : 0f;
            if (!anchor) return;
            look.disturTex2 = "_DisturTex_02";
            look.weightTex = "_WeightTex";
            look.distur2St = StOf(ov, mat, "_DisturTex_02_ST");
            look.weightSt = StOf(ov, mat, "_WeightTex_ST");
            look.anchorU = FloatOf(ov, mat, "_AnchorU", 0.5f);
            look.anchorV = FloatOf(ov, mat, "_AnchorV", 0.5f);
            look.intensityU2 = FloatOf(ov, mat, "_IntensityU_02", 0f);
            look.intensityV2 = FloatOf(ov, mat, "_IntensityV_02", 0f);
            look.anchorU2 = FloatOf(ov, mat, "_AnchorU_02", 0.5f);
            look.anchorV2 = FloatOf(ov, mat, "_AnchorV_02", 0.5f);
            look.useDisturb2 = FloatOf(ov, mat, "_ToggleUseDisturb2", 0f);
            look.useDissolve2 = FloatOf(ov, mat, "_ToggleUseDissolve", 0f);
            // 锚点分支自己带一张溶解蒙版（`_DissolveTex`，片元里按扭曲后的 UV 采样）
            if (look.useDissolve2 > 0.5f) look.dissolveTex = "_DissolveTex";
            // `tw = fract(_Time.y × _UVTween)`：xy 推主纹理、zw 推扭曲纹理
            if (TryVec4(ov, "_UVTween", out var tw) || TryVec4(mat.vecs, "_UVTween", out tw))
            {
                double time = _sys != null ? _sys.time : 0;
                look.tweenX = Frac((float)(time * tw.x));
                look.tweenY = Frac((float)(time * tw.y));
                look.tweenZ = Frac((float)(time * tw.z));
                look.tweenW = Frac((float)(time * tw.w));
            }
        }

        /// <summary>JS `fract`。</summary>
        static float Frac(float v) => v - Mathf.Floor(v);

        /// <summary>
        /// Ram / Mask / Rim Texture / Rim Tint / Flipbook / Multiply（glsl.js 335-410）：都是「主纹理 + 若干贴图」的
        /// 简单组合，片元按原始 UV 自己套 `_ST`；`_Family` 5 Ram / 6 Mask / 7 RimTex / 8 RimTint / 9 Flipbook /
        /// 10 Multiply。Rim 的 alpha 只乘 tint 的 alpha（`_TintA`），不看顶点 alpha；其余族沿用顶点色（含 tint / ×2）。
        /// </summary>
        void LookSimple(FxLook look, string fam, Dictionary<string, object> ov, VfxCompiledMaterial mat)
        {
            look.tintA = look.tint.w;
            switch (fam)
            {
                case "ram":
                    look.family = 5;
                    look.mainSt = look.st;
                    look.ramTex = "_RamTex";
                    look.ramSt = StOf(ov, mat, "_RamTex_ST");
                    look.gain = 2f; look.gainA = 2f;
                    break;
                case "mask":
                    look.family = 6;
                    look.mainSt = look.st;
                    look.addTex = "_AddTex";
                    look.maskTex = "_MaskTex";
                    look.addSt = StOf(ov, mat, "_AddTex_ST");
                    look.addFactor = FloatOf(ov, mat, "_AddFactor", 0.5f);
                    look.gain = 2f; look.gainA = 2f;
                    break;
                case "rimTex":
                    look.family = 7;
                    look.mainSt = look.st;
                    look.rimPower = FloatOf(ov, mat, "_RimPower", 3f);
                    break;
                case "rimTint":
                    look.family = 8;
                    look.rimPower = FloatOf(ov, mat, "_RimPower", 3f);
                    break;
                case "flipbook":
                    look.family = 9;
                    look.rows = FloatOf(ov, mat, "_Rows", 1f);
                    look.columns = FloatOf(ov, mat, "_Columns", 1f);
                    look.speed = FloatOf(ov, mat, "_Speed", 1f);
                    look.alphaIntensity = FloatOf(ov, mat, "_AlphaIntensity", 1f);
                    break;
                default:
                    look.family = 10;   // multiply
                    look.mainSt = look.st;
                    break;
            }
        }

        /// <summary>
        /// Disturb(CustomData) / Ram Disturb(CustomData)（glsl.js 284-333）：主 / 溶解 / 扭曲 / 权重（或 Ram）四路 UV
        /// 各自 `_ST` → 旋转 → 滚动，扭曲图 × 权重图推开主 / 溶解 UV；自定义顶点流（uv3 / uv4）再加 UV 偏移、
        /// 强度与边框。tint 是 `_MainColor`，最终 `a = 2·t.a·_Opacity`、`rgb × 2`，再按 `_PremultiplyAlpha` 预乘。
        /// </summary>
        void LookDisturbCd(FxLook look, string fam, Dictionary<string, object> ov, VfxCompiledMaterial mat)
        {
            bool ram = fam == "ramDisturbCd";
            look.family = ram ? 4 : 3;
            look.mainSt = look.st;
            look.gain = 2f;
            look.gainA = 2f;
            look.disturTex = ram ? "_DisturbTex" : "_DisturbTex";
            look.weightTex = "_WeightTex";
            look.ramTex = ram ? "_RamTex" : null;
            look.disturSt = StOf(ov, mat, "_DisturbTex_ST");
            look.weightSt = StOf(ov, mat, "_WeightTex_ST");
            look.ramSt = StOf(ov, mat, "_RamTex_ST");
            look.disturbChannel = FloatOf(ov, mat, "_DisturbTexChannel", 0f);
            look.dissolveTexChannel = FloatOf(ov, mat, "_DissolvTexChannel", 0f);
            look.ramChannel = FloatOf(ov, mat, "_RamTexChannel", 0f);
            look.intensityU = FloatOf(ov, mat, "_IntensityU", 0f);
            look.intensityV = FloatOf(ov, mat, "_IntensityV", 0f);
            look.mainUSpeed = FloatOf(ov, mat, "_MainUSpeed", 0f);
            look.mainVSpeed = FloatOf(ov, mat, "_MainVSpeed", 0f);
            look.dissUSpeed = FloatOf(ov, mat, "_DissolveUSpeed", 0f);
            look.dissVSpeed = FloatOf(ov, mat, "_DissolveVSpeed", 0f);
            look.distUSpeed = FloatOf(ov, mat, "_DisturbUSpeed", 0f);
            look.distVSpeed = FloatOf(ov, mat, "_DisturbVSpeed", 0f);
            look.disturbScale = FloatOf(ov, mat, "_DisturbScale", 1f);
            look.influenceDissolve = FloatOf(ov, mat, "_DisturbInfluenceDissolveUV", 0f);
            look.influenceMain = FloatOf(ov, mat, "_DisturbInfluenceMainUV", 0f);
            look.cvs = mat.defsCvs ? 1f : 0f;
            look.premul = FloatOf(ov, mat, "_PremultiplyAlpha", 5f);
            if (TryFloat(ov, "_HG_UV_ROTATION", out var rotOn) && rotOn > 0.5f)
            {
                look.rotOn = 1f;
                if (TryVec4(ov, "_Rotation0", out var r0)) look.rot = r0;
                if (TryVec4(ov, "_Rotation1", out var r1)) look.rotD = r1;
                if (TryVec4(ov, "_Rotation2", out var r2)) look.rot2 = r2;
                if (TryVec4(ov, "_Rotation3", out var r3)) look.rot3 = r3;
            }
            if (ram) look.dissolveTex = "_DissolveTex";
        }

        /// <summary>材质的 `<tex>_ST`（`e.ov` 优先，材质里兜底）。</summary>
        static Vector4 StOf(Dictionary<string, object> ov, VfxCompiledMaterial mat, string key)
        {
            if (TryVec4(ov, key, out var v)) return v;
            if (mat != null && mat.vecs.TryGetValue(key, out var list) && ToVec4(list, out v)) return v;
            return new Vector4(1, 1, 0, 0);
        }

        /// <summary>条目 UV：先做 `_ST`，再按 `_HG_UV_ROTATION` 绕 0.5 旋转，最后滚动（tween / Cd 取 fract）。</summary>
        Vector2 UvOf(float u, float v, FxLook look, bool dissolve)
        {
            // Disturb 家族在片元里按原始 UV 重采样（扭曲要逐像素查图，CPU 烘焙不了）
            if (look.family != 0) return new Vector2(u, v);
            var st = dissolve ? look.dissolveSt : look.st;
            float x = u * st.x + st.z;
            float y = v * st.y + st.w;
            if (look.spin)
            {
                var r = dissolve ? look.rotD : look.rot;
                float cx = x - 0.5f, cy = y - 0.5f;
                x = cx * r.x + cy * r.z + 0.5f;
                y = cx * r.y + cy * r.w + 0.5f;
            }
            if (dissolve) { x += look.dScrollU; y += look.dScrollV; }
            else { x += look.scrollU; y += look.scrollV; }
            if (look.wrap)
            {
                x -= Mathf.Floor(x);
                y -= Mathf.Floor(y);
            }
            return new Vector2(x, y);
        }

        static float FloatOf(Dictionary<string, object> ov, VfxCompiledMaterial mat, string key, float dflt)
        {
            if (TryFloat(ov, key, out var v)) return v;
            if (mat != null && mat.floats.TryGetValue(key, out var f) && !double.IsNaN(f) && !double.IsInfinity(f))
                return (float)f;
            return dflt;
        }

        static bool TryFloat(Dictionary<string, object> d, string key, out float outp)
        {
            outp = 0;
            if (d == null || !d.TryGetValue(key, out var raw)) return false;
            if (raw is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd)) { outp = (float)dd; return true; }
            if (raw is float ff) { outp = ff; return true; }
            if (raw is int ii) { outp = ii; return true; }
            return false;
        }

        static bool ToVec4(List<double> v, out Vector4 outp)
        {
            outp = Vector4.zero;
            if (v == null || v.Count < 4) return false;
            outp = new Vector4((float)v[0], (float)v[1], (float)v[2], (float)v[3]);
            return true;
        }

        static bool TryVec4(Dictionary<string, object> ov, string key, out Vector4 outp)
        {
            outp = Vector4.zero;
            if (ov == null || !ov.TryGetValue(key, out var raw)) return false;
            if (raw is List<double> list) return ToVec4(list, out outp);
            if (raw is double[] arr && arr.Length >= 4)
            {
                outp = new Vector4((float)arr[0], (float)arr[1], (float)arr[2], (float)arr[3]);
                return true;
            }
            return false;
        }

        static bool TryVec4(Dictionary<string, List<double>> vecs, string key, out Vector4 outp)
        {
            outp = Vector4.zero;
            if (vecs == null || !vecs.TryGetValue(key, out var list)) return false;
            return ToVec4(list, out outp);
        }

        /// <summary>顶点色：tint × 家族 ×2 × `_Opacity`（8 位 framebuffer 的白截断）。</summary>
        static Color32 Tinted(float r, float g, float b, float a, FxLook look)
            => new Color32(
                Byte(r * look.tint.x * look.gain),
                Byte(g * look.tint.y * look.gain),
                Byte(b * look.tint.z * look.gain),
                Byte(a * look.tint.w * look.gainA * look.opacity));

        /// <summary>主要纹理（优先 `_MainTex`；与取材质的规则一致）。</summary>
        static VfxTextureRef MainTexture(VfxCompiledMaterial mat)
        {
            VfxTextureRef first = null;
            if (mat == null) return null;
            foreach (var t in mat.textures)
            {
                if (t == null || string.IsNullOrEmpty(t.key)) continue;
                if (t.name == "_MainTex") return t;
                if (first == null) first = t;
            }
            return first;
        }

        /// <summary>
        /// 按条目的材质生成 Unity 材质：混合因子 / 深度测试 / 深度写入 / 剔除 / 纹理通道都取 prefab 编译结果
        /// （`VfxMaterials` 的枚举值恰好就是 Unity 的 BlendMode 数字），交给自带的 `Port/FxBasic`。
        /// </summary>
        Material MaterialFor(VfxCompiledMaterial mat)
        {
            var tex = MainTexture(mat);
            string texKey = tex != null ? tex.key : null;
            int src = mat != null ? mat.src : 5, dst = mat != null ? mat.dst : 10;
            int ztest = ZTestOf(mat);
            int zwrite = mat != null && mat.zWrite ? 1 : 0;
            int cull = CullOf(mat);
            int channel = mat != null && mat.floats.TryGetValue("_MainTexChannel", out var ch) ? (int)Math.Round(ch) : 0;
            string key = texKey + "|" + src + "," + dst + "," + ztest + "," + zwrite + "," + cull + "," + channel;
            if (_materials.TryGetValue(key, out var hit) && hit != null) return hit;
            var sh = Shader.Find("Port/FxBasic");
            Material m;
            if (sh != null)
            {
                m = new Material(sh);
                m.SetFloat("_SrcBlend", src);
                m.SetFloat("_DstBlend", dst);
                m.SetFloat("_ZTest", ztest);
                m.SetFloat("_ZWrite", zwrite);
                m.SetFloat("_Cull", cull);
                m.SetFloat("_MainTexChannel", channel);
            }
            else
            {
                // 找不到自定义着色器时退回旧的三选一（只按混合近似）
                string shaderName = src == 1 && dst == 10 ? "Spine/Skeleton"
                    : src == 5 && dst == 1 ? "Port/Additive" : "Sprites/Default";
                var fallback = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
                if (fallback == null) return null;   // 批处理 / 无图形设备时找不到着色器：这一条不画
                m = new Material(fallback);
            }
            if (texKey != null) m.mainTexture = PortAssets.Texture(_lib.TextureUrl(texKey));
            _materials[key] = m;
            return m;
        }

        /// <summary>深度测试：`zTest`（null = 材质里是 Disabled/Always）→ Unity `CompareFunction` 数字。</summary>
        static int ZTestOf(VfxCompiledMaterial mat)
        {
            if (mat == null || mat.zTest == null) return 8;   // Always
            switch (mat.zTest)
            {
                case "never": return 1;
                case "less": return 2;
                case "equal": return 3;
                case "lequal": return 4;
                case "greater": return 5;
                case "notequal": return 6;
                case "gequal": return 7;
                default: return 8;
            }
        }

        /// <summary>剔除：`Off` / `Back` / `Front` → Unity `CullMode` 数字。</summary>
        static int CullOf(VfxCompiledMaterial mat)
        {
            if (mat == null) return 0;
            if (mat.cull == "Back") return 2;
            if (mat.cull == "Front") return 1;
            return 0;
        }

        void OnDestroy()
        {
            foreach (var m in _meshes) if (m != null) Destroy(m);
            foreach (var kv in _materials) if (kv.Value != null) Destroy(kv.Value);
        }
    }
}
