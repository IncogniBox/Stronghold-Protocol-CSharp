// Stronghold.Sim.Parity / DataUtilsParity.cs
//
// shared/plugins/dataUtils.js 的对拍：namespace / recordId / 冲突 / jsonProblems / mergeData / RECORD_MAPS。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareDataUtils(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var names = spec.GetProperty("names").EnumerateArray().Select(x => (object)x.GetString()).ToList();
            var records = spec.GetProperty("records").EnumerateArray()
                .Select(x => (id: FromJson(x[0]), pluginId: FromJson(x[1]), prefix: x[2].GetString())).ToList();
            var collides = spec.GetProperty("collides").EnumerateArray()
                .Select(x => (a: (object)x[0].GetString(), b: (object)x[1].GetString())).ToList();
            var collisions = spec.GetProperty("collisions").EnumerateArray()
                .Select(x => FromJson(x) as List<object>).ToList();
            var json = spec.GetProperty("json").EnumerateArray()
                .Select(x => (v: FromJson(x[0]), p: x[1].GetString(), bounded: x[2].GetBoolean())).ToList();
            var merges = spec.GetProperty("merges").EnumerateArray()
                .Select(x => (b: FromJson(x[0]), c: FromJson(x[1]))).ToList();
            var maps = FromJson(spec.GetProperty("maps"));
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["names"] = names.Select(DataUtils.Namespace).Cast<object>().ToList(),
                ["records"] = records.Select(x => (object)DataUtils.RecordId(x.id, x.pluginId, x.prefix)).ToList(),
                ["collides"] = collides.Select(x => (object)DataUtils.NamespaceCollides(x.a, x.b)).ToList(),
                ["collisions"] = collisions.Select(x => (object)DataUtils.NamespaceCollisions(x)).ToList(),
                ["json"] = json.Select(x => (object)DataUtils.JsonProblems(x.v, x.p, x.bounded)).ToList(),
                ["merges"] = merges.Select(x => (object)DataUtils.MergeData(x.b, x.c)).ToList(),
                ["maps"] = maps,
            };
            CheckStr("datautils", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("data utils pure: " + n + " 项");
        return n;
    }
}
