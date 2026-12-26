// Stronghold.Sim.Parity / PatchParity.cs
//
// shared/plugins/patch.js 的对拍：PATCH_OPS / normalizeSettings / applyPatches。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePatch(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var data = FromJson(spec.GetProperty("base"));
            var defs = spec.GetProperty("defs").EnumerateArray()
                .Select(x => (Dictionary<string, object>)FromJson(x)).ToList();
            var inputs = spec.GetProperty("inputs").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : FromJson(x) as Dictionary<string, object>).ToList();
            var patches = spec.GetProperty("patches").EnumerateArray()
                .Select(x => (ops: FromJson(x[1]),
                    opts: x[2].ValueKind == JsonValueKind.Null ? null : FromJson(x[2]) as Dictionary<string, object>)).ToList();
            var settings = defs.Select(d => (object)inputs.Select(i => (object)Patch.NormalizeSettings(d, i)).ToList()).ToList();
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ops"] = Patch.PATCH_OPS,
                ["settings"] = settings,
                ["patches"] = patches.Select(x => (object)Patch.ApplyPatches(data, x.ops, x.opts)).ToList(),
            };
            CheckStr("patch", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("patch pure: " + n + " 项");
        return n;
    }
}
