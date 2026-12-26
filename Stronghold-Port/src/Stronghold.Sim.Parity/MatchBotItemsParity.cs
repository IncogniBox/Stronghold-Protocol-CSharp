// Stronghold.Sim.Parity / MatchBotItemsParity.cs
//
// server/match/bot.js 的备战装备动作对拍（第 620 批）：useArt / equipItems / makeHandRoom / freeHandSlot / resolveTemp。
// 用**真的** MatchPlayerState，多一层面记录 onArt 的落点。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotItemsItemPool : IItemPool
    {
        public int Need(string id) => 1;
        public double Left(string id) => 9;
        public bool CanGain(string id) => true;
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies) => 0;
    }

    sealed class BotItemsHost : MatchBot.IMatchBotItemsHost, IMatchHost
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

        public Dictionary<string, Dictionary<string, object>> LastResults { get; }
            = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public Dictionary<string, object> LastResult(string playerId)
            => LastResults.TryGetValue(playerId, out var r) ? r : null;
        public void AutoPickPersonalChoice(MatchPlayerState ps, string who) => AutoPick++;

        public readonly List<object> ArtLog = new List<object>();
        public int AutoPick;

        public void DispatchItem(MatchPlayerState ps, Dictionary<string, object> item,
            Dictionary<string, object> holder, string hook, Dictionary<string, object> ev)
        {
            if (hook != "onArt") return;
            ArtLog.Add(KitShared.M(
                "uid", KitShared.Num(KitShared.Get(item, "uid")),
                "row", KitShared.Get(ev, "row"),
                "col", KitShared.Get(ev, "col"),
                "dir", KitShared.Get(ev, "dir"),
                "targets", (KitShared.Get(ev, "targets") as List<object> ?? new List<object>())
                    .Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList()));
        }

        // —— IMatchHost ——
        public int NextUid() => Uid++;
        public MatchPool.SharedPool MainPool => Pool;
        public IItemPool ItemPool { get; } = new BotItemsItemPool();
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchBotItems(string path, string root)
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

        var host = new BotItemsHost { Gd = gd, Wave = wave, Stage = stage };

        double uid;
        Dictionary<string, object> Piece(string id)
            => KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>(), "dir", "RIGHT");
        Dictionary<string, object> ItemPiece(string id)
            => KitShared.M("kind", "item", "id", id, "uid", uid++);

        MatchPlayerState MkPs()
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
            ps.lp = 20;
            ps.stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["itemsEquipped"] = 0.0, ["merges"] = 0.0, ["buys"] = 0.0, ["gold"] = 0.0,
            };
            ps.roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["arts"] = 0.0, ["buys"] = 0.0, ["refreshes"] = 0.0, ["spent"] = 0.0,
            };
            ps.layers = new Dictionary<string, double>(StringComparer.Ordinal);
            ps.LoadoutForHook = _ => null;
            ps.DiyRollEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            ps.DiyStockEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            host.Order = new List<MatchPlayerState> { ps };
            return ps;
        }

        static void HandPut(MatchPlayerState ps, Dictionary<string, object> p)
            => ps.hand[ps.hand.FindIndex(x => x == null)] = p;
        static void TempAt(MatchPlayerState ps, int i, Dictionary<string, object> p)
            => ps.temp[i] = p;

        void Fresh()
        {
            uid = 1;
            host.ResetRng();
            host.Pool = new MatchPool.SharedPool(gd);
            host.ShopRng = Rng.Create(7);
            host.ArtLog.Clear();
            host.AutoPick = 0;
            host.LastResults.Clear();
        }

        Dictionary<string, object> State(MatchPlayerState ps)
        {
            return KitShared.M(
                "board", ps.board.Entries
                    .Select(kv => (object)new List<object>
                    {
                        kv.Key, KitShared.Num(KitShared.Get(kv.Value, "uid")), KitShared.Get(kv.Value, "id"),
                        (KitShared.Get(kv.Value, "items") as List<object> ?? new List<object>())
                            .Select(it => (object)KitShared.Get(it, "id")).ToList(),
                    })
                    .OrderBy(o => (string)((List<object>)o)[0], StringComparer.Ordinal).ToList(),
                "hand", ps.hand.Select(p => p == null ? null : (object)new List<object>
                {
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"),
                }).ToList(),
                "temp", ps.temp.Select(p => p == null ? null : (object)new List<object>
                {
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"),
                }).ToList(),
                "arts", KitShared.Num(KitShared.Get(ps.roundStats, "arts")),
                "equipped", KitShared.Num(KitShared.Get(ps.stats, "itemsEquipped")),
                "artLog", new List<object>(host.ArtLog),
                "autoPick", (double)host.AutoPick);
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- artCopy ------------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            ps.board.Set("10,5", Piece("chess_char_1_03_a"));
            ps.board.Set("11,6", Piece("chess_char_6_03_a"));
            ps.board.Set("12,7", Piece("chess_char_3_03_a"));
            var art = ItemPiece("chess_item_6_02_m");
            HandPut(ps, art);
            MatchBot.UseArt(host, ps, art, MatchBot.BuyContext(host, ps));
            got["artCopy"] = State(ps);
        }
        // ---- bounty gates -------------------------------------------------------------------------------------------
        foreach (var (name, last, lp) in new[]
        {
            ("bountyNotPerfect", KitShared.M("perfect", false, "leaked", new List<object>()), 20.0),
            ("bountyLowLp", KitShared.M("perfect", true, "leaked", new List<object>()), 9.0),
            ("bountyLeaked", KitShared.M("perfect", true, "leaked", new List<object>
                { KitShared.M("counted", true) }), 20.0),
        })
        {
            Fresh();
            var ps = MkPs();
            ps.board.Set("10,5", Piece("chess_char_1_03_a"));
            var art = ItemPiece("chess_item_6_01_m");
            HandPut(ps, art);
            ps.lp = lp;
            host.LastResults["p0"] = (Dictionary<string, object>)last;
            MatchBot.UseArt(host, ps, art, MatchBot.BuyContext(host, ps));
            got[name] = State(ps);
        }
        {
            Fresh();
            var ps = MkPs();
            ps.board.Set("10,5", Piece("chess_char_1_03_a"));
            var art = ItemPiece("chess_item_6_01_m");
            HandPut(ps, art);
            host.LastResults["p0"] = KitShared.M("perfect", true, "leaked", new List<object>
                { KitShared.M("counted", false) });
            MatchBot.UseArt(host, ps, art, MatchBot.BuyContext(host, ps));
            got["bountyOk"] = State(ps);
        }
        // ---- equipItems ---------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            ps.board.Set("10,5", Piece("chess_char_1_03_a"));
            ps.board.Set("11,6", Piece("chess_char_6_03_a"));
            HandPut(ps, ItemPiece("chess_item_6_02_m"));
            HandPut(ps, ItemPiece("chess_item_1_01_e_a"));
            MatchBot.EquipItems(host, ps);
            got["equip"] = State(ps);
        }
        // ---- freeHandSlot -------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            HandPut(ps, ItemPiece("chess_item_6_01_m"));
            for (int i = 0; i < 9; i++) HandPut(ps, Piece("chess_char_2_02_a"));
            got["freeSlotArt"] = KitShared.M("ok", MatchBot.FreeHandSlot(host, ps), "state", State(ps));
        }
        {
            Fresh();
            var ps = MkPs();
            HandPut(ps, Piece("chess_char_1_03_a"));
            for (int i = 0; i < 9; i++) HandPut(ps, Piece("chess_char_1_02_a"));
            got["freeSlotSell"] = KitShared.M("ok", MatchBot.FreeHandSlot(host, ps), "state", State(ps));
        }
        // ---- makeHandRoom -------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            for (int i = 0; i < 10; i++) HandPut(ps, Piece("chess_char_1_02_a"));
            var cell = ItemPiece("chess_item_5_08_e_a");
            TempAt(ps, 4, cell);
            got["roomSell"] = KitShared.M("ok", MatchBot.MakeHandRoom(host, ps, cell), "state", State(ps));
        }
        {
            Fresh();
            var ps = MkPs();
            for (int i = 0; i < 10; i++) HandPut(ps, ItemPiece("chess_item_1_01_e_a"));
            var cell = ItemPiece("chess_item_5_08_e_a");
            TempAt(ps, 4, cell);
            got["roomJunk"] = KitShared.M("ok", MatchBot.MakeHandRoom(host, ps, cell), "state", State(ps));
        }
        // ---- resolveTemp --------------------------------------------------------------------------------------------
        {
            Fresh();
            var ps = MkPs();
            TempAt(ps, 3, Piece("chess_char_1_03_a"));
            TempAt(ps, 4, ItemPiece("chess_item_5_08_e_a"));
            MatchBot.ResolveTemp(host, ps);
            got["tempRoom"] = State(ps);
        }
        {
            Fresh();
            var ps = MkPs();
            for (int i = 0; i < 10; i++) HandPut(ps, Piece("chess_char_1_02_a"));
            TempAt(ps, 3, Piece("chess_char_1_03_a"));
            TempAt(ps, 4, ItemPiece("chess_item_5_08_e_a"));
            MatchBot.ResolveTemp(host, ps);
            got["tempFull"] = State(ps);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotitems." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotitems." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotitems 对拍 " + count + " 项");
    }
}
