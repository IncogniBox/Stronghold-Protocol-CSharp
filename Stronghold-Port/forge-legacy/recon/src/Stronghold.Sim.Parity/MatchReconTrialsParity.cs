// Stronghold.Sim.Parity / MatchReconTrialsParity.cs
//
// server/match/match/reconTrials.js 的对拍：试炼首领候选解析 / 首领 key 与波次替换 / 追加出怪。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeTrialPlayer : IMatchReconPlayer
    {
        public string PlayerId { get; set; }
        public int Seat { get; set; }
    }

    sealed class FakeTrialsHost : IMatchReconTrialsHost
    {
        public IMatchGameData GData { get; set; }
        public List<FakeTrialPlayer> OrderList = new List<FakeTrialPlayer>();
        public Dictionary<string, object> ReconChoices { get; set; }
        public double Seed { get; set; }
        public IEnumerable<IMatchReconPlayer> Order => OrderList;
    }

    static void CompareMatchReconTrials(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var config = (Dictionary<string, object>)data["config"];
        var modes = (Dictionary<string, object>)config["modes"];
        var baseMode = (Dictionary<string, object>)modes["mode_multi_hard"];
        modes["mode_recon_1"] = new Dictionary<string, object>(baseMode, StringComparer.Ordinal) { ["modeId"] = "mode_recon_1" };
        var gdRecon = new MatchGameData(data, "mode_recon_1");
        var gdPlain = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();
        double seed = Json.Num(P["seed"]);

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var c in cases)
        {
            var host = new FakeTrialsHost
            {
                GData = (c["gd"] as string) == "plain" ? gdPlain : gdRecon,
                ReconChoices = c.TryGetValue("reconChoices", out var rc) ? rc as Dictionary<string, object> : null,
                Seed = seed,
            };
            int seat = 0;
            foreach (var pid in ((List<object>)c["order"]).OfType<string>())
                host.OrderList.Add(new FakeTrialPlayer { PlayerId = pid, Seat = seat++ });

            int round = (int)Json.Num(c["round"]);
            object result;
            switch (c["kind"] as string)
            {
                case "bossFor":
                    result = MatchReconTrials.ReconTrialBossFor(host, round);
                    break;
                case "bossKey":
                    result = MatchReconTrials.ReconBossSpawnKeyFor(host, round);
                    break;
                case "bossWave":
                    result = MatchReconTrials.ReconBossWaveFor(host, round,
                        (Dictionary<string, object>)c["wave"], (int)Json.Num(c["area"]));
                    break;
                case "spawns":
                    result = MatchReconTrials.ReconTrialSpawnsFor(host, round,
                        c.TryGetValue("isBoss", out var ib) && ib is bool b && b).Cast<object>().ToList();
                    break;
                default:
                    throw new Exception("unknown kind " + c["kind"]);
            }
            got["case." + (c["name"] as string)] = result;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchrecontrials." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchrecontrials." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchrecontrials 对拍 " + n + " 项");
    }
}
