// Stronghold.Sim / Manifests.Reader.cs
//
// shared/plugins/manifest.js 的清单读取（第一批：manifest 1 readPackManifest 与它的四个 helper）。
// 语言显示名来自 Intl.DisplayNames（不同 ICU 数据结果不同）：这里用 LanguageName 委托，缺省恒等。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Manifests
    {
        /// <summary>语言码 → 显示名（原模块用 Intl.DisplayNames；缺省恒等）。</summary>
        public static Func<string, string, string> LanguageName = (code, inLang) => code;

        static string Str(object v, int max = 200)
        {
            if (!(v is string s) || !Json.Truthy(s.Trim())) return "";
            var t = s.Trim();
            return t.Length > max ? t.Substring(0, max) : t;
        }

        /// <summary>JS 的 short()：JSON.stringify 后截 40 字符。</summary>
        static string ShortJ(object v)
        {
            try
            {
                var text = v is string s && s.Length > 40 ? s.Substring(0, 40) : v;
                var json = Notices.Stringify(text);
                return json.Length > 40 ? json.Substring(0, 40) : json;
            }
            catch
            {
                return v is List<object> ? "[…]" : v is Dictionary<string, object> ? "{…}" : JsTypeName(v);
            }
        }

        static string JsTypeName(object v)
        {
            if (v == null) return "object";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            if (v is string) return "string";
            return "object";
        }

        /// <summary>manifest 2 才有的字段，manifest 1 用的缺省值。</summary>
        static Dictionary<string, object> V2Defaults(string cls)
        {
            var defaults = Get(PLUGIN_CLASSES, cls) is Dictionary<string, object> c
                ? (Get(c, "defaultScope") as List<object> ?? new List<object>()).ToList()
                : new List<object>();
            return KitShared.M(
                "names", new Dictionary<string, object>(StringComparer.Ordinal),
                "description", new Dictionary<string, object>(StringComparer.Ordinal),
                "api", null, "scope", defaults, "homepage", "", "sourceLang", I18nPacks.SOURCE_LANG,
                "requires", new Dictionary<string, object>(StringComparer.Ordinal),
                "optional", new Dictionary<string, object>(StringComparer.Ordinal),
                "conflicts", new Dictionary<string, object>(StringComparer.Ordinal),
                "loadAfter", new List<object>(), "loadBefore", new List<object>(), "priority", 0.0,
                "settings", new Dictionary<string, object>(StringComparer.Ordinal),
                "permissions", new List<object>(),
                "parts", new Dictionary<string, object>(StringComparer.Ordinal),
                "entry", new Dictionary<string, object>(StringComparer.Ordinal),
                "slots", new List<object>());
        }

        static List<object> AuthorsOf(object v)
        {
            var list = v is List<object> l ? l : v is string s ? new List<object> { s } : new List<object>();
            return list.Select(a => (object)Str(a)).Where(x => Json.Truthy(x)).Take(32).ToList();
        }

        /// <summary>lang 清单的语言字段（两个版本共用）。</summary>
        static void ReadLangFields(Dictionary<string, object> m, string fileLang, Dictionary<string, object> outp, IssueList list)
        {
            var code = !string.IsNullOrEmpty(fileLang) ? fileLang : I18nPacks.CanonicalLang(Get(m, "lang"));
            if (!string.IsNullOrEmpty(fileLang) && m.ContainsKey("lang") && I18nPacks.CanonicalLang(Get(m, "lang")) != fileLang)
                list.Warning("PLUGIN_LANG", "\"lang\": \"" + JsStr(Get(m, "lang")) + "\" is not its file's code " + fileLang,
                    KitShared.M("at", new List<object> { "lang" }));
            if (code == null)
                list.Problem("PLUGIN_LANG",
                    !m.ContainsKey("lang") ? "no \"lang\" (the language code)"
                        : "\"lang\": \"" + JsStr(Get(m, "lang")) + "\" is not a language code",
                    KitShared.M("at", new List<object> { "lang" }));
            else if (code == I18nPacks.SOURCE_LANG)
                list.Problem("PLUGIN_LANG", "\"zh\" is the source language (the msgids), never a pack",
                    KitShared.M("at", new List<object> { "lang" }));
            else
            {
                if (m.ContainsKey("lang") && !I18nPacks.IsLangCode(Get(m, "lang")) && string.IsNullOrEmpty(fileLang))
                    list.Warning("PLUGIN_LANG", "\"lang\": \"" + JsStr(Get(m, "lang")) + "\" read as " + code,
                        KitShared.M("at", new List<object> { "lang" }));
                foreach (var kv in I18nPacks.LangFields(code, m)) outp[kv.Key] = kv.Value;
                var mt = Get(m, "machineTranslated");
                if (m.ContainsKey("machineTranslated") && !(mt is bool))
                    list.Warning("PLUGIN_LANG", "\"machineTranslated\": " + ShortJ(mt) + " is not true or false (read as false)",
                        KitShared.M("at", new List<object> { "machineTranslated" }));
                if (!Json.Truthy(Get(outp, "name"))) outp["name"] = LanguageName(code, code);
                if (!Json.Truthy(Get(outp, "englishName"))) outp["englishName"] = LanguageName(code, "en");
            }
        }

        /// <summary>目录包 lang 清单的 files（role → path）。</summary>
        static void ReadFileRoles(Dictionary<string, object> m, object what, string folder, Dictionary<string, object> outp,
            IssueList list, bool own = false)
        {
            var roles = (Dictionary<string, object>)Get(Get(PACK_TYPES, "lang"), "files");
            var given = Get(m, "files") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var files = (Dictionary<string, object>)Get(outp, "files");
            foreach (var kv in roles)
            {
                var spec = (Dictionary<string, object>)kv.Value;
                object rel = given.TryGetValue(kv.Key, out var rv) ? rv : null;
                var at = new List<object> { "files", kv.Key };
                if (rel == null || (rel is string rs && rs.Length == 0))
                {
                    if (Equals(Get(spec, "required"), true))
                        list.Problem("PLUGIN_LANG_FILES", "no \"files." + kv.Key + "\"", KitShared.M("at", at));
                    continue;
                }
                if (!IsPackPath(rel))
                    list.Problem("PLUGIN_LANG_FILES",
                        "\"files." + kv.Key + "\": \"" + JsStr(rel) + "\" is not a path inside the " + folder + " folder",
                        KitShared.M("at", at));
                else if (!((List<object>)Get(spec, "ext")).Any(x => Equals(x, ExtOf(rel))))
                    list.Problem("PLUGIN_LANG_FILES",
                        "\"files." + kv.Key + "\" must be a " + string.Join(" / ", (List<object>)Get(spec, "ext")) + " file",
                        KitShared.M("at", at));
                else files[kv.Key] = rel;
            }
            foreach (var role in given.Keys)
            {
                bool known = own ? roles.ContainsKey(role) : Get(roles, role) != null;
                if (!known)
                    list.Warning("PLUGIN_LANG_FILES", "\"files." + role + "\" is not a role of " + what + " (ignored)",
                        KitShared.M("at", new List<object> { "files", role }));
            }
        }

        /// <summary>读 manifest 1（pack.json / 单文件语言包的 _meta）。`present` 区分 undefined 与 null。</summary>
        public static Dictionary<string, object> ReadPackManifest(object raw, bool present, Dictionary<string, object> ctx)
        {
            ctx = ctx ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var list = PluginErrors.NewIssueList();
            if (present && !IsObj(raw)) list.Problem("PLUGIN_MANIFEST_SHAPE", "the manifest is not a JSON object");
            var m = IsObj(raw) ? (Dictionary<string, object>)raw : new Dictionary<string, object>(StringComparer.Ordinal);
            var type = Str(Get(m, "type"), 20);
            if (type.Length == 0) type = Get(ctx, "type") as string ?? "";
            var kind = PACK_TYPES.TryGetValue(type, out var kv) ? kv as Dictionary<string, object> : null;
            if (type.Length == 0) list.Problem("PLUGIN_PACK", "no \"type\"", KitShared.M("at", new List<object> { "type" }));
            else if (kind == null)
                list.Problem("PLUGIN_PACK",
                    "unknown type \"" + type + "\" (known: " + string.Join(", ", PACK_TYPES.Keys) + ")",
                    KitShared.M("at", new List<object> { "type" }));
            var ctxType = Get(ctx, "type") as string;
            if (ctxType != null && type != ctxType)
                list.Problem("PLUGIN_PACK", "\"type\": \"" + type + "\" where a " + ctxType + " pack belongs",
                    KitShared.M("at", new List<object> { "type" }));
            var id = Get(ctx, "id") as string;
            if (!IsPackId(id))
                list.Problem("PLUGIN_PACK", "\"" + JsStr(id) + "\" is not a pack id (letters, digits, . _ -)",
                    KitShared.M("id", id));
            if (m.ContainsKey("id") && !Equals(Get(m, "id"), id))
                list.Warning("PLUGIN_ID_MISMATCH",
                    "\"id\": \"" + JsStr(Get(m, "id")) + "\" is not \"" + JsStr(id) + "\" (the folder or file name decides)",
                    KitShared.M("at", new List<object> { "id" }, "id", id));
            var range = Str(Get(m, "app"), 60);
            var app = Get(ctx, "app") ?? PLUGIN_APP_VERSION;
            if (range.Length > 0 && !IsVersionRange(range))
                list.Warning("PLUGIN_APP", "\"app\": \"" + range + "\" is not a version range (\">=0.2.0\", \"0.2.x\" …)",
                    KitShared.M("at", new List<object> { "app" }, "app", app));
            var compatible = AppCompatible(range, app);
            if (!compatible)
                list.Warning("PLUGIN_APP_MISMATCH", "made for app " + range + "; this is " + JsStr(app),
                    KitShared.M("at", new List<object> { "app" }, "range", range, "app", app));
            var cls = kind != null ? (string)Get(kind, "class") : "lang";
            var outp = KitShared.M(
                "manifest", 1.0, "id", id, "class", cls, "type", type,
                "name", Str(Get(m, "name"), 60), "englishName", Str(Get(m, "englishName"), 60),
                "version", Str(Get(m, "version"), 40), "app", range, "compatible", compatible,
                "authors", AuthorsOf(Get(m, "authors")), "credits", Str(Get(m, "credits"), 500),
                "license", Str(Get(m, "license"), 100),
                "files", new Dictionary<string, object>(StringComparer.Ordinal));
            foreach (var kv2 in V2Defaults(cls)) outp[kv2.Key] = kv2.Value;
            if (type == "lang") ReadLangFields(m, Get(ctx, "lang") as string, outp, list);
            if (!Json.Truthy(Get(outp, "name"))) outp["name"] = id;
            if (!Json.Truthy(Get(outp, "englishName"))) outp["englishName"] = Get(outp, "name");
            if (Equals(Get(ctx, "folder"), true) && kind != null && Json.Truthy(Get(kind, "files")))
                ReadFileRoles(m, "a " + type + " pack", "pack", outp, list);
            return KitShared.M("manifest", list.problems.Count > 0 ? null : outp,
                "problems", list.problems, "warnings", list.warnings, "issues", list.issues);
        }
    }
}
