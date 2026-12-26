// Stronghold.Sim.Parity / GuideParity.cs
//
// ui/guide.js 的纯逻辑对拍：目录 / 扁平页表 / 阶段 / 预载 / 页号归一 / 下标 / 按键。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static string GuideNextArt(List<string> urls, ICollection<string> failed)
    {
        if (urls == null) return null;
        foreach (var u in urls)
            if (!string.IsNullOrEmpty(u) && (failed == null || !failed.Contains(u))) return u;
        return null;
    }

    static int CompareGuide(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var missing = spec.GetProperty("missing").EnumerateArray().Select(x => x.GetString())
                .ToHashSet(StringComparer.Ordinal);
            Func<string, string, List<string>> artUrls = (group, key) => missing.Contains(key)
                ? new List<string>()
                : new List<string> { "local/guide/" + key + ".png", "mirror/guide/" + key + ".png" };

            var stages = spec.GetProperty("stageCases").EnumerateArray().Select(x =>
            {
                object page = FromJson(x.GetProperty("page"));
                var failed = x.GetProperty("failed").EnumerateArray().Select(f => f.GetString())
                    .ToHashSet(StringComparer.Ordinal);
                return (object)UiGuide.GuideStage(page, failed, GuideNextArt);
            }).ToList();

            var preload = spec.GetProperty("preloadCases").EnumerateArray().Select(x =>
            {
                object pages = FromJson(x.GetProperty("pages"));
                double i = x.GetProperty("i").ValueKind == JsonValueKind.Number ? x.GetProperty("i").GetDouble() : 0;
                var failed = x.GetProperty("failed").EnumerateArray().Select(f => f.GetString())
                    .ToHashSet(StringComparer.Ordinal);
                return (object)UiGuide.GuidePreloadUrl(pages, i, failed, GuideNextArt);
            }).ToList();

            var open = spec.GetProperty("openCases").EnumerateArray()
                .Select(x => (object)UiGuide.OpenPage(FromJson(x))).ToList();

            var index = spec.GetProperty("indexCases").EnumerateArray()
                .Select(x => (object)UiGuide.GuideIndex(FromJson(x[0]), (int)x[1].GetDouble())).ToList();

            var keys = spec.GetProperty("keyCases").EnumerateArray().Select(x =>
            {
                var mods = x[1];
                bool ctrl = mods.TryGetProperty("ctrl", out var cc) && cc.ValueKind == JsonValueKind.True;
                bool meta = mods.TryGetProperty("meta", out var mm) && mm.ValueKind == JsonValueKind.True;
                bool alt = mods.TryGetProperty("alt", out var aa) && aa.ValueKind == JsonValueKind.True;
                return (object)UiGuide.GuideKey(FromJson(x[0]), ctrl, meta, alt,
                    (int)x[2].GetDouble(), (int)x[3].GetDouble());
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["chapters"] = UiGuide.GUIDE_CHAPTERS.Select(ch => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = ch.id, ["name"] = ch.name, ["micro"] = ch.micro,
                    ["pages"] = ch.pages.Select(p => (object)new List<object> { p.key, p.title }).ToList(),
                }).ToList(),
                ["pages"] = UiGuide.GuidePages(artUrls),
                ["stages"] = stages,
                ["preload"] = preload,
                ["open"] = open,
                ["index"] = index,
                ["keys"] = keys,
            };
            CheckStr("guide", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("guide 对拍 " + n + " 项");
        return n;
    }
}
