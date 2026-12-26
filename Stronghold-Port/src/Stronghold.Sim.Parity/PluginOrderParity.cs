// Stronghold.Sim.Parity / PluginOrderParity.cs
//
// shared/plugins/order.js resolvePluginOrder 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginOrder(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var table = (Dictionary<string, object>)FromJson(spec.GetProperty("table"));
            var cases = spec.GetProperty("cases").EnumerateArray()
                .Select(x => FromJson(x.GetProperty("wanted")) as List<object>).ToList();
            var outs = cases.Select(wanted => (object)PluginOrder.ResolvePluginOrder(wanted,
                id => table.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null)).ToList();
            var root = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outs };
            CheckStr("order", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("plugin order pure: " + n + " 项");
        return n;
    }
}
