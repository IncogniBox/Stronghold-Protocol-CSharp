// Stronghold.Sim.Parity / MatchBotItemParity.cs
//
// server/match/bot.js 的装备目标对拍（第 617 批）：itemTarget。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotItemHost : IMatchBotBuyHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public HashSet<string> PoolHasSet { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => PoolHasSet.Contains(baseId);

        public MatchWaves.WaveBuild Wave => null;
        public Dictionary<string, object> Stage => new Dictionary<string, object>(StringComparer.Ordinal);
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
    }

    static void CompareMatchBotItem(string path, string root)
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
        var host = new BotItemHost
        {
            Gd = gd,
            Pool = new List<KeyValuePair<string, int>>
            {
                new KeyValuePair<string, int>("chess_char_1_02_a", 5),
                new KeyValuePair<string, int>("chess_char_2_08_a", 0),
            },
        };
        host.PoolHasSet.Add("chess_char_2_08_a");

        double uid;
        Dictionary<string, object> Piece(string id, Dictionary<string, object> over = null)
        {
            var p = KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>());
            if (over != null) foreach (var kv in over) p[kv.Key] = kv.Value;
            return p;
        }

        uid = 1;
        var p0 = new MatchPlayerState
        {
            m = new BossHostPlayer(), gd = gd, playerId = "p0", alive = true,
            shop = KitShared.M("level", 4.0),
            hand = new List<Dictionary<string, object>>(),
            temp = new List<Dictionary<string, object>>(),
        };
        p0.LoadoutForHook = _ => null;
        p0.board.Set("12,4", Piece("chess_char_1_03_a",
            KitShared.M("items", new List<object> { KitShared.M("id", "chess_item_1_01_e_a") })));
        p0.board.Set("11,5", Piece("chess_char_3_03_a"));
        p0.board.Set("10,6", Piece("chess_char_2_02_a"));
        p0.board.Set("9,7", Piece("chess_char_3_08_a"));
        p0.hand.Add(Piece("chess_char_2_04_a"));
        p0.hand.Add(Piece("chess_char_1_02_a"));
        p0.hand.Add(Piece("chess_char_1_02_a"));
        p0.hand.Add(Piece("chess_char_2_08_a"));
        p0.hand.Add(Piece("chess_char_2_08_a"));
        p0.hand.Add(Piece("chess_char_1_03_b"));
        p0.bonds["yanShip"] = KitShared.M("count", 3.0, "active", true);
        host.Order = new List<MatchPlayerState> { p0 };

        var ctx = new BotBuyContext
        {
            ps = p0, focus = "yanShip", second = null,
            copies = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["chess_char_1_02_a"] = 2,
                ["chess_char_2_08_a"] = 2,
            },
            roles = new BotRoles { blockers = 1, antiAir = 1, healers = 1, total = 4 },
            fly = 0, model = null,
        };

        var ids = new[]
        {
            "chess_item_5_04_e_a", "chess_item_5_05_e_a", "chess_item_5_06_e_a", "chess_item_5_08_e_a",
            "chess_item_1_04_e_a", "chess_item_6_03_e_a", "chess_item_3_09_e_a", "chess_item_1_01_e_a",
            "chess_item_1_03_e_a", "no_such_item",
        };
        var outv = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var item = KitShared.M("id", id, "uid", 999.0);
            var target = MatchBot.ItemTarget(host, p0, item, ctx);
            outv[id] = target != null ? (object)KitShared.Num(KitShared.Get(target, "uid")) : null;
        }
        var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["itemTarget"] = outv };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotitem." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotitem." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotitem 对拍 " + count + " 项");
    }
}
