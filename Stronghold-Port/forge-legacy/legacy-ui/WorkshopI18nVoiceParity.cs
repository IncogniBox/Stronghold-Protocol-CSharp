// Stronghold.Sim.Parity / WorkshopI18nVoiceParity.cs
//
// shared/workshop.js 第二组纯函数的对拍：包 i18n 解析/合并、语音索引、试玩直送索引、包 id 仲裁序。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopI18nVoice(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var byCases = new List<object>();
        foreach (var c in spec.GetProperty("byCases").EnumerateArray())
        {
            var a = FromJson(c.GetProperty("a"));
            var b = FromJson(c.GetProperty("b"));
            byCases.Add(KitShared.M("a", a, "b", b, "out", (double)WorkshopI18nVoice.ByPackId(a, b)));
        }
        CheckStr("workshopi18n.byCases", Canon(byCases), outs.GetProperty("byCases").GetString());
        n++;

        var parseI18n = new List<object>();
        foreach (var c in spec.GetProperty("parseI18n").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            var r = WorkshopI18nVoice.ParsePackI18n(packs);
            var langs = new List<object>();
            foreach (var kv in (Dictionary<string, object>)r["langs"])
            {
                var holder = (Dictionary<string, object>)kv.Value;
                langs.Add(new List<object> { kv.Key, KitShared.M("pack", holder["pack"], "file", holder["file"]) });
            }
            parseI18n.Add(KitShared.M("packs", packs, "langs", langs, "overridden", r["overridden"]));
        }
        CheckStr("workshopi18n.parseI18n", Canon(parseI18n), outs.GetProperty("parseI18n").GetString());
        n++;

        var merges = new List<object>();
        foreach (var c in spec.GetProperty("merges").EnumerateArray())
        {
            var baseObj = FromJson(c.GetProperty("base"));
            bool hasEntries = c.GetProperty("hasEntries").GetBoolean();
            object entries = hasEntries ? FromJson(c.GetProperty("entries")) : WorkshopI18nVoice.Undefined;
            merges.Add(KitShared.M("base", baseObj, "entries", hasEntries ? entries : null, "hasEntries", hasEntries,
                "out", WorkshopI18nVoice.MergeWorkshopI18n(baseObj, entries, "p", "en")));
        }
        CheckStr("workshopi18n.merges", Canon(merges), outs.GetProperty("merges").GetString());
        n++;

        var i18nFiles = new List<object>();
        foreach (var c in spec.GetProperty("i18nFiles").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            var fileMap = FromJson(c.GetProperty("files")) as Dictionary<string, object>;
            var baseMap = FromJson(c.GetProperty("bases")) as Dictionary<string, object>;
            Func<string, string, object> readFile = (pack, file) =>
                fileMap.TryGetValue(pack + "/" + file, out var v) ? v : null;
            Func<string, object> readBase = (lang) => baseMap.TryGetValue(lang, out var v) ? v : null;
            var r = WorkshopI18nVoice.WorkshopI18nFiles(packs, readFile, readBase);
            var filePairs = new List<object>();
            foreach (var kv in (Dictionary<string, object>)r["files"])
                filePairs.Add(new List<object> { kv.Key, kv.Value });
            i18nFiles.Add(KitShared.M("packs", packs, "files", fileMap, "bases", baseMap,
                "out", KitShared.M("files", filePairs, "added", r["added"], "conflicts", r["conflicts"],
                    "skippedSame", r["skippedSame"], "errors", r["errors"])));
        }
        CheckStr("workshopi18n.i18nFiles", Canon(i18nFiles), outs.GetProperty("i18nFiles").GetString());
        n++;

        var voiceIndex = new List<object>();
        foreach (var c in spec.GetProperty("voiceIndex").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            string prefix = opts.TryGetValue("prefix", out var p) && p is string ps ? ps : WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX;
            string lang = opts.TryGetValue("lang", out var l) && l is string ls ? ls : null;
            voiceIndex.Add(KitShared.M("packs", packs, "opts", opts,
                "out", WorkshopI18nVoice.WorkshopVoiceIndex(packs, prefix, lang)));
        }
        CheckStr("workshopi18n.voiceIndex", Canon(voiceIndex), outs.GetProperty("voiceIndex").GetString());
        n++;

        var voiceLangIndex = new List<object>();
        foreach (var c in spec.GetProperty("voiceLangIndex").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            string prefix = opts.TryGetValue("prefix", out var p) && p is string ps ? ps : WorkshopI18nVoice.WORKSHOP_MEDIA_PREFIX;
            voiceLangIndex.Add(KitShared.M("packs", packs, "opts", opts,
                "out", WorkshopI18nVoice.WorkshopVoiceLangIndex(packs, prefix)));
        }
        CheckStr("workshopi18n.voiceLangIndex", Canon(voiceLangIndex), outs.GetProperty("voiceLangIndex").GetString());
        n++;

        var playtestIndex = new List<object>();
        foreach (var c in spec.GetProperty("playtestIndex").EnumerateArray())
        {
            var packs = FromJson(c.GetProperty("packs"));
            playtestIndex.Add(KitShared.M("packs", packs, "out", WorkshopI18nVoice.WorkshopPlaytestIndex(packs)));
        }
        CheckStr("workshopi18n.playtestIndex", Canon(playtestIndex), outs.GetProperty("playtestIndex").GetString());
        n++;

        Console.WriteLine("workshopI18nVoice 对拍 " + n + " 组");
        return n;
    }
}
