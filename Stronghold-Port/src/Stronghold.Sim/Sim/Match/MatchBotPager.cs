// Stronghold.Sim / Match/MatchBotPager.cs
//
// 逐行移植自上游 0.4 `server/match/bot.js` 的 §37.69「杰西卡 → 谢拉格」商店路线（第 724o 批）：
//   * `pagerPlan` / `pagerKeeps` / `pagerShowsMissing`——这只 AI 席位还在凑谢拉格成员时的计划、保命与冻结判据；
//   * `pagerCarrier` / `pagerUse`——寻呼模块的携带者（其报价最可能给出缺的成员）与备战开始的立刻装备；
//   * `pagerBuy` / `pagerRefresh`——商店里缺的成员优先买（先卖最弱手牌），以及升级前的额外刷新。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        /// <summary>`PAGER_REFRESHES`：一个备战最多为缺的谢拉格成员额外刷新几次。</summary>
        const int PAGER_REFRESHES = 4;
        /// <summary>`PAGER_REFRESH_CHANCE`：只有一次刷新给出缺成员的概率达到它才刷。</summary>
        const double PAGER_REFRESH_CHANCE = 0.15;
        /// <summary>`PAGER_ITEM`：杰西卡【集结指示】给的寻呼模块。</summary>
        const string PAGER_ITEM = "use_equip_reward_special_goods_char_chess";

        /// <summary>`pagerPlan(m, ps)`：还差顶档成员时的 hunt 状态（否则 null）。</summary>
        public sealed class PagerHunt
        {
            public string bond;
            public int k;
            public double top;
            public BotOwned owned;
        }

        /// <summary>`pagerPlan`：这只杰西卡座位还持有不到谢拉格顶档时返回 hunt 状态。</summary>
        public static PagerHunt PagerPlan(IMatchBotBondHost m, MatchPlayerState ps, BotOwned owned = null)
        {
            if (!PagerSeat(m, ps)) return null;
            var gd = ps.gd ?? m.Gd;
            double top = TopThreshold(gd, PAGER_BOND);
            var o = owned ?? OwnedBonds(m, ps);
            int k = o.counts.TryGetValue(PAGER_BOND, out var c) ? c : 0;
            return k < top ? new PagerHunt { bond = PAGER_BOND, k = k, top = top, owned = o } : null;
        }

        /// <summary>`pagerKeeps`：杰西卡座位永远不卖（不丢）最后一份谢拉格成员。</summary>
        public static bool PagerKeeps(IMatchBotBondHost m, MatchPlayerState ps, Dictionary<string, object> piece)
        {
            if (piece == null || !Equals(Get(piece, "kind"), "chess") || !PagerSeat(m, ps)) return false;
            var gd = ps.gd ?? m.Gd;
            var bonds = Get(gd.Chess(Get(piece, "id") as string), "bonds") as List<object>;
            if (bonds == null || !bonds.Contains(PAGER_BOND)) return false;
            string baseId = gd.BaseIdOf(Get(piece, "id") as string);
            double uid = Num(Get(piece, "uid"), double.NaN);
            return !ps.AllChess().Any(q => Num(Get(q, "uid"), double.NaN) != uid
                && gd.BaseIdOf(Get(q, "id") as string) == baseId);
        }

        /// <summary>
        /// `pagerCarrier(m, ps, h)`：持有的谢拉格成员里，其报价（三条与它共享盟约的棋子，档位 ≤ 商店等级）
        /// 最可能给出一个未持有的成员的那一个；没有成员时 null（装置继续等）。
        /// </summary>
        public static Dictionary<string, object> PagerCarrier(IMatchBotBondHost m, MatchPlayerState ps, PagerHunt h)
        {
            var gd = ps.gd ?? m.Gd;
            int shopLevel = (int)Num(Get(ps.shop, "level"));
            var pool = m.PoolLefts(ps) ?? Enumerable.Empty<KeyValuePair<string, int>>();
            Dictionary<string, object> best = null;
            double bestP = -1;
            foreach (var p in ps.AllChess())
            {
                var bonds = MatchBondsMeta.PieceBonds(gd, p, null);
                if (!bonds.Contains(h.bond)) continue;
                double all = 0;
                double miss = 0;
                foreach (var kv in pool)
                {
                    if (!(kv.Value > 0)) continue;
                    var c = gd.Chess(kv.Key);
                    if (c == null || Num(Get(c, "tier")) > shopLevel) continue;
                    var cb = Get(c, "bonds") as List<object> ?? new List<object>();
                    if (!cb.Any(b => b is string bs && bonds.Contains(bs))) continue;
                    all += kv.Value;
                    if (cb.Contains(h.bond) && !h.owned.bases.Contains(gd.BaseIdOf(kv.Key))) miss += kv.Value;
                }
                double prob = all > 0 ? 1 - Math.Pow(1 - miss / all, 3) : 0;
                if (prob > bestP + 1e-9) { bestP = prob; best = p; }
            }
            return best;
        }

        /// <summary>`pagerUse(m, ps)`：备战开始时把持有的寻呼模块立刻装到携带者身上并拿走它的报价。</summary>
        public static void PagerUse(IMatchBotPrepHost m, MatchPlayerState ps)
        {
            var gd = ps.gd ?? m.Gd;
            for (int guard = 0; guard < 4; guard++)
            {
                var h = PagerPlan(m, ps);
                if (h == null) return;
                var item = ps.hand.Concat(ps.temp).FirstOrDefault(q => q != null
                    && Equals(Get(q, "kind"), "item")
                    && ItemEffect(gd.Item(Get(q, "id") as string)) == PAGER_ITEM);
                var carrier = item != null ? PagerCarrier(m, ps, h) : null;
                if (carrier == null) return;
                if (!TryDo(() => ps.Equip(Num(Get(item, "uid")), Num(Get(carrier, "uid"))))) return;
                TakeOffers(m, ps);
            }
        }

        /// <summary>`pagerBuy(m, ps)`：商店里出现未持有的谢拉格成员（同档里最高档）就买；满手牌先卖最弱的单张。</summary>
        public static bool PagerBuy(IMatchBotBuyHost m, MatchPlayerState ps)
        {
            var h = PagerPlan(m, ps);
            if (h == null) return false;
            var gd = ps.gd ?? m.Gd;
            int best = -1;
            double bestT = -1;
            double cap = ps.funds - PlannedLevelFunds(m, ps);
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i] as Dictionary<string, object>;
                if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) continue;
                if (ps.PriceOf(s) > cap) continue;
                string id = Get(s, "id") as string;
                var c = gd.Chess(id);
                var bonds = Get(c, "bonds") as List<object>;
                if (bonds == null || !bonds.Contains(h.bond) || h.owned.bases.Contains(gd.BaseIdOf(id))) continue;
                double tier = Num(Get(c, "tier"), -1);
                if (tier > bestT) { bestT = tier; best = i; }
            }
            if (best < 0) return false;
            if (MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0)
            {
                // 绝不卖带装备的棋子（装备会回手牌、又把格子占满）
                if (!SellWeakestHand(m, ps, new SellWeakestOpts { handOnly = true, keepFresh = true, keepCarriers = true }))
                    SellWeakestHand(m, ps, new SellWeakestOpts { handOnly = true, keepCarriers = true });
                if (MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0) return false;
            }
            // 卖出至少回 1 资金：这一格仍然买得起
            return TryDo(() => ps.Buy(best));
        }

        /// <summary>`pagerShowsMissing(m, ps, h)`：商店现在有没有未持有的谢拉格成员。</summary>
        public static bool PagerShowsMissing(IMatchBotBondHost m, MatchPlayerState ps, PagerHunt h = null)
        {
            h = h ?? PagerPlan(m, ps);
            if (h == null) return false;
            var gd = ps.gd ?? m.Gd;
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            foreach (var raw in slots)
            {
                var s = raw as Dictionary<string, object>;
                if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) continue;
                string id = Get(s, "id") as string;
                var bonds = Get(gd.Chess(id), "bonds") as List<object>;
                if (bonds != null && bonds.Contains(h.bond) && !h.owned.bases.Contains(gd.BaseIdOf(id))) return true;
            }
            return false;
        }

        /// <summary>
        /// `pagerRefresh(m, ps)`：杰西卡席位在填人阶段、升级之前，为缺的成员多刷一次（每备战 ≤ 4 次，
        /// 只在商店没有缺成员、且一次刷新给到它的概率 ≥ 15%、刷完仍付得起升级与最便宜缺成员时）。
        /// </summary>
        public static bool PagerRefresh(IMatchBotBuyHost m, MatchPlayerState ps)
        {
            var h = PagerPlan(m, ps);
            if (h == null) return false;
            if (ps.BotPagerHuntRound != m.Round)
            {
                ps.BotPagerHuntRound = m.Round;
                ps.BotPagerRefreshes = 0;
            }
            if (ps.BotPagerRefreshes >= PAGER_REFRESHES || PagerShowsMissing(m, ps, h)) return false;
            var gd = ps.gd ?? m.Gd;
            int shopLevel = (int)Num(Get(ps.shop, "level"));
            double minPrice = double.PositiveInfinity;
            double total = 0;
            double miss = 1;
            double slots = Math.Max(1, Num(Get(gd.ShopSlots(shopLevel), "chess"), 1));
            var pool = m.PoolLefts(ps) ?? Enumerable.Empty<KeyValuePair<string, int>>();
            foreach (var kv in pool)
                if (kv.Value > 0 && Num(Get(gd.Chess(kv.Key), "tier")) <= shopLevel) total += kv.Value;
            foreach (var kv in pool)
            {
                if (!(kv.Value > 0)) continue;
                var c = gd.Chess(kv.Key);
                if (c == null || Num(Get(c, "tier")) > shopLevel || h.owned.bases.Contains(kv.Key)) continue;
                var bonds = Get(c, "bonds") as List<object>;
                if (bonds == null || !bonds.Contains(h.bond)) continue;
                minPrice = Math.Min(minPrice, ps.PriceOf(KitShared.M(
                    "kind", "chess", "id", kv.Key, "basePrice", gd.ChessPrice(kv.Key))));
                if (total > 0) miss *= Math.Pow(1 - kv.Value / total, slots);
            }
            if (double.IsInfinity(minPrice) || 1 - miss < PAGER_REFRESH_CHANCE) return false;
            double cost = Num(Get(ps.shop, "freeRefreshes")) > 0 ? 0 : gd.RefreshPrice;
            if (ps.funds - cost < PlannedLevelFunds(m, ps) + minPrice + FundsReserve(m, ps)) return false;
            if (!TryDo(() => ps.Refresh())) return false;
            ps.BotPagerRefreshes++;
            return true;
        }

        /// <summary>`plannedLevelFunds(m, ps)`：这一回合计划升级要留下的资金。</summary>
        static double PlannedLevelFunds(IMatchBotBondHost m, MatchPlayerState ps)
        {
            var gd = ps.gd ?? m.Gd;
            int round = m.Round;
            int target = (int)Math.Min(Math.Min(LEVEL_TARGET[Math.Min(LEVEL_TARGET.Length - 1, Math.Max(0, round))],
                BOT_MAX_LEVEL), gd.MaxShopLevel);
            int levelNow = (int)Num(Get(ps.shop, "level"));
            double funds = 0;
            for (int level = levelNow; level < target; level++)
                funds += Math.Max(0, level == levelNow
                    ? Num(Get(ps.shop, "upgradePrice"))
                    : gd.UpgradeBase(level) ?? 0);
            return funds;
        }
    }
}
