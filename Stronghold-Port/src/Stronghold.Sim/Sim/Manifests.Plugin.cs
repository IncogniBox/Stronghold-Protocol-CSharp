// Stronghold.Sim / Manifests.Plugin.cs
//
// shared/plugins/manifest.js 的 manifest 2：readPluginManifest 与它的 helper（localized / depMap / idList /
// readSetting / inlineAssetFiles / readPart）以及 PARTS / ENTRIES 表。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Manifests
    {
        static Dictionary<string, object> PartSpec(string[] classes, string shape, string[] needs)
            => KitShared.M("classes", classes.Cast<object>().ToList(), "shape", shape, "needs", needs.Cast<object>().ToList());

        /// <summary>manifest 2 的 parts：类、写法（inline / list / langs）与所需权限。</summary>
        public static readonly Dictionary<string, object> PARTS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["assets"] = PartSpec(new[] { "cosmetic", "content", "script", "trusted" }, "inline", new[] { "assets.override", "assets.add" }),
            ["theme"] = PartSpec(new[] { "cosmetic", "trusted" }, "inline", new[] { "theme" }),
            ["data"] = PartSpec(new[] { "content", "script", "trusted" }, "list", new[] { "data.patch", "data.add" }),
            ["operators"] = PartSpec(new[] { "content", "script", "trusted" }, "list", new[] { "data.add" }),
            ["enemies"] = PartSpec(new[] { "content", "script", "trusted" }, "list", new[] { "data.add" }),
            ["modes"] = PartSpec(new[] { "content", "script", "trusted" }, "list", new[] { "data.add" }),
            ["stages"] = PartSpec(new[] { "content", "script", "trusted" }, "list", new[] { "data.add" }),
            ["dsl"] = PartSpec(new[] { "content", "script", "trusted" }, "list", new[] { "dsl" }),
            ["offers"] = PartSpec(new[] { "content", "script", "trusted" }, "list", new[] { "offers" }),
            ["i18n"] = PartSpec(new[] { "content", "script", "trusted" }, "langs", new string[0]),
        };

        static Dictionary<string, object> EntrySpec(string[] classes, string ext, Dictionary<string, object> needs)
            => KitShared.M("classes", classes.Cast<object>().ToList(), "ext", ext, "needs", needs);

        /// <summary>entry 的键：类、扩展名、每个类需要的权限。</summary>
        public static readonly Dictionary<string, object> ENTRIES = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["sim"] = EntrySpec(new[] { "script", "trusted" }, ".js",
                KitShared.M("script", "sim.code", "trusted", "sim.code")),
            ["meta"] = EntrySpec(new[] { "script", "trusted" }, ".js",
                KitShared.M("script", "meta.code", "trusted", "meta.code")),
            ["client"] = EntrySpec(new[] { "ui", "trusted" }, ".html",
                KitShared.M("ui", "ui.frame", "trusted", "trusted.page")),
            ["server"] = EntrySpec(new[] { "trusted" }, ".js", KitShared.M("trusted", "trusted.server")),
        };

        static readonly string[] SETTING_TYPES = { "boolean", "integer", "number", "enum" };
        static readonly string[] LANG_ONLY = { "files", "lang", "base", "fallback", "complete", "machineTranslated", "numberUnits" };
        static readonly string[] SETTING_FIELDS = { "type", "default", "min", "max", "step", "options", "label" };

        static readonly Regex SETTING_KEY = new Regex("^[A-Za-z][A-Za-z0-9_]{0,31}$", RegexOptions.CultureInvariant);
        static readonly Regex HTTP_URL = new Regex("^https?://[^\\s]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex OVERRIDE_ID = new Regex("^[A-Za-z0-9_:-]{1,128}$", RegexOptions.CultureInvariant);
        static readonly Regex ASSET_FILE = new Regex("\\.[A-Za-z][A-Za-z0-9]{0,7}$", RegexOptions.CultureInvariant);

        static List<object> At(params string[] parts) => parts.Cast<object>().ToList();

        /// <summary>一段可多语言的文本：字符串（sourceLang）或 { lang: text }。</summary>
        static Dictionary<string, object> Localized(object v, string sourceLang, int max, string field, IssueList list)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (v == null) return outp;
            if (v is string s)
            {
                var text = Str(v, max);
                if (text.Length > 0) outp[sourceLang] = text;
                return outp;
            }
            if (!IsObj(v))
            {
                list.Warning("PLUGIN_TEXT", "\"" + field + "\" is neither a text nor { <lang>: text } (ignored)",
                    KitShared.M("at", field.Split('.').Cast<object>().ToList()));
                return outp;
            }
            foreach (var kv in (Dictionary<string, object>)v)
            {
                var code = I18nPacks.CanonicalLang(kv.Key);
                var text = Str(kv.Value, max);
                if (code == null || text.Length == 0)
                {
                    list.Warning("PLUGIN_TEXT", "\"" + field + "." + kv.Key + "\" is not a language code with a text (ignored)",
                        KitShared.M("at", At(field.Split('.').Concat(new[] { kv.Key }).ToArray())));
                    continue;
                }
                outp[code] = text;
            }
            return outp;
        }

        /// <summary>{ 插件 id: 版本范围 }（requires / optional / conflicts）。`present` 区分 undefined 与 null。</summary>
        static Dictionary<string, object> DepMap(object v, bool present, string field, string self, IssueList list)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!present) return outp;
            if (!IsObj(v))
            {
                list.Problem("PLUGIN_DEPS", "\"" + field + "\" is not { \"<plugin id>\": \"<version range>\" }",
                    KitShared.M("at", At(field)));
                return outp;
            }
            var entries = ((Dictionary<string, object>)v).ToList();
            if (entries.Count > (double)PLUGIN_LIMITS["deps"])
                list.Problem("PLUGIN_DEPS", "\"" + field + "\" names more than " + GameLogicShared.JsNum((double)PLUGIN_LIMITS["deps"]) + " plugins",
                    KitShared.M("at", At(field)));
            foreach (var kv in entries.Take((int)(double)PLUGIN_LIMITS["deps"]))
            {
                if (!IsPluginId(kv.Key))
                {
                    list.Problem("PLUGIN_DEPS", "\"" + field + "\": \"" + kv.Key + "\" is not a plugin id",
                        KitShared.M("at", At(field, kv.Key)));
                    continue;
                }
                if (kv.Key == self)
                {
                    list.Problem("PLUGIN_DEPS", "\"" + field + "\" names the plugin itself", KitShared.M("at", At(field, kv.Key)));
                    continue;
                }
                var r = kv.Value is string s ? s.Trim() : null;
                if (r == null || r.Length > 60 || !IsVersionRange(r))
                {
                    list.Problem("PLUGIN_DEPS", "\"" + field + "." + kv.Key + "\": " + ShortJ(kv.Value) + " is not a version range",
                        KitShared.M("at", At(field, kv.Key)));
                    continue;
                }
                outp[kv.Key] = r.Length == 0 ? "*" : r;
            }
            return outp;
        }

        /// <summary>loadAfter / loadBefore 的插件 id 列表。`present` 区分 undefined 与 null。</summary>
        static List<object> IdList(object v, bool present, string field, string self, IssueList issues)
        {
            if (!present) return new List<object>();
            if (!(v is List<object> items) || items.Count > (double)PLUGIN_LIMITS["deps"])
            {
                issues.Problem("PLUGIN_ORDER_HINTS",
                    "\"" + field + "\" is not a list of at most " + GameLogicShared.JsNum((double)PLUGIN_LIMITS["deps"]) + " plugin ids",
                    KitShared.M("at", At(field)));
                return new List<object>();
            }
            var outp = new List<object>();
            foreach (var id in items)
            {
                if (!IsPluginId(id))
                    issues.Problem("PLUGIN_ORDER_HINTS", "\"" + field + "\": " + ShortJ(id) + " is not a plugin id",
                        KitShared.M("at", At(field)));
                else if (Equals(id, self))
                    issues.Problem("PLUGIN_ORDER_HINTS", "\"" + field + "\" names the plugin itself", KitShared.M("at", At(field)));
                else if (!outp.Contains(id)) outp.Add(id);
            }
            return outp;
        }

        static bool IsScalar(object v)
            => (v is string s && s.Length <= 64) || (v is double d && !double.IsNaN(d) && !double.IsInfinity(d)) || v is bool;

        static bool OnGrid(double v, double min, double? step)
            => !step.HasValue || Math.Abs((v - min) / step.Value - Math.Round((v - min) / step.Value, MidpointRounding.AwayFromZero)) < 1e-9;

        /// <summary>一条设置定义（或 null + 问题）。</summary>
        static Dictionary<string, object> ReadSetting(string key, object def, string sourceLang, IssueList list)
        {
            var at = "\"settings." + key + "\"";
            var path = At("settings", key);
            Dictionary<string, object> Bad(string text, string field = null)
            {
                list.Problem("PLUGIN_SETTING", text, KitShared.M("at", field != null ? At("settings", key, field) : path));
                return null;
            }
            if (!IsObj(def)) return Bad(at + " is not a setting definition");
            var d = (Dictionary<string, object>)def;
            if (!SETTING_TYPES.Contains(d.GetValueOrDefault("type") as string))
                return Bad(at + ": \"type\" " + (d.ContainsKey("type") ? ShortJ(Get(d, "type")) : "undefined")
                    + " is not one of " + string.Join(", ", SETTING_TYPES), "type");
            foreach (var k in d.Keys)
                if (!SETTING_FIELDS.Contains(k))
                    list.Warning("PLUGIN_SETTING_FIELD", at + "." + k + " is not a setting field (ignored)",
                        KitShared.M("at", At("settings", key, k)));
            var label = Localized(Get(d, "label"), sourceLang, 80, "settings." + key + ".label", list);
            var type = (string)Get(d, "type");
            if (type == "boolean")
            {
                if (d.ContainsKey("default") && !(Get(d, "default") is bool))
                    return Bad(at + ": the default of a boolean is true or false", "default");
                return KitShared.M("type", "boolean", "default", Equals(Get(d, "default"), true), "label", label);
            }
            if (type == "enum")
            {
                var opts = Get(d, "options") as List<object>;
                if (opts == null || opts.Count == 0 || opts.Count > (double)PLUGIN_LIMITS["options"]
                    || !opts.All(IsScalar) || opts.Distinct().Count() != opts.Count)
                    return Bad(at + ": \"options\" is not a list of 1–" + GameLogicShared.JsNum((double)PLUGIN_LIMITS["options"])
                        + " different texts (≤ 64 characters), numbers or booleans", "options");
                if (d.ContainsKey("default") && !opts.Any(o => Equals(o, Get(d, "default"))))
                    return Bad(at + ": the default is not one of its options", "default");
                return KitShared.M("type", "enum", "default", d.ContainsKey("default") ? Get(d, "default") : opts[0],
                    "options", new List<object>(opts), "label", label);
            }
            bool intType = type == "integer";
            bool Num(object v) => v is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd)
                && Math.Abs(dd) <= (double)PLUGIN_LIMITS["number"] && (!intType || Math.Floor(dd) == dd);
            if (!Num(Get(d, "min")) || !Num(Get(d, "max")) || (double)Get(d, "min") > (double)Get(d, "max"))
                return Bad(at + ": an " + type + " needs \"min\" ≤ \"max\" (" + (intType ? "integers" : "finite numbers")
                    + " within ±" + GameLogicShared.JsNum((double)PLUGIN_LIMITS["number"]) + ")", "min");
            if (d.ContainsKey("step") && !(Num(Get(d, "step")) && (double)Get(d, "step") > 0))
                return Bad(at + ": \"step\" must be a positive " + (intType ? "integer" : "number"), "step");
            object dflt = d.ContainsKey("default") ? Get(d, "default") : Get(d, "min");
            if (!Num(dflt) || (double)dflt < (double)Get(d, "min") || (double)dflt > (double)Get(d, "max")
                || !OnGrid((double)dflt, (double)Get(d, "min"), d.ContainsKey("step") ? (double)Get(d, "step") : (double?)null))
                return Bad(at + ": the default is not a value between min and max" + (d.ContainsKey("step") ? " on its step" : ""),
                    "default");
            var outp = KitShared.M("type", type, "default", dflt, "min", Get(d, "min"), "max", Get(d, "max"), "label", label);
            if (d.ContainsKey("step")) outp["step"] = Get(d, "step");
            return outp;
        }

        /// <summary>内联 assets 对象点到的文件（以扩展名结尾的字符串，跳过 ref）。</summary>
        static List<object> InlineAssetFiles(object v)
        {
            var outp = new List<object>();
            var stack = new List<(object v, string path, List<object> at)> { (v, "assets", At("assets")) };
            while (stack.Count > 0)
            {
                var (x, path, at) = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                if (x is string s)
                {
                    if (ASSET_FILE.IsMatch(s)) outp.Add(KitShared.M("path", path, "at", at, "value", s));
                    continue;
                }
                if (x is List<object> arr)
                {
                    for (int i = 0; i < arr.Count; i++)
                        stack.Add((arr[i], path + "[" + i + "]", At(at.Cast<string>().Concat(new[] { i.ToString(CultureInfo.InvariantCulture) }).ToArray())));
                    continue;
                }
                if (IsObj(x))
                    foreach (var kv in (Dictionary<string, object>)x)
                        if (kv.Key != "ref")
                            stack.Add((kv.Value, path + "." + kv.Key, At(at.Cast<string>().Concat(new[] { kv.Key }).ToArray())));
            }
            outp.Reverse();
            return outp;
        }

        /// <summary>manifest 2 的一个 part（或 null + 问题）。</summary>
        static Dictionary<string, object> ReadPart(string name, object v, IssueList list)
        {
            var spec = (Dictionary<string, object>)PARTS[name];
            bool Json(object rel, string at, List<object> path)
            {
                if (!IsPackPath(rel))
                {
                    list.Problem("PLUGIN_PART_SHAPE", at + ": " + ShortJ(rel) + " is not a path inside the plugin folder",
                        KitShared.M("at", path));
                    return false;
                }
                if (ExtOf(rel) != ".json")
                {
                    list.Problem("PLUGIN_PART_SHAPE", at + ": " + JsStr(rel) + " is not a .json file", KitShared.M("at", path));
                    return false;
                }
                return true;
            }
            if (Equals(Get(spec, "shape"), "inline") && IsObj(v))
            {
                var part = KitShared.M("files", new List<object>(), "inline", v);
                if (name == "assets")
                {
                    var files = (List<object>)part["files"];
                    foreach (var fRaw in InlineAssetFiles(v))
                    {
                        var f = (Dictionary<string, object>)fRaw;
                        var value = JsStr(Get(f, "value"));
                        if (!IsPackPath(value))
                            list.Problem("PLUGIN_ASSET_FILE",
                                JsStr(Get(f, "path")) + ": " + ShortJ(value) + " is not a path inside the plugin folder",
                                KitShared.M("at", Get(f, "at")));
                        else if (!ASSET_EXT.Any(x => Equals(x, ExtOf(value))))
                            list.Problem("PLUGIN_ASSET_FILE",
                                JsStr(Get(f, "path")) + ": " + value
                                + " is not an image, a Spine file, audio or a font (" + string.Join(" ", ASSET_EXT) + ")",
                                KitShared.M("at", Get(f, "at"), "file", value));
                        else if (!files.Contains(value)) files.Add(value);
                    }
                }
                else if (name == "theme")
                {
                    var decl = Theme.ReadThemeDeclaration(v);
                    foreach (var pRaw in (List<object>)decl["problems"])
                    {
                        var p = (Dictionary<string, object>)pRaw;
                        var extra = KitShared.M("at", Get(p, "at"));
                        if (Truthy(Get(p, "name"))) extra["name"] = Get(p, "name");
                        list.Problem((string)Get(p, "code"), Get(p, "text"), extra);
                    }
                    if (Get(decl, "vars") is Dictionary<string, object> vars && vars.Count > 0) part["themeVars"] = vars;
                }
                return part;
            }
            if (Equals(Get(spec, "shape"), "langs"))
            {
                if (!IsObj(v))
                {
                    list.Problem("PLUGIN_PART_SHAPE", "\"" + name + "\" is not { \"<lang>\": \"<file>.json\" }",
                        KitShared.M("at", At(name)));
                    return null;
                }
                var part = KitShared.M("files", new List<object>(), "langs", new Dictionary<string, object>(StringComparer.Ordinal));
                var files = (List<object>)part["files"];
                var langs = (Dictionary<string, object>)part["langs"];
                foreach (var kv in (Dictionary<string, object>)v)
                {
                    var code = I18nPacks.CanonicalLang(kv.Key);
                    if (code == null)
                    {
                        list.Problem("PLUGIN_LANG_CODE", "\"" + name + "." + kv.Key + "\" is not a language code",
                            KitShared.M("at", At(name, kv.Key)));
                        continue;
                    }
                    if (Json(kv.Value, "\"" + name + "." + kv.Key + "\"", At(name, kv.Key)))
                    {
                        langs[code] = kv.Value;
                        var rel = JsStr(kv.Value);
                        if (!files.Contains(rel)) files.Add(rel);
                    }
                }
                return part;
            }
            var paths = v is string ? new List<object> { v } : v as List<object>;
            if (paths == null || paths.Count == 0 || paths.Count > 256)
            {
                list.Problem("PLUGIN_PART_SHAPE", "\"" + name + "\" is not "
                    + (Equals(Get(spec, "shape"), "inline") ? "an object, " : "") + "a .json path or a list of 1–256 of them",
                    KitShared.M("at", At(name)));
                return null;
            }
            var outpFiles = new List<object>();
            bool vIsArray = v is List<object>;
            for (int i = 0; i < paths.Count; i++)
            {
                var rel = paths[i];
                var at = "\"" + name + "\"" + (vIsArray ? "[" + i + "]" : "");
                var path = vIsArray ? At(name, i.ToString(CultureInfo.InvariantCulture)) : At(name);
                if (Json(rel, at, path) && !outpFiles.Contains(rel)) outpFiles.Add(rel);
            }
            return KitShared.M("files", outpFiles);
        }

        /// <summary>读 manifest 2（plugin.json）。</summary>
        public static Dictionary<string, object> ReadPluginManifest(object raw, Dictionary<string, object> ctx)
        {
            ctx = ctx ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var list = PluginErrors.NewIssueList();
            Dictionary<string, object> Done(Dictionary<string, object> manifest, Dictionary<string, object> draft = null)
            {
                var res = KitShared.M("manifest", manifest, "problems", list.problems, "warnings", list.warnings,
                    "issues", list.issues);
                if (draft != null) res["draft"] = draft;
                return res;
            }
            if (!IsObj(raw))
            {
                list.Problem("PLUGIN_MANIFEST_SHAPE", "the manifest is not a JSON object");
                return Done(null);
            }
            var m = (Dictionary<string, object>)raw;
            var id = Get(ctx, "id") as string;
            string idText = ctx.ContainsKey("id") ? (Get(ctx, "id") is string ids ? ids : Get(ctx, "id") == null ? "null" : JsStr(Get(ctx, "id"))) : "undefined";
            if (!(Get(m, "manifest") is double mv) || mv != 2)
            {
                list.Problem("PLUGIN_MANIFEST_VERSION",
                    !m.ContainsKey("manifest")
                        ? "no \"manifest\": 2 (plugin.json is manifest 2; pack.json in packs/ is the older manifest 1)"
                        : "\"manifest\": " + ShortJ(Get(m, "manifest")) + " is not 2, the version this game reads",
                    KitShared.M("at", At("manifest")));
                return Done(null);
            }
            if (!IsPluginId(id))
            {
                // 原版 params 里的 `id` 缺失时是 undefined（序列化丢掉）——C# 的 null 不写进去。
                var idParams = new Dictionary<string, object>(StringComparer.Ordinal);
                if (id != null) idParams["id"] = id;
                list.Problem("PLUGIN_ID",
                    "\"" + idText + "\" is not a plugin id (2–32 lower-case letters, digits and -, the folder name decides)",
                    idParams);
            }
            if (m.ContainsKey("id") && !Equals(Get(m, "id"), id))
            {
                var mismatchParams = KitShared.M("at", At("id"));
                if (id != null) mismatchParams["id"] = id;
                list.Warning("PLUGIN_ID_MISMATCH", "\"id\": " + ShortJ(Get(m, "id")) + " is not \"" + idText + "\" (the folder name decides)",
                    mismatchParams);
            }
            var knownFields = new HashSet<string>(MANIFEST_FIELDS.Cast<string>(), StringComparer.Ordinal);
            foreach (var k in m.Keys)
                if (!knownFields.Contains(k))
                    list.Warning("PLUGIN_FIELD_UNKNOWN", "\"" + k + "\" is not a field of manifest 2 (ignored)",
                        KitShared.M("at", At(k)));

            var cls = Get(m, "class") as string ?? "";
            var kind = PLUGIN_CLASSES.TryGetValue(cls, out var kv) ? kv as Dictionary<string, object> : null;
            if (kind == null)
            {
                list.Problem("PLUGIN_CLASS",
                    !m.ContainsKey("class")
                        ? "no \"class\" (" + string.Join(", ", PLUGIN_CLASSES.Keys) + ")"
                        : "unknown class " + ShortJ(Get(m, "class")) + " (known: " + string.Join(", ", PLUGIN_CLASSES.Keys) + ")",
                    KitShared.M("at", At("class")));
                return Done(null);
            }
            var clsNames = kind["scopes"] as List<object>;
            var defaultScope = kind["defaultScope"] as List<object>;
            bool isLang = cls == "lang";
            string sourceLang = !m.ContainsKey("sourceLang") ? I18nPacks.SOURCE_LANG
                : (I18nPacks.CanonicalLang(Get(m, "sourceLang")) ?? "");
            if (sourceLang.Length == 0)
                list.Problem("PLUGIN_LANG_CODE", "\"sourceLang\": " + ShortJ(Get(m, "sourceLang")) + " is not a language code",
                    KitShared.M("at", At("sourceLang")));
            bool ownName = isLang && Get(m, "name") is string;
            var names = ownName ? new Dictionary<string, object>(StringComparer.Ordinal)
                : Localized(Get(m, "name"), sourceLang.Length > 0 ? sourceLang : I18nPacks.SOURCE_LANG, 60, "name", list);
            var description = Localized(Get(m, "description"),
                sourceLang.Length > 0 ? sourceLang : I18nPacks.SOURCE_LANG, 500, "description", list);
            var langName = isLang ? I18nPacks.CanonicalLang(Get(m, "lang")) : null;
            string name;
            if (ownName) name = Str(Get(m, "name"), 60);
            else
            {
                var key1 = langName ?? sourceLang;
                name = (Get(names, key1) as string) ?? (Get(names, sourceLang) as string)
                    ?? (names.Count > 0 ? names.Values.First() as string : null) ?? "";
            }
            var englishName = Str(Get(m, "englishName"), 60) is string en && en.Length > 0
                ? en : (Get(names, "en") as string) ?? "";

            var version = Get(m, "version") is string vs ? vs.Trim() : "";
            if (!IsSemver(version))
                list.Problem("PLUGIN_VERSION",
                    !m.ContainsKey("version") ? "no \"version\" (semver, e.g. \"1.0.0\")"
                        : "\"version\": " + ShortJ(Get(m, "version")) + " is not a semantic version (1.0.0, 0.2.1-beta.1 …)",
                    KitShared.M("at", At("version")));
            var range = Get(m, "app") is string aps ? aps.Trim() : "";
            var app = Get(ctx, "app") ?? PLUGIN_APP_VERSION;
            if (m.ContainsKey("app") && (!(Get(m, "app") is string) || range.Length > 60 || !IsVersionRange(range)))
                list.Problem("PLUGIN_APP", "\"app\": " + ShortJ(Get(m, "app")) + " is not a version range (\">=0.4.0 <0.5.0\", \"0.4.x\" …)",
                    KitShared.M("at", At("app"), "app", app));
            else if (range.Length == 0 && !isLang)
                list.Problem("PLUGIN_APP", "no \"app\" (the game versions it is made for, e.g. \">=0.4.0 <0.5.0\")",
                    KitShared.M("at", At("app"), "app", app));
            var compatible = AppCompatible(range, app);
            if (range.Length > 0 && !compatible)
                list.Warning("PLUGIN_APP_MISMATCH", "made for app " + range + "; this is " + JsStr(app),
                    KitShared.M("at", At("app"), "range", range, "app", app));
            // 官方版本声明（`versions`）：玩法插件可声明它支持的版本；未声明 = 只支持默认 act2。
            if (m.ContainsKey("versions") && !ValidPluginVersions(Get(m, "versions")))
                list.Problem("PLUGIN_VERSIONS", "versions must be a non-empty list of distinct official version ids",
                    KitShared.M("at", At("versions")));
            var supported = Get(ctx, "api") as Dictionary<string, object> ?? PLUGIN_API;
            var apiAt = KitShared.M("at", At("api"), "min", Get(supported, "min"), "current", Get(supported, "current"));
            object api = null;
            var minApi = (double)Get(supported, "min");
            var maxApi = (double)Get(supported, "current");
            if (!m.ContainsKey("api"))
            {
                if (!isLang)
                    list.Problem("PLUGIN_API", "no \"api\" (the plugin API level it is written for; this game supports "
                        + GameLogicShared.JsNum(minApi) + "–" + GameLogicShared.JsNum(maxApi) + ")", apiAt);
            }
            else if (!(Get(m, "api") is double apid) || Math.Floor(apid) != apid)
                list.Problem("PLUGIN_API", "\"api\": " + ShortJ(Get(m, "api")) + " is not an integer", apiAt);
            else if (apid < minApi || apid > maxApi)
                list.Problem("PLUGIN_API", "\"api\": " + GameLogicShared.JsNum(apid) + " is not supported (this game: "
                    + GameLogicShared.JsNum(minApi) + "–" + GameLogicShared.JsNum(maxApi) + ")", apiAt);
            else api = apid;
            if (m.ContainsKey("offers") && api != null && (double)api < 2)
                list.Problem("PLUGIN_API", "offers requires plugin API 2", apiAt);

            List<object> scope = defaultScope.ToList();
            if (m.ContainsKey("scope"))
            {
                var s = Get(m, "scope") is List<object> sl ? sl : new List<object> { Get(m, "scope") };
                var bad = s.Where(x => !clsNames.Any(c => Equals(c, x))).ToList();
                if (s.Count == 0 || bad.Count > 0 || s.Distinct().Count() != s.Count)
                    list.Problem("PLUGIN_SCOPE", "\"scope\": " + ShortJ(Get(m, "scope")) + " — a " + cls
                        + " plugin's scope is " + string.Join(" and/or ", clsNames.Select(x => "\"" + x + "\"")),
                        KitShared.M("at", At("scope")));
                else scope = clsNames.Where(x => s.Any(y => Equals(y, x))).ToList();
            }
            var homepage = "";
            if (m.ContainsKey("homepage"))
            {
                var h = Str(Get(m, "homepage"), 300);
                if (HTTP_URL.IsMatch(h)) homepage = h;
                else list.Warning("PLUGIN_HOMEPAGE", "\"homepage\": " + ShortJ(Get(m, "homepage")) + " is not an http(s) address (ignored)",
                    KitShared.M("at", At("homepage")));
            }
            var requires = DepMap(Get(m, "requires"), m.ContainsKey("requires"), "requires", id, list);
            var optional = DepMap(Get(m, "optional"), m.ContainsKey("optional"), "optional", id, list);
            var conflicts = DepMap(Get(m, "conflicts"), m.ContainsKey("conflicts"), "conflicts", id, list);
            foreach (var dep in conflicts.Keys)
                if (requires.ContainsKey(dep))
                    list.Problem("PLUGIN_DEPS", "\"" + dep + "\" is both required and a conflict", KitShared.M("at", At("conflicts", dep)));
            var loadAfter = IdList(Get(m, "loadAfter"), m.ContainsKey("loadAfter"), "loadAfter", id, list);
            var loadBefore = IdList(Get(m, "loadBefore"), m.ContainsKey("loadBefore"), "loadBefore", id, list);
            foreach (var dep in loadAfter)
                if (loadBefore.Contains(dep))
                    list.Problem("PLUGIN_ORDER_HINTS", "\"" + JsStr(dep) + "\" is in loadAfter and in loadBefore",
                        KitShared.M("at", At("loadBefore")));
            double priority = 0;
            if (m.ContainsKey("priority"))
            {
                if (Get(m, "priority") is double pr && Math.Floor(pr) == pr && Math.Abs(pr) <= 1000) priority = pr;
                else list.Problem("PLUGIN_ORDER_HINTS", "\"priority\": " + ShortJ(Get(m, "priority")) + " is not an integer within ±1000",
                    KitShared.M("at", At("priority")));
            }

            var settings = new Dictionary<string, object>(StringComparer.Ordinal);
            if (m.ContainsKey("settings"))
            {
                if (!IsObj(Get(m, "settings")))
                    list.Problem("PLUGIN_SETTING", "\"settings\" is not { \"<key>\": { \"type\": … } }", KitShared.M("at", At("settings")));
                else
                {
                    var keys = ((Dictionary<string, object>)Get(m, "settings")).Keys.ToList();
                    if (keys.Count > (double)PLUGIN_LIMITS["settings"])
                        list.Problem("PLUGIN_SETTING", "more than " + GameLogicShared.JsNum((double)PLUGIN_LIMITS["settings"]) + " settings",
                            KitShared.M("at", At("settings")));
                    foreach (var key in keys.Take((int)(double)PLUGIN_LIMITS["settings"]))
                    {
                        if (!SETTING_KEY.IsMatch(key))
                        {
                            list.Problem("PLUGIN_SETTING", "\"settings." + key + "\": a key is a letter, then letters, digits or _ (≤ 32)",
                                KitShared.M("at", At("settings", key)));
                            continue;
                        }
                        var s = ReadSetting(key, Get(Get(m, "settings"), key), sourceLang.Length > 0 ? sourceLang : I18nPacks.SOURCE_LANG, list);
                        if (s != null) settings[key] = s;
                    }
                }
            }

            var parts = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var nameKey in PARTS.Keys)
            {
                if (!m.ContainsKey(nameKey)) continue;
                var spec = (Dictionary<string, object>)PARTS[nameKey];
                var classes = (List<object>)Get(spec, "classes");
                if (!classes.Any(c => Equals(c, cls)))
                {
                    list.Problem("PLUGIN_PART_CLASS",
                        "\"" + nameKey + "\" is not something a " + cls + " plugin carries (" + string.Join(", ", classes) + ")",
                        KitShared.M("at", At(nameKey), "class", cls));
                    continue;
                }
                var p = ReadPart(nameKey, Get(m, nameKey), list);
                if (p != null) parts[nameKey] = p;
            }
            var entry = new Dictionary<string, object>(StringComparer.Ordinal);
            if (m.ContainsKey("entry"))
            {
                if (!IsObj(Get(m, "entry")))
                    list.Problem("PLUGIN_ENTRY", "\"entry\" is not { \"sim\" | \"meta\" | \"client\" | \"server\": \"<path>\" }",
                        KitShared.M("at", At("entry")));
                else
                {
                    foreach (var kv2 in (Dictionary<string, object>)Get(m, "entry"))
                    {
                        var e = ENTRIES.TryGetValue(kv2.Key, out var ev) ? ev as Dictionary<string, object> : null;
                        if (e == null)
                        {
                            list.Warning("PLUGIN_ENTRY", "\"entry." + kv2.Key + "\" is not an entry point (ignored)",
                                KitShared.M("at", At("entry", kv2.Key)));
                            continue;
                        }
                        var classes = (List<object>)Get(e, "classes");
                        if (!classes.Any(c => Equals(c, cls)))
                        {
                            list.Problem("PLUGIN_ENTRY",
                                "\"entry." + kv2.Key + "\" is not something a " + cls + " plugin has (" + string.Join(", ", classes) + ")",
                                KitShared.M("at", At("entry", kv2.Key)));
                            continue;
                        }
                        var ext = cls == "trusted" && kv2.Key == "client" ? ".js" : (string)Get(e, "ext");
                        if (!IsPackPath(kv2.Value) || ExtOf(kv2.Value) != ext)
                        {
                            list.Problem("PLUGIN_ENTRY",
                                "\"entry." + kv2.Key + "\": " + ShortJ(kv2.Value) + " is not a " + ext + " file inside the plugin folder",
                                KitShared.M("at", At("entry", kv2.Key)));
                            continue;
                        }
                        entry[kv2.Key] = kv2.Value;
                    }
                }
            }
            if (!isLang)
                foreach (var k in LANG_ONLY)
                    if (m.ContainsKey(k))
                        list.Problem("PLUGIN_LANG_ONLY", "\"" + k + "\" belongs to a lang plugin, not a " + cls + " one",
                            KitShared.M("at", At(k), "class", cls));

            var slots = new List<object>();
            if (m.ContainsKey("slots") && cls != "ui")
                list.Problem("PLUGIN_PART_CLASS", "\"slots\" is not something a " + cls + " plugin carries (ui)",
                    KitShared.M("at", At("slots"), "class", cls));
            else if (cls == "ui")
            {
                if (!m.ContainsKey("slots") || (Get(m, "slots") is List<object> sl && sl.Count == 0))
                    list.Warning("PLUGIN_UI_NO_SLOT", "requests no slot (the host will not grant one)", KitShared.M("at", At("slots")));
                else if (!(Get(m, "slots") is List<object> sl2) || sl2.Count > UI_SLOT_IDS.Count
                    || sl2.Distinct().Count() != sl2.Count || sl2.Any(x => !UI_SLOT_IDS.Any(y => Equals(y, x))))
                {
                    var text = "\"slots\": " + ShortJ(Get(m, "slots")) + " — a ui plugin lists " + string.Join(", ", UI_SLOT_IDS) + " (one each)";
                    list.Problem("PLUGIN_UI_SLOTS", text, KitShared.M("at", At("slots"), "detail", text));
                }
                else slots = UI_SLOT_IDS.Where(x => ((List<object>)Get(m, "slots")).Any(y => Equals(y, x))).ToList();
                if (!entry.ContainsKey("client"))
                    list.Problem("PLUGIN_ENTRY", "\"entry.client\" is required for a ui plugin (an .html file)",
                        KitShared.M("at", At("entry", "client")));
            }

            var permissions = new List<object>();
            if (m.ContainsKey("permissions"))
            {
                if (!(Get(m, "permissions") is List<object> perms))
                    list.Problem("PLUGIN_PERMISSION", "\"permissions\" is not a list", KitShared.M("at", At("permissions"), "class", cls));
                else
                    foreach (var p in perms)
                    {
                        if (!(p is string ps) || !PERMISSIONS.ContainsKey(ps))
                        {
                            var shown = p is string pstr ? pstr.Substring(0, Math.Min(64, pstr.Length)) : ShortJ(p);
                            list.Problem("PLUGIN_PERMISSION",
                                "unknown permission " + ShortJ(p) + " (known: " + string.Join(", ", PERMISSIONS.Keys) + ")",
                                KitShared.M("at", At("permissions"), "where", shown, "class", cls, "permission", shown));
                        }
                        else if (!((List<object>)Get(PERMISSIONS, ps)).Any(x => Equals(x, cls)))
                            list.Problem("PLUGIN_PERMISSION", "the permission \"" + ps + "\" is not one a " + cls + " plugin may have",
                                KitShared.M("at", At("permissions"), "where", ps, "class", cls, "permission", ps));
                        else if (!permissions.Contains(ps)) permissions.Add(ps);
                    }
            }
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var nameKey in parts.Keys)
            {
                var needs = (List<object>)Get(Get(PARTS, nameKey), "needs");
                if (needs.Count == 0) continue;
                var got = needs.Where(x => permissions.Any(y => Equals(y, x))).ToList();
                if (got.Count == 0)
                    list.Problem("PLUGIN_PERMISSION_MISSING",
                        "\"" + nameKey + "\" needs the permission " + string.Join(" or ", needs.Select(x => "\"" + x + "\"")),
                        KitShared.M("at", At(nameKey), "need", needs[0], "needs", needs));
                foreach (var p in got) used.Add(JsStr(p));
            }
            foreach (var k in entry.Keys)
            {
                var need = JsStr(Get(Get(Get(ENTRIES, k), "needs") as Dictionary<string, object>, cls));
                if (!permissions.Any(x => Equals(x, need)))
                    list.Problem("PLUGIN_PERMISSION_MISSING", "\"entry." + k + "\" needs the permission \"" + need + "\"",
                        KitShared.M("at", At("entry", k), "need", need, "needs", new List<object> { need }));
                used.Add(need);
                if (k == "sim" || k == "meta") used.Add("mode.code");
            }
            foreach (var p in permissions)
                if (!used.Contains(JsStr(p)))
                    list.Warning("PLUGIN_PERMISSION_UNUSED",
                        "the permission \"" + JsStr(p) + "\" is declared but nothing in the manifest uses it",
                        KitShared.M("at", At("permissions"), "permission", p));

            List<object> notices = null;
            if (m.ContainsKey("notices"))
            {
                var readN = Notices.ReadNotices(Get(m, "notices"));
                foreach (var pRaw in (List<object>)readN["problems"])
                {
                    var p = (Dictionary<string, object>)pRaw;
                    list.Problem((string)Get(p, "code"), Get(p, "text"), KitShared.M("at", Get(p, "at")));
                }
                if (Get(readN, "notices") is List<object> ns && ns.Count > 0) notices = ns;
            }
            var rules = Rules.ReadDeclaredRules(Get(m, "rules"), m.ContainsKey("rules"), list, cls);
            if (!isLang && parts.Count == 0 && entry.Count == 0 && notices == null && rules == null)
                list.Warning("PLUGIN_EMPTY", "carries nothing a " + cls + " plugin is made of", KitShared.M("class", cls));

            object overrides = Get(m, "overrides") ?? new List<object>();
            if (m.ContainsKey("overrides")
                && (!(cls == "script" || cls == "trusted") || !(overrides is List<object> ov)
                    || ov.Count > 200 || ov.Distinct().Count() != ov.Count
                    || ov.Any(x => !(x is string) || !OVERRIDE_ID.IsMatch((string)x))))
                list.Problem("PLUGIN_SCRIPT_OVERRIDE", "overrides must list official kit ids",
                    KitShared.M("at", At("overrides")));

            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["manifest"] = 2.0 };
            // JS 的 `id` 在 ctx 没有这一格时是 undefined（序列化后整条丢掉）；C# 没有 undefined —— 缺失就不写这一格。
            if (id != null) outp["id"] = id;
            outp["class"] = cls; outp["type"] = Get(kind, "packType");
            outp["name"] = name; outp["englishName"] = englishName; outp["names"] = names; outp["description"] = description;
            outp["version"] = version; outp["app"] = range; outp["compatible"] = compatible; outp["api"] = api; outp["scope"] = scope;
            outp["authors"] = AuthorsOf(Get(m, "authors")); outp["credits"] = Str(Get(m, "credits"), 500);
            outp["license"] = Str(Get(m, "license"), 100); outp["homepage"] = homepage;
            outp["sourceLang"] = sourceLang.Length > 0 ? sourceLang : I18nPacks.SOURCE_LANG;
            outp["requires"] = requires; outp["optional"] = optional; outp["conflicts"] = conflicts;
            outp["loadAfter"] = loadAfter; outp["loadBefore"] = loadBefore; outp["priority"] = priority;
            outp["settings"] = settings; outp["permissions"] = permissions; outp["parts"] = parts;
            outp["entry"] = entry; outp["slots"] = slots;
            outp["files"] = new Dictionary<string, object>(StringComparer.Ordinal);
            if (ValidPluginVersions(Get(m, "versions")))
                outp["versions"] = ((List<object>)Get(m, "versions")).ToList();
            if (m.ContainsKey("overrides")) outp["overrides"] = overrides;
            if (Get(Get(parts, "theme"), "themeVars") is Dictionary<string, object> themeVars) outp["themeVars"] = themeVars;
            if (notices != null) outp["notices"] = notices;
            if (rules != null) outp["rules"] = rules;
            if (isLang)
            {
                ReadLangFields(m, null, outp, list);
                ReadFileRoles(m, "a lang plugin", "plugin", outp, list, true);
            }
            if (!Json.Truthy(Get(outp, "name"))) outp["name"] = id;
            if (!Json.Truthy(Get(outp, "englishName"))) outp["englishName"] = Get(outp, "name");
            return Done(list.problems.Count > 0 ? null : outp, outp);
        }
    }
}
