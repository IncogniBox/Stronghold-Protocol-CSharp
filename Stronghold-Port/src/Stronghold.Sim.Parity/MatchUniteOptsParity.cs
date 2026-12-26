// Stronghold.Sim.Parity / MatchUniteOptsParity.cs
//
// server/match/match/unitePhase.js 的 `_uniteOpts`（联防战场 Battle 选项）对拍（第 576 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class UniteOptsHost : IMatchUniteOptsHost
    {
        public IMatchGameData Gd { get; set; }
        public string StageId { get; set; }
        public string ModeId { get; set; } = "mode_multi_hard";
        public int Round { get; set; }
        public double Seed { get; set; }
        public MatchWaves.WaveBuild Wave { get; set; }
        public Dictionary<string, Dictionary<string, object>> LastResults { get; set; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public readonly List<object> log = new List<object>();

        public Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset,
            Dictionary<double, object> carry, bool reached)
            => KitShared.M("side", side, "colOffset", colOffset,
                "carry", carry.OrderBy(kv => kv.Key)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                "reached", reached);

        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object>
            {
                ps.playerId, hook, Json.Get(ev, "kind"), Json.Get(ev, "round"),
                (double)((List<object>)Json.Get(ev, "spawns")).Count,
            });
    }

    static void CompareMatchUniteOpts(string path, string root)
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
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        var unitsEnd = new List<object>
        {
            KitShared.M("uid", 1.0, "alive", true, "hpPct", 0.4, "sp", 3.0),
            KitShared.M("uid", 3.0, "alive", true, "sp", 2.0),
            KitShared.M("uid", 2.0, "alive", false),
        };

        // 夹具与 dump-matchuniteopts.mjs 一致：h1 三枚（含召唤物）、h2 一枚
        MatchPlayerState Helper(string pid)
        {
            var ps = new MatchPlayerState { playerId = pid, seat = 0, alive = true, name = pid };
            if (pid == "h1")
            {
                ps.board.Set("k0", KitShared.M("kind", "chess", "uid", 1.0));
                ps.board.Set("k1", KitShared.M("kind", "chess", "uid", 2.0));
                ps.board.Set("k2", KitShared.M("kind", "token", "uid", 3.0));
            }
            else ps.board.Set("k0", KitShared.M("kind", "chess", "uid", 7.0));
            return ps;
        }

        Dictionary<string, object> LeakEntry(string enemyKey)
            => enemyKey == "enemy_1422_lrsldr"
                ? KitShared.M("enemyKey", enemyKey, "mods", KitShared.M("hpMul", 1.5), "sourcePlayerId", "p0")
                : KitShared.M("enemyKey", enemyKey, "mods", null, "sourcePlayerId", "p0");

        int ci = 0;
        foreach (var c in r.GetProperty("probes").EnumerateArray())
        {
            var probe = (Dictionary<string, object>)Json.Parse(c.GetRawText());
            bool dual = (probe["stageId"] as string) == "stage_dual";
            var host = new UniteOptsHost
            {
                Gd = gd,
                StageId = probe["stageId"] as string,
                Round = (int)Json.Num(probe["round"]),
                Seed = Json.Num(probe["seed"]),
            };
            if (probe["wave"] is Dictionary<string, object> wd)
                host.Wave = new MatchWaves.WaveBuild
                {
                    overrides = wd.TryGetValue("overrides", out var ov) && ov is Dictionary<string, object> ovd
                        ? new Dictionary<string, object>(ovd, StringComparer.Ordinal)
                        : new Dictionary<string, object>(StringComparer.Ordinal),
                };
            var plan = new MatchUnite.UnitePlan();
            foreach (var hid in ((List<object>)probe["helpers"]).OfType<string>())
                plan.helpers.Add(Helper(hid));
            foreach (var k in ((List<object>)probe["leaked"]).OfType<string>())
                plan.leaked.Add(LeakEntry(k));
            foreach (var pid in ((List<object>)probe["results"]).OfType<string>())
                if (pid == "h1")
                    host.LastResults[pid] = KitShared.M("unitsEnd", unitsEnd);

            var opts = MatchUnitePhase.UniteOpts(host, plan, 120);
            var norm = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in opts) norm[kv.Key] = kv.Value;
            norm["log"] = host.log;
            got["opts." + ci] = norm;
            ci++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchuniteopts." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchuniteopts." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchuniteopts 对拍 " + n + " 项");
    }
}
