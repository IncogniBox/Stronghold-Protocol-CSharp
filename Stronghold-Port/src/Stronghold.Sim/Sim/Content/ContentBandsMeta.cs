// Stronghold.Sim / Content/ContentBandsMeta.cs
//
// 逐行移植自原工程 server/sim/content/bands/meta.js（准备阶段的 40 条战斗策略 = bands）：
//   每个策略的 handler 由其 buff 的官方键组装（数字来自 bb / bbStr）；只在战斗里生效的键（env_gbuff_new_with_verify、
//   auto_chess_change_map）留在 battle 侧。起始 LP 与坎诺特的余钱是比赛层自己的规则。
//   K 表（buff key → (params, bandId) → hooks）、bandMetaHandler（同键多组按顺序合并）、registerMeta（每个 band + 鸭爵全局）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>bands/meta.js 需要的数据视图。</summary>
    public interface IBandMetaGameData
    {
        Dictionary<string, object> item(string id);
        Dictionary<string, object> chess(string id);
        Dictionary<string, object> enemy(string key);
        Dictionary<string, object> bond(string id);
        Dictionary<string, object> band(string id);
        object tierOf(string id);
        /// <summary>support/index.js 的 bandEffectId：记录的 effectRef（否则 id）。</summary>
        string bandEffectId(string bandId);
    }

    /// <summary>bands/meta.js 的 handler ctx。</summary>
    public interface IBandMetaCtx
    {
        IBandMetaGameData gd { get; }
        Rng rng { get; }
        double round { get; }
        object playerId { get; }
        string BandId();
        double ShopLevel();
        double Funds();
        double Counter(string key);
        void SetCounter(string key, double value);
        double IncCounter(string key, double n);
        List<Dictionary<string, object>> ShopSlots();
        void SetShopSlot(int index, object value);
        List<Dictionary<string, object>> Board();
        Dictionary<string, object> Piece(double uid);
        Dictionary<string, object> ChessRecord(string id);
        List<string> PieceBonds(double uid);
        Dictionary<string, object> RoundStats();
        Dictionary<string, object> Bonds();
        void AddLayers(string bond, double n, bool requireActive, string reason);
        object GrantItem(string id, Dictionary<string, object> opts = null);
        object GrantChess(string id, Dictionary<string, object> opts = null);
        void OfferItems(List<string> ids, string source);
        void SetPrice(double value);
        void AddPendingFunds(double n);
        List<Dictionary<string, object>> GarrisonsOf(double uid);
        int TriggerGarrisons(double uid, string eventType);
        List<IBandMetaCtx> Teammates();
        double Layers(string bond);
        double BondCount(string bond);
        string RollChess(string bond, double maxTier);
        Dictionary<string, object> RollPool(string poolId, List<string> exclude = null);
        string RollItem(double maxTier);
        int TriggerGarrisons(double uid, string eventType, double? asUid);
        /// <summary>`ctx.setDeviceActive(alias, on)`：规程装置别名开关（bands_devices 全局）。</summary>
        void SetDeviceActive(string alias, bool on);
    }

    public static class ContentBandsMeta
    {
        public const string DUCK_BAND = "band_ducklord";
        public const double DUCK_COINS = 1;
        static readonly HashSet<string> DUCK_KINDS = new HashSet<string>(StringComparer.Ordinal) { "normal", "boss", "hidden" };
        static readonly double OFFICIAL_MID_COL = (Geo.BOSS_RECT.c0 + Geo.BOSS_RECT.c1) / 2.0;

        static object G(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> O(object o, string k) => G(o, k) as Dictionary<string, object>;
        static List<object> LA(object o, string k) => G(o, k) as List<object> ?? new List<object>();
        static string S(object v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        static bool ChessKind(object p) => G(p, "kind") as string == "chess";

        static double Num(object v, double d = 0) => ContentGarrisonsMeta.Num(v, d);

        /// <summary>JS 的 `Math.trunc(num(v, d))`。</summary>
        static double IntOf(object v, double d = 0)
        {
            double n = Num(v, d);
            return double.IsNaN(n) || double.IsInfinity(n) ? d : Math.Truncate(n);
        }

        /// <summary>[ASSUMED] DESIGN §34.5：bb.count 的授予与槽位循环共用官方 count 上限（调用时读取）。</summary>
        static double TimesOf(object v, double d = 1)
            => Math.Min(Limits.BbCap("count"), Math.Max(1, IntOf(v, d)));

        /// <summary>
        /// 规程数据（bands/meta.js 的 `version.family === 'regulation'`）：数据里盟约效果键换成 act3 系列；
        /// 默认数据仍是 act1/act2 键，以此判定，避免给 IBandMetaCtx 增加赛季节字段。
        /// </summary>
        static bool IsRegulation(IBandMetaCtx ctx)
        {
            var rec = ctx.gd.bond("yanShip");
            string key = rec != null && G(rec, "bbStr") is Dictionary<string, object> bs ? G(bs, "key") as string : null;
            return key != null && key.StartsWith("act3autochess", StringComparison.Ordinal);
        }

        static List<string> ListOf(object s)
            => S(s).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        static bool HasBond(IBandMetaCtx ctx, string id, string bond)
        {
            var c = ctx.gd.chess(id);
            return c != null && LA(c, "bonds").Any(b => b is string bs && bs == bond);
        }

        static bool IsNormalChess(IBandMetaCtx ctx, string id)
        {
            var c = ctx.gd.chess(id);
            return c != null && !Json.Truthy(G(c, "isGolden"));
        }

        /// <summary>每回合计数器：回合变了就懒重置。</summary>
        static double RoundCounter(IBandMetaCtx ctx, string key)
        {
            if (ctx.Counter(key + ":r") != ctx.round) { ctx.SetCounter(key + ":r", ctx.round); ctx.SetCounter(key, 0); }
            return ctx.Counter(key);
        }

        static double BumpRound(IBandMetaCtx ctx, string key, double n = 1)
        {
            RoundCounter(ctx, key);
            return ctx.IncCounter(key, n);
        }

        /// <summary>按 id 授予一件装备或一名干员；0.4.2 起 bbStr.type 可显式指定表（char / equip / trap）。</summary>
        static object Grant(IBandMetaCtx ctx, string id, Dictionary<string, object> opts = null)
        {
            string type = opts != null && opts.TryGetValue("type", out var tv) ? tv as string : null;
            if (type == "char") return ctx.gd.chess(id) != null ? ctx.GrantChess(id, opts) : null;
            if (type == "equip" || type == "trap") return ctx.gd.item(id) != null ? ctx.GrantItem(id, opts) : null;
            if (ctx.gd.item(id) != null) return ctx.GrantItem(id, opts);
            if (ctx.gd.chess(id) != null) return ctx.GrantChess(id, opts);
            return null;
        }

        /// <summary>商店里未售出的干员槽位下标。</summary>
        static List<int> ChessSlots(IBandMetaCtx ctx)
            => ctx.ShopSlots().Select((s, i) => s != null && G(s, "kind") as string == "chess" && !Json.Truthy(G(s, "sold")) ? i : -1)
                .Where(i => i >= 0).ToList();

        /// <summary>一个装备池里至多 n 个不同 id。</summary>
        static List<string> RollItems(IBandMetaCtx ctx, string poolId, double n, List<string> exclude = null)
        {
            var outp = new List<string>();
            int count = (int)n;
            if (exclude != null && exclude.Count > 0)
            {
                // [ASSUMED] 凯瑟琳的额度用完后，按不重复抽样取至多 count 件（官方 aceffect_band_26）。
                for (int k = 0; k < count; k++)
                {
                    var r = ctx.RollPool(poolId, exclude.Concat(outp).ToList());
                    if (r == null || G(r, "kind") as string != "item") break;
                    outp.Add(G(r, "id") as string);
                }
                return outp;
            }
            for (int k = 0; k < count * 6 && outp.Count < count; k++)
            {
                var r = ctx.RollPool(poolId);
                if (r == null || G(r, "kind") as string != "item") break;
                string id = G(r, "id") as string;
                if (!outp.Contains(id)) outp.Add(id);
            }
            return outp;
        }

        /// <summary>指定盟约的随机干员，tier ≤ 商店等级（anyTier 时退回任意 tier）。</summary>
        static string RollBond(IBandMetaCtx ctx, string bond, bool anyTier = false)
            => ctx.RollChess(bond, Math.Max(1, ctx.ShopLevel())) ?? (anyTier ? ctx.RollChess(bond, 6) : null);

        // =============================================================================================================
        // buff key → (params[], bandId) → hooks

        static readonly Dictionary<string, Func<List<Dictionary<string, object>>, string, Dictionary<string, object>>> K
            = BuildK();

        static Dictionary<string, Func<List<Dictionary<string, object>>, string, Dictionary<string, object>>> BuildK()
        {
            var K = new Dictionary<string, Func<List<Dictionary<string, object>>, string, Dictionary<string, object>>>(StringComparer.Ordinal);

            K["prep_finish_char_bond_add_layer"] = (ps, _) => KitShared.M(
                "onPrepEnd", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    double n = IntOf(G(ps[0], "layer"), 0);
                    if (n <= 0) return;
                    var byTier = new List<KeyValuePair<object, List<Dictionary<string, object>>>>();
                    foreach (var p in ctx.Board())
                    {
                        if (p == null || !ChessKind(p)) continue;
                        object t = G(p, "tier") ?? ctx.gd.tierOf(G(p, "id") as string);
                        var hit = byTier.FindIndex(kv => Equals(kv.Key, t));
                        if (hit < 0) byTier.Add(new KeyValuePair<object, List<Dictionary<string, object>>>(t, new List<Dictionary<string, object>>()));
                        byTier[hit < 0 ? byTier.Count - 1 : hit].Value.Add(p);
                    }
                    byTier.Sort((a, b) => Num(a.Key).CompareTo(Num(b.Key)));
                    foreach (var kv in byTier)
                    {
                        var p = ctx.rng.Pick(kv.Value);
                        foreach (var b in BondsOf(ctx, p)) ctx.AddLayers(b, n, IsRegulation(ctx), "band");
                    }
                }));

            K["band_first_self_refresh_present_char"] = (ps, _) => KitShared.M(
                "onRefresh", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    if (Num(G(ctx.RoundStats(), "refreshes"), 0) > 2) return;
                    double need = TimesOf(G(p, "count"), 1);
                    string bond = G(p, "bond") as string;
                    var idx = ChessSlots(ctx);
                    var slots = ctx.ShopSlots();
                    double have = idx.Count(i => HasBond(ctx, G(slots[i], "id") as string, bond));
                    var others = ctx.rng.Shuffle(idx.Where(i => !HasBond(ctx, G(slots[i], "id") as string, bond)).ToList());
                    foreach (var i in others)
                    {
                        if (have >= need) break;
                        string id = RollBond(ctx, bond);
                        if (id == null) break;
                        ctx.SetShopSlot(i, KitShared.M("kind", "chess", "id", id));
                        have++;
                    }
                }));

            K["band_shop_refresh_copy_max_lv_char"] = (ps, _) => KitShared.M(
                "onRefresh", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var slots = ctx.ShopSlots();
                    var idx = ChessSlots(ctx);
                    if (idx.Count < 2) return;
                    double best = -1;
                    foreach (var i in idx) best = Math.Max(best, Num(ctx.gd.tierOf(G(slots[i], "id") as string)));
                    int src = ctx.rng.Pick(idx.Where(i => Num(ctx.gd.tierOf(G(slots[i], "id") as string)) == best).ToList());
                    int dst = ctx.rng.Pick(idx.Where(i => i != src).ToList());
                    ctx.SetShopSlot(dst, KitShared.M("kind", "chess", "id", G(slots[src], "id"), "frozen", true));
                }));

            K["preparation_start_gain_chess_from_round"] = (ps, _) => KitShared.M(
                "onPrepStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    foreach (var p in ps)
                    {
                        string id = G(p, "chess") as string ?? G(p, "chess_id") as string;
                        if (ctx.round != IntOf(G(p, "round"), -1) || id == null) continue;
                        for (int k = 0; k < TimesOf(G(p, "count"), 1); k++)
                            Grant(ctx, id, KitShared.M("requirePool", false, "source", "band", "type", G(p, "type")));
                    }
                }));

            K["preparation_start_gain_chess_every_n_round"] = (ps, _) => KitShared.M(
                "onPrepStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    foreach (var p in ps)
                    {
                        double n = IntOf(G(p, "round"), 0);
                        string id = G(p, "chess") as string ?? G(p, "chess_id") as string;
                        if (n <= 0 || ctx.round % n != 0 || id == null) continue;
                        for (int k = 0; k < TimesOf(G(p, "count"), 1); k++)
                            Grant(ctx, id, KitShared.M("source", "band", "type", G(p, "type")));
                    }
                }));

            K["give_coin_in_round"] = (ps, _) => KitShared.M(
                "onIncome", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    foreach (var p in ps)
                        if (ctx.round == IntOf(G(p, "round"), -1))
                            ev["income"] = Math.Max(0, IntOf(G(p, "coin"), 0));
                }));

            K["prep_start_gain_chess_from_pool_in_round"] = (ps, _) => KitShared.M(
                "onPrepStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    foreach (var p in ps)
                    {
                        if (ctx.round != IntOf(G(p, "round"), -1)) continue;
                        for (int k = 0; k < TimesOf(G(p, "count"), 1); k++)
                        {
                            var r = ctx.RollPool(G(p, "pool") as string);
                            if (r != null) Grant(ctx, G(r, "id") as string, KitShared.M("source", "band"));
                        }
                    }
                }));

            K["band_coin_cost_gain_random_char_by_shop_level"] = (ps, _) => KitShared.M(
                "onSpend", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    double step = IntOf(G(p, "coin_cnt"), 0);
                    double amount = Num(G(ev, "amount"), 0);
                    if (step <= 0 || !(amount > 0)) return;
                    double acc = ctx.IncCounter("band:kirara:acc", amount);
                    int guard = 0;
                    double limit = Steps.BurstLimit(10000); // [ASSUMED] 一次消费最多这么多轮商店抽取
                    while (acc >= step && guard++ < limit)
                    {
                        acc = ctx.IncCounter("band:kirara:acc", -step);
                        for (int k = 0; k < TimesOf(G(p, "count"), 1); k++)
                        {
                            string id = ctx.RollChess(null, Math.Max(1, ctx.ShopLevel()));
                            if (id != null) ctx.GrantChess(id, KitShared.M("source", "band"));
                        }
                    }
                }));

            // 佩佩：下一次手动刷新（照常付费）优先出现 <萨尔贡> 干员
            K["up_shop_next_refresh_must_present_bond_char"] = (ps, _) => KitShared.M(
                "onLevelUp", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    if (!ListOf(G(p, "lvlist")).Select(x => Num(x, double.NaN)).Contains(Num(G(ev, "level"), double.NaN))) return;
                    ctx.IncCounter("band:pepe:special", 1);
                }),
                "onRefresh", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (ctx.Counter("band:pepe:special") <= 0) return;
                    ctx.IncCounter("band:pepe:special", -1);
                    string bond = G(ps[0], "bond") as string;
                    var slots = ctx.ShopSlots();
                    foreach (var i in ChessSlots(ctx))
                    {
                        if (HasBond(ctx, G(slots[i], "id") as string, bond)) continue;
                        string id = RollBond(ctx, bond);
                        if (id == null) break;
                        ctx.SetShopSlot(i, KitShared.M("kind", "chess", "id", id));
                    }
                }));

            K["gain_bond_char_per_round"] = (ps, _) => KitShared.M(
                "onRoundStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    double r0 = IntOf(G(p, "round"), 1), every = Math.Max(1, IntOf(G(p, "preround"), 1));
                    if (ctx.round < r0 || (ctx.round - r0) % every != 0) return;
                    for (int k = 0; k < TimesOf(G(p, "count"), 1); k++)
                    {
                        string id = RollBond(ctx, G(p, "bond") as string, !IsRegulation(ctx));
                        if (id != null) ctx.GrantChess(id, KitShared.M("source", "band"));
                    }
                }));

            K["first_buy_in_round_char_price_change"] = (ps, _) => KitShared.M(
                "onPrice", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    if (G(ev, "kind") as string != "chess" || !HasBond(ctx, G(ev, "id") as string, G(p, "bond") as string)) return;
                    if (ctx.Counter("band:sciurus:r") == ctx.round) return;
                    ctx.SetPrice(Math.Min(Num(G(ev, "price"), 0), IntOf(G(p, "price"), 1)));
                }),
                "onBuy", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    if (G(ev, "kind") as string == "chess"
                        && HasBond(ctx, G(O(ev, "slot"), "id") as string, G(ps[0], "bond") as string))
                        ctx.SetCounter("band:sciurus:r", ctx.round);
                }));

            K["band_cost_coin_reach_cnt_gain_chess_from_pool"] = (ps, _) => KitShared.M(
                "onSpend", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    if (ctx.Counter("band:paganini:done") > 0) return;
                    double spent = ctx.IncCounter("band:paganini:spent", Math.Max(0, IntOf(G(ev, "amount"), 0)));
                    if (spent < IntOf(G(p, "coin_cnt"), 0)) return;
                    var r = ctx.RollPool(G(p, "pool") as string);
                    if (r != null && Grant(ctx, G(r, "id") as string, KitShared.M("source", "band")) != null)
                        ctx.SetCounter("band:paganini:done", 1);
                }));

            K["round_start_bond_check_gain_layer"] = (ps, _) => KitShared.M(
                "onRoundStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    if (ctx.round != IntOf(G(p, "round"), -1)) return;
                    var active = ctx.Bonds()
                        .Where(kv => kv.Value is Dictionary<string, object> bd && Json.Truthy(G(bd, "active")))
                        .Select(kv => kv.Key).ToList();
                    double n = active.Count == IntOf(G(p, "factioncount"), 1) ? IntOf(G(p, "count1"), 0) : IntOf(G(p, "count2"), 0);
                    foreach (var b in active)
                    {
                        if (Json.Truthy(G(ctx.gd.bond(b), "noStack"))) continue;
                        ctx.AddLayers(b, n, true, "band");
                    }
                }));

            K["up_shop_add_special_goods"] = (ps, bandId) => KitShared.M(
                "onLevelUp", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    bool cathy = ctx.gd.bandEffectId(bandId) == "band_cathy";
                    var exclude = cathy && ctx.Counter("band:cathy:cellTaken") != 0
                        ? new List<string> { "chess_item_5_08_e_a" } : new List<string>();
                    var ids = RollItems(ctx, G(p, "pool") as string, TimesOf(G(p, "count"), 3), exclude);
                    if (ids.Count > 0) ctx.OfferItems(ids, cathy ? "band:band_cathy" : "band");
                }));

            K["coin_carry_over"] = (ps, _) => KitShared.M(
                "onIncome", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    double cap = IntOf(G(p, "capital"), 0), left = ctx.Funds();
                    if (cap <= 0 || left < cap) return;
                    double bonus = Math.Min(IntOf(G(p, "max"), double.PositiveInfinity), Math.Floor(left / cap) * IntOf(G(p, "interest"), 0));
                    if (bonus > 0) ev["income"] = IntOf(G(ev, "income"), 0) + bonus;
                }));

            K["round_start_activate_char_chess_effect_in_board"] = (ps, _) => KitShared.M(
                "onRoundStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    string eventName = G(p, "event_type") as string ?? "SERVER_GAIN";
                    var cands = ctx.Board()
                        .Where(v => v != null && ChessKind(v)
                                    && ctx.GarrisonsOf(Num(G(v, "uid"), double.NaN)).Any(g => G(g, "eventType") as string == eventName))
                        .ToList();
                    if (cands.Count == 0) return;
                    cands.Sort((a, b) =>
                    {
                        int c = Num(G(b, "col"), 0).CompareTo(Num(G(a, "col"), 0));
                        return c != 0 ? c : Num(G(a, "row"), 0).CompareTo(Num(G(b, "row"), 0));
                    });
                    foreach (var v in cands.Take((int)TimesOf(G(p, "count"), 1)))
                    {
                        if (eventName == "SERVER_GAIN") ContentGarrisonsMeta.TriggerGainEffects(BandGarrisonAdapter(ctx), v);
                        else ctx.TriggerGarrisons(Num(G(v, "uid"), double.NaN), eventName);
                    }
                }));

            K["first_sell_char_chess_exchange_char_chess_in_shop"] = (ps, _) => KitShared.M(
                "onSold", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var piece = O(ev, "piece");
                    if (piece == null || !ChessKind(piece) || !IsNormalChess(ctx, G(piece, "id") as string)) return;
                    if (RoundCounter(ctx, "band:vodfox") >= Math.Max(1, IntOf(G(ps[0], "count"), 1))) return;
                    var slots = ctx.ShopSlots();
                    var idx = ChessSlots(ctx);
                    if (idx.Count == 0) return;
                    int i = ctx.rng.Pick(idx);
                    var got = ctx.GrantChess(G(slots[i], "id") as string, KitShared.M("source", "band"));
                    if (got == null) return;
                    ctx.SetShopSlot(i, KitShared.M("kind", "chess", "id", G(piece, "id")));
                    ev["gain"] = 0.0;
                    BumpRound(ctx, "band:vodfox");
                }));

            K["round_start_gain_char_chess_in_shop_every_n_round"] = (ps, _) => KitShared.M(
                "onPrepStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    double n = IntOf(G(p, "round"), 0);
                    if (n <= 0 || ctx.round % n != 0) return;
                    for (int k = 0; k < TimesOf(G(p, "count"), 1); k++)
                    {
                        var idx = ChessSlots(ctx);
                        if (idx.Count == 0) return;
                        int i = ctx.rng.Pick(idx);
                        if (ctx.GrantChess(G(ctx.ShopSlots()[i], "id") as string, KitShared.M("source", "band")) != null)
                            ctx.SetShopSlot(i, null);
                    }
                }));

            K["round_start_gain_coin_by_bond_char_chess_buy"] = (ps, _) => KitShared.M(
                "onBuy", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    if (G(ev, "kind") as string != "chess" || !HasBond(ctx, G(O(ev, "slot"), "id") as string, G(p, "bond") as string)) return;
                    double n = IntOf(G(p, "count"), 1), max = IntOf(G(p, "max_count"), double.PositiveInfinity);
                    double used = RoundCounter(ctx, "band:mlynar");
                    double add = Math.Min(n, max - used);
                    if (add <= 0) return;
                    ctx.AddPendingFunds(add);
                    BumpRound(ctx, "band:mlynar", add);
                }));

            // 官方数据里的别名键（meta.js: shop_up_bond_refresh_once / buy_bond_char_gain_coin / round_buy_bond_char_price）
            K["shop_up_bond_refresh_once"] = K["up_shop_next_refresh_must_present_bond_char"];
            K["buy_bond_char_gain_coin"] = K["round_start_gain_coin_by_bond_char_chess_buy"];
            K["round_buy_bond_char_price"] = K["first_buy_in_round_char_price_change"];

            K["refresh_shop_count_gain_coin_bond_char_chess"] = (ps, _) => KitShared.M(
                "onRefresh", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    double every = IntOf(G(p, "refresh_count"), 0);
                    if (every <= 0) return;
                    double refreshes = IsRegulation(ctx)
                        ? Num(G(ctx.RoundStats(), "refreshes"), 0)
                        : ctx.IncCounter("band:chiave:refreshes", 1);
                    if (refreshes % every != 0) return;
                    if (RoundCounter(ctx, "band:chiave") >= IntOf(G(p, "max_count"), double.PositiveInfinity)) return;
                    string id = RollBond(ctx, G(p, "bond") as string);
                    if (id != null && ctx.GrantChess(id, KitShared.M("source", "band")) != null) BumpRound(ctx, "band:chiave");
                }));

            K["preparation_start_add_special_goods_every_n_round"] = (ps, _) => KitShared.M(
                "onPrepStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var p = ps[0];
                    double n = IntOf(G(p, "round"), 0);
                    if (n <= 0 || ctx.round % n != 0) return;
                    var ids = RollItems(ctx, G(p, "pool") as string,
                        Math.Min(Limits.BbCap("refresh_cnt"), Math.Max(1, IntOf(G(p, "refresh_cnt"), 2))));
                    double choices = Math.Min(Limits.BbCap("choice_cnt"), Math.Max(1, IntOf(G(p, "choice_cnt"), 1)));
                    for (int k = 0; k < choices && ids.Count > 0; k++) ctx.OfferItems(ids, "band");
                }));

            return K;
        }

        /// <summary>棋子视图的盟约（自己的 ∪ 变形同构体授予 ∪ 特质授予）。</summary>
        static List<string> BondsOf(IBandMetaCtx ctx, Dictionary<string, object> piece)
        {
            if (piece == null) return new List<string>();
            double uid = Num(G(piece, "uid"), double.NaN);
            bool hasUid = !double.IsNaN(uid) && Math.Floor(uid) == uid && uid > 0;
            if (hasUid)
            {
                var live = ctx.PieceBonds(uid);
                if (live != null) return live;
            }
            var fresh = hasUid ? ctx.Piece(uid) : null;
            var p = fresh != null && ChessKind(fresh) ? fresh : piece;
            var rec = ctx.ChessRecord(G(p, "id") as string);
            return ContentSupportMeta.MetaBondsCore(p, rec, null, id => ctx.gd.item(id), id => ctx.gd.bond(id) != null)
                .Select(x => S(x)).ToList();
        }

        // =============================================================================================================
        // 鸭爵（全局）

        /// <summary>band 的 `round_start_all_player_change_enemy_2` 参数；没有则 null。</summary>
        static Dictionary<string, object> DuckParams(IBandMetaCtx ctx, string bandId)
        {
            foreach (var b in ContentSupport.BuffsOf(ctx.gd.band(bandId)))
                if (Equals(KitShared.Get(b, "key"), "round_start_all_player_change_enemy_2"))
                    return KitShared.Get(b, "p") as Dictionary<string, object>;
            return null;
        }

        /// <summary>JS 的 unitAction：spec 的 actionIndex，否则按列表里的序号 `#pos`。</summary>
        static string UnitAction(Dictionary<string, object> s, int pos)
            => G(s, "actionIndex") is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d
                ? "n:" + d.ToString(CultureInfo.InvariantCulture) : "#" + pos;

        /// <summary>不算这波自己的单位：悬赏单位（每玩家不同）与更早的替换。</summary>
        static bool DuckNotOwn(object o)
        {
            if (!(o is Dictionary<string, object> s)) return true;
            string tag = S(G(s, "tag"));
            return tag == "bounty" || tag == "duck";
        }

        /// <summary>0.4 的 duckPicks：返回 (action, k, enemyKey)；同一次调用的替换共用一个敌人种类。</summary>
        static List<(string action, int k, string enemyKey)> DuckPicks(IBandMetaCtx ctx, Rng rng,
            List<object> baseList, Dictionary<string, object> p, List<object> routes, string side, bool leader, Rng typeRng)
        {
            var outp = new List<(string, int, string)>();
            var ducks = ListOf(G(p, "enemylist")).Where(k => ctx.gd.enemy(k) != null).ToList();
            if (ducks.Count == 0 || baseList == null) return outp;
            double lo = Math.Max(0, IntOf(G(p, "min"), 0)), hi = Math.Max(lo, IntOf(G(p, "max"), lo));
            double want = lo + rng.Int(hi - lo + 1);
            if (want <= 0) return outp;
            bool half = side == "L" || side == "R";
            bool OnHalf(Dictionary<string, object> s)
            {
                if (!half) return true;
                double ri = Num(G(s, "routeIndex"), double.NaN);
                var r = routes != null && !double.IsNaN(ri) && ri >= 0 && ri < routes.Count
                    ? routes[(int)ri] as Dictionary<string, object> : null;
                var end = r != null ? LA(r, "end") : new List<object>();
                double c = end.Count > 1 ? Num(end[1], double.NaN) : double.NaN;
                return side == "R" ? c > OFFICIAL_MID_COL : c < OFFICIAL_MID_COL;
            }
            // 每个敌人一条（多 count 规格拆开），按刷新时间排序；action 身份 + 第 k 个
            var flat = new List<(int i, int k, double t, string action)>();
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            int pos = -1;
            for (int i = 0; i < baseList.Count; i++)
            {
                if (!(baseList[i] is Dictionary<string, object> s) || DuckNotOwn(s)) continue;
                pos++;
                string action = UnitAction(s, pos);
                int cnt = (int)Math.Max(1, IntOf(G(s, "count"), 1));
                int k0 = seen.TryGetValue(action, out var prev) ? prev : 0;
                seen[action] = k0 + cnt;
                string tag = S(G(s, "tag"));
                if (!OnHalf(s) || tag == "boss" || tag == "part") continue;
                for (int k = 0; k < cnt; k++)
                    flat.Add((i, k0 + k, Num(G(s, "time"), 0) + k * Num(G(s, "interval"), 0), action));
            }
            flat.Sort((a, b) =>
            {
                int c = a.t.CompareTo(b.t);
                if (c != 0) return c;
                if (a.i != b.i) return a.i.CompareTo(b.i);
                return a.k.CompareTo(b.k);
            });
            double w0 = Num(G(p, "minweight"), 0), w1 = Num(G(p, "maxweight"), 1);
            int n = flat.Count;
            var ok = new List<(int i, int k, double t, string action)>();
            for (int j = 0; j < flat.Count; j++)
            {
                var f = flat[j];
                var s = (Dictionary<string, object>)baseList[f.i];
                var e = ctx.gd.enemy(G(s, "enemyKey") as string);
                double frac = n > 1 ? (double)j / (n - 1) : 0;
                bool inside = frac >= w0 - 1e-9 && frac <= w1 + 1e-9;
                bool countOk = !(G(s, "countInTotal") is bool ci && ci == false);
                bool rankOk = e != null && G(e, "rank") as string != "BOSS" && !Json.Truthy(G(e, "notCountInTotal"));
                bool motionOk = G(O(e, "stats"), "motion") as string != "FLY";
                double ri = Num(G(s, "routeIndex"), double.NaN);
                var route = routes != null && !double.IsNaN(ri) && ri >= 0 && ri < routes.Count
                    ? routes[(int)ri] as Dictionary<string, object> : null;
                bool lower = MatchWaves.GateOf(route != null ? G(route, "start") : null, leader) == "lower";
                if (!Json.Truthy(G(s, "tag")) && countOk && rankOk && motionOk && inside && lower) ok.Add(f);
            }
            var picked = rng.Shuffle(ok).Take((int)want).ToList();
            if (picked.Count == 0) return outp;
            string enemyKey = typeRng.Pick(ducks);
            foreach (var f in picked) outp.Add((f.action, f.k, enemyKey));
            return outp;
        }

        /// <summary>0.4 的 applyDuckPicks：把每个 action 的第 k 个换成 duck，未替换的副本留在前面。</summary>
        static List<Dictionary<string, object>> ApplyDuckPicks(List<object> spawns,
            List<(string action, int k, string enemyKey)> picks, object ownerPlayerId)
        {
            var outp = new List<Dictionary<string, object>>();
            if (spawns == null || picks.Count == 0) return outp;
            var byAction = new Dictionary<string, Dictionary<int, string>>(StringComparer.Ordinal);
            foreach (var pk in picks)
            {
                if (!byAction.TryGetValue(pk.action, out var m)) { m = new Dictionary<int, string>(); byAction[pk.action] = m; }
                m[pk.k] = pk.enemyKey;
            }
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            var next = new List<object>();
            var add = new List<object>();
            int pos = -1;
            foreach (var item in spawns)
            {
                if (DuckNotOwn(item)) { if (item != null) next.Add(item); continue; }
                var s = (Dictionary<string, object>)item;
                pos++;
                string action = UnitAction(s, pos);
                int cnt = (int)Math.Max(1, IntOf(G(s, "count"), 1));
                int k0 = seen.TryGetValue(action, out var prev) ? prev : 0;
                seen[action] = k0 + cnt;
                if (!byAction.TryGetValue(action, out var ks) || !Enumerable.Range(k0, cnt).Any(k => ks.ContainsKey(k)))
                {
                    next.Add(s);
                    continue;
                }
                Dictionary<string, object> One(int j)
                {
                    var d = DupSpec(s);
                    d["count"] = 1.0;
                    d["interval"] = 0.0;
                    d["time"] = Num(G(s, "time"), 0) + j * Num(G(s, "interval"), 0);
                    return d;
                }
                for (int j = 0; j < cnt; j++)
                {
                    if (!ks.TryGetValue(k0 + j, out var key)) { next.Add(One(j)); continue; }
                    var d = One(j);
                    d["enemyKey"] = key;
                    d["tag"] = "duck";
                    d["bounty"] = KitShared.M("coins", DUCK_COINS, "ownerPlayerId", ownerPlayerId);
                    if (d.TryGetValue("mods", out var dmv) && dmv is Dictionary<string, object> dm) dm.Remove("slot");
                    add.Add(d);
                    outp.Add(d);
                }
            }
            spawns.Clear();
            spawns.AddRange(next);
            spawns.AddRange(add);
            return outp;
        }

        /// <summary>就地改写 spawns，返回被替换的 spawn 规格。</summary>
        public static List<Dictionary<string, object>> DuckReplace(IBandMetaCtx ctx, List<object> spawns,
            Dictionary<string, object> p, object ownerPlayerId, List<object> routes = null, string side = null,
            double? mid = null, List<object> baseSpawns = null, bool leader = false, Rng rng = null, Rng typeRng = null)
        {
            rng ??= ctx.rng;
            typeRng ??= rng;
            var baseline = baseSpawns ?? spawns.Where(s => !DuckNotOwn(s)).ToList();
            var picks = DuckPicks(ctx, rng, baseline, p, routes, side, leader, typeRng);
            return ApplyDuckPicks(spawns, picks, ownerPlayerId);
        }

        static Dictionary<string, object> DupSpec(Dictionary<string, object> s)
        {
            var d = new Dictionary<string, object>(s, StringComparer.Ordinal);
            // JS: `mods: s.mods ? { ...s.mods } : undefined` —— 没有 mods 时整个键消失
            if (s.TryGetValue("mods", out var m) && m is Dictionary<string, object> md)
                d["mods"] = new Dictionary<string, object>(md, StringComparer.Ordinal);
            else
                d.Remove("mods");
            return d;
        }

        static readonly Dictionary<string, object> DUCK_GLOBAL = KitShared.M(
            "onBattleStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
            {
                if (ev == null || !DUCK_KINDS.Contains(G(ev, "kind") as string) || !(G(ev, "spawns") is List<object> spawns)) return;
                IBandMetaCtx holder = null;
                foreach (var t in new[] { ctx }.Concat(ctx.Teammates()))
                {
                    string bandId = t.BandId();
                    string eff = t.gd.bandEffectId(bandId) ?? bandId;
                    if (eff == DUCK_BAND) { holder = t; break; }
                }
                if (holder == null) return;
                var p = DuckParams(holder, holder.BandId());
                if (p == null || ctx.round < IntOf(G(p, "round"), 1)) return;
                // 0.4：从这波自己的单位（waveSpawns，不含各玩家不同的悬赏）里抽；首领 / 隐秘核心按 leader 门槛。
                DuckReplace(ctx, spawns, p, ctx.playerId,
                    G(ev, "routes") as List<object>, G(ev, "side") as string, null,
                    G(ev, "waveSpawns") as List<object>, (G(ev, "kind") as string) != "normal");
            }));

        // =============================================================================================================
        // 组装 / 注册

        /// <summary>一条 band 的 hooks（没有准备期效果时 null）。</summary>
        public static Dictionary<string, object> BandMetaHandler(string bandId, Dictionary<string, object> bandRec)
        {
            var groups = new List<KeyValuePair<string, List<Dictionary<string, object>>>>();
            foreach (var b in ContentSupport.BuffsOf(bandRec))
            {
                string key = KitShared.Get(b, "key") as string;
                if (key == null || !K.ContainsKey(key)) continue;
                var p = KitShared.Get(b, "p") as Dictionary<string, object>;
                int at = groups.FindIndex(kv => kv.Key == key);
                if (at < 0) groups.Add(new KeyValuePair<string, List<Dictionary<string, object>>>(key, new List<Dictionary<string, object>>()));
                groups[at < 0 ? groups.Count - 1 : at].Value.Add(p);
            }
            if (groups.Count == 0) return null;
            var merged = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var g in groups)
            {
                var hooks = K[g.Key](g.Value, bandId);
                foreach (var kv in hooks)
                {
                    if (!(kv.Value is Delegate)) continue;
                    if (merged.TryGetValue(kv.Key, out var prev) && prev is Action<IBandMetaCtx, Dictionary<string, object>> pf
                        && kv.Value is Action<IBandMetaCtx, Dictionary<string, object>> nf)
                        merged[kv.Key] = (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) => { pf(ctx, ev); nf(ctx, ev); });
                    else merged[kv.Key] = kv.Value;
                }
            }
            return merged.Count > 0 ? merged : null;
        }

        public static void RegisterMeta(MetaRegistry registry, Dictionary<string, object> bands)
        {
            foreach (var id in bands.Keys)
            {
                var h = BandMetaHandler(id, bands[id] as Dictionary<string, object>);
                if (h != null) registry.Band(id, h);
            }
            registry.Global("bands_ducklord", new Dictionary<string, object>(DUCK_GLOBAL, StringComparer.Ordinal));
            // 规程：外勤医疗等策略的地图角色（`trap_*#…` 别名）在休整期开始时按黑板开关装置。
            registry.Global("bands_devices", KitShared.M(
                "onRoundStart", (Action<IBandMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    var holders = new List<IBandMetaCtx> { ctx };
                    holders.AddRange(ctx.Teammates());
                    foreach (var holder in holders)
                    {
                        foreach (var bf in ContentSupport.BuffsOf(ctx.gd.band(holder.BandId())))
                        {
                            if (Convert.ToString(G(bf, "key")) != "auto_chess_change_map") continue;
                            var p = O(bf, "p");
                            if (p == null) continue;
                            foreach (var kv in p)
                                if (kv.Key.StartsWith("trap_", StringComparison.Ordinal) && kv.Key.Contains("#"))
                                    ctx.SetDeviceActive(kv.Key, Json.Truthy(kv.Value));
                        }
                    }
                })));
        }

        // =============================================================================================================
        // 适配：band ctx → support meta ctx / garrison meta ctx

        static ISupportMetaCtx BandSupport(IBandMetaCtx ctx) => new BandSupportAdapter(ctx);

        sealed class BandSupportAdapter : ISupportMetaCtx
        {
            readonly IBandMetaCtx c;
            public BandSupportAdapter(IBandMetaCtx c) { this.c = c; }
            public double round => c.round;
            public List<object> Hand() => new List<object>();
            public Dictionary<string, object> RoundStats() => c.RoundStats();
            public List<Dictionary<string, object>> Teammates() => new List<Dictionary<string, object>>();
            public string BandId() => c.BandId();
            public double ShopLevel() => c.ShopLevel();
            public double Funds() => c.Funds();
            public bool TeamMedicGranted() => false;
            public List<Dictionary<string, object>> Board() => c.Board();
            public Dictionary<string, object> Piece(double uid) => c.Piece(uid);
            public Dictionary<string, object> ChessRecord(string id) => c.ChessRecord(id);
            public List<string> PieceBonds(double uid, Dictionary<string, object> piece) => c.PieceBonds(uid);
            public IContentGameData Gd => new GameDataAdapter(c.gd);

            sealed class GameDataAdapter : IContentGameData
            {
                readonly IBandMetaGameData d;
                public GameDataAdapter(IBandMetaGameData d) { this.d = d; }
                public Dictionary<string, object> Bond(string id) => d.bond(id);
                public Dictionary<string, object> Item(string id) => d.item(id);
                public object TierOf(string id) => d.tierOf(id);
            }
        }

        /// <summary>只给 triggerGainEffects 用的 garrison ctx 适配（其余成员不会被这条路径读到）。</summary>
        static IGarrisonMetaCtx BandGarrisonAdapter(IBandMetaCtx ctx) => new BandGarrisonAdapterImpl(ctx);

        sealed class BandGarrisonAdapterImpl : IGarrisonMetaCtx
        {
            readonly IBandMetaCtx c;
            public BandGarrisonAdapterImpl(IBandMetaCtx c) { this.c = c; }
            public Dictionary<string, object> data => KitShared.M();
            public IGarrisonMetaGameData gd => new GdAdapter(c.gd);
            public Rng rng => c.rng;
            public GarrisonSource source => new GarrisonSource();
            public double round => c.round;
            public double ShopLevel() => c.ShopLevel();
            public List<object> Hand() => new List<object>();
            public List<Dictionary<string, object>> Board() => c.Board();
            public Dictionary<string, object> Piece(double uid) => c.Piece(uid);
            public Dictionary<string, object> LivePiece(double uid) => c.Piece(uid);
            public Dictionary<string, object> PieceMeta(double uid) => null;
            public Dictionary<string, object> ChessRecord(string id) => c.ChessRecord(id);
            public List<string> PieceBonds(double uid) => c.PieceBonds(uid);
            public bool BondActive(string id) => false;
            public double Layers(string id) => 0;
            public double BondCount(string id) => 0;
            public double AddLayers(string bond, double n, bool requireActive) => 0;
            public Dictionary<string, object> RoundStats() => c.RoundStats();
            public void AddPendingFunds(double n) { }
            void IGarrisonMetaCtx.ModifyPrice(double delta) { }
            public double GrantFreeRefresh(double n) => n;
            public void GrantItem(string id, bool? requirePool = null) { }
            public object GrantChess(string id, bool golden = false) => null;
            public void OfferChess(List<string> list, double? tier) { }
            public double IncPieceCounter(double uid, string key) => 0;
            public string RollChess(string bond, double maxTier) => null;
            public Dictionary<string, object> RollPool(string poolId) => null;
            public string RollItem(double maxTier) => null;
            public int TriggerGarrisons(double uid, string eventType, double? asUid) => c.TriggerGarrisons(uid, eventType, asUid);
            public double SellPrice(double uid) => 0;
            public double Counter(string key) => 0;
            public double IncCounter(string key, double n = 1) => 0;
            public double GrantBondRefresh(string bond, double count) => 0;
            public double TempLayers(string bondId) => 0;
            public double ConvertTempLayers(string bondId, double n) => 0;
            public bool UnequipDirect(double itemUid) => false;

            sealed class GdAdapter : IGarrisonMetaGameData
            {
                readonly IBandMetaGameData d;
                public GdAdapter(IBandMetaGameData d) { this.d = d; }
                public Dictionary<string, object> garrison(string id) => null;
                public Dictionary<string, object> item(string id) => d.item(id);
                public Dictionary<string, object> bond(string id) => d.bond(id);
                public List<object> bondIds => null;
                public Func<Dictionary<string, object>> rewardOffer => null;
                public string BaseIdOf(string id) => System.Text.RegularExpressions.Regex.Replace(id ?? "", "_[ab]$", "");
                public double SellPrice(string id) => 1;
            }
        }
    }
}
