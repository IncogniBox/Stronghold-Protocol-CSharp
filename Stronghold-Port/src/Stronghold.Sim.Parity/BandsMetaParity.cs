// Stronghold.Sim.Parity / BandsMetaParity.cs
//
// content/bands/meta.js 的对拍：21 个 buff-key handler、bandMetaHandler 的同键合并、registerMeta 与鸭爵全局。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static readonly Dictionary<string, object> BMItems = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, object> BMBonds = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, object> BMChess = new Dictionary<string, object>(StringComparer.Ordinal);
    static readonly Dictionary<string, object> BMEnemies = new Dictionary<string, object>(StringComparer.Ordinal);

    static void EnsureBandsMetaWorld()
    {
        if (BMChess.Count > 0) return;
        foreach (var id in new[] { "it1", "it2", "it3", "it4", "chess_item_5_08_e_a" })
            BMItems[id] = KitShared.M();
        foreach (var id in new[] { "yanShip", "visiShip", "maniShip" }) BMBonds[id] = KitShared.M();
        BMBonds["deputShip"] = KitShared.M("noStack", true);
        BMChess["chess_a"] = KitShared.M("bonds", KitShared.L("yanShip"),
            "trait", KitShared.M("grantsBonds", KitShared.L("deputShip")), "tier", 3.0);
        BMChess["chess_b"] = KitShared.M("bonds", KitShared.L("visiShip"), "tier", 4.0);
        BMChess["chess_c"] = KitShared.M("bonds", KitShared.L("deputShip"), "tier", 2.0);
        foreach (var k in new[] { "e1", "e2", "e3", "e4", "d1", "d2" })
            BMEnemies[k] = KitShared.M("stats", KitShared.M("motion", "WALK"));
        BMEnemies["e2"] = KitShared.M("stats", KitShared.M("motion", "WALK"), "notCountInTotal", true);
    }

    static Dictionary<string, object> MakeBand(params object[] kv)
    {
        var list = new List<object>();
        for (int i = 0; i + 1 < kv.Length; i += 2)
            list.Add(KitShared.M("key", kv[i], "bb", kv[i + 1]));
        return KitShared.M("buffs", list);
    }

    sealed class FakeBandGameData : IBandMetaGameData
    {
        public Dictionary<string, object> bands = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> item(string id) => id != null && BMItems.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> chess(string id) => id != null && BMChess.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> enemy(string key) => key != null && BMEnemies.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> bond(string id) => id != null && BMBonds.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> band(string id) => id != null && bands.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public object tierOf(string id) => chess(id) is Dictionary<string, object> c && c.TryGetValue("tier", out var t) ? t : null;
        public string bandEffectId(string bandId)
            => band(bandId) is Dictionary<string, object> b && b.TryGetValue("effectRef", out var e) ? Convert.ToString(e) : bandId;
    }

    sealed class FakeBandCtx : IBandMetaCtx
    {
        public FakeBandGameData gd = new FakeBandGameData();
        IBandMetaGameData IBandMetaCtx.gd => gd;
        public Rng rng { get; } = Rng.Create(1);
        public double round => 5.0;
        public object playerId => "p1";
        public string bandId = "band_test";
        public double shopLevel = 6.0;
        public double funds;
        public List<Dictionary<string, object>> slots = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> board = new List<Dictionary<string, object>>();
        public Dictionary<double, Dictionary<string, object>> pieces = new Dictionary<double, Dictionary<string, object>>();
        public Dictionary<string, object> stats = KitShared.M("refreshes", 0.0);
        public Dictionary<string, object> bondsState = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<double, List<Dictionary<string, object>>> garrisons = new Dictionary<double, List<Dictionary<string, object>>>();
        public List<IBandMetaCtx> teammates = new List<IBandMetaCtx>();
        public bool pieceBondsEnabled;
        public Dictionary<double, List<string>> pieceBonds = new Dictionary<double, List<string>>();
        public Func<string, double, string> rollChessFn;
        public Func<string, List<string>, Dictionary<string, object>> rollPoolFn;
        public Func<double, string> rollItemFn;

        public List<object> layers = new List<object>();
        public List<object> items = new List<object>();
        public List<object> chess = new List<object>();
        public List<object> offers = new List<object>();
        public List<object> prices = new List<object>();
        public List<object> pending = new List<object>();
        public List<object> triggers = new List<object>();
        public Dictionary<string, double> counters = new Dictionary<string, double>(StringComparer.Ordinal);

        public string BandId() => bandId;
        public double ShopLevel() => shopLevel;
        public double Funds() => funds;
        public double Counter(string key) => counters.TryGetValue(key, out var v) ? v : 0;
        public void SetCounter(string key, double value) => counters[key] = value;
        public double IncCounter(string key, double n)
        {
            counters[key] = Counter(key) + n;
            return counters[key];
        }
        public List<Dictionary<string, object>> ShopSlots() => slots;
        public void SetShopSlot(int index, object value) => slots[index] = value as Dictionary<string, object>;
        public List<Dictionary<string, object>> Board() => board;
        public Dictionary<string, object> Piece(double uid) => pieces.TryGetValue(uid, out var p) ? p : null;
        public Dictionary<string, object> ChessRecord(string id) => gd.chess(id);
        public List<string> PieceBonds(double uid)
            => pieceBondsEnabled ? (pieceBonds.TryGetValue(uid, out var l) ? l : new List<string>()) : null;
        public Dictionary<string, object> RoundStats() => stats;
        public Dictionary<string, object> Bonds() => bondsState;
        public void AddLayers(string bond, double n, bool requireActive, string reason)
            => layers.Add(KitShared.L(bond, n, requireActive, reason));
        public object GrantItem(string id, Dictionary<string, object> opts = null)
        {
            items.Add(KitShared.L(id, opts != null && opts.TryGetValue("source", out var s) ? s : null,
                opts != null && opts.TryGetValue("requirePool", out var rp) ? rp : null));
            return id;
        }
        public object GrantChess(string id, Dictionary<string, object> opts = null)
        {
            chess.Add(KitShared.L(id, opts != null && opts.TryGetValue("source", out var s) ? s : null,
                opts != null && opts.TryGetValue("golden", out var g) ? g : null));
            return id;
        }
        public void OfferItems(List<string> ids, string source)
            => offers.Add(KitShared.L(ids.Cast<object>().ToList(), KitShared.M("source", source)));
        public void SetPrice(double value) => prices.Add(value);
        public void AddPendingFunds(double n) => pending.Add(n);
        public List<Dictionary<string, object>> GarrisonsOf(double uid)
            => garrisons.TryGetValue(uid, out var l) ? l : new List<Dictionary<string, object>>();
        public int TriggerGarrisons(double uid, string eventType) => TriggerGarrisons(uid, eventType, null);
        public List<IBandMetaCtx> Teammates() => teammates;
        public double Layers(string bond) => 0;
        public double BondCount(string bond) => 0;
        public string RollChess(string bond, double maxTier) => rollChessFn?.Invoke(bond, maxTier);
        public Dictionary<string, object> RollPool(string poolId, List<string> exclude = null) => rollPoolFn?.Invoke(poolId, exclude);
        public string RollItem(double maxTier) => rollItemFn?.Invoke(maxTier);
        public List<object> deviceActive = new List<object>();
        public void SetDeviceActive(string alias, bool on) => deviceActive.Add(KitShared.L(alias, on));
        public int TriggerGarrisons(double uid, string eventType, double? asUid)
        {            triggers.Add(KitShared.L(uid, eventType, asUid));
            return 1;
        }
    }

    static Dictionary<string, object> GBandsMetaBoard(double uid, string id, double row, double col, double? tier = null)
    {
        var p = KitShared.M("area", "board", "kind", "chess", "uid", uid, "id", id, "row", row, "col", col);
        if (tier.HasValue) p["tier"] = tier.Value;
        return p;
    }

    static void BmHook(string hook, Dictionary<string, object> handler, IBandMetaCtx ctx, Dictionary<string, object> ev = null)
        => ((Action<IBandMetaCtx, Dictionary<string, object>>)handler[hook])(ctx, ev);

    static Dictionary<string, object> BmHandler(FakeBandCtx probe, Dictionary<string, object> rec, string bandId = "band_test")
        => ContentBandsMeta.BandMetaHandler(bandId, rec);

    static void CompareBandsMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        EnsureBandsMetaWorld();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "bm.handler":
                {
                    var ctx = new FakeBandCtx
                    {
                        board = new List<Dictionary<string, object>>
                        {
                            GBandsMetaBoard(1, "chess_a", 0, 0, 3), GBandsMetaBoard(2, "chess_a", 0, 0, 3),
                            GBandsMetaBoard(3, "chess_b", 0, 0, 4),
                        },
                        pieces = new Dictionary<double, Dictionary<string, object>>
                        {
                            [1] = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a"),
                            [2] = KitShared.M("kind", "chess", "uid", 2.0, "id", "chess_a"),
                            [3] = KitShared.M("kind", "chess", "uid", 3.0, "id", "chess_b"),
                        },
                    };
                    BmHook("onPrepEnd", BmHandler(ctx, MakeBand(new object[] { "prep_finish_char_bond_add_layer", KitShared.M("layer", 2.0) })), ctx);

                    var ctx2 = new FakeBandCtx
                    {
                        stats = KitShared.M("refreshes", 1.0),
                        slots = new List<Dictionary<string, object>>
                        {
                            KitShared.M("kind", "chess", "id", "chess_a"), KitShared.M("kind", "chess", "id", "chess_b"),
                            KitShared.M("kind", "item"),
                        },
                        rollChessFn = (b, t) => "chess_c",
                    };
                    BmHook("onRefresh", BmHandler(ctx2, MakeBand(new object[]
                        { "band_first_self_refresh_present_char", KitShared.M("count", 2.0, "bond", "visiShip") })), ctx2);

                    var ctx3 = new FakeBandCtx
                    {
                        slots = new List<Dictionary<string, object>>
                        {
                            KitShared.M("kind", "chess", "id", "chess_a"), KitShared.M("kind", "chess", "id", "chess_b"),
                        },
                    };
                    BmHook("onRefresh", BmHandler(ctx3, MakeBand(new object[] { "band_shop_refresh_copy_max_lv_char", KitShared.M() })), ctx3);
                    got = KitShared.M("layers", ctx.layers, "firstRefresh", ctx2.slots.Cast<object>().ToList(),
                        "copy", ctx3.slots.Cast<object>().ToList());
                    break;
                }
                case "bm.gainround":
                {
                    var fromRound = new FakeBandCtx();
                    BmHook("onPrepStart", BmHandler(fromRound, MakeBand(new object[]
                        { "preparation_start_gain_chess_from_round", KitShared.M("round", 5.0, "chess", "chess_a", "count", 2.0) })), fromRound);
                    var everyN = new FakeBandCtx();
                    BmHook("onPrepStart", BmHandler(everyN, MakeBand(new object[]
                        { "preparation_start_gain_chess_every_n_round", KitShared.M("round", 5.0, "chess", "it1", "count", 1.0) })), everyN);
                    var fromPool = new FakeBandCtx { rollPoolFn = (p, e) => KitShared.M("kind", "chess", "id", "chess_b") };
                    BmHook("onPrepStart", BmHandler(fromPool, MakeBand(new object[]
                        { "prep_start_gain_chess_from_pool_in_round", KitShared.M("round", 5.0, "pool", "pool1", "count", 2.0) })), fromPool);
                    var bondRound = new FakeBandCtx { rollChessFn = (b, t) => "chess_b" };
                    BmHook("onRoundStart", BmHandler(bondRound, MakeBand(new object[]
                        { "gain_bond_char_per_round", KitShared.M("round", 5.0, "preround", 1.0, "bond", "visiShip", "count", 1.0) })), bondRound);
                    var seq = new Queue<string>(new[] { "it1", "it2", "it1" });
                    var naren = new FakeBandCtx { rollPoolFn = (p, e) => KitShared.M("kind", "item", "id", seq.Dequeue()) };
                    BmHook("onPrepStart", BmHandler(naren, MakeBand(new object[]
                    {
                        "preparation_start_add_special_goods_every_n_round",
                        KitShared.M("round", 5.0, "pool", "p", "refresh_cnt", 2.0, "choice_cnt", 2.0),
                    })), naren);
                    got = KitShared.M(
                        "fromRound", fromRound.chess, "everyN", everyN.items, "fromPool", fromPool.chess,
                        "bondRound", bondRound.chess, "naren", naren.offers);
                    break;
                }
                case "bm.coins":
                {
                    double Give(double round)
                    {
                        var ctx = new FakeBandCtx();
                        var ev = KitShared.M("income", 3.0);
                        BmHook("onIncome", BmHandler(ctx, MakeBand(new object[]
                            { "give_coin_in_round", KitShared.M("round", 5.0, "coin", 15.0) })), ctx, ev);
                        return KitShared.Num(KitShared.Get(ev, "income"), 0);
                    }
                    double Carry(double funds)
                    {
                        var ctx = new FakeBandCtx { funds = funds };
                        var ev = KitShared.M("income", 10.0);
                        BmHook("onIncome", BmHandler(ctx, MakeBand(new object[]
                            { "coin_carry_over", KitShared.M("capital", 10.0, "interest", 2.0, "max", 5.0) })), ctx, ev);
                        return KitShared.Num(KitShared.Get(ev, "income"), 0);
                    }
                    got = KitShared.M("r5", Give(5), "r3", Give(3), "carry23", Carry(23), "carry5", Carry(5));
                    break;
                }
                case "bm.spend":
                {
                    var kirara = new FakeBandCtx { rollChessFn = (b, t) => "chess_b" };
                    var kh = BmHandler(kirara, MakeBand(new object[]
                        { "band_coin_cost_gain_random_char_by_shop_level", KitShared.M("coin_cnt", 3.0, "count", 1.0) }));
                    BmHook("onSpend", kh, kirara, KitShared.M("amount", 7.0));
                    var paganini = new FakeBandCtx { rollPoolFn = (p, e) => KitShared.M("kind", "item", "id", "it1") };
                    var ph = BmHandler(paganini, MakeBand(new object[]
                        { "band_cost_coin_reach_cnt_gain_chess_from_pool", KitShared.M("coin_cnt", 5.0, "pool", "pool1") }));
                    BmHook("onSpend", ph, paganini, KitShared.M("amount", 3.0));
                    BmHook("onSpend", ph, paganini, KitShared.M("amount", 4.0));
                    BmHook("onSpend", ph, paganini, KitShared.M("amount", 9.0));
                    got = KitShared.M(
                        "kirara", KitShared.M("chess", kirara.chess, "counters", BmCounters(kirara)),
                        "paganini", KitShared.M("items", paganini.items, "counters", BmCounters(paganini)));
                    break;
                }
                case "bm.pepe":
                {
                    var ctx = new FakeBandCtx
                    {
                        slots = new List<Dictionary<string, object>>
                        {
                            KitShared.M("kind", "chess", "id", "chess_a"), KitShared.M("kind", "chess", "id", "chess_b"),
                        },
                        rollChessFn = (b, t) => "chess_c",
                    };
                    var h = BmHandler(ctx, MakeBand(new object[]
                        { "up_shop_next_refresh_must_present_bond_char", KitShared.M("lvlist", "2,4,6", "bond", "visiShip") }));
                    BmHook("onLevelUp", h, ctx, KitShared.M("level", 4.0));
                    double afterLevel = ctx.Counter("band:pepe:special");
                    BmHook("onRefresh", h, ctx);
                    got = KitShared.M("afterLevel", afterLevel, "special", ctx.Counter("band:pepe:special"),
                        "slots", ctx.slots.Cast<object>().ToList());
                    break;
                }
                case "bm.price":
                {
                    var ctx = new FakeBandCtx();
                    var h = BmHandler(ctx, MakeBand(new object[]
                        { "first_buy_in_round_char_price_change", KitShared.M("price", 1.0, "bond", "visiShip") }));
                    BmHook("onPrice", h, ctx, KitShared.M("kind", "chess", "id", "chess_b", "price", 3.0));
                    BmHook("onBuy", h, ctx, KitShared.M("kind", "chess", "slot", KitShared.M("id", "chess_b")));
                    BmHook("onPrice", h, ctx, KitShared.M("kind", "chess", "id", "chess_b", "price", 2.0));
                    BmHook("onPrice", h, ctx, KitShared.M("kind", "item", "id", "it1", "price", 2.0));
                    got = KitShared.M("prices", ctx.prices, "counter", ctx.Counter("band:sciurus:r"));
                    break;
                }
                case "bm.layer":
                {
                    var ctx = new FakeBandCtx
                    {
                        bondsState = KitShared.M("yanShip", KitShared.M("active", true), "visiShip", KitShared.M("active", true),
                            "deputShip", KitShared.M("active", true)),
                    };
                    BmHook("onRoundStart", BmHandler(ctx, MakeBand(new object[]
                    {
                        "round_start_bond_check_gain_layer",
                        KitShared.M("round", 5.0, "factioncount", 3.0, "count1", 36.0, "count2", 12.0),
                    })), ctx);
                    var ctx2 = new FakeBandCtx
                    {
                        bondsState = KitShared.M("yanShip", KitShared.M("active", true), "visiShip", KitShared.M("active", false),
                            "deputShip", KitShared.M("active", true)),
                    };
                    BmHook("onRoundStart", BmHandler(ctx2, MakeBand(new object[]
                    {
                        "round_start_bond_check_gain_layer",
                        KitShared.M("round", 5.0, "factioncount", 3.0, "count1", 36.0, "count2", 12.0),
                    })), ctx2);
                    got = KitShared.M("same", ctx.layers, "diff", ctx2.layers);
                    break;
                }
                case "bm.special":
                {
                    var pool = new List<string> { "it1", "it2", "it3", "it4" };
                    object Mk(bool taken)
                    {
                        List<object> excludeSeen = null;
                        var ctx = new FakeBandCtx();
                        ctx.gd.bands["band_cathy"] = KitShared.M("effectRef", "band_cathy");
                        ctx.bandId = "band_cathy";
                        ctx.rollPoolFn = (p, e) =>
                        {
                            if (e != null) excludeSeen = e.Cast<object>().ToList();
                            if (pool.Count == 0) return null;
                            string id = pool[0]; pool.RemoveAt(0);
                            return KitShared.M("kind", "item", "id", id);
                        };
                        if (taken) ctx.SetCounter("band:cathy:cellTaken", 1);
                        var rec = MakeBand(new object[]
                        {
                            "up_shop_add_special_goods", KitShared.M("count", 3.0, "pool", "pool_equip_kathe"),
                        });
                        BmHook("onLevelUp", ContentBandsMeta.BandMetaHandler("band_cathy", rec), ctx);
                        return KitShared.M("offers", ctx.offers, "exclude", excludeSeen);
                    }
                    var fresh = Mk(false);
                    pool.Clear(); pool.AddRange(new[] { "it1", "it2", "it3", "it4" });
                    var used = Mk(true);
                    got = KitShared.M("fresh", fresh, "used", used);
                    break;
                }
                case "bm.trigger":
                {
                    var board = new List<Dictionary<string, object>>
                    {
                        GBandsMetaBoard(1, "chess_a", 10, 5), GBandsMetaBoard(2, "chess_b", 11, 7), GBandsMetaBoard(3, "chess_c", 10, 7),
                    };
                    FakeBandCtx Make(string eventName)
                    {
                        var c = new FakeBandCtx
                        {
                            board = board,
                            pieces = new Dictionary<double, Dictionary<string, object>>
                            {
                                [1] = KitShared.M("kind", "chess", "uid", 1.0, "id", "chess_a"),
                                [2] = KitShared.M("kind", "chess", "uid", 2.0, "id", "chess_b"),
                                [3] = KitShared.M("kind", "chess", "uid", 3.0, "id", "chess_c"),
                            },
                            garrisons = new Dictionary<double, List<Dictionary<string, object>>>
                            {
                                [1] = new List<Dictionary<string, object>>(),
                                [2] = new List<Dictionary<string, object>> { KitShared.M("eventType", eventName) },
                                [3] = new List<Dictionary<string, object>> { KitShared.M("eventType", eventName) },
                            },
                        };
                        BmHook("onRoundStart", BmHandler(c, MakeBand(new object[]
                        {
                            "round_start_activate_char_chess_effect_in_board",
                            KitShared.M("count", 1.0, "event_type", eventName),
                        })), c);
                        return c;
                    }
                    got = KitShared.M("gain", Make("SERVER_GAIN").triggers, "prep", Make("SERVER_PREP_START").triggers);
                    break;
                }
                case "bm.sell":
                {
                    var ctx = new FakeBandCtx
                    {
                        slots = new List<Dictionary<string, object>>
                        {
                            KitShared.M("kind", "chess", "id", "chess_b"), KitShared.M("kind", "item"),
                        },
                    };
                    var ev = KitShared.M("piece", KitShared.M("kind", "chess", "id", "chess_a"), "gain", 1.0);
                    BmHook("onSold", BmHandler(ctx, MakeBand(new object[]
                        { "first_sell_char_chess_exchange_char_chess_in_shop", KitShared.M("count", 1.0) })), ctx, ev);
                    got = KitShared.M("slots", ctx.slots.Cast<object>().ToList(), "chess", ctx.chess,
                        "gain", KitShared.Get(ev, "gain"), "counters", BmCounters(ctx));
                    break;
                }
                case "bm.shopgain":
                {
                    var ctx = new FakeBandCtx
                    {
                        slots = new List<Dictionary<string, object>>
                        {
                            KitShared.M("kind", "chess", "id", "chess_a"), KitShared.M("kind", "chess", "id", "chess_b"),
                        },
                    };
                    BmHook("onPrepStart", BmHandler(ctx, MakeBand(new object[]
                        { "round_start_gain_char_chess_in_shop_every_n_round", KitShared.M("round", 5.0, "count", 1.0) })), ctx);
                    var ctx2 = new FakeBandCtx
                    {
                        slots = new List<Dictionary<string, object>> { KitShared.M("kind", "chess", "id", "chess_a") },
                    };
                    BmHook("onPrepStart", BmHandler(ctx2, MakeBand(new object[]
                        { "round_start_gain_char_chess_in_shop_every_n_round", KitShared.M("round", 2.0, "count", 1.0) })), ctx2);
                    got = KitShared.M(
                        "hit", KitShared.M("slots", ctx.slots.Cast<object>().ToList(), "chess", ctx.chess),
                        "miss", KitShared.M("slots", ctx2.slots.Cast<object>().ToList(), "chess", ctx2.chess));
                    break;
                }
                case "bm.mlynar":
                {
                    var ctx = new FakeBandCtx();
                    var h = BmHandler(ctx, MakeBand(new object[]
                    {
                        "round_start_gain_coin_by_bond_char_chess_buy",
                        KitShared.M("bond", "visiShip", "count", 1.0, "max_count", 2.0),
                    }));
                    BmHook("onBuy", h, ctx, KitShared.M("kind", "chess", "slot", KitShared.M("id", "chess_b")));
                    BmHook("onBuy", h, ctx, KitShared.M("kind", "chess", "slot", KitShared.M("id", "chess_b")));
                    BmHook("onBuy", h, ctx, KitShared.M("kind", "chess", "slot", KitShared.M("id", "chess_c")));
                    got = KitShared.M("pending", ctx.pending, "counters", BmCounters(ctx));
                    break;
                }
                case "bm.chiave":
                {
                    var ctx = new FakeBandCtx { rollChessFn = (b, t) => "chess_b" };
                    var h = BmHandler(ctx, MakeBand(new object[]
                    {
                        "refresh_shop_count_gain_coin_bond_char_chess",
                        KitShared.M("bond", "visiShip", "refresh_count", 2.0, "max_count", 1.0),
                    }));
                    BmHook("onRefresh", h, ctx);
                    BmHook("onRefresh", h, ctx);
                    BmHook("onRefresh", h, ctx);
                    BmHook("onRefresh", h, ctx);
                    got = KitShared.M("chess", ctx.chess, "counters", BmCounters(ctx));
                    break;
                }
                case "bm.duck":
                {
                    var ctx = new FakeBandCtx();
                    var spawns = new List<object>
                    {
                        KitShared.M("enemyKey", "e1", "time", 1.0, "count", 2.0, "interval", 1.0, "routeIndex", 0.0),
                        KitShared.M("enemyKey", "e2", "time", 0.0, "count", 1.0),
                        KitShared.M("enemyKey", "e3", "time", 2.0, "count", 1.0, "tag", "duck"),
                        KitShared.M("enemyKey", "e4", "time", 3.0, "count", 1.0, "mods", KitShared.M("slot", 1.0, "x", 2.0)),
                    };
                    var p = KitShared.M("enemylist", "d1,d2,missing", "min", 1.0, "max", 1.0,
                        "minweight", 0.0, "maxweight", 1.0, "round", 1.0);
                    var outp = ContentBandsMeta.DuckReplace(ctx, spawns, p, "p1");
                    var basic = KitShared.M("spawns", spawns, "out", outp.Cast<object>().ToList());

                    var ctx2 = new FakeBandCtx();
                    var spawns2 = new List<object>
                    {
                        KitShared.M("enemyKey", "e1", "time", 0.0, "count", 1.0, "routeIndex", 0.0),
                        KitShared.M("enemyKey", "e4", "time", 1.0, "count", 1.0, "routeIndex", 1.0),
                    };
                    var routes = new List<object>
                    {
                        KitShared.M("end", KitShared.L(0.0, 5.0)), KitShared.M("end", KitShared.L(0.0, 15.0)),
                    };
                    var outp2 = ContentBandsMeta.DuckReplace(ctx2, spawns2,
                        KitShared.M("enemylist", "d1", "min", 2.0, "max", 2.0, "minweight", 0.0, "maxweight", 1.0),
                        "p2", routes, "R", 10.0);
                    var half = KitShared.M("spawns", spawns2, "out", outp2.Cast<object>().ToList());

                    var ctx3 = new FakeBandCtx();
                    var spawns3 = new List<object>
                    {
                        KitShared.M("enemyKey", "e1", "time", 0.0, "count", 3.0, "interval", 2.0),
                    };
                    var outp3 = ContentBandsMeta.DuckReplace(ctx3, spawns3,
                        KitShared.M("enemylist", "d1,d2", "min", 2.0, "max", 2.0, "minweight", 0.0, "maxweight", 1.0),
                        "p3");
                    var split = KitShared.M("spawns", spawns3, "out", outp3.Cast<object>().ToList());
                    got = KitShared.M("basic", basic, "half", half, "split", split);
                    break;
                }
                case "bm.register":
                {
                    var duckBand = MakeBand(new object[]
                    {
                        "round_start_all_player_change_enemy_2",
                        KitShared.M("round", 1.0, "min", 1.0, "max", 1.0, "minweight", 0.0, "maxweight", 1.0, "enemylist", "d1,d2"),
                    });
                    duckBand["effectRef"] = "band_ducklord";
                    var bands = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["b1"] = MakeBand(new object[] { "give_coin_in_round", KitShared.M("round", 5.0, "coin", 9.0) }),
                        ["band_ducklord"] = duckBand,
                    };
                    var registry = new MetaRegistry();
                    ContentBandsMeta.RegisterMeta(registry, bands);

                    var own = new FakeBandCtx { bandId = "band_ducklord" };
                    own.gd.bands = bands;
                    var ev = KitShared.M("kind", "normal", "routes", null, "side", null, "spawns", new List<object>
                    {
                        KitShared.M("enemyKey", "e1", "time", 0.0, "count", 1.0),
                        KitShared.M("enemyKey", "e4", "time", 1.0, "count", 1.0),
                    });
                    ((Action<IBandMetaCtx, Dictionary<string, object>>)registry.globals["bands_ducklord"]["onBattleStart"])(own, ev);

                    var holder = new FakeBandCtx { bandId = "band_ducklord" };
                    holder.gd.bands = bands;
                    var viaMate = new FakeBandCtx { bandId = "band_other" };
                    viaMate.gd.bands = bands;
                    viaMate.teammates = new List<IBandMetaCtx> { holder };
                    var ev2 = KitShared.M("kind", "boss", "side", "L", "mid", 10.0,
                        "routes", new List<object> { KitShared.M("end", KitShared.L(0.0, 5.0)), KitShared.M("end", KitShared.L(0.0, 15.0)) },
                        "spawns", new List<object>
                        {
                            KitShared.M("enemyKey", "e1", "time", 0.0, "count", 1.0, "routeIndex", 0.0),
                            KitShared.M("enemyKey", "e4", "time", 1.0, "count", 1.0, "routeIndex", 1.0),
                        });
                    ((Action<IBandMetaCtx, Dictionary<string, object>>)registry.globals["bands_ducklord"]["onBattleStart"])(viaMate, ev2);
                    got = KitShared.M(
                        "bandKeys", registry.bands.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                        "globalKeys", registry.globals.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                        "own", KitShared.Get(ev, "spawns"), "viaMate", KitShared.Get(ev2, "spawns"));
                    break;
                }
                default:
                    Fail("bands-meta: 未知场景 " + name);
                    continue;
            }
            CheckStr("bands-meta " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("bands meta: " + n + " 项");
    }

    static Dictionary<string, object> BmCounters(FakeBandCtx ctx)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in ctx.counters) d[kv.Key] = kv.Value;
        return d;
    }
}
