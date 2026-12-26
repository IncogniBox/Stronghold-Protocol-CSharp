// Stronghold.Sim / Content/ContentBondAddonMeta.cs
//
// 逐行移植自原工程 server/sim/content/bonds/addon/meta.js（准备阶段的追加盟约逻辑）：
//   助力 deputShip  onPrepEnd：每个当前激活的盟约 +layer（tier ≥ 2 用 more_layer）
//   远见 visiShip   每 layer 层 +count 资金（PREP 已 prepEnd 记 pending）；layer1/layer2 第一次到达时锁存价格折扣
//   奇迹 miraShip   手动刷新且没有待用免费刷新时按 min(1, baseprob + prob·L) 概率免单
//   prepend 全局标记本回合的 onPrepEnd 已过。
//
// registry 与 ctx 由比赛层提供（server/match，不在 reference 里）；这里的 MetaRegistry 与接口只覆盖本文件用到的面。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>bonds/addon/meta.js 的 handler ctx（比赛层 → sim 的调用面）。</summary>
    public interface IBondAddonMetaCtx
    {
        /// <summary>本局数据 `{ bonds: { [id]: record } }`。</summary>
        Dictionary<string, object> data { get; }
        string phase { get; }
        double round { get; }

        bool BondActive(string bondId);
        Dictionary<string, object> Bond(string bondId);
        /// <summary>全部盟约状态：id → `{ active, tier, layers }`。</summary>
        Dictionary<string, object> Bonds();
        double Layers(string bondId);
        /// <summary>玩家计数器；缺失按 0（比赛层的口径）。</summary>
        double Counter(string key);
        void SetCounter(string key, double value);
        void AddPendingFunds(double n);
        void AddFunds(double n, string reason);
        void Toast(object message, string kind = "info");
        void AddLayers(string bondId, double n, bool requireActive, string reason);
        Dictionary<string, object> ChessRecord(string id);
        void ModifyPrice(double delta);
        double Rng();
        double GrantFreeRefresh(double n);
        /// <summary>`ps.roundStats()`（本回合的刷新 / 购买计数）。</summary>
        Dictionary<string, object> RoundStats();
        double ShopLevel();
        List<Dictionary<string, object>> ShopSlots();
        void SetShopSlot(int index, Dictionary<string, object> slot);
        /// <summary>`ctx.rollChess({ tier })`（规程奇迹的强制同阶）。</summary>
        string RollChess(int tier);
    }

    public static class ContentBondAddonMeta
    {
        const string C_VISI_PAID = "bondaddon:visi:paid";
        const string C_VISI_DISC = "bondaddon:visi:disc";
        const string C_MIRA_PAID = "bondaddon:mira:paid";
        const string C_PREP_ENDED = "bondaddon:prepEndedRound";

        /// <summary>补账钩子（除盟约自己的 onLayers 外）：盟约点亮时的 onActiveBonds 与其他时机。</summary>
        static readonly string[] SETTLE_HOOKS =
        {
            "onActiveBonds", "onRoundStart", "onPrepStart", "onPrepEnd", "onBuy", "onGain", "onSold", "onMerge",
        };

        static object G(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> O(object o, string k) => G(o, k) as Dictionary<string, object>;
        static List<object> LA(object o, string k) => G(o, k) as List<object> ?? new List<object>();
        static double N(object v, double d = 0) => KitShared.Num(v, d);

        /// <summary>某个盟约 buff 的黑板（`{ ...bb, ...bbStr }`）；没有该键 ⇒ {}。</summary>
        static Dictionary<string, object> Buff(IBondAddonMetaCtx ctx, string bondId, string key)
        {
            var rec = O(O(ctx.data, "bonds"), bondId);
            foreach (var o in LA(rec, "buffs"))
            {
                if (!(o is Dictionary<string, object> b) || G(b, "key") as string != key) continue;
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in O(b, "bb") ?? new Dictionary<string, object>()) outp[kv.Key] = kv.Value;
                foreach (var kv in O(b, "bbStr") ?? new Dictionary<string, object>()) outp[kv.Key] = kv.Value;
                return outp;
            }
            return new Dictionary<string, object>(StringComparer.Ordinal);
        }

        /// <summary>“每 layer 层 +count 资金”按当前层数补发（只在激活时）。</summary>
        static double SettleCoins(IBondAddonMetaCtx ctx, string bondId, string counterKey, string label)
        {
            if (!ctx.BondActive(bondId)) return 0;
            var p = Buff(ctx, bondId, "bond_layer_gain_coin");
            double step = N(G(p, "layer")), count = N(G(p, "count"));
            if (!(step > 0) || !(count > 0)) return 0;
            double due = Math.Floor(ctx.Layers(bondId) / step);
            double paid = ctx.Counter(counterKey);
            if (due <= paid) return 0;
            ctx.SetCounter(counterKey, due);
            double gain = (due - paid) * count;
            if (PrepEnded(ctx))
            {
                ctx.AddPendingFunds(gain);
                ctx.Toast(I18n.Msg("【{label}】层数达成，下回合开始时获得{gain}资金",
                    KitShared.M("label", I18n.Dn(label), "gain", gain)));
            }
            else
            {
                ctx.AddFunds(gain, "bond:" + bondId);
                ctx.Toast(I18n.Msg("【{label}】层数达成，获得{gain}资金",
                    KitShared.M("label", I18n.Dn(label), "gain", gain)));
            }
            return gain;
        }

        /// <summary>本回合 onPrepEnd 之后、PREP 阶段结束之前（剩余资金即将清空）。</summary>
        static bool PrepEnded(IBondAddonMetaCtx ctx) => ctx.phase == "PREP" && ctx.Counter(C_PREP_ENDED) == ctx.round;

        sealed class VisiDiscount
        {
            public string mode;
            public List<double> list;
            public double layer1 = double.PositiveInfinity, layer2 = double.PositiveInfinity, discount;
            public string bond;
        }

        /// <summary>远见的折扣黑板：规程 tier2（layer_list）→ 现代 layer1/layer2 → 旧的双键。</summary>
        static VisiDiscount VisiDiscountOf(IBondAddonMetaCtx ctx)
        {
            var tier2 = Buff(ctx, "visiShip", "bond_goods_disc_tier2");
            if (G(tier2, "layer_list") != null)
            {
                var tiers = new List<double>();
                if (G(tier2, "layer_list") is string ls)
                {
                    foreach (var s in ls.Split(','))
                        if (double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var v)) tiers.Add(v);
                }
                else if (G(tier2, "layer_list") is List<object> la)
                    foreach (var x in la) if (!double.IsNaN(N(x, double.NaN))) tiers.Add(N(x));
                tiers.Sort();
                return new VisiDiscount
                {
                    mode = "tier2", list = tiers, discount = N(G(tier2, "discount")),
                    bond = G(tier2, "bond") as string ?? "visiShip",
                };
            }
            var modern = Buff(ctx, "visiShip", "bond_multi_layer_char_goods_price_bond_discount");
            if (G(modern, "layer1") != null)
                return new VisiDiscount
                {
                    layer1 = N(G(modern, "layer1"), double.PositiveInfinity),
                    layer2 = N(G(modern, "layer2"), double.PositiveInfinity),
                    discount = N(G(modern, "discount")),
                    bond = G(modern, "bond") as string,
                };
            var own = Buff(ctx, "visiShip", "bond_layer_char_goods_price_bond_discount");
            var all = Buff(ctx, "visiShip", "bond_layer_char_goods_price_discount");
            return new VisiDiscount
            {
                layer1 = N(G(own, "layer"), double.PositiveInfinity),
                layer2 = N(G(all, "layer"), double.PositiveInfinity),
                discount = G(all, "discount") != null ? N(G(all, "discount")) : N(G(own, "discount")),
                bond = G(own, "bond") as string,
            };
        }

        static void LatchVisiDiscount(IBondAddonMetaCtx ctx)
        {
            if (!ctx.BondActive("visiShip")) return;
            var p = VisiDiscountOf(ctx);
            double L = ctx.Layers("visiShip");
            double cur = ctx.Counter(C_VISI_DISC);
            if (p.mode == "tier2")
            {
                // [ASSUMED] 每个达到的档位再叠一层 −discount，且只作用于远见干员。
                int reached = p.list.Count(x => L >= x);
                if (reached > cur)
                {
                    ctx.SetCounter(C_VISI_DISC, reached);
                    ctx.Toast(reached >= 2 ? "【远见】远见干员购买价格再次永久降低" : "【远见】远见干员购买价格永久降低");
                }
                return;
            }
            double t = L >= p.layer2 ? 2 : L >= p.layer1 ? 1 : 0;
            if (t > cur)
            {
                ctx.SetCounter(C_VISI_DISC, t);
                ctx.Toast(t >= 2 ? "【远见】所有干员购买价格永久降低" : "【远见】远见干员购买价格永久降低");
            }
        }

        static void VisiSettle(IBondAddonMetaCtx ctx)
        {
            SettleCoins(ctx, "visiShip", C_VISI_PAID, "远见");
            LatchVisiDiscount(ctx);
        }

        static void MiraSettle(IBondAddonMetaCtx ctx) => SettleCoins(ctx, "miraShip", C_MIRA_PAID, "奇迹");

        /// <summary>在全部补账钩子与盟约自己的层数事件上跑 `fn(ctx)` 的 handler。</summary>
        static Dictionary<string, object> Settler(string bondId, Action<IBondAddonMetaCtx> fn)
        {
            var h = KitShared.M(
                "onLayers", (Action<IBondAddonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (ev != null && G(ev, "bondId") as string == bondId) fn(ctx);
                }));
            foreach (var hook in SETTLE_HOOKS)
                h[hook] = (Action<IBondAddonMetaCtx, Dictionary<string, object>>)((ctx, ev) => fn(ctx));
            return h;
        }

        public static void RegisterMeta(MetaRegistry registry)
        {
            registry.Global("bondaddon_prepend", KitShared.M(
                "onPrepEnd", (Action<IBondAddonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                    ctx.SetCounter(C_PREP_ENDED, ctx.round))));

            registry.Bond("deputShip", KitShared.M(
                "onPrepEnd", (Action<IBondAddonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var me = ctx.Bond("deputShip");
                    if (me == null || !Json.Truthy(G(me, "active"))) return;
                    var p = Buff(ctx, "deputShip", "bond_activated_add_layer");
                    double tier = N(G(me, "tier"));
                    double add = tier >= 2 ? N(G(p, "more_layer"), N(G(p, "layer"))) : N(G(p, "layer"));
                    if (!(add > 0)) return;
                    var active = ctx.Bonds()
                        .Where(kv => kv.Value is Dictionary<string, object> bs && Json.Truthy(G(bs, "active")))
                        .Select(kv => kv.Key).ToList();
                    foreach (var id in active)
                        ctx.AddLayers(id, add, true, "bond:deputShip");
                })));

            var visi = Settler("visiShip", VisiSettle);
            visi["onPrice"] = (Action<IBondAddonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
            {
                if (ev == null || G(ev, "kind") as string != "chess") return;
                double t = ctx.Counter(C_VISI_DISC);
                if (t <= 0) return;
                var p = VisiDiscountOf(ctx);
                double disc = p.discount;
                if (!(disc > 0)) return;
                if (p.mode == "tier2")
                {
                    var rec2 = ctx.ChessRecord(G(ev, "id") as string);
                    var bonds2 = LA(rec2, "bonds");
                    if (rec2 == null || !bonds2.Contains(p.bond ?? "visiShip")) return;
                    ctx.ModifyPrice(-disc * t);
                    return;
                }
                if (t < 2)
                {
                    var rec = ctx.ChessRecord(G(ev, "id") as string);
                    var bonds = LA(rec, "bonds");
                    string bond = p.bond ?? "visiShip";
                    if (rec == null || !bonds.Contains(bond)) return;
                }
                ctx.ModifyPrice(-disc); // 不会低于 0（ctx.modifyPrice）；1 → 0 与任何价格一致
            });
            registry.Bond("visiShip", visi);

            var mira = Settler("miraShip", MiraSettle);
            mira["onRefresh"] = (Action<IBondAddonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
            {
                if (ev == null || Json.Truthy(G(ev, "trigger")) || !ctx.BondActive("miraShip")) return;
                ForceShopTier(ctx);
                if (ctx.GrantFreeRefresh(0) > 0) return;
                var p = Buff(ctx, "miraShip", "bond_refresh_shop_next_free");
                double chance = Math.Max(0, Math.Min(1, N(G(p, "baseprob")) + N(G(p, "prob")) * ctx.Layers("miraShip")));
                if (ctx.Rng() < chance)
                {
                    ctx.GrantFreeRefresh(1);
                    ctx.Toast("【奇迹】下次刷新不消耗资金");
                }
            });
            registry.Bond("miraShip", mira);

            // 规程 奇迹: 层数达到 bond_layer_shop_same_tier 后，每次手动刷新强制第一个未售干员位为当前商店阶级
            registry.Bond("skillfulShip", KitShared.M(
                "onRefresh", (Action<IBondAddonMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (ev != null && Json.Truthy(G(ev, "trigger"))) return;
                    if (!ctx.BondActive("skillfulShip")) return;
                    var stats = ctx.RoundStats();
                    if (N(G(stats, "refreshes")) != 1) return;
                    var p = Buff(ctx, "skillfulShip", "bond_layer_refresh_shop_award_equip");
                    if (ctx.Layers("skillfulShip") < N(G(p, "layer"), double.PositiveInfinity)) return;
                    double left = N(G(p, "count"));
                    var slots = ctx.ShopSlots();
                    for (int i = 0; i < slots.Count && left > 0; i++)
                    {
                        var slot = slots[i];
                        if (slot == null || !Equals(G(slot, "kind"), "item") || Json.Truthy(G(slot, "sold"))) continue;
                        var copy = new Dictionary<string, object>(slot, StringComparer.Ordinal) { ["price"] = N(G(p, "price")) };
                        ctx.SetShopSlot(i, copy);
                        left--;
                    }
                })));
        }

        /// <summary>规程 奇迹: 层数达到门槛后，手动刷新把第一个未售干员位强制成当前商店阶级。</summary>
        static void ForceShopTier(IBondAddonMetaCtx ctx)
        {
            var p = Buff(ctx, "miraShip", "bond_layer_shop_same_tier");
            if (G(p, "layer") == null || !ctx.BondActive("miraShip")) return;
            if (ctx.Layers("miraShip") < N(G(p, "layer"), double.PositiveInfinity)) return;
            var slots = ctx.ShopSlots();
            int tier = (int)ctx.ShopLevel();
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot == null || !Equals(G(slot, "kind"), "chess") || Json.Truthy(G(slot, "sold"))) continue;
                var id = ctx.RollChess(tier);
                if (id != null)
                {
                    var copy = new Dictionary<string, object>(slot, StringComparer.Ordinal) { ["id"] = id, ["kind"] = "chess" };
                    ctx.SetShopSlot(i, copy);
                }
                return;
            }
        }
    }
}
