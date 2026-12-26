// Stronghold.Sim.Parity / WorkshopExtrasParity.cs
//
// shared/workshop.js 第一组纯函数的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> WsObjList(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();

    static int CompareWorkshopExtras(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PACK_UNKNOWN_FIELD_CODE"] = WorkshopExtras.PACK_UNKNOWN_FIELD_CODE,
            ["WORKSHOP_RESOURCE_PREFIX"] = WorkshopExtras.WORKSHOP_RESOURCE_PREFIX,
            ["WORKSHOP_CONTENT_FILES"] = WsObjList(WorkshopExtras.WORKSHOP_CONTENT_FILES),
            ["UNIT_REQUIRED_FIELDS"] = WorkshopExtras.UNIT_REQUIRED_FIELDS,
            ["VARIANT_AXIS_NAMES"] = WsObjList(WorkshopExtras.VARIANT_AXIS_NAMES),
            ["ART_SPINE_URLS"] = WsObjList(WorkshopExtras.ART_SPINE_URLS),
            ["ART_SPINE_LISTS"] = WsObjList(WorkshopExtras.ART_SPINE_LISTS),
            ["ART_SPINE_PASSTHROUGH"] = WorkshopExtras.ART_SPINE_PASSTHROUGH,
            ["ASSETS_FILE_CODES"] = WorkshopExtras.ASSETS_FILE_CODES,
            ["VOICE_CDN_SHA256_RE"] = KitShared.M("__re", PeRegexSource(WorkshopExtras.VOICE_CDN_SHA256_RE)),
            ["ASSETS_MIRROR_SHA256_RE"] = KitShared.M("__re", PeRegexSource(WorkshopExtras.ASSETS_MIRROR_SHA256_RE)),
            ["PACK_CHANNEL_RE"] = KitShared.M("__re", PeRegexSource(WorkshopExtras.PACK_CHANNEL_RE)),
            ["CLIENT_MAX_PANEL_DATA_TABLES"] = (double)WorkshopExtras.CLIENT_MAX_PANEL_DATA_TABLES,
        };
        CheckStr("workshopextras.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var assetUrls = new List<object>();
        foreach (var c in spec.GetProperty("assetUrls").EnumerateArray())
        {
            var packId = FromJson(c.GetProperty("packId"));
            var rel = FromJson(c.GetProperty("rel"));
            assetUrls.Add(KitShared.M("packId", packId, "rel", rel,
                "out", WorkshopExtras.WorkshopAssetUrl(packId, rel)));
        }
        CheckStr("workshopextras.assetUrls", Canon(assetUrls), outs.GetProperty("assetUrls").GetString());
        n++;

        var assetUrlsPrefix = new List<object>();
        foreach (var c in spec.GetProperty("assetUrlsPrefix").EnumerateArray())
        {
            var packId = FromJson(c.GetProperty("packId"));
            var rel = FromJson(c.GetProperty("rel"));
            var prefix = c.GetProperty("prefix").GetString();
            assetUrlsPrefix.Add(KitShared.M("packId", packId, "rel", rel, "prefix", prefix,
                "out", WorkshopExtras.WorkshopAssetUrl(packId, rel, prefix)));
        }
        CheckStr("workshopextras.assetUrlsPrefix", Canon(assetUrlsPrefix), outs.GetProperty("assetUrlsPrefix").GetString());
        n++;

        var deadLinks = new List<object>();
        foreach (var c in spec.GetProperty("deadLinks").EnumerateArray())
        {
            var decl = FromJson(c.GetProperty("decl"));
            deadLinks.Add(KitShared.M("decl", decl, "out", WorkshopExtras.FormNextDeadLink(decl)));
        }
        CheckStr("workshopextras.deadLinks", Canon(deadLinks), outs.GetProperty("deadLinks").GetString());
        n++;

        var playtest = new List<object>();
        foreach (var c in spec.GetProperty("playtest").EnumerateArray())
        {
            var declared = FromJson(c.GetProperty("declared"));
            var overrides = FromJson(c.GetProperty("overrides"));
            var own = FromJson(c.GetProperty("own"));
            playtest.Add(KitShared.M("declared", declared, "overrides", overrides, "own", own,
                "out", WorkshopExtras.PlaytestUnknownIds(declared, overrides, own)));
        }
        CheckStr("workshopextras.playtest", Canon(playtest), outs.GetProperty("playtest").GetString());
        n++;

        var variantNorm = new List<object>();
        foreach (var c in spec.GetProperty("variantNorm").EnumerateArray())
        {
            var json = FromJson(c.GetProperty("json"));
            variantNorm.Add(KitShared.M("json", json, "out", WorkshopExtras.NormalizeVariantDataFile(json)));
        }
        CheckStr("workshopextras.variantNorm", Canon(variantNorm), outs.GetProperty("variantNorm").GetString());
        n++;

        var contentNorm = new List<object>();
        foreach (var c in spec.GetProperty("contentNorm").EnumerateArray())
        {
            var file = c.GetProperty("file").GetString();
            var json = FromJson(c.GetProperty("json"));
            contentNorm.Add(KitShared.M("file", file, "json", json,
                "out", WorkshopExtras.NormalizeContentFile(file, json)));
        }
        CheckStr("workshopextras.contentNorm", Canon(contentNorm), outs.GetProperty("contentNorm").GetString());
        n++;

        var overridable = new List<object>();
        foreach (var c in spec.GetProperty("overridable").EnumerateArray())
        {
            var f = FromJson(c.GetProperty("f"));
            overridable.Add(KitShared.M("f", f, "out", WorkshopExtras.IsOverridableContentFile(f)));
        }
        CheckStr("workshopextras.overridable", Canon(overridable), outs.GetProperty("overridable").GetString());
        n++;

        Console.WriteLine("workshopExtras 对拍 " + n + " 组");
        return n;
    }
}
