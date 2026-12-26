// Stronghold.Sim.Parity / MatchBotPagerParity.cs
//
// §37.69 杰西卡 → 谢拉格：`botBandWeights(m, ps).forced`（= pagerPick 强制的策略）对拍（第 724q 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotPagerHost : IMatchBotPickHost
    {
        public IMatchGameData Gd { get; set; }
        public bool IsSolo { get; set; } = true;
        public string Difficulty { get; set; } = "ABYSS";
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public IEnumerable<MatchPlayerState> OrderPlayers => Array.Empty<MatchPlayerState>();
        public bool BandPicked(string playerId) => false;
        public List<MatchPlayerState> AlivePlayers() => new List<MatchPlayerState>();
        public double RngBots() => 0.5;
        public bool BondPlayable(string bondId) => true;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
    }

    static void CompareMatchBotPager(string path, string root)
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
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var kj = new[]
        {
            "chess_char_1_02_a", "chess_char_2_03_a", "chess_char_2_05_a",
            "chess_char_3_11_a", "chess_char_3_14_a", "chess_char_4_03_a",
        };
        List<KeyValuePair<string, int>> Pool(IEnumerable<string> ids)
            => ids.Select(id => new KeyValuePair<string, int>(id, 9)).ToList();

        MatchPlayerState Ps(string bandId = "band_jesica", bool isBot = true, bool autoplay = false)
            => new MatchPlayerState
            {
                m = new BossHostPlayer(), playerId = "p0", alive = true, isBot = isBot, autoplay = autoplay,
                bandId = bandId, shop = KitShared.M("level", 4.0),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
        BotPagerHost Host(bool solo = true, string difficulty = "ABYSS", IEnumerable<string> pool = null)
            => new BotPagerHost
            {
                Gd = gd, IsSolo = solo, Difficulty = difficulty,
                Pool = Pool(pool ?? kj),
            };

        var got = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["forced"] = MatchBot.ForcedBand(Host(), Ps()),
            ["short"] = MatchBot.ForcedBand(Host(pool: kj.Take(5)), Ps()),
            ["coop"] = MatchBot.ForcedBand(Host(solo: false), Ps()),
            ["hard"] = MatchBot.ForcedBand(Host(difficulty: "HARD"), Ps()),
            ["human"] = MatchBot.ForcedBand(Host(), Ps(isBot: false)),
            ["autoplay"] = MatchBot.ForcedBand(Host(), Ps(autoplay: true)),
            ["otherBand"] = MatchBot.ForcedBand(Host(), Ps(bandId: "band_bldsk")),
        };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").ValueKind == JsonValueKind.Null ? null : item.GetProperty("want").GetString();
            object g = got.TryGetValue(name, out var v) ? v : "<missing>";
            string have = g as string;
            if (!Equals(have, want))
                Fail("matchbotpager." + name + "\n  got=" + (have ?? "null") + "\n want=" + (want ?? "null"));
            count++;
        }
        Console.WriteLine("matchbotpager 对拍 " + count + " 项");
    }
}
