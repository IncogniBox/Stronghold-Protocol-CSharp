// Stronghold.Sim.Parity / MatchViewEnemiesParity.cs
//
// server/match/match/infra.js 的分场助手（bossGroupOf / bossAreaOf / bossAreaRectOf / bossAreaMidOf / normalSideOf）
// 与 views.js 的 nextEnemiesFor 对拍。夹具地图与 tools/dump-matchviewsenemies.mjs 逐项一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeStagePlayer : IMatchViewSeatPlayer
    {
        public string PlayerId { get; set; }
        public int Seat { get; set; }
        public bool Alive { get; set; } = true;
        public List<Dictionary<string, object>> Bounties { get; set; } = new List<Dictionary<string, object>>();
    }

    sealed class FakeStageHost : IMatchViewStageHost
    {
        public IMatchGameData Gd { get; set; }
        public string StageId { get; set; }
        public bool IsSolo { get; set; }
        public int Round { get; set; }
        public List<MatchBossWaveGroup> BossWaves { get; set; }
        public MatchWaves.WaveBuild Wave { get; set; }
        public List<object> DevExtraEnemies { get; set; }
        public List<IMatchViewSeatPlayer> AlivePlayers { get; set; }
    }

    static Dictionary<string, object> DualStage()
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = "stage_dual",
            ["size"] = D(19, 21),
            ["layout"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["deployRects"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bossLeft"] = D(1, 5, 2, 10),
                    ["bossRight"] = D(1, 5, 10, 18),
                    ["normalLeft"] = D(2, 10, 2, 10),
                    ["normalRight"] = D(2, 10, 10, 18),
                },
            },
        };

    static Dictionary<string, object> AreaStage()
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = "stage_areas",
            ["size"] = D(45, 60),
            ["routes"] = new List<object>
            {
                WaveRoute("WALK", new double[] { 10, 3 }, new double[] { 10, 8 }),
                WaveRoute("WALK", new double[] { 25, 3 }, new double[] { 25, 8 }),
                WaveRoute("WALK", new double[] { 40, 30 }, new double[] { 35, 30 }),
            },
            ["layout"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bossAreas"] = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["battle"] = D(6, 15, 0, 20), ["prep"] = D(5, 15, 0, 20),
                        ["deploy"] = new List<object> { D(7, 14, 1, 9), D(7, 14, 11, 19) },
                    },
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["battle"] = D(20, 29, 0, 20), ["prep"] = D(19, 29, 0, 20),
                        ["deploy"] = new List<object> { D(21, 28, 1, 9), D(21, 28, 11, 19) },
                    },
                },
            },
        };

    static void CompareMatchViewEnemies(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var (own, bossOnly) = FixtureStages();
        var stages = Load("stages.json");
        stages["stage_fixture"] = own;
        stages["stage_boss_only"] = bossOnly;
        stages["stage_dual"] = DualStage();
        stages["stage_areas"] = AreaStage();
        var gd = new FakeWavesGd
        {
            enemies = Load("enemies.json"),
            stages = stages,
            waves = Load("waves.json"),
            factions = Load("factions.json"),
            config = Load("config.json"),
            bosses = Load("bosses.json"),
        };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        int ci = 0;
        foreach (var c in ((List<object>)P["cases"]).Cast<Dictionary<string, object>>())
        {
            string stageId = c["stageId"] as string;
            var host = new FakeStageHost
            {
                Gd = gd,
                StageId = stageId,
                IsSolo = c.TryGetValue("isSolo", out var iso) && iso is bool ib && ib,
                Round = c.TryGetValue("round", out var rd) ? (int)Json.Num(rd) : 5,
                DevExtraEnemies = c.TryGetValue("dev", out var dv) ? dv as List<object> : null,
            };
            if (c.TryGetValue("spawns", out var sp) && sp is List<object> spl)
                host.Wave = new MatchWaves.WaveBuild { spawns = spl };
            if (c.TryGetValue("bossWaves", out var bw) && bw is List<object> bwl)
                host.BossWaves = bwl.Cast<Dictionary<string, object>>().Select(g => new MatchBossWaveGroup
                {
                    Wave = new MatchWaves.WaveBuild { spawns = g["spawns"] as List<object> ?? new List<object>() },
                    Players = (g["players"] as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                }).ToList();
            var players = ((List<object>)c["players"]).Cast<Dictionary<string, object>>().Select(p =>
            {
                var fp = new FakeStagePlayer
                {
                    PlayerId = p["playerId"] as string,
                    Seat = (int)Json.Num(p["seat"]),
                    Alive = !(p.TryGetValue("alive", out var av) && av is bool avb && !avb),
                };
                if (p.TryGetValue("bounties", out var bo) && bo is List<object> bol)
                    fp.Bounties = bol.Cast<Dictionary<string, object>>().ToList();
                return fp;
            }).ToList();
            host.AlivePlayers = players.Where(p => p.Alive).Cast<IMatchViewSeatPlayer>().ToList();
            var ps = players.First(p => p.PlayerId == (c["target"] as string));

            var g = MatchViewEnemies.BossGroupOf(host.BossWaves, ps.PlayerId);
            got["area." + ci + ".group"] = g == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["side"] = g.Side,
                ["players"] = g.Players.Cast<object>().ToList(),
                ["spawns"] = g.Wave != null ? g.Wave.spawns : null,
            };
            got["next." + ci] = MatchViewEnemies.NextEnemiesFor(host, ps);
            ci++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchviewsenemies." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want)
            {
                int i = 0;
                while (i < have.Length && i < want.Length && have[i] == want[i]) i++;
                int s0 = Math.Max(0, i - 160);
                Fail("matchviewsenemies." + name + "\n  @" + i + "\n  got=" + have.Substring(s0, Math.Min(400, have.Length - s0))
                    + "\n want=" + want.Substring(s0, Math.Min(400, want.Length - s0)));
            }
            n++;
        }
        Console.WriteLine("matchviewsenemies 对拍 " + n + " 项");
    }
}
