// Stronghold.Sim / Manifests.cs
//
// 逐行移植自原工程 shared/plugins/manifest.js 的**基础面**：常量与表（限制、扩展名、类、类型、权限、字段表）、
// id / 路径 / 版本范围判定、声明路径、文件规则、JSON 限制、类状态。
// readPackManifest / readPluginManifest / 目录条目留待下一批（它们依赖 languageName 等显示层）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Manifests
    {
        public const string PLUGIN_MANIFEST = "plugin.json";
        public const string PACK_MANIFEST = "pack.json";
        public const double PLUGIN_INDEX_VERSION = 1;
        public const string PLUGINS_URL = "/plugins/";
        public const string PLUGIN_APP_VERSION = "0.4.2";
        /// <summary>
        /// `APP_ALSO_RUNS`：0.4 仍跑 0.3 的插件面（插件 API 1–2，`versions` 是新可选项），所以为 0.3 线写的插件
        /// 在 0.4.x 上仍兼容；探测值是一个较晚的 0.3 补丁（`>=0.3.0 <0.4.0` / `0.3.x` / `^0.3.1` 都命中）。
        /// </summary>
        static readonly Dictionary<string, string[]> AppAlsoRuns = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["0.4"] = new[] { "0.3.9999" },
        };
        /// <summary>`shared/versions.js` 的官方版本 id（清单 `versions` 字段的校验集）。</summary>
        public static readonly string[] OfficialVersionIds =
        {
            "act2autochess", "act2autochess@V2_1", "act1autochess", "act1autochess@V1_1", "act3autochess@V3_1", "act3autochess@V3_1_1",
        };
        public const string DEFAULT_OFFICIAL_VERSION = "act2autochess";
        public static readonly Dictionary<string, object> PLUGIN_API = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["current"] = 2.0, ["min"] = 1.0,
        };

        /// <summary>[ASSUMED] 插件系统的上限。</summary>
        public static readonly Dictionary<string, object> PLUGIN_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["jsonBytes"] = 8.0 * 1024 * 1024,
            ["jsonDepth"] = 64.0,
            ["number"] = 1e9,
            ["pluginBytes"] = 200.0 * 1024 * 1024,
            ["files"] = 5000.0,
            ["settings"] = 32.0,
            ["options"] = 32.0,
            ["deps"] = 32.0,
            ["themeVars"] = Theme.THEME_VAR_LIMIT,
            ["notices"] = 20.0,
            ["noticeTitle"] = 80.0,
            ["noticeBody"] = 2000.0,
        };

        static List<object> Exts(params string[] xs) => xs.Cast<object>().ToList();

        public static readonly List<object> PLUGIN_IMAGE_EXTS = Exts(".png", ".jpg", ".webp");
        public static readonly List<object> PLUGIN_AUDIO_EXTS = Exts(".mp3", ".ogg");
        public static readonly List<object> ASSET_EXT = Exts(".png", ".jpg", ".webp", ".skel", ".atlas", ".mp3", ".ogg", ".woff2");
        static readonly List<object> MEDIA = Exts(".json", ".png", ".jpg", ".webp", ".skel", ".atlas", ".mp3", ".ogg", ".woff2");

        static Dictionary<string, object> Class(string status, string summary, string[] scopes, string[] defaultScope,
            bool unofficial, string packType, List<object> ext)
            => KitShared.M("status", status, "summary", summary,
                "scopes", scopes.Cast<object>().ToList(), "defaultScope", defaultScope.Cast<object>().ToList(),
                "unofficial", unofficial, "packType", packType, "ext", ext);

        /// <summary>插件类（显示顺序）：lang / cosmetic / content / script / ui / trusted。</summary>
        public static readonly Dictionary<string, object> PLUGIN_CLASSES = BuildPluginClasses();

        static Dictionary<string, object> BuildPluginClasses()
        {
            var classes = new Dictionary<string, object>(StringComparer.Ordinal)
            {
            ["lang"] = Class("supported", "a language: UI strings and, optionally, game texts", new[] { "personal" },
                new[] { "personal" }, false, "lang", Exts(".json")),
            ["cosmetic"] = Class("supported",
                "art, models and audio: the room's host switches it on for the room, a player for themself (P1a)",
                new[] { "room", "personal" }, new[] { "room", "personal" }, true, "assets", MEDIA),
            ["content"] = Class("supported",
                "data patches and new records: operators, enemies, waves, modes (P1b)", new[] { "room" },
                new[] { "room" }, true, "data", MEDIA),
            ["script"] = Class("supported",
                "battle or match code, disabled unless the owner enables and pins it (P3a)", new[] { "room" },
                new[] { "room" }, true, "script", Exts(".json", ".png", ".jpg", ".webp", ".skel", ".atlas", ".mp3", ".ogg", ".woff2", ".js")),
            ["ui"] = Class("supported",
                "interface widgets in a sandboxed frame (P4): read-only, personal, cannot send a match intent",
                new[] { "personal" }, new[] { "personal" }, true, "ui", Exts(".json", ".html", ".js", ".css", ".png")),
            ["trusted"] = Class("supported",
                "native page/server code, disabled unless the owner enables and pins it (P3a)", new[] { "server", "room" },
                new[] { "server" }, true, "trusted",
                Exts(".json", ".png", ".jpg", ".webp", ".skel", ".atlas", ".mp3", ".ogg", ".woff2", ".js", ".html", ".css")),
            };
            // 0.4：cosmetic 包的字节上限（512 MiB）。
            ((Dictionary<string, object>)classes["cosmetic"])["bytes"] = 536870912.0;
            return classes;
        }

        /// <summary>`pluginByteLimit(cls)`：这个类自己的字节上限，未知 / 缺省时回落到 `PLUGIN_LIMITS.pluginBytes`。</summary>
        public static double PluginByteLimit(object cls)
        {
            if (cls is string s && PLUGIN_CLASSES.TryGetValue(s, out var c)
                && c is Dictionary<string, object> cd
                && cd.TryGetValue("bytes", out var b) && b is double d && d > 0) return d;
            return (double)PLUGIN_LIMITS["pluginBytes"];
        }

        /// <summary>`PLUGIN_MAX_BYTES`：所有类里最大的字节上限（zip / 上传在知道 class 之前用它）。</summary>
        public static readonly double PLUGIN_MAX_BYTES = Math.Max(
            (double)PLUGIN_LIMITS["pluginBytes"],
            PLUGIN_CLASSES.Values.OfType<Dictionary<string, object>>()
                .Select(c => c.TryGetValue("bytes", out var b) && b is double d ? d : 0)
                .DefaultIfEmpty(0).Max());

        /// <summary>manifest 1 的类型（packs.json）；class 是它在 manifest 2 里对应的类。</summary>
        public static readonly Dictionary<string, object> PACK_TYPES = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["lang"] = KitShared.M("status", "supported", "live", true,
                "summary", "a language: UI strings and, optionally, game texts", "class", "lang",
                "files", KitShared.M("ui", KitShared.M("required", true, "ext", Exts(".json")),
                    "data", KitShared.M("ext", Exts(".json")))),
            ["assets"] = KitShared.M("status", "planned", "summary", "art, audio and font replacements, client side",
                "class", "cosmetic"),
            ["data"] = KitShared.M("status", "planned", "summary", "data patches the server applies at start",
                "class", "content"),
        };

        static List<object> Classes(params string[] xs) => xs.Cast<object>().ToList();

        /// <summary>manifest 2 可声明的权限，以及允许持有它的类。</summary>
        public static readonly Dictionary<string, object> PERMISSIONS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["assets.override"] = Classes("cosmetic", "content", "script", "trusted"),
            ["assets.add"] = Classes("cosmetic", "content", "script", "trusted"),
            ["theme"] = Classes("cosmetic", "trusted"),
            ["data.patch"] = Classes("content", "script", "trusted"),
            ["data.add"] = Classes("content", "script", "trusted"),
            ["dsl"] = Classes("content", "script", "trusted"),
            ["offers"] = Classes("content", "script", "trusted"),
            ["sim.code"] = Classes("script", "trusted"),
            ["meta.code"] = Classes("script", "trusted"),
            ["mode.code"] = Classes("script", "trusted"),
            ["ui.frame"] = Classes("ui"),
            ["trusted.page"] = Classes("trusted"),
            ["trusted.server"] = Classes("trusted"),
        };

        static readonly string[] PARTS_KEYS =
        {
            "assets", "theme", "data", "operators", "enemies", "modes", "stages", "dsl", "offers", "i18n",
        };

        static readonly string[] V2_FIELDS =
        {
            "$schema", "manifest", "id", "name", "englishName", "description", "version", "versions", "app", "api", "class", "scope",
            "authors", "credits", "license", "homepage", "sourceLang", "requires", "optional", "conflicts", "loadAfter",
            "loadBefore", "priority", "settings", "permissions", "overrides", "rules", "entry", "slots", "notices", "files",
            "lang", "base", "fallback", "complete", "machineTranslated", "numberUnits",
        };

        /// <summary>manifest 2 的顶层字段（排序后，给 API 表用）。</summary>
        public static readonly List<object> MANIFEST_FIELDS = V2_FIELDS.Concat(PARTS_KEYS)
            .Distinct().OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();

        public static readonly List<object> UI_SLOT_IDS = Exts("hud.right", "result.tab", "stats.tab", "room.panel");

        static readonly Regex PACK_ID = new Regex("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$", RegexOptions.CultureInvariant);
        static readonly Regex PLUGIN_ID = new Regex("^[a-z0-9][a-z0-9-]{1,31}$", RegexOptions.CultureInvariant);
        static readonly Regex PACK_PATH = new Regex("^[A-Za-z0-9._ -]+(?:/[A-Za-z0-9._ -]+)*$", RegexOptions.CultureInvariant);
        static readonly Regex EXT = new Regex("\\.[A-Za-z0-9]+$", RegexOptions.CultureInvariant);
        static readonly Regex SEMVER = new Regex(
            "^(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)(?:-[0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*)?(?:\\+[0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*)?$",
            RegexOptions.CultureInvariant);
        static readonly Regex VERSION_CORE = new Regex("^v?([0-9]+)\\.([0-9]+)\\.([0-9]+)", RegexOptions.CultureInvariant);
        static readonly Regex BOUNDS = new Regex(
            "^(\\^|~|>=|<=|>|<|=)?v?([0-9]+)(?:\\.([0-9]+|[xX*]))?(?:\\.([0-9]+|[xX*]))?$",
            RegexOptions.CultureInvariant);
        static readonly Regex WILD = new Regex("^[xX*]$", RegexOptions.CultureInvariant);
        static readonly Regex DOC_MD = new Regex("\\.(?:md|txt)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex DOC_NAME = new Regex(
            "^(?:.*/)?(?:README|LICEN[CS]E|COPYING|NOTICE|AUTHORS|CHANGELOG|CREDITS)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex SPACES = new Regex("\\s+", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "" : v.ToString();
        }

        public static bool IsPackId(object v) => v is string s && PACK_ID.IsMatch(s);
        public static bool IsPluginId(object v) => v is string s && PLUGIN_ID.IsMatch(s);

        /// <summary>包 / 插件目录内的相对路径。</summary>
        public static bool IsPackPath(object rel)
            => rel is string s && s.Length <= 200 && PACK_PATH.IsMatch(s)
               && s.Split('/').All(seg => seg.Trim() == seg && seg.Length > 0 && !seg.StartsWith(".", StringComparison.Ordinal));

        public static string ExtOf(object rel)
        {
            if (!(rel is string s)) return "";
            var m = EXT.Match(s);
            return m.Success ? m.Value.ToLowerInvariant() : "";
        }

        public static bool IsSemver(object v) => v is string s && s.Length <= 64 && SEMVER.IsMatch(s);

        // ---- 版本范围 ---------------------------------------------------------------------------------

        static double[] VersionCore(object v)
        {
            var m = VERSION_CORE.Match(JsStr(v).Trim());
            if (!m.Success) return null;
            return new[]
            {
                double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
            };
        }

        /// <summary>JS 的 `a[0]-b[0] || a[1]-b[1] || a[2]-b[2]`：0 与 NaN 都跳过。</summary>
        static double Cmp(double[] a, double[] b)
        {
            for (int i = 0; i < 3; i++)
            {
                double d = a[i] - b[i];
                if (d != 0 && !double.IsNaN(d)) return d;
            }
            return 0;
        }

        static bool Wild(string s) => s == null || WILD.IsMatch(s);

        /// <summary>range 的一个比较项 → (op, version) 列表；不是比较项 → null。</summary>
        static List<(string op, double[] v)> Bounds(string c)
        {
            if (c == "*" || c == "x") return new List<(string, double[])>();
            var m = BOUNDS.Match(c);
            if (!m.Success) return null;
            string op = m.Groups[1].Success ? m.Groups[1].Value : "";
            string b = m.Groups[3].Success ? m.Groups[3].Value : null;
            string d = m.Groups[4].Success ? m.Groups[4].Value : null;
            double M = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            double N = Wild(b) ? 0 : double.Parse(b, CultureInfo.InvariantCulture);
            double P = Wild(d) ? 0 : double.Parse(d, CultureInfo.InvariantCulture);
            int partial = Wild(b) ? 1 : Wild(d) ? 2 : 3;
            var lo = new[] { M, N, P };
            if (op == "^")
                return new List<(string, double[])> { (">=", lo), ("<", M > 0 ? new[] { M + 1, 0.0, 0.0 } : partial >= 2 ? new[] { 0.0, N + 1, 0.0 } : new[] { 1.0, 0.0, 0.0 }) };
            if (op == "~")
                return new List<(string, double[])> { (">=", lo), ("<", partial >= 2 ? new[] { M, N + 1, 0.0 } : new[] { M + 1, 0.0, 0.0 }) };
            if (op == "" || op == "=")
            {
                if (partial == 3) return new List<(string, double[])> { ("=", lo) };
                return new List<(string, double[])> { (">=", lo), ("<", partial == 2 ? new[] { M, N + 1, 0.0 } : new[] { M + 1, 0.0, 0.0 }) };
            }
            return new List<(string, double[])> { (op, lo) };
        }

        public static bool IsVersionRange(object range)
        {
            var r = JsStr(range).Trim();
            if (r.Length == 0) return true;
            return r.Split("||").All(alt => SPACES.Split(alt.Trim()).All(c => Bounds(c) != null));
        }

        public static bool AppVersionMatches(object range, object version = null)
        {
            var v = VersionCore(version ?? PLUGIN_APP_VERSION);
            var r = JsStr(range).Trim();
            if (v == null || r.Length == 0 || !IsVersionRange(r)) return true;
            return r.Split("||").Any(alt => SPACES.Split(alt.Trim()).All(c =>
            {
                var bounds = Bounds(c);
                return bounds != null && bounds.All(b =>
                {
                    double d = Cmp(v, b.v);
                    return b.op == ">=" ? d >= 0 : b.op == ">" ? d > 0 : b.op == "<=" ? d <= 0 : b.op == "<" ? d < 0 : d == 0;
                });
            }));
        }

        /// <summary>
        /// `appCompatible`：清单 / 目录条目的 `app` 检查。范围直接含这个版本，或含这个版本的小线也跑的探测值
        /// （`APP_ALSO_RUNS`）。依赖 / 冲突的范围仍用 <see cref="AppVersionMatches"/>。
        /// </summary>
        public static bool AppCompatible(object range, object version = null)
        {
            if (AppVersionMatches(range, version)) return true;
            string v = JsStr(version ?? PLUGIN_APP_VERSION);
            var m = System.Text.RegularExpressions.Regex.Match(v, @"^(\d+)\.(\d+)\.");
            if (!m.Success) return false;
            string line = m.Groups[1].Value + "." + m.Groups[2].Value;
            if (!AppAlsoRuns.TryGetValue(line, out var also)) return false;
            return also.Any(alt => AppVersionMatches(range, alt));
        }

        /// <summary>`validPluginVersions`：非空、去重、每项都是注册过的官方版本 id。</summary>
        public static bool ValidPluginVersions(object versions)
        {
            if (!(versions is List<object> list) || list.Count == 0) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in list)
            {
                if (!(item is string id) || !OfficialVersionIds.Contains(id) || !seen.Add(id)) return false;
            }
            return true;
        }

        /// <summary>
        /// `pluginSupportsVersion`：玩法类（content / script / trusted）插件声明了 `versions` 就只看它；没声明 =
        /// 只支持默认 act2。界面 / 语言 / 素材类插件与版本无关。
        /// </summary>
        public static bool PluginSupportsVersion(Dictionary<string, object> manifest, string version = null)
        {
            string cls = manifest != null && manifest.TryGetValue("class", out var c) ? c as string : null;
            if (cls != "content" && cls != "script" && cls != "trusted") return true;
            string want = version ?? DEFAULT_OFFICIAL_VERSION;
            if (manifest != null && manifest.TryGetValue("versions", out var raw) && raw is List<object> list)
                return list.OfType<string>().Contains(want);
            return want == DEFAULT_OFFICIAL_VERSION;
        }

        // ---- 文件 -------------------------------------------------------------------------------------

        static bool IsDocument(string rel) => DOC_MD.IsMatch(rel) || DOC_NAME.IsMatch(rel);
        static bool IsOwnFile(string rel) => rel == PLUGIN_MANIFEST || rel == "plugin.lock.json";

        /// <summary>清单里点到的每一条路径（去重，首次为准）。</summary>
        public static List<object> DeclaredPaths(Dictionary<string, object> manifest)
        {
            var outp = new List<object>();
            void Add(object rel, string at)
            {
                var key = JsStr(rel);
                if (outp.Any(x => (string)Get(x, "rel") == key)) return;
                outp.Add(KitShared.M("rel", rel, "at", at));
            }
            if (Get(manifest, "files") is Dictionary<string, object> files)
                foreach (var kv in files) Add(kv.Value, "files." + kv.Key);
            if (Get(manifest, "parts") is Dictionary<string, object> parts)
                foreach (var kv in parts)
                    if (Get(kv.Value, "files") is List<object> list)
                        foreach (var rel in list) Add(rel, kv.Key);
            if (Get(manifest, "entry") is Dictionary<string, object> entry)
                foreach (var kv in entry) Add(kv.Value, "entry." + kv.Key);
            return outp;
        }

        static string Mb(double bytes) => Math.Round(bytes / 1048576.0, 1, MidpointRounding.AwayFromZero)
            .ToString("F1", CultureInfo.InvariantCulture);

        /// <summary>插件目录的文件规则（类型、大小、数量、清单点到的文件是否存在）。</summary>
        public static Dictionary<string, object> CheckPluginFiles(Dictionary<string, object> manifest, List<object> files)
        {
            var list = PluginErrors.NewIssueList();
            var kind = Get(PLUGIN_CLASSES, JsStr(Get(manifest, "class"))) as Dictionary<string, object>
                       ?? (Dictionary<string, object>)PLUGIN_CLASSES["content"];
            var entryClient = Get(Get(manifest, "entry") as Dictionary<string, object>, "client") as string;
            string clientDir = Equals(Get(manifest, "class"), "ui") && entryClient != null
                ? Regex.Replace(entryClient, "[^/]*$", "") : null;
            double bytes = 0, count = 0;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fRaw in files ?? new List<object>())
            {
                var f = fRaw as Dictionary<string, object>;
                var rel = JsStr(Get(f, "rel"));
                seen.Add(rel);
                bytes += NumOrZero(Get(f, "bytes"));
                if (Truthy(Get(f, "link")))
                {
                    list.Problem("PLUGIN_FILE_LINK", rel + ": a symbolic link (a plugin's files are plain files inside its folder)",
                        KitShared.M("file", rel));
                    continue;
                }
                if (!IsPackPath(rel))
                {
                    list.Problem("PLUGIN_FILE_NAME",
                        rel + ": not a plain file name (letters, digits, . _ - and spaces; no hidden or \"..\" part)",
                        KitShared.M("file", rel));
                    continue;
                }
                if (IsOwnFile(rel) || IsDocument(rel)) continue;
                count++;
                var ext = ExtOf(rel);
                var exts = (List<object>)Get(kind, "ext");
                if (!exts.Any(x => Equals(x, ext)))
                {
                    list.Problem("PLUGIN_FILE_TYPE",
                        rel + ": " + (ext.Length > 0 ? ext : "a file without an extension")
                        + " is not a file a " + JsStr(Get(manifest, "class")) + " plugin may carry ("
                        + string.Join(" ", exts) + ", documents)",
                        KitShared.M("file", rel, "ext", ext, "class", Get(manifest, "class")));
                    continue;
                }
                if (clientDir != null && new[] { ".html", ".js", ".css", ".png" }.Contains(ext)
                    && !rel.StartsWith(clientDir, StringComparison.Ordinal))
                    list.Problem("PLUGIN_FILE_FRAME",
                        rel + ": a frame file outside the folder of entry.client ("
                        + (clientDir.Length > 0 ? clientDir : "the plugin folder") + ")",
                        KitShared.M("file", rel));
                double fbytes = NumOrZero(Get(f, "bytes"));
                if (ext == ".json" && fbytes > (double)PLUGIN_LIMITS["jsonBytes"])
                    list.Problem("PLUGIN_FILE_SIZE",
                        rel + ": " + Mb(fbytes) + " MB, larger than the "
                        + GameLogicShared.JsNum((double)PLUGIN_LIMITS["jsonBytes"] / 1048576.0)
                        + " MB a JSON file may be", KitShared.M("file", rel));
            }
            if ((files?.Count ?? 0) > (double)PLUGIN_LIMITS["files"])
                list.Problem("PLUGIN_FILE_SIZE",
                    files.Count + " files, more than " + GameLogicShared.JsNum((double)PLUGIN_LIMITS["files"]),
                    KitShared.M("where", files.Count + " files"));
            double bytesLimit = PluginByteLimit(Get(manifest, "class"));
            if (bytes > bytesLimit)
                list.Problem("PLUGIN_FILE_SIZE",
                    Mb(bytes) + " MB in all, more than "
                    + GameLogicShared.JsNum(bytesLimit / 1048576.0) + " MB",
                    KitShared.M("where", Mb(bytes) + " MB"));
            foreach (var dRaw in DeclaredPaths(manifest))
            {
                var d = (Dictionary<string, object>)dRaw;
                var rel = JsStr(Get(d, "rel"));
                if (seen.Contains(rel)) continue;
                var at = JsStr(Get(d, "at"));
                list.Problem("PLUGIN_FILE_MISSING", "\"" + at + "\": " + rel + " is missing",
                    KitShared.M("at", at.Split('.').Cast<object>().ToList(), "file", rel));
            }
            return KitShared.M("problems", list.problems, "warnings", list.warnings, "issues", list.issues,
                "bytes", bytes, "count", count);
        }

        static double NumOrZero(object v)
        {
            if (v is double d) return double.IsNaN(d) || double.IsInfinity(d) ? 0 : d;
            if (v is int i) return i;
            if (v is string s && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var r)) return r;
            return 0;
        }

        /// <summary>插件携带的 JSON 的深度 / 数值限制；返回第一个问题或 null。</summary>
        public static string CheckJsonLimits(object value, string numbers = "bound")
        {
            var stack = new List<(object v, int depth, string at)> { (value, 0, "$") };
            double max = (double)PLUGIN_LIMITS["number"];
            while (stack.Count > 0)
            {
                var (v, depth, at) = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                if (v is double d)
                {
                    if (double.IsNaN(d) || double.IsInfinity(d)) return at + ": a number that is not finite";
                    if (numbers == "safe")
                    {
                        if (Math.Abs(d) > max && !IsSafeInteger(d)) return at + ": " + GameLogicShared.JsNum(d) + " is not a safe integer";
                        continue;
                    }
                    if (Math.Abs(d) > max) return at + ": " + GameLogicShared.JsNum(d) + " is beyond ±" + GameLogicShared.JsNum(max);
                    continue;
                }
                if (!Truthy(v) || !(v is Dictionary<string, object> || v is List<object>)) continue;
                if (depth + 1 > (double)PLUGIN_LIMITS["jsonDepth"])
                    return at + ": nested deeper than " + GameLogicShared.JsNum((double)PLUGIN_LIMITS["jsonDepth"]) + " levels";
                if (v is List<object> arr)
                    for (int i = arr.Count - 1; i >= 0; i--) stack.Add((arr[i], depth + 1, at + "[" + i + "]"));
                else
                {
                    var keys = ((Dictionary<string, object>)v).Keys.ToList();
                    for (int i = keys.Count - 1; i >= 0; i--)
                        stack.Add((Get(v, keys[i]), depth + 1, at + "." + keys[i]));
                }
            }
            return null;
        }

        static bool IsSafeInteger(double d) => Math.Floor(d) == d && Math.Abs(d) <= 9007199254740991.0;

        /// <summary>这个版本对某个类做什么：loaded / planned / unsupported。</summary>
        public static string ClassStatus(string cls)
        {
            var status = cls != null && PLUGIN_CLASSES.TryGetValue(cls, out var c) ? Get(c, "status") as string : null;
            return status == "supported" ? "loaded" : status == "planned" ? "planned" : "unsupported";
        }
    }
}


