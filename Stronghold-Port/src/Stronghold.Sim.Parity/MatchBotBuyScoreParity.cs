// Stronghold.Sim.Parity / MatchBotBuyScoreParity.cs
//
// server/match/bot.js 的买分对拍（第 607 批）：keeperBases / roles / bondValue / power / traitsOf /
// copyCounts / context / buyScoreOf。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotBuyHost : IMatchBotBuyHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 5;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public HashSet<string> PoolHasSet { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => PoolHasSet.Contains(baseId);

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

    static void CompareMatchBotBuyScore(string path, string root)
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

        double uid = 1;
        MatchPlayerState Ps(string id)
        {
            var ps = new MatchPlayerState
            {
                m = new BossHostPlayer(), gd = gd, playerId = id, alive = true,
                shop = KitShared.M("level", 4.0),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
            return ps;
        }
        Dictionary<string, object> Piece(string id) => KitShared.M("kind", "chess", "id", id, "uid", uid++);

        var p0 = Ps("p0");
        p0.hand.AddRange(new[]
        {
            Piece("chess_char_1_03_a"), Piece("chess_char_1_03_a"),
            Piece("chess_char_2_04_a"), Piece("chess_char_3_03_a"),
        });
        var p1 = Ps("p1");
        p1.bandId = "band_paganini";

        var h = new BotBuyHost
        {
            Gd = gd, Round = 5, Order = new List<MatchPlayerState> { p0, p1 },
            Pool = new List<KeyValuePair<string, int>>
            {
                new KeyValuePair<string, int>("chess_char_1_02_a", 4),
                new KeyValuePair<string, int>("chess_char_2_02_a", 3),
                new KeyValuePair<string, int>("chess_char_3_08_a", 2),
                new KeyValuePair<string, int>("chess_char_5_01_a", 5),
                new KeyValuePair<string, int>("chess_char_3_04_a", 5),
            },
        };
        h.PoolHasSet.Add("chess_char_5_01_a");

        var ids = new[]
        {
            "chess_char_1_03_a", "chess_char_2_04_a", "chess_char_1_02_a",
            "chess_char_2_02_a", "chess_char_3_08_a", "chess_char_5_01_a",
        };
        var scores = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var id in ids) scores[id] = MatchBot.BuyScoreOf(h, p0, id);

        var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["scores"] = scores };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotbuyscore." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotbuyscore." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotbuyscore 对拍 " + count + " 项");
    }
}
