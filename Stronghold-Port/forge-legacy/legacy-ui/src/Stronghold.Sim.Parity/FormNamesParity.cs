// Stronghold.Sim.Parity / FormNamesParity.cs
//
// shared/formNames.js 的对拍：第一方形态名快照与查询面。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> FormNameList(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();

    static int CompareFormNames(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 64 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var table = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in FormNames.FIRST_PARTY_FORM_NAMES) table[kv.Key] = FormNameList(kv.Value);
        CheckStr("formnames.table", Canon(table), outs.GetProperty("FIRST_PARTY_FORM_NAMES").GetString());
        n++;

        var query = new List<object>();
        foreach (var c in spec.GetProperty("query").EnumerateArray())
        {
            var spineId = FromJson(c.GetProperty("spineId"));
            var set = FormNames.FirstPartyFormNames(spineId).OrderBy(x => x, StringComparer.Ordinal).ToList();
            query.Add(KitShared.M("spineId", spineId, "out", KitShared.M("__set", set.Select(x => (object)x).ToList())));
        }
        CheckStr("formnames.query", Canon(query), outs.GetProperty("query").GetString());
        n++;

        Console.WriteLine("formNames 对拍 " + n + " 组");
        return n;
    }
}
