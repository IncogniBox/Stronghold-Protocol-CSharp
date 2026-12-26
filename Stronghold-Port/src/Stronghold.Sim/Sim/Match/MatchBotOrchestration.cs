// Stronghold.Sim / Match/MatchBotOrchestration.cs
//
// 逐行移植自原工程 server/match/bot.js 的备战编排（第 621 批）：
//   * `takeOffers`——把奖励报价里买分最高的那一份拿走（满了先拆对子）；
//   * `botPrepBegin` / `botPrepEnd` / `botPrep`——本备战的动作顺序（同步形态；演练仍需 Match.newBattle）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        /// <summary>一次备战最多刷新几次（资金先绑定它）。</summary>
        const int MAX_REFRESHES = 16;

        /// <summary>备战编排要读的一局：布阵 + 装备动作。</summary>
        public interface IMatchBotPrepHost : IMatchBotArrangeHost, IMatchBotItemsHost
        {
        }

        /// <summary>把手里排队的奖励报价挑一份拿走（按买分 / 装备档位），拿不了就丢掉这一份。</summary>
        public static void TakeOffers(IMatchBotPrepHost m, MatchPlayerState ps, IBotPolicy policy = null)
        {
            var gd = ps.gd ?? m.Gd;
            for (int guard = 0; guard < 4 && ps.offers.Count > 0; guard++)
            {
                var offer = ps.offers[0];
                var ctx = BuyContext(m, ps, policy);
                int best = -1;
                double bestS = double.NegativeInfinity;
                var slots = Get(offer, "slots") as List<object> ?? new List<object>();
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i] as Dictionary<string, object>;
                    if (s == null || Truthy(Get(s, "sold"))) continue;
                    string id = Get(s, "id") as string;
                    double sc = Equals(Get(s, "kind"), "item")
                        ? (CanUseItem(m, s) ? 10 : 1) + gd.TierOf(id) * 3
                        : BuyScore(m, ps, id, ctx);
                    // §37.69：杰西卡席位优先拿未持有的谢拉格成员（同档里最高档）；自定义策略不叠加
                    if (policy == null && Equals(Get(s, "kind"), "chess"))
                    {
                        var h = PagerPlan(m, ps);
                        if (h != null && (Get(gd.Chess(id), "bonds") as List<object> ?? new List<object>()).Contains(h.bond)
                            && !h.owned.bases.Contains(gd.BaseIdOf(id)))
                            sc += 1000 + gd.TierOf(id);
                    }
                    if (sc > bestS) { bestS = sc; best = i; }
                }
                if (best < 0) break;
                var picked = slots[best] as Dictionary<string, object>;
                if (ps.HandSlot(Get(picked, "kind") as string) < 0)
                {
                    // 规程：装备有自己的一行，先把它装到携带者身上腾格
                    if (ps.EquipHand && Equals(Get(picked, "kind"), "item")) EquipItems(m, ps);
                    else SellWeakestHand(m, ps, new SellWeakestOpts { keepPairs = false });
                }
                if (!TryDo(() => ps.PickReward(best)))
                {
                    // 拿不了（卖光 / 没位置）：丢掉这一份
                    ps.offers.RemoveAt(0);
                    ps.Dirty();
                }
            }
        }

        /// <summary>
        /// 备战前半段：奖励 → 经济（清板凳、补人、升级、再买、冻商店）→ 布阵 → 装备 → 最终布阵（默认布阵先落，
        /// 返回演练作业；`delegateRehearsal` 时可能交给宿主浏览器）。
        /// </summary>
        public static object BotPrepBegin(IMatchBotPrepHost m, MatchPlayerState ps, bool delegateRehearsal = false,
            IBotPolicy policy = null, bool adaptiveArrange = false)
        {
            if (!ps.alive || ps.ready) return null;
            m.AutoPickPersonalChoice(ps, "bot");
            ps.AutoPickCommands();
            // 0.4：先用经济侧指令，再自报本回合计划，最后走杰西卡路线
            BotUseCommand(m, ps, false);
            SelfPlan(m, ps);
            // §37.69：杰西卡座位先把持有的寻呼模块装到携带者身上，并拿走它的报价
            PagerUse(m, ps);
            // 1. 免费的奖励报价
            TakeOffers(m, ps, policy);
            // 2. 经济：卖废件、朝满编买、升级、再买（自定义策略每个升级前先布阵，见 botPrep.js arrangeBeforeLevel）
            SellJunk(m, ps, policy);
            BuyLoop(m, ps, true, 0, policy);
            TakeOffers(m, ps, policy);
            if (policy != null) Arrange(m, ps, adaptive: adaptiveArrange);
            LevelUp(m, ps, false, policy);
            BuyLoop(m, ps, false, MAX_REFRESHES, policy);
            TakeOffers(m, ps, policy);
            if (policy != null) Arrange(m, ps, adaptive: adaptiveArrange);
            LevelUp(m, ps, true, policy);
            // 0.4：计划点名要的装备 / 棋子 / 刷到目标，再把备战结束会丢的钱花光
            PlanSpend(m, ps);
            SpendDown(m, ps);
            MaybeFreeze(m, ps, policy);
            // 3. 布阵 → 4. 装备（之后用战斗标记指令、拿走新报价）→ 再布阵（装备的携带者更值钱）
            Arrange(m, ps, adaptive: adaptiveArrange);
            EquipItems(m, ps);
            if (ps.command != null)
            {
                BotUseCommand(m, ps, true);
                TakeOffers(m, ps, policy);
            }
            return Arrange(m, ps, true, deploy: true, delegateRehearsal, adaptiveArrange);
        }

        /// <summary>备战收尾：演练胜出的布阵（若胜过默认）→ 临时区 → 一个空手牌格 → 就绪。</summary>
        public static void BotPrepEnd(IMatchBotPrepHost m, MatchPlayerState ps, object job = null)
        {
            if (!ps.alive || ps.ready) return;
            if (job is RehearsalJob rj && rj.done && rj.best != null
                && !ReferenceEquals(rj.best, rj.plans[0]))
                ApplyPlan(m, ps, rj.chosen, rj.best);
            ResolveTemp(m, ps);
            if (MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0) FreeHandSlot(m, ps);
            // 下次备战卖板凳时按「现在拥有的」判新得到：此后新得到的等布阵步骤处理
            RememberOwned(ps);
            m.AutoPickPersonalChoice(ps, "bot");
            TryDo(() => ps.SetReady(true));
        }

        /// <summary>整段备战一次跑完（演练同步跑完，和 JS 的 `botPrep` 一样）。</summary>
        public static void BotPrep(IMatchBotPrepHost m, MatchPlayerState ps)
        {
            var job = BotPrepBegin(m, ps) as RehearsalJob;
            if (job != null) job.Run();
            BotPrepEnd(m, ps, job);
        }
    }
}
