// Stronghold.Sim.Parity / MatchBotBuyParity.cs
//
// server/match/bot.js 的购买循环对拍（第 619 批）：buyLoopSteps / maybeFreeze。
// 用**真的** MatchPlayerState（买 / 合成 / 刷新 / 冻结都走原工程），m 只补宿主面。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotBuyLoopItemPool : IItemPool
    {
        public int Need(string id) => 1;
        public double Left(string id) => 9;
        public bool CanGain(string id) => true;
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies) => 0;
    }

    sealed class BotBuyLoopHost : MatchBot.IMatchBotBuyLoopHost, IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public string Phase => "PREP";
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);
        public MatchPool.SharedPool Pool { get; set; }
        public Rng ShopRng { get; set; }
        public int Uid { get; set; }
        uint seed;

        public MatchWaves.WaveBuild Wave { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps)
            => Pool != null
                ? Pool.Entries.Select(kv => new KeyValuePair<string, int>(kv.Key, kv.Value.left))
                : Enumerable.Empty<KeyValuePair<string, int>>();
        public IEnumerable<KeyValuePair<string, (int left, int tier)>> PoolEntries(MatchPlayerState ps)
            => Pool != null
                ? Pool.Entries.Select(kv => new KeyValuePair<string, (int, int)>(kv.Key, (kv.Value.left, kv.Value.tier)))
                : Enumerable.Empty<KeyValuePair<string, (int, int)>>();
        public bool PoolHas(MatchPlayerState ps, string baseId) => Pool != null && Pool.Has(baseId);

        public bool RegistryHas(string id) => true;
        public double RngBots()
        {
            seed = unchecked(seed * 1664525u + 1013904223u);
            return seed / 4294967296.0;
        }

        public void ResetRng() { seed = 12345; Uid = 1000; }

        // —— IMatchHost ——
        public int NextUid() => Uid++;
        public MatchPool.SharedPool MainPool => Pool;
        public IItemPool ItemPool { get; } = new BotBuyLoopItemPool();
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchBotBuy(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"),
            ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"),
            ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"),
            ["garrisons"] = Load("garrisons.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        const string GROUND = "enemy_1000_gopro_2";

        static List<object> Pts(params double[] xs)
        {
            var list = new List<object>();
            for (int i = 0; i + 1 < xs.Length; i += 2)
                list.Add(new List<object> { xs[i], xs[i + 1] });
            return list;
        }

        var wave = new MatchWaves.WaveBuild
        {
            templateId = "w_test",
            routes = new List<object>
            {
                KitShared.M("start", new List<object> { 12.0, 5.0 }, "end", new List<object> { 9.0, 5.0 },
                    "checkpoints", new List<object>(), "motion", "WALK"),
            },
            spawns = new List<object>
            {
                KitShared.M("enemyKey", GROUND, "count", 2.0, "routeIndex", 0.0, "tag", null,
                    "actionIndex", 0.0, "mods", new Dictionary<string, object>(StringComparer.Ordinal)),
            },
        };
        var stage = KitShared.M("groundPaths", KitShared.M("12,5->9,5", Pts(12, 5, 11, 5, 10, 5, 9, 5)),
            "devices", new List<object>());

        var host = new BotBuyLoopHost { Gd = gd, Wave = wave, Stage = stage };

        double uid;
        Dictionary<string, object> Piece(string id)
            => KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>(),
                "dir", "RIGHT");

        MatchPlayerState MkPs(string bandId = null)
        {
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", seat = 0, alive = true, isBot = true,
                shop = KitShared.M("level", 4.0, "upgradePrice", gd.UpgradeBase(4) ?? 0.0,
                    "slots", new List<object>(), "frozen", false, "freeRefreshes", 0.0),
                hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList(),
                temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList(),
            };
            ps.handSize = 10;
            ps.tempSize = 5;
            ps.funds = 10;
            ps.stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["merges"] = 0.0, ["buys"] = 0.0, ["gold"] = 0.0,
            };
            ps.roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["buys"] = 0.0, ["refreshes"] = 0.0, ["spent"] = 0.0,
            };
            ps.layers = new Dictionary<string, double>(StringComparer.Ordinal);
            ps.LoadoutForHook = _ => null;
            ps.DiyRollEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            ps.DiyStockEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            if (bandId != null) ps.bandId = bandId;
            host.Order = new List<MatchPlayerState> { ps };
            return ps;
        }

        Dictionary<string, object> ChessSlot(string id)
            => KitShared.M("kind", "chess", "id", id, "basePrice", gd.ChessPrice(id),
                "frozen", false, "sold", false);
        Dictionary<string, object> ItemSlot(string id)
            => KitShared.M("kind", "item", "id", id, "basePrice", gd.ItemPrice(id),
                "frozen", false, "sold", false);
        static void HandPut(MatchPlayerState ps, Dictionary<string, object> p)
            => ps.hand[ps.hand.FindIndex(x => x == null)] = p;
        void BoardFill(MatchPlayerState ps, int n, string id = "chess_char_1_02_a")
        {
            var keys = new[] { "10,5", "10,6", "10,7", "11,5", "11,6", "11,7", "12,5", "12,6", "12,7", "9,5" };
            for (int i = 0; i < n; i++) ps.board.Set(keys[i], Piece(id));
        }
        void Fresh()
        {
            uid = 1;
            host.ResetRng();
            host.Pool = new MatchPool.SharedPool(gd);
            host.ShopRng = Rng.Create(7);
        }

        static Dictionary<string, object> State(MatchPlayerState ps)
        {
            var slots = KitShared.Get(ps.shop, "slots") as List<object> ?? new List<object>();
            return KitShared.M(
                "funds", ps.funds,
                "hand", ps.hand.Select(p => p == null ? null : (object)new List<object>
                {
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"),
                }).ToList(),
                "temp", ps.temp.Select(p => p == null ? null : (object)new List<object>
                {
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"),
                }).ToList(),
                "board", ps.board.Entries
                    .Select(kv => (object)new List<object>
                    {
                        kv.Key, KitShared.Num(KitShared.Get(kv.Value, "uid")), KitShared.Get(kv.Value, "id"),
                    })
                    .OrderBy(o => (string)((List<object>)o)[0], StringComparer.Ordinal).ToList(),
                "slots", slots.Select(raw =>
                {
                    var s = raw as Dictionary<string, object>;
                    return s == null ? null : (object)new List<object>
                    {
                        KitShared.Get(s, "kind"), KitShared.Get(s, "id"),
                        MatchBoard.Truthy(KitShared.Get(s, "sold")),
                    };
                }).ToList(),
                "frozen", MatchBoard.Truthy(KitShared.Get(ps.shop, "frozen")),
                "offers", (double)ps.offers.Count,
                "buys", KitShared.Num(KitShared.Get(ps.roundStats, "buys")),
                "refreshes", KitShared.Num(KitShared.Get(ps.roundStats, "refreshes")),
                "merges", KitShared.Num(KitShared.Get(ps.stats, "merges")));
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- fill ---------------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            HandPut(ps, Piece("chess_char_3_03_a"));
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_1_03_a"), ChessSlot("chess_char_6_03_a") };
            ps.funds = 10;
            MatchBot.BuyLoop(host, ps, true, 0);
            got["fill"] = State(ps);
        }
        // ---- fullMerge ----------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            BoardFill(ps, 8);
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_char_1_03_a"));
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_1_03_a"), ChessSlot("chess_char_6_03_a") };
            ps.funds = 10;
            MatchBot.BuyLoop(host, ps, false, 0);
            got["fullMerge"] = State(ps);
        }
        // ---- fullUpgrade --------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            BoardFill(ps, 8);
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_1_02_a"), ChessSlot("chess_char_6_03_a") };
            ps.funds = 10;
            MatchBot.BuyLoop(host, ps, false, 0);
            got["fullUpgrade"] = State(ps);
        }
        // ---- reserve / reserveFree ----------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs("band_cannot");
            BoardFill(ps, 8);
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_6_03_a") };
            ps.funds = 6;
            MatchBot.BuyLoop(host, ps, false, 0);
            got["reserve"] = State(ps);
        }
        {
            Fresh();
            var ps = MkPs();
            BoardFill(ps, 8);
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_6_03_a") };
            ps.funds = 6;
            MatchBot.BuyLoop(host, ps, false, 0);
            got["reserveFree"] = State(ps);
        }
        // ---- secondCopy ---------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            BoardFill(ps, 8);
            HandPut(ps, Piece("chess_char_1_03_a"));
            for (int i = 0; i < 7; i++) HandPut(ps, Piece("chess_char_2_02_a"));
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_1_03_a") };
            ps.funds = 10;
            MatchBot.BuyLoop(host, ps, false, 0);
            got["secondCopy"] = State(ps);
        }
        // ---- item ---------------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            ps.board.Set("10,5", Piece("chess_char_1_03_a"));
            ps.shop["slots"] = new List<object> { ItemSlot("chess_item_1_01_e_a") };
            ps.funds = 10;
            MatchBot.BuyLoop(host, ps, false, 0);
            got["item"] = State(ps);
        }
        // ---- refresh ------------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_6_03_a") };
            ps.shop["freeRefreshes"] = 1.0;
            ps.funds = 2;
            MatchBot.BuyLoop(host, ps, false, 1);
            got["refresh"] = State(ps);
        }
        // ---- freeze / nofreeze --------------------------------------------------------------------------------------
        foreach (var (name, funds) in new[] { ("freeze", 1.0), ("nofreeze", 10.0) })
        {
            Fresh();
            var ps = MkPs();
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_char_1_03_a"));
            ps.shop["slots"] = new List<object> { ChessSlot("chess_char_1_03_a") };
            ps.funds = funds;
            MatchBot.MaybeFreeze(host, ps);
            got[name] = State(ps);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotbuy." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotbuy." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotbuy 对拍 " + count + " 项");
    }
}

