// Stronghold.Sim / Match/MatchBossRounds.cs
//
// 逐行移植自原工程 server/match/match/bossRounds.js 的**首领血池记账 / 队伍 LP / 加时抽血 / LP 份额合并**部分
// （第 581 批）：
//   * `_devBossOverride(bossId)` / `_bossPoolHp(bossId, aliveCount)` / `_bossEnemyOverrides(base, bossId)`；
//   * `_bossDmgBudget(f)` / `_bossLpBudget(f)`——场地时钟上的可信度预算（5 游戏秒清空整池；10 + 1/游戏秒的 LP）；
//   * `_creditBoss(f, cum, by)` / `_creditLp(f, amount, cumulative)`——按预算累计记账，超出部分等后续报告 / Boss 时钟；
//   * `_noteLeaksBy(f, by)` / `_bossLeaksAgree(f, res, pid)`——授权人上报的逐人 LP 分摊与战果对账；
//   * `_bossLeak(enemy)` / `_teamLpLoss(amount)` / `_bossLazyPublic()` / `_bossPublic()`——队伍 LP 的扣除与 1 Hz 刷新；
//   * `_applyOvertime(gt)` / `_syncTeamLp()`——加时抽血与合并后 LP 的最大余数分摊。
// 战场构造 / `_bossHandover` / `_finishFinal` 等运行时管线留给后续批次。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一条共享首领血池：普通 `SharedBossPool` 或通道池适配器 `ChannelBossPool`。</summary>
    public interface IMatchBossPool
    {
        double Hp { get; }
        double MaxHp { get; }
        Dictionary<string, double> ByPlayer { get; }
        double Damage(string playerId, double amount);
        /// <summary>`bossPool.ops`：首领伤害的逐干员份额（0.4 leaderRank；首领回合开始时重置）。</summary>
        Dictionary<string, LeaderPoolRow> Ops { get; }
    }

    /// <summary>`bossRounds.js` 的记账部分要读的一局。</summary>
    public interface IMatchBossRoundsHost
    {
        IMatchGameData Gd { get; }
        /// <summary>`this._fieldElapsed(f)`。</summary>
        double FieldElapsed(Dictionary<string, object> f);
        IMatchBossPool BossPool { get; set; }
        /// <summary>`this._finalEnding`。</summary>
        string FinalEnding { get; set; }
        double? TeamLp { get; set; }
        bool ClientCombat { get; }
        string Phase { get; set; }
        List<Dictionary<string, object>> Fields { get; set; }
        bool Disposed { get; }
        bool Ended { get; }
        /// <summary>`this._bossPubTimer` / `this._bossPubAt`。</summary>
        object BossPubTimer { get; set; }
        double BossPubAt { get; set; }
        /// <summary>`this.overtimeApplied` / `this.bossOvertimeStartReal`。</summary>
        double OvertimeApplied { get; set; }
        double OvertimeStartReal { get; set; }
        double Now();
        object Later(double delayMs, Action action);
        void BossPublic();
        void SyncTeamLp();
        void MarkPublic();
        /// <summary>`this.alivePlayers()`（`_syncTeamLp` 的分摊对象）。</summary>
        List<MatchPlayerState> AlivePlayers();
    }

    /// <summary>`_bossServerRun` / `_bossHandover` 要读的一局（在记账之上补服务端跑与接管）。</summary>
    public interface IMatchBossRunHost : IMatchBossRoundsHost
    {
        IMatchFieldRunnerHost RunnerHost { get; }
        string RoomCode { get; }
        /// <summary>`this.sched.virtual`（虚拟时间下快进一次跑完）。</summary>
        bool VirtualScheduler { get; }
        /// <summary>`this.pacer`。</summary>
        MatchHeadlessPacer Pacer { get; set; }
        /// <summary>`this._authorityFor(f, exclude)`。</summary>
        string AuthorityFor(Dictionary<string, object> f, string exclude);
        void SendTo(string playerId, Dictionary<string, object> payload);
        /// <summary>`this._sendStart(pid, f)`。</summary>
        void SendStart(string playerId, Dictionary<string, object> f);
        void RunOnServer(Dictionary<string, object> f, string why);
        /// <summary>`this._specBattle(spec, { sharedBoss })`。</summary>
        IMatchSimBattle SpecBattle(Dictionary<string, object> spec, object sharedBoss);
        /// <summary>把这场战斗的 `enemyLeak` / `lpLoss` 接到 `_creditLp`（引擎钩子接线由宿主实现）。</summary>
        void HookBossLeaks(Dictionary<string, object> f, IMatchSimBattle battle);
        void FieldDone(Dictionary<string, object> f);
        void CheckFinalEnd();
        void ReportError(string label, Exception e);
    }

    /// <summary>`_broadcastPool` 要读的一局。</summary>
    public interface IMatchPoolBroadcastHost : IMatchBossRoundsHost
    {
        /// <summary>`this._lastPoolAt` / `this._poolTimer` / `this._lastPoolKey`。</summary>
        double LastPoolAt { get; set; }
        object PoolTimer { get; set; }
        string LastPoolKey { get; set; }
        void Broadcast(Dictionary<string, object> msg);
    }

    /// <summary>`_bossClockTick` / `_checkFinalEnd` / `_endFinal` 要读的一局。</summary>
    public interface IMatchBossFinalEndHost : IMatchBossRunHost, IMatchPoolBroadcastHost
    {
        /// <summary>`this._bossClock` / `this._bossClockOn`。</summary>
        object BossClock { get; set; }
        bool BossClockOn { get; set; }
        bool Paused { get; }
        double GameSpeed { get; }
        double BossStartAt { get; set; }
        /// <summary>`this.watchers.clear()`。</summary>
        void ClearWatchers();
        /// <summary>`this.scaled(ms)`。</summary>
        double Scaled(double ms);
        /// <summary>`this._humansShowing(f)`。</summary>
        List<string> HumansShowing(Dictionary<string, object> f);
        void LogInfo(string message);
    }

    /// <summary>`_bossTick` 要读的一局（场地主时钟的每拍回调）。</summary>
    public interface IMatchBossTickHost : IMatchPoolBroadcastHost
    {
        void Flush();
    }

    /// <summary>`_bossTick` 读的场地主时钟（JS 的 `runner`）。</summary>
    public interface IMatchBossTickRunner
    {
        double Time { get; }
        int Ticks { get; }
        void ForceAllPublic(string reason = "forced");
    }

    /// <summary>`_finishFinal` / `devNextRoundAfterBoss` 要读的一局。</summary>
    public interface IMatchBossFinishHost : IMatchBossFinalEndHost
    {
        Dictionary<string, MatchPlayerState> Players { get; }
        Dictionary<string, Dictionary<string, object>> LastResults { get; set; }
        string HiddenBossId { get; }
        double HiddenLayerSum { get; }
        bool HiddenReached { get; set; }
        int Round { get; }
        double Deadline { get; set; }
        double OvertimeAt { get; set; }
        /// <summary>`this.runner`（结束时清空）。</summary>
        object Runner { get; set; }
        /// <summary>`this.bossWaves` / `this.bossPairs`（开发者模式的下回合清场）。</summary>
        object BossWaves { get; set; }
        object BossPairs { get; set; }
        void StopClientCombat();
        void CollectSimErrors(Dictionary<string, object> f, Dictionary<string, object> res);
        void CharDamageTickers(MatchPlayerState ps, Dictionary<string, object> pp);
        void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
        void TickerText(string text, int priority);
        void Finish(Dictionary<string, object> result);
        void StartRound(int round);
    }

    public static partial class MatchBossRounds
    {
        /// <summary>`b.pool` 广播的最小间隔（毫秒）。</summary>
        public const double POOL_MIN_GAP_MS = 250;
        /// <summary>客户端战斗下 Boss 的 `m.public` 刷新间隔（毫秒）。</summary>
        public const double BOSS_PUBLIC_MS = 1000;
        /// <summary>首领战战果等待的宽限（毫秒）。</summary>
        public const double BOSS_RESULT_GRACE_MS = 6000;
        /// <summary>整条血池至少要打满这么多游戏秒（可信度预算）。</summary>
        public const double BOSS_MIN_CLEAR_GS = 5;
        public const double BOSS_LP_BURST = 10;
        public const double BOSS_LP_PER_GS = 1;

        static object Get(object o, string k) => KitShared.Get(o, k);

        static double NumOr(object v, double dfl)
        {
            double n = MatchBoard.JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? dfl : n;
        }

        static bool Finite(object v)
        {
            double n = MatchBoard.JsNumber(v);
            return !double.IsNaN(n) && !double.IsInfinity(n);
        }

        static double JsRound(double x) => Math.Floor(x + 0.5);

        /// <summary>首领共享血池上限：官方 `bossPoolHp`。</summary>
        public static double BossPoolHpFor(IMatchGameData gd, string bossId, double aliveCount)
        {
            return MatchFinalAssault.BossPoolHp(gd, bossId, aliveCount);
        }

        /// <summary>这块场地的客户端报告到此刻最多能记多少共享血池伤害（服务端场地时钟）。</summary>
        public static double BossDmgBudget(IMatchBossPool pool, double elapsed)
            => pool != null ? (pool.MaxHp * elapsed) / BOSS_MIN_CLEAR_GS : 0;

        /// <summary>这块场地的客户端报告到此刻最多能扣多少队伍 LP。</summary>
        public static double BossLpBudget(double elapsed) => BOSS_LP_BURST + BOSS_LP_PER_GS * elapsed;

        /// <summary>
        /// 首领场地的共享血池伤害（客户端按累计值报告，`by` 是逐人分摊）：按场地时钟的可信度预算记账，
        /// 超出的部分留给后续报告 / Boss 时钟（记在 `bossReported` 里）。
        /// </summary>
        public static void CreditBoss(IMatchBossRoundsHost m, Dictionary<string, object> f, object cum, object by, object ops = null)
        {
            var pool = m.BossPool;
            double reported = MatchBoard.JsNumber(cum);
            // 队伍 LP 先见底：那一刻已经判负，之后再报的伤害都不算
            if (pool == null || double.IsNaN(reported) || double.IsInfinity(reported) || m.FinalEnding == "forced") return;
            var prevRep = Get(f, "bossReported") as Dictionary<string, object>;
            var opsList = ops as List<object>;
            bool newer = prevRep == null || reported > NumOr(Get(prevRep, "cum"), 0);
            if (newer)
            {
                object nextOps = opsList != null
                    ? LeaderRank.ToObjects(LeaderRank.CleanLeaderOps(opsList))
                    : (prevRep != null && Get(prevRep, "ops") is List<object> keep ? keep : null);
                f["bossReported"] = KitShared.M("cum", reported,
                    "by", by is Dictionary<string, object> byd
                        ? new Dictionary<string, object>(byd, StringComparer.Ordinal) : null,
                    "ops", nextOps);
            }
            else if (opsList != null && prevRep != null)
            {
                prevRep["ops"] = LeaderRank.ToObjects(LeaderRank.CleanLeaderOps(opsList));
            }
            var repNow = Get(f, "bossReported") as Dictionary<string, object>;
            f["opsReport"] = repNow != null && Get(repNow, "ops") is List<object> opsNow ? opsNow : null;
            double c = Math.Min(reported, BossDmgBudget(pool, m.FieldElapsed(f)));
            double acked = NumOr(Get(f, "bossAcked"), 0);
            if (!(c > acked))
            {
                SyncLeaderOps(pool, f);
                return;
            }
            double delta = c - acked;
            f["bossAcked"] = c;
            var bossBy = Get(f, "bossBy") as Dictionary<string, object>;
            if (bossBy == null) { bossBy = new Dictionary<string, object>(StringComparer.Ordinal); f["bossBy"] = bossBy; }
            var byMap = by as Dictionary<string, object>;
            double attributed = 0;
            if (byMap != null)
            {
                foreach (var pid in (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>())
                {
                    double v = MatchBoard.JsNumber(Get(byMap, pid));
                    double prev = NumOr(Get(bossBy, pid), 0);
                    if (double.IsNaN(v) || double.IsInfinity(v) || v <= prev) continue;
                    double d = Math.Min(delta - attributed, v - prev);
                    if (d > 0)
                    {
                        bossBy[pid] = prev + d;
                        pool.Damage(pid, d);
                        attributed += d;
                    }
                }
            }
            if (delta - attributed > 0)
            {
                var players = (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();
                string pid = by != null ? null : (players.Count > 0 ? players[0] : null);
                if (pid != null) bossBy[pid] = NumOr(Get(bossBy, pid), 0) + (delta - attributed);
                pool.Damage(pid, delta - attributed);
            }
            SyncLeaderOps(pool, f);
        }

        /// <summary>`_syncLeaderOps(f)`：把这块场地的逐干员份额并进池（没有 ops 表 / 已经强制结束时什么都不做）。</summary>
        static void SyncLeaderOps(IMatchBossPool pool, Dictionary<string, object> f)
        {
            if (f == null || pool == null || pool.Ops == null) return;
            LeaderRank.SyncFieldLeaderOps(pool.Ops, f);
        }

        /// <summary>`_leaderTopView()`：把各场地的份额折叠进来后取前 3（座位号用于并列）。</summary>
        public static List<Dictionary<string, object>> LeaderTopView(IMatchBossPool pool, IEnumerable<MatchPlayerState> players)
        {
            var seats = new Dictionary<string, double>(StringComparer.Ordinal);
            if (players != null)
                foreach (var ps in players)
                    seats[ps.playerId] = ps.seat;
            return LeaderRank.LeaderTopRows(pool?.Ops, pid => seats.TryGetValue(pid, out var s) ? s : 1e9);
        }

        /// <summary>首领场地的 LP 成本（漏怪 × lpr + 领袖的扣血）：`cumulative` 是客户端的累计值，否则是服务端跑的增量。</summary>
        public static void CreditLp(IMatchBossRoundsHost m, Dictionary<string, object> f, object amount, bool cumulative)
        {
            double n = MatchBoard.JsNumber(amount);
            if (double.IsNaN(n) || double.IsInfinity(n) || n <= 0) return;
            if (cumulative)
            {
                if (n > NumOr(Get(f, "lpReported"), 0)) f["lpReported"] = n;
                n = Math.Min(n, BossLpBudget(m.FieldElapsed(f)));
                double acked = NumOr(Get(f, "lpAcked"), 0);
                if (n <= acked) return;
                f["lpAcked"] = n;
                TeamLpLoss(m, n - acked);
                return;
            }
            double before = NumOr(Get(f, "lpCum"), 0);
            f["lpCum"] = before + n;
            double credit = Math.Max(0, before + n - Math.Max(before, NumOr(Get(f, "lpAcked"), 0)));
            if (credit > 0) TeamLpLoss(m, credit);
        }

        /// <summary>授权人上报的逐人 LP 分摊（`b.progress` 的 `leaksBy`，取每人见过的最大值）。</summary>
        public static void NoteLeaksBy(Dictionary<string, object> f, object by)
        {
            if (!(by is Dictionary<string, object> byMap)) return;
            var leaksBy = Get(f, "leaksBy") as Dictionary<string, object>;
            if (leaksBy == null) { leaksBy = new Dictionary<string, object>(StringComparer.Ordinal); f["leaksBy"] = leaksBy; }
            foreach (var pid in (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>())
            {
                double v = MatchBoard.JsNumber(Get(byMap, pid));
                if (Finite(v) && v > NumOr(Get(leaksBy, pid), 0)) leaksBy[pid] = v;
            }
        }

        /// <summary>
        /// Boss 场地的战果能不能在完美赏金之前被相信：只对客户端战果有约束——它上报过的 LP 必须拆进玩家自己的漏怪
        /// （`leaksBy`），且该玩家漏怪列表里的 LP 不少于上报给他的那份。
        /// </summary>
        public static bool BossLeaksAgree(Dictionary<string, object> f, Dictionary<string, object> res, string pid)
        {
            if (!Json.Truthy(Get(f, "cc")) || !Equals(Get(f, "resultSource"), "client")) return true;
            if (NumOr(Get(f, "lpReported"), 0) > 1e-9 && Get(f, "leaksBy") == null) return false;
            var pp = Get(Get(res, "perPlayer") as Dictionary<string, object>, pid) as Dictionary<string, object>;
            double shown = 0;
            foreach (var lo in Get(pp, "leaked") as List<object> ?? new List<object>())
            {
                double lpr = Get(lo, "lpr") is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= 0 ? d : 1;
                shown += lpr;
            }
            var leaksBy = Get(f, "leaksBy") as Dictionary<string, object>;
            return shown + 1e-6 >= NumOr(Get(leaksBy, pid), 0);
        }

        /// <summary>首领场地漏了一只敌人：按 `lpr`（缺省 1）扣队伍 LP。</summary>
        public static void BossLeak(IMatchBossRoundsHost m, Dictionary<string, object> enemy)
        {
            if (enemy == null || m.TeamLp == null) return;
            double lpr = Get(enemy, "lpr") is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= 0 ? d : 1;
            TeamLpLoss(m, lpr);
        }

        /// <summary>扣队伍 LP：客户端战斗的 Boss 阶段走 1 Hz 的延迟刷新，其余立刻同步逐人份额并广播。</summary>
        public static void TeamLpLoss(IMatchBossRoundsHost m, object amount)
        {
            double n = MatchBoard.JsNumber(amount);
            if (m.TeamLp == null || double.IsNaN(n) || double.IsInfinity(n) || !(n > 0)) return;
            m.TeamLp = Math.Max(0, m.TeamLp.Value - n);
            if (BossLazyPublic(m)) { m.BossPublic(); return; }
            m.SyncTeamLp();
            m.MarkPublic();
        }

        /// <summary>客户端战斗的 Boss 回合：`m.public` / 逐人 LP 份额走约 1 Hz 的刷新。</summary>
        public static bool BossLazyPublic(IMatchBossRoundsHost m)
            => m.ClientCombat && (m.Phase == Phase.FINAL_ASSAULT || m.Phase == Phase.HIDDEN_CORE)
               && (m.Fields ?? new List<Dictionary<string, object>>()).Any(f => Json.Truthy(Get(f, "cc")));

        /// <summary>节流的（1 秒）Boss 回合刷新：合并后的队伍 LP 写回逐人份额后再广播。</summary>
        public static void BossPublic(IMatchBossRoundsHost m)
        {
            if (m.BossPubTimer != null || m.Disposed || m.Ended) return;
            double wait = Math.Max(0, BOSS_PUBLIC_MS - (m.Now() - m.BossPubAt));
            m.BossPubTimer = m.Later(wait, () =>
            {
                m.BossPubTimer = null;
                m.BossPubAt = m.Now();
                m.SyncTeamLp();
                m.MarkPublic();
            });
        }

        /// <summary>加时抽血（`gt` 游戏秒）：从 `bossOvertimeStartReal` 起每真实秒扣 1 点队伍 LP。</summary>
        public static void ApplyOvertime(IMatchBossRoundsHost m, double gt)
        {
            double due = m.Gd.BossOvertimeDue(gt, m.OvertimeStartReal);
            if (due > m.OvertimeApplied)
            {
                double loss = due - m.OvertimeApplied;
                m.OvertimeApplied = due;
                TeamLpLoss(m, loss);
            }
        }

        /// <summary>接管时每拍最多补多少步（真实宿主把快进铺到后续拍上）。</summary>
        public const int CATCHUP_TICKS_PER_INTERVAL = 240;

        /// <summary>
        /// 服务端跑一块 Boss 场地（没有客户端可用了）：用 `CreditPool` 只记客户端没报过的部分，交给 `HeadlessPacer`
        /// 实时推进；结束（或超时）时把战果写成服务端来源并 `_fieldDone`。接管的场地先把快进铺到场地时钟。
        /// </summary>
        public static void BossServerRun(IMatchBossRunHost m, Dictionary<string, object> f)
        {
            var ackedBy = Get(f, "bossBy") as Dictionary<string, object>;
            var ackedMap = new Dictionary<string, double>(StringComparer.Ordinal);
            if (ackedBy != null)
                foreach (var kv in ackedBy) ackedMap[kv.Key] = NumOr(kv.Value, 0);
            var credit = new MatchFinalAssault.CreditPool(m.BossPool, NumOr(Get(f, "bossAcked"), 0), ackedMap);
            var battle = m.SpecBattle(Get(f, "spec") as Dictionary<string, object>, credit);
            f["battle"] = battle;
            f["credit"] = credit;
            f["lpCum"] = 0.0;
            m.HookBossLeaks(f, battle);
            if (m.Pacer == null) m.Pacer = new MatchHeadlessPacer(m.RunnerHost);
            var entry = new PacerEntry
            {
                battle = battle,
                onDone = e =>
                {
                    if (Json.Truthy(Get(f, "done"))) return;
                    Dictionary<string, object> res = null;
                    try { res = battle.Result(); }
                    catch (Exception err) { m.ReportError("boss result", err); }
                    f["result"] = res != null && Get(res, "perPlayer") != null
                        ? res
                        : MatchFields.SyntheticResult(
                            (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList(),
                            Get(f, "bossBy") as Dictionary<string, object>);
                    f["resultSource"] = "server";
                    m.FieldDone(f);
                    m.CheckFinalEnd();
                },
                onTick = e => m.CheckFinalEnd(),
            };
            m.Pacer.Add(entry);
            double gt = m.FieldElapsed(f);
            // 快进到场地时钟：虚拟时间一次跑完，真实宿主把它铺到后续拍上
            if (gt > 0 && !entry.done)
                m.Pacer.SkipTo(entry, gt, m.VirtualScheduler
                    ? double.PositiveInfinity : CATCHUP_TICKS_PER_INTERVAL);
        }

        /// <summary>
        /// Boss 场地的授权人离开 / 失联 / 报了不可信的战果：把场地交给搭档（已经在跑的副本），没有搭档再交服务端；
        /// `demote` 时这个人再也不会成为这块场地的授权人。
        /// </summary>
        public static void BossHandover(IMatchBossRunHost m, Dictionary<string, object> f, string why,
            bool demote = false)
        {
            if (Json.Truthy(Get(f, "done")) || !Equals(Get(f, "mode"), "client")
                || Get(f, "heldResult") != null) return;   // 挂起的 cleared 战果已经在手：没有要跑的了
            string prev = Get(f, "authority") as string;
            if (demote && prev != null)
                (Get(f, "demoted") as HashSet<string>)?.Add(prev);
            string next = m.AuthorityFor(f, prev);
            if (next != null)
            {
                f["authority"] = next;
                f["lastProgressAt"] = m.Now();
                if (prev != null)
                    m.SendTo(prev, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["t"] = "b.end", ["battleId"] = Get(f, "battleId"), ["fieldId"] = Get(f, "fieldId"),
                        ["reason"] = "takeover",
                    });
                m.SendStart(next, f);
                return;
            }
            m.RunOnServer(f, why);
        }

        /// <summary>
        /// 合并后的队伍 LP 按各自带入的份额（`lpAtFinal`，最大余数、平手按座位）写回存活玩家，
        /// 让 `m.public` / `m.private` / `m.result` 不显示开战前的 LP。
        /// </summary>
        public static void SyncTeamLp(IMatchBossRoundsHost m)
        {
            if (m.TeamLp == null) return;
            var alive = (m.AlivePlayers() ?? new List<MatchPlayerState>())
                .Where(p => p != null && p.lpAtFinal != null).ToList();
            if (alive.Count == 0) return;
            double total = Math.Max(0, JsRound(m.TeamLp.Value));
            double baseSum = 0;
            foreach (var p in alive) baseSum += Math.Max(0, p.lpAtFinal.Value);
            var rows = new List<(MatchPlayerState p, double n, double frac)>();
            foreach (var p in alive)
            {
                double v = baseSum > 0 ? (total * Math.Max(0, p.lpAtFinal.Value)) / baseSum : total / alive.Count;
                double n = Math.Floor(v + 1e-9);
                rows.Add((p, n, v - n));
            }
            double left = total - rows.Sum(r => r.n);
            var order = Enumerable.Range(0, rows.Count)
                .OrderByDescending(i => rows[i].frac).ThenBy(i => rows[i].p.seat).ToList();
            foreach (var i in order)
            {
                if (left <= 0) break;
                var r = rows[i];
                rows[i] = (r.p, r.n + 1, r.frac);
                left--;
            }
            foreach (var r in rows)
                if (r.p.lp != r.n) { r.p.lp = r.n; r.p.Dirty(); }
        }

        static List<string> PlayersOf(Dictionary<string, object> f)
            => (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();

        /// <summary>
        /// 客户端战斗的 Boss 时钟（每 250 ms）：记下被预算压住的报告、把失联的场地交棒、检查收尾、广播 `b.pool`，
        /// 还有场地在跑就再挂一拍。
        /// </summary>
        public static void BossClockTick(IMatchBossFinalEndHost m)
        {
            m.BossClock = null;
            if (m.Phase != Phase.FINAL_ASSAULT && m.Phase != Phase.HIDDEN_CORE) return;
            if (m.Paused) return;   // 由 _resume 重新挂上
            double now = m.Now();
            ApplyOvertime(m, ((now - m.BossStartAt) / 1000) * m.GameSpeed);
            foreach (var f in m.Fields ?? new List<Dictionary<string, object>>())
            {
                bool cc = Json.Truthy(Get(f, "cc"));
                bool done = Json.Truthy(Get(f, "done"));
                bool client = Equals(Get(f, "mode"), "client");
                // 被可信度预算压住的报告随场地时钟推进补记
                if (cc && !done && client)
                {
                    var rep = Get(f, "bossReported") as Dictionary<string, object>;
                    if (rep != null && NumOr(Get(rep, "cum"), 0) > NumOr(Get(f, "bossAcked"), 0))
                        CreditBoss(m, f, Get(rep, "cum"), Get(rep, "by"));
                    if (NumOr(Get(f, "lpReported"), 0) > NumOr(Get(f, "lpAcked"), 0))
                        CreditLp(m, f, Get(f, "lpReported"), true);
                }
                if (cc && !done && client && Get(f, "heldResult") == null
                    && now - MatchBoard.JsNumber(Get(f, "lastProgressAt")) > MatchFields.BOSS_SILENCE_MS)
                {
                    m.LogInfo($"[match {m.RoomCode}] {Get(f, "fieldId")}: no progress from {Get(f, "authority")} — handing the field over");
                    BossHandover(m, f, "silent");
                }
            }
            CheckFinalEnd(m);
            BroadcastPool(m, false);
            if ((m.Fields ?? new List<Dictionary<string, object>>())
                .Any(f => Json.Truthy(Get(f, "cc")) && !Json.Truthy(Get(f, "done"))))
                m.BossClock = m.Later(MatchCommon.BOSS_CLOCK_MS, () => BossClockTick(m));
            else m.BossClockOn = false;
        }

        /// <summary>血池见底 → 胜利；队伍 LP 归零 → 失败：结束每一块首领场地。</summary>
        public static void CheckFinalEnd(IMatchBossFinalEndHost m)
        {
            if (!string.IsNullOrEmpty(m.FinalEnding) || m.BossPool == null) return;
            if (!(m.Fields ?? new List<Dictionary<string, object>>()).Any(f => Json.Truthy(Get(f, "cc")))) return;
            if (m.Phase != Phase.FINAL_ASSAULT && m.Phase != Phase.HIDDEN_CORE) return;
            if (m.BossPool.Hp <= 0) EndFinal(m, "cleared");
            else if (m.TeamLp != null && m.TeamLp.Value <= 0) EndFinal(m, "forced");
        }

        /// <summary>
        /// 客户端战斗下的收尾：先广播血池，再逐块场地结束——服务端跑的当场取战果；客户端跑的要么用手上挂起的
        /// `cleared` 战果，要么等宽限时间后用替换战果交差。
        /// </summary>
        public static void EndFinal(IMatchBossFinalEndHost m, string reason)
        {
            if (!string.IsNullOrEmpty(m.FinalEnding)) return;
            m.FinalEnding = reason;
            BroadcastPool(m, true);
            foreach (var f in m.Fields ?? new List<Dictionary<string, object>>())
            {
                if (!Json.Truthy(Get(f, "cc")) || Json.Truthy(Get(f, "done"))) continue;
                if (Equals(Get(f, "mode"), "server") && Get(f, "battle") is IMatchSimBattle battle)
                {
                    try { battle.ForceEnd("forced"); }
                    catch (Exception e) { m.ReportError("boss forceEnd", e); }
                    Dictionary<string, object> res = null;
                    try { res = battle.Result(); }
                    catch (Exception e) { m.ReportError("boss result", e); }
                    f["result"] = res != null && Get(res, "perPlayer") != null
                        ? res
                        : MatchFields.SyntheticResult(PlayersOf(f), Get(f, "bossBy") as Dictionary<string, object>);
                    f["resultSource"] = "server";
                    continue;   // 下面的 _fieldDone 在每块场地都通知过之后
                }
                foreach (var pid in m.HumansShowing(f) ?? new List<string>())
                    m.SendTo(pid, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["t"] = "b.end", ["battleId"] = Get(f, "battleId"), ["fieldId"] = Get(f, "fieldId"),
                        ["reason"] = reason,
                    });
                var held = Get(f, "heldResult") as Dictionary<string, object>;
                if (held != null)
                {
                    // 授权人已经报过 cleared（_onResult）：这个战果直接让场地完成
                    f["result"] = held;
                    MatchReports.BossResultDamage(f, held);
                    f["resultSource"] = "client";
                    continue;   // 下面的 _fieldDone
                }
                f["waitTimer"] = m.Later(m.Scaled(BOSS_RESULT_GRACE_MS), () =>
                {
                    f["waitTimer"] = null;
                    if (Json.Truthy(Get(f, "done"))) return;
                    f["result"] = MatchFields.SyntheticResult(PlayersOf(f), Get(f, "bossBy") as Dictionary<string, object>,
                        m.FieldElapsed(f));
                    m.FieldDone(f);
                });
            }
            if (m.Pacer != null) { m.Pacer.Stop(); m.Pacer = null; }
            foreach (var f in m.Fields ?? new List<Dictionary<string, object>>())
                if (Json.Truthy(Get(f, "cc")) && !Json.Truthy(Get(f, "done"))
                    && (Equals(Get(f, "mode"), "server") || Get(f, "heldResult") != null))
                    m.FieldDone(f);
        }

        /// <summary>
        /// 给所有人的 `b.pool { hp, max, teamLp, acked }`（≤ 4 Hz；`force` 只跳过去重，不跳过限速）。
        /// </summary>
        public static void BroadcastPool(IMatchPoolBroadcastHost m, bool force)
        {
            if (m.BossPool == null || m.Disposed) return;
            double now = m.Now();
            if (now - m.LastPoolAt < POOL_MIN_GAP_MS)
            {
                if (m.PoolTimer == null)
                    m.PoolTimer = m.Later(Math.Max(1, POOL_MIN_GAP_MS - (now - m.LastPoolAt)), () =>
                    {
                        m.PoolTimer = null;
                        BroadcastPool(m, force);
                    });
                return;
            }
            // 精确数字：客户端用 `hp − (自己的累计伤害 − acked)` 显示，到 0 就把自己的战斗判 cleared
            var acked = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var f in m.Fields ?? new List<Dictionary<string, object>>())
            {
                if (!Json.Truthy(Get(f, "cc"))) continue;
                object val;
                if (Equals(Get(f, "mode"), "server") && Get(f, "credit") is MatchFinalAssault.CreditPool credit)
                    val = Math.Max(NumOr(Get(f, "bossAcked"), 0), credit.cum);
                else val = Get(f, "bossAcked") ?? JsJson.Undefined;   // JS 的 undefined 会被 JSON 序列化跳过
                acked[(string)Get(f, "fieldId") ?? "undefined"] = val;
            }
            double hp = m.BossPool.Hp;
            if (!(hp > 0)) hp = 0;
            object teamLp = null;
            if (m.TeamLp != null)
            {
                double r = JsRound(m.TeamLp.Value);
                teamLp = !(r > 0) ? 0.0 : r;
            }
            var msg = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "b.pool", ["hp"] = hp, ["max"] = m.BossPool.MaxHp, ["teamLp"] = teamLp, ["acked"] = acked,
            };
            string key = JsJson.Stringify(msg);
            if (!force && key == m.LastPoolKey) return;
            m.LastPoolKey = key;
            m.LastPoolAt = now;
            m.Broadcast(msg);
        }

        /// <summary>
        /// 最终攻势开场那一刻的合并队伍 LP（隐秘核心沿用剩下的；一个测试直接跳进隐秘回合时也只开一次）。
        /// </summary>
        public static void OpenTeamLp(IMatchBossRoundsHost m)
        {
            var alive = m.AlivePlayers() ?? new List<MatchPlayerState>();
            double sum = 0;
            foreach (var p in alive) sum += Math.Max(0, p.lp);
            m.TeamLp = sum;
            foreach (var ps in alive) ps.lpAtFinal = Math.Max(0, ps.lp);
        }

        /// <summary>
        /// 一块首领场地之后的赏金：击杀金币，`perfect` 时再加所有「完美作战」赏金卡的金额（进待用资金，隐秘核心的
        /// 整备用），并且每张赏金卡消耗一次它的战斗次数（与 SETTLE 对普通回合的处理一致）。
        /// </summary>
        public static void SettleBossBounties(MatchPlayerState ps, Dictionary<string, object> pp, bool perfect)
        {
            double raw = MatchBoard.JsNumber(Get(pp, "coins"));
            double coins = Math.Max(0, Math.Truncate(double.IsNaN(raw) ? 0 : raw));
            if (perfect)
            {
                foreach (var b in ps.bounties ?? new List<Dictionary<string, object>>())
                {
                    var card = Get(b, "card") as Dictionary<string, object>;
                    if (Equals(Get(card, "payout"), "perfect")) coins += MatchBoard.JsNumber(Get(card, "coin"));
                }
            }
            if (coins > 0)
            {
                ps.pendingFunds += coins;
                ps.stats.TryGetValue("fundsGained", out var fg);
                ps.stats["fundsGained"] = KitShared.Num(fg) + coins;
            }
            if (ps.bounties == null || ps.bounties.Count == 0) return;
            foreach (var b in ps.bounties)
                b["roundsLeft"] = MatchBoard.JsNumber(Get(b, "roundsLeft")) - 1;
            ps.bounties = ps.bounties.Where(b => MatchBoard.JsNumber(Get(b, "roundsLeft")) > 0).ToList();
            ps.Dirty();
        }

        /// <summary>首领回合的主时钟每拍：加时抽血、队伍 LP 见底就强停、血池广播 / 1 Hz 刷新、每 30 拍落一次盘。</summary>
        public static void BossTick(IMatchBossTickHost m, IMatchBossTickRunner runner)
        {
            ApplyOvertime(m, runner.Time);
            // JS 的 `this.teamLp <= 0` 在 null 时为真（null 转 0）
            double lp = m.TeamLp.HasValue ? m.TeamLp.Value : 0;
            if (lp <= 0 && m.BossPool != null && m.BossPool.Hp > 0) runner.ForceAllPublic("forced");
            if ((m.Fields ?? new List<Dictionary<string, object>>()).Any(f => Json.Truthy(Get(f, "cc"))))
            {
                BroadcastPool(m, false);
                BossPublic(m);
            }
            else if (runner.Ticks % 6 == 0) m.MarkPublic();
            if (runner.Ticks % 30 == 0) m.Flush();
        }

        static void AddStat(MatchPlayerState ps, string key, object v)
        {
            ps.stats.TryGetValue(key, out var cur);
            ps.stats[key] = KitShared.Num(cur) + KitShared.Num(v);
        }

        static bool HasCountedLeak(Dictionary<string, object> pp)
        {
            foreach (var l in Get(pp, "leaked") as List<object> ?? new List<object>())
                if (l != null && !(Get(l, "counted") is bool c && !c)) return true;
            return false;
        }

        /// <summary>最后一块首领场地结束（`runner.onDone`）：按场地的战果走同一套收尾。</summary>
        public static void FinalDone(IMatchBossFinishHost m, MatchFieldRunner runner, bool hidden)
        {
            var byId = (runner?.fields ?? new List<RunnerField>())
                .Where(r => r != null).GroupBy(r => r.fieldId ?? "").ToDictionary(g => g.Key, g => g.First(),
                    StringComparer.Ordinal);
            FinishFinal(m, hidden, f =>
            {
                string id = Get(f, "fieldId") as string ?? "";
                return byId.TryGetValue(id, out var rf)
                    ? runner.ResultOf(rf)
                    : MatchFields.SyntheticResult(PlayersOf(f), Get(f, "bossBy") as Dictionary<string, object>);
            });
        }

        /// <summary>
        /// 每块首领场地都结束了：统计、赏金，然后进隐秘核心或 RESULT。胜负由服务端先登记的收尾条件决定
        /// （客户端战斗的 `_endFinal`：池空 → 胜利、队伍 LP 0 → 失败），单块场地的战果翻不了盘。
        /// </summary>
        public static void FinishFinal(IMatchBossFinishHost m, bool hidden,
            Func<Dictionary<string, object>, Dictionary<string, object>> resultOf)
        {
            if (m.Phase != (hidden ? Phase.HIDDEN_CORE : Phase.FINAL_ASSAULT)) return;
            m.StopClientCombat();
            bool victory = !string.IsNullOrEmpty(m.FinalEnding)
                ? m.FinalEnding == "cleared"
                : m.BossPool != null && m.BossPool.Hp <= 0;
            foreach (var f in m.Fields ?? new List<Dictionary<string, object>>())
            {
                var res = resultOf(f);
                m.CollectSimErrors(f, res);
                f["live"] = false;
                foreach (var pid in PlayersOf(f))
                {
                    var pp = Get(Get(res, "perPlayer") as Dictionary<string, object>, pid) as Dictionary<string, object>;
                    m.Players.TryGetValue(pid, out var ps);
                    if (pp != null) m.LastResults[pid] = pp;
                    if (ps != null) MatchCommon.ApplyTempLayers(m.Gd, ps, pp);
                    if (pp != null && ps != null)
                    {
                        AddStat(ps, "dmgDealt", Get(pp, "damageDealt"));
                        AddStat(ps, "kills", Get(pp, "killed"));
                        ps.creditedKills += Spec.CreditedKillsOf(pp);
                        ps.Dirty();   // m.private.stats
                        m.CharDamageTickers(ps, pp);
                    }
                    if (pp != null && ps != null)
                    {
                        // 自己的那场算完美：队伍赢了、战果是真的（不是没上报场地的替身）、自己的场地没放过计数的漏怪
                        bool perfect = victory && !Json.Truthy(Get(res, "synthetic"))
                            && Get(pp, "perfect") is bool pb && pb
                            && !HasCountedLeak(pp)
                            && BossLeaksAgree(f, res, pid);
                        SettleBossBounties(ps, pp, perfect);
                    }
                    if (pp != null && ps != null)
                    {
                        // 与 SETTLE 相同的守门：规程保留（noStack 剔除、999 上限），盟约的空表不加。
                        MatchCommon.CommitBattleLayerGains(m.Gd, ps,
                            Get(pp, "layerGains") as Dictionary<string, object>,
                            (p, ev, ctx) => m.Dispatch(p, ev, ctx));
                        m.Dispatch(ps, "onBattleResult", KitShared.M(
                            "result", pp, "lpLoss", 0.0,
                            "perfect", Json.Truthy(Get(pp, "perfect")), "boss", true));
                        // 对拍夹具的假棋手没有 gd（其 recompute 是空操作），与 JS 夹具一致。
                        if (ps.gd != null) ps.Recompute();
                    }
                }
            }
            SyncTeamLp(m);
            m.Deadline = 0;
            m.OvertimeAt = 0;
            m.MarkPublic();
            m.Runner = null;
            double settleMs = Math.Floor(MatchCommon.DELAYS.TryGetValue("SETTLE", out var dv0)
                ? KitShared.Num(dv0) : 0);
            if (!hidden)
            {
                bool eligible = victory && m.HiddenBossId != null
                    && MatchFinalAssault.HiddenEligible(m.Gd, m.HiddenLayerSum, m.TeamLp ?? 0);
                m.Later(m.Scaled(settleMs), () =>
                {
                    if (eligible)
                    {
                        m.HiddenReached = true;
                        m.BossPool = null;
                        m.TickerText("隐秘核心已解锁", MatchCommon.FLOW_TICKER_PRIORITY);
                        m.StartRound(m.Gd.HiddenRound ?? 0);
                    }
                    else
                    {
                        m.Finish(KitShared.M("victory", victory, "reason", victory ? "victory" : "defeat"));
                    }
                });
            }
            else
            {
                m.Later(m.Scaled(settleMs),
                    () => m.Finish(KitShared.M("victory", true, "hiddenCleared", victory, "reason", "victory")));
            }
        }
    }
}

