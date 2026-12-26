// Stronghold.Sim.Parity / CombatHudParity.cs
//
// ui/combatHud.js 的纯助手对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareCombatHud(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var progress = spec.GetProperty("progress").EnumerateArray()
                .Select(p => (object)CombatHud.ProgressLine(FromJson(p))).ToList();

            var indices = spec.GetProperty("layers").EnumerateArray()
                .Select(x => (object)CombatHud.LayerIndex(FromJson(x.GetProperty("layers")),
                    FromJson(x.GetProperty("layer")))).ToList();

            var stepLayers = spec.GetProperty("stepLayers").EnumerateArray().Select(FromJson).ToList();
            var stepCalls = spec.GetProperty("stepCalls").EnumerateArray().ToList();
            var steps = stepLayers.Select(layers => (object)stepCalls
                .Select(s => (object)CombatHud.LayerStep(layers, s[0].GetDouble(), s[1].GetDouble(), s[2].GetBoolean()))
                .ToList()).ToList();

            var flags = spec.GetProperty("flags").EnumerateArray().Select(f =>
                (object)CombatHud.ClientFlags(f[0].GetBoolean(), f[1].GetBoolean(), f[2].GetBoolean(),
                    f[3].GetInt32())).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["progress"] = progress, ["indices"] = indices, ["steps"] = steps, ["flags"] = flags,
            };
            CheckStr("combathud", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("combathud 对拍 " + n + " 项");
        return n;
    }
}
