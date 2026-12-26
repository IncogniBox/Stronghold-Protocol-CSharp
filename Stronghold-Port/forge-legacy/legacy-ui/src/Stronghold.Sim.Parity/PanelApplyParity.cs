// Stronghold.Sim.Parity / PanelApplyParity.cs
//
// ui/extensions.js 的 apply(list) 纯部分对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelApply(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var results = new List<object>();
            foreach (var item in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                var rejected = new List<object>();
                var res = PanelApply.Apply(item.GetProperty("disposed").GetBoolean(), FromJson(item.GetProperty("list")), rejected);
                var keys = new List<object>();
                foreach (var p in res.Panels) keys.Add(p.TryGetValue("key", out var k) ? k : null);
                var routes = new List<object>();
                foreach (var s in res.Screens) routes.Add(s.TryGetValue("key", out var k) ? k : null);
                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["accepted"] = (double)res.Accepted,
                    ["panels"] = keys,
                    ["screens"] = routes,
                    ["subscribe"] = res.ShouldSubscribe,
                    ["refused"] = rejected,
                });
            }
            CheckStr("panelapply", Canon(results), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelapply 对拍 " + n + " 项");
        return n;
    }
}
