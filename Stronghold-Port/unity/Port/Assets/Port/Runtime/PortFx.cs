// unity/Port/Assets/Port/Runtime/PortFx.cs
//
// 事件驱动的表现层：消费 Battle.DrainEvents() 的 atk / dmg / heal / skill / status / fx / spawn / deploy / die 事件。
// 官方特效一律交给已移植的接线器 `VfxWiringRunner`（wiring.js 的 FxWiring：attack / chain / damage / heal / skill /
// status / simFx / deploy / death / form，内部带着 SkillFx、TalentFx、FunnelFx 与弹道飞行）；它画了就不再画程序化的那层。
// 程序化兜底仍是已移植的 FxSim（sim/render/fx/*），还有飘字、格子弹道、地面红环。
// 坐标：wiring 全程用客户端的战斗帧 `(col-10, row-9, -height)`，绘制层用一个 90° 的容器把这份坐标映射到 Unity 的
// `(col, height, row)`（见 PortFxOfficialView 的 `_root`）。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public sealed class PortFx : MonoBehaviour
    {
        public PortBattleHost host;

        /// <summary>累计统计（冒烟断言用）。</summary>
        public int DmgCount { get; private set; }
        public int HealCount { get; private set; }
        public int Spawned { get; private set; }
        public int AttackCount { get; private set; }
        public int FxCount { get; private set; }
        /// <summary>这一场请求过的官方特效数（冒烟断言用）。</summary>
        public int OfficialSpawns => (_ofx != null ? _ofx.SpawnCount : 0) + _probeSpawns;
        /// <summary>部署（birth / 技能被动）播过几次。</summary>
        public int BirthSpawns { get; private set; }
        /// <summary>出生天赋（talents 的 `when: deploy`）播过几次（冒烟断言用）。</summary>
        public int TalentDeploySpawns { get; private set; }
        /// <summary>`generic.status` 循环开播过几次（冒烟断言用）。</summary>
        public int StatusSpawns { get; private set; }
        /// <summary>当前开着的状态循环条数（冒烟断言用）。</summary>
        public int StatusLoops => _statusSlots.Count;
        /// <summary>技能开着时的攻击次数（这些攻击按技能切到的模式取行；冒烟断言用）。</summary>
        public int SkillModeAttacks { get; private set; }
        /// <summary>开战后敌人出现时画过几次红环（冒烟断言用）。</summary>
        public int SpawnRings { get; private set; }
        /// <summary>有官方特效接手的攻击里，被压掉的 FxSim 程序化攻击次数（冒烟断言用）。</summary>
        public int ProceduralSuppressed { get; private set; }
        /// <summary>登记过的 stick / FollowDirection / PauseEffectIf 跟随条数（冒烟断言用）。</summary>
        public int StickTracks { get; private set; }
        public int DirFollowTracks => _dirTracks + (_ofx != null ? _ofx.DirectionSpawns : 0);
        public int PauseTracks => _pauseTracks + (_ofx != null ? _ofx.PauseSpawns : 0);
        /// <summary>画过的连锁闪电线条数 / 绳索条数（冒烟断言用）。</summary>
        public int ChainLines => (_ofx != null ? _ofx.Lines : 0) + _probeLines;
        /// <summary>串起来的子特效 / OnFinish 行开播过几次（冒烟断言用；只有受控探针走这条）。</summary>
        public int ChainedSpawns { get; private set; }
        /// <summary>这一场飞过 / 到达过的官方弹道数（冒烟断言用）。</summary>
        public int ProjectileShots => Wiring != null ? Wiring.Shots : 0;
        public int ProjectileHits => Wiring != null ? Wiring.Arrivals : 0;
        /// <summary>最近一次解析到的模式名（冒烟断言用）。</summary>
        public string LastModeName { get; private set; }
        /// <summary>最近一次「技能开着」时解析到的模式名（冒烟断言用）。</summary>
        public string LastSkillModeName { get; private set; }
        /// <summary>插件特效接手的攻击 / 命中 / 技能 / 套件 fx 次数（冒烟断言用）。</summary>
        public int PluginAttacks { get; private set; }
        public int PluginHits { get; private set; }
        public int PluginSkills { get; private set; }
        public int PluginFxs { get; private set; }
        /// <summary>程序化技能起手（rings.js `skill` 开）/ 结束（关光环）各走了几次（冒烟断言用）。</summary>
        public int SkillBursts { get; private set; }
        public int SkillEnds { get; private set; }

        /// <summary>移植后的表现系统（粒子的真实数据都在里面）。</summary>
        public FxSim Sim { get; private set; }
        /// <summary>装置碎裂（crateBreak）放过几次（冒烟断言用）。</summary>
        public int CrateBreaks { get; private set; }
        /// <summary>部署走了程序化那层（没有官方出生特效）的次数（冒烟断言用）。</summary>
        public int DeployFx { get; private set; }
        /// <summary>通用死亡粒子放过几次（冒烟断言用）。</summary>
        public int DeathFx { get; private set; }
        /// <summary>羁绊层数 / 赏金金币的屏幕弹出各放过几次（冒烟断言用）。</summary>
        public int LayerPops { get; private set; }
        public int BountyPops { get; private set; }
        /// <summary>0.8 秒内同一羁绊的层数加在一起只弹一次（JS `layerPops`）。</summary>
        readonly Dictionary<string, (double t, int n)> _layerPops = new Dictionary<string, (double, int)>(StringComparer.Ordinal);
        /// <summary>最近一次画面里带图标的弹出数（冒烟断言用）。</summary>
        public int PopIcons => _view != null ? _view.PopIcons : 0;
        /// <summary>弹出图标光晕的边长 px（JS `tex.glow` × 0.9 × 容器缩放；冒烟断言用）。</summary>
        public double PopGlowPx => _view != null ? _view.PopGlowPx : 0;
        /// <summary>最近一个弹出标签的颜色（冒烟断言用）。</summary>
        public UnityEngine.Color PopLabelTint => _view != null ? _view.PopLabelTint : UnityEngine.Color.white;

        /// <summary>`ui/assetUrls.js` bondIconUrl：`assets.bonds[bondId]`（`/assets/bond/&lt;id&gt;.png`）。</summary>
        string BondIconUrl(string bondId)
        {
            if (host == null || string.IsNullOrEmpty(bondId)) return null;
            var tables = host.Tables;
            if (tables == null || !tables.TryGetValue("assets", out var raw)
                || !(raw is Dictionary<string, object> assets)
                || !assets.TryGetValue("bonds", out var bv) || !(bv is Dictionary<string, object> bonds))
                return null;
            return bonds.TryGetValue(bondId, out var url) ? url as string : null;
        }
        /// <summary>被自身特效消耗掉的单位（fx 的 `consumed: true`）：死亡时不再放通用死亡粒子。</summary>
        readonly HashSet<int> _consumed = new HashSet<int>();

        /// <summary>装置碎裂（fx/arrivals.js `crateBreak`）：碎屑 + 烟；坐标是棋盘坐标。</summary>
        public void CrateBreak(double x, double y, double z = 0, double? tint = null)
        {
            if (Sim == null) return;
            CrateBreaks++;
            Sim.CrateBreak(x, y, z, tint);
        }
        /// <summary>官方特效的接线器（wiring.js 的移植；冒烟断言用）。</summary>
        public VfxWiringRunner Wiring { get; private set; }
        /// <summary>作者插件特效的宿主（`assets.manifest.fx`；本工程取数据表的 pluginFx）。</summary>
        public PortPluginFx Plugin { get; private set; }
        /// <summary>这一帧实际画出的精灵数（渲染冒烟断言用）。</summary>
        public int LiveSprites => _view != null ? _view.LiveSprites : 0;
        /// <summary>这一帧画出的伤害数字（字体网格）数（冒烟断言用）。</summary>
        public int LiveTexts => _view != null ? _view.LiveTexts : 0;
        /// <summary>这一帧光束 mesh 的顶点数（冒烟断言用）。</summary>
        public int BeamVerts => _view != null ? _view.BeamVerts : 0;

        FxSimCtx _ctx;
        PortFxView _view;
        /// <summary>官方特效索引（事件 → prefab 键）。</summary>
        PortFxIndex _index;
        /// <summary>官方特效系统的适配层（时刻 / 定时器 / spawn）。</summary>
        PortWiringOfx _ofx;
        /// <summary>每个单位一份、跨帧复用的 FxSim 视图（JS 的 views.get(id)）。</summary>
        readonly Dictionary<int, FxView> _views = new Dictionary<int, FxView>();
        /// <summary>交给 wiring 的视图字典（板坐标 + 快照字段，跨帧复用）。</summary>
        readonly Dictionary<int, Dictionary<string, object>> _viewDicts
            = new Dictionary<int, Dictionary<string, object>>();
        readonly List<Dictionary<string, object>> _viewList = new List<Dictionary<string, object>>();
        /// <summary>近战 pending：目标 id → (攻击者 id, 时间)。dmg 事件在 0.35s 内到达就当作这次近战。</summary>
        readonly Dictionary<int, (int src, double t)> _melee = new Dictionary<int, (int src, double t)>();
        /// <summary>`${unitId}|${status}` 状态循环槽（冒烟断言用）。</summary>
        readonly HashSet<string> _statusSlots = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>已经播过部署特效（birth）的单位：事件与「第一次看到上场」两条路只播一次。</summary>
        readonly HashSet<int> _deployedSeen = new HashSet<int>();

        // ---- 受控探针（冒烟用：SpawnTracked / SpawnLine 各验一条每帧规则） --------------------------------------
        sealed class ProbeTrack
        {
            public FxHandle handle;
            public int owner;
            public string unitKey;
            public int mount = -1;
            public bool rotFollow, hold, stick, dirFollow;
            public int spawn = 2;
            public FxEffectDef def;
            public FxPause pause;
            public float ox, oy, oz;
        }

        readonly List<ProbeTrack> _tracks = new List<ProbeTrack>();
        readonly List<(FxHandle parent, FxHandle child, bool loop)> _fxChildren
            = new List<(FxHandle, FxHandle, bool)>();
        readonly List<(FxHandle parent, FxEffect fx, int owner, bool stick)> _fxFinish
            = new List<(FxHandle, FxEffect, int, bool)>();
        readonly List<(FxHandle handle, int a, int b, double until)> _lines
            = new List<(FxHandle, int, int, double)>();
        int _probeSpawns, _probeLines, _dirTracks, _pauseTracks;

        void Awake()
        {
            if (host == null) host = GetComponent<PortBattleHost>();
        }

        /// <summary>把这一帧的事件转给官方特效接线器 / FxSim（调用方负责先推进模拟）。</summary>
        public void Consume()
        {
            if (host == null || host.Battle == null) return;
            Ensure();
            if (Sim == null) return;
            SyncContext();
            SyncViews();
            UpdateChildren();
            UpdateLines();
            UpdateTracks();
            var events = host.Battle.DrainEvents();
            double now = host.Battle.time;
            foreach (var raw in events)
            {
                if (!(raw is List<object> e) || e.Count < 2) continue;
                string kind = Convert.ToString(e[0]);
                switch (kind)
                {
                    case "atk":
                    {
                        int sid = (int)Convert.ToDouble(e[1]);
                        int? tid = e[2] is double td ? (int)td : (int?)null;
                        string sk = e.Count > 3 ? e[3] as string : null;
                        var attacker = host.UnitById(sid);
                        var tgtUnit = tid.HasValue ? host.UnitById(tid.Value) : null;
                        var srcView = ViewDictOf(sid);
                        var tgtView = tid.HasValue ? ViewDictOf(tid.Value) : null;
                        // 连锁的一跳（JS `wiring.chain`）：不算一次攻击，只画两点之间的闪电线 + 命中行
                        if (sk == "chain" || sk == "chainHeal")
                        {
                            bool drewChain = Wiring != null && srcView != null && tgtView != null
                                && Wiring.Chain(srcView, tgtView, sk, now);
                            if (!drewChain) Sim.Attack(ViewOf(sid), tid.HasValue ? ViewOf(tid.Value) : null, sk);
                            break;
                        }
                        AttackCount++;
                        // 装置开火：炮台转向目标、炮口闪一下（units.js `DeviceView.onAttack`）
                        if (attacker != null && attacker.kind == "device") host.DeviceAttack(sid, tid);
                        // 技能 / 形态决定的当前模式（只在没有官方接线器时用于取行；这里留作统计）
                        bool skillMode = SkillOn(attacker);
                        ModeFor(attacker, skillMode);
                        if (skillMode) SkillModeAttacks++;
                        // 官方接线器 / 插件画了这次攻击（含命中行 / 弹道）就不再走程序化弹道
                        bool custom = Wiring != null && srcView != null
                            && Plugin != null && Plugin.Attack(srcView, tgtView, sk);
                        bool drew = custom || (Wiring != null && srcView != null
                            && Wiring.Attack(srcView, tgtView, sk, now));
                        if (custom) PluginAttacks++;
                        if (drew) ProceduralSuppressed++;
                        else Sim.Attack(ViewOf(sid), tid.HasValue ? ViewOf(tid.Value) : null, sk);
                        host.PlayUnitSfx(attacker, "attack");
                        // 流形的攻击形态（units.js `onAttack` 的 `_attackForm`）：漏掉的复制按 kind 反推，阻挡切 combat
                        host.AttackForm(sid, sk);
                        host.PlayUnitAttack(attacker, tgtUnit);
                        if ((sk == null || sk == "none") && tid.HasValue) _melee[tid.Value] = (sid, now);
                        break;
                    }
                    case "spawn":
                    {
                        int id = SpawnIdOf(e);
                        var u = id > 0 ? host.UnitById(id) : null;
                        if (u == null) break;
                        // 开战后敌人出现：地面红环（JS render/app.js 的 spawn 分支）
                        if (u.side == "enemy" && now > 0.2)
                        {
                            double sx = u.x, sy = u.y;
                            if (host.TrySample(u.id, out var ss)) { sx = ss.x; sy = ss.y; }
                            Sim.Rings.Ring(sx, sy, HeightAt((int)Math.Round(sy), (int)Math.Round(sx)),
                                0.1, 0.7, 0xff5a4a, 0.4);
                            SpawnRings++;
                        }
                        // 敌方 / 召唤物的出生天赋（TalentFx.deployed，每条命一次）
                        var sv = ViewDictOf(id);
                        if (sv != null && Wiring != null && Wiring.Spawned(sv)) TalentDeploySpawns++;
                        break;
                    }
                    case "deploy":
                    {
                        int id = e[1] is double dv ? (int)dv : SpawnIdOf(e);
                        var u = host.UnitById(id);
                        if (u == null || u.kind == "device") break;
                        // units.js `onDeploy`：每次上场都重新开始出场淡入（`fadeIn = 0`），出生特效另按每次命算
                        host.ResetUnitFade(id);
                        if (!_deployedSeen.Add(id)) break;
                        var v = ViewDictOf(id);
                        if (v != null && Wiring != null && Wiring.Deploy(v)) BirthSpawns++;
                        // 没有官方出生特效时退回程序化部署（arrivals.js `deploy`：光柱 + 环 + 小点）
                        else if (v != null && Sim != null) { Sim.Deploy(ViewOf(id)); DeployFx++; }
                        break;
                    }
                    case "die":
                    {
                        int id = (int)Convert.ToDouble(e[1]);
                        string reason = e.Count > 2 ? e[2] as string : null;
                        var u = host.UnitById(id);
                        var v = ViewDictOf(id);
                        if (v != null)
                        {
                            // 单位可能已经移出场列表：视图里记得的最后一个状态补成已死亡
                            v["alive"] = false;
                            v["destroyed"] = true;
                        }
                        host.PlayBattleSfx(u != null && u.side == "enemy" ? "enemyDie" : "charDie");
                        // `showsDeathFx`（render/app/info.js）：装置 / 被自身特效消耗掉的召唤物 / 强退的干员
                        // 不算击倒，只释放官方特效；其余在官方没有死亡特效时退回程序化死亡粒子（判定走已移植的 Sim）
                        bool used = _consumed.Remove(id);
                        bool showsDeath = RenderInfo.ShowsDeathFx(
                            u == null ? null : new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = u.kind },
                            used, reason);
                        if (v != null)
                        {
                            if (Wiring != null && !showsDeath) Wiring.Release(v);
                            else if (Wiring == null || !Wiring.Death(v))
                            {
                                if (Sim != null) { Sim.Death(ViewOf(id)); DeathFx++; }
                            }
                        }
                        break;
                    }
                    case "leak":
                    {
                        int id = (int)Convert.ToDouble(e[1]);
                        var u = host.UnitById(id);
                        var v = ViewDictOf(id);
                        if (v != null)
                        {
                            v["alive"] = false;
                            v["destroyed"] = true;
                            if (Wiring != null) Wiring.Release(v);
                        }
                        // JS：leakFlash(v.x, v.y) → 最近的 'E' 目标格闪一下（终点盒的 uFlash）
                        if (u != null) host.BoardLeakFlash(u.x, u.y);
                        // `fx.leak()`（zones.js）：屏幕红色脉动 0.9 秒
                        if (Sim != null) Sim.Leak();
                        break;
                    }
                    case "status":
                    {
                        int id = (int)Convert.ToDouble(e[1]);
                        string name = e[2] as string;
                        bool on = e.Count > 3 && Convert.ToDouble(e[3]) != 0;
                        SetStatus(id, name, on);
                        break;
                    }
                    case "skill":
                    {
                        int id = (int)Convert.ToDouble(e[1]);
                        bool on = Convert.ToDouble(e[2]) != 0;
                        var v = ViewDictOf(id);
                        var simView = ViewOf(id);
                        // 插件特效先接手（JS `pluginFx.skill` 优先于官方接线）
                        bool custom = Plugin != null && Plugin.Skill(v, on);
                        if (custom) PluginSkills++;
                        // 官方技能特效（skillfx.js 的 start / range / loop）：它画了就不放程序化那层；
                        // 结束（on = false）一律走程序化那层去关常驻光环（render/app.js 的 `|| !e[2]`）
                        bool handled = v != null && Wiring != null && Wiring.Skill(v, on);
                        if (((!handled && !custom) || !on) && simView != null && Sim != null)
                        {
                            var u = host.UnitById(id);
                            bool ammoSkill = u != null && u.side != "enemy" && u.skill != null && u.skill.kind == "ammo";
                            Sim.Skill(simView, on, ammoSkill);
                            if (on) SkillBursts++; else SkillEnds++;
                        }
                        break;
                    }
                    case "cast":
                    {
                        int id = (int)Convert.ToDouble(e[1]);
                        double slot = e.Count > 2 ? Convert.ToDouble(e[2]) : 0;
                        double dur = e.Count > 3 ? Convert.ToDouble(e[3]) : 0;
                        var v = ViewDictOf(id);
                        // `units.js setSkillSlot`：多技能 Boss 换到该槽的 `anims.skills[index]`（模型 + 官方特效共用）
                        if (v != null) host.SetSkillSlot(id, (int)slot);
                        if (v != null && Wiring != null) Wiring.EnemyCast(v, slot, dur);
                        break;
                    }
                    case "fx":
                    {
                        if (!(e[2] is double fx) || !(e[3] is double fy)) continue;
                        string fk = Convert.ToString(e[1]);
                        var extra = e.Count > 4 ? e[4] as Dictionary<string, object> : null;
                        // fx 的 `consumed`：这个单位被自己的特效消耗掉（render/app.js 的 consumedIds）
                        if (extra != null && Json.Truthy(KitShared.Get(extra, "consumed"))
                            && KitShared.Get(extra, "id") is double cid)
                        {
                            _consumed.Add((int)cid);
                            if (_consumed.Count > 200) _consumed.Clear();
                        }
                        var spec = FxKinds.FxSpec(fk, extra);
                        // 流形（§36.31）的复制：`copy` 带 {id, src}，复制体按原干员的站位切 Melee / Range
                        // （units.js `copyFrom` → manifold.js；`manifoldCopy` 只是视觉 kind，不切形态）
                        if (fk == "copy" && extra != null && KitShared.Get(extra, "id") is double copyId
                            && KitShared.Get(extra, "src") is double copySrc)
                            host.CopyForm((int)copyId, (int)copySrc);
                        // 推拉（battle/displacement.js）：视图从原格滑到目标格（units.js `slideTo`）
                        if (fk == "displace" && extra != null && KitShared.Get(extra, "id") is double did)
                            host.SlideTo((int)did, fx, fy, KitShared.Num(KitShared.Get(extra, "dur"), 0),
                                Json.Truthy(KitShared.Get(extra, "keepFacing")), host.Battle != null ? host.Battle.time : 0);
                        // 敌人的形态：先切模型剪辑组（units.js `setForm`），再走官方接线（wiring.form）；'none' 也要切
                        if (extra != null && extra.ContainsKey("form") && KitShared.Get(extra, "id") is double formId)
                        {
                            double late = KitShared.Num(KitShared.Get(extra, "late"), 0);
                            var fxx = extra;
                            if (late > 0)
                            {
                                fxx = new Dictionary<string, object>(extra, StringComparer.Ordinal);
                                double dur0 = KitShared.Num(KitShared.Get(extra, "dur"), 0);
                                if (dur0 > 0) fxx["dur"] = Math.Max(0, dur0 - late);
                            }
                            host.ApplyForm((int)formId, extra["form"] as string, fxx);
                        }
                        if (spec.TryGetValue("a", out var av) && av as string == "none") continue;
                        FxCount++;
                        // 敌人的形态切换（`form`）先接线：它决定之后的模式与天赋行
                        string form = Interp.FxForm(e);
                        if (form != null && extra != null && extra.TryGetValue("id", out var fid) && fid is double fidv)
                        {
                            var fv = ViewDictOf((int)fidv);
                            if (fv != null && Wiring != null) Wiring.Form(fv, form, extra);
                        }
                        bool custom = Plugin != null && Plugin.SimFx(fk, fx, fy, extra);
                        if (custom) PluginFxs++;
                        bool official = custom || (Wiring != null && Wiring.SimFx(fk, fx, fy, extra));
                        if (!official)
                        {
                            Sim.SimFx(fk, fx, fy, extra);
                        }
                        break;
                    }
                    case "dmg":
                    {
                        int id = (int)Convert.ToDouble(e[1]);
                        double amt = Convert.ToDouble(e[2]);
                        string type = e.Count > 3 ? e[3] as string : null;
                        string mark = e.Count > 4 ? e[4] as string : null;
                        FxView srcSim = null;
                        var v = ViewDictOf(id);
                        Dictionary<string, object> srcView = null;
                        if (_melee.TryGetValue(id, out var m))
                        {
                            if (now - m.t < 0.35) { srcSim = ViewOf(m.src); srcView = ViewDictOf(m.src); }
                            _melee.Remove(id);
                        }
                        DmgCount++;
                        bool customHit = Plugin != null && Plugin.Hit(srcView, v);
                        bool official = customHit || (Wiring != null && v != null && Wiring.Damage(v, type, srcView, now));
                        if (customHit) PluginHits++;
                        Sim.Damage(ViewOf(id), amt, type, srcSim, mark, !official);
                        Spawned++;
                        var target = host.UnitById(id);
                        if (target != null)
                        {
                            // 受击闪光（numbers.js `view.onHit()`）：模型 tint 闪一下红
                            host.FlashUnit(id);
                            // 装置受击：抖一下（units.js `DeviceView.onHit`）
                            if (target.kind == "device") host.DeviceHit(id);
                            if (target.side == "enemy") host.PlayBattleSfx("enemyHit");
                            else host.PlayUnitSfx(target, "hit");
                        }
                        break;
                    }
                    case "heal":
                    {
                        int id = (int)Convert.ToDouble(e[1]);
                        double amt = Convert.ToDouble(e[2]);
                        HealCount++;
                        var v = ViewDictOf(id);
                        bool official = Wiring != null && v != null && Wiring.Heal(v, now);
                        Sim.Heal(ViewOf(id), amt, !official);
                        Spawned++;
                        host.PlayBattleSfx("heal");
                        break;
                    }
                    case "layer":
                    {
                        // 羁绊层数：0.8 秒内同一个羁绊攒在一起只弹一次（JS `layerPops`）
                        string bondId = e.Count > 2 ? e[2] as string : null;
                        double add = e.Count > 3 ? Convert.ToDouble(e[3]) : 0;
                        if (string.IsNullOrEmpty(bondId) || !(add > 0)) break;
                        if (_layerPops.TryGetValue(bondId, out var cur) && now - cur.t < 0.8)
                        {
                            _layerPops[bondId] = (cur.t, cur.n + (int)add);
                            break;
                        }
                        _layerPops[bondId] = (now, (int)add);
                        var (sw, sh) = Sim.Ctx.ScreenSize();
                        // JS：`fx.pop(bondIcon(bondId), "+n", 0xffffff, …)`——图标来自 `assets.bonds[bondId]`
                        Sim.Pops.Pop("+" + (int)add, 0xffffff, _layerPops.Count, sw, sh, null, BondIconUrl(bondId));
                        LayerPops++;
                        break;
                    }
                    case "bounty":
                    {
                        double n = e.Count > 2 ? Convert.ToDouble(e[2]) : 0;
                        if (!(n > 0)) break;
                        var (sw, sh) = Sim.Ctx.ScreenSize();
                        // JS：`fx.pop(fx.tex.coin, "+n", COLORS.gold, 3)`
                        Sim.Pops.Pop("+" + (int)n, 0xffc600, 3, sw, sh, null, "fx:coin");
                        BountyPops++;
                        break;
                    }
                }
            }
            // 每帧一次：技能 / 天赋 / 浮游单元的循环与视图同步（JS `wiring.sync` → `wiring.tick`）
            if (Wiring != null)
            {
                Wiring.Sync(_viewList);
                Wiring.Tick();
            }
            // 插件特效的循环（技能持姿）也跟着视图走（JS `pluginFx.sync(views.values())`）
            Plugin?.Sync(_viewList);
        }

        /// <summary>推进 FxSim 并把这一帧的表现画出来（调用方负责先 Consume）。</summary>
        public void Advance(float dt)
        {
            if (Sim == null)
            {
                Ensure();
                if (Sim == null) return;
            }
            SyncContext();
            SyncViews();
            Sim.Update(dt);
            // 插件特效与官方特效同一个战斗时钟（JS 传的是游戏秒）
            Plugin?.Update(dt * Math.Max(0.3, host != null ? (double)host.speed : 1));
            if (_view != null) _view.Render(Sim);
        }

        /// <summary>重开时丢掉所有表现状态。</summary>
        public void Clear()
        {
            Sim?.Clear();   // system.js 的 clear：保留池，只清空记录
            _views.Clear();
            _viewDicts.Clear();
            _viewList.Clear();
            _melee.Clear();
            _statusSlots.Clear();
            _statusKeys.Clear();
            _consumed.Clear();
            _layerPops.Clear();
            _deployedSeen.Clear();
            _tracks.Clear();
            _fxChildren.Clear();
            _fxFinish.Clear();
            _lines.Clear();
            _probeSpawns = 0;
            _probeLines = 0;
            _dirTracks = 0;
            _pauseTracks = 0;
            PluginAttacks = 0;
            PluginHits = 0;
            PluginSkills = 0;
            PluginFxs = 0;
            SkillBursts = 0;
            SkillEnds = 0;
            Wiring?.Clear();
            Plugin?.Clear();
            _ofx?.Clear();
            if (_view != null) _view.Clear();
        }

        public int LiveCount => Sim != null ? Sim.Particles.Parts.Count : 0;

        /// <summary>最近一次绘制里全屏色脉冲是否走加色材质（`fx/system.js` 的 `tintSprite` 是 ADD；冒烟断言用）。</summary>
        public bool TintOverlayAdditive => _view != null && _view.TintOverlayAdditive;

        /// <summary>红色暗角贴图在归一化坐标（−1…1）处的 alpha（冒烟断言用）。</summary>
        public float VigAlphaAt(double x, double y) => _view != null ? _view.VigAlphaAt(x, y) : -1f;

        /// <summary>最近一次地块闪烁描边的线宽（屏幕 px；冒烟断言用）。</summary>
        public double TileFlashLineWidth => _view != null ? _view.TileFlashLineWidth : 0;

        /// <summary>最近一次地块闪烁描边的顶点数（冒烟断言用）。</summary>
        public int TileFlashBorderVerts => _view != null ? _view.TileFlashBorderVerts : 0;

        /// <summary>某格的地面高度（wiring 的 `heightAt`）。</summary>
        public double Height(int r, int c) => HeightAt(r, c);

        /// <summary>交给 wiring 的单位视图（没有这个单位返回 null）。</summary>
        public Dictionary<string, object> ViewDictOf(int id)
            => _viewDicts.TryGetValue(id, out var v) ? v : null;

        // ---- 内部 --------------------------------------------------------------------------------------------

        /// <summary>画质（设置 `quality`；`FxSimCtx.Quality`：low 粒子 / 火花减半）。</summary>
        public string quality = "high";
        /// <summary>设置「显示伤害数字」（`numbers.js` 的 `settings.damageNumbers`，默认开）。</summary>
        public bool damageNumbers = true;
        /// <summary>设置「官方伤害数字」（`settings.officialDamageNumbers`，默认关；开着时只画官方式红字）。</summary>
        public bool officialDamageNumbers;
        /// <summary>生效中的画质（冒烟断言用；ctx 还没建时就是待应用的值）。</summary>
        public string QualityNow => _ctx != null ? _ctx.Quality : quality;

        public void SetQuality(string q)
        {
            quality = string.IsNullOrEmpty(q) ? "high" : q;
            if (_ctx != null) _ctx.Quality = quality;
        }

        public void SetDamageNumbers(bool on)
        {
            damageNumbers = on;
            if (_ctx != null) _ctx.DamageNumbers = on;
        }

        public void SetOfficialDamageNumbers(bool on)
        {
            officialDamageNumbers = on;
            if (_ctx != null) _ctx.OfficialDamageNumbers = on;
        }

        void Ensure()
        {
            if (Sim == null)
            {
                if (host == null || host.Proj == null) return;
                _ctx = new FxSimCtx
                {
                    Cam = host.Proj,
                    ViewOf = ViewOf,
                    HeightAt = HeightAt,
                    Quality = quality,
                    Load = 0,
                    TimeScale = Math.Max(0.3, (double)host.speed),
                    DamageNumbers = damageNumbers,
                    OfficialDamageNumbers = officialDamageNumbers,
                    Rng = () => UnityEngine.Random.value,
                    ScreenSize = () => (host.ViewWidth, host.ViewHeight),
                    SubProfOf = v =>
                    {
                        var u = host.UnitById(v.id);
                        return u != null && u.profile != null ? u.profile.sub : null;
                    },
                };
                Sim = new FxSim(_ctx);
                _index = host.FxIndex;
                _view = GetComponent<PortFxView>();
                if (_view == null) _view = gameObject.AddComponent<PortFxView>();
                _view.host = host;
            }
            if (Wiring == null && host != null && host.OfficialFx != null)
            {
                host.OfficialFx.EnsureReady();
                _ofx = new PortWiringOfx(host, host.OfficialFx, this);
                Wiring = new VfxWiringRunner(_ofx, new WiringOpts
                {
                    UnitKey = info =>
                    {
                        var u = host.UnitById(InfoId(info));
                        if (u == null) return null;
                        return new List<object> { host.FxUnitKey(u), u.defId };
                    },
                    Record = info => host.UnitRecord(host.UnitById(InfoId(info))),
                    View = id => ViewDictOf(IdOf(id)),
                    Skin = info =>
                    {
                        var u = host.UnitById(InfoId(info));
                        return u != null ? host.FxUnitKey(u) : null;
                    },
                    Speed = kind => FxSpeeds.ProjSpeed(kind),
                });
            }
            // 作者插件特效：翻页精灵 + 官方 prefab 两条路（`assets.manifest.fx`；本工程取数据表的 pluginFx）
            if (Plugin == null && host != null && host.OfficialFx != null)
            {
                Dictionary<string, object> manifestFx = null;
                if (host.Tables != null && host.Tables.TryGetValue("pluginFx", out var pf)) manifestFx = pf as Dictionary<string, object>;
                Plugin = new PortPluginFx(host, host.OfficialFx, this, manifestFx);
            }
        }

        static int InfoId(Dictionary<string, object> info)
        {
            if (info == null || !info.TryGetValue("id", out var v)) return 0;
            return (int)KitShared.Num(v, 0);
        }

        /// <summary>`spawn` 事件的单位 id（载荷是快照 info 或裸 id）。</summary>
        static int SpawnIdOf(List<object> e)
        {
            if (e.Count < 2 || e[1] == null) return 0;
            if (e[1] is Dictionary<string, object> info) return InfoId(info);
            try { return (int)Convert.ToDouble(e[1]); } catch { return 0; }
        }

        static int IdOf(object id)
        {
            if (id is double d) return (int)d;
            if (id is int i) return i;
            return (int)KitShared.Num(id, 0);
        }

        /// <summary>相机 / 倍速每帧同步（SetViewport 会换 ProjCamera 实例）。</summary>
        void SyncContext()
        {
            if (_ctx == null) return;
            _ctx.Cam = host.Proj;
            _ctx.TimeScale = Math.Max(0.3, (double)host.speed);
        }

        /// <summary>把战斗单位刷进跨帧复用的 FxView（FxSim 用）与 wiring 的视图字典。</summary>
        void SyncViews()
        {
            _viewList.Clear();
            foreach (var u in host.Battle.units)
            {
                if (!_views.TryGetValue(u.id, out var v))
                {
                    v = new FxView { id = u.id };
                    _views[u.id] = v;
                }
                double x = u.x, y = u.y;
                if (host.TrySample(u.id, out var s))
                {
                    x = s.x;
                    y = s.y;
                }
                double h = HeightAt((int)Math.Round(y), (int)Math.Round(x));
                v.x = x;
                v.y = y;
                v.z = h;
                // 飞行单位的悬浮高度（units.js 的 `hover`：特效的挂点 / 技能光环都按 z + hover 算）
                v.hover = host.UnitHover(u.id);
                v.headTiles = null;
                v.maxHp = u.maxHp;
                v.alive = u.alive;
                v.destroyed = !u.alive;
                v.flags = Snapshot.FlagsOf(u);
                v.isEnemy = u.side == "enemy";
                v.facing = u.facing;

                BuildViewDict(u, x, y, h);

                bool live = u.alive && u.deployed;
                // 干员第一次上场：generic.birth（敌人不走 deploy）；事件丢了也能在这里补上
                if (live && u.side != "enemy" && u.kind != "device" && _deployedSeen.Add(u.id))
                {
                    var dv2 = ViewDictOf(u.id);
                    if (dv2 != null && Wiring != null && Wiring.Deploy(dv2)) BirthSpawns++;
                    else if (dv2 != null && Sim != null) { Sim.Deploy(ViewOf(u.id)); DeployFx++; }
                }
                if (!live) _deployedSeen.Remove(u.id);
                if (!u.alive) _statusSlots.RemoveWhere(k => k.StartsWith(u.id + "|", StringComparison.Ordinal));
            }
        }

        /// <summary>wiring 的视图：id / info / 板坐标 / 快照字段（技能与天赋读它）。</summary>
        void BuildViewDict(Unit u, double x, double y, double h)
        {
            if (!_viewDicts.TryGetValue(u.id, out var v))
            {
                v = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["_wantsBack"] = (Func<bool>)(() => u.dir == "UP"),
                    ["entryBack"] = true,
                };
                _viewDicts[u.id] = v;
            }
            v["id"] = (double)u.id;
            v["info"] = InfoOf(u);
            v["x"] = x;
            v["y"] = y;
            v["z"] = h;
            v["hover"] = host.UnitHover(u.id);
            // 朝向要按画出来的符号（units.js 的 `visFacing`：敌人看速度、领袖固定朝右），不能用部署朝向
            v["visFacing"] = host.UnitFacingView(u.id) < 0 ? -1.0 : 1.0;
            v["dir"] = u.dir;
            v["alive"] = u.alive;
            v["destroyed"] = !u.alive;
            v["down"] = host.UnitDown(u.id);
            v["isEnemy"] = u.side == "enemy";
            v["maxHp"] = u.maxHp;
            v["sp"] = u.sp;
            v["spMax"] = u.spMax;
            // 快照里的动作 / 标志位（units.js sync 的 `this.anim = s.anim | 0` / `this.flags = s.flags | 0`）：
            // skillfx 的敌人技能窗口按 `v.anim === ANIM.SKILL` 开，直接读 `u.anim`（恒 0）会永远开不出来
            var s = host.TrySample(u.id, out var smp) ? smp : null;
            v["flags"] = (double)(s != null ? s.flags : Snapshot.FlagsOf(u));
            v["anim"] = (double)(s != null ? s.anim : Snapshot.AnimOf(u, host.Battle.time));
            v["statuses"] = StatusesOf(u);
            v["boneView"] = host.BoneView(u.id);
            if (s != null)
            {
                v["energy"] = s.energy;
                v["charges"] = s.charges;
                v["wolves"] = s.wolves;
                // 命中抵消的护盾层数（`b.snap layers`；talentfx 的 `_layerLoops` 按它切层堆叠）
                v["layers"] = s.layers;
            }
            else
            {
                v["energy"] = null;
                v["charges"] = null;
                v["wolves"] = null;
                v["layers"] = 0.0;
            }
            _viewList.Add(v);
        }

        Dictionary<string, object> InfoOf(Unit u)
        {
            // 与 `b.snap` / spawn 的 unitInfo 同一份（ownerId / form / dir / facing / golden / tier / boss /
            // diy / tokenSkill …）：skillfx / talentfx / diy 的攻击行都按这些字段选记录
            var info = Snapshot.UnitInfo(u);
            info["spine"] = host.FxUnitKey(u);   // 特效索引用的键（与原来的 InfoOf 一致）
            int n = SkillIndexOf(u);
            if (n > 0) info["skillIndex"] = (double)(n - 1);   // 实际装备的技能（可能盖过 def 的 index）
            return info;
        }

        static List<object> StatusesOf(Unit u)
        {
            var outp = new List<object>();
            if (u == null || u.buffs == null) return outp;
            foreach (var b in u.buffs)
                if (b != null)
                {
                    string n = b.status ?? b.key;
                    if (!string.IsNullOrEmpty(n) && !outp.Contains(n)) outp.Add(n);
                }
            return outp;
        }

        /// <summary>
        /// b.ev 'status' 的 on / off（JS `FxWiring.status`）：开时按 `generic.status[name]` 播一条循环、跟着单位的挂点；
        /// 关时停掉。技能里同名的循环由 SkillFx 交接。
        /// </summary>
        void SetStatus(int id, string name, bool on)
        {
            if (string.IsNullOrEmpty(name)) return;
            TrackStatusKey(id, name, on);   // HUD 状态图标行用它（units.js 的 `this.statuses`，与特效无关）
            string slot = id + "|" + name;
            var v = ViewDictOf(id);
            bool drew = v != null && Wiring != null && Wiring.Status(v, name, on);
            if (on)
            {
                if (!drew) return;
                if (_statusSlots.Add(slot)) StatusSpawns++;
            }
            else
            {
                _statusSlots.Remove(slot);
            }
        }

        /// <summary>单位 id → 当前的状态键（按加入顺序；`units.js` 的 `this.statuses` 是插入有序的 Set）。</summary>
        readonly Dictionary<int, List<string>> _statusKeys = new Dictionary<int, List<string>>();

        /// <summary>某个单位当前的状态键（没有返回 null；HUD 状态图标行 + 冒烟断言用）。</summary>
        public List<string> StatusKeysOf(int id) => _statusKeys.TryGetValue(id, out var list) ? list : null;

        /// <summary>清掉某个单位的状态键（单位死亡 / 重开这一场时用）。</summary>
        public void ResetStatusKeys(int id) => _statusKeys.Remove(id);

        void TrackStatusKey(int id, string name, bool on)
        {
            if (on)
            {
                if (!_statusKeys.TryGetValue(id, out var list))
                {
                    list = new List<string>();
                    _statusKeys[id] = list;
                }
                if (!list.Contains(name)) list.Add(name);
            }
            else if (_statusKeys.TryGetValue(id, out var had))
            {
                had.Remove(name);
                if (had.Count == 0) _statusKeys.Remove(id);
            }
        }

        /// <summary>在单位脚下播一个官方 prefab（受控探针：冒烟用它验跟随 / 朝向 / 暂停 / 串接）。</summary>
        public FxHandle SpawnTracked(string key, Unit u, bool stick = false)
        {
            if (string.IsNullOrEmpty(key) || u == null || host.OfficialFx == null) return null;
            double x = u.x, y = u.y;
            if (host.TrySample(u.id, out var s))
            {
                x = s.x;
                y = s.y;
            }
            double h = HeightAt((int)Math.Round(y), (int)Math.Round(x));
            // 单位的板坐标 → 客户端战斗帧（官方特效这条链全程用客户端帧）
            var handle = host.OfficialFx.Spawn(key, x - 10, y - 9, -h);
            if (handle == null) return null;
            _probeSpawns++;
            TrackProbe(handle, u, key, false, stick);
            StartChained(handle, key, u, stick);
            return handle;
        }

        /// <summary>
        /// prefab 自带的串接（JS `system.js` 的 `_start`）：`OnPlayEmitter` 的子键就地开播并共用同一个跟随；
        /// 父特效结束后停掉循环子特效，并在终点播 `OnFinishEmitter` 的行（探针路径的计数）。
        /// </summary>
        void StartChained(FxHandle parent, string key, Unit owner, bool stick)
        {
            if (host.OfficialFx == null || parent == null || owner == null) return;
            var def = host.OfficialFx.Def(key);
            if (def == null) return;
            if (def.onPlay != null)
                foreach (var e in def.onPlay)
                {
                    if (e.cond != null) continue;
                    foreach (var k in e.keys)
                    {
                        if (string.IsNullOrEmpty(k) || k == def.key) continue;
                        var child = SpawnChained(k, parent, owner, stick);
                        if (child == null) continue;
                        var cdef = host.OfficialFx.Def(k);
                        _fxChildren.Add((parent, child, cdef != null && cdef.isLoop));
                    }
                }
            if (def.onFinish != null && def.onFinish.Count > 0)
                _fxFinish.Add((parent, parent.effect, owner.id, stick));
        }

        FxHandle SpawnChained(string key, FxHandle parent, Unit owner, bool stick)
        {
            var fx = parent != null ? parent.effect : null;
            double[] at;
            if (fx != null) at = new[] { fx.anchor[0], fx.anchor[1], fx.anchor[2] };
            else
            {
                double h = HeightAt((int)Math.Round(owner.y), (int)Math.Round(owner.x));
                at = new[] { owner.x - 10, owner.y - 9, -h };
            }
            var handle = host.OfficialFx.Spawn(key, at[0], at[1], at[2]);
            if (handle == null) return null;
            _probeSpawns++;
            ChainedSpawns++;
            TrackProbe(handle, owner, key, false, stick);
            return handle;
        }

        /// <summary>父特效结束时：停循环子特效、在终点播 OnFinish 行。</summary>
        void UpdateChildren()
        {
            for (int i = _fxChildren.Count - 1; i >= 0; i--)
            {
                var c = _fxChildren[i];
                bool parentGone = c.parent == null || c.parent.done;
                if (!parentGone) continue;
                if (c.loop) c.child?.Stop();
                _fxChildren.RemoveAt(i);
            }
            for (int i = _fxFinish.Count - 1; i >= 0; i--)
            {
                var f = _fxFinish[i];
                bool ended = f.parent == null || f.parent.done;
                if (!ended) continue;
                _fxFinish.RemoveAt(i);
                if (f.fx == null) continue;
                var owner = host.UnitById(f.owner);
                var def = f.parent != null ? host.OfficialFx.Def(f.parent.key) : null;
                if (def == null || owner == null) continue;
                foreach (var k in def.onFinish)
                {
                    if (string.IsNullOrEmpty(k)) continue;
                    var h = host.OfficialFx.Spawn(k, f.fx.anchor[0], f.fx.anchor[1], f.fx.anchor[2]);
                    if (h == null) continue;
                    _probeSpawns++;
                    ChainedSpawns++;
                    TrackProbe(h, owner, k, false, f.stick);
                }
            }
        }

        /// <summary>画一条连在两端 HIT 点之间的线（受控探针：链电 / 绳索的形状）。</summary>
        public FxHandle SpawnLine(string key, Unit a, Unit b, double until)
        {
            if (string.IsNullOrEmpty(key) || a == null || b == null || host.OfficialFx == null) return null;
            var pa = HitPoint(a);
            var pb = HitPoint(b);
            var mid = (pa + pb) * 0.5f;
            // 挂点是渲染帧，官方特效这条链要客户端战斗帧
            var midC = PortFxOfficialView.ClientOf(mid.x, mid.y, mid.z);
            var handle = host.OfficialFx.Spawn(key, midC[0], midC[1], midC[2]);
            if (handle == null || handle.effect == null) return null;
            _probeSpawns++;
            var ca = PortFxOfficialView.ClientOf(pa.x, pa.y, pa.z);
            var cb = PortFxOfficialView.ClientOf(pb.x, pb.y, pb.z);
            handle.effect.LinkLines(ca, cb);
            _lines.Add((handle, a.id, b.id, until));
            _probeLines++;
            return handle;
        }

        /// <summary>
        /// 冒烟探针：按 wiring 的落点（`WiringPlace`，含客户端帧的 `groundZ`）spawn 一枚官方 prefab，
        /// 返回效果本体以便断言落点字段真的透传了。
        /// </summary>
        public FxEffect SpawnPlacedProbe(string key, double[] pos, double groundZ)
        {
            if (_ofx == null || string.IsNullOrEmpty(key)) return null;
            var h = _ofx.Spawn(key, new WiringPlace { Pos = pos, GroundZ = groundZ }, new WiringSpawnOpts());
            if (h == null) return null;
            _probeSpawns++;
            return (h as PortWiringHandle)?.Fx;
        }

        /// <summary>每帧把探针连线重连到两端单位的最新 HIT 点；到点停掉。</summary>
        void UpdateLines()
        {
            if (_lines.Count == 0 || host.Battle == null) return;
            double now = host.Battle.time;
            for (int i = _lines.Count - 1; i >= 0; i--)
            {
                var l = _lines[i];
                if (l.handle == null || l.handle.done || now > l.until)
                {
                    l.handle?.Stop();
                    _lines.RemoveAt(i);
                    continue;
                }
                var a = host.UnitById(l.a);
                var b = host.UnitById(l.b);
                if (a == null || b == null) { l.handle.Stop(); _lines.RemoveAt(i); continue; }
                var pa = HitPoint(a);
                var pb = HitPoint(b);
                l.handle.effect?.LinkLines(PortFxOfficialView.ClientOf(pa.x, pa.y, pa.z),
                    PortFxOfficialView.ClientOf(pb.x, pb.y, pb.z));
            }
        }

        /// <summary>单位的 HIT 挂点（Unity 世界坐标）。</summary>
        Vector3 HitPoint(Unit u)
        {
            double x = u.x, y = u.y;
            if (host.TrySample(u.id, out var s)) { x = s.x; y = s.y; }
            double h = HeightAt((int)Math.Round(y), (int)Math.Round(x));
            return host.OfficialFx.MountAt(1, host.FxUnitKey(u), x, y, h, PoseBack(u), PoseLeft(u), host.BoneView(u.id));
        }

        /// <summary>单位自身朝向的世界 yaw（UP = +row；没有 dir 时按 facing 的左右）。</summary>
        static double BodyYaw(Unit u)
        {
            string d = u != null ? u.dir : null;
            if (d == "UP") return Math.PI / 2;
            if (d == "DOWN") return -Math.PI / 2;
            if (d == "LEFT") return Math.PI;
            if (d == "RIGHT") return 0;
            return u != null && u.facing < 0 ? Math.PI : 0;
        }

        /// <summary>骨骼姿态的「朝左」（JS pose.left）：看部署方向，没有时看 facing 的正负。</summary>
        static bool PoseLeft(Unit u)
        {
            string d = u != null ? u.dir : null;
            if (d == "LEFT") return true;
            if (d == "RIGHT" || d == "UP" || d == "DOWN") return false;
            return u != null && u.facing < 0;
        }

        /// <summary>骨骼姿态的「背面」（JS pose.back）：朝上就是背面。</summary>
        static bool PoseBack(Unit u) => u != null && u.dir == "UP";

        /// <summary>模式分身用的朝向（JS `_facing`）。</summary>
        static string FaceOf(Unit u)
        {
            string d = u != null ? u.dir : null;
            if (d == "UP" || d == "DOWN" || d == "LEFT" || d == "RIGHT") return d;
            return PoseLeft(u) ? "LEFT" : "RIGHT";
        }

        /// <summary>技能现在是否开着（JS `SkillFx.state`：快照的 UF.SKILL，否则技能运行时）。</summary>
        static bool SkillOn(Unit u)
            => u != null && ((Snapshot.FlagsOf(u) & Snapshot.UF.SKILL) != 0 || (u.skill != null && u.skill.active));

        /// <summary>`S<n>` 的 n（技能 def 的 `index` + 1；没有返回 0）。</summary>
        static int SkillIndexOf(Unit u)
        {
            Dictionary<string, object> def = u != null && u.skill != null ? u.skill.def : null;
            if (def == null && u != null) def = KitShared.Get(u.def, "skill") as Dictionary<string, object>;
            var idx = KitShared.Get(def, "index");
            return idx is double d ? (int)d + 1 : 0;
        }

        /// <summary>当前模式记录（JS `FxWiring.mode`）：技能切到的模式 / 形态模式 / Default（含方向分身）。只用于统计。</summary>
        Dictionary<string, object> ModeFor(Unit u, bool skillMode = false)
        {
            if (_index == null || u == null) return null;
            bool on = skillMode || SkillOn(u);
            var mode = _index.Mode(host.FxUnitKey(u), FaceOf(u), on,
                u.skill != null ? u.skill.id : null, SkillIndexOf(u), u.form);
            LastModeName = mode != null && mode.TryGetValue("name", out var nv) ? nv as string : null;
            if (on) LastSkillModeName = LastModeName;
            return mode;
        }

        /// <summary>客户端认得的异常标志（JS `SEEN_FLAGS`：0/9/11/12/16/17/23/25/33/43）。</summary>
        static readonly HashSet<int> SeenFlags = new HashSet<int> { 0, 9, 11, 12, 16, 17, 23, 25, 33, 43 };

        /// <summary>PauseEffectIf 的判定（JS `_paused`）：条件里任一成立即隐藏，`all` 时要求全成立。</summary>
        static bool Paused(FxPause pz, Unit u)
        {
            bool any = false, all = !pz.unknown;
            foreach (var q in pz.conds)
            {
                bool? h = null;
                switch (q.kind)
                {
                    case "flag":
                        if (q.flags != null)
                            foreach (var f in q.flags)
                                if (SeenFlags.Contains(f)) h = (h ?? false) || Abnormal(u, f);
                        break;
                    case "notFlag":
                        if (q.flags != null && q.flags.Length > 0 && SeenFlags.Contains(q.flags[0]))
                            h = !Abnormal(u, q.flags[0]);
                        break;
                    case "combo":
                        if (q.combo == 0) h = Abnormal(u, 43);   // AbnormalCombo SLEEPING
                        break;
                    case "back":
                        h = PoseBack(u);
                        break;
                    case "right":
                        h = !PoseLeft(u);
                        break;
                }
                bool p = h.HasValue && (q.no ? !h.Value : h.Value);
                if (p) any = true; else all = false;
            }
            return pz.all ? all && pz.conds.Count > 0 : any;
        }

        /// <summary>单位现在是否显示某个 Torappu 异常标志（快照 flags + 状态名）。</summary>
        static bool Abnormal(Unit u, int flag)
        {
            int f = Snapshot.FlagsOf(u);
            switch (flag)
            {
                case 0: return (f & Snapshot.UF.STUNNED) != 0 || HasStatus(u, "stun");
                case 9:
                case 17: return (f & Snapshot.UF.STEALTH) != 0;
                case 16: return (f & Snapshot.UF.FROZEN) != 0 || HasStatus(u, "freeze");
                case 23: return (f & Snapshot.UF.COLD) != 0 || HasStatus(u, "cold");
                case 25: return HasStatus(u, "levitate");
                case 12: return HasStatus(u, "silence");
                case 11: return HasStatus(u, "disarm");
                case 33: return HasStatus(u, "fear");
                case 43: return (f & Snapshot.UF.SLEEP) != 0 || HasStatus(u, "sleep");
                default: return false;
            }
        }

        static bool HasStatus(Unit u, string name)
        {
            if (u == null || u.buffs == null) return false;
            foreach (var b in u.buffs)
                if (b != null && (b.status ?? b.key) == name) return true;
            return false;
        }

        /// <summary>
        /// 探针的跟随：FollowMountPoint / `_holdByOwner` / `stick` / 受控循环；prefab 自带 FollowDirection 或
        /// PauseEffectIf 时也登记（每帧重取朝向 / 显隐）。
        /// </summary>
        void TrackProbe(FxHandle handle, Unit owner, string key, bool held = false, bool stick = false)
        {
            if (handle == null || owner == null || host.OfficialFx == null) return;
            var def = host.OfficialFx.Def(key);
            bool follows = host.OfficialFx.FollowInfo(key, out int mount, out bool rotFollow, out bool hold);
            bool dirFollow = def != null && def.direction != null;
            var pause = def != null ? def.pause : null;
            if (!follows && !held && !stick && !dirFollow && pause == null) return;
            if (!follows && !stick) hold = held;
            if (stick) StickTracks++;
            if (dirFollow) _dirTracks++;
            if (pause != null) _pauseTracks++;
            var t = new ProbeTrack
            {
                handle = handle,
                owner = owner.id,
                unitKey = host.FxUnitKey(owner),
                mount = mount,
                rotFollow = rotFollow,
                hold = hold,
                stick = stick,
                spawn = def != null ? def.spawn : 2,
                dirFollow = dirFollow,
                def = def,
                pause = pause,
            };
            if (hold)
            {
                var at = host.OfficialFx.LastSpawn;
                double x = owner.x, y = owner.y;
                if (host.TrySample(owner.id, out var s)) { x = s.x; y = s.y; }
                double h = HeightAt((int)Math.Round(y), (int)Math.Round(x));
                t.ox = at.x - (float)x;
                t.oy = at.y - (float)h;
                t.oz = at.z - (float)y;
            }
            _tracks.Add(t);
        }

        /// <summary>Vector3 → double[3]（`FxPlace.pos` 要的形式）。</summary>
        static double[] Vec(Vector3 v) => new[] { (double)v.x, (double)v.y, (double)v.z };

        /// <summary>每帧把探针特效挪到最新的挂点 / 单位位置（客户端战斗帧）。</summary>
        void UpdateTracks()
        {
            if (_tracks.Count == 0 || host.OfficialFx == null) return;
            for (int i = _tracks.Count - 1; i >= 0; i--)
            {
                var t = _tracks[i];
                var fx = t.handle != null ? t.handle.effect : null;
                var u = host.UnitById(t.owner);
                if (fx == null || t.handle.done || u == null || !u.alive || !u.deployed)
                {
                    _tracks.RemoveAt(i);
                    continue;
                }
                double x = u.x, y = u.y;
                if (host.TrySample(u.id, out var s)) { x = s.x; y = s.y; }
                double h = HeightAt((int)Math.Round(y), (int)Math.Round(x));
                double[] at;
                double[] rot = null;
                if (t.stick)
                    at = Vec(host.OfficialFx.SpawnAt(t.spawn, t.unitKey, x, y, h, PoseBack(u), PoseLeft(u)));
                else if (t.mount >= 0)
                {
                    at = Vec(host.OfficialFx.MountAt(t.mount, t.unitKey, x, y, h, PoseBack(u), PoseLeft(u), host.BoneView(u.id)));
                    if (t.rotFollow)
                        rot = host.OfficialFx.MountRotAt(t.mount, t.unitKey, x, y, h, PoseBack(u), PoseLeft(u), host.BoneView(u.id));
                }
                else
                {
                    at = new[] { x + t.ox, h + t.oy, y + t.oz };
                }
                var place = new FxPlace
                {
                    // 挂点 / 单位位置是渲染帧，`FxEffect` 是客户端战斗帧
                    pos = PortFxOfficialView.ClientOf(at[0], at[1], at[2]),
                    mountRot = rot,
                };
                if (t.dirFollow && t.def != null)
                {
                    var o = PortFxOfficialView.OrientOf(t.def.rotateType, t.def.leftIsDefault, t.def.rotY, false,
                        x, y, x, y, false, false, BodyYaw(u), PoseLeft(u));
                    place.yaw = o.yaw;
                    place.mirror = o.mirror;
                    place.flipY = o.flipY;
                }
                fx.Place(place);
                if (t.pause != null) fx.hidden = Paused(t.pause, u);
            }
        }

        FxView ViewOf(int id)
        {
            if (!_views.TryGetValue(id, out var v) || v.destroyed) return null;
            return v;
        }

        /// <summary>回环速度（JS `_comeBack`：`movement.speed × comeBackSpeedScale`，没有时 3.75 格/秒）。</summary>
        public static double ComeBackSpeed(Dictionary<string, object> move)
        {
            if (move == null) return 0;
            if (!(KitShared.Num(KitShared.Get(move, "comeBack"), 0) > 0)) return 0;
            double scale = move.TryGetValue("comeBackSpeedScale", out var sc) ? KitShared.Num(sc, 1) : 1;
            double own = KitShared.Num(KitShared.Get(move, "speed"), 0) * scale;
            return own > 0 ? own : 3.75;
        }

        /// <summary>弹道飞行时间（JS `_flightTime`：距离 / 12 格每秒，夹在 0.04…3 秒）。</summary>
        public static double FlightTime(double sx, double sy, double tx, double ty, double speed = 12)
            => Math.Max(0.04, Math.Min(3.0, Math.Sqrt((tx - sx) * (tx - sx) + (ty - sy) * (ty - sy)) / Math.Max(0.1, speed)));

        double HeightAt(int r, int c)
        {
            if (host == null || host.Board == null) return 0;
            if (r < 0 || c < 0 || r >= host.BoardRows || c >= host.BoardCols) return 0;
            var t = host.Board.Tile(r, c);
            return t != null ? Style.GlyphHeight(t.glyph) : 0;
        }
    }
}
