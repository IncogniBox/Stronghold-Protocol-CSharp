// Stronghold.Sim / Packs.cs
//
// 逐行移植自原工程 shared/packs.js：语言包的索引（GET /packs/index.json）与客户端读取。
// 清单本身（manifest 1）由 Manifests.ReadPackManifest 读取；这里只做条目、正文与回读。
// languageName 来自 Intl：用 Manifests.LanguageName 委托（缺省恒等），对拍夹具一律带名字。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Packs
    {
        public const double PACK_INDEX_VERSION = 1;
        public const string PACK_INDEX_FILE = "index.json";
        public const string PACKS_URL = "/packs/";

        static readonly Regex LOCAL_URL = new Regex("^/(?!/)[^\\s\\\\]*$", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        static string Str(object v, int max = 200)
        {
            if (!(v is string s) || !Truthy(s.Trim())) return "";
            var t = s.Trim();
            return t.Length > max ? t.Substring(0, max) : t;
        }

        /// <summary>JS 模板字符串里的值（缺键按 undefined）。</summary>
        static string KeyText(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "undefined" : v.ToString();
        }

        /// <summary>一个包的清单（manifest 1）：直接交给 shared/plugins/manifest.js 的读取。</summary>
        public static Dictionary<string, object> NormalizeManifest(object raw, bool present, Dictionary<string, object> ctx)
            => Manifests.ReadPackManifest(raw, present, ctx);

        /// <summary>一个包的索引条目：清单里客户端可知道的部分，files 换成 URL，外加该类型的额外字段。</summary>
        public static Dictionary<string, object> PackIndexEntry(Dictionary<string, object> manifest, Dictionary<string, object> extra)
        {
            var e = KitShared.M(
                "id", Get(manifest, "id"), "type", Get(manifest, "type"),
                "name", Get(manifest, "name"), "englishName", Get(manifest, "englishName"));
            if (Truthy(Get(manifest, "version"))) e["version"] = Get(manifest, "version");
            if (Truthy(Get(manifest, "app"))) e["app"] = Get(manifest, "app");
            e["compatible"] = Get(manifest, "compatible");
            if (Get(manifest, "authors") is List<object> authors && authors.Count > 0) e["authors"] = authors;
            if (Truthy(Get(manifest, "credits"))) e["credits"] = Get(manifest, "credits");
            if (Truthy(Get(manifest, "license"))) e["license"] = Get(manifest, "license");
            if (Equals(Get(manifest, "type"), "lang"))
            {
                e["lang"] = Get(manifest, "lang");
                // JS 只有在清单带 `base` 这一格时才写（值可以是 null）；LangFields 现在也按「有没有键」表达。
                if (manifest.TryGetValue("base", out var baseVal)) e["base"] = baseVal;
                e["fallback"] = Get(manifest, "fallback") ?? new List<object>();
                if (Truthy(Get(manifest, "complete"))) e["complete"] = true;
                if (Truthy(Get(manifest, "machineTranslated"))) e["machineTranslated"] = true;
                if (Truthy(Get(manifest, "numberUnits"))) e["numberUnits"] = Get(manifest, "numberUnits");
                e["strings"] = (extra != null ? Get(extra, "strings") : null) ?? 0.0;
            }
            e["files"] = extra != null && Get(extra, "files") is Dictionary<string, object> files
                ? new Dictionary<string, object>(files, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            return e;
        }

        /// <summary>索引正文：{ version, app, packs } —— 按 type 再按 id 排序（稳定）。</summary>
        public static Dictionary<string, object> BuildPackIndex(List<object> entries, Dictionary<string, object> opts = null)
        {
            var app = opts != null && opts.ContainsKey("app") ? Get(opts, "app") : Constants.APP_VERSION;
            var indexed = (entries ?? new List<object>()).Select((e, i) => (e, i)).ToList();
            indexed.Sort((x, y) =>
            {
                int c = string.CompareOrdinal(KeyOf(x.e), KeyOf(y.e));
                return c != 0 ? c : x.i - y.i;
            });
            return KitShared.M("version", PACK_INDEX_VERSION, "app", app,
                "packs", indexed.Select(x => x.e).ToList());
        }

        static string KeyOf(object e) => KeyText(Get(e, "type")) + "\u0000" + KeyText(Get(e, "id"));

        static bool IsLocalUrl(object u) => u is string s && s.Length <= 300 && LOCAL_URL.IsMatch(s);

        /// <summary>读一个收到的索引：字段合格的受支持类型条目，其余丢弃；可只留一个类型。</summary>
        public static List<object> ReadPackIndex(object json, string type)
        {
            var list = IsObj(json) && Get(json, "packs") is List<object> ps ? ps : new List<object>();
            var outp = new List<object>();
            foreach (var eRaw in list)
            {
                if (!(eRaw is Dictionary<string, object> e)) continue;
                if (!Manifests.IsPackId(Get(e, "id"))) continue;
                var et = Get(e, "type");
                var kind = et is string ts && Manifests.PACK_TYPES.TryGetValue(ts, out var k) ? k : null;
                if (!Equals(Get(kind, "status"), "supported")) continue;
                if (!string.IsNullOrEmpty(type) && !Equals(et, type)) continue;
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Get(e, "files") is Dictionary<string, object> given)
                    foreach (var kv in given)
                        if (IsLocalUrl(kv.Value)) files[kv.Key] = kv.Value;
                if (Equals(et, "lang") && (!I18nPacks.IsLangCode(Get(e, "lang"))
                    || Equals(Get(e, "lang"), I18nPacks.SOURCE_LANG) || !Truthy(Get(files, "ui")))) continue;
                outp.Add(new Dictionary<string, object>(e, StringComparer.Ordinal) { ["files"] = files });
            }
            return outp;
        }

        /// <summary>客户端为一个语言条目注册的语言元数据（shared/i18n.js registerLangs）。</summary>
        public static Dictionary<string, object> LangMetaOf(Dictionary<string, object> e)
        {
            var code = Get(e, "lang") as string;
            var meta = new Dictionary<string, object>(I18nPacks.LangFields(code, e), StringComparer.Ordinal);
            meta["code"] = Get(e, "lang");
            var name = Str(Get(e, "name"), 60);
            meta["name"] = name.Length > 0 ? name : Manifests.LanguageName(code ?? "", code ?? "");
            var en = Str(Get(e, "englishName"), 60);
            meta["englishName"] = en.Length > 0 ? en : Manifests.LanguageName(code ?? "", "en");
            meta["authors"] = Get(e, "authors") is List<object> authors
                ? authors.Select(a => (object)Str(a)).Where(Truthy).Take(32).ToList()
                : new List<object>();
            meta["version"] = Str(Get(e, "version"), 40);
            meta["app"] = Str(Get(e, "app"), 60);
            meta["compatible"] = !Equals(Get(e, "compatible"), false);
            var strings = Get(e, "strings");
            if (strings is double d && !double.IsNaN(d) && !double.IsInfinity(d)) meta["strings"] = strings;
            var files = Get(e, "files") as Dictionary<string, object>;
            meta["data"] = Truthy(Get(files, "data")) || Truthy(Get(files, "dataOverlay"));
            // JS 读 `e.files?.ui`：没有文件表 / 没有这一格时属性是 undefined（序列化丢掉）——只在该格存在时写。
            if (files != null && files.TryGetValue("ui", out var uiVal)) meta["ui"] = uiVal;
            if (files != null && files.TryGetValue("uiOverlay", out var uiOverlayVal)) meta["uiOverlay"] = uiOverlayVal;
            if (files != null && files.TryGetValue("data", out var dataUrlVal)) meta["dataUrl"] = dataUrlVal;
            if (files != null && files.TryGetValue("dataOverlay", out var dataOverlayVal)) meta["dataOverlayUrl"] = dataOverlayVal;
            if (e.TryGetValue("id", out var packIdVal)) meta["packId"] = packIdVal;
            return meta;
        }
    }
}
