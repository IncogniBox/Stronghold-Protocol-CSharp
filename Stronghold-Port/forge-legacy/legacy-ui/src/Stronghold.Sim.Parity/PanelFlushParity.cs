// Stronghold.Sim.Parity / PanelFlushParity.cs
//
// ui/extensions.js 的 flush 判据对拍：面板预检与 mountOne 的模块判定。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelFlush(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var env = FromJson(spec.GetProperty("env")) as Dictionary<string, object>;
            var store = FromJson(spec.GetProperty("store"));

            var preOut = new List<object>();
            foreach (var item in spec.GetProperty("precheckCases").EnumerateArray())
            {
                var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "p/a",
                    ["pack"] = "p",
                    ["requires"] = FromJson(item.GetProperty("requires")),
                    ["gate"] = FromJson(item.GetProperty("gate")),
                };
                var res = PanelFlush.Precheck(rec, env, store, (st, p) => UiPanelDecls.ReadGate(st, p));
                var shaped = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["action"] = res.Action.ToString(),
                    ["code"] = res.Code,
                    ["detail"] = res.Detail,
                    ["notify"] = res.NotifyText,
                };
                preOut.Add(shaped);
            }

            var mountOut = new List<object>();
            foreach (var item in spec.GetProperty("mountCases").EnumerateArray())
            {
                var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "p/a",
                    ["url"] = "/w/a.js",
                };
                var res = PanelFlush.DecideMount(rec,
                    item.GetProperty("importFailed").GetBoolean(),
                    item.GetProperty("error").GetString(),
                    item.GetProperty("mount").GetBoolean(),
                    item.GetProperty("def").GetBoolean(),
                    item.GetProperty("appearance").GetBoolean(),
                    item.GetProperty("sources").GetBoolean());
                mountOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["action"] = res.Action.ToString(),
                    ["code"] = res.Code,
                    ["detail"] = res.Detail,
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["precheck"] = preOut, ["mount"] = mountOut,
            };
            CheckStr("panelflush", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelflush 对拍 " + n + " 项");
        return n;
    }
}
