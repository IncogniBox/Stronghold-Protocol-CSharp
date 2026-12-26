// Stronghold.Sim / Catalog.cs
//
// 逐行移植自原工程 shared/plugins/catalog.js：社区插件目录（文档校验、条目状态、目录注解）。
// 目录是别人发布的文档：这里既不下载也不运行任何包，只是把字段读成 problems / warnings。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Catalog
    {
        /// <summary>JS 的 undefined（与 null 区分：插件目录不存在与版本读不出来）。</summary>
        public static readonly object NotInstalled = new object();

        /// <summary>[ASSUMED] 见文件头：字段上限。</summary>
        public static readonly Dictionary<string, object> CATALOG_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["name"] = 80.0,
            ["description"] = 400.0,
            ["url"] = 500.0,
            ["license"] = 80.0,
            ["author"] = 80.0,
            ["authors"] = 16.0,
            ["app"] = 80.0,
            ["plugins"] = 500.0,
        };

        /// <summary>[ASSUMED] 抓取的目录文档（不是插件 zip）最大 1 MB。</summary>
        public const double CATALOG_FETCH_MAX_BYTES = 1024.0 * 1024.0;

        /// <summary>顶层字段；`$schema` 可选，其余三个必填。</summary>
        public static readonly List<object> CATALOG_FIELDS = new List<object> { "$schema", "catalog", "name", "plugins" };

        /// <summary>条目字段；必填：id / name / version / class / url / sha256。</summary>
        public static readonly List<object> CATALOG_ENTRY_FIELDS = new List<object>
        {
            "id", "name", "version", "class", "description", "url", "sha256", "bytes",
            "homepage", "license", "authors", "app",
        };

        public static readonly List<object> CATALOG_ENTRY_REQUIRED = new List<object>
        {
            "id", "name", "version", "class", "url", "sha256",
        };

        /// <summary>
        /// 目录接受的 https URL：带点的主机名、不含用户或密码、可选端口与路径。
        /// 单标签主机（localhost）被拒；example.invalid 与点分 IP 在语法上通过。
        /// </summary>
        public const string HTTPS_URL_SOURCE =
            "^https:\\/\\/(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\\.)+[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?(?::[0-9]{1,5})?(?:\\/[A-Za-z0-9._~:/?#\\[\\]@!$&'()*+,;=%-]*)?$";

        static readonly Regex HTTPS_URL_RE = new Regex(
            "^https:\\/\\/(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\\.)+[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?(?::[0-9]{1,5})?(?:\\/[A-Za-z0-9._~:/?#\\[\\]@!$&'()*+,;=%-]*)?\\z",
            RegexOptions.CultureInvariant);

        /// <summary>与 isVersionRange 同一门语言，带锚点与可选的周围空白；空串在这里不算范围。</summary>
        const string APP_RANGE_CMP = "(?:\\^|~|>=|<=|>|<|=)?v?\\d+(?:\\.(?:\\d+|[xX*]))?(?:\\.(?:\\d+|[xX*]))?";
        static readonly string APP_RANGE_ALT = "(?:\\*|x|" + APP_RANGE_CMP + "(?:\\s+" + APP_RANGE_CMP + ")*)";
        public static readonly string APP_RANGE_PATTERN =
            "^\\s*" + APP_RANGE_ALT + "(?:\\s*\\|\\|\\s*" + APP_RANGE_ALT + ")*\\s*$";

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        /// <summary>JS 的 `[...s].length`：按码点计数。</summary>
        static int Chars(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                n++;
            }
            return n;
        }

        static bool IsJsWs(char c)
            => c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f' || c == '\v'
               || c == '\u00a0' || c == '\u1680' || (c >= '\u2000' && c <= '\u200a')
               || c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';

        /// <summary>JS 的 String.prototype.trim（空白集合与 .NET 不同）。</summary>
        static string JsTrim(string s)
        {
            int a = 0, b = s.Length - 1;
            while (a <= b && IsJsWs(s[a])) a++;
            while (b >= a && IsJsWs(s[b])) b--;
            return s.Substring(a, b - a + 1);
        }

        static string Str(object v) => v == null ? "" : DataUtils.JsString(v);

        static readonly Regex SEMVER_CORE = new Regex("^v?([0-9]+)\\.([0-9]+)\\.([0-9]+)", RegexOptions.CultureInvariant);

        /// <summary>只按 MAJOR.MINOR.PATCH 比较；预发布等于其正式版；读不出的版本相等（不算升级）。</summary>
        public static double CompareSemver(object a, object b)
        {
            double[] Core(object v)
            {
                var m = SEMVER_CORE.Match(Str(v).Trim());
                if (!m.Success) return null;
                return new[]
                {
                    double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                    double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
                };
            }
            var pa = Core(a);
            var pb = Core(b);
            if (pa == null || pb == null) return 0;
            for (int i = 0; i < 3; i++)
            {
                double d = pa[i] - pb[i];
                if (d != 0 && !double.IsNaN(d)) return d;
            }
            return 0;
        }

        /// <summary>`value` 是否是目录接受的 https URL。</summary>
        public static bool IsCatalogUrl(object value)
            => value is string s && Chars(s) <= (double)CATALOG_LIMITS["url"] && HTTPS_URL_RE.IsMatch(s);

        /// <summary>
        /// 读一份已解析的目录。ok 仅在没有任何 problem / warning 时为 true，
        /// 这也正是 schemas/catalog.schema.json 接受它的条件。
        /// </summary>
        public static Dictionary<string, object> ReadCatalog(object raw)
        {
            var problems = new List<object>();
            var warnings = new List<object>();
            void Bad(string code, string detail, string path)
                => problems.Add(KitShared.M("code", code, "detail", detail, "path", path, "level", "problem"));
            Dictionary<string, object> Done(Dictionary<string, object> catalog) => KitShared.M(
                "ok", problems.Count == 0 && warnings.Count == 0,
                "catalog", problems.Count > 0 ? null : catalog,
                "problems", problems, "warnings", warnings);

            if (!IsObj(raw))
            {
                Bad("PLUGIN_CATALOG_SHAPE", "the catalogue is not a JSON object", "$");
                return Done(null);
            }
            var d = (Dictionary<string, object>)raw;
            foreach (var k in d.Keys)
                if (!CATALOG_FIELDS.Contains(k))
                    Bad("PLUGIN_CATALOG_SHAPE", "unknown field " + k, k);
            if (d.ContainsKey("$schema") && (!(Get(d, "$schema") is string schema) || Chars(schema) > 200))
                Bad("PLUGIN_CATALOG_FIELD", "\"$schema\" must be a string of at most 200 characters", "$schema");
            if (!(Get(d, "catalog") is double cat) || cat != 1)
                Bad("PLUGIN_CATALOG_SHAPE", "\"catalog\" must be 1", "catalog");
            if (!(Get(d, "name") is string name) || Chars(name) < 1 || Chars(name) > 80)
                Bad("PLUGIN_CATALOG_FIELD", "\"name\" must be 1–80 characters", "name");
            var rawPlugins = Get(d, "plugins");
            if (!(rawPlugins is List<object> pluginList))
                Bad("PLUGIN_CATALOG_SHAPE", "\"plugins\" must be an array", "plugins");
            else if (pluginList.Count > 500)
                Bad("PLUGIN_CATALOG_FIELD", pluginList.Count.ToString(CultureInfo.InvariantCulture) + " plugins, more than 500", "plugins");

            var plugins = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (rawPlugins is List<object> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var at = "plugins[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                    if (!IsObj(list[i]))
                    {
                        Bad("PLUGIN_CATALOG_SHAPE", at + " is not an object", at);
                        continue;
                    }
                    var entry = (Dictionary<string, object>)list[i];
                    foreach (var k in entry.Keys)
                        if (!CATALOG_ENTRY_FIELDS.Contains(k))
                            Bad("PLUGIN_CATALOG_FIELD", at + "." + k + " is not a catalogue field", at + "." + k);
                    foreach (var k in CATALOG_ENTRY_REQUIRED)
                    {
                        var key = (string)k;
                        if (entry.ContainsKey(key)) continue;
                        var code = key == "id" ? "PLUGIN_CATALOG_ID" : key == "sha256" ? "PLUGIN_CATALOG_HASH"
                            : key == "url" ? "PLUGIN_CATALOG_URL" : "PLUGIN_CATALOG_FIELD";
                        Bad(code, at + " lacks " + key, at + "." + key);
                    }
                    if (entry.ContainsKey("id") && !Manifests.IsPluginId(Get(entry, "id")))
                        Bad("PLUGIN_CATALOG_ID", at + ".id is not a plugin id", at + ".id");
                    if (Manifests.IsPluginId(Get(entry, "id")))
                    {
                        var id = (string)Get(entry, "id");
                        if (seen.Contains(id))
                            Bad("PLUGIN_CATALOG_ID", id + " is listed twice", at + ".id");
                        seen.Add(id);
                    }
                    if (entry.ContainsKey("name") && (!(Get(entry, "name") is string en) || Chars(en) < 1 || Chars(en) > 80))
                        Bad("PLUGIN_CATALOG_FIELD", at + ".name must be 1–80 characters", at + ".name");
                    if (entry.ContainsKey("version") && !Manifests.IsSemver(Get(entry, "version")))
                        Bad("PLUGIN_CATALOG_FIELD", at + ".version is not semver", at + ".version");
                    if (entry.ContainsKey("class") && (!(Get(entry, "class") is string cls) || !Manifests.PLUGIN_CLASSES.ContainsKey(cls)))
                        Bad("PLUGIN_CATALOG_FIELD", at + ".class is not a plugin class", at + ".class");
                    if (entry.ContainsKey("description")
                        && (!(Get(entry, "description") is string desc) || Chars(desc) < 1 || Chars(desc) > 400))
                        Bad("PLUGIN_CATALOG_FIELD", at + ".description must be 1–400 characters", at + ".description");
                    if (entry.ContainsKey("url") && !IsCatalogUrl(Get(entry, "url")))
                        Bad("PLUGIN_CATALOG_URL", at + ".url must be an https address with no user or password", at + ".url");
                    if (entry.ContainsKey("sha256") && !Identity.IsContentHash(Get(entry, "sha256")))
                        Bad("PLUGIN_CATALOG_HASH", at + ".sha256 must be 64 lowercase hex digits", at + ".sha256");
                    if (entry.ContainsKey("bytes"))
                    {
                        var bytes = Get(entry, "bytes");
                        bool whole = bytes is double bd && !double.IsNaN(bd) && !double.IsInfinity(bd) && Math.Floor(bd) == bd;
                        if (!whole || (double)bytes < 0 || (double)bytes > Manifests.PLUGIN_MAX_BYTES)
                            Bad("PLUGIN_CATALOG_FIELD", at + ".bytes must be a whole number from 0 to "
                                + GameLogicShared.JsNum(Manifests.PLUGIN_MAX_BYTES), at + ".bytes");
                    }
                    if (entry.ContainsKey("homepage") && !IsCatalogUrl(Get(entry, "homepage")))
                        Bad("PLUGIN_CATALOG_URL", at + ".homepage must be an https address", at + ".homepage");
                    if (entry.ContainsKey("license")
                        && (!(Get(entry, "license") is string lic) || Chars(lic) < 1 || Chars(lic) > 80))
                        Bad("PLUGIN_CATALOG_FIELD", at + ".license must be 1–80 characters", at + ".license");
                    if (entry.ContainsKey("authors"))
                    {
                        var authors = Get(entry, "authors");
                        List<object> authorList = authors is string one ? new List<object> { one } : authors as List<object>;
                        if (!(authors is string) && !(authors is List<object>))
                            Bad("PLUGIN_CATALOG_FIELD", at + ".authors must be a string or a list of strings", at + ".authors");
                        else if (authorList.Count == 0 || authorList.Count > 16
                                 || authorList.Any(a => !(a is string au) || Chars(au) < 1 || Chars(au) > 80))
                            Bad("PLUGIN_CATALOG_FIELD", at + ".authors must be 1–16 names of 1–80 characters", at + ".authors");
                    }
                    if (entry.ContainsKey("app"))
                    {
                        var app = Get(entry, "app");
                        if (!(app is string appStr) || Chars(appStr) < 1 || Chars(appStr) > 80
                            || JsTrim(appStr).Length == 0 || !Manifests.IsVersionRange(appStr))
                            Bad("PLUGIN_CATALOG_FIELD", at + ".app is not a version range", at + ".app");
                    }
                    bool blocked = problems.Any(p =>
                        p is Dictionary<string, object> pd && pd["path"] is string pp
                        && (pp == at || pp.StartsWith(at + ".", StringComparison.Ordinal)));
                    if (!blocked) plugins.Add(entry);
                }
            }
            if (problems.Count > 0) return Done(null);
            return Done(KitShared.M("catalog", 1.0, "name", Get(d, "name"), "plugins", plugins));
        }

        /// <summary>
        /// 一个条目相对本版本的安装状态。installed 是该插件在 plugins/&lt;id&gt;/ 的版本字符串，
        /// null 表示目录在但版本读不出，NotInstalled 表示没安装。不兼容优先于已安装 / 可升级，
        /// 但已安装版本仍然报告。缺 `app` 视为兼容；存在的空 / 空白 / 非范围 `app` 视为不兼容。
        /// </summary>
        public static Dictionary<string, object> EntryStatus(Dictionary<string, object> entry, object installed,
            object appVersion = null)
        {
            var app = Get(entry, "app");
            bool incompatible = entry.ContainsKey("app")
                && (!(app is string appStr) || JsTrim(appStr).Length == 0
                    || !Manifests.IsVersionRange(appStr) || !Manifests.AppCompatible(appStr, appVersion));
            object installedVersion = ReferenceEquals(installed, NotInstalled) ? null : installed;
            if (incompatible)
                return KitShared.M("status", "incompatible", "installedVersion", installedVersion);
            if (ReferenceEquals(installed, NotInstalled))
                return KitShared.M("status", "available", "installedVersion", null);
            if (installed != null && CompareSemver(installed, Get(entry, "version")) < 0)
                return KitShared.M("status", "updatable", "installedVersion", installed);
            return KitShared.M("status", "installed", "installedVersion", installedVersion);
        }

        /// <summary>给 readCatalog 接受的目录加上安装状态（每个条目带 status / installedVersion）。</summary>
        public static List<object> AnnotateCatalog(Dictionary<string, object> catalog, Func<string, object> installed,
            object appVersion = null)
        {
            var outp = new List<object>();
            foreach (var p in (List<object>)Get(catalog, "plugins"))
            {
                var entry = (Dictionary<string, object>)p;
                var merged = new Dictionary<string, object>(entry, StringComparer.Ordinal);
                foreach (var kv in EntryStatus(entry, installed(DataUtils.JsString(Get(entry, "id"))), appVersion))
                    merged[kv.Key] = kv.Value;
                outp.Add(merged);
            }
            return outp;
        }
    }
}
