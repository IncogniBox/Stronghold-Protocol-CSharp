// Stronghold.Sim / Match/MatchBotBuy.cs
//
// 逐行移植自原工程 server/match/bot.js 的购买循环（第 619 批）：
//   * `buyLoopSteps`——朝目标阵容买 / 刷新（含满手牌先清、满阵容只买提升、保留余钱的盟约）；
//   * `maybeFreeze`——商店里那张买不起的对子第三份把整排冻住。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        /// <summary>`buyLoopSteps` 要读的一局：买分 / 刷新期望值 / 元处理器注册表。</summary>
        public interface IMatchBotBuyLoopHost : IMatchBotRefreshHost, IMatchBotCardHost
        {
        }

        /// <summary>满阵容时一次购买的最低买分（低于它宁可按刷新赌下一排）。</summary>
        const double BUY_FULL_MIN = 8;

        static double ShopNumOf(MatchPlayerState ps, string key) => Num(Get(ps.shop, key));

        /// <summary>商店里有没有一份买得起的、会让手上的对子合成的棋子。</summary>
        static bool AnyMergeAffordable(MatchPlayerState ps, List<object> slots)
        {
            foreach (var raw in slots)
            {
                var s = raw as Dictionary<string, object>;
                if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) continue;
                if (ps.PriceOf(s) > ps.funds) continue;
                if (ps.CompletesChessMerge(Get(s, "id") as string)) return true;
            }
            return false;
        }

        /// <summary>
        /// 朝阵容买 / 刷新：先补满上场人数，再补得起手的合成，然后才是升级花钱；
        /// 满手牌先卖掉最弱的一块（本备战得到的不动），满阵容只买能提升的（或比刷新更值的）。
        /// </summary>
        public static void BuyLoop(IMatchBotBuyLoopHost m, MatchPlayerState ps, bool fillOnly = false, int maxRefreshes = 0,
            IBotPolicy policy = null)
        {
            var gd = ps.gd ?? m.Gd;
            var plan = AiPlan.PlanOf(m.Round, ps, null);
            var econ = Get(plan, "economy") as Dictionary<string, object>;
            // 本备战第一次刷新计数 / 计划买入保护清单
            if (Truthy(Get(econ, "freezeSearch")) || (Get(plan, "buy") as List<object>)?.Count > 0) AdvisorPrepState(ps);
            if (Get(econ, "maxRefreshes") != null) maxRefreshes = Math.Min(maxRefreshes, (int)Num(Get(econ, "maxRefreshes")));
            int refreshes = 0;
            const double minPrice = 2;
            double reserve = FundsReserve(m, ps);
            bool customPolicy = policy != null;
            var wantedSlots = new HashSet<int>();
            // 拥有的棋子不变时复用上一次的最佳阵容（刷新只换商店）
            string memoKey = null;
            BotLineup memoCur = null;
            for (int guard = 0; guard < 40; guard++)
            {
                // §37.69：杰西卡席位先买商店里的缺成员（买到后重算这一轮）；自定义策略不叠加
                if (!customPolicy && PagerBuy(m, ps)) { memoKey = null; memoCur = null; continue; }
                // §35.63 / §37.35：只为了层数 / 资金的买卖与刷新（补人阶段不跑）
                if (!customPolicy && !fillOnly && TradeOnce(m, ps, () => BuyContext(m, ps)))
                {
                    memoKey = null;
                    memoCur = null;
                    continue;
                }
                if (!customPolicy && !fillOnly && LayerRefresh(m, ps)) { refreshes++; continue; }
                // 0.4：自定义策略每轮先拿奖励（合成奖励可能在升级前再开一次合成）
                if (policy != null) TakeOffers(m as IMatchBotPrepHost, ps, policy);
                if (customPolicy && !fillOnly && policy.CanLevel(m, ps))
                {
                    double oldLevel = Num(Get(ps.shop, "level"));
                    LevelUp(m, ps, false, policy);
                    if (Num(Get(ps.shop, "level")) != oldLevel) { memoKey = null; memoCur = null; continue; }
                }
                var ctx = BuyContext(m, ps, policy);
                var owned = ps.AllChess();
                int ownedN = owned.Count;
                string ownKey = string.Join(",", owned.Select(p => string.Format("{0}:{1}:{2}",
                    Num(Get(p, "uid")), Get(p, "id"),
                    (Get(p, "items") as List<object> ?? new List<object>()).Count)))
                    + "|" + (ctx.focus ?? "null") + "|" + (ctx.second ?? "null");
                bool boardFull = ownedN >= ps.DeployCap;
                // §35.14：计划点名要升的等级还差钱时，fill 阶段也只买合成（把升级的钱留住）
                bool floorPending = (PlanLevel(plan) ?? 0) > Num(Get(ps.shop, "level"))
                    && ps.funds >= Math.Max(0, Num(Get(ps.shop, "upgradePrice")));
                // 第一轮先把人补满，之后把买得起的合成补完（在升级花钱之前）
                bool mergesOnly = fillOnly && (boardFull || floorPending);
                // 手牌快满时先把最弱的一块腾出来；本备战得到的不动
                int used = ps.hand.Count(p => p != null);
                int handCap = ps.handSize > 0 ? ps.handSize : gd.BenchSize;
                if (used >= handCap - 1 && ownedN > ps.DeployCap)
                    SellWeakestHand(m, ps, new SellWeakestOpts { keepFresh = true });
                var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
                // 满手牌连会立刻合成 / 计划点名的也买不了：先卖掉最弱的手牌（同样不动本备战的）
                bool NeedsHandRoom = slots.Any(raw =>
                {
                    var s = raw as Dictionary<string, object>;
                    if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) return false;
                    if (ps.PriceOf(s) > ps.funds) return false;
                    string id = Get(s, "id") as string;
                    return ps.CompletesChessMerge(id)
                        || (!mergesOnly && AiPlan.PlanBuyTarget(m.Round, ps, id));
                });
                if (MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0 && NeedsHandRoom)
                    SellWeakestHand(m, ps, new SellWeakestOpts { handOnly = true, keepFresh = true });
                int best = -1;
                double bestS = 0;
                double bestPrice = double.PositiveInfinity;
                bool bestMerges = false;
                BotLineup cur = null;
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i] as Dictionary<string, object>;
                    if (s == null || Truthy(Get(s, "sold"))) continue;
                    double price = ps.PriceOf(s);
                    if (price > ps.funds) continue;
                    string id = Get(s, "id") as string;
                    double sc;
                    bool merges = false;
                    bool core = false;
                    if (Equals(Get(s, "kind"), "chess"))
                    {
                        merges = ps.CompletesChessMerge(id);
                        string baseId = gd.BaseIdOf(id);
                        core = customPolicy && policy.Core(m, ps, id);
                        if (customPolicy)
                        {
                            if (fillOnly && !merges && policy.CanLevel(m, ps)) continue;
                            var target = policy.Target(m, ps, id);
                            bool hasElite = ps.AllChess().Any(p => gd.BaseIdOf(Get(p, "id") as string) == baseId
                                && gd.IsGolden(Get(p, "id") as string));
                            if (!gd.IsGolden(id) && (hasElite
                                || (target != null && Num(Get(target, "copies")) == 1 && ctx.owned.bases.Contains(baseId))))
                                continue;
                            if (merges && !core && DeferPolicyMerge(m, ps, price, policy)) continue;
                            if (fillOnly && !core && policy.CanLevel(m, ps)
                                && (!merges || ps.funds >= Math.Max(0, ShopNumOf(ps, "upgradePrice")) + price)) continue;
                        }
                        // §37.35：升级前，开局策略自带核心盟约的新成员按合成同等待遇买
                        bool bandStep = fillOnly && !customPolicy && ctx.focus != null && ctx.focus == BandMain(m, ps)
                            && !ctx.owned.bases.Contains(baseId) && MatchBoard.CountFree(ps.hand.Cast<object>().ToList()) >= 3
                            && (Get(gd.Chess(id), "bonds") as List<object> ?? new List<object>()).Contains(ctx.focus)
                            && CoreGap(m, ctx.focus, ctx.owned, ps) != null;
                        if (MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0 || (mergesOnly && !merges && !bandStep)) continue;
                        if (boardFull && !merges && ps.funds - price < reserve) continue; // 留着本金（坎诺特）
                        sc = BuyScore(m, ps, id, ctx) - price;
                        // §35.63：focus 核心盟约还缺成员、且板凳留得出 3 格时，即使阵容已满也买
                        bool coreStep = ctx.focus != null && !ctx.owned.bases.Contains(baseId)
                            && MatchBoard.CountFree(ps.hand.Cast<object>().ToList()) >= 3
                            && (Get(gd.Chess(id), "bonds") as List<object> ?? new List<object>()).Contains(ctx.focus)
                            && CoreGap(m, ctx.focus, ctx.owned, ps) != null;
                        if (boardFull && !merges && !AiPlan.PlanBuyTarget(m.Round, ps, id) && !coreStep)
                        {
                            if (!(ctx.copies.TryGetValue(baseId, out var copies) && copies > 0))
                            {
                                // 满阵容时新干员必须真的提升阵容
                                if (cur == null)
                                {
                                    if (memoCur == null || memoKey != ownKey)
                                    {
                                        memoKey = ownKey;
                                        memoCur = ChooseLineup(m, ps, ctx);
                                    }
                                    cur = memoCur;
                                }
                                double gain = LineupGain(m, ps, id, ctx, cur);
                                if (gain <= 2 && !core) continue;
                                sc += Math.Min(15, gain * 0.5);
                            }
                            else if (gd.IsGolden(id)
                                || (!ctx.keep.Contains(baseId) && !(ctx.pairs < MAX_PAIRS
                                    && ChessTierOr(gd, id, 6) <= 3
                                    && MatchBoard.CountFree(ps.hand.Cast<object>().ToList()) >= 3)))
                            {
                                // 非 keeper 的第二份、没位置再养一对：只是占地方（以后还要亏本卖）
                                continue;
                            }
                        }
                        if (!boardFull) sc += 8;
                    }
                    else
                    {
                        if (fillOnly) continue;
                        if (customPolicy)
                        {
                            // 0.4：自定义策略不买装备，除非还能升级 / 还有可搜目标能刷到
                            bool canRefreshNow = refreshes < maxRefreshes
                                && ps.funds >= (ShopNumOf(ps, "freeRefreshes") > 0 ? 0 : gd.RefreshPrice)
                                    + (ShopNumOf(ps, "freeRefreshes") > 0 ? 0 : Math.Max(minPrice, reserve));
                            bool searchable = policy.SearchTargets(m, ps).Any(t =>
                            {
                                string baseId = Get(t, "base") as string;
                                double cost = gd.ChessPrice(baseId);
                                return ps.funds >= (ShopNumOf(ps, "freeRefreshes") > 0 ? 0 : gd.RefreshPrice) + cost;
                            });
                            if (policy.CanLevel(m, ps) || (canRefreshNow
                                && MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) >= 0 && searchable)) continue;
                        }
                        bool requested = AiPlan.PlanItemWanted(m.Round, ps, id);
                        // §37.39：商店装备只买「能合成装备」或计划 / §37.41 点名要的
                        bool wanted = !customPolicy && ShopItemWanted(m, ps, id, ctx);
                        bool itemMerge = ps.CompletesItemMerge(id);
                        if (!customPolicy && !requested && !wanted && !itemMerge) continue;
                        if (requested && !wanted && !itemMerge && !PlanItemRoom(m, ps, s)) continue;
                        if (!CanUseItem(m, KitShared.M("id", id))) continue;
                        if (ps.HandSlot("item") < 0) continue;
                        if (ps.funds - price < reserve && !itemMerge) continue;
                        var rec = gd.Item(id);
                        int carriers = ps.board.Values.Count(p =>
                            Equals(Get(p, "kind"), "chess") && SlotFree(ps, p, rec));
                        if (carriers == 0 && !requested) continue;
                        sc = 6 + gd.TierOf(id) * 3 - price + (itemMerge ? 10 : 0)
                            + (requested ? 24 : 0) + (wanted ? WANTED_ITEM : 0);
                        if (wanted) wantedSlots.Add(i);
                    }
                    bool mergeNow = Equals(Get(s, "kind"), "chess") && ps.CompletesChessMerge(id)
                        && (!customPolicy || policy.Core(m, ps, id));
                    bool mergeFirst = policy != null && mergeNow != bestMerges;
                    bool betterScore = sc > bestS + 1e-9
                        || (best >= 0 && Math.Abs(sc - bestS) <= 1e-9 && price < bestPrice);
                    if (mergeFirst ? mergeNow : betterScore)
                    {
                        bestS = sc;
                        best = i;
                        bestPrice = price;
                        bestMerges = mergeNow;
                    }
                }
                // 备战结束剩下的钱会丢：只要还买得起就刷新（保留余钱的盟约只留到本金；免费刷新必用）
                double refreshCost = ShopNumOf(ps, "freeRefreshes") > 0 ? 0 : gd.RefreshPrice;
                double refreshAbove = Get(econ, "refreshAbove") != null ? Num(Get(econ, "refreshAbove")) : 0;
                bool canRefresh = refreshes < maxRefreshes
                    && ps.funds - refreshCost >= refreshAbove
                    && ps.funds >= refreshCost + (refreshCost > 0 ? Math.Max(minPrice, reserve) : minPrice);
                // 满阵容只买提升它的（合成进度、阵容升级），且要比这笔钱能换来的刷新更值
                bool buy = best >= 0 && bestS >= (boardFull ? BUY_FULL_MIN : 3);
                if (buy && boardFull && canRefresh && !bestMerges && !wantedSlots.Contains(best))
                {
                    double price = Math.Max(1, ps.PriceOf(slots[best] as Dictionary<string, object>));
                    if (bestS < RefreshValue(m, ps, ctx) * price / Math.Max(1, refreshCost)) buy = false;
                }
                if (buy)
                {
                    var prep = m as IMatchBotPrepHost;
                    if (prep == null)
                    {
                        if (!TryDo(() => ps.Buy(best))) return;
                        continue;
                    }
                    var bought = slots[best] as Dictionary<string, object>;
                    if (!BuyOffer(prep, ps, best)) return;
                    // §37.41：玩偶装上即消耗，不占一整轮的手牌格
                    if (bought != null && Equals(Get(bought, "kind"), "item")
                        && DollItem(m, ps, Get(bought, "id") as string))
                    {
                        var piece = ps.ItemCards().FirstOrDefault(p => p != null
                            && (Get(p, "id") as string) == (Get(bought, "id") as string));
                        var target = piece != null ? ItemTarget(m, ps, piece, BuyContext(m, ps)) : null;
                        if (target != null) TryDo(() => ps.Equip(Num(Get(piece, "uid")), Num(Get(target, "uid"))));
                    }
                    continue;
                }
                // §37.69：升级前的额外刷新只为缺的谢拉格成员；商店里已经有缺成员时不许刷新掉它；自定义策略不叠加
                if (!customPolicy && fillOnly && PagerRefresh(m, ps)) continue;
                if (!customPolicy && PagerShowsMissing(m, ps)) return;
                if (canRefresh)
                {
                    // §37.71：买不起的计划目标先冻住商店，别刷新掉
                    bool unaffordablePlan = slots.Any(raw =>
                    {
                        var s = raw as Dictionary<string, object>;
                        return s != null && !Truthy(Get(s, "sold")) && Equals(Get(s, "kind"), "chess")
                            && AiPlan.PlanBuyTarget(m.Round, ps, Get(s, "id") as string) && ps.PriceOf(s) > ps.funds;
                    });
                    if (unaffordablePlan) { MaybeFreeze(m, ps); return; }
                    if (!TryDo(() => ps.Refresh())) return;
                    refreshes++;
                    continue;
                }
                return;
            }
        }

        /// <summary>`advisorPrepState(m, ps)`：本备战计划买入的保护清单 + 第一次刷新前的计数。</summary>
        static HashSet<double> AdvisorPrepState(MatchPlayerState ps)
        {
            if (ps.AdvisorBoughtRound != ps.m.Round)
            {
                ps.AdvisorBoughtRound = ps.m.Round;
                ps.AdvisorBoughtUids = new HashSet<double>();
                ps.AdvisorRefreshStart = Num(Get(ps.stats, "refreshes"));
            }
            return ps.AdvisorBoughtUids ?? (ps.AdvisorBoughtUids = new HashSet<double>());
        }

        /// <summary>`buyOffer` 的只买那一半：买一格，并把计划点名的棋子记进保护清单。</summary>
        public static bool BuySlot(IMatchBotBuyLoopHost m, MatchPlayerState ps, int index)
        {
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            if (index < 0 || index >= slots.Count) return false;
            var slot = slots[index] as Dictionary<string, object>;
            string id = Get(slot, "id") as string;
            bool protect = slot != null && Equals(Get(slot, "kind"), "chess")
                && AiPlan.PlanBuyTarget(m.Round, ps, id);
            HashSet<double> before = protect
                ? new HashSet<double>(ps.AllChess().Select(p => Num(Get(p, "uid")))) : null;
            if (!TryDo(() => ps.Buy(index))) return false;
            if (protect)
            {
                var bought = AdvisorPrepState(ps);
                string baseId = m.Gd.BaseIdOf(id);
                foreach (var p in ps.AllChess())
                    if (!before.Contains(Num(Get(p, "uid"))) && m.Gd.BaseIdOf(Get(p, "id") as string) == baseId)
                        bought.Add(Num(Get(p, "uid")));
            }
            return true;
        }

        /// <summary>`buyOffer(m, ps, index)`：买一格；计划要的装备买完立刻装备。</summary>
        public static bool BuyOffer(IMatchBotPrepHost m, MatchPlayerState ps, int index)
        {
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            if (index < 0 || index >= slots.Count) return false;
            var slot = slots[index] as Dictionary<string, object>;
            string id = Get(slot, "id") as string;
            if (!BuySlot(m, ps, index)) return false;
            // [ASSUMED] 购买之间就装备，免得几件装备抢同一个空位
            if (Equals(Get(slot, "kind"), "item") && AiPlan.PlanItemWanted(m.Round, ps, id)) EquipItems(m, ps);
            return true;
        }

        /// <summary>`planTargetBuy(m, ps)`：计划点名的棋子还买得起就买一格。</summary>
        public static bool PlanTargetBuy(IMatchBotPrepHost m, MatchPlayerState ps)
        {
            if (MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0) return false;
            double reserve = FundsReserve(m, ps);
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i] as Dictionary<string, object>;
                if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) continue;
                string id = Get(s, "id") as string;
                if (!AiPlan.PlanBuyTarget(m.Round, ps, id) || ps.PriceOf(s) > ps.funds - reserve) continue;
                if (!BuyOffer(m, ps, i)) return false;
                TakeOffers(m, ps);
                return true;
            }
            return false;
        }

        /// <summary>`planItemRoom(m, ps, slot)`：只给计划点名要买的装备腾位置（有直接携带者或两个空手牌格）。</summary>
        static bool PlanItemRoom(IMatchBotBuyHost m, MatchPlayerState ps, Dictionary<string, object> slot)
        {
            int free = MatchBoard.CountFree((ps.EquipHand
                ? ps.temp.Take(PlayerCommon.TEMP_SIZE).Cast<object>().ToList()
                : ps.hand.Cast<object>().ToList()));
            if (free == 0) return false;
            var probe = KitShared.M("kind", "item", "id", Get(slot, "id"));
            bool immediate = Equals(Get(m.Gd.Item(Get(slot, "id") as string), "itemType"), "EQUIP")
                && ItemTarget(m, ps, probe, BuyContext(m, ps)) != null;
            return immediate || free >= 2;
        }

        /// <summary>`canFreezeSearch(m, ps, eligible)`：计划要求刷到某个目标时，允许继续刷新（到此为止的上限 / 现金）。</summary>
        static bool CanFreezeSearch(IMatchBotPrepHost m, MatchPlayerState ps, List<string> eligible)
        {
            var plan = AiPlan.PlanOf(m.Round, ps, null);
            var econ = Get(plan, "economy") as Dictionary<string, object>;
            if (!Truthy(Get(econ, "freezeSearch")) || MatchBoard.CountFree(ps.hand.Cast<object>().ToList()) <= 1)
                return false;
            AdvisorPrepState(ps);
            double price = Num(Get(ps.shop, "freeRefreshes")) > 0 ? 0 : m.Gd.RefreshPrice;
            double maxRefreshes = Get(econ, "maxRefreshes") != null ? Num(Get(econ, "maxRefreshes")) : MAX_REFRESHES;
            if (Num(Get(ps.stats, "refreshes")) - ps.AdvisorRefreshStart >= maxRefreshes || ps.funds < price)
                return false;
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            return eligible.Any(id => AiPlan.PlanBuyTarget(m.Round, ps, id)
                && !slots.Any(raw => raw is Dictionary<string, object> s && !Truthy(Get(s, "sold"))
                    && Equals(Get(s, "kind"), "chess")
                    && m.Gd.BaseIdOf(Get(s, "id") as string) == m.Gd.BaseIdOf(id))
                && ps.PriceOf(KitShared.M("kind", "chess", "id", id, "basePrice", m.Gd.ChessPrice(id))) > ps.funds - price);
        }

        /// <summary>`planSpendSteps(m, ps)`：计划点名的装备 / 棋子 / 刷到目标——只在这些字段存在时生效。</summary>
        public static void PlanSpend(IMatchBotPrepHost m, MatchPlayerState ps)
        {
            var plan = AiPlan.PlanOf(m.Round, ps, null);
            var items = Get(plan, "items") as Dictionary<string, object>;
            var econ = Get(plan, "economy") as Dictionary<string, object>;
            bool need = (Get(items, "buy") as List<object>)?.Count > 0
                || (Get(plan, "buy") as List<object>)?.Count > 0 || Truthy(Get(econ, "freezeSearch"));
            if (!need) return;
            AdvisorPrepState(ps);
            double reserve = FundsReserve(m, ps);
            for (int guard = 0; guard < 16; guard++)
            {
                var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
                int item = -1;
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i] as Dictionary<string, object>;
                    if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "item")) continue;
                    string id = Get(s, "id") as string;
                    if (AiPlan.PlanItemWanted(m.Round, ps, id) && ps.PriceOf(s) <= ps.funds - reserve
                        && PlanItemRoom(m, ps, s)) { item = i; break; }
                }
                if (item >= 0)
                {
                    if (!BuyOffer(m, ps, item)) return;
                    continue;
                }
                if (PlanTargetBuy(m, ps)) continue;
                var eligible = new List<string>();
                foreach (var kv in m.PoolEntries(ps) ?? Enumerable.Empty<KeyValuePair<string, (int left, int tier)>>())
                    if (kv.Value.left > 0 && kv.Value.tier <= Num(Get(ps.shop, "level"))) eligible.Add(kv.Key);
                foreach (var kv in ps.DiyRollEntries()) eligible.Add(kv.Key);
                if (!CanFreezeSearch(m, ps, eligible) || !TryDo(() => ps.Refresh())) return;
                TakeOffers(m, ps);
            }
        }

        /// <summary>`spendDown(m, ps)`：备战结束剩下的钱会丢——买到不能买为止（保留本金的策略除外）。</summary>
        public static void SpendDown(IMatchBotPrepHost m, MatchPlayerState ps)
        {
            if (MatchBandCommands.KeepsFunds(ps)) return;
            var gd = ps.gd ?? m.Gd;
            for (int guard = 0; guard < 4; guard++)
            {
                for (int i = 0; i < 6 && PagerBuy(m, ps); i++) { }
                for (int i = 0; i < 6 && PlanTargetBuy(m, ps); i++) { }
                if (PagerShowsMissing(m, ps)) return;
                var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
                bool hold = Truthy(Get(ps.shop, "frozen")) || slots.Any(raw =>
                {
                    var s = raw as Dictionary<string, object>;
                    if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) return false;
                    string id = Get(s, "id") as string;
                    return ps.CompletesChessMerge(id) || AiPlan.PlanBuyTarget(m.Round, ps, id);
                });
                if (hold) return;
                double cost = Num(Get(ps.shop, "freeRefreshes")) > 0 ? 0 : gd.RefreshPrice;
                if (ps.funds < cost || (cost == 0 && guard > 0) || !TryDo(() => ps.Refresh())) return;
                TakeOffers(m, ps);
            }
        }

        /// <summary>`deferPolicyMerge`：只在「确定买得起的一次升级」前推迟可选合成。</summary>
        static bool DeferPolicyMerge(IMatchBotBuyHost m, MatchPlayerState ps, double purchasePrice, IBotPolicy policy)
        {
            if (policy == null || ShopNumOf(ps, "level") >= 4 || ps.lp <= 10 || ps.DeployCount < ps.DeployCap) return false;
            if (!policy.CanLevel(m, ps) || ps.funds < Math.Max(0, ShopNumOf(ps, "upgradePrice")) + purchasePrice) return false;
            var previous = (m as IMatchBotResultHost)?.LastResult(ps.playerId);
            if (previous == null) return false;
            var leaked = Get(previous, "leaked") as List<object> ?? new List<object>();
            return !leaked.Any(l => !(Get(l, "counted") is bool counted && !counted));
        }

        /// <summary>`chessRec(m, id, ps)?.tier ?? dflt`。</summary>
        static double ChessTierOr(IMatchGameData gd, string id, double dflt)
        {
            var rec = gd.Chess(id);
            if (rec == null) return dflt;
            var tier = Get(rec, "tier");
            return tier == null ? dflt : Num(tier, dflt);
        }

        /// <summary>
        /// 商店里有一份「会补上手上对子、但现在买不起」的棋子就把商店冻住（免费）：
        /// 下一回合开始只留下没卖掉的、解冻的格重摇。
        /// </summary>
        public static void MaybeFreeze(IMatchBotBondHost m, MatchPlayerState ps, IBotPolicy policy = null)
        {
            if (Truthy(Get(ps.shop, "frozen"))) return;
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            var mb = m as IMatchBotBuyHost;
            bool hit = slots.Any(raw =>
            {
                var s = raw as Dictionary<string, object>;
                if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) return false;
                if (ps.PriceOf(s) <= ps.funds) return false;
                string id = Get(s, "id") as string;
                bool wanted = ps.CompletesChessMerge(id) || AiPlan.PlanBuyTarget(m.Round, ps, id);
                if (!wanted) return false;
                return policy == null || (mb != null && (policy.Core(mb, ps, id)
                    || BuyScoreOf(mb, ps, id, policy) >= 60));
            });
            if (hit) TryDo(() => ps.Freeze());
            // §37.69：杰西卡席位买不起的谢拉格缺成员留到下一回合（自定义策略不叠加）
            else if (policy == null && PagerShowsMissing(m, ps)) TryDo(() => ps.Freeze());
        }
    }
}
