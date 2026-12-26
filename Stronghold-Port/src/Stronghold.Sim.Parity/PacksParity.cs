// Stronghold.Sim.Parity / PacksParity.cs
//
// shared/packs.js 的对拍：packIndexEntry / buildPackIndex / readPackIndex / langMetaOf。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePacks(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var entries = spec.GetProperty("entries").EnumerateArray()
                .Select(x => (manifest: FromJson(x[0]) as Dictionary<string, object>,
                    extra: FromJson(x[1]) as Dictionary<string, object>)).ToList();
            var builds = spec.GetProperty("builds").EnumerateArray()
                .Select(x => (list: FromJson(x[0]) as List<object>,
                    opts: x[1].ValueKind == JsonValueKind.Null ? null : FromJson(x[1]) as Dictionary<string, object>)).ToList();
            var reads = spec.GetProperty("reads").EnumerateArray()
                .Select(x => (json: FromJson(x[0]), type: x[1].ValueKind == JsonValueKind.Null ? null : x[1].GetString())).ToList();
            var metas = spec.GetProperty("metas").EnumerateArray()
                .Select(x => (Dictionary<string, object>)FromJson(x)).ToList();
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["entries"] = entries.Select(x => (object)Packs.PackIndexEntry(x.manifest, x.extra)).ToList(),
                ["builds"] = builds.Select(x => (object)Packs.BuildPackIndex(x.list, x.opts)).ToList(),
                ["reads"] = reads.Select(x => (object)Packs.ReadPackIndex(x.json, x.type)).ToList(),
                ["metas"] = metas.Select(x => (object)Packs.LangMetaOf(x)).ToList(),
            };
            CheckStr("packs", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("packs pure: " + n + " 项");
        return n;
    }
}
