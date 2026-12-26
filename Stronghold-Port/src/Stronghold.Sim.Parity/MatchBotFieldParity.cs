// Stronghold.Sim.Parity / MatchBotFieldParity.cs
//
// server/match/bot.js 的战场路线模型对拍（第 605 批）：fieldModel / airflowOf。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotFieldHost : IMatchBotFieldHost
    {
        public IMatchGameData Gd { get; set; }
        public MatchWaves.WaveBuild Wave { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public int Round { get; set; } = 7;
        public string StageId { get; set; } = "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave Boss { get; set; }
        public string Side { get; set; }
        public string FieldName { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => Boss;
        public string NormalSideOf(MatchPlayerState ps) => Side;
        public string DeployFieldOf(MatchPlayerState ps) => FieldName;
        public List<object> StageRoutes => null;
    }

    static void CompareMatchBotField(string path, string root)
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
        const string GROUND = "enemy_1000_gopro_2";
        const string FLY = "enemy_1005_yokai";

        static List<object> Pts(params double[] xs)
        {
            var list = new List<object>();
            for (int i = 0; i + 1 < xs.Length; i += 2)
                list.Add(new List<object> { xs[i], xs[i + 1] });
            return list;
        }

        static Dictionary<string, object> Route(double r0, double c0, double r1, double c1, string motion)
            => KitShared.M("start", new List<object> { r0, c0 }, "end", new List<object> { r1, c1 },
                "checkpoints", new List<object>(), "motion", motion);

        static Dictionary<string, object> Spawn(string key, double count, double routeIndex, string tag,
            object mods)
            => KitShared.M("enemyKey", key, "count", count, "routeIndex", routeIndex, "tag", tag,
                "actionIndex", 0.0, "mods", mods ?? new Dictionary<string, object>(StringComparer.Ordinal));

        var gpaths = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["12,5->9,5"] = Pts(12, 5, 11, 5, 10, 5, 9, 5),
            ["12,7->9,7"] = Pts(12, 7, 11, 7, 10, 7, 9, 7),
        };

        var normalWave = new MatchWaves.WaveBuild
        {
            templateId = "w_test",
            routes = new List<object>
            {
                Route(12, 5, 9, 5, "WALK"),
                Route(12, 7, 9, 7, "FLY"),
            },
            spawns = new List<object>
            {
                Spawn(GROUND, 2, 0, null, KitShared.M("hpMul", 1.5)),
                Spawn(FLY, 3, 1, null, null),
                Spawn(GROUND, 9, 0, "part", null),
            },
        };

        BotFieldHost MkHost(MatchWaves.WaveBuild wave = null, Dictionary<string, object> stage = null)
            => new BotFieldHost { Gd = gd, Wave = wave, Stage = stage };

        Dictionary<string, object> State(BotFieldHost h, MatchBotModel model)
        {
            var routes = model.routes.Select(r => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["n"] = r.n, ["fly"] = r.fly, ["tiles"] = r.tiles.Cast<object>().ToList(),
                ["tileTime"] = r.tileTime, ["hp"] = r.hp, ["dwell"] = r.dwell,
            }).ToList();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = h.CachedPathKey,
                ["routes"] = routes,
                ["index"] = model.index.ToDictionary(kv => kv.Key,
                    kv => (object)kv.Value.Select(p => (object)new List<object>
                    { (double)p[0], (double)p[1] }).ToList(), StringComparer.Ordinal),
                ["ground"] = model.ground.ToDictionary(kv => kv.Key,
                    kv => (object)KitShared.M("flow", kv.Value.flow, "prog", kv.Value.prog), StringComparer.Ordinal),
                ["flyTotal"] = model.flyTotal,
                ["airflow"] = model.airflow.ToDictionary(kv => kv.Key,
                    kv => (object)KitShared.M("dir", kv.Value.dir, "bb", kv.Value.bb), StringComparer.Ordinal),
                ["armor"] = model.armor.Select(a => (object)KitShared.M(
                    "def", a.def, "res", a.res, "w", a.w)).ToList(),
                ["cachedKey"] = h.CachedPathKey,
            };
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- normal ------------------------------------------------------------------------------------------------
        {
            var h = MkHost(normalWave, KitShared.M("groundPaths", gpaths, "devices", new List<object>()));
            var model = MatchBot.Field(h, null);
            got["normal"] = State(h, model);
        }
        // ---- cache -------------------------------------------------------------------------------------------------
        {
            var h = MkHost(normalWave, KitShared.M("groundPaths", gpaths, "devices", new List<object>()));
            var first = MatchBot.Field(h, null);
            var second = MatchBot.Field(h, null);
            got["cache"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["firstKey"] = h.CachedPathKey,
                ["cachedKey"] = h.CachedPathKey,
                ["sameCount"] = first.routes.Count == second.routes.Count,
                ["routesAfter"] = (double)h.CachedPath.routes.Count,
            };
        }
        // ---- bossL -------------------------------------------------------------------------------------------------
        {
            var bossWave = new MatchWaves.WaveBuild
            {
                templateId = "w_boss",
                routes = new List<object> { Route(5, 5, 2, 5, "WALK") },
                spawns = new List<object> { Spawn(GROUND, 1, 0, "boss", null) },
            };
            var h = MkHost(null, KitShared.M("devices", new List<object>()));
            h.Boss = new MatchBotBossWave { wave = bossWave, side = "L" };
            var model = MatchBot.Field(h, null);
            got["bossL"] = State(h, model);
        }
        // ---- bossR -------------------------------------------------------------------------------------------------
        {
            var bossWave = new MatchWaves.WaveBuild
            {
                templateId = "w_boss",
                routes = new List<object> { Route(5, 15, 2, 15, "WALK") },
                spawns = new List<object> { Spawn(GROUND, 1, 0, "boss", null) },
            };
            var h = MkHost(null, KitShared.M("devices", new List<object>()));
            h.Boss = new MatchBotBossWave { wave = bossWave, side = "R" };
            var model = MatchBot.Field(h, null);
            got["bossR"] = State(h, model);
        }
        // ---- fallback ----------------------------------------------------------------------------------------------
        {
            var wave = new MatchWaves.WaveBuild
            {
                templateId = "w_off",
                routes = new List<object>
                {
                    Route(20, 30, 20, 31, "WALK"),
                    Route(20, 31, 20, 32, "FLY"),
                },
                spawns = new List<object>
                {
                    Spawn(GROUND, 1, 0, null, null),
                    Spawn(FLY, 1, 1, null, null),
                },
            };
            var h = MkHost(wave, KitShared.M("groundPaths", gpaths, "devices", new List<object>()));
            got["fallback"] = State(h, MatchBot.Field(h, null));
        }
        // ---- airflow -----------------------------------------------------------------------------------------------
        {
            var stage = KitShared.M("groundPaths", gpaths, "devices", new List<object>
            {
                KitShared.M("role", "blower", "active", true, "dir", "RIGHT",
                    "skill", KitShared.M("bb", KitShared.M("blower_s_character[equal].atk", 0.2)),
                    "rangeTiles", Pts(11, 5, 12, 6)),
                KitShared.M("role", "blower", "active", false, "dir", "UP",
                    "skill", KitShared.M("bb", new Dictionary<string, object>(StringComparer.Ordinal)),
                    "rangeTiles", Pts(10, 5)),
                KitShared.M("role", "crate", "active", true, "dir", "UP", "rangeTiles", Pts(9, 5)),
            });
            var h = MkHost(normalWave, stage);
            got["airflow"] = State(h, MatchBot.Field(h, null));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotfield." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotfield." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotfield 对拍 " + count + " 项");
    }
}
