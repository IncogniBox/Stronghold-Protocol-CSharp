// Stronghold.Sim / Match/MatchBotTrade.cs
//
// 逐行移植自上游 0.4 `server/match/bot.js` 的交易 / 层数刷新（§35.63、§37.35、§37.60）：
//   * `acquireLayers` / `gainCountLayers` / `refreshLayers`——获得时 / 每回合 / 每次刷新给盟约加多少层；
//   * `tradeOnce`——买一个「层数/资金」划算的干员，随后若阵容不要就卖掉；
//   * `layerRefresh`——只为层数刷新；
//   * `coreGap`——focus 核心盟约离顶层还差多少。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        const double TRADE_MIN = 3;
        const double SOLO_TRADE_MIN = 4;
        const double TRADE_FROM = 4;

        static double TradeMin(IMatchBotBondHost m) => m.IsSolo ? SOLO_TRADE_MIN : TRADE_MIN;

        /// <summary>`acquireLayers(m, ps, c)`：获得这枚干员时每条盟约加多少层。</summary>
        public static Dictionary<string, double> AcquireLayers(IMatchGameData gd, MatchPlayerState ps, Dictionary<string, object> c)
        {
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            void Add(string b, double n)
            {
                if (b == null || !(n > 0)) return;
                outp[b] = (outp.TryGetValue(b, out var v) ? v : 0) + n;
            }
            foreach (var raw in Get(c, "garrisonIds") as List<object> ?? new List<object>())
            {
                var g = gd.Garrison(raw as string);
                if (g == null || !Equals(Get(g, "eventType"), "SERVER_GAIN")) continue;
                var bb = Get(g, "bb") as Dictionary<string, object>;
                var bs = Get(g, "bbStr") as Dictionary<string, object>;
                string key = Get(g, "effectKey") as string;
                if (key == "SERVER_ADD_BOND_CHESS_ALL")
                {
                    foreach (var b in Get(c, "bonds") as List<object> ?? new List<object>())
                        Add(b as string, Num(Get(bb, "count")));
                }
                else if (key == "SERVER_ADD_BOND_METHOD" && Equals(Get(bs, "add_method"), "shoplv"))
                {
                    double multi = Num(Get(bb, "multi"));
                    if (multi == 0) multi = 1;
                    foreach (var b in SplitBonds(Get(bs, "bond") as string)) Add(b, Num(Get(ps.shop, "level")) * multi);
                }
                else if (key == "SERVER_ADD_BOND")
                {
                    foreach (var b in SplitBonds(Get(bs, "bond") as string)) Add(b, Num(Get(bb, "count")));
                }
                else if (key == "SERVER_ADD_MULTIPLE_BOND")
                {
                    var counts = SplitBonds(Get(bs, "count") as string).Select(x => KitShared.Num(x)).ToList();
                    var bonds = SplitBonds(Get(bs, "bond") as string);
                    for (int i = 0; i < bonds.Count; i++) Add(bonds[i], i < counts.Count ? counts[i] : 0);
                }
                else if (key == "SERVER_ADD_BOND_ACTIVATED_MOST_LAYER")
                {
                    string most = ps.bonds.Where(kv => Truthy(Get(kv.Value, "active")))
                        .Select(kv => kv.Key)
                        .OrderByDescending(id => ps.layers.TryGetValue(id, out var lv) ? lv : 0)
                        .FirstOrDefault();
                    Add(most, Num(Get(bb, "count")));
                }
            }
            return outp;
        }

        /// <summary>`gainCountLayers(m, ps)`：已上场的小满 / 夕让每获得一名干员加多少层（只算已激活盟约）。</summary>
        public static double GainCountLayers(IMatchGameData gd, MatchPlayerState ps)
        {
            double n = 0;
            foreach (var p in ps.board.Values)
            {
                if (!Equals(Get(p, "kind"), "chess")) continue;
                foreach (var raw in Get(gd.Chess(Get(p, "id") as string), "garrisonIds") as List<object> ?? new List<object>())
                {
                    var g = gd.Garrison(raw as string);
                    var bb = Get(g, "bb") as Dictionary<string, object>;
                    var bs = Get(g, "bbStr") as Dictionary<string, object>;
                    if (!Equals(Get(g, "eventType"), "SERVER_PREP_FIN")
                        || !Equals(Get(g, "effectKey"), "SERVER_ADD_BOND_METHOD")
                        || !Equals(Get(bs, "add_method"), "round_gain_char")) continue;
                    foreach (var b in SplitBonds(Get(bs, "bond") as string))
                        if (Truthy(Get(Get(ps.bonds, b), "active")))
                        {
                            double m = Num(Get(bb, "multi"));
                            n += m == 0 ? 1 : m;
                        }
                }
            }
            return n;
        }

        /// <summary>`refreshLayers(m, ps)`：下一次手动刷新会给已激活盟约加多少层。</summary>
        public static double RefreshLayers(IMatchGameData gd, MatchPlayerState ps)
        {
            double done = Num(Get(ps.roundStats, "refreshes"));
            double n = 0;
            void Scan(Dictionary<string, object> p, bool onBoard)
            {
                if (p == null || !Equals(Get(p, "kind"), "chess")) return;
                foreach (var raw in Get(gd.Chess(Get(p, "id") as string), "garrisonIds") as List<object> ?? new List<object>())
                {
                    var g = gd.Garrison(raw as string);
                    if (g == null) continue;
                    var bb = Get(g, "bb") as Dictionary<string, object>;
                    var bs = Get(g, "bbStr") as Dictionary<string, object>;
                    int k = SplitBonds(Get(bs, "bond") as string).Count(b => Truthy(Get(Get(ps.bonds, b), "active")));
                    if (k == 0) continue;
                    if (onBoard && Equals(Get(g, "eventType"), "SERVER_PREP_FIN")
                        && Equals(Get(g, "effectKey"), "SERVER_ADD_REFRESH_CNT_MULTIPLIER_BOND_LAYER"))
                    {
                        double mul = Num(Get(bb, "multiplier"));
                        double max = Num(Get(bb, "max_layer"));
                        if (max == 0) max = double.PositiveInfinity;
                        if (mul * (done + 1) <= max) n += mul * k;
                    }
                    else if (done == 0 && Equals(Get(g, "eventType"), "SERVER_REFRESH_SHOP")
                        && Equals(Get(g, "effectKey"), "SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT"))
                        n += Num(Get(bb, "layer")) * k;
                }
            }
            foreach (var p in ps.board.Values) Scan(p, true);
            foreach (var p in ps.hand) Scan(p, false);
            return n;
        }

        /// <summary>`layerRefresh(m, ps)`：层数收益够本（TRADE_MIN / 资金）就只为它刷新。</summary>
        public static bool LayerRefresh(IMatchBotBuyLoopHost m, MatchPlayerState ps)
        {
            var gd = ps.gd ?? m.Gd;
            double cost = Num(Get(ps.shop, "freeRefreshes")) > 0 ? 0 : gd.RefreshPrice;
            if (ps.funds < cost + 2 || Truthy(Get(ps.shop, "frozen"))
                || RefreshLayers(gd, ps) < TradeMin(m) * Math.Max(1, cost)) return false;
            var ctx = BuyContext(m, ps);
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            bool showsGood = slots.Any(raw =>
            {
                var s = raw as Dictionary<string, object>;
                if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) return false;
                string id = Get(s, "id") as string;
                if (ps.PriceOf(s) > ps.funds) return false;
                return ps.CompletesChessMerge(id)
                    || (ctx.focus != null && !ctx.owned.bases.Contains(gd.BaseIdOf(id))
                        && (Get(gd.Chess(id), "bonds") as List<object> ?? new List<object>()).Contains(ctx.focus));
            });
            if (showsGood) return false;
            return TryDo(() => ps.Refresh());
        }

        /// <summary>`tradeOnce(m, ps, ctxOf)`：买一名只为了「层数 / 资金」划算的干员；阵容不要就立刻卖掉。</summary>
        public static bool TradeOnce(IMatchBotBuyLoopHost m, MatchPlayerState ps, Func<BotBuyContext> ctxOf)
        {
            if (m.Round < TRADE_FROM || MatchBandCommands.KeepsFunds(ps)
                || MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList()) < 0) return false;
            var gd = ps.gd ?? m.Gd;
            double engine = GainCountLayers(gd, ps);
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            bool anyAffordable = slots.Any(raw =>
            {
                var s = raw as Dictionary<string, object>;
                if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) return false;
                if (ps.PriceOf(s) > ps.funds) return false;
                string id = Get(s, "id") as string;
                return engine > 0 || AcquireLayers(gd, ps, gd.Chess(id) ?? new Dictionary<string, object>()).Count > 0;
            });
            if (!anyAffordable) return false;
            var ctx = ctxOf();
            var active = new HashSet<string>(ps.bonds.Where(kv => Truthy(Get(kv.Value, "active"))).Select(kv => kv.Key),
                StringComparer.Ordinal);
            if (ctx.focus != null) active.Add(ctx.focus);
            int best = -1;
            double bestV = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                var sl = slots[i] as Dictionary<string, object>;
                if (sl == null || Truthy(Get(sl, "sold")) || !Equals(Get(sl, "kind"), "chess")) continue;
                double price = ps.PriceOf(sl);
                var c = price <= ps.funds ? gd.Chess(Get(sl, "id") as string) : null;
                if (c == null) continue;
                double layers = engine;
                foreach (var kv in AcquireLayers(gd, ps, c))
                    if (active.Contains(kv.Key)) layers += kv.Value;
                double v = layers / Math.Max(1, price - 1);
                if (layers > 0 && v > bestV) { bestV = v; best = i; }
            }
            if (best < 0 || bestV < TradeMin(m)) return false;
            var before = new HashSet<double>(ps.AllChess().Select(p => Num(Get(p, "uid"))));
            string boughtId = Get(slots[best] as Dictionary<string, object>, "id") as string;
            bool keep = (ctx.copies.TryGetValue(gd.BaseIdOf(boughtId), out var cp) ? cp : 0) >= 1
                || ps.AllChess().Count < ps.DeployCap;
            if (!BuySlot(m, ps, best)) return false;
            var fresh = keep ? null : ps.AllChess().FirstOrDefault(p => !before.Contains(Num(Get(p, "uid"))));
            // 阵容要的干员留下（买循环本来也会买它）
            if (fresh != null && !gd.IsGolden(Get(fresh, "id") as string) && !PagerKeeps(m, ps, fresh)
                && !AiEconomy.PlanProtected(gd, m.Round, ps, fresh)
                && !ChooseLineup(m, ps, BuyContext(m, ps)).set.Contains(fresh))
                TryDo(() => ps.Sell(Num(Get(fresh, "uid"))));
            return true;
        }

        /// <summary>`coreGap(m, focus, owned, ps)`：focus 核心盟约离顶层还差多少（不到起点或已到顶为 null）。</summary>
        public static (int k, double top)? CoreGap(IMatchBotBondHost m, string focus, BotOwned owned, MatchPlayerState ps = null)
        {
            var bond = focus != null ? m.Gd.Bond(focus) : null;
            var th = Truthy(Get(bond, "isCore")) ? Get(bond, "thresholds") as List<object> : null;
            if (th == null || th.Count == 0) return null;
            int k = owned.counts.TryGetValue(focus ?? "", out var n) ? n : 0;
            int from = ps != null && focus == BandMain(m, ps) ? 0 : 2;
            double top = Num(th[th.Count - 1]);
            (int k, double top)? result = k >= from && k < top ? (k, top) : null;
            return result;
        }
    }
}
