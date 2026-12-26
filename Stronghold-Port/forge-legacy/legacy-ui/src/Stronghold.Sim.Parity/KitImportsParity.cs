// Stronghold.Sim.Parity / KitImportsParity.cs
//
// shared/kitImports.js 的对拍：白名单表 / 包相对判定 / 声明与动态 import 扫描 / 裁决与拒绝理由 /
// import map / 服务端窄重写。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static string KNStr(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetString();

    static List<object> KObjList(IEnumerable<string> xs)
    {
        var l = new List<object>();
        foreach (var x in xs) l.Add(x);
        return l;
    }

    static List<object> KPairList(List<(string specifier, string file)> files)
    {
        var l = new List<object>();
        foreach (var e in files) l.Add(KitShared.L(e.specifier, e.file));
        return l;
    }

    /// <summary>按白名单顺序列出 targets（JS 的 Map 保持插入顺序）。</summary>
    static List<object> KTargetPairs(List<(string specifier, string file)> files, Dictionary<string, string> targets)
    {
        var l = new List<object>();
        foreach (var e in files) l.Add(KitShared.L(e.specifier, targets[e.specifier]));
        return l;
    }

    static int CompareKitImports(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        // ---- 表与文案 ----
        var mapObj = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in KitImports.KitImportMap()) mapObj[kv.Key] = kv.Value;

        var tables = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["prefixes"] = KitShared.M(
                "kit", KObjList(KitImports.KIT_IMPORT_PREFIXES),
                "battle", KObjList(KitImports.BATTLE_IMPORT_PREFIXES),
                "room", KObjList(KitImports.ROOM_IMPORT_PREFIXES)),
            ["relativeText"] = KitImports.kitImportRelativeText,
            ["files"] = KitShared.M(
                "kit", KPairList(KitImports.KIT_IMPORT_FILES),
                "battle", KPairList(KitImports.BATTLE_IMPORT_FILES),
                "room", KPairList(KitImports.ROOM_IMPORT_FILES)),
            ["allowed"] = KitShared.M(
                "kit", KObjList(KitImports.KIT_IMPORT_ALLOWED),
                "battle", KObjList(KitImports.BATTLE_IMPORT_ALLOWED),
                "room", KObjList(KitImports.ROOM_IMPORT_ALLOWED)),
            ["allowedText"] = KitShared.M(
                "kit", KitImports.KitImportAllowedText(),
                "battle", KitImports.BattleImportAllowedText(),
                "room", KitImports.RoomImportAllowedText()),
            ["targets"] = KitShared.M(
                "kit", KTargetPairs(KitImports.KIT_IMPORT_FILES, KitImports.KIT_IMPORT_TARGETS),
                "battle", KTargetPairs(KitImports.BATTLE_IMPORT_FILES, KitImports.BATTLE_IMPORT_TARGETS),
                "room", KTargetPairs(KitImports.ROOM_IMPORT_FILES, KitImports.ROOM_IMPORT_TARGETS)),
            ["map"] = mapObj,
        };
        CheckStr("kitimports.tables", Canon(tables), outs.GetProperty("tables").GetString());
        n++;

        // ---- 包相对判定 ----
        var relative = new List<object>();
        foreach (var c in spec.GetProperty("relative").EnumerateArray())
        {
            var s = KNStr(c.GetProperty("s"));
            relative.Add(KitShared.M(
                "s", s,
                "out", c.GetProperty("out").GetBoolean(),
                "path", KitImports.PackRelativePath(s)));
        }
        CheckStr("kitimports.relative", Canon(relative), outs.GetProperty("relative").GetString());
        n++;

        // ---- 声明 / 动态 import / require ----
        var declarations = new List<object>();
        foreach (var c in spec.GetProperty("declarations").EnumerateArray())
        {
            var src = c.GetProperty("src").GetString();
            var decls = new List<object>();
            foreach (var d in KitImports.KitImportDeclarations(src))
            {
                decls.Add(KitShared.M(
                    "specifier", d.specifier,
                    "specStart", (double)d.specStart,
                    "quote", d.quote,
                    "declaration", d.declaration,
                    "declStart", (double)d.declStart));
            }
            var dynamic = new List<object>();
            foreach (var at in KitImports.KitDynamicImports(src)) dynamic.Add((double)at);
            var require = new List<object>();
            foreach (var at in KitImports.KitRequireCalls(src)) require.Add((double)at);
            declarations.Add(KitShared.M("src", src, "decls", decls, "dynamic", dynamic, "require", require));
        }
        CheckStr("kitimports.declarations", Canon(declarations), outs.GetProperty("declarations").GetString());
        n++;

        // ---- 裁决 ----
        var issues = new List<object>();
        foreach (var c in spec.GetProperty("issues").EnumerateArray())
        {
            var mode = c.GetProperty("mode").GetString();
            var src = c.GetProperty("src").GetString();
            List<KitImports.ImportIssue> got;
            if (mode == "battle")
                got = KitImports.KitImportIssues(src, null, KitImports.BATTLE_IMPORT_TARGETS, KitImports.BattleImportAllowedText, false);
            else if (mode == "room")
                got = KitImports.KitImportIssues(src, null, KitImports.ROOM_IMPORT_TARGETS, KitImports.RoomImportAllowedText);
            else
                got = KitImports.KitImportIssues(src);
            var list = new List<object>();
            foreach (var it in got) list.Add(KitShared.M("code", it.code, "reason", it.reason));
            issues.Add(KitShared.M("mode", mode, "src", src, "out", list));
        }
        CheckStr("kitimports.issues", Canon(issues), outs.GetProperty("issues").GetString());
        n++;

        // ---- 拒绝理由 ----
        var reasons = new List<object>();
        foreach (var c in spec.GetProperty("reasons").EnumerateArray())
        {
            var s = KNStr(c.GetProperty("spec"));
            bool allowRelative = c.GetProperty("allowRelative").GetBoolean();
            reasons.Add(KitShared.M(
                "spec", s,
                "allowRelative", allowRelative,
                "out", KitImports.KitImportUnavailableReason(s, null, allowRelative)));
        }
        CheckStr("kitimports.reasons", Canon(reasons), outs.GetProperty("reasons").GetString());
        n++;

        // ---- 单条查找 ----
        var targets = new List<object>();
        foreach (var c in spec.GetProperty("targets").EnumerateArray())
        {
            var s = KNStr(c.GetProperty("s"));
            targets.Add(KitShared.M("s", s, "out", KitImports.KitImportTarget(s)));
        }
        CheckStr("kitimports.targets", Canon(targets), outs.GetProperty("targets").GetString());
        n++;

        // ---- 浏览器 URL ----
        var browserUrl = new List<object>();
        foreach (var c in spec.GetProperty("browserUrl").EnumerateArray())
        {
            var f = c.GetProperty("f").GetString();
            browserUrl.Add(KitShared.M("f", f, "out", KitImports.KitImportBrowserUrl(f)));
        }
        CheckStr("kitimports.browserUrl", Canon(browserUrl), outs.GetProperty("browserUrl").GetString());
        n++;

        // ---- 窄重写 ----
        var rewrites = new List<object>();
        foreach (var c in spec.GetProperty("rewrites").EnumerateArray())
        {
            var src = c.GetProperty("src").GetString();
            var urlMode = c.GetProperty("urlMode").GetString();
            var relMode = c.GetProperty("relMode").GetString();
            Func<string, string> urlOf = f => "file:///repo/" + f;
            if (urlMode == "emptyTier1")
                urlOf = f => f.IndexOf("tier1", StringComparison.Ordinal) >= 0 ? "" : "file:///repo/" + f;
            Func<string, string> rel = null;
            if (relMode == "plain")
                rel = s => "file:///pack/kits/" + s.Substring(2);
            else if (relMode == "nullUtil")
                rel = s => s.EndsWith("util.js", StringComparison.Ordinal) ? null : "file:///pack/kits/" + s.Substring(2);
            rewrites.Add(KitShared.M(
                "src", src,
                "urlMode", urlMode,
                "relMode", relMode,
                "out", KitImports.RewriteKitImports(src, urlOf, null, rel)));
        }
        CheckStr("kitimports.rewrites", Canon(rewrites), outs.GetProperty("rewrites").GetString());
        n++;

        Console.WriteLine("kitImports 对拍 " + n + " 组");
        return n;
    }
}
