// Stronghold.Sim.Parity / PanelNormalizeParity.cs
//
// ui/extensions.js 的面板声明复判（normalize）对拍：记录或具名拒绝。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelNormalize(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var results = new List<object>();
            foreach (var rawEl in spec.GetProperty("cases").EnumerateArray())
            {
                var rejected = new List<object>();
                var rec = PanelNormalize.Normalize(FromJson(rawEl), rejected);
                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rec"] = rec,
                    ["refusals"] = rejected,
                });
            }
            CheckStr("panelnormalize", Canon(results), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelnormalize 对拍 " + n + " 项");
        return n;
    }
}
