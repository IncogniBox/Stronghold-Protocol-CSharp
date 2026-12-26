// Stronghold.Sim.Parity / OwnershipParity.cs
//
// public/js/ui/ownershipModel.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiOwnership(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            var list = FromJson(spec.GetProperty("list")) as List<object>;
            var backups = (Dictionary<string, object>)FromJson(spec.GetProperty("backups"));
            Dictionary<string, object> GetChess(string id) => id != null && chess.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;

            var clean = spec.GetProperty("clean").EnumerateArray()
                .Select(x => (object)OwnershipModel.CleanIds(FromJson(x))).ToList();
            var parseStored = spec.GetProperty("stored").EnumerateArray()
                .Select(x => (object)OwnershipModel.ParseStoredOwnership(FromJson(x))).ToList();
            var toStored = new List<object>
            {
                OwnershipModel.ToStoredOwnership(new List<object> { "b", "a" }), OwnershipModel.ToStoredOwnership(null),
            };
            var sanitize = spec.GetProperty("notOwned").EnumerateArray()
                .Select(x => (object)OwnershipModel.SanitizeNotOwned(FromJson(x), GetChess)).ToList();
            var isOwned = new List<object>
            {
                OwnershipModel.IsOwned(new List<object> { "c_a" }, "c_a"),
                OwnershipModel.IsOwned(new List<object> { "c_a" }, "c_b"),
                OwnershipModel.IsOwned(null, "c_a"),
                OwnershipModel.IsOwned(new List<object> { "c_a" }, "c_c"),
            };
            var setOwned = new List<object>
            {
                OwnershipModel.SetOwned(new List<object> { "c_b", "c_a" }, "c_a"),
                OwnershipModel.SetOwned(new List<object> { "c_b", "c_a" }, "c_c"),
                OwnershipModel.SetOwned(new List<object> { "c_a" }, "c_b", true),
                OwnershipModel.SetOwned(new List<object> { "c_a" }, "c_b", false),
                OwnershipModel.SetOwned(null, "c_a"),
            };
            var roster = OwnershipModel.OwnershipRoster(list);
            var rosterIds = roster.Select(x => ((Dictionary<string, object>)x)["chessId"]).ToList();
            var byTier = OwnershipModel.RosterByTier(roster).Select(g =>
            {
                var d = (Dictionary<string, object>)g;
                var lst = ((List<object>)d["list"]).Select(x => ((Dictionary<string, object>)x)["chessId"]).ToList();
                return (object)new Dictionary<string, object>(StringComparer.Ordinal) { ["tier"] = d["tier"], ["list"] = lst };
            }).ToList();
            var summary = new List<object>
            {
                OwnershipModel.StandInSummary(chess["c_a"] as Dictionary<string, object>, backups),
                OwnershipModel.StandInSummary(chess["c_b"] as Dictionary<string, object>, backups),
                OwnershipModel.StandInSummary(chess["c_e"] as Dictionary<string, object>, backups),
                OwnershipModel.StandInSummary(chess["c_a"] as Dictionary<string, object>, null),
            };
            var count = new List<object>
            {
                OwnershipModel.NotOwnedCount(new List<object> { "c_a", "zzz" }, roster),
                OwnershipModel.NotOwnedCount(null, roster),
                OwnershipModel.NotOwnedCount(new List<object> { "c_c" }, roster),
            };
            var export = new List<object>
            {
                OwnershipModel.ExportOwnership(new List<object> { "b", "a" }, 0),
                OwnershipModel.ExportOwnership(new List<object> { "b" }, 1700000000123),
                OwnershipModel.ExportOwnership(null, 0),
            };
            var import = new List<object>
            {
                OwnershipModel.ParseOwnershipImport("{\"kind\":\"stronghold.ownership\",\"v\":1,\"notOwned\":[\"b\",\"a\"]}"),
                OwnershipModel.ParseOwnershipImport("[\"b\",\"a\"]"),
                OwnershipModel.ParseOwnershipImport(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["v"] = 1.0, ["notOwned"] = new List<object> { "b" },
                }),
                OwnershipModel.ParseOwnershipImport(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "stronghold.ownership", ["v"] = 2.0, ["notOwned"] = new List<object>(),
                }),
                OwnershipModel.ParseOwnershipImport(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "other", ["notOwned"] = new List<object>(),
                }),
                OwnershipModel.ParseOwnershipImport(new Dictionary<string, object>(StringComparer.Ordinal) { ["v"] = 1.0 }),
                OwnershipModel.ParseOwnershipImport("  "),
                OwnershipModel.ParseOwnershipImport("not json"),
                OwnershipModel.ParseOwnershipImport(new string('x', 70000)),
                OwnershipModel.ParseOwnershipImport(null),
                OwnershipModel.ParseOwnershipImport(5.0),
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pref"] = OwnershipModel.OWNERSHIP_PREF, ["version"] = OwnershipModel.OWNERSHIP_VERSION,
                ["kind"] = OwnershipModel.OWNERSHIP_EXPORT_KIND, ["maxBytes"] = OwnershipModel.OWNERSHIP_IMPORT_MAX_BYTES,
                ["clean"] = clean, ["parseStored"] = parseStored, ["toStored"] = toStored, ["sanitize"] = sanitize,
                ["isOwned"] = isOwned, ["setOwned"] = setOwned, ["roster"] = rosterIds, ["byTier"] = byTier,
                ["summary"] = summary, ["count"] = count, ["export"] = export,
                ["serialize"] = OwnershipModel.SerializeOwnership(new List<object> { "b" }, 0), ["import"] = import,
            };
            CheckStr("ownership", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ownership pure: " + n + " 项");
        return n;
    }
}
