// Stronghold.Sim / CallBudget.cs
//
// 逐行移植自原工程 shared/callBudget.js 中 hooks.js 用到的那部分。
using System;

namespace Stronghold.Sim
{
    public static class CallBudget
    {
        public const double PACK_CALL_BUDGET_DEFAULT = 8000;

        /// <summary>这一局这个包还能不能被调：used &lt; max。</summary>
        public static bool PackCallAllowed(double used, double max) => used < max;

        /// <summary>一本账的键（回滚与日志里的名字）：plugin:&lt;包id&gt;。</summary>
        public static string CallBudgetOwner(string packId) => "plugin:" + packId;

        /// <summary>回滚时记的那一笔错。</summary>
        public static string CallBudgetExhaustedReason(string packId, double max)
            => "pack \"" + packId + "\" exhausted its per-match call budget of " + max + " call(s) (pack.json.callBudget.max): "
               + "its hooks and timers were rolled back and the buffs it marked were removed — the match continues without this pack. "
               + "The cap can only be lowered, never raised (the engine default is " + PACK_CALL_BUDGET_DEFAULT + "): a pack that needs more must drop \"callBudget\" and stay in the module tier. "
               + "Look for a callback that runs every tick or one that schedules more work inside itself";
    }
}
