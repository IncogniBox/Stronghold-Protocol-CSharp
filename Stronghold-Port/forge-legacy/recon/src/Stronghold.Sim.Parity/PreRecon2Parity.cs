// Stronghold.Sim.Parity / PreRecon2Parity.cs
//
// screens/preRecon.js 的 summaryRows / briefOf 对拍（候选表走已移植的 ReconModes，gd.bond / gd.enemy 由用例提供）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePreRecon2(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var bonds = FromJson(spec.GetProperty("bonds")) as Dictionary<string, object>;
            var enemyMap = spec.TryGetProperty("enemy", out var en) ? FromJson(en) as Dictionary<string, object> : null;
            Func<string, Dictionary<string, object>> bond = id =>
                bonds != null && id != null && bonds.TryGetValue(id, out var nm) && nm is string s
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = s }
                    : null;
            Func<string, Dictionary<string, object>> enemy = k =>
                enemyMap != null && k != null && enemyMap.TryGetValue(k, out var rec)
                    ? rec as Dictionary<string, object>
                    : null;
            var outs = new List<object>();
            foreach (var e in spec.GetProperty("cases").EnumerateArray())
            {
                object cc = e.GetProperty("c").ValueKind == JsonValueKind.Null ? null : FromJson(e.GetProperty("c"));
                if (name == "summary")
                {
                    bool storyVisible = e.GetProperty("storyVisible").ValueKind == JsonValueKind.True;
                    outs.Add(PreRecon.SummaryRows(cc, bond, enemy, storyVisible, ToastT));
                }
                else outs.Add(PreRecon.BriefOf(cc, bond, ToastT));
            }
            CheckStr("prerecon2 " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("preRecon2 对拍 " + n + " 项");
        return n;
    }
}
