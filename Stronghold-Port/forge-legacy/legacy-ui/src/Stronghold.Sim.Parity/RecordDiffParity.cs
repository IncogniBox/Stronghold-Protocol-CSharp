// Stronghold.Sim.Parity / RecordDiffParity.cs
//
// shared/recordDiff.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSharedRecordDiff(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var flat = new List<object>();
            foreach (var f in spec.GetProperty("flat").EnumerateArray())
            {
                var entries = RecordDiff.FlattenRecord(FromJson(f))
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
                flat.Add(entries);
            }
            var shorts = new List<object>();
            foreach (var s in spec.GetProperty("shorts").EnumerateArray())
                shorts.Add(s.GetProperty("kind").GetString() == "undefined"
                    ? RecordDiff.ShortValue(RecordDiff.Undefined)
                    : RecordDiff.ShortValue(FromJson(s.GetProperty("v"))));

            var diffs = new List<object>();
            foreach (var d in spec.GetProperty("diffs").EnumerateArray())
                diffs.Add(DiffOut(RecordDiff.DiffRecords(
                    FromJson(d[0]) as Dictionary<string, object>, FromJson(d[1]) as Dictionary<string, object>)));
            var limited = new List<object>();
            foreach (var l in spec.GetProperty("limits").EnumerateArray())
                limited.Add(DiffOut(RecordDiff.DiffRecords(
                    FromJson(spec.GetProperty("diffs")[0][0]) as Dictionary<string, object>,
                    FromJson(spec.GetProperty("diffs")[0][1]) as Dictionary<string, object>, l.GetDouble())));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["flat"] = flat, ["short"] = shorts, ["diffs"] = diffs, ["limited"] = limited,
            };
            CheckStr("sharedrecorddiff", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shared recorddiff pure: " + n + " 项");
        return n;
    }

    static Dictionary<string, object> DiffOut(Dictionary<string, object> res)
    {
        var changes = ((List<object>)res["changes"]).Select(ch =>
        {
            var d = (Dictionary<string, object>)ch;
            return (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["path"] = d["path"],
                ["from"] = ReferenceEquals(d["from"], RecordDiff.Undefined) ? null : d["from"],
                ["to"] = ReferenceEquals(d["to"], RecordDiff.Undefined) ? null : d["to"],
            };
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["changes"] = changes, ["changed"] = res["changed"], ["total"] = res["total"],
            ["truncated"] = res["truncated"],
        };
    }
}
