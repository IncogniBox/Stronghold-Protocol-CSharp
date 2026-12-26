// Stronghold.Sim / Match/MatchSettleHost.cs
//
// 第 650 批：把 `settle.js`（`MatchSettle`，602 批已对拍的回合结算）接到一局上 ——
// `MatchSession : IMatchSettleHost`：
//   * `_afterCombat`（combat.js）在 COMBAT_END 之后决定联防（`startUnite`，下一批）或直接结算；
//   * 结算面：runner / uniteResultView / 每回合计时器 / 存活列表；
//   * 派发与通告：`dispatch` / `tickerFor` / `tickerText` / `toast` / 淘汰；
//   * 收尾：清场地 / 清观战 / 公开帧 / AI 表情计数 / SETTLE 之后的下一回合（`startRound` 仍是桩）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchSettleHost
    {
        // ---- IMatchSettleHost ----------------------------------------------------------------------------------------
        object IMatchSettleHost.Runner { get => runner; set => runner = value; }
        List<MatchPlayerState> IMatchSettleHost.AlivePlayers() => AlivePlayerList();
        object IMatchSettleHost.UniteResultView
        {
            get => uniteResultView;
            set => uniteResultView = value as Dictionary<string, object>;
        }
        void IMatchSettleHost.Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => DispatchResult(ps, hook, ev);
        void IMatchSettleHost.TickerFor(string kind, List<object> parameters, Dictionary<string, object> extra)
            => MatchMessaging.TickerFor(this, kind, parameters,
                Get(extra, "playerId") as string, Get(extra, "to") as string, Get(extra, "param"));
        void IMatchSettleHost.Eliminate(MatchPlayerState ps, int round) => ps?.Eliminate(round);
        void IMatchSettleHost.Toast(MatchPlayerState ps, string kind, string text) => Toast(ps, kind, (object)text);
        void IMatchSettleHost.TickerText(object text, int priority) => MatchMessaging.TickerText(this, text, priority);
        void IMatchSettleHost.ResetFields() => fields = new List<Dictionary<string, object>>();
        void IMatchSettleHost.OnSettleEmotes() => MatchBotEmotes.OnSettle(this);
        void IMatchSettleHost.ResetRoundCounters() => MatchBotEmotes.ResetRoundCounters(this);
        void IMatchSettleHost.SetDeadline(double seconds, Action onExpire, bool silent)
            => SetDeadline(seconds, onExpire, silent);
        void IMatchSettleHost.AfterSettle() => MatchSettle.AfterSettle(this);
        void IMatchSettleHost.StartRound(int round) => StartRound(round);
        void IMatchSettleHost.Finish(bool victory, string reason)
            => MatchFinish.Finish(this, victory, false, reason);

        /// <summary>`_afterCombat()`（COMBAT_END 到点后：联防或结算）。</summary>
        public void AfterCombat()
        {
            audit?.CheckBeforeAfterCombat();
            MatchCombat.AfterCombat(this);
        }

        /// <summary>`settle(plan, uniteResult)`（联防结果可空）。</summary>
        public void Settle(MatchUnite.UnitePlan plan, Dictionary<string, object> uniteResult)
        {
            Dictionary<MatchPlayerState, double> lp0 = null;
            audit?.CheckBeforeSettle(plan, out lp0);
            MatchSettle.Settle(this, plan, uniteResult);
            if (lp0 != null) audit.CheckAfterSettle(plan, uniteResult, lp0);
        }
    }
}
