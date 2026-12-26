// Stronghold.Sim / Match/MatchBotItems.cs
//
// 逐行移植自原工程 server/match/bot.js 的备战装备动作（第 620 批）：
//   * `useArt`——画卷 / 教鞭 / 神秘顾客的落点；教鞭只在完美战斗且 LP 有余时用；
//   * `equipItems`——手牌 / 临时区的装备逐件给 `itemTarget`，法术走 `useArt`；
//   * `makeHandRoom` / `freeHandSlot`——为值得留的装备腾手牌格；
//   * `resolveTemp`——就绪前清空临时区。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        /// <summary>备战装备动作要读的一局：买分面 + 上一场结果 + 教鞭的个人选择。</summary>
        public interface IMatchBotItemsHost : IMatchBotBuyLoopHost, IMatchBotResultHost
        {
            /// <summary>`m.autoPickPersonalChoice(ps, 'bot')`。</summary>
            void AutoPickPersonalChoice(MatchPlayerState ps, string who);
        }

        /// <summary>`isBountyArt`：这件法术会给自己的下一场加悬赏（`trap_create_self_choice`）。</summary>
        static bool IsBountyArt(IMatchGameData gd, string itemId)
        {
            var rec = gd.Item(itemId);
            return rec != null && Get(rec, "buffs") is List<object> buffs
                && buffs.Any(b => b is Dictionary<string, object> d
                    && (Get(d, "key") as string) == "trap_create_self_choice");
        }

        static List<string> BuffKeys(IMatchGameData gd, string itemId)
        {
            var rec = gd.Item(itemId);
            return (Get(rec, "buffs") as List<object> ?? new List<object>())
                .Select(b => Get(b, "key") as string).ToList();
        }

        /// <summary>
        /// 用一张法术：画卷复制它那格（射程 = 本格 + 前一格）上最有价值的干员（要先有手牌空位放副本）；
        /// 教鞭开一次计分的个人悬赏，神秘顾客加一份随机悬赏——只在上一场完美且 LP 有余时用；
        /// 其余法术放到第一格。
        /// </summary>
        public static void UseArt(IMatchBotItemsHost m, MatchPlayerState ps,
            Dictionary<string, object> item, BotBuyContext ctx)
        {
            string id = Get(item, "id") as string;
            var keys = BuffKeys(m.Gd, id);
            if (keys.Contains("trap_copy_front_char"))
            {
                if (MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0) return;
                var list = ps.board.Entries
                    .Where(kv => Equals(Get(kv.Value, "kind"), "chess"))
                    .Select((kv, i) => (key: kv.Key, p: kv.Value, i)).ToList();
                list.Sort((a, b) =>
                {
                    double d = PieceValue(m, ps, b.p, ctx) - PieceValue(m, ps, a.p, ctx);
                    if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                    double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                    if (!double.IsNaN(du) && du != 0) return Math.Sign(du);
                    return a.i - b.i;
                });
                if (list.Count == 0) return;
                var rc = MatchBoard.ParseKey(list[0].key);
                double uid = Num(Get(item, "uid"));
                TryDo(() => ps.UseArt(uid, rc[0], rc[1]));
                return;
            }
            if (keys.Contains("trap_create_self_choice"))
            {
                if (!LastPerfect(m, ps) || ps.lp < 10) return; // 留着以后用
                var key = ps.board.Entries.Select(kv => kv.Key).FirstOrDefault();
                if (key != null)
                {
                    var rc = MatchBoard.ParseKey(key);
                    double uid = Num(Get(item, "uid"));
                    if (TryDo(() => ps.UseArt(uid, rc[0], rc[1])))
                        m.AutoPickPersonalChoice(ps, "bot");
                }
                return;
            }
            var first = ps.board.Entries.Select(kv => kv.Key).FirstOrDefault();
            if (first != null)
            {
                var rc = MatchBoard.ParseKey(first);
                double uid = Num(Get(item, "uid"));
                TryDo(() => ps.UseArt(uid, rc[0], rc[1]));
            }
        }

        /// <summary>0.4 `ELITE_ITEM_TIER`：博士投影等「立刻晋升」类装备等到场上有这个阶级的普通干员。</summary>
        const double ELITE_ITEM_TIER = 4;
        /// <summary>0.4 `WANTED_ITEM`：§37.41 点名要买的装备（晋升 / 玩偶 / 转职 / 借装备）越过刷新比较的加分。</summary>
        const double WANTED_ITEM = 40;
        /// <summary>0.4 `DOLL_ROUNDS_LEFT`：精打细算玩偶在最终攻势前还剩多少回合才买。</summary>
        const double DOLL_ROUNDS_LEFT = 5;
        /// <summary>0.4 `NINE_FROM`：几回合起为顶层超上限的 focus 留一件转职装备。</summary>
        const double NINE_FROM = 6;
        /// <summary>0.4 `LEND_MEMBERS` / `LEND_TIER`：借装备策略的成员数与最低装备阶级。</summary>
        const double LEND_MEMBERS = 4;
        const double LEND_TIER = 3;

        /// <summary>`eliteItem(m, ps, id)`：这件商店装备能让一个已上场普通干员变精锐 / 补上精锐那一份。</summary>
        public static bool EliteItem(IMatchBotBuyHost m, MatchPlayerState ps, string id)
        {
            var gd = ps.gd ?? m.Gd;
            var rec = gd.Item(id);
            switch (EffectKey(rec))
            {
                case "equip_round_start_upgrade_char":
                    return m.Round < gd.BossRound && ps.board.Values.Any(p =>
                        Equals(Get(p, "kind"), "chess") && !gd.IsGolden(Get(p, "id") as string)
                        && gd.TierOf(Get(p, "id") as string) >= ELITE_ITEM_TIER && SlotFree(ps, p, rec));
                case "use_equip_reward_char_chess":
                    foreach (var kv in CopyCounts(gd, ps))
                    {
                        if (kv.Value + 1 < MergeNeed(m, kv.Key) || gd.TierOf(kv.Key) < ELITE_ITEM_TIER) continue;
                        if (ItemEffect(rec) == "use_equip_reward_same_tier") return true;
                        if ((m.PoolLefts(ps) ?? Enumerable.Empty<KeyValuePair<string, int>>())
                            .Any(e => e.Key == kv.Key && e.Value > 0)) return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>`dollItem(m, ps, id)`：单人局里的精打细算 / 见钱眼开玩偶（买完立刻装备消耗）。</summary>
        public static bool DollItem(IMatchBotBuyHost m, MatchPlayerState ps, string id)
        {
            if (!m.IsSolo) return false;
            string key = EffectKey((ps.gd ?? m.Gd).Item(id));
            if (key == "gain_coin_when_round_start") return m.Gd.BossRound - m.Round >= DOLL_ROUNDS_LEFT;
            if (key == "use_equip_gain_coin_when_next_round_start") return m.Round < m.Gd.BossRound;
            return false;
        }

        /// <summary>`nineItem(m, ps, id, ctx)`：§37.41——顶层超上限的 focus 留一件转职装备给缪尔赛思。</summary>
        public static bool NineItem(IMatchBotBuyHost m, MatchPlayerState ps, string id, BotBuyContext ctx)
        {
            var gd = ps.gd ?? m.Gd;
            var rec = gd.Item(id);
            if (rec == null || Truthy(Get(rec, "canGiveBond")) || ctx.focus == null
                || (Get(rec, "giveBondId") as string) != ctx.focus || !TopAboveCap(gd, ps, ctx.focus))
                return false;
            return m.Round >= NINE_FROM && m.Round < gd.BossRound
                && MatchBoard.CountFree(ps.hand.Cast<object>().ToList()) >= 2
                && !HoldsBondItem(gd, ps, ctx.focus);
        }

        /// <summary>`lendItem(m, ps, id, ctx)`：§37.44——借装备的策略给 focus 成员买一件可借的战斗装备。</summary>
        public static bool LendItem(IMatchBotBuyHost m, MatchPlayerState ps, string id, BotBuyContext ctx)
        {
            double lent = LendsEquipment(ps.gd ?? m.Gd, ps, ctx.focus);
            if (lent == 0 || (ctx.owned.counts.TryGetValue(ctx.focus ?? "", out var own) ? own : 0) < LEND_MEMBERS)
                return false;
            var gd = ps.gd ?? m.Gd;
            var rec = gd.Item(id);
            if (rec == null || !Equals(Get(rec, "itemType"), "EQUIP")
                || Num(Get(rec, "tier")) < LEND_TIER || Num(Get(rec, "tier")) > lent
                || Get(rec, "giveBondId") != null || Truthy(Get(rec, "canGiveBond"))) return false;
            string key = ItemEffect(rec);
            if ((Get(rec, "kind") as string)?.StartsWith("consume", StringComparison.Ordinal) == true
                || string.IsNullOrEmpty(key) || key.StartsWith("use_", StringComparison.Ordinal)
                || key.Contains("coin")) return false;
            return ps.board.Values.Any(p => Equals(Get(p, "kind"), "chess")
                && (Get(gd.Chess(Get(p, "id") as string), "bonds") as List<object> ?? new List<object>()).Contains(ctx.focus)
                && SlotFree(ps, p, rec));
        }

        /// <summary>`shopItemWanted(m, ps, id, ctx)`：§37.41 商店里越过普通装备规则也要买的装备。</summary>
        public static bool ShopItemWanted(IMatchBotBuyHost m, MatchPlayerState ps, string id, BotBuyContext ctx)
            => EliteItem(m, ps, id) || DollItem(m, ps, id) || NineItem(m, ps, id, ctx) || LendItem(m, ps, id, ctx);

        /// <summary>A loose piece: a bond item (giveBondId, not a 变形同构体).</summary>
        public static bool IsBondItem(IMatchGameData gd, Dictionary<string, object> p)
        {
            if (p == null || !Equals(Get(p, "kind"), "item")) return false;
            var rec = gd.Item(Get(p, "id") as string);
            return rec != null && Get(rec, "giveBondId") is string && !Truthy(Get(rec, "canGiveBond"));
        }

        /// <summary>A loose piece: a 变形同构体 (canGiveBond).</summary>
        public static bool IsMorph(IMatchGameData gd, Dictionary<string, object> p)
        {
            if (p == null || !Equals(Get(p, "kind"), "item")) return false;
            return Truthy(Get(gd.Item(Get(p, "id") as string), "canGiveBond"));
        }

        static string GiveBondId(IMatchGameData gd, string itemId)
            => Get(gd.Item(itemId), "giveBondId") as string;

        /// <summary>`topAboveCap(m, ps, bond)`：这条盟约的顶层阈值超过部署上限（如炎 9）。</summary>
        public static bool TopAboveCap(IMatchGameData gd, MatchPlayerState ps, string bond)
        {
            if (bond == null) return false;
            var th = Get(gd.Bond(bond), "thresholds") as List<object>;
            return th != null && th.Count > 0 && Num(th[th.Count - 1]) > ps.DeployCap;
        }

        /// <summary>`holdsBondItem(m, ps, bond)`：手上留着一件这条盟约的转职装备。</summary>
        public static bool HoldsBondItem(IMatchGameData gd, MatchPlayerState ps, string bond)
            => ps.ItemCards().Any(p => IsBondItem(gd, p) && GiveBondId(gd, Get(p, "id") as string) == bond);

        /// <summary>`bringsMorph(m, ps, id)`：这名干员的获得时特质会给一个变形同构体。</summary>
        public static bool BringsMorph(IMatchGameData gd, string id)
        {
            var c = gd.Chess(id);
            foreach (var raw in Get(c, "garrisonIds") as List<object> ?? new List<object>())
            {
                var g = gd.Garrison(raw as string);
                if (!Equals(Get(g, "effectType"), "SERVER_GAIN_EQUIP")) continue;
                if (Truthy(Get(gd.Item(Get(Get(g, "bbStr"), "chess") as string), "canGiveBond"))) return true;
            }
            return false;
        }

        /// <summary>`sellMorphBringers(m, ps)`：§37.42——带变形同构体的普通干员到手就卖（focus 顶层需要调和时除外）。</summary>
        public static void SellMorphBringers(IMatchBotItemsHost m, MatchPlayerState ps)
        {
            if (!ps.AllChess().Any(p => BringsMorph(m.Gd, Get(p, "id") as string))) return;
            var ctx = BuyContext(m, ps);
            foreach (var p in ps.AllChess())
            {
                string id = Get(p, "id") as string;
                bool sell = !m.Gd.IsGolden(id) && BringsMorph(m.Gd, id)
                    && !(ctx.focus != null && TopAboveCap(m.Gd, ps, ctx.focus));
                if (sell && !AiEconomy.PlanProtected(m.Gd, m.Round, ps, p)) TryDo(() => ps.Sell(Num(Get(p, "uid"))));
            }
        }

        /// <summary>
        /// `morphPlan(m, ps, morph, ctx)`：变形同构体给谁 —— 上场集里装上（可与一件留着的转职装备一起）让阵容分涨得最多的人。
        /// </summary>
        public static (Dictionary<string, object> P, Dictionary<string, object> X, double gain)? MorphPlan(
            IMatchBotBuyHost m, MatchPlayerState ps, Dictionary<string, object> morph, BotBuyContext ctx)
        {
            var gd = ps.gd ?? m.Gd;
            var policy = ps.SlotPolicy();
            var cur = ChooseLineup(m, ps, ctx);
            double baseScore = LineupScore(m, ps, cur.set, ctx);
            var loose = ps.ItemCards().Where(p => IsBondItem(gd, p)).ToList();
            var morphRec = gd.Item(Get(morph, "id") as string);
            (Dictionary<string, object> P, Dictionary<string, object> X, double gain)? best = null;
            foreach (var P in cur.set)
            {
                var saved = Get(P, "items") as List<object>;
                var items = saved ?? new List<object>();
                bool hasMorph = items.OfType<Dictionary<string, object>>()
                    .Any(it => Truthy(Get(gd.Item(Get(it, "id") as string), "canGiveBond")));
                if (hasMorph || !policy.Accepts(items, morphRec)) continue;
                double free = policy.SlotCap(gd.EquipPerChess) - policy.SlotsUsed(items) - (policy.Occupies(morphRec) ? 1 : 0);
                var options = new List<Dictionary<string, object>>();
                bool hasBond = items.OfType<Dictionary<string, object>>()
                    .Any(it => Get(gd.Item(Get(it, "id") as string), "giveBondId") is string);
                if (free >= 0 && hasBond) options.Add(null);
                if (free >= 1) options.AddRange(loose);
                foreach (var X in options)
                {
                    var list = new List<object>(items)
                    {
                        KitShared.M("id", Get(morph, "id"), "uid", -1.0),
                    };
                    if (X != null) list.Add(KitShared.M("id", Get(X, "id"), "uid", -2.0));
                    P["items"] = list;
                    double gain = LineupScore(m, ps, cur.set, ctx) - baseScore - 5 * (X != null ? 2 : 1);
                    if (saved == null) P.Remove("items"); else P["items"] = saved;
                    if (gain > (best.HasValue ? best.Value.gain : 0.5)) best = (P, X, gain);
                }
            }
            return best;
        }

        /// <summary>手牌 / 临时区的装备逐件给出（法术走 `useArt`），每件最多试一次。</summary>
        public static void EquipItems(IMatchBotItemsHost m, MatchPlayerState ps)
        {
            var gd = ps.gd ?? m.Gd;
            // §37.42：以别的方式到手的带变形同构体干员在这里卖掉
            SellMorphBringers(m, ps);
            var tried = new HashSet<double>();
            // §37.41：变形同构体按 morphPlan 落位；顶层需要调和时缪尔赛思优先拿
            foreach (var morph in ps.ItemCards().Where(p => IsMorph(gd, p)).ToList())
            {
                var mctx = BuyContext(m, ps);
                if (mctx.focus != null && TopAboveCap(gd, ps, mctx.focus))
                {
                    var her = ps.AllChess().FirstOrDefault(p =>
                        (Get(gd.Chess(Get(p, "id") as string), "bonds") as List<object> ?? new List<object>())
                            .Any(b => b is string bb && Equals(Get(gd.Bond(bb), "activeType"), "MANI"))
                        && !(Get(p, "items") as List<object> ?? new List<object>()).OfType<Dictionary<string, object>>()
                            .Any(it => Truthy(Get(gd.Item(Get(it, "id") as string), "canGiveBond"))));
                    var X = ps.ItemCards().FirstOrDefault(p =>
                        IsBondItem(gd, p) && GiveBondId(gd, Get(p, "id") as string) == mctx.focus);
                    if (her != null && X != null && SlotFree(ps, her, gd.Item(Get(X, "id") as string))
                        && TryDo(() => ps.Equip(Num(Get(X, "uid")), Num(Get(her, "uid")))))
                    {
                        tried.Add(Num(Get(morph, "uid")));
                        TryDo(() => ps.Equip(Num(Get(morph, "uid")), Num(Get(her, "uid"))));
                        continue;
                    }
                }
                var plan = MorphPlan(m, ps, morph, mctx);
                if (plan == null && !(m.Round < gd.BossRound && TopAboveCap(gd, ps, mctx.focus))) continue;
                tried.Add(Num(Get(morph, "uid")));
                if (plan == null) continue;
                if (plan.Value.X != null
                    && !TryDo(() => ps.Equip(Num(Get(plan.Value.X, "uid")), Num(Get(plan.Value.P, "uid"))))) continue;
                TryDo(() => ps.Equip(Num(Get(morph, "uid")), Num(Get(plan.Value.P, "uid"))));
            }
            bool heldNine = false;
            for (int guard = 0; guard < 12; guard++)
            {
                var item = ps.ItemCards().FirstOrDefault(p => p != null && Equals(Get(p, "kind"), "item")
                    && CanUseItem(m, p) && !tried.Contains(Num(Get(p, "uid"))));
                if (item == null) break;
                tried.Add(Num(Get(item, "uid")));
                string itemId = Get(item, "id") as string;
                if (AiPlan.PlanContains(Get(Get(AiPlan.AdvisorPlan(m.Round, ps, null), "items") as Dictionary<string, object>, "keep"), itemId))
                    continue;
                var ctx = BuyContext(m, ps);
                var rec = gd.Item(itemId);
                if (rec != null && Equals(Get(rec, "itemType"), "MAGIC"))
                {
                    UseArt(m, ps, item, ctx);
                    continue;
                }
                // §37.42：立刻晋升类装备等到有 ≥ ELITE_ITEM_TIER 的已上场普通干员（计划点名时不等待）
                if (Equals(ItemEffect(rec), "use_equip_upgrade_char") && m.Round < gd.BossRound
                    && !AiPlan.PlanEquips(m.Round, ps, itemId)
                    && !ps.board.Values.Any(p => Equals(Get(p, "kind"), "chess")
                        && !gd.IsGolden(Get(p, "id") as string) && gd.TierOf(Get(p, "id") as string) >= ELITE_ITEM_TIER))
                    continue;
                // §37.41：顶层需要调和的 focus 的转职装备先留一件给缪尔赛思
                if (!heldNine && IsBondItem(gd, item) && GiveBondId(gd, itemId) == ctx.focus
                    && m.Round < gd.BossRound && TopAboveCap(gd, ps, ctx.focus))
                {
                    heldNine = true;
                    continue;
                }
                // §37.67：最终攻势的伤害装备等演练后的布阵（faItemHunt 穿上）
                if (FaHuntDefers(gd, m.Round, ps) && FaItemMods(rec) != null) continue;
                var target = ItemTarget(m, ps, item, ctx);
                if (target == null) continue;
                double uid = Num(Get(item, "uid")), targetUid = Num(Get(target, "uid"));
                if (!TryDo(() => ps.Equip(uid, targetUid)) && AiPlan.PlanEquips(m.Round, ps, itemId))
                {
                    var fallback = ItemTarget(m, ps, item, ctx, false);
                    if (fallback != null && Num(Get(fallback, "uid")) != targetUid)
                        TryDo(() => ps.Equip(uid, Num(Get(fallback, "uid"))));
                }
            }
        }

        /// <summary>
        /// 为一件值得留的装备腾手牌格（突变细胞）：先卖最弱的单张手牌，其次（只在机器人自己的席位、
        /// 非 AI 托管时）销毁最便宜的另一件手牌装备，最后连对子也拆。
        /// `piece`（在临时区）：它被空位接走后即算成功。
        /// </summary>
        public static bool MakeHandRoom(IMatchBotItemsHost m, MatchPlayerState ps,
            Dictionary<string, object> piece = null)
        {
            // 规程：暂存里的装备等的是装备行的格；穿上一件就腾出来了（AI 托管的真人也不丢东西）
            if (ps.EquipHand && piece != null && Equals(Get(piece, "kind"), "item"))
            {
                bool RowRoom() => ps.HandSlot("item") >= 0 || !ps.TempPieces().Contains(piece);
                if (RowRoom()) return true;
                EquipItems(m, ps);
                if (RowRoom()) return true;
                if (!ps.isBot || ps.autoplay) return false;
                var jgd = ps.gd ?? m.Gd;
                var stash = ps.TempPieces();
                var cands = ps.ItemCards()
                    .Where(q => q != null && !ReferenceEquals(q, piece) && !stash.Contains(q)
                        && !IsMutationCell(jgd, Get(q, "id") as string))
                    .Select((q, i) => (q, i)).ToList();
                cands.Sort((a, b) =>
                {
                    double pa = Num(Get(jgd.Item(Get(a.q, "id") as string), "price"));
                    double pb = Num(Get(jgd.Item(Get(b.q, "id") as string), "price"));
                    if (pa != pb) return Math.Sign(pa - pb);
                    double du = Num(Get(a.q, "uid")) - Num(Get(b.q, "uid"));
                    if (!double.IsNaN(du) && du != 0) return Math.Sign(du);
                    return a.i - b.i;
                });
                var junkItem = cands.Count > 0 ? cands[0].q : null;
                return junkItem != null && TryDo(() => ps.Destroy(Num(Get(junkItem, "uid")))) && RowRoom();
            }
            bool Room() => MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) >= 0
                || (piece != null && !ps.temp.Contains(piece));
            if (Room()) return true;
            if (SellWeakestHand(m, ps, new SellWeakestOpts { handOnly = true }) && Room()) return true;
            var gd = ps.gd ?? m.Gd;
            Dictionary<string, object> junk = null;
            if (ps.isBot && !ps.autoplay)
            {
                var list = ps.hand
                    .Where(p => p != null && Equals(Get(p, "kind"), "item")
                        && !IsMutationCell(gd, Get(p, "id") as string))
                    .Select((p, i) => (p, i)).ToList();
                list.Sort((a, b) =>
                {
                    double pa = Num(Get(gd.Item(Get(a.p, "id") as string), "price"));
                    double pb = Num(Get(gd.Item(Get(b.p, "id") as string), "price"));
                    if (pa != pb) return Math.Sign(pa - pb);
                    double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                    if (!double.IsNaN(du) && du != 0) return Math.Sign(du);
                    return a.i - b.i;
                });
                junk = list.Count > 0 ? list[0].p : null;
            }
            if (junk != null && TryDo(() => ps.Destroy(Num(Get(junk, "uid")))) && Room()) return true;
            return SellWeakestHand(m, ps, new SellWeakestOpts { handOnly = true, keepPairs = false }) && Room();
        }

        /// <summary>
        /// 腾一个手牌格：机器人自己的席位上先处理留着的神秘顾客 / 教鞭（销毁，教鞭给不出收益）；
        /// 否则卖掉最弱的手牌单张。真人席位（AI 托管）不会为此丢装备。
        /// </summary>
        public static bool FreeHandSlot(IMatchBotItemsHost m, MatchPlayerState ps)
        {
            if (!ps.EquipHand && ps.isBot && !ps.autoplay)
            {
                var art = ps.hand.FirstOrDefault(p => p != null && Equals(Get(p, "kind"), "item")
                    && IsBountyArt(m.Gd, Get(p, "id") as string));
                if (art != null && TryDo(() => ps.Destroy(Num(Get(art, "uid"))))) return true;
            }
            return SellWeakestHand(m, ps);
        }

        /// <summary>
        /// 就绪前清空临时区：手牌有空位就先接走；棋子卖最弱的不行就卖自己；装备（突变细胞 / AI 托管）
        /// 先腾手牌格，腾不出来才销毁。最后再扫一遍并强制 resolve。
        /// </summary>
        public static void ResolveTemp(IMatchBotItemsHost m, MatchPlayerState ps)
        {
            // §37.67：prepEnd 在排练后的布阵上场之后跑这里
            if (FaHunts(ps.gd ?? m.Gd, m.Round, ps)) FaItemHunt(m, ps);
            bool Has(Dictionary<string, object> p)
                => (ps.EquipHand ? ps.TempPieces() : ps.temp).Contains(p);
            foreach (var p in ps.TempPieces())
            {
                if (!Has(p)) continue;
                double uid = Num(Get(p, "uid"));
                string kind = Get(p, "kind") as string;
                int idx = ps.HandSlot(kind); // （一次重算会把它接走；没有重算的状态按空位算）
                string area = ps.EquipHand && kind == "item" ? "temp" : "hand";
                if (idx >= 0 && TryDo(() => ps.Move(uid, KitShared.M("area", area, "idx", (double)idx))))
                    continue;
                if (kind == "chess")
                {
                    // §37.71：计划保护的棋子先回手牌：卖最弱单张，或销毁一件廉价装备腾格
                    if (AiEconomy.PlanProtected(m.Gd, m.Round, ps, p)
                        && (SellWeakestHand(m, ps, new SellWeakestOpts { handOnly = true })
                            || PlanItemRoomFor(m, ps)))
                    {
                        if (!Has(p)) continue;
                        int j = MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList());
                        if (j >= 0 && TryDo(() => ps.Move(uid, KitShared.M("area", "hand", "idx", (double)j))))
                            continue;
                    }
                    // §37.69：杰西卡席位的最后一份成员在拆对子之前不动
                    if (!SellWeakestHand(m, ps)
                        && !(PagerKeeps(m, ps, p)
                            && SellWeakestHand(m, ps, new SellWeakestOpts { keepPairs = false })))
                        TryDo(() => ps.Sell(uid));
                }
                else if (kind == "item")
                {
                    if ((IsMutationCell(m.Gd, Get(p, "id") as string) || ps.autoplay)
                        && MakeHandRoom(m, ps, p))
                    {
                        if (!Has(p)) continue;
                        int j = ps.HandSlot(Get(p, "kind") as string);
                        if (j >= 0 && TryDo(() => ps.Move(uid, KitShared.M("area", area, "idx", (double)j))))
                            continue;
                    }
                    TryDo(() => ps.Destroy(uid));
                }
            }
            var sweep = ps.EquipHand ? ps.TempPieces().ToList() : ps.temp.ToList();
            foreach (var p in sweep)
            {
                if (p == null || !Has(p)) continue;
                double uid = Num(Get(p, "uid"));
                if (Equals(Get(p, "kind"), "chess")) TryDo(() => ps.Sell(uid));
                else if (Equals(Get(p, "kind"), "item")) TryDo(() => ps.Destroy(uid));
            }
            if (!ps.TempEmpty) ps.ResolveTemp();
        }
    }
}
