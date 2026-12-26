// Stronghold.Sim.Parity / WorkshopNormalizeParity.cs
//
// shared/workshop.js 的 normalizePackManifest 对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopNormalize(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var cases = check.GetProperty("spec").GetProperty("cases");
        var expected = check.GetProperty("expected");
        int n = 0;
        int i = 0;
        foreach (var c in cases.EnumerateArray())
        {
            var input = FromJson(c.GetProperty("input"));
            var dirName = c.GetProperty("dirName").GetString();
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var outp = WorkshopNormalize.NormalizePackManifest(input, dirName, opts);
            var row = KitShared.M("input", input, "dirName", dirName, "opts", opts, "out", outp);
            var want = FromJson(expected[i]);
            if (Canon(row) != Canon(want))
                Fail("workshopnormalize.cases[" + i + "] got=" + Canon(row) + " want=" + Canon(want));
            i++;
            n++;
        }
        Console.WriteLine("workshopNormalize 对拍 " + n + " 组");
        return n;
    }
}
