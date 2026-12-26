// Stronghold.Sim.Parity / MatchBotRefreshParity.cs
//
// server/match/bot.js 的刷新期望值对拍（第 609 批）：refreshValue。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotRefreshHost : IMatchBotRefreshHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 5;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, (int left, int tier)>> Entries { get; set; }
            = new List<KeyValuePair<string, (int, int)>>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps)
            => Entries.Select(e => new KeyValuePair<string, int>(e.Key, e.Value.left));
        public IEnumerable<KeyValuePair<string, (int left, int tier)>> PoolEntries(MatchPlayerState ps) => Entries;
        public bool PoolHas(MatchPlayerState ps, string baseId) => false;

        // —— fieldModel 的宿主面：空战场 ——
        public MatchWaves.WaveBuild Wave => null;
        public Dictionary<string, object> Stage { get; set; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
    }

    static void CompareMatchBotRefresh(string path, string root)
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

        MatchPlayerState Ps(string id, double level)
            => new MatchPlayerState
            {
                m = new BossHostPlayer(), gd = gd, playerId = id, alive = true,
                shop = KitShared.M("level", level),
            };

        var p0 = Ps("p0", 4);
        var p6 = Ps("p6", 6);

        // context(m, ps) 里 refreshValue 只读这两项（copies / keep 本身已由第 607 批对拍）
        var ctx = new BotBuyContext
        {
            copies = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["chess_char_1_03_a"] = 2,
                ["chess_char_3_03_a"] = 1,
                ["chess_char_2_04_a"] = 1,
                ["chess_char_5_01_a"] = 1,
                ["chess_char_1_12_a"] = 1,
            },
            keep = new HashSet<string>(StringComparer.Ordinal)
            {
                "chess_char_3_03_a", "chess_char_2_04_a",
            },
        };
        var entries = new List<KeyValuePair<string, (int left, int tier)>>
        {
            new KeyValuePair<string, (int, int)>("chess_char_1_03_a", (5, 1)),
            new KeyValuePair<string, (int, int)>("chess_char_3_03_a", (2, 3)),
            new KeyValuePair<string, (int, int)>("chess_char_2_04_a", (0, 2)),
            new KeyValuePair<string, (int, int)>("chess_char_5_01_a", (5, 5)),
            new KeyValuePair<string, (int, int)>("chess_char_9_99_z", (3, 4)),
        };

        var h = new BotRefreshHost { Gd = gd, Entries = entries };

        var got = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["value"] = MatchBot.RefreshValue(h, p0, ctx),
            ["highLevel"] = MatchBot.RefreshValue(h, p6, ctx),
        };
        var zeroHost = new BotRefreshHost
        {
            Gd = gd,
            Entries = new List<KeyValuePair<string, (int left, int tier)>>
            {
                new KeyValuePair<string, (int, int)>("chess_char_1_03_a", (0, 1)),
                new KeyValuePair<string, (int, int)>("chess_char_3_03_a", (2, 5)),
            },
        };
        got["zero"] = MatchBot.RefreshValue(zeroHost, p0, ctx);
        got["empty"] = MatchBot.RefreshValue(new BotRefreshHost { Gd = gd }, p0, ctx);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotrefresh." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotrefresh." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotrefresh 对拍 " + count + " 项");
    }
}
