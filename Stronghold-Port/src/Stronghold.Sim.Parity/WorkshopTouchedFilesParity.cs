// Stronghold.Sim.Parity / WorkshopTouchedFilesParity.cs
//
// server/workshop.js `workshopTouchedFiles(loaded)` 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopTouched(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var loaded = FromJson(cs.GetProperty("loaded")) as Dictionary<string, object>
                             ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var list = WorkshopTouchedFiles.TouchedFiles(loaded);
                var shaped = new List<object>();
                foreach (var s in list) shaped.Add(s);
                outs.Add(shaped);
            }
            CheckStr("workshoptouched", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshoptouched 对拍 " + n + " 项");
        return n;
    }
}
