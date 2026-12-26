// Stronghold.Sim / Match/MatchFinish.cs
//
// 逐行移植自原工程 server/match/match/settle.js 的**终局**部分（第 603 批）：
// `finish({ victory, hiddenCleared, reason })`——测试房延迟落账、停 runner / 客户端战斗 / 定时器、
// 组 `m.outcome` 与结算帧（失败时给最小帧）、测试标记、整帧公开、观战席重发、日志与 `onEnd`。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>终局要读 / 要转交的一局。</summary>
    public interface IMatchFinishHost
    {
        bool Test { get; }
        /// <summary>`this._testApplying`（测试指令正在落账）。</summary>
        bool TestApplying { get; }
        /// <summary>`this._testOutcome`（测试房延迟落账的终局）。</summary>
        Dictionary<string, object> TestOutcome { get; set; }
        bool Ended { get; set; }
        bool Disposed { get; }
        void OffersDispose();
        object Runner { get; }
        /// <summary>停 runner（异常吞掉）并置空。</summary>
        void StopRunner();
        void StopClientCombat();
        /// <summary>`this._phaseTimer`。</summary>
        object PhaseTimer { get; }
        /// <summary>`this._turnTimer`。</summary>
        object TurnTimer { get; }
        void Cancel(object handle);
        /// <summary>`this._timers`（Set）。</summary>
        List<object> Timers { get; }
        void ClearTimeout(object handle);
        void ClearTimers();
        string Phase { get; set; }
        double Deadline { get; set; }
        /// <summary>`for (const f of this.fields) f.live = false`。</summary>
        void SetFieldsNotLive();
        bool HiddenReached { get; }
        MatchResults.MatchOutcome Outcome { get; set; }
        void ReportError(string label, Exception e);
        /// <summary>`this.testActions`。</summary>
        object TestActions { get; }
        /// <summary>`this.testReplayable`（`false` 才写进帧）。</summary>
        bool? TestReplayable { get; }
        /// <summary>`this.lastResultMsg = result`。</summary>
        void SetLastResult(object result);
        void MarkPublic();
        void Flush(bool full);
        List<MatchPlayerState> Viewers();
        void SendTo(string playerId, Dictionary<string, object> payload);
        int ErrorCount { get; }
        string ModeId { get; }
        string Difficulty { get; }
        void OnEnd(Dictionary<string, object> summary);
        /// <summary>`buildResult(this, this.outcome)`。</summary>
        Dictionary<string, object> BuildResult(MatchResults.MatchOutcome outcome);
    }

    public static class MatchFinish
    {
        /// <summary>RESULT：清掉一切、组结算帧、整帧公开并交给每位在场者与 `onEnd`。</summary>
        public static void Finish(IMatchFinishHost m, bool victory, bool hiddenCleared = false, string reason = "defeat")
        {
            // 结束一局测试房必须先进审计 / 计数，再发布结果
            if (m.Test && m.TestApplying)
            {
                m.TestOutcome = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["victory"] = victory, ["hiddenCleared"] = hiddenCleared, ["reason"] = reason,
                };
                return;
            }
            if (m.Ended || m.Disposed) return;
            m.OffersDispose();
            m.Ended = true;
            m.StopRunner();
            m.StopClientCombat();
            m.Cancel(m.PhaseTimer);
            m.Cancel(m.TurnTimer);
            foreach (var h in m.Timers.ToList())
            {
                try { m.ClearTimeout(h); } catch { /* ignore */ }
            }
            m.ClearTimers();
            m.Phase = Phase.RESULT;
            m.Deadline = 0;
            m.SetFieldsNotLive();
            m.Outcome = new MatchResults.MatchOutcome
            {
                victory = victory, hiddenReached = m.HiddenReached,
                hiddenCleared = hiddenCleared, reason = reason,
            };
            Dictionary<string, object> result;
            try
            {
                result = m.BuildResult(m.Outcome);
            }
            catch (Exception e)
            {
                m.ReportError("buildResult", e);
                result = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "m.result", ["victory"] = victory, ["roundsPassed"] = 0.0, ["reason"] = reason,
                    ["modeId"] = m.ModeId, ["difficulty"] = m.Difficulty, ["players"] = new List<object>(),
                };
            }
            if (m.Test)
            {
                result["test"] = true;
                result["testActions"] = m.TestActions;
                if (m.TestReplayable == false) result["testReplayable"] = false;
            }
            m.SetLastResult(result);
            m.MarkPublic();
            try { m.Flush(true); } catch (Exception e) { m.ReportError("flush", e); }
            // 还在场的每位真人都收到结算（观战席收到同样的一份，只是不是自己的行）
            foreach (var ps in m.Viewers() ?? new List<MatchPlayerState>())
            {
                var copy = new Dictionary<string, object>(result, StringComparer.Ordinal) { ["playerId"] = ps.playerId };
                m.SendTo(ps.playerId, copy);
            }
            var summary = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in result) if (kv.Key != "t") summary[kv.Key] = kv.Value;
            summary["errors"] = (double)m.ErrorCount;
            try { m.OnEnd(summary); } catch (Exception e) { m.ReportError("onEnd", e); }
        }
    }
}
