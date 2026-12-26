// Stronghold.Sim.Parity / BattleSimLoadParity.cs
//
// battle/ 三块装载判据的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBattleSimLoad(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var missing = new List<object>();
            foreach (var fc in spec.GetProperty("fileCases").EnumerateArray())
            {
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                int i = 0;
                foreach (var v in fc.EnumerateArray())
                {
                    if (i < BattleSimLoad.SIM_DATA_FILES.Count)
                        files[(string)BattleSimLoad.SIM_DATA_FILES[i]] = FromJson(v);
                    i++;
                }
                missing.Add(BattleSimLoad.MissingDataIds(files));
            }

            var traits = new List<object>();
            foreach (var raw in spec.GetProperty("rawCases").EnumerateArray())
                traits.Add(BattleSimLoad.TraitRuntimeHashOrThrow(FromJson(raw) as Dictionary<string, object>));

            var official = new List<object>();
            foreach (var s in spec.GetProperty("specCases").EnumerateArray())
                official.Add(BattleSimLoad.RehearsalSpecsAreOfficial(FromJson(s)));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["files"] = BattleSimLoad.SIM_DATA_FILES,
                ["missing"] = missing,
                ["traits"] = traits,
                ["official"] = official,
                ["constants"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["WORKER_TIMEOUT_MS"] = BattleSimLoad.WORKER_TIMEOUT_MS,
                    ["WORKER_LOAD_TIMEOUT_MS"] = BattleSimLoad.WORKER_LOAD_TIMEOUT_MS,
                    ["WORKER_URL"] = BattleSimLoad.WORKER_URL,
                    ["MAX_PENDING_TASKS"] = BattleSimLoad.MAX_PENDING_TASKS,
                },
            };
            CheckStr("battlesimload", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("battlesimload 对拍 " + n + " 项");
        return n;
    }
}
