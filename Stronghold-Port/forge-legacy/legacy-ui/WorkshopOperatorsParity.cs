// Stronghold.Sim.Parity / WorkshopOperatorsParity.cs
//
// shared/workshop.js 的自选池干员条目与助战池条目对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopOperators(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var operators = new List<object>();
        foreach (var c in spec.GetProperty("operators").EnumerateArray())
        {
            var data = FromJson(c.GetProperty("data"));
            var packs = FromJson(c.GetProperty("packs"));
            operators.Add(KitShared.M("data", data, "packs", packs,
                "out", WorkshopOperators.WorkshopOperatorEntries(data, packs)));
        }
        CheckStr("workshopoperators.operators", Canon(operators), outs.GetProperty("operators").GetString());
        n++;

        var support = new List<object>();
        foreach (var c in spec.GetProperty("support").EnumerateArray())
        {
            var data = FromJson(c.GetProperty("data"));
            var packs = FromJson(c.GetProperty("packs"));
            support.Add(KitShared.M("data", data, "packs", packs,
                "out", WorkshopSupport.WorkshopSupportEntries(data, packs)));
        }
        CheckStr("workshopoperators.support", Canon(support), outs.GetProperty("support").GetString());
        n++;

        Console.WriteLine("workshopOperators 对拍 " + n + " 组");
        return n;
    }
}
