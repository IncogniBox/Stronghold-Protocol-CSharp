// Stronghold.Sim.Parity / MatchStatusParity.cs
//
// public/js/ui/matchStatus.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiMatchStatus(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var config = FromJson(spec.GetProperty("config")) as Dictionary<string, object>;
            var pubs = spec.GetProperty("pubs").EnumerateArray()
                .Select(p => p.ValueKind == JsonValueKind.Null ? null : FromJson(p) as Dictionary<string, object>).ToList();

            var bossOut = new List<object>();
            foreach (var p in pubs)
            {
                var r = p == null ? null : MatchStatus.BossLevelSeconds(p, config);
                bossOut.Add(r.HasValue ? (object)r.Value : null);
            }

            var drain = spec.GetProperty("drainConfigs").EnumerateArray()
                .Select(d => (object)MatchStatus.OvertimeDrainPerSec(
                    d.ValueKind == JsonValueKind.Null ? null : FromJson(d) as Dictionary<string, object>)).ToList();
            var ot = spec.GetProperty("otCases").EnumerateArray()
                .Select(t => (object)MatchStatus.OvertimeState(
                    t[0].ValueKind == JsonValueKind.Null ? null : FromJson(t[0]) as Dictionary<string, object>, FromJson(t[1])))
                .ToList();
            var otWarn = new List<object>
            {
                MatchStatus.OvertimeState(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["phase"] = "FINAL_ASSAULT", ["overtimeAt"] = 100000.0, ["deadline"] = 90000.0,
                }, 50000.0, 1, 100),
                MatchStatus.OvertimeState(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["phase"] = "FINAL_ASSAULT", ["overtimeAt"] = 100000.0,
                }, 105500.0, 0),
            };

            var pause = new List<object>();
            foreach (var pc in spec.GetProperty("pauseCases").EnumerateArray())
            {
                var o = FromJson(pc[1]) as Dictionary<string, object>;
                pause.Add(MatchStatus.PauseAvailable(
                    pc[0].ValueKind == JsonValueKind.Null ? null : FromJson(pc[0]) as Dictionary<string, object>,
                    o != null && o.ContainsKey("solo") && (bool)o["solo"],
                    !(o != null && o.ContainsKey("alive")) || (bool)o["alive"],
                    o != null && o.ContainsKey("done") && (bool)o["done"]));
            }
            var isPaused = new List<object>
            {
                MatchStatus.IsPaused(new Dictionary<string, object>(StringComparer.Ordinal) { ["paused"] = true }),
                MatchStatus.IsPaused(new Dictionary<string, object>(StringComparer.Ordinal) { ["paused"] = 1.0 }),
                MatchStatus.IsPaused(new Dictionary<string, object>(StringComparer.Ordinal) { ["paused"] = false }),
                MatchStatus.IsPaused(null), MatchStatus.IsPaused(new Dictionary<string, object>()),
            };
            var intent = new List<object>
            {
                MatchStatus.PauseIntent(true), MatchStatus.PauseIntent(false),
                MatchStatus.PauseIntent(0.0), MatchStatus.PauseIntent(null),
            };
            var frozen = new List<object>();
            foreach (var fc in spec.GetProperty("frozen").EnumerateArray())
                frozen.Add(MatchStatus.FrozenNow(
                    fc[0].ValueKind == JsonValueKind.Null ? null : FromJson(fc[0]) as Dictionary<string, object>,
                    fc[1].GetDouble(), FromJson(fc[2])));
            var remain = spec.GetProperty("remains").EnumerateArray()
                .Select(r =>
                {
                    var v = MatchStatus.RemainAt(FromJson(r[0]), FromJson(r[1]));
                    return (object)(v.HasValue ? (object)v.Value : null);
                }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["boss"] = bossOut, ["drain"] = drain, ["ot"] = ot, ["otWarn"] = otWarn,
                ["pause"] = pause, ["isPaused"] = isPaused, ["intent"] = intent,
                ["frozen"] = frozen, ["remain"] = remain,
            };
            CheckStr("uimatchstatus", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui matchstatus pure: " + n + " 项");
        return n;
    }
}
