// Stronghold.Sim / Match/MatchReportsHost.cs
//
// 第 659 批：把 `reports.js`（`MatchReports`，571 / 578 批的纯逻辑）接到一局上 ——
// `MatchSession : IMatchReportsHost` / `IMatchReportsResultHost` / `IMatchReportsVerifyHost`：
//   * `b.progress` / `b.result` 两个意图接 `MatchReports`（首领 / 隐秘核心走血池记账，普通场地走复算）；
//   * 血池记账（`_creditBoss` / `_creditLp` / `_noteLeaksBy`）、`b.pool` 广播、`_checkFinalEnd` 都转给 `MatchBossRounds`；
//   * `_verifyResult`（SP_VERIFY）接通：无头复算作业、抽样 / 全量、战果摘要比对、验证失败时接管；
//   * `this.verifyMode` / `this.verifyStats`（checked / mismatches / rejected / takeovers）落地。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchReportsHost, IMatchReportsResultHost,
        IMatchReportsVerifyHost
    {
        // ---- IMatchReportsHost ---------------------------------------------------------------------------------------
        public void CreditBoss(Dictionary<string, object> f, object cum, object by, object ops = null)
            => MatchBossRounds.CreditBoss(this, f, cum, by, ops);
        public void CreditLp(Dictionary<string, object> f, object leaks, bool cumulative)
            => MatchBossRounds.CreditLp(this, f, leaks, cumulative);
        public void NoteLeaksBy(Dictionary<string, object> f, object leaksBy)
            => MatchBossRounds.NoteLeaksBy(f, leaksBy);
        public void BroadcastPool(bool force) => MatchBossRounds.BroadcastPool(this, force);

        // ---- IMatchReportsResultHost ---------------------------------------------------------------------------------
        bool IMatchReportsResultHost.RequireCs => requireCs;
        public void CountRejected() => verifyStats.rejected++;
        public void BossHandover(Dictionary<string, object> f, string why, bool demote)
            => MatchBossRounds.BossHandover(this, f, why, demote);
        public void VerifyResult(Dictionary<string, object> f, Dictionary<string, object> result,
            Action<Dictionary<string, object>> accept)
            => MatchReports.VerifyResult(this, f, result, accept);

        // ---- IMatchReportsVerifyHost ---------------------------------------------------------------------------------
        string IMatchReportsVerifyHost.VerifyMode => verifyMode;
        public void CancelTimer(object timer) => Cancel(timer);
        public void ClearFieldTimers(Dictionary<string, object> f)
            => MatchClientCombat.ClearFieldTimers(this, f);
        public void CountChecked() => verifyStats.@checked++;
        public void CountMismatch() => verifyStats.mismatches++;

        /// <summary>`parseVerify(v)`：`SP_VERIFY` → 'off' | 'sample' | 'all'。</summary>
        static string ParseVerify(string v)
        {
            string s = (v ?? "").Trim().ToLowerInvariant();
            return s == "all" || s == "sample" ? s : "off";
        }
    }
}
