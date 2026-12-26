// Stronghold.Sim / Match/BotPolicy.cs
//
// 逐行移植自上游 0.4 `server/match/botStrategyContract.js` 的「策略钩子」形状与 `botIoletaPolicy.js` 的策略接口：
// 经济策略只回答「买分加成 / 这条是不是核心目标 / 现在能不能升级 / 目标是谁 / 该刷哪些目标」，
// 真正的动作仍由 `MatchBot` 的既有函数执行。默认（无策略）时所有分支与 legacy 等价。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>`IOLETA_POLICY` 一类经济策略（bot.js 的 `policy` 参数）。</summary>
    public interface IBotPolicy
    {
        /// <summary>`policy.buyBonus(m, ps, id, ctx)`：叠加在普通买分上的加成。</summary>
        double BuyBonus(IMatchBotBuyHost m, MatchPlayerState ps, string id, BotBuyContext ctx);
        /// <summary>`policy.core(m, ps, id)`：这条干员是不是策略的核心目标。</summary>
        bool Core(IMatchBotBuyHost m, MatchPlayerState ps, string id);
        /// <summary>`policy.canLevel(m, ps)`：现在允许升级吗。</summary>
        bool CanLevel(IMatchBotBuyHost m, MatchPlayerState ps);
        /// <summary>`policy.target(m, ps, id)`：这条干员的计划目标（没有为 null）。</summary>
        Dictionary<string, object> Target(IMatchBotBuyHost m, MatchPlayerState ps, string id);
        /// <summary>`policy.searchTargets(m, ps)`：还值得为它刷新的计划目标。</summary>
        List<Dictionary<string, object>> SearchTargets(IMatchBotBuyHost m, MatchPlayerState ps);
    }
}
