// Stronghold.Sim.Parity / BattleMetricsParity.cs
//
// public/js/battle/metrics.js 的对拍：`combineCombat` 的多份快照合并（同名合并、类型分桶、owner 过滤、
// seconds 累加、dps/hps 与排序）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareBattleMetrics(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = (Dictionary<string, object>)FromJson(c.GetProperty("spec"));
            object got;
            switch (name)
            {
                case "combine":
                {
                    var records = (List<object>)spec["records"];
                    var outp = new List<object>();
                    foreach (var caseRaw in (List<object>)spec["cases"])
                    {
                        var cs = (Dictionary<string, object>)caseRaw;
                        var ownerId = cs.TryGetValue("ownerId", out var ov) ? ov : null;
                        outp.Add(CombatMetrics.Combine(records, ownerId));
                    }
                    got = outp;
                    break;
                }
                default:
                    Fail("battle-metrics: 未知场景 " + name);
                    continue;
            }
            CheckStr("battle-metrics " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("battleMetrics: " + n + " 项");
    }
}
