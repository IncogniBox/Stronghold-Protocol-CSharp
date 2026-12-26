// Stronghold.Sim / Match/MatchReports.cs
//
// 逐行移植自原工程 server/match/match/reports.js 的**进度上报与 Boss 战果下限**部分（第 578 批）：
//   * `_onProgress(ps, msg)`——b.progress：只认当前客户端场地的授权人，时效 / 计数的钳制（gt 夹到 HARD_CAP_SECONDS、
//     total 夹到 `max(old, (spawns+1)·400)`、killed 夹到 total、resolved 只在真整数时采纳并夹到 0…1e5）、
//     Boss / 隐秘核心场地改走血池记账，联防场地记 `left`，其余刷新 lastProgressAt 并广播；
//   * `_bossResultDamage(f, result)`——Boss 场地接受的客户端战果里，每位玩家的 bossDamage 不低于服务端已记账的。
// `_onResult` / `_verifyResult`（复算作业、接管、heldResult）属于运行时管线，留待下一批。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`_onProgress` 要读的一局。</summary>
    public interface IMatchReportsHost
    {
        /// <summary>`this.clientCombat`（false ⇒ 服务端跑的战斗，不接受任何上报）。</summary>
        bool ClientCombat { get; }
        /// <summary>`this.fields`（按 battleId 找场地）。</summary>
        List<Dictionary<string, object>> Fields { get; }
        /// <summary>`this.sched.now()`。</summary>
        double Now();
        /// <summary>`this._creditBoss(f, msg.bossDmg, msg.by, msg.ops)`。</summary>
        void CreditBoss(Dictionary<string, object> f, object cum, object by, object ops = null);
        /// <summary>`this._creditLp(f, msg.leaks, true)`。</summary>
        void CreditLp(Dictionary<string, object> f, object leaks, bool cumulative);
        /// <summary>`this._noteLeaksBy(f, msg.leaksBy)`。</summary>
        void NoteLeaksBy(Dictionary<string, object> f, object leaksBy);
        void CheckFinalEnd();
        void BroadcastPool(bool force);
        void BossPublic();
        void MarkPublic();
    }

    /// <summary>`this.verifyStats`（`{ checked, mismatches, rejected, takeovers }`）。</summary>
    public sealed class MatchVerifyStats
    {
        public int @checked;
        public int mismatches;
        public int rejected;
        public int takeovers;
    }

    /// <summary>`_onResult` 要读的一局（在进度上报之上）。</summary>
    public interface IMatchReportsResultHost : IMatchReportsHost
    {
        IMatchGameData Gd { get; }
        /// <summary>`this._clockNow()`（场地时钟的墙钟）。</summary>
        double ClockNow();
        /// <summary>`this.gameSpeed`。</summary>
        double GameSpeed { get; }
        /// <summary>`this.requireCs`。</summary>
        bool RequireCs { get; }
        /// <summary>`this.cs`（房间内容集摘要）。</summary>
        string Cs { get; }
        /// <summary>`this.roomCode`（日志用）。</summary>
        string RoomCode { get; }
        void Warn(string message);
        /// <summary>`this.verifyStats.rejected++`。</summary>
        void CountRejected();
        /// <summary>`this._finalEnding`（null / 'forced' / 其它）。</summary>
        string FinalEnding { get; }
        /// <summary>`this._fieldDone(f)`。</summary>
        void FieldDone(Dictionary<string, object> f);
        void BossHandover(Dictionary<string, object> f, string why, bool demote);
        void RunOnServer(Dictionary<string, object> f, string reason);
        /// <summary>`this._verifyResult(f, result, accept)`。</summary>
        void VerifyResult(Dictionary<string, object> f, Dictionary<string, object> result,
            Action<Dictionary<string, object>> accept);
        /// <summary>`this.bossPool`（没有时 null）。</summary>
        IMatchBossPool BossPool { get; }
    }

    /// <summary>`_verifyResult`（SP_VERIFY 复算）要读的一局。</summary>
    public interface IMatchReportsVerifyHost : IMatchReportsResultHost
    {
        bool Disposed { get; }
        bool Ended { get; }
        /// <summary>`this.verifyMode`：`"off"` / `"sample"` / `"all"`。</summary>
        string VerifyMode { get; }
        /// <summary>`this.headlessSliceMs`（无穷 ⇒ 一口气跑完）。</summary>
        double HeadlessSliceMs { get; }
        MatchTestTrace.Slice TestSliceControl { get; }
        /// <summary>`this._specBattle(f.spec)`。</summary>
        IMatchSimBattle SpecBattle(Dictionary<string, object> spec, object sharedBoss);
        object Later(double delayMs, Action action);
        void CancelTimer(object timer);
        /// <summary>`this._clearFieldTimers(f)`。</summary>
        void ClearFieldTimers(Dictionary<string, object> f);
        void CountChecked();
        void CountMismatch();
        void ReportError(string label, Exception e);
    }

    public static class MatchReports
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        static double NumOr0(object v)
        {
            double n = MatchBoard.JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }

        /// <summary>JS 的 `v | 0`：ToInt32（NaN / ±Inf → 0，按 2³² 取模）。</summary>
        static double ToInt32(object v)
        {
            double n = MatchBoard.JsNumber(v);
            if (double.IsNaN(n) || double.IsInfinity(n)) return 0;
            n = Math.Truncate(n);
            double mod = n % 4294967296.0;
            if (mod < 0) mod += 4294967296.0;
            return mod >= 2147483648.0 ? mod - 4294967296.0 : mod;
        }

        /// <summary>JS `Number.isInteger(v)`。</summary>
        static bool IsInteger(object v)
        {
            if (!(v is double d)) return false;
            return !double.IsNaN(d) && !double.IsInfinity(d) && Math.Truncate(d) == d;
        }

        /// <summary>
        /// `b.progress`：只有当前客户端场地的授权人能改它。gt / total / killed / resolved 各自钳制后写回，
        /// Boss / 隐秘核心场地转血池记账，联防场地记 `left`，最后刷新时间并广播。
        /// </summary>
        public static Dictionary<string, object> OnProgress(IMatchReportsHost m, MatchPlayerState ps,
            Dictionary<string, object> msg)
        {
            if (!m.ClientCombat) return MatchCommon.Fail("WRONG_PHASE", "server-run combat");
            var f = MatchClientCombat.FieldByBattle(m.Fields, Get(msg, "battleId") as string);
            if (f == null || Json.Truthy(Get(f, "done")) || Get(f, "verifyJob") != null
                || !Equals(Get(f, "mode"), "client") || !Equals(Get(f, "authority"), ps?.playerId))
                return MatchCommon.Ok();
            var p = Get(f, "progress") as Dictionary<string, object>;
            var spec = Get(f, "spec") as Dictionary<string, object>;
            int spawns = (Get(spec, "spawns") as List<object>)?.Count ?? 0;
            double maxTotal = Math.Max(NumOr0(Get(p, "total")), (spawns + 1) * 400);
            p["gt"] = Math.Max(NumOr0(Get(p, "gt")), Math.Min(NumOr0(Get(msg, "gt")), MatchFields.HARD_CAP_SECONDS));
            p["total"] = Math.Min(maxTotal, Math.Max(0, ToInt32(Get(msg, "total"))));
            p["killed"] = Math.Min(NumOr0(Get(p, "total")), Math.Max(NumOr0(Get(p, "killed")), ToInt32(Get(msg, "killed"))));
            var resolved = Get(msg, "resolved");
            if (IsInteger(resolved)) p["resolved"] = Math.Max(0, Math.Min(1e5, (double)resolved));
            f["lastProgressAt"] = m.Now();
            string kind = Get(f, "kind") as string;
            if (kind == "boss" || kind == "hidden")
            {
                m.CreditBoss(f, Get(msg, "bossDmg"), Get(msg, "by"), Get(msg, "ops"));
                m.CreditLp(f, Get(msg, "leaks"), true);
                m.NoteLeaksBy(f, Get(msg, "leaksBy"));
                m.CheckFinalEnd();
                m.BroadcastPool(false);
                m.BossPublic();
                return MatchCommon.Ok();
            }
            var leaks = Get(msg, "leaks");
            if (leaks is double ld && !double.IsNaN(ld) && !double.IsInfinity(ld))
                p["leaks"] = Math.Max(NumOr0(Get(p, "leaks")), ld);
            var left = Get(msg, "left");
            if (kind == "unite" && left is Dictionary<string, object> leftd)
            {
                var copy = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in leftd) copy[kv.Key] = kv.Value;
                p["left"] = copy;
            }
            m.MarkPublic();
            return MatchCommon.Ok();
        }

        /// <summary>Boss 场地接受的客户端战果：每位玩家的 bossDamage 不低于服务端已记账的部分。</summary>
        public static void BossResultDamage(Dictionary<string, object> f, Dictionary<string, object> result)
        {
            var perPlayer = Get(result, "perPlayer") as Dictionary<string, object>;
            if (perPlayer == null) return;
            var bossBy = Get(f, "bossBy") as Dictionary<string, object>;
            foreach (var pid in (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>())
            {
                var pp = Get(perPlayer, pid) as Dictionary<string, object>;
                if (pp == null) continue;
                double own = NumOr0(Get(pp, "bossDamage"));
                double by = bossBy != null ? NumOr0(Get(bossBy, pid)) : 0;
                pp["bossDamage"] = Math.Max(own, by);
            }
        }

        static string Slice8(string s) => s.Length <= 8 ? s : s.Substring(0, 8);

        static string JsRoundStr(double x) => ((long)Math.Floor(x + 0.5)).ToString(
            System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>`_fieldElapsed(f)`：结束的取战果时间，活着的按场地时钟夹在 endGt / 时限里。</summary>
        static double FieldElapsed(IMatchReportsResultHost m, Dictionary<string, object> f)
        {
            var result = Get(f, "result") as Dictionary<string, object>;
            if (Json.Truthy(Get(f, "done")) && result != null && Get(result, "time") is double rt
                && !double.IsNaN(rt) && !double.IsInfinity(rt))
                return rt;
            double gt = Math.Max(0, ((m.ClockNow() - NumOr0(Get(f, "startAt"))) / 1000) * m.GameSpeed);
            var endGt = Get(f, "endGt");
            if (endGt != null) return Math.Min(gt, NumOr0(endGt));
            var spec = Get(f, "spec") as Dictionary<string, object>;
            double specLim = NumOr0(Get(spec, "timeLimit"));
            double lim = specLim > 0 ? specLim : MatchFields.HARD_CAP_SECONDS;
            return Math.Min(gt, lim);
        }

        /// <summary>
        /// `b.result`：按 spec 校验客户端战果（房间装了玩法插件时还必须报对内容集）；不合规矩的非 Boss 场地交给服务端
        /// 复算，Boss 场地交给搭档 / 服务端；Boss 场地的战果还要过血池的可信度（清池须等预算、池未空则交棒），
        /// 其余场地交给 `_verifyResult`（抽样 / 全量复算）。
        /// </summary>
        public static Dictionary<string, object> OnResult(IMatchReportsResultHost m, MatchPlayerState ps,
            Dictionary<string, object> msg)
        {
            if (!m.ClientCombat) return MatchCommon.Fail("WRONG_PHASE", "server-run combat");
            var f = MatchClientCombat.FieldByBattle(m.Fields, Get(msg, "battleId") as string);
            if (f == null || Json.Truthy(Get(f, "done")) || Get(f, "heldResult") != null
                || Get(f, "verifyJob") != null || !Equals(Get(f, "mode"), "client")
                || !Equals(Get(f, "authority"), ps?.playerId))
                return MatchCommon.Ok();
            string kind = Get(f, "kind") as string;
            bool bossLike = kind == "boss" || kind == "hidden";
            string fieldId = Get(f, "fieldId") as string;
            var msgCs = Get(msg, "cs");
            Dictionary<string, object> v;
            if (m.RequireCs && !Equals(msgCs, m.Cs))
            {
                string its = msgCs is string s ? Slice8(s) : "is not named";
                v = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = false,
                    ["reason"] = "its content " + its + " is not the room's " + Slice8(m.Cs ?? ""),
                };
            }
            else
            {
                v = MatchFields.ValidateClientResult(Get(f, "spec") as Dictionary<string, object>,
                    Get(msg, "result") as Dictionary<string, object>, m.Gd);
            }
            if (!Json.Truthy(Get(v, "ok")))
            {
                m.CountRejected();
                m.Warn("[match " + m.RoomCode + "] " + fieldId + ": rejected client result from " + ps?.playerId
                    + " (" + Get(v, "reason") + ") — server re-simulation");
                if (bossLike && !string.IsNullOrEmpty(m.FinalEnding))
                {
                    var players = (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();
                    f["result"] = MatchFields.SyntheticResult(players,
                        Get(f, "bossBy") as Dictionary<string, object>, FieldElapsed(m, f));
                    m.FieldDone(f);
                    m.CheckFinalEnd();
                }
                else if (bossLike) m.BossHandover(f, "invalid", true);
                else m.RunOnServer(f, "invalid");
                return MatchCommon.Ok();
            }
            var result = Get(v, "result") as Dictionary<string, object>;
            var playersList = (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();
            if (bossLike)
            {
                var by = new Dictionary<string, object>(StringComparer.Ordinal);
                double sum = 0;
                var perPlayer = Get(result, "perPlayer") as Dictionary<string, object>;
                foreach (var pid in playersList)
                {
                    var pp = perPlayer != null ? Get(perPlayer, pid) as Dictionary<string, object> : null;
                    double d = NumOr0(pp != null ? Get(pp, "bossDamage") : null);
                    by[pid] = d;
                    sum += d;
                }
                if (sum > NumOr0(Get(f, "bossAcked"))) m.CreditBoss(f, sum, by);
                var pool = m.BossPool;
                // 客户端把池清空了（按它看到的）：服务端剩下的只是浮点灰尘 —— 首领已经倒下
                if (Equals(Get(result, "reason"), "cleared") && m.FinalEnding != "forced"
                    && pool != null && pool.Hp > 0 && pool.Hp < 1 + 1e-6)
                    pool.Damage(playersList.Count > 0 ? playersList[0] : null, pool.Hp);
                if (string.IsNullOrEmpty(m.FinalEnding) && !(pool != null && pool.Hp <= 0))
                {
                    var reportedRec = Get(f, "bossReported") as Dictionary<string, object>;
                    double reported = Math.Max(sum, reportedRec != null ? NumOr0(Get(reportedRec, "cum")) : 0);
                    if (Equals(Get(result, "reason"), "cleared") && pool != null
                        && reported - NumOr0(Get(f, "bossAcked")) >= pool.Hp - 1)
                    {
                        f["heldResult"] = result;
                        return MatchCommon.Ok();
                    }
                    m.CountRejected();
                    m.Warn("[match " + m.RoomCode + "] " + fieldId + ": implausible boss result from " + ps?.playerId
                        + " (" + Get(result, "reason") + " while the pool holds "
                        + (pool != null ? JsRoundStr(pool.Hp) : "?") + ") — handed over");
                    m.BossHandover(f, "invalid", true);
                    return MatchCommon.Ok();
                }
                BossResultDamage(f, result);
            }
            void Accept(Dictionary<string, object> verified)
            {
                f["result"] = verified;
                f["resultSource"] = "client";
                m.FieldDone(f);
                if (bossLike) { m.CheckFinalEnd(); m.BroadcastPool(false); }
            }
            if (bossLike) Accept(result);
            else m.VerifyResult(f, result, Accept);
            return MatchCommon.Ok();
        }

        /// <summary>
        /// SP_VERIFY：无头复算。“all”先等复算再接受（对不上就用服务端的）；“sample”立刻接受，只记下约 1/8 场次
        /// 的差异（即使场地阶段已经结束）。
        /// </summary>
        public static void VerifyResult(IMatchReportsVerifyHost m, Dictionary<string, object> f,
            Dictionary<string, object> result, Action<Dictionary<string, object>> accept)
        {
            if (m.VerifyMode == "off") { accept(result); return; }
            bool required = m.VerifyMode == "all";
            var players = (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();
            var spec = Get(f, "spec") as Dictionary<string, object>;

            void Slice(MatchHeadlessJob job)
            {
                if (required) f["verifyTimer"] = null;
                if (m.Disposed || m.Ended) return;
                if (required && (!ReferenceEquals(Get(f, "verifyJob"), job) || Json.Truthy(Get(f, "done"))
                    || !Equals(Get(f, "mode"), "client") || !(m.Fields ?? new List<Dictionary<string, object>>()).Contains(f)))
                    return;
                var verified = result;
                try
                {
                    if (!job.Run(m.HeadlessSliceMs, null, m.TestSliceControl)) { Schedule(job); return; }
                    var run = job.Output();
                    var mine = MatchFields.ValidateClientResult(spec, Spec.CompactResult(Get(run, "result")), m.Gd);
                    var server = Json.Truthy(Get(mine, "ok"))
                        ? Get(mine, "result") as Dictionary<string, object>
                        : Get(run, "result") as Dictionary<string, object>;
                    m.CountChecked();
                    string have = HashOf(Spec.ResultDigest(server));
                    string wantHash = HashOf(Spec.ResultDigest(result));
                    if (have != wantHash)
                    {
                        m.CountMismatch();
                        m.Warn("[match " + m.RoomCode + "] " + Get(f, "fieldId")
                            + ": client result differs from the server's simulation");
                        verified = server;
                    }
                }
                catch (Exception e)
                {
                    m.ReportError("verify", e);
                    if (required)
                    {
                        m.ClearFieldTimers(f);
                        m.RunOnServer(f, "verify-error");
                    }
                    return;
                }
                if (required) { f["verifyJob"] = null; accept(verified); }
            }
            void Schedule(MatchHeadlessJob job)
            {
                var timer = m.Later(0, () => Slice(job));
                if (required) f["verifyTimer"] = timer;
            }
            void Start()
            {
                // 战果到了：重复上报、断线与旧截止都不能再起一次作业。
                var job = new MatchHeadlessJob(m.SpecBattle(spec, null), e => m.ReportError("verify", e), players);
                if (required)
                {
                    f["verifyJob"] = job;
                    var dt = Get(f, "deadlineTimer");
                    if (dt != null) m.CancelTimer(dt);
                    f["deadlineTimer"] = null;
                    f["rearmDeadline"] = false;
                }
                if (!double.IsNaN(m.HeadlessSliceMs) && !double.IsInfinity(m.HeadlessSliceMs)) Schedule(job);
                else Slice(job);   // 虚拟调度保留同步快路
            }
            if (required) { Start(); return; }
            uint h = 0;
            foreach (char ch in Get(f, "battleId") as string ?? "")
                h = unchecked(h * 31 + ch);
            // 抽样作业只用对局级计时器：场地完成不能取消这项诊断工作。
            if (h % 8 == 0) m.Later(0, Start);
            accept(result);
        }

        static string HashOf(Dictionary<string, object> digest)
            => digest != null && digest.TryGetValue("hash", out var h) ? h as string ?? "" : "";
    }
}
