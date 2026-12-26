// Stronghold.Sim.Parity / GarrisonsMetaParity.cs
//
// content/garrisons/meta.js 的对拍：SERVER_* 特质 handler 表（加层 / 价格 / 装备 / 池 / 悬赏 / 再触发）与
// runGarrisonsOf / triggerGainEffects。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static readonly Dictionary<string, object> GItems = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, object> GBonds = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, object> GRecs = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, object> GGarr = new Dictionary<string, object>(StringComparer.Ordinal);

    static void EnsureGarrisonMetaWorld()
    {
        if (GRecs.Count > 0) return;
        foreach (var id in new[] { "it1", "it2", "it3" }) GItems[id] = KitShared.M();
        foreach (var id in new[] { "yanShip", "visiShip", "deputShip", "maniShip" }) GBonds[id] = KitShared.M();
        GRecs["chess_a"] = KitShared.M("bonds", KitShared.L("yanShip"),
            "trait", KitShared.M("grantsBonds", KitShared.L("deputShip")),
            "garrisonIds", KitShared.L("g_multi"), "tier", 3.0, "charId", "char_128_plosis");
        GRecs["chess_b"] = KitShared.M("bonds", KitShared.L("visiShip"),
            "garrisonIds", KitShared.L("g_gain", "g_prepfin_same"), "tier", 4.0, "charId", "char_474_glady");
        GRecs["chess_c"] = KitShared.M("bonds", KitShared.L("deputShip"),
            "garrisonIds", KitShared.L("g_prepfin_other"), "tier", 2.0);
        GRecs["chess_d"] = KitShared.M("bonds", KitShared.L("deputShip"),
            "garrisonIds", KitShared.L("g_prepstart"), "tier", 5.0);
        GGarr["g_multi"] = KitShared.M("effectType", "SERVER_ADD_MULTIPLE_BOND", "eventType", "SERVER_GAIN",
            "desc", "已激活", "bbStr", KitShared.M("bond", "visiShip,deputShip"));
        GGarr["g_gain"] = KitShared.M("effectType", "SERVER_ADD_BOND", "eventType", "SERVER_GAIN", "desc", "x");
        GGarr["g_prepfin_same"] = KitShared.M("eventType", "SERVER_PREP_FIN", "effectKey", "SERVER_FRONT_SAME_EFFECT_PREP_FIN");
        GGarr["g_prepfin_other"] = KitShared.M("eventType", "SERVER_PREP_FIN", "effectKey", "OTHER");
        GGarr["g_prepstart"] = KitShared.M("eventType", "SERVER_PREP_START", "effectKey", "SERVER_FRONT_SAME_EFFECT_PREP_START");
    }

    sealed class FakeGarrisonGameData : IGarrisonMetaGameData
    {
        public List<object> bondIdsField;
        public Func<Dictionary<string, object>> rewardOfferFn = () => KitShared.M("count", 2.0);
        public Dictionary<string, object> garrison(string id) => id != null && GGarr.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> item(string id) => id != null && GItems.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> bond(string id) => id != null && GBonds.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public List<object> bondIds => bondIdsField;
        public Func<Dictionary<string, object>> rewardOffer => rewardOfferFn;
        public string BaseIdOf(string id) => id == null ? null : System.Text.RegularExpressions.Regex.Replace(id, "_[ab]$", "");
        public double SellPrice(string id) => 1;
    }

    sealed class FakeGarrisonCtx : IGarrisonMetaCtx
    {
        public Dictionary<string, object> data { get; set; } = KitShared.M(
            "bonds", KitShared.M("yanShip", KitShared.M(), "visiShip", KitShared.M(), "deputShip", KitShared.M(), "maniShip", KitShared.M()),
            "choices", KitShared.M("pools", new Dictionary<string, object>(), "cards", KitShared.M()));
        public FakeGarrisonGameData gd = new FakeGarrisonGameData();
        IGarrisonMetaGameData IGarrisonMetaCtx.gd => gd;
        public Rng rng { get; } = Rng.Create(1);
        public GarrisonSource source { get; set; } = new GarrisonSource();
        public double round => 4.0;

        public List<object> layers = new List<object>();
        public List<object> pending = new List<object>();
        public List<object> prices = new List<object>();
        public double free;
        public List<object> items = new List<object>();
        public List<object> chess = new List<object>();
        public List<object> offers = new List<object>();
        public List<object> triggers = new List<object>();
        public Dictionary<string, double> counters = new Dictionary<string, double>(StringComparer.Ordinal);

        public List<Dictionary<string, object>> board = new List<Dictionary<string, object>>();
        public List<object> hand = new List<object>();
        public Dictionary<double, Dictionary<string, object>> pieces = new Dictionary<double, Dictionary<string, object>>();
        public Dictionary<string, bool> active = new Dictionary<string, bool>(StringComparer.Ordinal);
        public Dictionary<string, double> layersOf = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, double> counts = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, object> stats = KitShared.M("gainedChess", 0.0, "spent", 0.0, "refreshes", 0.0);
        public bool pieceBondsEnabled;
        public Dictionary<double, List<string>> pieceBonds = new Dictionary<double, List<string>>();
        public Func<string, string> rollChessFn;
        public Func<string, Dictionary<string, object>> rollPoolFn;
        public Func<double, string> rollItemFn;

        public double ShopLevel() => 6.0;
        public List<object> Hand() => hand;
        public List<Dictionary<string, object>> Board() => board;
        public Dictionary<string, object> Piece(double uid) => pieces.TryGetValue(uid, out var p) ? p : null;
        public Dictionary<string, object> ChessRecord(string id)
            => id != null && GRecs.TryGetValue(id, out var r) ? r as Dictionary<string, object> : null;
        public List<string> PieceBonds(double uid)
            => pieceBondsEnabled ? (pieceBonds.TryGetValue(uid, out var l) ? l : new List<string>()) : null;
        public bool BondActive(string id) => active.TryGetValue(id, out var v) && v;
        public double Layers(string id) => layersOf.TryGetValue(id, out var v) ? v : 0;
        public double BondCount(string id) => counts.TryGetValue(id, out var v) ? v : 0;
        public double AddLayers(string bond, double n, bool requireActive)
        {
            layers.Add(KitShared.L(bond, n, requireActive));
            return n;
        }
        public Dictionary<string, object> RoundStats() => stats;
        public void AddPendingFunds(double n) => pending.Add(n);
        public void ModifyPrice(double delta) => prices.Add(delta);
        public double GrantFreeRefresh(double n) { free += n; return free; }
        public void GrantItem(string id, bool? requirePool = null) => items.Add(KitShared.L(id, requirePool));
        public object GrantChess(string id, bool golden = false) { chess.Add(KitShared.L(id, golden)); return id; }
        public void OfferChess(List<string> list, double? tier)
            => offers.Add(KitShared.L(list == null ? null : list.Cast<object>().ToList(), tier));
        public double IncPieceCounter(double uid, string key)
        {
            counters[key] = (counters.TryGetValue(key, out var v) ? v : 0) + 1;
            return counters[key];
        }
        public string RollChess(string bond, double maxTier) => rollChessFn?.Invoke(bond);
        public Dictionary<string, object> RollPool(string poolId) => rollPoolFn?.Invoke(poolId);
        public string RollItem(double maxTier) => rollItemFn?.Invoke(maxTier);
        public int TriggerGarrisons(double uid, string eventType, double? asUid)
        {
            triggers.Add(KitShared.L(uid, eventType, asUid));
            return 1;
        }
        public Dictionary<string, object> LivePiece(double uid) => Piece(uid);
        public Dictionary<string, object> PieceMeta(double uid)
        {
            var p = Piece(uid);
            if (p == null) return null;
            if (!(KitShared.Get(p, "meta") is Dictionary<string, object> meta))
            {
                meta = new Dictionary<string, object>(StringComparer.Ordinal);
                p["meta"] = meta;
            }
            return meta;
        }
        public double SellPrice(double uid) => 1;
        public double Counter(string key) => counters.TryGetValue(key, out var v) ? v : 0;
        public double IncCounter(string key, double n = 1)
        {
            counters[key] = (counters.TryGetValue(key, out var v) ? v : 0) + n;
            return counters[key];
        }
        public double GrantBondRefresh(string bond, double count) { layers.Add(KitShared.L("refresh", bond, count)); return count; }
        public double TempLayers(string bondId) => 0;
        public double ConvertTempLayers(string bondId, double n) => 0;
        public bool UnequipDirect(double itemUid) => true;
    }

    static FakeGarrisonCtx NewGarrisonCtx()
    {
        EnsureGarrisonMetaWorld();
        return new FakeGarrisonCtx();
    }

    static Dictionary<string, object> GBoard(double uid, string id, double row, double col, double? tier = null)
    {
        var p = KitShared.M("area", "board", "kind", "chess", "uid", uid, "id", id, "row", row, "col", col);
        if (tier.HasValue) p["tier"] = tier.Value;
        return p;
    }

    static void RunGarrisonHandler(string key, string hook, IGarrisonMetaCtx ctx, Dictionary<string, object> ev = null)
        => ((Action<IGarrisonMetaCtx, Dictionary<string, object>>)ContentGarrisonsMeta.HANDLERS[key][hook])(ctx, ev);

    static List<object> CountersSnap(FakeGarrisonCtx ctx)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in ctx.counters) d[kv.Key] = kv.Value;
        return new List<object> { d };
    }

    static void CompareGarrisonsMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "gm.util":
                {
                    var ctxA = NewGarrisonCtx();
                    ctxA.active["yanShip"] = true; ctxA.active["visiShip"] = true;
                    ctxA.layersOf["yanShip"] = 2; ctxA.layersOf["visiShip"] = 3;
                    var ctxB = NewGarrisonCtx();
                    got = KitShared.M(
                        "requireActive", KitShared.L(
                            ContentGarrisonsMeta.RequireActiveOf(KitShared.M("desc", "（无需激活盟约）")),
                            ContentGarrisonsMeta.RequireActiveOf(KitShared.M("desc", "使已激活的盟约层数+1")),
                            ContentGarrisonsMeta.RequireActiveOf(KitShared.M("desc", "当前激活且…")),
                            ContentGarrisonsMeta.RequireActiveOf(KitShared.M("desc", "普通"))),
                        "top", KitShared.L(
                            ContentGarrisonsMeta.TopActiveBondMeta(ctxA),
                            ContentGarrisonsMeta.TopActiveBondMeta(ctxB)));
                    break;
                }
                case "gm.addbond":
                {
                    var ctx = NewGarrisonCtx();
                    ctx.pieces[1] = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    ctx.source = new GarrisonSource
                    {
                        piece = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a"),
                        garrison = KitShared.M("eventType", "SERVER_GAIN", "effectType", "SERVER_ADD_BOND", "desc", "已激活"),
                        bb = KitShared.M("count", 2.0),
                        bbStr = KitShared.M("bond", "yanShip,visiShip,deputShip"),
                    };
                    RunGarrisonHandler("SERVER_ADD_BOND", "run", ctx);
                    var ctx2 = NewGarrisonCtx();
                    ctx2.pieces[1] = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    ctx2.source = new GarrisonSource
                    {
                        piece = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a"),
                        garrison = KitShared.M("eventType", "SERVER_GAIN", "effectType", "SERVER_ADD_BOND_CHESS_ALL", "desc", "普通"),
                        bb = KitShared.M("count", 1.0),
                        bbStr = KitShared.M(),
                    };
                    RunGarrisonHandler("SERVER_ADD_BOND_CHESS_ALL", "run", ctx2);
                    got = KitShared.M("add", ctx.layers, "all", ctx2.layers);
                    break;
                }
                case "gm.method":
                {
                    var board = new List<Dictionary<string, object>>
                    {
                        GBoard(1, "chess_a", 5, 1, 3), GBoard(2, "chess_b", 5, 2, 4),
                        GBoard(3, "chess_a", 5, 3, 3), GBoard(4, "chess_b", 6, 3, 4),
                    };
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    List<object> Mk(string method, double multi, List<object> hand, Dictionary<string, object> stats = null)
                    {
                        var ctx = NewGarrisonCtx();
                        ctx.board = board;
                        ctx.pieces[1] = board[0];
                        ctx.hand = hand ?? new List<object>();
                        ctx.stats = stats ?? KitShared.M("gainedChess", 0.0, "spent", 0.0, "refreshes", 0.0);
                        ctx.source = new GarrisonSource
                        {
                            piece = me, garrison = KitShared.M("desc", "已激活"),
                            bb = KitShared.M("multi", multi),
                            bbStr = KitShared.M("bond", "yanShip", "add_method", method),
                        };
                        RunGarrisonHandler("SERVER_ADD_BOND_METHOD", "run", ctx);
                        return ctx.layers;
                    }
                    got = KitShared.M(
                        "shoplv", Mk("shoplv", 2, null),
                        "roundGainChar", Mk("round_gain_char", 3, null, KitShared.M("gainedChess", 2.9, "spent", 0.0, "refreshes", 0.0)),
                        "handCount", Mk("hand_count", 1, KitShared.L(KitShared.M("kind", "chess"), KitShared.M("kind", "item"), KitShared.M("kind", "chess"))),
                        "sameRow", Mk("same_row", 1, null),
                        "sameBondDiffLv", Mk("same_bond_diff_lv", 1, null));
                    break;
                }
                case "gm.multiple":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    List<object> Mk(string key, Dictionary<string, object> bb, Dictionary<string, object> bbStr,
                        List<Dictionary<string, object>> board = null, List<object> hand = null, bool withBonds = false,
                        Dictionary<double, List<string>> pieceBonds = null)
                    {
                        var ctx = NewGarrisonCtx();
                        ctx.board = board ?? new List<Dictionary<string, object>>();
                        ctx.hand = hand ?? new List<object>();
                        ctx.pieces[1] = me;
                        ctx.active["yanShip"] = true; ctx.active["visiShip"] = true;
                        ctx.layersOf["yanShip"] = 2; ctx.layersOf["visiShip"] = 3;
                        ctx.source = new GarrisonSource { piece = me, garrison = KitShared.M(), bb = bb, bbStr = bbStr };
                        if (withBonds) { ctx.pieceBondsEnabled = true; ctx.pieceBonds = pieceBonds; }
                        RunGarrisonHandler(key, "run", ctx);
                        return ctx.layers;
                    }
                    got = KitShared.M(
                        "multiple", Mk("SERVER_ADD_MULTIPLE_BOND", KitShared.M(),
                            KitShared.M("bond", "yanShip,visiShip,deputShip", "count", "1,2")),
                        "mostLayer", Mk("SERVER_ADD_BOND_ACTIVATED_MOST_LAYER", KitShared.M("count", 2.0), KitShared.M()),
                        "actDiffLv", Mk("SERVER_ADD_ACT_BOND_DIFF_LV_MOST_LAYER", KitShared.M("multi", 2.0), KitShared.M()),
                        "inHand", Mk("SERVER_ADD_BOND_IN_HAND", KitShared.M("count", 1.0), KitShared.M(),
                            new List<Dictionary<string, object>> { GBoard(5, "chess_a", 1, 1), GBoard(6, "chess_b", 1, 2) },
                            KitShared.L(KitShared.M("kind", "chess", "id", "chess_a"),
                                KitShared.M("kind", "chess", "id", "chess_b"), KitShared.M("kind", "item")),
                            true,
                            new Dictionary<double, List<string>> { [5] = new List<string> { "yanShip", "visiShip" } }));
                    break;
                }
                case "gm.position":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    List<object> Run(string dir)
                    {
                        var board = new List<Dictionary<string, object>> { GBoard(1, "chess_a", 10, 5), GBoard(2, "chess_b", 10, 6) };
                        var ctx = NewGarrisonCtx();
                        ctx.board = board;
                        ctx.pieces[1] = board[0];
                        ctx.pieces[2] = board[1];
                        ctx.active["yanShip"] = true; ctx.active["visiShip"] = true;
                        ctx.source = new GarrisonSource
                        {
                            piece = me, garrison = KitShared.M("desc", "已激活"),
                            bb = KitShared.M("count", 2.0), bbStr = KitShared.M("dir", dir),
                        };
                        RunGarrisonHandler("SERVER_ADD_BOND_POSITION", "run", ctx);
                        return ctx.layers;
                    }
                    got = KitShared.M("front", Run("front"), "behind", Run("behind"));
                    break;
                }
                case "gm.costrefresh":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    var cost = NewGarrisonCtx();
                    cost.pieces[1] = me;
                    cost.stats = KitShared.M("gainedChess", 0.0, "spent", 7.0, "refreshes", 0.0);
                    cost.source = new GarrisonSource
                    {
                        piece = me, garrison = KitShared.M("desc", "已激活"),
                        bb = KitShared.M("count", 2.0, "layer", 2.0), bbStr = KitShared.M("bond", "yanShip"),
                    };
                    RunGarrisonHandler("SERVER_ADD_BOND_ROUND_COIN_COST", "run", cost);
                    var refresh = NewGarrisonCtx();
                    refresh.pieces[1] = me;
                    refresh.stats = KitShared.M("gainedChess", 0.0, "spent", 0.0, "refreshes", 3.0);
                    refresh.source = new GarrisonSource
                    {
                        piece = me, garrison = KitShared.M("desc", "已激活"),
                        bb = KitShared.M("multiplier", 1.5, "max_layer", 4.0), bbStr = KitShared.M("bond", "yanShip,visiShip"),
                    };
                    RunGarrisonHandler("SERVER_ADD_REFRESH_CNT_MULTIPLIER_BOND_LAYER", "run", refresh);
                    got = KitShared.M("cost", cost.layers, "refresh", refresh.layers);
                    break;
                }
                case "gm.refreshcnt":
                {
                    var me = KitShared.M("kind", "chess", "uid", 7.0, "id", "chess_a");
                    var ctx = NewGarrisonCtx();
                    ctx.pieces[7] = me;
                    ctx.source = new GarrisonSource
                    {
                        piece = me, garrison = KitShared.M("desc", "已激活"),
                        bb = KitShared.M("refresh_cnt", 2.0, "layer", 4.0), bbStr = KitShared.M("bond", "yanShip"),
                    };
                    RunGarrisonHandler("SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT", "onRefresh", ctx, KitShared.M("trigger", false));
                    RunGarrisonHandler("SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT", "onRefresh", ctx, KitShared.M("trigger", false));
                    RunGarrisonHandler("SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT", "onRefresh", ctx, KitShared.M("trigger", true));
                    RunGarrisonHandler("SERVER_GAIN_BOND_LAYER_BY_REFRESH_CNT", "onRefresh", ctx, KitShared.M("trigger", false));
                    got = KitShared.M("layers", ctx.layers, "counters", CountersSnap(ctx)[0]);
                    break;
                }
                case "gm.price":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    var price = NewGarrisonCtx();
                    price.source = new GarrisonSource { piece = me, bb = KitShared.M("price", 2.5), bbStr = KitShared.M() };
                    RunGarrisonHandler("SERVER_CHESS_PRICE", "onPrice", price, KitShared.M("kind", "chess"));
                    RunGarrisonHandler("SERVER_CHESS_PRICE", "onPrice", price, null);
                    var equip = NewGarrisonCtx();
                    equip.source = new GarrisonSource { piece = me, bb = KitShared.M("count", 12.0), bbStr = KitShared.M("chess", "it1, it2") };
                    RunGarrisonHandler("SERVER_GAIN_EQUIP", "run", equip);
                    var equipBad = NewGarrisonCtx();
                    equipBad.source = new GarrisonSource { piece = me, bb = KitShared.M("count", 1.0), bbStr = KitShared.M("chess", "it1, missing") };
                    RunGarrisonHandler("SERVER_GAIN_EQUIP", "run", equipBad);
                    var free = NewGarrisonCtx();
                    free.source = new GarrisonSource { piece = me, bb = KitShared.M("count", 2.0), bbStr = KitShared.M() };
                    RunGarrisonHandler("SERVER_GAIN_FREE_REFRESH_COUNT", "run", free);
                    got = KitShared.M("prices", price.prices, "equip", equip.items, "equipBad", equipBad.items, "free", free.free);
                    break;
                }
                case "gm.pools":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    var pools = KitShared.M(
                        "poolA", KitShared.M(
                            "weighted", KitShared.L(KitShared.L("it1", 1.0), KitShared.L("it2", 3.0)),
                            "goldenWeights", KitShared.L(0.0, 5.0)),
                        "pool6", KitShared.M("tier", 4.0));
                    FakeGarrisonCtx Make() { var c = NewGarrisonCtx(); c.data = KitShared.M(
                        "bonds", KitShared.M("yanShip", KitShared.M(), "visiShip", KitShared.M(), "deputShip", KitShared.M(), "maniShip", KitShared.M()),
                        "choices", KitShared.M("pools", pools, "cards", KitShared.M())); return c; }
                    var rand = Make();
                    rand.pieces[1] = me;
                    rand.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"), bb = KitShared.M("count", 2.0),
                        bbStr = KitShared.M("round_list", "4,5", "pool", "poolA") };
                    rand.rollItemFn = _ => "it3";
                    RunGarrisonHandler("SERVER_GAIN_RANDOM_EQUIP_CHESS_IN_POOL", "run", rand);
                    var randSkip = Make();
                    randSkip.pieces[1] = me;
                    randSkip.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"), bb = KitShared.M("count", 2.0),
                        bbStr = KitShared.M("round_list", "5", "pool", "poolA") };
                    randSkip.rollItemFn = _ => "it3";
                    RunGarrisonHandler("SERVER_GAIN_RANDOM_EQUIP_CHESS_IN_POOL", "run", randSkip);
                    var elite = Make();
                    elite.pieces[1] = me;
                    elite.source = new GarrisonSource { piece = me, garrisonId = "g_b", bb = KitShared.M("count", 2.0), bbStr = KitShared.M("pool", "poolA") };
                    RunGarrisonHandler("SERVER_POOL_EQUIP", "run", elite);
                    var poolCharBoard = new List<Dictionary<string, object>> { GBoard(1, "chess_a", 5, 1), GBoard(2, "chess_b", 5, 2) };
                    var poolChar = Make();
                    poolChar.pieces[1] = poolCharBoard[0];
                    poolChar.board = poolCharBoard;
                    poolChar.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"),
                        bb = KitShared.M("count", 2.0, "check_count", 2.0),
                        bbStr = KitShared.M("conditionkey", "character_same_row", "pool", "pool6") };
                    poolChar.rollPoolFn = _ => KitShared.M("kind", "chess", "id", "chess_b", "golden", true);
                    RunGarrisonHandler("SERVER_POOL_CHAR", "run", poolChar);
                    var skipBoard = new List<Dictionary<string, object>> { GBoard(1, "chess_a", 5, 1) };
                    var poolCharSkip = Make();
                    poolCharSkip.pieces[1] = skipBoard[0];
                    poolCharSkip.board = skipBoard;
                    poolCharSkip.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"),
                        bb = KitShared.M("count", 2.0, "check_count", 2.0),
                        bbStr = KitShared.M("conditionkey", "character_same_row", "pool", "pool6") };
                    poolCharSkip.rollPoolFn = _ => KitShared.M("kind", "chess", "id", "chess_b", "golden", true);
                    RunGarrisonHandler("SERVER_POOL_CHAR", "run", poolCharSkip);
                    got = KitShared.M("rand", rand.items, "randSkip", randSkip.items, "elite", elite.items,
                        "poolChar", poolChar.chess, "poolCharSkip", poolCharSkip.chess);
                    break;
                }
                case "gm.mostbond":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    var ctx = NewGarrisonCtx();
                    ctx.pieces[1] = me;
                    ctx.gd.bondIdsField = KitShared.L("yanShip", "visiShip", "deputShip");
                    ctx.counts["yanShip"] = 2; ctx.counts["visiShip"] = 2; ctx.counts["deputShip"] = 1;
                    ctx.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"), bb = KitShared.M(), bbStr = KitShared.M() };
                    ctx.rollChessFn = bond => bond == "visiShip" ? "chess_b" : null;
                    RunGarrisonHandler("SERVER_MOST_BOND", "run", ctx);
                    var skipBoard = new List<Dictionary<string, object>> { GBoard(1, "chess_a", 5, 1) };
                    var skip = NewGarrisonCtx();
                    skip.pieces[1] = skipBoard[0];
                    skip.board = skipBoard;
                    skip.gd.bondIdsField = KitShared.L("yanShip");
                    skip.counts["yanShip"] = 2;
                    skip.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"),
                        bb = KitShared.M("check_count", 2.0), bbStr = KitShared.M("conditionkey", "character_same_row") };
                    skip.rollChessFn = _ => "chess_b";
                    RunGarrisonHandler("SERVER_MOST_BOND", "run", skip);
                    got = KitShared.M("hit", ctx.chess, "skip", skip.chess);
                    break;
                }
                case "gm.sell":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    var pools = KitShared.M("pool6", KitShared.M("tier", 4.0), "maxPool", KitShared.M());
                    FakeGarrisonCtx Make(Dictionary<string, object> poolRec)
                    {
                        var c = NewGarrisonCtx();
                        c.data = KitShared.M(
                            "bonds", KitShared.M("yanShip", KitShared.M(), "visiShip", KitShared.M(), "deputShip", KitShared.M(), "maniShip", KitShared.M()),
                            "choices", KitShared.M("pools", pools, "cards", KitShared.M()));
                        c.pieces[1] = me;
                        c.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"), bb = KitShared.M(),
                            bbStr = KitShared.M("pool6", "pool6", "max_pool", "maxPool") };
                        return c;
                    }
                    var queue = new Queue<string>(new[] { "chess_a", "chess_b", "chess_a" });
                    var list = Make(pools);
                    list.rollPoolFn = _ => KitShared.M("kind", "chess", "id", queue.Dequeue());
                    RunGarrisonHandler("SERVER_SELL_CHESS_GAIN_SPECIAL_GOODS", "onSold", list);
                    var empty = Make(pools);
                    empty.rollPoolFn = _ => null;
                    RunGarrisonHandler("SERVER_SELL_CHESS_GAIN_SPECIAL_GOODS", "onSold", empty);
                    var noTier = NewGarrisonCtx();
                    noTier.data = KitShared.M(
                        "bonds", KitShared.M("yanShip", KitShared.M(), "visiShip", KitShared.M(), "deputShip", KitShared.M(), "maniShip", KitShared.M()),
                        "choices", KitShared.M("pools", KitShared.M("pool6", KitShared.M(), "maxPool", KitShared.M()), "cards", KitShared.M()));
                    noTier.pieces[1] = me;
                    noTier.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"), bb = KitShared.M(),
                        bbStr = KitShared.M("pool6", "pool6", "max_pool", "maxPool") };
                    noTier.rollPoolFn = _ => null;
                    RunGarrisonHandler("SERVER_SELL_CHESS_GAIN_SPECIAL_GOODS", "onSold", noTier);
                    got = KitShared.M("list", list.offers, "empty", empty.offers, "noTier", noTier.offers);
                    break;
                }
                case "gm.trigger":
                {
                    var me = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a");
                    List<object> Mk(string key, Dictionary<string, object> bbStr, List<Dictionary<string, object>> board,
                        Dictionary<double, Dictionary<string, object>> pieces)
                    {
                        var ctx = NewGarrisonCtx();
                        ctx.board = board;
                        ctx.pieces = pieces;
                        ctx.source = new GarrisonSource { piece = me, garrison = KitShared.M("desc", "普通"),
                            bb = KitShared.M("count", 2.0), bbStr = bbStr };
                        RunGarrisonHandler(key, "run", ctx);
                        return ctx.triggers;
                    }
                    var bFront = new List<Dictionary<string, object>> { GBoard(1, "chess_a", 10, 5), GBoard(2, "chess_b", 10, 6) };
                    var bFar = new List<Dictionary<string, object>> { GBoard(1, "chess_a", 10, 5), GBoard(2, "chess_b", 11, 3), GBoard(3, "chess_b", 11, 6) };
                    var bChain = new List<Dictionary<string, object>> { GBoard(1, "chess_a", 10, 5), GBoard(2, "chess_b", 10, 6), GBoard(3, "chess_c", 10, 7) };
                    var defaultPieces = new Dictionary<double, Dictionary<string, object>>
                    {
                        [1] = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a"),
                        [2] = KitShared.M("kind", "chess", "uid", 2.0, "id", "chess_b"),
                        [3] = KitShared.M("kind", "chess", "uid", 3.0, "id", "chess_c"),
                        [4] = KitShared.M("kind", "chess", "uid", 4.0, "id", "chess_d"),
                    };
                    var frontPieces = new Dictionary<double, Dictionary<string, object>>(defaultPieces) { [1] = bFront[0] };
                    var farPieces = new Dictionary<double, Dictionary<string, object>>
                    {
                        [1] = bFar[0], [2] = bFar[1], [3] = bFar[2],
                    };
                    var chainPieces = new Dictionary<double, Dictionary<string, object>>(defaultPieces) { [1] = bChain[0] };
                    got = KitShared.M(
                        "front", Mk("SERVER_TRIGGER_ANOTHER", KitShared.M("scope", "front"), bFront, frontPieces),
                        "far", Mk("SERVER_TRIGGER_ANOTHER", KitShared.M("scope", "farthest"), bFar, farPieces),
                        "frontCount", Mk("SERVER_TRIGGER_FRONT_COUNT", KitShared.M("event", "SERVER_GAIN"), bChain, chainPieces),
                        "copyFront", Mk("SERVER_FRONT_SAME_EFFECT_PREP_FIN", KitShared.M(), bChain, chainPieces));
                    break;
                }
                case "gm.exports":
                {
                    var ctx = NewGarrisonCtx();
                    ctx.pieces[5] = KitShared.M("kind", "chess", "uid", 5.0, "id", "chess_b");
                    int runOk = ContentGarrisonsMeta.RunGarrisonsOf(ctx, KitShared.M("kind", "chess", "uid", 5.0), "SERVER_GAIN");
                    int runBad = ContentGarrisonsMeta.RunGarrisonsOf(ctx, KitShared.M("kind", "chess", "uid", 5.5), "SERVER_GAIN");
                    int gain = ContentGarrisonsMeta.TriggerGainEffects(ctx, KitShared.M("kind", "chess", "uid", 5.0));
                    int gainBad = ContentGarrisonsMeta.TriggerGainEffects(ctx, KitShared.M("kind", "item", "uid", 5.0));
                    got = KitShared.M("runOk", (double)runOk, "runBad", (double)runBad, "gain", (double)gain,
                        "gainBad", (double)gainBad, "triggers", ctx.triggers);
                    break;
                }
                default:
                    Fail("garrisons-meta: 未知场景 " + name);
                    continue;
            }
            CheckStr("garrisons-meta " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("garrisons meta: " + n + " 项");
    }
}
