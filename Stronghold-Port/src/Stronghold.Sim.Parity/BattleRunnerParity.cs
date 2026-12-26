// Stronghold.Sim.Parity / BattleRunnerParity.cs
//
// battle/runner.js 的纯助手对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBattleRunner(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var events = new List<object>();
            foreach (var e in spec.GetProperty("events").EnumerateArray()) events.Add(FromJson(e));
            var keeps = new List<object>();
            foreach (var e in events) keeps.Add(BattleRunnerBits.KeepsState(e));

            var caps = new List<object>();
            foreach (var s in spec.GetProperty("speeds").EnumerateArray()) caps.Add(BattleRunnerBits.TicksPerFrameCap(FromJson(s)));

            var marks = new List<object>();
            foreach (var m in spec.GetProperty("marks").EnumerateArray())
                marks.Add(BattleRunnerBits.UniteLeftMark(FromJson(m) as Dictionary<string, object>));

            var constants = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["CATCHUP_TICKS"] = BattleRunnerBits.CATCHUP_TICKS,
                ["HELD_MAX"] = BattleRunnerBits.HELD_MAX,
                ["EV_SLICE"] = BattleRunnerBits.EV_SLICE,
                ["RATE_MIN"] = BattleRunnerBits.RATE_MIN,
                ["RATE_MAX"] = BattleRunnerBits.RATE_MAX,
                ["RATE_STEPS"] = BattleRunnerBits.RATE_STEPS,
                ["LOST_RESULT_CODES"] = BattleRunnerBits.LOST_RESULT_CODES,
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["constants"] = constants,
                ["keepsState"] = keeps,
                ["compactHeld"] = BattleRunnerBits.CompactHeld(FromJson(spec.GetProperty("held"))),
                ["caps"] = caps,
                ["marks"] = marks,
            };
            CheckStr("battlerunner", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("battlerunner 对拍 " + n + " 项");
        return n;
    }
}
