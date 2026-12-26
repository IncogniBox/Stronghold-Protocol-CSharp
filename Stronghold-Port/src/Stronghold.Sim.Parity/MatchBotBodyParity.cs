// Stronghold.Sim.Parity / MatchBotBodyParity.cs
//
// 上游 0.4 `server/match/bot.js` §37.61 / §37.64 身体模型对拍：`fieldModel(m, ps, true)` 的 lead 身体格与十字打击范围。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BodyFieldHost : IMatchBotFieldHost
    {
        public IMatchGameData Gd { get; set; }
        public MatchWaves.WaveBuild Wave => null;
        public Dictionary<string, object> Stage { get; set; }
        public int Round { get; set; }
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotModel CachedPathBody { get; set; }
        public string CachedPathBodyKey { get; set; }
        public MatchBotBossWave BossWave { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => BossWave;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
    }

    static void CompareMatchBotBody(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var raw = new Dictionary<string, object>(StringComparer.Ordinal)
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
        var gd = new MatchGameData(raw, "mode_multi_hard");

        MatchBotBossWave BossWave(string enemyKey, string side) => new MatchBotBossWave
        {
            side = side,
            wave = new MatchWaves.WaveBuild
            {
                templateId = "w_boss",
                routes = new List<object>
                {
                    KitShared.M("start", new List<object> { 5.0, 5.0 },
                        "end", new List<object> { 2.0, 5.0 },
                        "checkpoints", new List<object>(), "motion", "WALK"),
                },
                spawns = new List<object>
                {
                    KitShared.M("enemyKey", enemyKey, "count", 1.0, "routeIndex", 0.0,
                        "tag", "boss", "actionIndex", 0.0,
                        "mods", new Dictionary<string, object>(StringComparer.Ordinal)),
                },
            },
        };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Report(string name, MatchBotBossWave boss)
        {
            var host = new BodyFieldHost
            {
                Gd = gd,
                Stage = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["devices"] = new List<object>(),
                },
                Round = gd.BossRound,
                BossWave = boss,
            };
            var model = MatchBot.Field(host, new MatchPlayerState(), true);
            var lead = model.lead;
            got[name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tiles"] = lead?.tiles == null ? null
                    : lead.tiles.OrderBy(x => x, StringComparer.Ordinal).Select(x => (object)x).ToList(),
                ["strike"] = lead?.strike == null ? null
                    : lead.strike.OrderBy(x => x, StringComparer.Ordinal).Select(x => (object)x).ToList(),
                ["routes"] = model.routes.Select(r => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["n"] = r.n, ["fly"] = r.fly,
                    ["tiles"] = r.tiles.Cast<object>().ToList(),
                    ["dwell"] = r.dwell, ["lead"] = r.lead,
                }).ToList(),
                ["flyTotal"] = model.flyTotal,
            };
        }
        Report("left", BossWave("enemy_9013_acstmk", "L"));
        Report("strike", BossWave("enemy_9032_aclionk", "L"));
        Report("rightStrike", BossWave("enemy_9032_aclionk", "R"));
        Report("normalLeader", BossWave("enemy_1000_gopro_2", "L"));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            string have = got.TryGetValue(name, out var v) ? Canon(v) : "<missing>";
            if (have != want) Fail("matchbotbody." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotbody 对拍 " + count + " 项");
    }
}
