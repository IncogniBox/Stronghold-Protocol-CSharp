// Stronghold.Sim.Parity / ModSurfaceParity.cs
//
// shared/modSurface.js 的对拍：包面清单（47 条）/ id 索引 / 冻结账本 / 账本判据 / 锚点符号表。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareModSurface(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        // ---- 47 条表面（整表逐字比较） ----
        CheckStr("modsurface.table", Canon(ModSurface.MOD_SURFACE), outs.GetProperty("table").GetString());
        n++;

        // ---- id 索引 ----
        var byIdKeys = new List<object>();
        foreach (var kv in ModSurface.MOD_SURFACE_BY_ID) byIdKeys.Add(kv.Key);
        CheckStr("modsurface.byIdKeys", Canon(byIdKeys), outs.GetProperty("byIdKeys").GetString());
        n++;

        var ids = new List<object>();
        foreach (var id in ModSurface.MOD_SURFACE_IDS) ids.Add(id);
        CheckStr("modsurface.ids", Canon(ids), outs.GetProperty("ids").GetString());
        n++;

        // ---- 冻结账本 ----
        CheckStr("modsurface.frozen", Canon(ModSurface.MOD_SURFACE_FROZEN), outs.GetProperty("frozen").GetString());
        n++;

        // ---- 锚点符号表 ----
        var anchors = new List<object>();
        foreach (var a in ModSurface.ModSurfaceAnchorSymbols()) anchors.Add(a);
        CheckStr("modsurface.anchors", Canon(anchors), outs.GetProperty("anchors").GetString());
        n++;

        // ---- 账本判据 ----
        var ledger = new List<object>();
        foreach (var c in spec.GetProperty("ledger").EnumerateArray())
        {
            List<string> cases = null;
            if (c.GetProperty("ids").ValueKind != JsonValueKind.Null)
            {
                cases = new List<string>();
                foreach (var x in c.GetProperty("ids").EnumerateArray()) cases.Add(x.GetString());
            }
            object gen = c.GetProperty("gen").ValueKind == JsonValueKind.Number
                ? (object)c.GetProperty("gen").GetDouble()
                : c.GetProperty("gen").GetString();
            var outList = new List<object>();
            foreach (var msg in ModSurface.SurfaceLedgerIssues(cases, gen)) outList.Add(msg);
            var idsObj = new List<object>();
            if (cases != null) foreach (var x in cases) idsObj.Add(x);
            ledger.Add(KitShared.M(
                "ids", cases == null ? null : idsObj,
                "gen", gen,
                "out", outList));
        }
        CheckStr("modsurface.ledger", Canon(ledger), outs.GetProperty("ledger").GetString());
        n++;

        Console.WriteLine("modSurface 对拍 " + n + " 组");
        return n;
    }
}
