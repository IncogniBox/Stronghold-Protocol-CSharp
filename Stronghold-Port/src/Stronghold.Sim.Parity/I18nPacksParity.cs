// Stronghold.Sim.Parity / I18nPacksParity.cs
//
// shared/i18nPacks.js（语言码 / 清单语言字段 / 回退链 / 脚本族）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareI18nPacks(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var langs = spec.GetProperty("langs").EnumerateArray().Select(FromJson).ToList();
            var lists = spec.GetProperty("lists").EnumerateArray().Select(FromJson).ToList();
            var meta = spec.GetProperty("meta").EnumerateArray().Select(FromJson).ToList();
            var strings = spec.GetProperty("strings").EnumerateArray().Select(FromJson).ToList();
            var chains = spec.GetProperty("chains").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()).ToList();
            var chainMeta = FromJson(spec.GetProperty("chainMeta")) as Dictionary<string, object>;
            var scripts = spec.GetProperty("scripts").EnumerateArray().Select(FromJson).ToList();

            Dictionary<string, object> MetaOf(string code)
                => code != null && chainMeta.TryGetValue(code, out var v) ? v as Dictionary<string, object> : null;

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sourceLang"] = I18nPacks.SOURCE_LANG,
                ["canonical"] = langs.Select(x => (object)I18nPacks.CanonicalLang(x)).ToList(),
                ["isLang"] = langs.Select(x => (object)I18nPacks.IsLangCode(x)).ToList(),
                ["primary"] = new List<object> { "pt-BR", "en", null, "zh-Hant-TW" }
                    .Select(x => (object)I18nPacks.PrimaryLang(x)).ToList(),
                ["langList"] = lists.Select(x => (object)I18nPacks.LangList(x)).ToList(),
                ["langFields"] = meta.Select(m => (object)I18nPacks.LangFields("en", m)).ToList(),
                ["countStrings"] = strings.Select(x => (object)I18nPacks.CountStrings(x)).ToList(),
                ["chains"] = chains.Select(x => (object)I18nPacks.ComputeChain(x, MetaOf, _ => true)).ToList(),
                ["chainsNoFr"] = chains.Select(x => (object)I18nPacks.ComputeChain(x, MetaOf, code => code != "fr")).ToList(),
                ["scripts"] = scripts.Select(x => (object)I18nPacks.ScriptOf(x)).ToList(),
            };
            CheckStr("i18npacks", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("i18npacks pure: " + n + " 项");
        return n;
    }
}
