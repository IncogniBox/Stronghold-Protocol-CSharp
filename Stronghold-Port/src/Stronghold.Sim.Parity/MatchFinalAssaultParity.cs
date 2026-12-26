// Stronghold.Sim.Parity / MatchFinalAssaultParity.cs
//
// server/match/finalAssault.js 的对拍（首领场地落位 / 配对 / 共享血池 / 隐秘核心资格 / 接管池）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeFinalGd : IMatchGameData
    {
        public Dictionary<string, object> config, bosses;
        public string difficultyName = "HARD";
        public bool solo;
        public int? hiddenRound = 15;

        public int Difficulty => 3;
        public void Bans(out int core, out int addon) { core = 0; addon = 0; }
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string>();
        public Dictionary<string, object> Bond(string id) => null;
        public List<string> VisibleChess => new List<string>();
        public Dictionary<string, object> Chess(string id) => null;
        public int PoolCopies(string id) => 1;
        public int TierOf(string id) => 1;
        public List<string> ShopItemsByTier(int tier) => new List<string>();
        public Dictionary<string, object> Item(string id) => null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => false;
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> StandIn(string chessId) => null;
        public Dictionary<string, object> Boss(string id) => Json.Get(bosses, id) as Dictionary<string, object>;
        public Dictionary<string, object> Config => config;
        public string DifficultyName => difficultyName;
        public bool IsSolo => solo;
        public int? HiddenRound => hiddenRound;
        public double BossPoolShare(double aliveCount) => MatchFinalAssault.BossPoolShareOf(
            null, Json.Get(config, "bossHpScale") as Dictionary<string, object>, solo, aliveCount);
    }

    static void CompareMatchFinal(string path, string root)
    {
        Dictionary<string, object> Load(string f)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", f)));
        var config = Load("config.json");
        var bosses = Load("bosses.json");
        FakeFinalGd Make(string diff, bool solo, int? hiddenRound) => new FakeFinalGd
        {
            config = config, bosses = bosses, difficultyName = diff, solo = solo, hiddenRound = hiddenRound,
        };
        var gd = Make("HARD", false, 15);
        var gdSolo = Make("FUNNY", true, null);
        var gdSoloHard = Make("HARD", true, 15);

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
        static List<object> D(params double[] xs) => xs.Select(x => (object)x).ToList();
        static object Place(MatchFinalAssault.BossPlacement p)
            => p == null ? null : KitShared.M("row", (double)p.row, "col", (double)p.col, "dir", p.dir);

        Put("consts", MatchFinalAssault.BOSS_HIT_STEPS.Select(x => (object)x).ToList());
        var placements = new List<object>();
        foreach (var row in new[] { 7, 9, 10, 12 })
            foreach (var col in new[] { 2, 6, 17 })
                foreach (var side in new[] { "L", "R" })
                    foreach (var dir in new[] { "RIGHT", "UP", "LEFT" })
                        placements.Add(Place(MatchFinalAssault.BossFieldPlacement(side, row, col, dir)));
        Put("bossFieldPlacement", placements);

        MatchPlayerState Mk(int seat, bool alive = true) => new MatchPlayerState
        {
            playerId = "p" + seat, seat = seat, alive = alive,
        };
        var alive6 = Enumerable.Range(0, 6).Select(s => Mk(s)).ToList();
        List<object> Groups(List<List<MatchPlayerState>> gs)
            => gs.Select(g => (object)g.Select(p => (object)p.playerId).ToList()).ToList();
        Put("pairPlayers", new List<object>
        {
            Groups(MatchFinalAssault.PairPlayers(alive6, Rng.Create(11))),
            Groups(MatchFinalAssault.PairPlayers(alive6, Rng.Create(12))),
            Groups(MatchFinalAssault.PairPlayers(new List<MatchPlayerState> { alive6[0] }, Rng.Create(13))),
            Groups(MatchFinalAssault.PairPlayers(new List<MatchPlayerState> { alive6[0], alive6[1], alive6[2] }, Rng.Create(14))),
            Groups(MatchFinalAssault.PairPlayers(
                new List<MatchPlayerState> { alive6[0], alive6[2], alive6[3], alive6[5] }, Rng.Create(15),
                new List<List<string>> { new List<string> { "p0", "p1" }, new List<string> { "p2", "p3" }, new List<string> { "p4", "p5" } })),
            Groups(MatchFinalAssault.PairPlayers(
                new List<MatchPlayerState> { alive6[4], alive6[5], alive6[0] }, Rng.Create(16),
                new List<List<string>> { new List<string> { "p1", "p2" }, new List<string> { "p4", "p5" } })),
        });

        var bossHp = new List<object>();
        foreach (var id in new[] { "boss_1", "boss_5", "boss_8", "nope" })
            foreach (var cnt in new[] { 1, 2, 4, 8 })
                bossHp.Add(new List<object> { id, gd.DifficultyName, (double)cnt, MatchFinalAssault.BossPoolHp(gd, id, cnt) });
        var diffHp = new List<object>();
        foreach (var d in new[] { "FUNNY", "NORMAL", "HARD", "ABYSS" })
        {
            var g = Make(d, false, 15);
            diffHp.Add(new List<object> { d, MatchFinalAssault.BossPoolHp(g, "boss_1", 4) });
        }
        bossHp.Add(diffHp);
        bossHp.Add(MatchFinalAssault.BossPoolHp(gdSolo, "boss_1", 4));
        Put("bossPoolHp", bossHp);
        Put("bossPoolShare", new List<object>
        {
            new[] { 1, 2, 4, 8 }.Select(n => (object)gd.BossPoolShare(n)).ToList(),
            gdSolo.BossPoolShare(4),
        });

        {
            var log = new List<object>();
            var pool = new MatchFinalAssault.SharedBossPool(1000, (pid, d) => log.Add(new List<object> { pid, d }));
            var o = new List<object> { pool.hp, pool.maxHp };
            o.Add(pool.Damage("p1", 100));
            o.Add(pool.Damage("p2", 200));
            o.Add(pool.Damage("p1", 800));
            o.Add(pool.Damage("p3", 5));
            o.Add(pool.hp);
            o.Add(pool.byPlayer.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList());
            o.Add(log);
            Put("sharedPool", o);
        }

        Put("hiddenEligible", new[]
        {
            new[] { 350.0, 2.0 }, new[] { 351.0, 2.0 }, new[] { 1200.0, 2.0 }, new[] { 1201.0, 2.0 },
            new[] { 5000.0, 1.0 }, new[] { 5000.0, 2.0 }, new[] { 120.0, 2.0 },
        }.Select(x => (object)MatchFinalAssault.HiddenEligible(gd, x[0], x[1])).ToList());
        Put("hiddenEligible.solo", new[]
        {
            new[] { 350.0, 2.0 }, new[] { 351.0, 2.0 }, new[] { 349.0, 2.0 },
        }.Select(x => (object)MatchFinalAssault.HiddenEligible(gdSoloHard, x[0], x[1])).ToList());
        Put("hiddenEligible.funny",
            MatchFinalAssault.HiddenEligible(Make("FUNNY", false, 15), 5000, 5));

        {
            var pool = new MatchFinalAssault.SharedBossPool(1000);
            var credits = new List<object>();
            var cp = new MatchFinalAssault.CreditPool(pool, 300,
                new Dictionary<string, double>(StringComparer.Ordinal) { ["p1"] = 300 },
                (pid, d) => credits.Add(new List<object> { pid, d }));
            var o = new List<object> { cp.Hp, cp.MaxHp };
            o.Add(cp.Damage("p1", 100));
            o.Add(cp.Damage("p1", 300));
            o.Add(cp.Damage("p1", 400));
            o.Add(cp.Damage("p1", 900));
            o.Add(pool.hp);
            o.Add(pool.byPlayer.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList());
            o.Add(credits);
            Put("creditPool", o);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchfinal." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchfinal." + name + "\n  got=" + have + "\n want=" + want);
            n++;
        }
        Console.WriteLine("matchfinal 对拍 " + n + " 项");
    }
}
