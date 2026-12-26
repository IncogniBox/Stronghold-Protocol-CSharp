// Stronghold.Sim.Parity / LoadoutWritesParity.cs
//
// ui/loadoutSync.js 的写入口对拍（真 chess.json 作为清洗器的输入）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLoadoutWrites(string root, string path)
    {
        var chess = (Dictionary<string, object>)Json.Parse(
            File.ReadAllText(Path.Combine(root, "reference", "app", "data", "chess.json")));
        Func<object, Dictionary<string, object>> lookup = id =>
            id is string s && chess.TryGetValue(s, out var v) ? v as Dictionary<string, object> : null;

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            string pickId = spec.GetProperty("pickId").ValueKind == JsonValueKind.String ? spec.GetProperty("pickId").GetString() : null;

            var operatorIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in spec.GetProperty("operatorIds").EnumerateArray()) operatorIds.Add(id.GetString());
            Func<object, bool> isOperator = id => id is string s && operatorIds.Contains(s);

            var states = new List<Dictionary<string, object>>();
            foreach (var s in spec.GetProperty("states").EnumerateArray()) states.Add(FromJson(s) as Dictionary<string, object>);
            var entryCases = new List<object>();
            foreach (var e in spec.GetProperty("entryCases").EnumerateArray()) entryCases.Add(FromJson(e));
            var opsCases = new List<object>();
            foreach (var o in spec.GetProperty("opsCases").EnumerateArray()) opsCases.Add(FromJson(o));

            var setEntries = new List<object>();
            foreach (var s in states) setEntries.Add(entryCases.Select(e => UiLoadoutWrites.SetEntries(s, e)).Cast<object>().ToList());

            var setOps = new List<object>();
            foreach (var s in states) setOps.Add(opsCases.Select(o => UiLoadoutWrites.SetOpsMap(s, o)).Cast<object>().ToList());

            var applyLoadout = new List<object>();
            foreach (var s in states)
            {
                var rows = new List<object>();
                foreach (var e in entryCases)
                {
                    var cells = new List<object>();
                    foreach (var o in opsCases)
                    {
                        var a = pickId != null
                            ? UiLoadoutWrites.ApplyLoadoutEntries(s, e, lookup, o, isOperator)
                            : UiLoadoutWrites.ApplyLoadoutEntries(s, e, lookup);
                        var b = pickId != null
                            ? UiLoadoutWrites.ApplyLoadoutEntries(s, e, lookup, o)
                            : UiLoadoutWrites.ApplyLoadoutEntries(s, e, lookup);
                        cells.Add(new List<object> { a, b });
                    }
                    rows.Add(cells);
                }
                applyLoadout.Add(rows);
            }

            var setNotOwned = new List<object>();
            var applyOwnership = new List<object>();
            foreach (var l in spec.GetProperty("notOwned").EnumerateArray())
            {
                var v = FromJson(l);
                setNotOwned.Add(UiLoadoutWrites.SetNotOwned(v));
                applyOwnership.Add(UiLoadoutWrites.ApplyOwnershipImport(v, lookup));
            }

            var setDiy = new List<object>();
            var applyDiy = new List<object>();
            var diyData = new Dictionary<string, object>(StringComparer.Ordinal) { ["chess"] = chess };
            foreach (var p in spec.GetProperty("diy").EnumerateArray())
            {
                var v = FromJson(p);
                setDiy.Add(UiLoadoutWrites.SetDiyPicks(v));
                applyDiy.Add(new List<object>
                {
                    UiLoadoutWrites.ApplyDiyImport(v, diyData, null),
                    UiLoadoutWrites.ApplyDiyImport(v, diyData, operatorIds),
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["setEntries"] = setEntries, ["setOpsMap"] = setOps, ["applyLoadout"] = applyLoadout,
                ["setNotOwned"] = setNotOwned, ["applyOwnership"] = applyOwnership,
                ["setDiy"] = setDiy, ["applyDiy"] = applyDiy,
            };
            CheckStr("loadoutwrites", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("loadoutwrites 对拍 " + n + " 项");
        return n;
    }
}
