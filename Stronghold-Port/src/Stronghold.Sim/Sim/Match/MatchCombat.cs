// Stronghold.Sim / Match/MatchCombat.cs
//
// 逐行移植自原工程 server/match/match/combat.js 的**选项装配**部分（第 569 批）：
//   * `_sanitizeSpawns(list, ownerPlayerId)`——onBattleStart 之后的出怪表：坏条目丢掉，击杀悬赏拷进 `mods.bountyCoins`；
//   * `_normalFieldId(group)`——`n:<playerId>` / `n:<L>+<R>`；
//   * `dualColOffset()`——镜像右半场的列平移（地图自己的 normalL 宽度 − 1）；
//   * `_normalOpts(ps, { preview, board, side, colOffset })`——一位玩家的普通场地（悬赏 / 开发者追加 / 重构试炼首领 /
//     地图自绘路线，然后 onBattleStart，再落到 Battle 选项）；
//   * `_normalGroupOpts(group, opts)` / `_normalPairOpts(group, opts)`——单人或双人（同一块场地的左右半场）普通场地。
// `newBattle`（BattleClass / DeadBattle）与 COMBAT 阶段调度属于下一批；`previewPlayer` 由宿主接 preview.js。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`_normalOpts` 的可选参数（JS 的解构默认值）。</summary>
    public sealed class NormalOptsOptions
    {
        public bool preview;
        /// <summary>`board`（缺省 = `ps.board`）。</summary>
        public object board;
    }

    /// <summary>`combat.js` 选项装配要读的一局。</summary>
    public interface IMatchCombatHost
    {
        IMatchGameData Gd { get; }
        string StageId { get; }
        string ModeId { get; }
        int Round { get; }
        /// <summary>「全量模拟」对局（dev）：战斗不因空波次自动结束，便于现场刷怪。</summary>
        bool Dev { get; }
        /// <summary>`this.seed`。</summary>
        double Seed { get; }
        /// <summary>`this.wave`（buildNormalWave 的形状）。</summary>
        MatchWaves.WaveBuild Wave { get; }
        /// <summary>`ps.battleInput({ side, colOffset })`（宿主接 `MatchPlayerState.BattleInput`）。</summary>
        Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset);
        /// <summary>`this.dispatch(ps, 'onBattleStart', ev)`。</summary>
        void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
        /// <summary>`previewPlayer(ps, board)`（preview.js；排练那一批接上）。</summary>
        MatchPlayerState PreviewPlayer(MatchPlayerState ps, object board);
        /// <summary>`this.dispatcher.dispatch(ps, 'onBattleStart', ev)`（预览路）。</summary>
        void PreviewDispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
    }

    /// <summary>`f.battle.errors` 的读面（Battle 满足；DeadBattle 之后接上）。</summary>
    public interface IMatchCombatBattleLike
    {
        List<Dictionary<string, object>> Errors { get; }
    }

    /// <summary>COMBAT 阶段里的一块场地（JS `this.fields[i]`）。</summary>
    public class MatchCombatField
    {
        public string fieldId;
        public string kind = "normal";
        public List<string> players = new List<string>();
        public IMatchCombatBattleLike battle;
        public virtual bool live { get; set; } = true;
    }

    /// <summary>`this.simErrors` + `this.simErrorLog`（按 `label|who|message` 去重，最多 500 条）。</summary>
    public sealed class MatchSimErrorState
    {
        public double total;
        public readonly Dictionary<string, Dictionary<string, object>> log =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
    }

    /// <summary>`combatDone` / `_finishCombat` / `_afterCombat` 要读的一局。</summary>
    public interface IMatchCombatFinishHost
    {
        IMatchGameData Gd { get; }
        string Phase { get; }
        List<MatchCombatField> Fields { get; }
        Dictionary<string, MatchPlayerState> Players { get; }
        /// <summary>`this.lastResults`（每场战斗整体替换）。</summary>
        Dictionary<string, Dictionary<string, object>> LastResults { get; set; }
        MatchSimErrorState SimErrors { get; }
        double Deadline { get; set; }
        /// <summary>`this._stopClientCombat()`。</summary>
        void StopClientCombat();
        void MarkPublic();
        /// <summary>`this.later(delay, fn)`（delay 是真实毫秒）。</summary>
        void Later(double delayMs, Action action);
        /// <summary>`this.scaled(ms)`（× timerScale）。</summary>
        double Scaled(double ms);
        List<MatchPlayerState> AlivePlayers();
        bool IsSolo { get; }
        void StartUnite(object plan);
        void Settle(object boss, object extra);
    }

    /// <summary>`newBattle` / `startCombat` / `combatDone` 要读的一局。</summary>
    public interface IMatchCombatStartHost : IMatchCombatHost
    {
        bool ClientCombat { get; }
        string Phase { get; set; }
        Dictionary<string, Dictionary<string, object>> LastResults { get; set; }
        List<RunnerField> RuntimeFields { get; set; }
        /// <summary>	his.runner（FieldRunner）。</summary>
        object RuntimeRunner { get; set; }
        IMatchFieldRunnerHost RunnerHost { get; }
        /// <summary>`battleOptsFromMatch(this, …)` 的 owner（`ds` / `battleContent` / `log` / 工坊 kits…）。</summary>
        Dictionary<string, object> BattleOptsOwner { get; }
        /// <summary>`this.rules`（房间规则；`morphBattleOpt` 读它）。</summary>
        object Rules { get; }
        bool InstantScheduler { get; }
        double Now();
        double GameSpeed { get; }
        double Deadline { get; set; }
        void DefaultWatch();
        void MarkPublic();
        void CombatDone(MatchFieldRunner runner);
        void ReportError(string label, Exception e);
        List<MatchPlayerState> AlivePlayers();
    }

    /// <summary>`_startCombatClient` 要读的一局（组合客户端场地 / 开战分派 / 观战分配三类读面）。</summary>
    public interface IMatchCombatClientStartHost : IMatchCombatHost, IMatchClientCombatRunHost
    {
        Dictionary<string, Dictionary<string, object>> LastResults { get; set; }
        double Deadline { get; set; }
        List<MatchPlayerState> AlivePlayers();
        void ClearWatchers();
        void SetWatcher(string playerId, string fieldId);
        bool HasWatcher(string playerId);
        /// <summary>`this._viewers()`（棋手 + 观战座）。</summary>
        List<MatchPlayerState> Viewers();
        /// <summary>`this._watchTargetField(ps, fields)`（没有可跟的场地时 null）。</summary>
        string WatchTargetFieldId(MatchPlayerState ps, List<Dictionary<string, object>> fields);
    }

    public static class MatchCombat
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> M(params object[] kv)
            => KitShared.M(kv);

        /// <summary>浅拷贝并盖上主人（JS `{ ...s, ownerPlayerId }`）。</summary>
        static Dictionary<string, object> WithOwner(object s, string ownerPlayerId)
        {
            var copy = MatchWaves.Copy(s as Dictionary<string, object>);
            copy["ownerPlayerId"] = ownerPlayerId;
            return copy;
        }

        /// <summary>
        /// 一块场地在 onBattleStart 之后的出怪表：不是敌人键的条目丢掉；`mods` 浅拷一份；击杀悬赏
        /// （`bounty.coins`）在没有 `bountyId` / `bountyCoins` 时写进 `mods.bountyCoins`。
        /// </summary>
        public static List<object> SanitizeSpawns(IMatchGameData gd, object list,
            string ownerPlayerId = null)
        {
            var outp = new List<object>();
            foreach (var raw in list as List<object> ?? new List<object>())
            {
                var s = raw as Dictionary<string, object>;
                if (s == null) continue;
                if (!(Get(s, "enemyKey") is string key) || gd?.Enemy(key) == null) continue;
                var modsIn = Get(s, "mods") as Dictionary<string, object>;
                var spec = MatchWaves.Copy(s);
                spec["mods"] = modsIn != null ? MatchWaves.Copy(modsIn) : new Dictionary<string, object>(StringComparer.Ordinal);
                if (!string.IsNullOrEmpty(ownerPlayerId) && Get(spec, "ownerPlayerId") == null)
                    spec["ownerPlayerId"] = ownerPlayerId;
                var bounty = Get(spec, "bounty") as Dictionary<string, object>;
                double coins = bounty != null ? Math.Truncate(MatchWaves.NumOrZero(Get(bounty, "coins"))) : 0;
                var mods = (Dictionary<string, object>)spec["mods"];
                if (coins > 0 && Get(mods, "bountyId") == null && Get(mods, "bountyCoins") == null)
                    mods["bountyCoins"] = coins;
                outp.Add(spec);
            }
            return outp;
        }

        static Dictionary<string, object> RectDict(Rect r)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["r0"] = (double)r.r0, ["r1"] = (double)r.r1, ["c0"] = (double)r.c0, ["c1"] = (double)r.c1,
            };

        static Dictionary<string, object> EnemyOverridesOf(MatchWaves.WaveBuild wave)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (wave?.overrides != null) foreach (var kv in wave.overrides) outp[kv.Key] = kv.Value;
            return outp;
        }

        static Dictionary<string, object> FlagsOf(IMatchCombatHost m)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["layerGainsEnabled"] = true };
            var dp = m.Gd?.Dp;
            if (dp != null) foreach (var kv in dp) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>`ev.input && typeof ev.input === 'object' ? ev.input : input`（钩子改写过就用改写的）。</summary>
        static object EvInput(Dictionary<string, object> ev, object input)
        {
            var v = Get(ev, "input");
            return v is Dictionary<string, object> ? v : input;
        }

        /// <summary>
        /// 一位玩家的普通场地（onBattleStart 之后）：出怪 = 波次 + 各自悬赏（宿主动作按插入的悬赏重排），
        /// 再拼 Battle 选项。0.4：一张图只有一整块普通带，没有左右半场 / 大战场布局。
        /// </summary>
        public static Dictionary<string, object> NormalOpts(IMatchCombatHost m, MatchPlayerState ps,
            NormalOptsOptions opts = null)
        {
            opts = opts ?? new NormalOptsOptions();
            var wave = m.Wave;
            if (opts.preview) ps = m.PreviewPlayer(ps, opts.board ?? ps.board);
            // 白金：<战斗开始时>获得身前一格干员的附加盟约并计入盟约人数（战斗前写入，下一休整期撤销）
            if (!opts.preview && ps != null) StardustBondsMeta.ApplyPlatnmBattleGrants(ps);
            var input = m.BattleInput(ps, "L", 0);
            // 客户端那份列表：悬赏单位插进宿主动作自己的单位之间，宿主按它们重排时间
            var spawns = new List<object>();
            foreach (var s in MatchWaves.WithBounties(m.Gd, m.Round, wave, ps.bounties, ps.playerId))
                spawns.Add(WithOwner(s, ps.playerId));
            // waveSpawns：本回合自己的波次（复制一份），多人共享的一次抽签拿到同样的棋子
            var waveSpawns = new List<object>();
            foreach (var raw in wave?.spawns ?? new List<object>())
            {
                var s = raw as Dictionary<string, object>;
                if (s == null) continue;
                var copy = MatchWaves.Copy(s);
                var modsIn = Get(s, "mods") as Dictionary<string, object>;
                copy["mods"] = modsIn != null ? MatchWaves.Copy(modsIn) : null;
                waveSpawns.Add(copy);
            }
            var ev = M("input", input, "kind", "normal", "round", (double)m.Round, "spawns", spawns,
                "waveSpawns", waveSpawns, "routes", wave?.routes);
            if (opts.preview) ev["preview"] = true;
            // 预览的构造失败归排练的丢弃路，不进 Match.dispatch 的在线错误槽
            if (opts.preview) m.PreviewDispatch(ps, "onBattleStart", ev);
            else m.Dispatch(ps, "onBattleStart", ev);
            var evSpawns = Get(ev, "spawns") as List<object> ?? spawns;
            return M(
                "seed", (double)Rng.DeriveSeed(m.Seed,
                    "n:" + m.Round.ToString(CultureInfo.InvariantCulture) + ":"
                    + ps.seat.ToString(CultureInfo.InvariantCulture)),
                "kind", "normal",
                "modeId", m.ModeId,
                "round", (double)m.Round,
                "stageId", m.StageId,
                "rect", RectDict(Geo.NORMAL_RECT),
                "timeLimit", wave?.timeLimit ?? 0,
                "players", new List<object> { EvInput(ev, input) },
                "spawns", SanitizeSpawns(m.Gd, evSpawns, ps.playerId),
                "routes", wave?.routes,
                "sharedBoss", null,
                "flags", FlagsOf(m),
                "fieldId", "n:" + ps.playerId,
                "enemyOverrides", EnemyOverridesOf(wave),
                "waveId", wave?.templateId,
                // 全量模拟：空波次也把战斗跑满时限，玩家可以用测试指令现场刷怪；正式局保持自动结束。
                "autoFinish", !m.Dev);
        }

        // ---- COMBAT 阶段的收尾（combat.js 262–303） -----------------------------------------------------------------

        /// <summary>`lastResults` 的缺省条目（这块场地的战报里没有这位玩家时）。</summary>
        public static Dictionary<string, object> EmptyPlayerResult()
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killed"] = 0.0, ["total"] = 0.0,
                ["leaked"] = new List<object>(), ["perfect"] = true,
                ["layerGains"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["coins"] = 0.0, ["damageDealt"] = 0.0,
                ["unitsEnd"] = new List<object>(), ["unitStats"] = new List<object>(),
            };

        static string JsStr(object v)
            => v == null ? "null" : v is string s ? s
            : v is bool b ? (b ? "true" : "false")
            : Convert.ToString(v, CultureInfo.InvariantCulture);

        static string JsStrOrEmpty(object v)
            => v == null ? "" : v is string s ? s
            : v is bool b ? (b ? "true" : "false")
            : Convert.ToString(v, CultureInfo.InvariantCulture);

        /// <summary>
        /// 一块场地的内容 / 引擎错误并进诊断表：`simErrors` 加上战报的 errors 计数；`battle.errors` 逐条按
        /// `label|who|message` 去重（最多 500 条），每出现一次 battles / count 各加一。
        /// </summary>
        public static void CollectSimErrors(MatchSimErrorState st, MatchCombatField f,
            Dictionary<string, object> res)
        {
            if (st == null) return;
            double n = res != null ? MatchBoard.JsNumber(Get(res, "errors")) : double.NaN;
            st.total += double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
            var list = f?.battle?.Errors;
            if (list == null) return;
            foreach (var e in list)
            {
                if (e == null) continue;
                string label = JsStr(Get(e, "label"));
                string who = JsStrOrEmpty(Get(e, "who"));
                string message = JsStr(Get(e, "message"));
                string key = label + "|" + who + "|" + message;
                if (!st.log.TryGetValue(key, out var rec))
                {
                    if (st.log.Count >= 500) continue;
                    var stack = Get(e, "stack");
                    rec = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["label"] = label,
                        ["who"] = who,
                        ["message"] = message,
                        ["stack"] = Json.Truthy(stack) ? JsStr(stack) : null,
                        ["battles"] = 0.0,
                        ["count"] = 0.0,
                    };
                    st.log[key] = rec;
                }
                rec["battles"] = Json.Num(rec["battles"]) + 1;
                rec["count"] = Json.Num(rec["count"]) + 1;
            }
        }

        /// <summary>`combatDone(runner)`：每块场地的结果都好了。</summary>
        public static void CombatDone(IMatchCombatFinishHost m, Func<MatchCombatField, Dictionary<string, object>> resultOf)
            => FinishCombat(m, resultOf);

        /// <summary>
        /// 每块普通场地都有结果了：记 lastResults（含本场达到的层数与战斗标记），清 live / deadline，
        /// 广播公开帧，COMBAT_END 之后走联防或结算。
        /// </summary>
        public static void FinishCombat(IMatchCombatFinishHost m,
            Func<MatchCombatField, Dictionary<string, object>> resultOf)
        {
            if (m.Phase != Phase.COMBAT) return;
            m.StopClientCombat();
            var results = m.LastResults ?? new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var f in m.Fields)
            {
                var res = resultOf(f);
                CollectSimErrors(m.SimErrors, f, res);
                foreach (var pid in f.players)
                {
                    var pp = Json.Get(res, "perPlayer") is Dictionary<string, object> per
                        ? Get(per, pid) as Dictionary<string, object> : null;
                    results[pid] = pp ?? EmptyPlayerResult();
                    m.Players.TryGetValue(pid, out var ps);
                    // 本场被打掉的“模拟宝藏”从标记里除名（0.4 reconcileCommandChests）
                    if (ps != null)
                    {
                        MatchBandCommands.ReconcileCommandChests(ps, pp);
                        MatchCommon.ApplyTempLayers(m.Gd, ps, pp);
                        ps.Dirty();
                    }
                    // 视图在 settle 之前就显示本场打到的层数
                    if (ps != null && Json.Get(pp, "layerGains") is Dictionary<string, object> gains && gains.Count > 0)
                    {
                        var g = new Dictionary<string, double>(StringComparer.Ordinal);
                        foreach (var kv in gains) g[kv.Key] = Json.Num(kv.Value);
                        ps.pendingLayerGains = g;
                        ps.Dirty();
                    }
                }
            }
            m.LastResults = results;
            foreach (var f in m.Fields) f.live = false;
            m.Deadline = 0;
            m.MarkPublic();
            m.Later(m.Scaled(Json.Num(MatchCommon.DELAYS["COMBAT_END"])), () => AfterCombat(m));
        }

        /// <summary>COMBAT_END 之后：联防或 SETTLE（中途退出的人既不当帮手，也不算要重进的漏怪）。</summary>
        public static void AfterCombat(IMatchCombatFinishHost m)
        {
            if (m.Phase != Phase.COMBAT) return;
            var plan = MatchUnite.PlanUnite(m.Gd, m.IsSolo, m.AlivePlayers(), m.LastResults);
            if (plan != null) m.StartUnite(plan);
            else m.Settle(null, null);
        }

        // ---- 开战（combat.js 18–36 / 197–211 / 245–262） -----------------------------------------------------------

        /// <summary>
        /// 造一场战斗：`battleOptsFromMatch` 的选项 + 房间规则的 `morphBattleOpt` 叠上去（预览再补 `logger:{}` /
        /// `quiet:true`）；构造抛错时记错误并换 `DeadBattle`（预览不记）。
        /// </summary>
        public static IMatchSimBattle NewBattle(Dictionary<string, object> owner, Dictionary<string, object> opts,
            object rules, bool preview, Action<string, Exception> reportError,
            Func<Dictionary<string, object>, IMatchSimBattle> createBattle = null)
        {
            // 0.4 combat.js newBattle：resourceNumbers / data / content / logger，再叠调用方 opts 与房间规则的
            // morphBattleOpt（不再有 battleOpts.js 的 kits / bossHitLimit / morphPairing 装配）
            var full = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["resourceNumbers"] = !preview,
                ["data"] = Get(owner, "ds"),
                ["content"] = Get(owner, "battleContent"),
                ["logger"] = Get(owner, "log"),
            };
            if (opts != null) foreach (var kv in opts) full[kv.Key] = kv.Value;
            var morph = Rules.MorphBattleOpt(rules);
            if (morph != null) foreach (var kv in morph) full[kv.Key] = kv.Value;
            if (preview)
            {
                full["logger"] = new Dictionary<string, object>(StringComparer.Ordinal);
                full["quiet"] = true;
            }
            try
            {
                // `installServerOperatorTraits(data)`：对局宿主开战前把这份数据的 operatorTrait 表装上（构造期就要用）
                var ds = SimData.ToDataSource(Get(full, "data"));
                if (ds?.source != null)
                {
                    var traitTable = OperatorTraits.TraitTable(ds.source);
                    // JS 侧装的是模块级注册表，不会在 opts 上留键；这里只在确有特质记录时补这一格
                    if (traitTable.Count > 0) full["operatorTraits"] = traitTable;
                }
                if (createBattle != null) return createBattle(full);
                return Spec.CreateBattleFromSpec(full, Get(full, "data"), full);
            }
            catch (Exception e)
            {
                if (!preview)
                    reportError?.Invoke("battle " + (Get(opts, "fieldId") ?? "") + " construct", e);
                return new MatchDeadBattle(full, "forced");
            }
        }

        /// <summary>`_normalBattle(ps)`：按这位棋手的普通场地选项造一场。</summary>
        public static IMatchSimBattle NormalBattle(IMatchCombatStartHost m, MatchPlayerState ps,
            Func<Dictionary<string, object>, IMatchSimBattle> createBattle = null)
            => NewBattle(m.BattleOptsOwner, NormalOpts(m, ps), m.Rules, false, m.ReportError, createBattle);

        /// <summary>
        /// COMBAT 开战（服务端跑）：每位（组）棋手一块普通场地、各自的选项造战斗，时限挂到场地时钟上，
        /// 默认观战 + 广播后交给 `FieldRunner` 同拍推进；全部结束回调 `combatDone`。
        /// </summary>
        public static void StartCombat(IMatchCombatStartHost m,
            Func<Dictionary<string, object>, IMatchSimBattle> createBattle = null)
        {
            if (m.ClientCombat) throw new NotSupportedException("client-side combat start belongs to the next batch");
            Console.WriteLine("[dbg-combat] server battle start");
            m.Phase = Phase.COMBAT;
            var alive = m.AlivePlayers();
            m.LastResults = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var fields = new List<RunnerField>();
            foreach (var ps in alive)
            {
                var opts = NormalOpts(m, ps);
                var battle = NewBattle(m.BattleOptsOwner, opts, m.Rules, false, m.ReportError, createBattle);
                fields.Add(new RunnerField
                {
                    fieldId = "n:" + ps.playerId, kind = "normal",
                    players = new List<string> { ps.playerId }, battle = battle, live = true,
                });
            }
            m.RuntimeFields = fields;
            double limit = m.Wave != null ? m.Wave.timeLimit : 60;
            m.Deadline = m.InstantScheduler ? 0 : m.Now() + Math.Floor((limit / m.GameSpeed) * 1000 + 0.5);
            m.DefaultWatch();
            m.MarkPublic();
            var runner = new MatchFieldRunner(m.RunnerHost, fields, null, r => m.CombatDone(r));
            m.RuntimeRunner = runner;
            runner.Start();
        }

        /// <summary>`combatDone(runner)`：把 runner 的战果读面接给 `_finishCombat`。</summary>
        public static void CombatDone(IMatchCombatFinishHost m, MatchFieldRunner runner)
            => FinishCombat(m, f => runner.ResultOf(new RunnerField
            {
                fieldId = f.fieldId, kind = f.kind, players = f.players, battle = (IMatchSimBattle)f.battle,
            }));


        /// <summary>
        /// COMBAT 开战（客户端跑）：每组成一块客户端场地（`_ccField` 的 JSON spec），把授权分派出去，
        /// 参战真人各自看自己的场地；阵亡 / 观战座在没有自己的场地时跟一块可看的场地。
        /// </summary>
        public static void StartCombatClient(IMatchCombatClientStartHost m)
        {
            Console.WriteLine("[dbg-combat] client battle start");
            m.Phase = Phase.COMBAT;
            m.LastResults = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            m.ClearWatchers();
            var fields = new List<Dictionary<string, object>>();
            foreach (var ps in m.AlivePlayers())
                fields.Add(MatchClientCombat.CcField(m, "n:" + ps.playerId, "normal",
                    new List<string> { ps.playerId }, NormalOpts(m, ps)));
            double limit = m.Wave != null ? m.Wave.timeLimit : 60;
            m.Deadline = m.InstantScheduler ? 0 : m.Now() + Math.Floor((limit / m.GameSpeed) * 1000 + 0.5);
            MatchClientCombat.Launch(m, fields);
            foreach (var f in fields)
            {
                foreach (var pid in (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>())
                {
                    if (m.Players == null || !m.Players.TryGetValue(pid, out var ps)
                        || ps == null || ps.isBot || ps.left) continue;
                    m.SetWatcher(pid, Get(f, "fieldId") as string);
                    MatchClientCombat.SendStart(m, pid, f);
                }
            }
            var first = fields.FirstOrDefault(f => Equals(Get(f, "mode"), "client")) ?? fields.FirstOrDefault();
            if (first != null)
            {
                foreach (var ps in m.Viewers())
                {
                    if (ps == null || ps.alive || m.HasWatcher(ps.playerId)) continue;
                    string fid = m.WatchTargetFieldId(ps, fields) ?? Get(first, "fieldId") as string;
                    m.SetWatcher(ps.playerId, fid);
                    var target = fields.FirstOrDefault(f => Equals(Get(f, "fieldId"), fid)) ?? first;
                    MatchClientCombat.SendStart(m, ps.playerId, target, true);
                }
            }
            m.MarkPublic();
        }
    }
}


