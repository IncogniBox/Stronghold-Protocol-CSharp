// Stronghold.Sim.Parity / WorkshopArtParity.cs
//
// shared/workshop.js 的 workshopArtIndex（外观素材索引与形状转换）对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopArt(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var cases = new List<object>();
        foreach (var c in spec.GetProperty("cases").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            string prefix = opts.TryGetValue("prefix", out var p) && p is string ps
                ? ps : WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX;
            cases.Add(KitShared.M("packs", packs, "opts", opts,
                "out", WorkshopArt.WorkshopArtIndex(packs, prefix)));
        }
        CheckStr("workshopart.cases", Canon(cases), outs.GetProperty("cases").GetString());
        n++;

        Console.WriteLine("workshopArt 对拍 " + n + " 组");
        return n;
    }
}
