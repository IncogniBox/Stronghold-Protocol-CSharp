// Stronghold.Sim / Match/MatchPauseHost.cs
//
// 第 645 批：把 `pause.js`（`MatchPause`，已对拍的纯逻辑）接到一局上 —— `MatchSession : IMatchPauseHost`：
//   * 单人暂停的状态（`paused` / `_pausedAt` / `pausedMs`）、`_finalEnding`、首领时钟三格；
//   * `deadline` / `overtimeAt` / `_bossStartAt` 的位移；
//   * `_armDeadline` / `_armRelease` / `_bossClockTick` 属于客户端战斗 / 首领时钟（场地子系统未接，本批不可达）；
//   * `_clockNow()`：场地时钟的「现在」（暂停中冻在暂停那一刻）。
// 平台面 `_resume()` / `_stopClientCombat()` 改走这里。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        // ---- IMatchPauseHost -----------------------------------------------------------------------------------------
        double IMatchPauseHost.PausedAt { get => pausedAt; set => pausedAt = value; }
        double IMatchPauseHost.PausedMs { get => pausedMs; set => pausedMs = value; }
        bool IMatchPauseHost.FinalEnding => !string.IsNullOrEmpty(finalEnding);
        List<IMatchPauseField> IMatchPauseHost.Fields
            => fields.Select(f => (IMatchPauseField)new MatchFieldView(f)).ToList();
        double IMatchPauseHost.Now => sched.Now();
        double IMatchPauseHost.Deadline { get => deadline; set => deadline = value; }
        double IMatchPauseHost.OvertimeAt { get => overtimeAt; set => overtimeAt = value; }
        double? IMatchPauseHost.BossStartAt { get => bossStartAt; set => bossStartAt = value; }
        object IMatchPauseHost.BossClock { get => bossClock; set => bossClock = value; }
        bool IMatchPauseHost.BossClockOn => bossClockOn;
        void IMatchPauseHost.ArmDeadline(IMatchPauseField f)
            => MatchClientCombat.ArmDeadline(this, ((MatchFieldView)f).raw);
        void IMatchPauseHost.ArmRelease(IMatchPauseField f)
            => MatchClientCombat.ArmRelease(this, ((MatchFieldView)f).raw);
        void IMatchPauseHost.BossClockTick() => MatchBossRounds.BossClockTick(this);

        /// <summary>`setPause(ps, on)`（g.pause）。</summary>
        public Dictionary<string, object> SetPause(object ps, bool on) => MatchPause.SetPause(this, ps, on);
        /// <summary>`_clearPause()`（战斗阶段结束 / 清理）。</summary>
        public void ClearPause() => MatchPause.ClearPause(this);
        /// <summary>`_clockNow()`：暂停中冻在暂停那一刻。</summary>
        public double ClockNow() => MatchPause.ClockNow(this);
    }
}
