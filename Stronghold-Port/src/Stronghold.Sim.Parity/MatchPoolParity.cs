// Stronghold.Sim.Parity / MatchPoolParity.cs
//
// server/match/pool.js 的对拍：本局禁用抽签、共享棋子池、装备库存与装备偏向。
// gamedata.js 尚未移植 —— 这里用与 tools/dump-matchpool.mjs 逐项对应的假 gd。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakePoolGd : IMatchGameData
    {
        static readonly Dictionary<string, Dictionary<string, object>> BONDS = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["b1"] = KitShared.M("weight", 10.0, "isCore", true),
            ["b2"] = KitShared.M("weight", 8.0, "isCore", true),
            ["b3"] = KitShared.M("weight", 6.0, "isCore", true),
            ["b4"] = KitShared.M("weight", 4.0, "isCore", false),
            ["b5"] = KitShared.M("weight", 2.0, "isCore", false),
            ["b6"] = KitShared.M("weight", 0.0, "isCore", false),
            ["bStatic"] = KitShared.M("weight", 10.0, "isCore", true),
        };
        static readonly Dictionary<string, Dictionary<string, object>> CHESS = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["c1"] = KitShared.M("bonds", KitShared.L("b1")),
            ["c2"] = KitShared.M("bonds", KitShared.L("b2", "b4")),
            ["c3"] = KitShared.M("bonds", KitShared.L("b3")),
            ["c4"] = KitShared.M("bonds", KitShared.L("b5")),
            ["c5"] = KitShared.M("bonds", KitShared.L("b1", "bStatic")),
            ["c6"] = KitShared.M("bonds", KitShared.L()),
            ["c7"] = KitShared.M("bonds", KitShared.L("bStatic")),
            ["c8"] = KitShared.M("bonds", KitShared.L("b6")),
            ["hidden"] = KitShared.M("bonds", KitShared.L("b1")),
        };
        static readonly Dictionary<string, int> COPIES = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["c1"] = 6, ["c2"] = 4, ["c3"] = 3, ["c4"] = 2, ["c5"] = 1, ["c6"] = 2, ["c7"] = 2, ["c8"] = 2,
        };
        static readonly Dictionary<string, int> TIERS = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["c1"] = 1, ["c2"] = 2, ["c3"] = 3, ["c4"] = 4, ["c5"] = 5, ["c6"] = 2, ["c7"] = 3, ["c8"] = 6,
        };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["i1"] = KitShared.M("giveBondId", "b1"),
            ["i2"] = KitShared.M("giveBondId", "b2"),
            ["i3"] = KitShared.M(),
            ["i4"] = KitShared.M("giveBondId", "b4"),
        };
        static readonly Dictionary<string, int?> ITEM_POOL = new Dictionary<string, int?>(StringComparer.Ordinal)
        {
            ["i1"] = 3, ["i2"] = 2, ["i3"] = 5, ["i4"] = null,
        };
        static readonly Dictionary<int, List<string>> ITEM_TIERS = new Dictionary<int, List<string>>
        {
            [1] = new List<string> { "i1", "i2", "i3" },
            [2] = new List<string> { "i2", "i4" },
            [3] = new List<string> { "i4" },
            [4] = new List<string>(),
            [5] = new List<string>(),
            [6] = new List<string>(),
        };
        static readonly List<string> BOND_IDS = new List<string> { "b1", "b2", "b3", "b4", "b5", "b6", "bStatic" };

        public int Difficulty => 3;
        public void Bans(out int core, out int addon) { core = 1; addon = 1; }
        public HashSet<string> ModeInactiveBonds { get; } = new HashSet<string>(StringComparer.Ordinal) { "bStatic" };
        public List<string> BondIds => BOND_IDS;
        public Dictionary<string, object> Bond(string id) => id != null && BONDS.TryGetValue(id, out var b) ? b : null;
        public List<string> VisibleChess { get; } = new List<string> { "c1", "c2", "c3", "c4", "c5", "c6", "c7", "c8" };
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : null;
        public int PoolCopies(string id) => id != null && COPIES.TryGetValue(id, out var n) ? n : 0;
        public int TierOf(string id) => id != null && TIERS.TryGetValue(id, out var t) ? t : 1;
        public List<string> ShopItemsByTier(int tier) => ITEM_TIERS.TryGetValue(tier, out var l) ? l : new List<string>();
        public Dictionary<string, object> Item(string id) => id != null && ITEMS.TryGetValue(id, out var i) ? i : null;
        public int? ItemPoolCopies(string id)
        {
            var baseId = BaseIdOf(id);
            return baseId != null && ITEM_POOL.TryGetValue(baseId, out var n) ? n : null;
        }
        public bool IsGolden(string id) => id != null && (id.EndsWith("_b", StringComparison.Ordinal));
        public string BaseIdOf(string id) => id == null ? null : System.Text.RegularExpressions.Regex.Replace(id, "_[ab]$", "");
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => null;
        public Dictionary<string, object> StandIn(string chessId) => null;
    }

    sealed class FakePoolStock : IMatchItemStock
    {
        public bool CanGain(string id) => id != "i3";
        public string Pick(Rng rng, List<string> list) => list[(int)Math.Floor(rng.Next() * list.Count)];
    }

    sealed class FakePoolOwner : IMatchOwner
    {
        public List<Dictionary<string, object>> hand, temp, board;
        public IEnumerable<Dictionary<string, object>> Hand => hand;
        public IEnumerable<Dictionary<string, object>> Temp => temp;
        public IEnumerable<Dictionary<string, object>> BoardPieces => board;
    }

    static void CompareMatchPool(string root, string path)
    {
        var gd = new FakePoolGd();
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> Bools(IEnumerable<bool> xs) => xs.Select(x => (object)x).ToList();

        DisabledBonds Draw(double seed) => MatchPool.DrawDisabledBonds(gd, Rng.Create(seed));

        foreach (var seed in new[] { 1.0, 7.0, 42.0 })
        {
            var d = Draw(seed);
            Put("bans." + (int)seed, KitShared.M(
                "drawn", d.drawn.Cast<object>().ToList(),
                "staticOff", d.staticOff.Cast<object>().ToList(),
                "banned", d.banned.Cast<object>().ToList()));
        }

        MatchPool.SharedPool Mk() => new MatchPool.SharedPool(gd, new[] { "c8" });
        var pool = Mk();
        Put("pool.banned", pool.banned.Cast<object>().ToList());
        Put("pool.has", Bools(new[] { "c1", "c5", "c8", "zz" }.Select(pool.Has)));
        Put("pool.cap", new[] { "c1", "c2", "c5", "c8" }.Select(id => (object)(double)pool.Cap(id)).ToList());
        Put("pool.left0", new[] { "c1", "c2", "c5" }.Select(id => (object)(double)pool.Left(id)).ToList());
        Put("pool.take", new object[]
        {
            (double)pool.Take("c1", 2), (double)pool.Take("c2", 9), (double)pool.Take("c5", 2),
            (double)pool.Take("c8"), (double)pool.Take("c1", 0),
        }.ToList());
        Put("pool.left1", new[] { "c1", "c2", "c5" }.Select(id => (object)(double)pool.Left(id)).ToList());
        Put("pool.takeOverdraw", new object[] { (double)pool.Take("c1", 9, true), (double)pool.Left("c1") }.ToList());
        Put("pool.give", new object[]
        {
            (double)pool.Give("c1", 99), (double)pool.Give("c5", 1), (double)pool.Give("zz", 1),
            (double)pool.Left("c1"), (double)pool.Left("c5"),
        }.ToList());
        Put("pool.snapshot", pool.Snapshot().ToDictionary(kv => kv.Key, kv => (object)(double)kv.Value, StringComparer.Ordinal));
        Put("pool.totalLeft", (double)pool.TotalLeft());
        Put("pool.tierShares", pool.TierShares(6).ToDictionary(kv => ((int)kv.Key).ToString(), kv => (object)kv.Value, StringComparer.Ordinal));
        Put("pool.tierShares3", pool.TierShares(3).ToDictionary(kv => ((int)kv.Key).ToString(), kv => (object)kv.Value, StringComparer.Ordinal));

        foreach (var seed in new[] { 1.0, 7.0, 42.0 })
        {
            var p = new MatchPool.SharedPool(gd);
            var a = p.Roll(Rng.Create(seed));
            var b = p.Roll(Rng.Create(seed), new MatchPool.SharedPool.RollOpts { maxTier = 3 });
            Put("pool.roll." + (int)seed, new List<object> { a, b });
        }
        {
            var p = new MatchPool.SharedPool(gd);
            Put("pool.roll.tier", p.Roll(Rng.Create(3), new MatchPool.SharedPool.RollOpts { tier = 3 }));
            Put("pool.roll.filter", p.Roll(Rng.Create(4),
                new MatchPool.SharedPool.RollOpts { filter = (id, e) => id != "c1" }));
            Put("pool.roll.extra", p.Roll(Rng.Create(5), new MatchPool.SharedPool.RollOpts
            {
                extra = new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>
                {
                    new KeyValuePair<string, MatchPool.SharedPool.Entry>("x1",
                        new MatchPool.SharedPool.Entry { left = 100, tier = 2 }),
                },
            }));
            Put("pool.roll.ignore", p.Roll(Rng.Create(7), new MatchPool.SharedPool.RollOpts { ignoreCounts = true }));
        }
        {
            var p = new MatchPool.SharedPool(gd);
            p.Take("c1", 6);
            p.Take("c2", 4);
            Put("pool.roll.empty", p.Roll(Rng.Create(1)));
        }

        var stock = new FakePoolStock();
        foreach (var seed in new[] { 1.0, 7.0, 42.0 })
        {
            var p = new MatchPool.SharedPool(gd);
            var a = p.RollItem(Rng.Create(seed), 6);
            var b = p.RollItem(Rng.Create(seed), 6, stock);
            Put("item.roll." + (int)seed, new List<object> { a, b });
        }
        {
            var p = new MatchPool.SharedPool(gd);
            Put("item.bias", p.RollItem(Rng.Create(2), 6, null, new HashSet<string>(StringComparer.Ordinal) { "b1" }));
            Put("item.biasEmpty", p.RollItem(Rng.Create(2), 6, null, new HashSet<string>()));
            Put("item.biasStock", p.RollItem(Rng.Create(2), 6, stock, new HashSet<string>(StringComparer.Ordinal) { "b4" }));
        }

        // 装备库存
        Func<IEnumerable<IMatchOwner>> players = () => new IMatchOwner[]
        {
            new FakePoolOwner
            {
                hand = new List<Dictionary<string, object>>
                {
                    KitShared.M("kind", "item", "id", "i1_b"), KitShared.M("kind", "chess", "id", "c1"),
                },
                temp = new List<Dictionary<string, object>> { KitShared.M("kind", "item", "id", "i2") },
                board = new List<Dictionary<string, object>>
                {
                    KitShared.M("kind", "chess", "items", KitShared.L(KitShared.M("id", "i1"))),
                },
            },
            new FakePoolOwner
            {
                hand = new List<Dictionary<string, object>> { KitShared.M("kind", "item", "id", "i4") },
                temp = new List<Dictionary<string, object>>(),
                board = new List<Dictionary<string, object>> { KitShared.M("kind", "item", "id", "i2_b") },
            },
        };
        var ipool = new MatchPool.SharedItemPool(gd, players);
        Put("stock.held", new[] { "i1", "i2", "i3", "i4" }.Select(id => (object)(double)ipool.Held(id)).ToList());
        Put("stock.cap", new[] { "i1", "i2", "i3", "i4" }
            .Select(id => (object)(ipool.Cap(id) == null ? null : (object)(double)ipool.Cap(id).Value)).ToList());
        Put("stock.need", new[] { "i1", "i2_b" }.Select(id => (object)(double)ipool.Need(id)).ToList());
        Put("stock.rawLeft", new[] { "i1", "i2", "i3", "i4" }.Select(id => (object)ipool.RawLeft(id)).ToList());
        Put("stock.left", new[] { "i1", "i2", "i3", "i4" }.Select(id => (object)ipool.Left(id)).ToList());
        Put("stock.canGain", Bools(new[] { "i1", "i2", "i3", "i4" }.Select(ipool.CanGain)));
        Put("stock.owe", new object[]
        {
            (double)ipool.Owe("i1", 2), (double)ipool.Owe("i1_b", 1),
            (double)ipool.Owe("i3", 5), (double)ipool.Owe("i1", 0),
        }.ToList());
        Put("stock.debt", new[] { "i1", "i3" }.Select(id => (object)(double)ipool.DebtOf(id)).ToList());
        Put("stock.repay", new object[]
        {
            (double)ipool.Repay("i1", 10), (double)ipool.Repay("i1", 1), (double)ipool.Repay("i3", 1),
        }.ToList());
        Put("stock.debt2", new[] { "i1", "i3" }.Select(id => (object)(double)ipool.DebtOf(id)).ToList());
        foreach (var seed in new[] { 1.0, 7.0 })
            Put("stock.pick." + (int)seed, ipool.Pick(Rng.Create(seed), new[] { "i1", "i2", "i3", "i2" }));
        Put("stock.pickWeight", ipool.Pick(Rng.Create(3), new[] { "i1", "i2" },
            new Dictionary<string, double> { ["i1"] = 10, ["i2"] = 0 }));
        Put("stock.pickEmpty", ipool.Pick(Rng.Create(4), Array.Empty<string>()));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchpool." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchpool." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchpool 对拍 " + n + " 项");
    }
}
