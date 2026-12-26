// Stronghold.Sim.Parity / PluginIndexParity.cs
//
// shared/plugins/manifest.js pluginIndexEntry / buildPluginIndex 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginIndex(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var entries = spec.GetProperty("entries").EnumerateArray()
                .Select(x => (Dictionary<string, object>)FromJson(x)).ToList();
            var indexes = spec.GetProperty("indexes").EnumerateArray()
                .Select(x => (plugins: FromJson(x[0]) as List<object>,
                    opts: x[1].ValueKind == JsonValueKind.Null ? null : FromJson(x[1]) as Dictionary<string, object>))
                .ToList();
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["entries"] = entries.Select(e => (object)Manifests.PluginIndexEntry(e)).ToList(),
                ["indexes"] = indexes.Select(x => (object)Manifests.BuildPluginIndex(x.plugins, x.opts)).ToList(),
            };
            CheckStr("pluginindex", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("plugin index pure: " + n + " 项");
        return n;
    }
}
