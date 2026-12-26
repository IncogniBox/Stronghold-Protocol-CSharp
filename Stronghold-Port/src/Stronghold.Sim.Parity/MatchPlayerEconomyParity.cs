// Stronghold.Sim.Parity / MatchPlayerEconomyParity.cs
//
// server/match/player/economy.js 的对拍（盟约层数 / 价格 / 商店抽签与冻结 / 升级 / g.buy / g.refresh / g.sell）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeEconomyGd : IMatchGameData
    {
        static readonly Dictionary<string, Dictionary<string, object>> CHESS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("name", "C1", "bonds", new List<object> { "b1" }),
                ["c2"] = KitShared.M("name", "C2", "bonds", new List<object> { "b2" }),
                ["c3"] = KitShared.M("name", "C3"),
                ["c4"] = KitShared.M("name", "C4"),
                ["slot1"] = KitShared.M("name", "S1", "isDiy", true),
            };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["i1"] = KitShared.M("itemType", "MAGIC"),
                ["i2"] = KitShared.M("itemType", "MAGIC"),
            };
        static readonly Dictionary<string, int> TIER = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["c1"] = 1, ["c2"] = 2, ["c3"] = 3, ["c4"] = 4,
        };
        static readonly Dictionary<int, List<string>> SHOP_ITEMS = new Dictionary<int, List<string>>
        {
            [1] = new List<string> { "i1" },
            [2] = new List<string> { "i1", "i2" },
            [3] = new List<string> { "i2" },
            [4] = new List<string>(),
            [5] = new List<string>(),
            [6] = new List<string>(),
        };
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => id == "b1" || id == "b2" ? KitShared.M("id", id) : null;
        public List<string> VisibleChess => new List<string> { "c1", "c2", "c3", "c4" };
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : null;
        public Dictionary<string, object> Token(string id) => null;
        public int PoolCopies(string id) => 3;
        public int TierOf(string id) => id != null && TIER.TryGetValue(id, out var t) ? t : 1;
        public List<string> ShopItemsByTier(int tier)
            => SHOP_ITEMS.TryGetValue(tier, out var l) ? l : new List<string>();
        public Dictionary<string, object> Item(string id) => id != null && ITEMS.TryGetValue(id, out var i) ? i : null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => false;
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M();
        public Dictionary<string, object> StandIn(string chessId) => null;
        public int MergeCount(string chessId) => 3;
        public string GoldenIdOf(string chessId) => null;
        public int GoldenCopies => 3;
        public int ItemMergeCount => 2;
        public bool IsUnlimitedGiftItem(string itemId) => false;
        public Dictionary<string, object> ShopSlots(int level)
            => KitShared.M("chess", level >= 2 ? 3.0 : 2.0, "item", 1.0);
        public double ChessPrice(string id) => 2;
        public double ItemPrice(string id) => 1;
        public double SellPrice(string id) => 3;
        public double RefreshPrice => 1;
        public double? UpgradeBase(int level) => level == 2 ? 4 : 6;
        public int MaxShopLevel => 6;
        public Dictionary<string, object> RewardOffer() => null;
    }

    sealed class FakeEconomyItemPool : IItemPool
    {
        public int Need(string id) => 1;
        public double Left(string id) => 5;
        public bool CanGain(string id) => true;
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies) => 0;
    }

    sealed class FakeEconomyPool : IPiecePool
    {
        public readonly List<object> given = new List<object>();
        public bool Has(string baseId) => true;
        public int Left(string baseId) => 99;
        public int Take(string baseId, int n = 1, bool overdraw = false) => n;
        public int Give(string baseId, int n = 1) { given.Add(KitShared.L(baseId, (double)n)); return n; }
    }

    sealed class FakeEconomyHost : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        public readonly FakeEconomyItemPool itemPool = new FakeEconomyItemPool();
        public readonly MatchPool.SharedPool pool;
        public readonly Rng shopRng = Rng.Create(123);
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public bool Test { get; set; }
        public FakeEconomyHost(IMatchGameData gd) { pool = new MatchPool.SharedPool(gd); }
        public int NextUid() => ++_uid;
        public Rng ShopRng => shopRng;
        public MatchPool.SharedPool MainPool => pool;
        public IItemPool ItemPool => itemPool;
        public void MarkPrivate(MatchPlayerState ps) => log.Add(KitShared.L("dirty"));
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
            => log.Add(KitShared.L("dispatch", hook, KitShared.Get(ctx, "amount")));
        public void SendTo(string playerId, Dictionary<string, object> payload)
            => log.Add(KitShared.L("sendTo", payload));
    }

    static void CompareMatchPlayerEconomy(string path)
    {
        var gd = new FakeEconomyGd();
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = Copy(value);
        static object Copy(object v)
        {
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = Copy(kv.Value);
                return o;
            }
            if (v is List<object> l) return l.Select(Copy).ToList();
            return v;
        }

        (MatchPlayerState st, FakeEconomyHost host, FakeEconomyPool pool) Make(int shopLevel = 1, bool test = false)
        {
            var host = new FakeEconomyHost(gd) { Test = test };
            var pool = new FakeEconomyPool();
            var st = new MatchPlayerState
            {
                m = host,
                gd = gd,
                prepsEnded = 2,
                handSize = 10,
                tempSize = 5,
                funds = 0,
            };
            st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
            st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
            st.stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fundsGained"] = 0.0, ["gold"] = 0.0, ["merges"] = 0.0, ["itemMerges"] = 0.0,
                ["gainedChess"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["refreshes"] = 0.0,
            };
            st.roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshes"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["spent"] = 0.0,
                ["gainedChess"] = 0.0, ["arts"] = 0.0,
            };
            st.layers = new Dictionary<string, double>(StringComparer.Ordinal);
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("active", true),
                ["b2"] = KitShared.M("active", false),
            };
            st.shop = KitShared.M("level", (double)shopLevel, "upgradePrice", 3.0,
                "slots", new List<object>(), "frozen", false, "freeRefreshes", 0.0);
            st.PoolOfHook = _ => pool;
            st.MainPoolHook = () => host.pool;
            st.DiyRollEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            st.RecomputeHook = () => host.log.Add(KitShared.L("recompute"));
            st.TickerForHook = (kind, args, extra) => host.log.Add(KitShared.L("ticker", kind, new List<object>(args), extra));
            return (st, host, pool);
        }

        object Snap(MatchPlayerState st, FakeEconomyHost host)
        {
            var snap = KitShared.M(
                "hand", st.hand.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), KitShared.Get(p, "count")))).ToList(),
                "temp", st.temp.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), KitShared.Get(p, "count")))).ToList(),
                "board", st.board.Entries.Select(e => (object)KitShared.L(e.Key,
                    KitShared.Num(KitShared.Get(e.Value, "uid")), KitShared.Get(e.Value, "id"))).ToList(),
                "funds", st.funds,
                "layers", st.layers.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                "shop", st.shop,
                "stats", KitShared.M(
                    "gold", KitShared.Num(KitShared.Get(st.stats, "gold")),
                    "fundsGained", KitShared.Num(KitShared.Get(st.stats, "fundsGained")),
                    "buys", KitShared.Num(KitShared.Get(st.stats, "buys")),
                    "sells", KitShared.Num(KitShared.Get(st.stats, "sells")),
                    "refreshes", KitShared.Num(KitShared.Get(st.stats, "refreshes"))),
                "round", new Dictionary<string, object>(st.roundStats, StringComparer.Ordinal),
                "log", new List<object>(host.log));
            host.log.Clear();
            return snap;
        }

        // ---- 盟约层数 -------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            Put("layers.unknown", st.AddLayers("zz", 2));
            Put("layers.zero", st.AddLayers("b1", 0));
            Put("layers.negative", st.AddLayers("b1", -1));
            Put("layers.inactive", st.AddLayers("b2", 2, requireActive: true));
            Put("layers.active", st.AddLayers("b1", 2.7, requireActive: true, reason: "test"));
            Put("layers.state", Snap(st, host));
            host.Phase = "COMBAT";
            Put("layers.combat", st.AddLayers("b1", 1, reason: "x"));
            Put("layers.combatState", Snap(st, host));
        }

        // ---- 价格 -----------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            Put("price.round", st.PriceOf(KitShared.M("kind", "chess", "id", "c1", "basePrice", 5.4)));
            Put("price.string", st.PriceOf(KitShared.M("kind", "chess", "id", "c1", "basePrice", "7")));
            Put("price.null", st.PriceOf(null));
            Put("price.log", new List<object>(host.log)); host.log.Clear();
        }

        // ---- 商店抽签 / 冻结 -------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            st.RollShop();
            Put("shop.roll", Snap(st, host));
            st.Freeze();
            Put("shop.freeze", Snap(st, host));
            ((Dictionary<string, object>)((List<object>)KitShared.Get(st.shop, "slots"))[0])["sold"] = true;
            st.RollShop(keepFrozen: true);
            Put("shop.keepFrozen", Snap(st, host));
            st.RollShop(keepFrozen: false);
            Put("shop.reroll", Snap(st, host));
            st.shop["frozen"] = true;
            st.ClearUnfrozenShop();
            Put("shop.clear", Snap(st, host));
        }

        // ---- 升级 -----------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            st.funds = 10;
            st.RollShop();
            host.log.Clear();
            Put("level.up", st.LevelUp());
            Put("level.state", Snap(st, host));
            st.shop["level"] = 6.0;
            Put("level.max", st.LevelUp());
            st.shop["level"] = 1.0; st.funds = 0;
            Put("level.noFunds", st.LevelUp());
            st.funds = 10; host.Test = true; st._testShopNext = new List<object>();
            Put("level.testPending", st.LevelUp());
        }

        // ---- 购买 -----------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            st.shop["slots"] = new List<object>
            {
                KitShared.M("kind", "chess", "id", "c1", "basePrice", 2.0, "frozen", false, "sold", false),
                KitShared.M("kind", "item", "id", "i1", "basePrice", 1.0, "frozen", false, "sold", false),
                KitShared.M("kind", "chess", "id", "slot1", "basePrice", 0.0, "frozen", false, "sold", false),
            };
            st.shop["layout"] = KitShared.M("chess", 3.0, "item", 0.0);
            st.funds = 5;
            Put("buy.chess", st.Buy(0));
            Put("buy.chessState", Snap(st, host));
            Put("buy.sold", st.Buy(0));
            Put("buy.item", st.Buy(1));
            Put("buy.itemState", Snap(st, host));
            Put("buy.diy", st.Buy(2));
            Put("buy.bad", st.Buy(9));
            st.funds = 0;
            Put("buy.noFunds", st.Buy(2));
            while (st.hand.Any(p => p == null)) st.Stow(st.NewPiece("chess", "c3"));
            st.funds = 5;
            Put("buy.handFull", st.Buy(2));
        }

        // ---- 刷新 -----------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            st.RollShop();
            st.shop["freeRefreshes"] = 1.0; st.funds = 0;
            host.log.Clear();
            Put("refresh.free", st.Refresh());
            Put("refresh.freeState", Snap(st, host));
            st.funds = 2;
            Put("refresh.paid", st.Refresh());
            Put("refresh.paidState", Snap(st, host));
            st.funds = 0;
            Put("refresh.noFunds", st.Refresh());
        }

        // ---- 冻结切换 -------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            st.RollShop();
            host.log.Clear();
            Put("freeze.on", st.Freeze());
            Put("freeze.onState", Snap(st, host));
            Put("freeze.off", st.Freeze());
            Put("freeze.offState", Snap(st, host));
        }

        // ---- 出售 -----------------------------------------------------------------------------------------------------
        {
            var (st, host, pool) = Make();
            var p = st.NewPiece("chess", "c1", KitShared.M("poolCopies", 1.0));
            p["dir"] = "UP";
            st.board.Set("10,4", p);
            var it = st.NewPiece("item", "i1");
            ((List<object>)p["items"]).Add(it);
            st.board.Set("9,4", KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", KitShared.Num(KitShared.Get(p, "uid"))));
            host.log.Clear();
            Put("sell.ok", st.Sell(KitShared.Num(KitShared.Get(p, "uid"))));
            Put("sell.state", Snap(st, host));
            Put("sell.given", new List<object>(pool.given));
            Put("sell.missing", st.Sell(999));
            var item2 = st.NewPiece("item", "i1"); st.hand[0] = item2;
            Put("sell.item", st.Sell(KitShared.Num(KitShared.Get(item2, "uid"))));
            var tok = KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", 1.0);
            st.hand[1] = tok;
            Put("sell.token", st.Sell(KitShared.Num(KitShared.Get(tok, "uid"))));
        }

        // ---- 测试房间排队商店 -----------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make(test: true);
            st._testShopNext = new List<object>
            {
                KitShared.M("kind", "chess", "id", "c1"),
                KitShared.M("kind", "chess", "id", "c2"),
                KitShared.M("kind", "item", "id", "i1"),
            };
            Put("test.consume", st.ConsumeTestShop());
            Put("test.state", Snap(st, host));
            st._testShopNext = new List<object> { KitShared.M("kind", "item", "id", "i1") };
            Put("test.badShape", st.ConsumeTestShop());
            st._testShopNext = new List<object>
            {
                KitShared.M("kind", "item", "id", "c1"),
                KitShared.M("kind", "chess", "id", "c1"),
                KitShared.M("kind", "item", "id", "i1"),
            };
            Put("test.badKind", st.ConsumeTestShop());
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayereconomy." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayereconomy." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayereconomy 对拍 " + n + " 项");
    }
}
