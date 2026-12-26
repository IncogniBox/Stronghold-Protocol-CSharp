// Stronghold.Sim.Parity / WorkshopPathsParity.cs
//
// shared/workshop.js 的路径判据、stableStringList 与 assets 声明解析对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopPaths(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var pathsSpec = spec.GetProperty("paths");
        var paths = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var group in new[] { "asset", "relative", "module", "serverModule" })
        {
            var rows = new List<object>();
            foreach (var c in pathsSpec.GetProperty(group).EnumerateArray())
            {
                var p = FromJson(c.GetProperty("p"));
                bool ok = group == "asset" ? WorkshopPaths.IsSafeAssetPath(p)
                    : group == "relative" ? WorkshopPaths.IsSafeRelativePath(p)
                    : group == "module" ? WorkshopPaths.IsSafeModulePath(p)
                    : WorkshopPaths.IsSafeServerModulePath(p);
                rows.Add(KitShared.M("p", p, "out", ok));
            }
            paths[group] = rows;
        }
        var stableRows = new List<object>();
        foreach (var c in pathsSpec.GetProperty("stable").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            stableRows.Add(KitShared.M("v", v, "out", WorkshopPaths.StableStringList(v)));
        }
        paths["stable"] = stableRows;
        CheckStr("workshoppaths.paths", Canon(paths), outs.GetProperty("paths").GetString());
        n++;

        var assets = new List<object>();
        foreach (var c in spec.GetProperty("assets").EnumerateArray())
        {
            var raw = FromJson(c.GetProperty("input"));
            assets.Add(KitShared.M("input", raw, "out", WorkshopPaths.ParseAssetsDecl(raw)));
        }
        CheckStr("workshoppaths.assets", Canon(assets), outs.GetProperty("assets").GetString());
        n++;

        var mirrors = new List<object>();
        foreach (var c in spec.GetProperty("mirrors").EnumerateArray())
        {
            var raw = FromJson(c.GetProperty("input"));
            mirrors.Add(KitShared.M("input", raw, "out", WorkshopPaths.ParseAssetsDecl(raw)));
        }
        CheckStr("workshoppaths.mirrors", Canon(mirrors), outs.GetProperty("mirrors").GetString());
        n++;

        Console.WriteLine("workshopPaths 对拍 " + n + " 组");
        return n;
    }
}
