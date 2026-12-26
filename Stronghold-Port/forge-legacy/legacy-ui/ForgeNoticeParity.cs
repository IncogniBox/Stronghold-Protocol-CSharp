// Stronghold.Sim.Parity / ForgeNoticeParity.cs
//
// shared/forgeNotice.js 的对拍：声明文本 / _meta / 文件头解析与盖章 / 一行读数。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static readonly Regex ForgeIsoPrefix = new Regex("^\\d{4}-\\d{2}-\\d{2}T", RegexOptions.CultureInvariant);

    static int CompareForgeNotice(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["FORGE_SOURCE"] = ForgeNotice.FORGE_SOURCE,
            ["FORGE_META_SCHEMA"] = (double)ForgeNotice.FORGE_META_SCHEMA,
            ["FORGE_HEADER_TAG"] = ForgeNotice.FORGE_HEADER_TAG,
            ["notice"] = ForgeNotice.ForgeNoticeText(),
        };
        CheckStr("forgenotice.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var meta = new List<object>();
        foreach (var c in spec.GetProperty("meta").EnumerateArray())
        {
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            var outObj = ForgeNotice.ForgeMeta(opts);
            bool strip = !(opts.TryGetValue("now", out var nv) && nv is string ns && ForgeIsoPrefix.IsMatch(ns));
            if (strip) { outObj.Remove("created"); outObj.Remove("modified"); }
            meta.Add(KitShared.M("name", c.GetProperty("name").GetString(), "opts", opts, "stable", outObj));
        }
        CheckStr("forgenotice.meta", Canon(meta), outs.GetProperty("meta").GetString());
        n++;

        var withMeta = new List<object>();
        foreach (var c in spec.GetProperty("withMeta").EnumerateArray())
        {
            var sp = FromJson(c.GetProperty("spec"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            withMeta.Add(KitShared.M("name", c.GetProperty("name").GetString(), "spec", sp, "opts", opts,
                "out", ForgeNotice.WithForgeMeta(sp, opts)));
        }
        CheckStr("forgenotice.withMeta", Canon(withMeta), outs.GetProperty("withMeta").GetString());
        n++;

        var parse = new List<object>();
        foreach (var c in spec.GetProperty("parse").EnumerateArray())
        {
            var src = FromJson(c.GetProperty("src"));
            parse.Add(KitShared.M("src", src, "out", ForgeNotice.ParseForgeHeader(src)));
        }
        CheckStr("forgenotice.parse", Canon(parse), outs.GetProperty("parse").GetString());
        n++;

        var header = new List<object>();
        foreach (var c in spec.GetProperty("header").EnumerateArray())
        {
            var prev = FromJson(c.GetProperty("prev"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            header.Add(KitShared.M("name", c.GetProperty("name").GetString(), "prev", prev, "opts", opts,
                "out", ForgeNotice.ForgeHeader(prev, opts)));
        }
        CheckStr("forgenotice.header", Canon(header), outs.GetProperty("header").GetString());
        n++;

        var stamp = new List<object>();
        foreach (var c in spec.GetProperty("stamp").EnumerateArray())
        {
            var src = FromJson(c.GetProperty("src"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            stamp.Add(KitShared.M("name", c.GetProperty("name").GetString(), "src", src, "opts", opts,
                "out", ForgeNotice.StampForgeHeader(src, opts)));
        }
        CheckStr("forgenotice.stamp", Canon(stamp), outs.GetProperty("stamp").GetString());
        n++;

        var metaLine = new List<object>();
        foreach (var c in spec.GetProperty("metaLine").EnumerateArray())
        {
            var sp = FromJson(c.GetProperty("spec"));
            metaLine.Add(KitShared.M("spec", sp, "out", ForgeNotice.ForgeMetaLine(sp)));
        }
        CheckStr("forgenotice.metaLine", Canon(metaLine), outs.GetProperty("metaLine").GetString());
        n++;

        Console.WriteLine("forgeNotice 对拍 " + n + " 组");
        return n;
    }
}
