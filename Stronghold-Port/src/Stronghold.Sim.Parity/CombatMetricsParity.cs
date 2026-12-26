// Stronghold.Sim.Parity / CombatMetricsParity.cs
//
// public/js/ui/combatMetricsLayout.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiCombatMetrics(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var cases = spec.GetProperty("cases").EnumerateArray().Select(k =>
            {
                var o = k;
                double Get(string key, double dflt) => o.TryGetProperty(key, out var v) ? v.GetDouble() : dflt;
                return (object)CombatMetricsLayout.Layout(Get("cornerTop", 0), Get("cornerBottom", 0), Get("viewportHeight", 0),
                    Get("viewportTop", 0), Get("rem", 40), Get("safeTop", 0), Get("safeBottom", 0));
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases };
            CheckStr("uicombatmetrics", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui combatmetrics pure: " + n + " 项");
        return n;
    }
}
