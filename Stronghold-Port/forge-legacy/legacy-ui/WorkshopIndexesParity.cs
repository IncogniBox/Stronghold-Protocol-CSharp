// Stronghold.Sim.Parity / WorkshopIndexesParity.cs
//
// shared/workshop.js 的包图标索引、跨包裁决与报告摘要的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopIndexes(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var bondIcons = new List<object>();
        foreach (var c in spec.GetProperty("bondIcons").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            string prefix = opts.TryGetValue("prefix", out var p) && p is string ps
                ? ps : WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX;
            bondIcons.Add(KitShared.M("packs", packs, "opts", opts,
                "out", WorkshopIndexes.WorkshopBondIconIndex(packs, prefix)));
        }
        CheckStr("workshopindexes.bondIcons", Canon(bondIcons), outs.GetProperty("bondIcons").GetString());
        n++;

        var itemIcons = new List<object>();
        foreach (var c in spec.GetProperty("itemIcons").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            string prefix = opts.TryGetValue("prefix", out var p) && p is string ps
                ? ps : WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX;
            itemIcons.Add(KitShared.M("packs", packs, "opts", opts,
                "out", WorkshopIndexes.WorkshopItemIconIndex(packs, prefix)));
        }
        CheckStr("workshopindexes.itemIcons", Canon(itemIcons), outs.GetProperty("itemIcons").GetString());
        n++;

        var adjudicate = new List<object>();
        foreach (var c in spec.GetProperty("adjudicate").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            adjudicate.Add(KitShared.M("packs", packs, "out", WorkshopGraph.AdjudicatePackGraph(packs)));
        }
        CheckStr("workshopindexes.adjudicate", Canon(adjudicate), outs.GetProperty("adjudicate").GetString());
        n++;

        var summaries = new List<object>();
        foreach (var c in spec.GetProperty("summaries").EnumerateArray())
        {
            var report = FromJson(c.GetProperty("report"));
            summaries.Add(KitShared.M("report", report, "out", WorkshopSummary.Line(report)));
        }
        CheckStr("workshopindexes.summaries", Canon(summaries), outs.GetProperty("summaries").GetString());
        n++;

        Console.WriteLine("workshopIndexes 对拍 " + n + " 组");
        return n;
    }
}
