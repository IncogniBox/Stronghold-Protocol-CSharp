// Stronghold.Sim / Match/MatchSpDraft.cs
//
// 逐行移植自原工程 server/match/match/spDraft.js 的**机变草稿助手**：
//   * `spTurn()` / `spCardAvailable(card)`；
//   * `pickCard(ps, idx)` 的门禁与 `_applyCard`（挑牌 → 记 picks/taken → 应用卡 → 私有 / 公开帧 → 下一位）；
//   * `addBounty(ps, card)`（把一张悬赏卡变成玩家身上的悬赏；多回合悬赏按 choices.js 的回合数）。
// 计时 / 机器人 / 洗牌属于对局调度，等 phases 那一批接上。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>本局的机变草稿状态（JS 的 `this.sp`）。</summary>
    public sealed class MatchSpState
    {
        public object family, name, desc, eventId;
        public List<string> order = new List<string>();
        public int idx;
        public List<Dictionary<string, object>> cards = new List<Dictionary<string, object>>();
        /// <summary>playerId → 挑中的卡下标（0 也是有效值，用 ContainsKey 判「已挑」）。</summary>
        public Dictionary<string, int> picks = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>卡下标 → 拿走它的 playerId。</summary>
        public Dictionary<int, string> taken = new Dictionary<int, string>();
        public bool untimed;
        public double turnDeadline;
    }

    /// <summary>`spDraft.js` 的助手要读的一局。</summary>
    public interface IMatchSpDraftHost
    {
        string Phase { get; }
        MatchSpState Sp { get; }
        /// <summary>`this.itemPool.canGain(id)`。</summary>
        bool ItemCanGain(string id);
        IMatchGameData Gd { get; }
        /// <summary>`this.nextUid()`。</summary>
        int NextUid();
        void MarkPrivate(MatchPlayerState ps);
        void MarkPublic();
        /// <summary>`applyCard(this, ps, card)`（choices.js；异常由本模块隔离）。</summary>
        void ApplyCardEffects(MatchPlayerState ps, Dictionary<string, object> card);
        /// <summary>`onPickCard(this, ps, card)`（AI 表情）。</summary>
        void OnPickCard(MatchPlayerState ps, Dictionary<string, object> card);
        void StartSpTurn();
        /// <summary>`ps.dirty()`。</summary>
        void Dirty(MatchPlayerState ps);
        void ReportError(string label, Exception e);
        /// <summary>`this.battlePrefix`（个人选择的 id 前缀）。</summary>
        string BattlePrefix { get; }
        int Round { get; }
        /// <summary>`this.rngMeta`。</summary>
        Rng RngMeta { get; }
        /// <summary>`this.chessExcluded(rec)`（规程下本局盟约禁用）。</summary>
        bool ChessExcluded(Dictionary<string, object> rec) => false;
        /// <summary>`botPickCard(this, ps, cards, indices)`（bot.js；替身不选时由宿主给）。</summary>
        int BotPickCard(MatchPlayerState ps, List<Dictionary<string, object>> cards, List<int> indices);
    }

    /// <summary>`rollItemId` 的参数（JS 的可选对象）。</summary>
    public sealed class RollItemOptions
    {
        public string pool;
        public double? tier;
        public double? minTier;
        public double maxTier = 6;
        public double shopLevel = 6;
        public List<string> exclude = new List<string>();
    }

    /// <summary>`rollPool` 的参数（JS 的可选对象）。</summary>
    public sealed class RollPoolOptions
    {
        public double shopLevel = 6;
        /// <summary>抽卡者的自选库存（`diyStockEntries`）。</summary>
        public IEnumerable<KeyValuePair<string, MatchPool.SharedPool.Entry>> extra;
        /// <summary>`chessOf`（玩家自己视角的干员记录；缺省读本局 gd）。</summary>
        public Func<string, Dictionary<string, object>> chessOf;
        /// <summary>抽源（缺省 = 本局共享池；百卫变体是玩家自己的池）。</summary>
        public IMatchChessDrawPool pool;
        public List<string> exclude = new List<string>();
    }

    /// <summary>`rollPool` 的抽源（JS 的 `this.pool` / 玩家的池）。</summary>
    public interface IMatchChessDrawPool
    {
        bool Has(string baseId);
        int Left(string baseId);
        string Roll(Rng rng, MatchPool.SharedPool.RollOpts opts);
    }

    /// <summary>`rollItemId` / `rollPool` 要读的一局。</summary>
    public interface IMatchSpRollHost
    {
        IMatchGameData Gd { get; }
        /// <summary>`this.rngMeta`。</summary>
        Rng RngMeta { get; }
        /// <summary>`this.itemPool.canGain(id)`。</summary>
        bool ItemCanGain(string id);
        /// <summary>`this.itemPool.pick(rng, ids, weights)`（weights 为 null 时等权）。</summary>
        string PickItem(Rng rng, List<string> ids, Dictionary<string, double> weights);
        /// <summary>`this.pool`。</summary>
        IMatchChessDrawPool Pool { get; }
        /// <summary>`this.chessExcluded(rec)`（规程下本局盟约禁用）。</summary>
        bool ChessExcluded(Dictionary<string, object> rec) => false;
    }

    public static class MatchSpDraft
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static double NumOrZero(object v)
        {
            double n = v is double d ? d : Json.Num(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }
        static bool IsInt(object v, double lo = double.NegativeInfinity, double hi = double.PositiveInfinity)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= lo && d <= hi;

        /// <summary>轮到谁（`sp.order[sp.idx]`；越界 ⇒ null）。</summary>
        public static string SpTurn(MatchSpState s)
            => s != null && s.idx >= 0 && s.idx < s.order.Count ? s.order[s.idx] : null;

        /// <summary>这张卡还拿得到吗：没被拿走，且装备类还在池里。</summary>
        public static bool SpCardAvailable(IMatchSpDraftHost m, Dictionary<string, object> card)
        {
            if (card == null) return false;
            int idx = (int)Json.Num(Get(card, "idx"));
            // `this.sp?.taken[card.idx] == null`：sp 为 null 时也是「没人拿」
            if (m.Sp != null && m.Sp.taken.ContainsKey(idx)) return false;
            string kind = Get(card, "kind") as string;
            return kind != "item" || m.ItemCanGain(Get(card, "id") as string);
        }

        /// <summary>g.spPick { idx }：当前这一位挑一张卡（门禁与错误码照原实现）。</summary>
        public static Dictionary<string, object> PickCard(IMatchSpDraftHost m, MatchPlayerState ps, object idxRaw)
        {
            if (m.Phase != "SP_DRAFT" || m.Sp == null) return MatchCommon.Fail("WRONG_PHASE");
            if (!ps.alive) return MatchCommon.Fail("ELIMINATED");
            if (m.Sp.picks.ContainsKey(ps.playerId)) return MatchCommon.Fail("ALREADY");
            if (SpTurn(m.Sp) != ps.playerId) return MatchCommon.Fail("NOT_YOUR_TURN");
            double idx = idxRaw is double d ? d : double.NaN;
            if (!IsInt(idx, 0, m.Sp.cards.Count - 1)) return MatchCommon.Fail("BAD_TARGET");
            if (!SpCardAvailable(m, m.Sp.cards[(int)idx])) return MatchCommon.Fail("SOLD_OUT");
            ApplyCard(m, ps, (int)idx);
            return MatchCommon.Ok();
        }

        /// <summary>把一张卡落到这一位身上（重复 / 已被拿走时静默忽略；应用卡抛错只记日志）。</summary>
        public static void ApplyCard(IMatchSpDraftHost m, MatchPlayerState ps, int idx)
        {
            var s = m.Sp;
            if (s == null) return;
            if (s.picks.ContainsKey(ps.playerId)) return;
            var card = idx >= 0 && idx < s.cards.Count ? s.cards[idx] : null;
            if (!SpCardAvailable(m, card)) return;
            if (card == null) return;
            s.picks[ps.playerId] = idx;
            s.taken[idx] = ps.playerId;
            try { m.ApplyCardEffects(ps, card); }
            catch (Exception e) { m.ReportError("applyCard " + (Get(card, "id") as string), e); }
            m.MarkPrivate(ps);
            m.MarkPublic();
            m.OnPickCard(ps, card);
            m.StartSpTurn();
        }

        /// <summary>把一张悬赏卡记到这一位身上；敌人不存在 ⇒ null（卡留在手上）。</summary>
        public static string AddBounty(IMatchSpDraftHost m, MatchPlayerState ps, Dictionary<string, object> card)
        {
            if (ps == null || card == null || m.Gd.Enemy(Get(card, "enemyKey") as string) == null) return null;
            // 多回合卡按 choices.js 的回合数
            double rounds = MatchBounty.BountyBattles(card);
            object effectId = Get(card, "effectId");
            if (effectId == null) effectId = Get(card, "id");
            object count = Get(card, "count") is double cd && MatchBoard.IsInteger(cd) ? cd : 1.0;
            var b = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = "bounty:" + m.NextUid(),
                ["card"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["effectId"] = effectId,
                    ["name"] = Get(card, "name") ?? "悬赏",
                    ["desc"] = Get(card, "desc") ?? "",
                    ["tier"] = Get(card, "tier") ?? 1.0,
                    ["coin"] = Math.Max(0, Math.Truncate(NumOrZero(Get(card, "coin")))),
                    ["payout"] = Equals(Get(card, "payout"), "perfect") ? "perfect" : "kill",
                    ["rounds"] = rounds,
                    ["multiRound"] = MatchBounty.IsMultiRoundBounty(card),
                    ["enemyKey"] = Get(card, "enemyKey"),
                    ["count"] = Math.Max(1, Math.Min(20, (double)count)),
                },
                ["roundsLeft"] = rounds,
            };
            ps.bounties.Add(b);
            m.Dirty(ps);
            return b["id"] as string;
        }

        /// <summary>
        /// 教鞭（法术 教鞭）：在最多三张 `candidates` 里开一次个人选择（PREP 内，没有自己的计时），
        /// 由 `g.choice { idx, choiceId }` 确认；没有可选卡 / 已经开着一个 ⇒ 拒绝。
        /// </summary>
        public static Dictionary<string, object> OfferBountyChoice(IMatchSpDraftHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> candidates, string sourceItemId)
        {
            if (m.Phase != "PREP") return MatchCommon.Fail("WRONG_PHASE");
            if (!ps.alive) return MatchCommon.Fail("ELIMINATED");
            if (ps.ready) return MatchCommon.Fail("WRONG_PHASE", "ready");
            if (ps.personalChoice != null) return MatchCommon.Fail("BAD_TARGET", "请先完成当前教鞭选择");
            if (candidates == null || candidates.Count == 0)
                return MatchCommon.Fail("BAD_TARGET", "当前没有可用的战术特训");
            var cards = m.RngMeta.Shuffle(new List<Dictionary<string, object>>(candidates)).Take(3).ToList();
            ps.personalChoice = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = m.BattlePrefix + ".choice." + m.NextUid(),
                ["round"] = (double)m.Round,
                ["sourceItemId"] = sourceItemId,
                ["cards"] = cards.Cast<object>().ToList(),
            };
            m.Dirty(ps);
            return MatchCommon.Ok();
        }

        /// <summary>g.choice { idx, choiceId }：确认自己开着的个人选择（悬赏落到下一场）。</summary>
        public static Dictionary<string, object> PickPersonalChoice(IMatchSpDraftHost m, MatchPlayerState ps,
            object idxRaw, string choiceId)
        {
            if (m.Phase != "PREP") return MatchCommon.Fail("WRONG_PHASE");
            if (!ps.alive) return MatchCommon.Fail("ELIMINATED");
            if (ps.ready) return MatchCommon.Fail("WRONG_PHASE", "ready");
            var pending = ps.personalChoice;
            if (pending == null || !Equals(Get(pending, "id"), choiceId) || Json.Num(Get(pending, "round")) != m.Round)
                return MatchCommon.Fail("BAD_TARGET");
            var cards = Get(pending, "cards") as List<object> ?? new List<object>();
            double idx = idxRaw is double d ? d : double.NaN;
            if (!IsInt(idx, 0, cards.Count - 1)) return MatchCommon.Fail("BAD_TARGET");
            if (AddBounty(m, ps, cards[(int)idx] as Dictionary<string, object>) == null)
                return MatchCommon.Fail("BAD_TARGET");
            ps.personalChoice = null;
            m.Dirty(ps);
            return MatchCommon.Ok();
        }

        /// <summary>
        /// 替没选的人选一张：`'bot'` 走机变草稿的评分（`botPickCard`），其余（超时 / 其它收尾）按 meta rng 随机；
        /// 没有待选 ⇒ null（不消耗随机数）。
        /// </summary>
        public static Dictionary<string, object> AutoPickPersonalChoice(IMatchSpDraftHost m, MatchPlayerState ps, string mode)
        {
            var pending = ps.personalChoice;
            if (pending == null) return null;
            var cards = Get(pending, "cards") as List<object> ?? new List<object>();
            var indices = Enumerable.Range(0, cards.Count).ToList();
            int idx;
            if (mode == "bot")
            {
                var bountyCards = cards.Select(c => MatchBounty.BountyCard(m.Gd, c as Dictionary<string, object>)).ToList();
                idx = m.BotPickCard(ps, bountyCards, indices);
            }
            else idx = m.RngMeta.Pick(indices);
            return PickPersonalChoice(m, ps, (double)idx, Get(pending, "id") as string);
        }

        /// <summary>
        /// 随机一件装备：`choices.json` 的服务端池（`{ pool }`）、某一阶、或 ≤ maxTier 的商店装备。
        /// `also`（突变细胞那类）即使 shopExcluded 也进抽取；`minTier` 抬起下界（与 `tier` 互斥）；
        /// `exclude` 在抽样前剔除。
        /// </summary>
        public static string RollItemId(IMatchSpRollHost m, RollItemOptions o)
        {
            o = o ?? new RollItemOptions();
            var pools = Get(m.Gd.Choices, "pools") as Dictionary<string, object>;
            var p = o.pool is string pid && pools != null && pools.TryGetValue(pid, out var pv)
                ? pv as Dictionary<string, object> : null;
            var excl = o.exclude ?? new List<string>();
            string Pick(List<string> ids, Dictionary<string, double> weights)
                => m.PickItem(m.RngMeta, ids.Where(id => !excl.Contains(id)).ToList(), weights);
            List<string> TierList(int lo, int hi)
            {
                var outp = new List<string>();
                for (int t = lo; t <= hi; t++)
                    foreach (var id in m.Gd.ShopItemsByTier(t) ?? new List<string>()) outp.Add(id);
                return outp;
            }
            var also = p != null && Get(p, "also") is List<object> al
                ? al.OfType<string>().Where(id => m.Gd.Item(id) != null).ToList() : new List<string>();
            List<string> WithAlso(List<string> list)
            {
                var outp = new List<string>(list);
                foreach (var id in also) if (!outp.Contains(id)) outp.Add(id);
                return outp;
            }
            if (p != null && Equals(Get(p, "kind"), "equip"))
            {
                if (Get(p, "weighted") is List<object> w && w.Count > 0)
                {
                    var pairs = new List<List<object>>();
                    foreach (var raw in w)
                        if (raw is List<object> x && x.Count > 0 && x[0] is string id0
                            && m.Gd.Item(id0) != null && m.ItemCanGain(id0)) pairs.Add(x);
                    foreach (var id in also) if (!pairs.Any(x => Equals(x[0], id))) pairs.Add(new List<object> { id, 1.0 });
                    var ids = new List<string>();
                    var weights = new Dictionary<string, double>(StringComparer.Ordinal);
                    foreach (var x in pairs)
                        if (x[0] is string key) { ids.Add(key); weights[key] = Json.Num(x[1]); }
                    return Pick(ids, weights);
                }
                if (Get(p, "items") is List<object> items && items.Count > 0)
                {
                    var list = items.OfType<string>().Where(id => m.Gd.Item(id) != null).ToList();
                    return Pick(WithAlso(list), null);
                }
                List<string> tiered;
                if (Get(p, "tiers") is List<object> ts && ts.Count > 0)
                    tiered = ts.SelectMany(t => m.Gd.ShopItemsByTier((int)Json.Num(t)) ?? new List<string>()).ToList();
                else
                    tiered = TierList(1, Equals(Get(p, "maxTier"), "shopLevel")
                        ? Math.Max(1, Math.Min(6, (int)o.shopLevel)) : 6);
                return Pick(WithAlso(tiered), null);
            }
            // 0.4：整数 tier 就只取该阶（越界即空表）；否则 1..maxTier（maxTier 缺省 / 非整数 = 6，且不读 minTier）
            double? tierInt = o.tier is double t0 && MatchBoard.IsInteger(t0) ? t0 : (double?)null;
            int maxTier = o.maxTier is double mv && MatchBoard.IsInteger(mv) ? Math.Max(1, Math.Min(6, (int)mv)) : 6;
            var nl = tierInt.HasValue
                ? TierList((int)tierInt.Value, (int)tierInt.Value)
                : TierList(1, maxTier);
            return Pick(nl, null);
        }

        /// <summary>
        /// 抽一个 `choices.json` 的池（`ctx.rollPool`）：装备池走 `RollItemId`；棋子池按 `items`（等权）/ `weighted`，
        /// 只留还有空余副本的；否则从共享池按副本加权抽（`tier` / `minTier` / `maxTier` / `bond` 过滤），
        /// `golden: true` 给精锐 id。
        /// </summary>
        public static Dictionary<string, object> RollPool(IMatchSpRollHost m, string poolId, RollPoolOptions o)
        {
            o = o ?? new RollPoolOptions();
            var src = o.pool ?? m.Pool;
            var pools = Get(m.Gd.Choices, "pools") as Dictionary<string, object>;
            var p = poolId != null && pools != null && pools.TryGetValue(poolId, out var pv)
                ? pv as Dictionary<string, object> : null;
            if (p == null) return null;
            int lvl = (int)Math.Max(1, Math.Min(6, o.shopLevel is double sv && MatchBoard.IsInteger(sv) ? sv : 6));
            if (Equals(Get(p, "kind"), "equip"))
            {
                var itemId = RollItemId(m, new RollItemOptions
                {
                    pool = poolId, shopLevel = lvl, exclude = o.exclude ?? new List<string>(),
                });
                return itemId != null
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "item", ["id"] = itemId }
                    : null;
            }
            if (!Equals(Get(p, "kind"), "chess")) return null;
            var rng = m.RngMeta;
            bool Free(string id)
            {
                if (id == null) return false;
                var rec = m.Gd.Chess(id);
                if (rec == null || m.ChessExcluded(rec)) return false;
                var baseId = m.Gd.BaseIdOf(id);
                return !src.Has(baseId) || src.Left(baseId) > 0;
            }
            string picked = null;
            if (Get(p, "weighted") is List<object> w && w.Count > 0)
            {
                var pairs = new List<KeyValuePair<string, object>>();
                foreach (var raw in w)
                    if (raw is List<object> x && x.Count > 0 && x[0] is string cid && Free(cid))
                        pairs.Add(new KeyValuePair<string, object>(cid, x[1]));
                picked = pairs.Count > 0 ? MatchWaves.WeightedPick(rng, pairs) : null;
            }
            else if (Get(p, "items") is List<object> items && items.Count > 0)
            {
                var list = items.OfType<string>().Where(Free).ToList();
                picked = list.Count > 0 ? list[(int)Math.Floor(rng.Next() * list.Count)] : null;
            }
            else
            {
                object mt = Get(p, "maxTier");
                int maxTier = Equals(mt, "shopLevel") ? lvl
                    : mt is double mtd && MatchBoard.IsInteger(mtd) ? (int)mtd : 6;
                int minTier = Get(p, "minTier") is double mn && MatchBoard.IsInteger(mn) ? (int)mn : 1;
                string bond = Get(p, "bond") as string;
                Func<string, Dictionary<string, object>> recOf = o.chessOf ?? (cid => m.Gd.Chess(cid));
                picked = src.Roll(rng, new MatchPool.SharedPool.RollOpts
                {
                    tier = Get(p, "tier") is double t && MatchBoard.IsInteger(t) ? (int)t : (int?)null,
                    maxTier = maxTier,
                    filter = (cid, e) => e.tier >= minTier
                        && (bond == null || ((Get(recOf(cid), "bonds") as List<object>)?.Contains(bond) ?? false)),
                    extra = o.extra,
                });
            }
            if (picked == null) return null;
            bool golden = Json.Truthy(Get(p, "golden"));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = "chess",
                ["id"] = golden ? (m.Gd.GoldenIdOf(picked) ?? picked) : picked,
                ["golden"] = golden,
            };
        }
    }
}
