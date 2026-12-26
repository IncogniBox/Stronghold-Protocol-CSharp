// Stronghold.Sim.Parity / PanelWrapsParity.cs
//
// ui/extensions.js 的组件级改写纯层对拍：是否注册 / 注册判定 / 建链。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelWraps(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var should = new List<object>();
            foreach (var item in spec.GetProperty("shouldCases").EnumerateArray())
            {
                var wraps = new List<object>();
                int count = item.GetProperty("wraps").GetInt32();
                for (int i = 0; i < count; i++) wraps.Add(new Dictionary<string, object>(StringComparer.Ordinal));
                var rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["wraps"] = wraps };
                should.Add(PanelWraps.ShouldRegister(rec, item.GetProperty("linked").GetBoolean()));
            }

            var decide = new List<object>();
            foreach (var item in spec.GetProperty("decideCases").EnumerateArray())
            {
                var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "p/a",
                    ["url"] = "/w/a.js",
                };
                var res = PanelWraps.Decide(rec,
                    item.GetProperty("importFailed").GetBoolean(),
                    item.GetProperty("error").GetString(),
                    item.GetProperty("wrap").GetBoolean(),
                    item.GetProperty("mount").GetBoolean(),
                    item.GetProperty("def").GetBoolean());
                decide.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["action"] = res.Action.ToString(),
                    ["code"] = res.Code,
                    ["detail"] = res.Detail,
                    ["mountExport"] = res.MountExport,
                });
            }

            var chains = new List<object>();
            foreach (var item in spec.GetProperty("chainCases").EnumerateArray())
            {
                var panels = new List<object>();
                foreach (var p in item.GetProperty("panels").EnumerateArray())
                    panels.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = p.GetProperty("key").GetString() });
                var linkMap = new Dictionary<string, List<object>>(StringComparer.Ordinal);
                foreach (var prop in item.GetProperty("links").EnumerateObject())
                {
                    var list = new List<object>();
                    foreach (var pair in prop.Value.EnumerateArray())
                    {
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["component"] = pair[0].GetString(),
                            ["key"] = pair[1].GetString(),
                        });
                    }
                    linkMap[prop.Name] = list;
                }
                var res = PanelWraps.BuildChains(panels,
                    rec => rec != null && rec.TryGetValue("key", out var k) && k is string ks
                        ? (linkMap.TryGetValue(ks, out var l) ? l : new List<object>())
                        : new List<object>());
                var byComponent = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)res["byComponent"])
                {
                    var keys = new List<object>();
                    foreach (var link in (List<object>)kv.Value) keys.Add(((Dictionary<string, object>)link)["key"]);
                    byComponent[kv.Key] = keys;
                }
                chains.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["byComponent"] = byComponent,
                    ["links"] = res["links"],
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["should"] = should, ["decide"] = decide, ["chains"] = chains,
            };
            CheckStr("panelwraps", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelwraps 对拍 " + n + " 项");
        return n;
    }
}
