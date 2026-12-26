// Stronghold.Sim.Parity / MatchBotPlanParity.cs
//
// server/match/bot.js 的布阵规划对拍（第 610 批）：planLayout（Layout 暴露模型 + supportedContact）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotPlanHost : IMatchBotPlanHost, IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public MatchWaves.WaveBuild Wave { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public int Round { get; set; } = 7;
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public List<object> StageRoutes => null;
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;

        uint seed = 12345;
        public void ResetRng() => seed = 12345;
        public double RngBots()
        {
            seed = unchecked(seed * 1664525u + 1013904223u);
            return seed / 4294967296.0;
        }

        // —— IMatchHost ——（空棋盘：buildDeployMap(null) 的开阔布阵图）
        public int NextUid() => 0;
        public string Phase => "";
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchBotPlan(string path, string root)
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

        var host = new BotPlanHost { Gd = gd, Wave = wave, Stage = stage };
        var ps = new MatchPlayerState
        {
            m = host, gd = gd, playerId = "p0", alive = true,
            hand = new List<Dictionary<string, object>>(),
            temp = new List<Dictionary<string, object>>(),
            shop = KitShared.M("level", 4.0),
        };
        ps.LoadoutForHook = _ => null;

        Dictionary<string, object> Piece(string kind, string id, double uid)
            => KitShared.M("kind", kind, "id", id, "uid", uid, "items", new List<object>());

        var pieces = new List<Dictionary<string, object>>
        {
            Piece("chess", "chess_char_1_03_a", 7),
            Piece("chess", "chess_char_3_03_a", 3),
            Piece("token", "token_10015_dusk_drgn", 5),
            Piece("chess", "chess_char_1_06_a", 1),
            Piece("chess", "chess_char_1_02_a", 9),
        };

        static Dictionary<string, object> State(LayoutPlan plan)
        {
            var entries = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in plan.positions) entries[MatchBoard.JsStr(kv.Key)] = kv.Value;
            var dirs = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in plan.DirEntries) dirs[MatchBoard.JsStr(kv.Key)] = kv.Value;
            return KitShared.M("entries", entries, "dirs", dirs);
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- default -----------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            got["default"] = State(MatchBot.PlanLayout(host, ps, pieces));
        }
        // ---- occupied ----------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            var opts = new PlanLayoutOpts
            {
                occupied = new HashSet<string>(StringComparer.Ordinal) { "12,5" },
            };
            got["occupied"] = State(MatchBot.PlanLayout(host, ps, pieces, MatchBot.LAYOUT_PARAMS, opts));
        }
        // ---- variant -----------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            // botPrep 里排练用的是 `{ ...LAYOUT_PARAMS, ...variant }`
            var prms = new Dictionary<string, double>(MatchBot.LAYOUT_PARAMS, StringComparer.Ordinal);
            prms["spread"] = 3;
            prms["secondHold"] = 0.2;
            got["variant"] = State(MatchBot.PlanLayout(host, ps, pieces, prms));
        }
        // ---- planDir -----------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            var plan = MatchBot.PlanLayout(host, ps, pieces);
            got["planDir"] = KitShared.M(
                "planned", plan.DirEntries.Select(kv => (object)new List<object>
                {
                    kv.Key, MatchBot.PlanDir(plan, kv.Key),
                }).ToList(),
                "missing", MatchBot.PlanDir(plan, 999),
                "noPlan", MatchBot.PlanDir(null, 7));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotplan." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotplan." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotplan 对拍 " + count + " 项");
    }
}
