// Stronghold.Sim / Battle.Init.cs
//
// 逐行移植自原工程 server/sim/Battle.js 的构造器（_init）：对局数据源 / 舞台 / 布局 / 取景矩形 / 网格、时间上限、DP 与
// 自动施放开局参数、共享血池、路线与敌人覆盖、玩家、开局刷怪队列、内容安装（installContent：领域模块 → 包 installer →
// kit 预算表 → extraContent；单位 kit 由 SetupUnit 逐个解析）。方法模块在各 Battle.*.cs。
//
// 结构差异：JS 用 withGameData / withMorphPairing 压全局作用域（同步构造 + 逐步）；C# 侧内容模块直接收 Battle，没有全局，
// 这两个包壳不需要。`installContent` 的领域模块（tokens/devices/enemies/bosses/bonds/garrisons/items/bands/choices）、
// extensions 与包 installer（o.battleInstallers）都在 InstallContent 里按同一顺序执行。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>构造一场战斗的选项（Battle.js constructor(opts) 的字段）。</summary>
    public sealed class BattleOpts
    {
        public double seed = 1;
        public string kind = "normal";
        public string modeId;
        public int round;
        public string fieldId;
        public Rect rect;
        public double? timeLimit;
        public List<Dictionary<string, object>> players = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> spawns = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> routes = new List<Dictionary<string, object>>();
        public IBossPool sharedBoss;
        public Dictionary<string, object> flags = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, object>> enemyOverrides = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public string waveId;
        public string bossId;
        public Dictionary<string, object> waveTemplate;
        public string templateId;
        public Dictionary<string, object> slotKeys;
        public bool? bossMirror;
        public Dictionary<string, object> deviceOverrides;
        public SimData.DataSource data;
        public Dictionary<string, object> stage;
        public string stageId;
        public object logger;
        public bool recordEvents = true;
        public bool autoFinish = true;
        public double? bossHitLimit;
        public bool hasBossHitLimit;
        public string morphPairing;
        public string content = "full";
        public List<object> extraContent;
        public List<object> battleInstallers;
        public Action<Battle> setup;
        public Dictionary<string, object> kits;
        public Dictionary<string, object> tokenKits;
        public Dictionary<string, object> kitOwners;
        public Dictionary<string, object> tokenKitOwners;
        public object kitBudgets;
        public string battleId;
        /// <summary>`installServerOperatorTraits(data)` 的表（逐场传入；构造期的 SetupUnit 就要用）。</summary>
        public List<object> operatorTraits;
    }

    /// <summary>客户端侧共享血池视图（spec.js LocalBossPool）。</summary>
    public sealed class LocalBossPool : IBossPool
    {
        public double _maxHp;
        public double serverHp;
        public double cum;
        public double acked;
        public Dictionary<string, double> byPlayer = new Dictionary<string, double>(StringComparer.Ordinal);

        public double maxHp => _maxHp;

        public LocalBossPool(double maxHp, double? hp = null)
        {
            _maxHp = Math.Max(1, maxHp == 0 ? 1 : maxHp);
            double h = hp ?? double.NaN;
            serverHp = !double.IsNaN(h) && !double.IsInfinity(h) ? Math.Max(0, Math.Min(_maxHp, h)) : _maxHp;
        }

        public double hp
        {
            get
            {
                double h = serverHp - Math.Max(0, cum - acked);
                return h < Constants.BOSS_POOL_MIN_HP ? 0 : h;
            }
            set
            {
                double n = value;
                if (!double.IsNaN(n) && !double.IsInfinity(n)) serverHp = Math.Max(0, n) + Math.Max(0, cum - acked);
            }
        }

        public void Damage(object playerId, double amount)
        {
            double a = amount;
            double left = hp;
            if (double.IsNaN(a) || double.IsInfinity(a) || a <= 0 || left <= 0) return;
            double dealt = left - a < Constants.BOSS_POOL_MIN_HP ? left : a;
            cum += dealt;
            if (playerId != null)
            {
                string key = Convert.ToString(playerId, CultureInfo.InvariantCulture);
                byPlayer.TryGetValue(key, out var cur);
                byPlayer[key] = cur + dealt;
            }
        }

        public void Sync(double serverHpIn, double ackedCum)
        {
            if (!double.IsNaN(serverHpIn) && !double.IsInfinity(serverHpIn)) serverHp = Math.Max(0, Math.Min(_maxHp, serverHpIn));
            if (!double.IsNaN(ackedCum) && !double.IsInfinity(ackedCum) && ackedCum >= 0) acked = ackedCum;
        }
    }

    public sealed partial class Battle
    {
        public double seed = 1;
        public int round;
        public string contentMode = "full";
        public Action<Battle> setup;
        public string battleId;

        public double Resolved => Math.Min(total, killedInTotal + leakedInTotal);

        public Battle(BattleOpts o) : this()
        {
            if (o == null) return;
            opts = new Dictionary<string, object>(StringComparer.Ordinal);
            if (o.kits != null) opts["kits"] = o.kits;
            if (o.tokenKits != null) opts["tokenKits"] = o.tokenKits;
            if (o.kitOwners != null) opts["kitOwners"] = o.kitOwners;
            if (o.tokenKitOwners != null) opts["tokenKitOwners"] = o.tokenKitOwners;
            if (o.kitBudgets != null) opts["kitBudgets"] = o.kitBudgets;
            if (o.morphPairing != null) opts["morphPairing"] = o.morphPairing;
            if (o.deviceOverrides != null) opts["deviceOverrides"] = o.deviceOverrides;
            if (o.waveTemplate != null) opts["waveTemplate"] = o.waveTemplate;
            if (o.templateId != null) opts["templateId"] = o.templateId;
            if (o.waveId != null) opts["waveId"] = o.waveId;
            if (o.slotKeys != null) opts["slotKeys"] = o.slotKeys;
            if (o.bossMirror.HasValue) opts["bossMirror"] = o.bossMirror.Value;
            opts["content"] = o.content ?? "full";

            uint s32 = unchecked((uint)(long)Math.Truncate(o.seed));
            seed = s32 == 0 ? 1 : s32;
            rng = Stronghold.Sim.Rng.Create(seed);
            kind = o.kind ?? "normal";
            modeId = o.modeId ?? null;
            round = o.round;
            fieldId = o.fieldId ?? null;
            // JS logger 默认 console（错误会打出来）；C# 侧只保留可选的 logError 回调
            recordEvents = o.recordEvents;
            autoFinish = o.autoFinish;
            if (o.hasBossHitLimit) bossHitLimit = o.bossHitLimit ?? double.PositiveInfinity;

            // 数据源：原样取用
            data = SimData.ToDataSource(o.data);

            var stage = o.stage ?? (o.stageId != null && data != null ? data.GetStage(o.stageId) : null);
            if (stage != null && !Json.Truthy(SimData.Get(stage, "_norm")))
                stage = SimData.NormalizeStage(SimData.Get(stage, "id") as string ?? o.stageId, stage);
            this.stage = stage ?? new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = "empty", ["rows"] = new List<object>(), ["devices"] = new List<object>(),
            };
            stageId = SimData.Get(this.stage, "id") as string ?? o.stageId ?? null;

            // 0.4 Battle.js `DEFAULT_RECTS`：普通 / 联防 / 首领（隐秘核心同首领）三块官方场地
            Rect KindRect(string k)
            {
                if (k == "boss" || k == "hidden") return Geo.BOSS_RECT.Clone();
                if (k == "unite") return Geo.UNITE_RECT.Clone();
                return Geo.NORMAL_RECT.Clone();
            }
            rect = o.rect != null ? o.rect.Clone() : KindRect(kind);
            {
                var R = rect;
                bool ok = R.r0 >= 0 && R.c0 >= 0 && R.r1 < Constants.ROWS && R.c1 < Constants.COLS
                          && R.r0 <= R.r1 && R.c0 <= R.c1;
                if (!ok) rect = KindRect(kind).Clone();
            }
            grid = new Grid(this.stage, rect.r0, rect.r1, rect.c0, rect.c1);

            bool bossLike = kind == "boss" || kind == "hidden";
            double tl = o.timeLimit ?? double.NaN;
            timeLimit = o.timeLimit == null || !(tl > 0) ? (bossLike ? double.PositiveInfinity : 60) : tl;

            flags = new Dictionary<string, object>(StringComparer.Ordinal);
            flags["layerGainsEnabled"] = kind == "normal";
            flags["dpInit"] = Constants.DP_DEFAULTS.dpInit;
            flags["dpPerSec"] = Constants.DP_DEFAULTS.dpPerSec;
            flags["dpMax"] = Constants.DP_DEFAULTS.dpMax;
            flags["startOpCooldown"] = (double)Constants.AUTO_OP_COOLDOWN;
            foreach (var kv in o.flags) flags[kv.Key] = kv.Value;
            double soc = SimData.Num(flags["startOpCooldown"], double.NaN);
            flags["startOpCooldown"] = flags["startOpCooldown"] != null && !double.IsNaN(soc) && !double.IsInfinity(soc) && soc >= 0
                ? soc : (double)Constants.AUTO_OP_COOLDOWN;
            foreach (var k in new[] { "dpInit", "dpPerSec", "dpMax" })
            {
                double v = SimData.Num(flags[k], double.NaN);
                flags[k] = flags[k] != null && !double.IsNaN(v) && !double.IsInfinity(v) && v >= 0
                    ? v
                    : (k == "dpInit" ? Constants.DP_DEFAULTS.dpInit : k == "dpPerSec" ? Constants.DP_DEFAULTS.dpPerSec : Constants.DP_DEFAULTS.dpMax);
            }

            sharedBoss = o.sharedBoss;
            routes = (o.routes ?? new List<Dictionary<string, object>>()).Select(SimData.NormalizeRoute).ToList();
            enemyOverrides = o.enemyOverrides ?? new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            dt = Constants.TICK;
            time = 0;
            tickCount = 0;
            finished = false;
            reason = null;
            started = false;
            _startDeploying = false;
            units = new List<Unit>();
            enemies = new List<Unit>();
            allyUnits = new List<Unit>();
            _hooks = new Dictionary<string, List<Hook>>(StringComparer.Ordinal);
            _emitDepth = 0;
            _frameName = new string[Constants.MAX_HOOK_DEPTH];
            _frameOwner = new object[Constants.MAX_HOOK_DEPTH];
            _frameCtx = new object[Constants.MAX_HOOK_DEPTH];
            _packBudget = new Dictionary<string, PackBudget>(StringComparer.Ordinal);
            _packUsed = new Dictionary<string, double>(StringComparer.Ordinal);
            _packRolled = new HashSet<string>(StringComparer.Ordinal);
            _packScope = null;
            _toRelease = new List<Unit>();
            _sched = new List<Sched>();
            _evq = new List<object>();
            projectiles = new ProjectileSystem(this);
            _occ = new Dictionary<int, Unit>();
            _eb = new Dictionary<int, List<Unit>>();
            _et = new Dictionary<int, List<Unit>>();
            _ebUsed = new List<int>();
            _etUsed = new List<int>();
            _idSeq = 0;
            _attackSeq = 0;
            _buffSeq = 0;
            _deploySeq = 0;
            _spawnSeq = 0;
            _enemiesDirty = false;
            killed = 0;
            total = 0;
            leakedCount = 0;
            killedInTotal = 0;
            leakedInTotal = 0;
            errors = new List<Dictionary<string, object>>();
            errorCount = 0;
            _errKeys = new HashSet<string>(StringComparer.Ordinal);
            _result = null;

            players = new List<PlayerState>();
            _perPlayer = new Dictionary<string, PlayerBattleStats>(StringComparer.Ordinal);
            foreach (var p in o.players ?? new List<Dictionary<string, object>>())
                if (p != null) AddPlayer(p);

            _pending = new List<Dictionary<string, object>>();
            foreach (var sp in o.spawns ?? new List<Dictionary<string, object>>())
                if (sp != null) Safe(() => { QueueSpawn(sp, true); return null; }, "queueSpawn", null);
            _pending.Sort((a, b) =>
            {
                int c = BattleUtil.Fin(a["time"], 0).CompareTo(BattleUtil.Fin(b["time"], 0));
                return c != 0 ? c : BattleUtil.Fin(a["seq"], 0).CompareTo(BattleUtil.Fin(b["seq"], 0));
            });

            contentMode = o.content ?? "full";
            // 这场的 operatorTrait 表要在 installContent 的逐单位 SetupUnit 之前就位（原版在 start() 才装载）。
            _operatorTraitTable = o.operatorTraits ?? new List<object>();
            // content/index.js installContent：loadout 视图 → 逐单位 kit → 扩展 → 领域模块 → 包 installer / 预算 → extra
            try { InstallContent(o); }
            catch (Exception e)
            {
                if (contentFault == null) HandlerError("installContent", null, e);
            }
            if (contentFault != null)
            {
                // [ASSUMED] DSL kit 在内容集建好后仍抛错 = 内容集损坏：不 forceEnd（那会 start 并部署），
                // 直接给一个强制结果，errors 里带 content:dsl 与错误码。
                finished = true;
                started = true;
                reason = "forced";
                try { _result = BuildResult(); }
                catch
                {
                    _result = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["time"] = time, ["reason"] = "forced", ["perPlayer"] = new Dictionary<string, object>(),
                        ["killed"] = killed, ["total"] = total, ["resolved"] = Resolved, ["errors"] = errorCount,
                    };
                }
            }
            else
            {
                foreach (var u in allyUnits) if (!IsSetup(u)) SetupUnit(u);
                if (o.setup != null) Safe(() => { o.setup(this); return null; }, "opts.setup", null);
            }
            battleId = o.battleId;
        }

        /// <summary>这个单位是否已经解析过 kit（JS 的 `u.kit` 真值判断）。</summary>
        static bool IsSetup(Unit u) => u.kit is Dictionary<string, object> d && d.Count > 0;

        /// <summary>content/index.js installContent：对局 loadout 视图 + 逐单位 kit +（full）扩展/领域模块/包 installer。</summary>
        void InstallContent(BattleOpts o)
        {
            try
            {
                var view = SimData.DataSource.WithUnitLoadouts(data,
                    players.Select(p => p.input).Where(x => x != null));
                if (view != null && !ReferenceEquals(view, data)) data = view;
            }
            catch (Exception e) { HandlerError("loadoutView", null, e); }

            foreach (var u in allyUnits)
            {
                if (u.kit != null) continue;
                try { SetupUnit(u); }
                catch (Exception e)
                {
                    if (contentFault != null) { HandlerError("content:dsl", u, e); throw; }
                    HandlerError("setupUnit", u, e);
                }
            }

            if (contentMode == "full")
            {
                try { Extensions.Install(this); } catch (Exception e) { HandlerError("plugin:extensions", null, e); }
                DomainModule("tokens", () => TokenKits.Install(this));
                DomainModule("devices", () => Devices.Install(this));
                DomainModule("enemies", () => EnemyContent.Install(this));
                DomainModule("bosses", () => Bosses.Install(this));
                DomainModule("bonds", () => BondsCore.Install(this));
                DomainModule("bonds", () => BondsAddon.Install(this));
                DomainModule("garrisons", () => GarrisonsBattle.Install(this));
                DomainModule("items", () => ContentItems.Install(this));
                DomainModule("items", () => StardustTraits.InstallItems(this));
                DomainModule("bands", () => BandsBattle.Install(this));
                DomainModule("choices", () => Choices.Install(this));
            }

            // 包声明的战斗逻辑（pack.json.server.battle）：每个包一层 try/catch；声明了 callBudget 的包在这里开账，
            // 且它的 install 在包作用域里跑。
            foreach (var m in o.battleInstallers ?? new List<object>())
            {
                if (!(m is Dictionary<string, object> md)) continue;
                if (!(SimData.Get(md, "install") is Action<Battle> install)) continue;
                string packId = SimData.Get(md, "id") as string ?? "?";
                if (SimData.Get(md, "callBudget") is double cb && !double.IsNaN(cb) && !double.IsInfinity(cb)
                    && Math.Floor(cb) == cb)
                    DeclarePackBudget(packId, cb);
                try { WithPackScope(packId, () => { install(this); return true; }); }
                catch (Exception e) { HandlerError("content:pack:" + packId, null, e); }
            }

            // kit 那一半的账（pack.json.callBudget）：装载器已算好「包 → 生效 max」，这里只开账。
            if (o.kitBudgets is Dictionary<string, object> kitBudgets)
                foreach (var kv in kitBudgets)
                    if (kv.Value is double max) DeclarePackBudget(kv.Key, max);

            foreach (var m in o.extraContent ?? new List<object>())
            {
                try
                {
                    if (m is Action<Battle> fn) fn(this);
                    else if (m is Dictionary<string, object> md && SimData.Get(md, "install") is Action<Battle> install) install(this);
                }
                catch (Exception e) { HandlerError("content:extra", null, e); }
            }
        }

        void DomainModule(string name, Action install)
        {
            try { install(); }
            catch (Exception e) { HandlerError("content:" + name, null, e); }
        }
    }
}
