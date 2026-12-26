// Stronghold.Sim.Parity / SharedStatRefParity.cs
//
// shared/statReference.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSharedStatRef(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var sums = spec.GetProperty("sums").EnumerateArray()
                .Select(v => (object)StatReference.StatSummary(v.ValueKind == JsonValueKind.Null ? null : FromJson(v) as List<object>))
                .ToList();
            var items = FromJson(spec.GetProperty("items")) as List<object>;

            Func<object, string> groupOf = it => (it as Dictionary<string, object>)?["cls"] as string;
            Func<object, string, object> valueOf = (it, f)
                => it is Dictionary<string, object> d && d.TryGetValue(f, out var v) ? v : null;

            var refr = StatReference.StatReferenceOf(items, groupOf, valueOf, new[] { "hp", "atk" });
            var refOther = StatReference.StatReferenceOf(items, groupOf, valueOf, new[] { "hp", "atk" }, "OTHER");

            var refList = spec.GetProperty("refs").EnumerateArray()
                .Select(r => r.ValueKind == JsonValueKind.Null ? null : FromJson(r) as Dictionary<string, object>).ToList();
            double[] posVals = { 0, 5, 10, 15, 20, 30, 40, 10 };
            var pos = new List<object>();
            for (int i = 0; i < posVals.Length; i++)
                pos.Add(StatReference.StatPosition(posVals[i], refList[i % refList.Count]));

            var simpleRef = new Dictionary<string, object>(StringComparer.Ordinal) { ["min"] = 10.0, ["max"] = 20.0 };
            var posSimple = new List<object>();
            foreach (var v in new object[] { 5.0, 10.0, 15.0, 20.0, 25.0, 30.0, "x" })
                posSimple.Add(StatReference.StatPosition(v, simpleRef));
            var equalRef = new Dictionary<string, object>(StringComparer.Ordinal) { ["min"] = 10.0, ["max"] = 10.0 };
            var posEqual = new List<object>();
            foreach (var v in new object[] { 5.0, 10.0, 15.0, null })
                posEqual.Add(StatReference.StatPosition(v, equalRef));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sums"] = sums, ["ref"] = refr, ["refOther"] = refOther,
                ["pos"] = pos, ["posSimple"] = posSimple, ["posEqual"] = posEqual,
            };
            CheckStr("sharedstatref", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shared statref pure: " + n + " 项");
        return n;
    }
}
