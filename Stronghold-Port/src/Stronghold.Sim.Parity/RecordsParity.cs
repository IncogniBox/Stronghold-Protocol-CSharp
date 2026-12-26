// Stronghold.Sim.Parity / RecordsParity.cs
//
// shared/plugins/records.js 的对拍：operatorMetadataProblems / expandRecords（0.4 已无 TIER7）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void RecordsMutate(Dictionary<string, object> data, JsonElement m)
    {
        if (m.ValueKind != JsonValueKind.Object) return;
        if (m.TryGetProperty("drop", out var drop))
            foreach (var k in drop.EnumerateArray()) data.Remove(k.GetString());
        if (m.TryGetProperty("set", out var set))
        {
            var pathEl = set[0];
            var value = FromJson(set[1]);
            var node = data;
            int n = pathEl.GetArrayLength();
            for (int i = 0; i < n - 1; i++)
            {
                var k = pathEl[i].GetString();
                if (!(node.TryGetValue(k, out var nx) && nx is Dictionary<string, object> nd))
                {
                    nd = new Dictionary<string, object>(StringComparer.Ordinal);
                    node[k] = nd;
                }
                node = nd;
            }
            node[pathEl[n - 1].GetString()] = value;
        }
    }

    static int CompareRecords(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;
        var pluginId = spec.GetProperty("pluginId").GetString();

        n++;

        foreach (var c in spec.GetProperty("metadata").EnumerateArray())
        {
            var dataEl = c.GetProperty("data");
            object data = dataEl.ValueKind == JsonValueKind.Null ? null : FromJson(dataEl);
            var got = Records.OperatorMetadataProblems(FromJson(c.GetProperty("r")), pluginId, data);
            CheckStr("records.metadata[" + c.GetProperty("name").GetString() + "]", Canon(got),
                c.GetProperty("out").GetString());
            n++;
        }

        Func<object, Dictionary<string, object>, Dictionary<string, object>> Dsl(string kind)
        {
            if (kind == "ok")
                return (s, o) => KitShared.M("ok", true, "problems", new List<object>());
            if (kind == "bad")
                return (s, o) => KitShared.M("ok", false, "problems", new List<object>
                {
                    KitShared.M("code", "PLUGIN_DSL_SHAPE", "path", "rules.0", "zh", "坏了"),
                });
            return null;
        }

        foreach (var c in spec.GetProperty("expand").EnumerateArray())
        {
            var data = (Dictionary<string, object>)FromJson(spec.GetProperty("base"));
            var mut = c.GetProperty("mutate");
            if (mut.ValueKind == JsonValueKind.Object) RecordsMutate(data, mut);
            var dslEl = c.GetProperty("dsl");
            var dsl = dslEl.ValueKind == JsonValueKind.Null ? null : Dsl(dslEl.GetString());
            var got = Records.ExpandRecords(data, FromJson(c.GetProperty("records")),
                c.GetProperty("pluginId").GetString(), dsl);
            CheckStr("records.expand[" + c.GetProperty("name").GetString() + "]", Canon(got),
                c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("records 对拍 " + n + " 项");
        return n;
    }
}
