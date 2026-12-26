// Stronghold.Sim / Match/MatchPause.cs
//
// 逐行移植自原工程 server/match/match/pause.js —— 单人暂停（DESIGN §14「Solo pause」）：
// 冻结战斗（场地时钟 / 结果截止与服务器放行计时 / boss 时钟 / HUD 的 deadline 与 overtimeAt），
// 恢复时把每只时钟与截止按暂停时长整体后移，战斗阶段结束时直接丢弃暂停；
// 以及场地时钟的 `now`（暂停中冻在暂停那一刻）。
// 对局面按最小接口 `IMatchPauseHost` 承接（phase / fields / 定时器 / markPublic）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一块战斗场地里 pause 要碰的几项（JS 的 `f`）。</summary>
    public interface IMatchPauseField
    {
        bool Cc { get; }
        bool Live { get; }
        bool Done { get; }
        /// <summary>'client' / 'server'。</summary>
        string Mode { get; }
        object DeadlineTimer { get; set; }
        object DoneTimer { get; set; }
        bool RearmDeadline { get; set; }
        bool RearmRelease { get; set; }
        double StartAt { get; set; }
        double LastProgressAt { get; set; }
    }

    /// <summary>暂停需要的一局（JS 的 `m`）。</summary>
    public interface IMatchPauseHost
    {
        bool IsSolo { get; }
        string Phase { get; }
        bool Paused { get; set; }
        /// <summary>`this._pausedAt`（暂停那一刻；未暂停时 0）。</summary>
        double PausedAt { get; set; }
        /// <summary>`this.pausedMs`（累计暂停时长）。</summary>
        double PausedMs { get; set; }
        /// <summary>`this._finalEnding`。</summary>
        bool FinalEnding { get; }
        List<IMatchPauseField> Fields { get; }
        double Now { get; }
        double Deadline { get; set; }
        double OvertimeAt { get; set; }
        /// <summary>`this._bossStartAt`（null = 没开始）。</summary>
        double? BossStartAt { get; set; }
        /// <summary>`this._bossClock` 的句柄。</summary>
        object BossClock { get; set; }
        /// <summary>`this._bossClockOn`。</summary>
        bool BossClockOn { get; }
        void Cancel(object handle);
        object Later(double ms, Action fn);
        void MarkPublic();
        /// <summary>`this._armDeadline(f)`。</summary>
        void ArmDeadline(IMatchPauseField f);
        /// <summary>`this._armRelease(f)`。</summary>
        void ArmRelease(IMatchPauseField f);
        /// <summary>`this._bossClockTick()`。</summary>
        void BossClockTick();
    }

    public static class MatchPause
    {
        /// <summary>`BOSS_CLOCK_MS`（common.js）。</summary>
        public const double BOSS_CLOCK_MS = MatchCommon.BOSS_CLOCK_MS;

        /// <summary>
        /// 单人暂停：`{ on: true }` 冻结正在进行的战斗；只有战斗阶段、有场地在跑、且没在收尾时才行。
        /// `{ on: false }` 永远接受。断开 / 离席 / 战斗阶段结束都会恢复。
        /// </summary>
        public static Dictionary<string, object> SetPause(IMatchPauseHost m, object ps, bool on)
        {
            if (!m.IsSolo) return MatchCommon.Fail("WRONG_PHASE", "co-op battles never pause");
            if (!on) { Resume(m); return MatchCommon.Ok(); }
            if (m.Paused) return MatchCommon.Ok();
            bool battlePhase = m.Phase == "COMBAT" || m.Phase == "FINAL_ASSAULT" || m.Phase == "HIDDEN_CORE";
            if (!battlePhase || m.FinalEnding || !m.Fields.Any(f => f.Live && !f.Done))
                return MatchCommon.Fail("WRONG_PHASE", "no battle running");
            m.Paused = true;
            m.PausedAt = m.Now;
            foreach (var f in m.Fields)
            {
                if (!f.Cc) continue;
                if (f.DeadlineTimer != null) { m.Cancel(f.DeadlineTimer); f.DeadlineTimer = null; f.RearmDeadline = true; }
                if (f.DoneTimer != null) { m.Cancel(f.DoneTimer); f.DoneTimer = null; f.RearmRelease = true; }
            }
            if (m.BossClock != null) { m.Cancel(m.BossClock); m.BossClock = null; }
            m.MarkPublic();
            return MatchCommon.Ok();
        }

        /// <summary>结束单人暂停：每只时钟与截止按暂停时长后移（没暂停时无操作）。</summary>
        public static void Resume(IMatchPauseHost m)
        {
            if (!m.Paused) return;
            double d = Math.Max(0, m.Now - m.PausedAt);
            m.Paused = false;
            m.PausedAt = 0;
            m.PausedMs += d;
            if (m.Deadline != 0) m.Deadline += d;
            if (m.OvertimeAt != 0) m.OvertimeAt += d;
            if (m.BossStartAt.HasValue) m.BossStartAt = m.BossStartAt.Value + d;
            foreach (var f in m.Fields)
            {
                if (!f.Cc || f.Done) continue;
                f.StartAt += d;
                f.LastProgressAt += d;
                if (f.RearmDeadline && f.Mode == "client") m.ArmDeadline(f);
                if (f.RearmRelease && f.Mode == "server") m.ArmRelease(f);
                f.RearmDeadline = false;
                f.RearmRelease = false;
            }
            if (m.BossClockOn && m.BossClock == null
                && (m.Phase == "FINAL_ASSAULT" || m.Phase == "HIDDEN_CORE"))
            {
                m.BossClock = m.Later(BOSS_CLOCK_MS, () => m.BossClockTick());
            }
            m.MarkPublic();
        }

        /// <summary>战斗阶段结束：直接丢掉暂停，不后移任何时钟（它的计时器早已没了）。</summary>
        public static void ClearPause(IMatchPauseHost m)
        {
            if (!m.Paused) return;
            m.PausedMs += Math.Max(0, m.Now - m.PausedAt);
            m.Paused = false;
            m.PausedAt = 0;
            m.MarkPublic();
        }

        /// <summary>场地时钟的「现在」：暂停中冻在暂停那一刻。</summary>
        public static double ClockNow(IMatchPauseHost m) => m.Paused ? m.PausedAt : m.Now;
    }
}
