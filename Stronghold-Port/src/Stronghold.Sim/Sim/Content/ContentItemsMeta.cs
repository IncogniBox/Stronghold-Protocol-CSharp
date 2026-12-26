// Stronghold.Sim / Content/ContentItemsMeta.cs
//
// 逐行移植自原工程 server/sim/content/items/meta.js（准备阶段的道具 registry）：
//   紧急调度券（随机商店干员）/ 寻呼模块（同盟约特殊刷新）/ 教鞭（战术特训三选一）/
//   “神秘顾客”（随机悬赏 + 主动销毁转交）/ 画卷（复制干员与其装备）/ 天师古鼎（获得干员时的资金）。
//
// registry 与 ctx 由比赛层提供（server/match，不在 reference 里）。内置 handler 用 registry.get 取到后**包装**，
// 不重写；包装后的 handler 里 `base` 的调用与 JS 的 `base.onX.call(base, ctx, ev)` 等价。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>道具 meta 的数据视图（比 support 的多出 chess / enemy / 停用敌人）。</summary>
    public interface IItemMetaGameData
    {
        Dictionary<string, object> item(string id);
        Dictionary<string, object> chess(string id);
        Dictionary<string, object> enemy(string key);
        Dictionary<string, object> bond(string id);
        HashSet<string> inactiveEnemies { get; }
    }

    /// <summary>一名队友的转交入口（onDestroy 把道具交给下一位存活玩家）。</summary>
    public sealed class ItemTeammate
    {
        public double? seat;
        public Action<string, string> grantItem;
    }

    /// <summary>items/meta.js 的 handler ctx。</summary>
    public interface IItemMetaCtx
    {
        Dictionary<string, object> data { get; }
        IItemMetaGameData gd { get; }
        Rng rng { get; }
        double round { get; }
        double? seat { get; }

        bool BondActive(string bondId);
        bool IsCoreBond(string bondId);
        string ItemKeyOf(string id);
        double ShopLevel();
        List<Dictionary<string, object>> ShopSlots();
        void SetShopSlot(int index, object value);
        /// <summary>把干员放进整备区；成功返回非 null。</summary>
        object GrantChess(string id, bool requirePool = true, string source = null);
        object GrantItem(string itemId, string source = null);
        List<string> PieceBonds(double uid);
        Dictionary<string, object> Piece(double uid);
        Dictionary<string, object> ChessRecord(string id);
        string RollChess(double maxTier, Func<string, bool> filter);
        void OfferChess(List<string> ids, string source);
        void Toast(object message, string kind = "info");
        /// <summary>发悬赏三选一；返回 { ok, error, detail }。</summary>
        Dictionary<string, object> OfferBountyChoice(List<Dictionary<string, object>> cards, string itemId);
        bool AddBounty(Dictionary<string, object> card);
        List<ItemTeammate> Teammates();
        Dictionary<string, object> SourcePiece();
        Dictionary<string, object> SourceHolder();
        double Counter(string key);
        void IncCounter(string key);
        void AddFunds(double n, string reason);
    }

    public static class ContentItemsMeta
    {
        const double OFFER_SIZE = 3;

        static object G(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static List<object> LA(object o, string k) => G(o, k) as List<object> ?? new List<object>();
        static bool IsChess(object p) => G(p, "kind") as string == "chess";
        static bool IsInt(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v;

        /// <summary>JS 的 `Number.isFinite(v) ? Math.trunc(v) : d`。</summary>
        static double IntOf(object v, double d = 0)
        {
            double n = KitShared.Num(v, double.NaN);
            return !double.IsNaN(n) && !double.IsInfinity(n) ? Math.Truncate(n) : d;
        }

        /// <summary>具体记录上 key 对应的 buff 参数 `{ ...bb, ...bbStr }`（缺失 ⇒ null）。</summary>
        static Dictionary<string, object> BuffP(IItemMetaCtx ctx, string itemId, string key)
        {
            var rec = itemId != null ? ctx.gd.item(itemId) : null;
            foreach (var o in LA(rec, "buffs"))
            {
                if (!(o is Dictionary<string, object> b) || G(b, "key") as string != key) continue;
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in G(b, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>()) outp[kv.Key] = kv.Value;
                foreach (var kv in G(b, "bbStr") as Dictionary<string, object> ?? new Dictionary<string, object>()) outp[kv.Key] = kv.Value;
                return outp;
            }
            return null;
        }

        static List<string> BondsOf(IItemMetaCtx ctx, Dictionary<string, object> piece)
        {
            double uid = KitShared.Num(G(piece, "uid"), double.NaN);
            bool hasUid = IsInt(uid) && uid > 0;
            if (hasUid)
            {
                var live = ctx.PieceBonds(uid);
                if (live != null) return live;
            }
            var fresh = hasUid ? ctx.Piece(uid) : null;
            var p = fresh != null && IsChess(fresh) ? fresh : piece;
            var rec = ctx.ChessRecord(G(p, "id") as string);
            return ContentSupportMeta.MetaBondsCore(p, rec, null, id => ctx.gd.item(id), id => ctx.gd.bond(id) != null)
                .Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)).ToList();
        }

        /// <summary>【X】盟约干员（准备侧）：自己的盟约，或调和成员（两条盟约都激活）。</summary>
        static bool PieceIsMember(IItemMetaCtx ctx, Dictionary<string, object> piece, string bondId)
        {
            var bonds = BondsOf(ctx, piece);
            if (bonds.Contains(bondId)) return true;
            return bonds.Contains("maniShip") && ctx.IsCoreBond(bondId)
                && ctx.BondActive("maniShip") && ctx.BondActive(bondId);
        }

        static bool IsTraining(Dictionary<string, object> c) => G(c, "payout") as string == "perfect";
        static bool IsBandBounty(Dictionary<string, object> c)
            => System.Text.RegularExpressions.Regex.IsMatch(Convert.ToString(G(c, "effectId"), CultureInfo.InvariantCulture) ?? "",
                "^enemyeffect_b_[0-9]+$");

        /// <summary>与本模式可出现的敌人匹配的悬赏卡。</summary>
        static List<Dictionary<string, object>> BountyCards(IItemMetaCtx ctx, Func<Dictionary<string, object>, bool> test)
        {
            var cards = G(G(G(ctx.data, "choices"), "cards"), "bounty") as List<object> ?? new List<object>();
            var inactive = ctx.gd.inactiveEnemies ?? new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<Dictionary<string, object>>();
            foreach (var o in cards)
            {
                if (!(o is Dictionary<string, object> c)) continue;
                string enemyKey = G(c, "enemyKey") as string;
                if (test(c) && ctx.gd.enemy(enemyKey) != null && !inactive.Contains(enemyKey)) outp.Add(c);
            }
            return outp;
        }

        /// <summary>包装内置 handler：`{ ...base, ...hooks(base) }`。</summary>
        static void Wrap(MetaRegistry registry, string key,
            Func<Dictionary<string, object>, Dictionary<string, object>> hooks)
        {
            var baseH = registry.Get("item:" + key) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var outp = new Dictionary<string, object>(baseH, StringComparer.Ordinal);
            foreach (var kv in hooks(baseH)) outp[kv.Key] = kv.Value;
            registry.Item(key, outp);
        }

        static Action<IItemMetaCtx, Dictionary<string, object>> BaseHook(Dictionary<string, object> baseH, string name)
            => G(baseH, name) as Action<IItemMetaCtx, Dictionary<string, object>>;

        public static void RegisterMeta(MetaRegistry registry)
        {
            // 紧急调度券 — use_equip_reward_random_char_chess_in_shop {count}
            Wrap(registry, "chess_item_2_02_e", _ => KitShared.M(
                "onEquip", (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = BuffP(ctx, G(G(ev, "item"), "id") as string, "use_equip_reward_random_char_chess_in_shop")
                            ?? new Dictionary<string, object>();
                    double n = Math.Max(1, IntOf(G(p, "count"), 1));
                    var tried = new HashSet<int>();
                    for (int k = 0; k < n; k++)
                    {
                        var slots = ctx.ShopSlots();
                        var idx = new List<int>();
                        for (int i = 0; i < slots.Count; i++)
                        {
                            var s = slots[i];
                            if (s != null && G(s, "kind") as string == "chess" && !Json.Truthy(G(s, "sold")) && !tried.Contains(i))
                                idx.Add(i);
                        }
                        if (idx.Count == 0) break;
                        int pick = ctx.rng.Pick(idx);
                        var got = ctx.GrantChess(G(slots[pick], "id") as string);
                        if (got != null) ctx.SetShopSlot(pick, null);
                        else { tried.Add(pick); k--; }
                    }
                })));

            // 寻呼模块 — use_equip_reward_special_goods_char_chess {refresh_cnt, choice_cnt}
            Wrap(registry, "chess_item_4_01_e", _ => KitShared.M(
                "onEquip", (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = BuffP(ctx, G(G(ev, "item"), "id") as string, "use_equip_reward_special_goods_char_chess")
                            ?? new Dictionary<string, object>();
                    double n = Math.Max(1, IntOf(G(p, "refresh_cnt"), 3));
                    var bonds = new HashSet<string>(ctx.PieceBonds(KitShared.Num(G(G(ev, "target"), "uid"), 0)), StringComparer.Ordinal);
                    double maxTier = ctx.ShopLevel();
                    bool Shares(string id)
                    {
                        var c = ctx.gd.chess(id);
                        return c != null && G(c, "bonds") is List<object> bl && bl.Any(b => b is string bs && bonds.Contains(bs));
                    }
                    var ids = new List<string>();
                    for (int k = 0; k < n; k++)
                    {
                        // 不重复同一名干员：池里没有别人时给出更少的卡
                        string id = ctx.RollChess(maxTier, x => Shares(x) && !ids.Contains(x));
                        if (!string.IsNullOrEmpty(id)) ids.Add(id);
                    }
                    if (ids.Count > 0) ctx.OfferChess(ids, "item");
                    else ctx.Toast(I18n.Msg("{who}：没有可获得的同盟约干员", KitShared.M(
                        "who", I18n.Dn(G(ctx.gd.item(G(G(ev, "item"), "id") as string), "name") ?? ""))), "warn");
                })));

            // 教鞭 — trap_create_self_choice {choice_event}
            Wrap(registry, "chess_item_6_03_m", _ => KitShared.M(
                "onArt", (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var result = ctx.OfferBountyChoice(BountyCards(ctx, IsTraining), G(G(ev, "item"), "id") as string);
                    if (!Json.Truthy(G(result, "ok")))
                    {
                        ev["error"] = G(result, "error");
                        ev["detail"] = G(result, "detail");
                    }
                })));

            // “神秘顾客” — 随机一条 band 悬赏（enemyeffect_b_*）
            Wrap(registry, "chess_item_6_01_m", baseH => KitShared.M(
                "onArt", (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var cards = BountyCards(ctx, IsBandBounty);
                    if (cards.Count == 0)
                    {
                        BaseHook(baseH, "onArt")?.Invoke(ctx, ev);
                        return;
                    }
                    var offer = ctx.rng.Shuffle(new List<Dictionary<string, object>>(cards)).Take((int)OFFER_SIZE).ToList();
                    var card = ctx.rng.Pick(offer);
                    if (card == null || !ctx.AddBounty(card))
                    {
                        ev["error"] = "BAD_TARGET";
                        ev["detail"] = "no bounty available";
                    }
                })));

            // 画卷 — trap_copy_front_char
            Wrap(registry, "chess_item_6_02_m", _ => KitShared.M(
                "onArt", (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var target = LA(ev, "targets").FirstOrDefault(x => IsChess(x)) as Dictionary<string, object>;
                    if (target == null)
                    {
                        ev["error"] = "BAD_TARGET";
                        ev["detail"] = "no operator in range";
                        return;
                    }
                    // 获得之前快照：获得可能触发合并，清空 target.items 或摘走其中一件
                    var itemIds = LA(target, "items").Select(it => G(it, "id") as string).ToList();
                    var copy = ctx.GrantChess(G(target, "id") as string, false, "item:chess_item_6_02_m");
                    if (copy == null) { ev["error"] = "HAND_FULL"; return; }
                    foreach (var itemId in itemIds) ctx.GrantItem(itemId, "item:chess_item_6_02_m");
                })));

            // “神秘顾客” — 主动销毁：+count 资金，道具转交下一位存活玩家
            Wrap(registry, "chess_item_6_01_m", _ => KitShared.M(
                "onDestroy", (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (ev == null || G(ev, "reason") as string != "player") return;
                    var item = G(ev, "item") as Dictionary<string, object> ?? ctx.SourcePiece();
                    var p = BuffP(ctx, G(item, "id") as string, "trap_disney_special") ?? new Dictionary<string, object>();
                    double n = IntOf(G(p, "count"), 1);
                    if (n > 0) ctx.AddFunds(n, "item");
                    var mates = ctx.Teammates();
                    if (mates.Count == 0 || item == null) return;
                    double seat = ctx.seat.HasValue && IsInt(ctx.seat.Value) ? ctx.seat.Value : 0;
                    double Dist(ItemTeammate t)
                    {
                        double s = t.seat.HasValue && IsInt(t.seat.Value) ? t.seat.Value : 0;
                        double d = ((s - seat) % 64 + 64) % 64;
                        return d == 0 ? 64 : d;
                    }
                    var next = mates.OrderBy(Dist).FirstOrDefault();
                    next?.grantItem?.Invoke(G(item, "id") as string, "item");
                })));

            // 天师古鼎 — equip_with_another_gain_coin_when_gain_char {count, max} {other_equip, bond}
            Wrap(registry, "chess_item_6_03_e", baseH => KitShared.M(
                "onGain", (Action<IItemMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    BaseHook(baseH, "onGain")?.Invoke(ctx, ev);
                    if (ev == null || G(ev, "kind") as string != "chess" || G(ev, "piece") == null) return;
                    var piece = ctx.SourcePiece();
                    var holder = ctx.SourceHolder();
                    if (piece == null || holder == null) return;
                    var p = BuffP(ctx, G(piece, "id") as string, "equip_with_another_gain_coin_when_gain_char");
                    if (p == null) return;
                    string bond = G(p, "bond") is string bs && bs.Length > 0 ? bs : "yanShip";
                    var others = (Convert.ToString(G(p, "other_equip") ?? "", CultureInfo.InvariantCulture) ?? "")
                        .Split(',').Select(s => ctx.ItemKeyOf(s.Trim())).Where(s => !string.IsNullOrEmpty(s)).ToList();
                    var fresh = ctx.Piece(KitShared.Num(G(holder, "uid"), 0)) ?? holder;
                    double pieceUid = KitShared.Num(G(piece, "uid"), 0);
                    bool carries = LA(fresh, "items").Any(it => it is Dictionary<string, object> idict
                        && KitShared.Num(G(idict, "uid"), -1) != pieceUid
                        && others.Contains(ctx.ItemKeyOf(G(idict, "id") as string)));
                    if (!carries || !PieceIsMember(ctx, fresh, bond)) return;
                    string k = "cauldron:" + Convert.ToString(G(piece, "uid"), CultureInfo.InvariantCulture) + ":" +
                               Convert.ToString(ctx.round, CultureInfo.InvariantCulture);
                    if (ctx.Counter(k) >= Math.Max(0, IntOf(G(p, "max"), 3))) return;
                    ctx.IncCounter(k);
                    ctx.AddFunds(IntOf(G(p, "count"), 2), "item");
                })));
        }
    }
}
