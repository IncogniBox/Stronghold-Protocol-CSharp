// Stronghold.Sim.Parity / WorkshopDeclsParity.cs
//
// shared/workshop.js 的声明表与记录合并的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static string WdRegexSource(System.Text.RegularExpressions.Regex re) => re.ToString();

    static int CompareWorkshopDecls(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PACK_ID_RE"] = KitShared.M("__re", WdRegexSource(WorkshopDecls.PACK_ID_RE)),
            ["PACK_FIELDS"] = WorkshopDecls.PACK_FIELDS,
            ["PACK_TARGETS"] = WorkshopDecls.PACK_TARGETS,
            ["STARDUST_TARGET_FIELDS"] = WorkshopDecls.STARDUST_TARGET_FIELDS,
            ["STARDUST_CAPABILITY_FIELDS"] = WorkshopDecls.STARDUST_CAPABILITY_FIELDS,
            ["OVERRIDE_ENTRY_RE"] = KitShared.M("__re", WdRegexSource(WorkshopDecls.OVERRIDE_ENTRY_RE)),
            ["VOICE_CDN_FIELDS"] = WorkshopDecls.VOICE_CDN_FIELDS,
            ["VOICE_CDN_AUDIO_EXTS"] = WorkshopDecls.VOICE_CDN_AUDIO_EXTS,
            ["WORKSHOP_PANEL_PREFIX"] = WorkshopDecls.WORKSHOP_PANEL_PREFIX,
            ["ASSETS_SERVER_POLICIES"] = WorkshopDecls.ASSETS_SERVER_POLICIES,
            ["ASSETS_VERIFY_ALGORITHMS"] = WorkshopDecls.ASSETS_VERIFY_ALGORITHMS,
            ["ASSETS_MIRROR_FIELDS"] = WorkshopDecls.ASSETS_MIRROR_FIELDS,
            ["ASSETS_MIRROR_MAX"] = (double)WorkshopDecls.ASSETS_MIRROR_MAX,
            ["ASSETS_MIRROR_ID_RE"] = KitShared.M("__re", WdRegexSource(WorkshopDecls.ASSETS_MIRROR_ID_RE)),
            ["CLIENT_PANEL_SLOTS"] = WorkshopDecls.CLIENT_PANEL_SLOTS,
            ["CLIENT_PANEL_REPEATABLE"] = WorkshopDecls.CLIENT_PANEL_REPEATABLE,
            ["CLIENT_WRAP_COMPONENTS"] = WorkshopDecls.CLIENT_WRAP_COMPONENTS,
            ["CLIENT_WRAP_MODES"] = WorkshopDecls.CLIENT_WRAP_MODES,
            ["CLIENT_SCREEN_FIELDS"] = WorkshopDecls.CLIENT_SCREEN_FIELDS,
            ["CLIENT_SCREEN_ROUTES"] = WorkshopDecls.CLIENT_SCREEN_ROUTES,
            ["CLIENT_PANEL_DATA_TABLES"] = WorkshopDecls.CLIENT_PANEL_DATA_TABLES,
            ["CLIENT_REQUIRES"] = WorkshopDecls.CLIENT_REQUIRES,
            ["ROOM_FIELDS"] = WorkshopDecls.ROOM_FIELDS,
            ["SERVER_MODULE_USES"] = WorkshopDecls.SERVER_MODULE_USES,
            ["MAX_SERVER_MODULES"] = (double)WorkshopDecls.MAX_SERVER_MODULES,
            ["MAX_SERVER_MODULE_CHANNELS"] = (double)WorkshopDecls.MAX_SERVER_MODULE_CHANNELS,
            ["META_KEY_CLASSES"] = WorkshopDecls.META_KEY_CLASSES,
            ["ROUTE_CACHE_POLICIES"] = WorkshopDecls.ROUTE_CACHE_POLICIES,
            ["SERVER_MEMBERS"] = WorkshopDecls.SERVER_MEMBERS,
            ["TRANSPORT_FIELDS"] = WorkshopDecls.TRANSPORT_FIELDS,
            ["TRANSPORT_BOUNDS"] = WorkshopDecls.TRANSPORT_BOUNDS,
            ["MATCH_KIND_FIELDS"] = WorkshopDecls.MATCH_KIND_FIELDS,
            ["MATCH_KIND_ID_RE"] = KitShared.M("__re", WdRegexSource(WorkshopDecls.MATCH_KIND_ID_RE)),
            ["MAX_PACK_MATCH_KINDS"] = (double)WorkshopDecls.MAX_PACK_MATCH_KINDS,
            ["MATCH_KIND_SEATS_MAX"] = (double)WorkshopDecls.MATCH_KIND_SEATS_MAX,
            ["SKIN_FIELDS"] = WorkshopDecls.SKIN_FIELDS,
            ["SKIN_ID_RE"] = KitShared.M("__re", WdRegexSource(WorkshopDecls.SKIN_ID_RE)),
            ["ART_TABLES"] = WorkshopDecls.ART_TABLES,
            ["OVERRIDE_REPLACE_KEYS"] = WorkshopDecls.OVERRIDE_REPLACE_KEYS,
            ["OVERRIDE_KEYED_LISTS"] = WorkshopDecls.OVERRIDE_KEYED_LISTS,
            ["OVERRIDE_UNION_LISTS"] = WorkshopDecls.OVERRIDE_UNION_LISTS,
        };
        CheckStr("workshopdecls.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var merges = new List<object>();
        foreach (var c in spec.GetProperty("merges").EnumerateArray())
        {
            var b = FromJson(c.GetProperty("base"));
            var p = FromJson(c.GetProperty("patch"));
            merges.Add(KitShared.M("base", b, "patch", p, "out", WorkshopDecls.MergeRecord(b, p)));
        }
        CheckStr("workshopdecls.merges", Canon(merges), outs.GetProperty("merges").GetString());
        n++;

        var unknown = new List<object>();
        foreach (var c in spec.GetProperty("unknown").EnumerateArray())
        {
            var b = FromJson(c.GetProperty("base"));
            var p = FromJson(c.GetProperty("patch"));
            unknown.Add(KitShared.M("base", b, "patch", p, "out", WorkshopDecls.UnknownOverrideKeys(b, p)));
        }
        CheckStr("workshopdecls.unknown", Canon(unknown), outs.GetProperty("unknown").GetString());
        n++;

        var strip = new List<object>();
        foreach (var c in spec.GetProperty("strip").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            bool apply = c.GetProperty("apply").GetBoolean();
            bool noBackups = c.GetProperty("noBackups").GetBoolean();
            var data = FromJson(c.GetProperty("before")) as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var r = WorkshopDecls.StripPackOperators(packs, data, apply);
            strip.Add(KitShared.M("packs", packs, "apply", apply, "noBackups", noBackups,
                "before", FromJson(c.GetProperty("before")), "out", r, "data", data));
        }
        CheckStr("workshopdecls.strip", Canon(strip), outs.GetProperty("strip").GetString());
        n++;

        Console.WriteLine("workshopDecls 对拍 " + n + " 组");
        return n;
    }
}
