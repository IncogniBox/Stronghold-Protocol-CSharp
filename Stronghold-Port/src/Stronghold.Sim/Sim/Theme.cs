// Stronghold.Sim / Theme.cs
//
// 逐行移植自原工程 shared/plugins/theme.js（外观主题变量：token 白名单、颜色/时间/缓动文法、声明读取与合成）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Theme
    {
        /// <summary>一个插件最多设置多少个变量。</summary>
        public const double THEME_VAR_LIMIT = 64;
        /// <summary>值先按原始串截断，再 trim / 解析。</summary>
        public const double THEME_VALUE_LIMIT = 400;

        /// <summary>token 名 → 值必须匹配的文法。</summary>
        public static readonly Dictionary<string, object> THEME_TOKENS = BuildTokens();

        static Dictionary<string, object> BuildTokens()
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            void Add(string kind, params string[] names)
            {
                foreach (var n in names) d[n] = kind;
            }
            Add("colour", "--bg-0", "--bg-1", "--bg-2", "--bg-3", "--bg-4", "--bg-glass",
                "--line", "--line-2", "--line-3",
                "--mint-500", "--mint-400", "--mint-600", "--mint-glow", "--mint-700", "--mint-800", "--mint-900",
                "--mint-a10", "--mint-a20", "--mint-a35", "--gold", "--gold-2", "--gold-a20",
                "--amber", "--amber-a20", "--orange", "--orange-hi", "--orange-a20",
                "--red", "--red-abyss", "--red-premium", "--red-a20", "--ice", "--ice-a20", "--ice-900",
                "--text-hi", "--text-md", "--text-lo", "--text-dim", "--text-on-mint",
                "--diff-funny", "--diff-normal", "--diff-hard", "--diff-abyss",
                "--tier-1", "--tier-2", "--tier-3", "--tier-4", "--tier-5", "--tier-6",
                "--lv-1", "--lv-2", "--lv-3", "--lv-4", "--lv-5", "--lv-6", "--bk-c",
                "--bg-ink", "--modal-bottom", "--modal-top");
            Add("easing", "--ease-out", "--ease-in-out");
            Add("time", "--t-fast", "--t-med", "--t-slow");
            return d;
        }

        static readonly HashSet<string> EASING = new HashSet<string>(StringComparer.Ordinal)
        {
            "linear", "ease", "ease-in", "ease-out", "ease-in-out", "step-start", "step-end",
        };

        const string NUM = "-?(?:\\d+(?:\\.\\d+)?|\\.\\d+)";
        static readonly Regex NUM_RE = new Regex("^" + NUM + "$", RegexOptions.CultureInvariant);
        static readonly Regex COMP_RE = new Regex("^" + NUM + "%?$", RegexOptions.CultureInvariant);
        static readonly Regex PCT_RE = new Regex("^" + NUM + "%$", RegexOptions.CultureInvariant);
        static readonly Regex HEX_RE = new Regex("^#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{4}|[0-9a-fA-F]{3})$",
            RegexOptions.CultureInvariant);
        static readonly Regex TIME_RE = new Regex("^(" + NUM + ")(ms|s)$", RegexOptions.CultureInvariant);
        static readonly Regex FN_RE = new Regex("^(rgb|rgba|hsl|hsla)\\(([^)]*)\\)$", RegexOptions.CultureInvariant);
        static readonly Regex CUBIC_RE = new Regex("^cubic-bezier\\(([^)]+)\\)$", RegexOptions.CultureInvariant);
        static readonly Regex NON_ASCII = new Regex("[^\\x20-\\x7e\\t\\r\\n\\f]", RegexOptions.CultureInvariant);
        static readonly Regex URLISH = new Regex("url\\s*\\(|:\\/\\/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex FORBIDDEN = new Regex(
            "['\"\\\\;{}<>]|var\\s*\\(|expression\\s*\\(|calc\\s*\\(|env\\s*\\(|max\\s*\\(|min\\s*\\(",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex SPACES = new Regex("\\s+", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        static bool HasUrl(string s) => URLISH.IsMatch(s);
        static bool HasForbidden(string s) => FORBIDDEN.IsMatch(s);

        static (List<string> parts, string alpha)? ColourArgs(string inner)
        {
            var slash = inner.Trim().Split('/');
            if (slash.Length > 2) return null;
            var head = slash[0].Trim();
            string alpha = slash.Length == 2 ? slash[1].Trim() : null;
            List<string> parts;
            if (head.Contains(","))
            {
                if (slash.Length != 1) return null;
                parts = head.Split(',').Select(x => x.Trim()).ToList();
                if (alpha == null && parts.Count == 4)
                {
                    alpha = parts[parts.Count - 1];
                    parts.RemoveAt(parts.Count - 1);
                }
            }
            else parts = SPACES.Split(head).Where(p => p.Length > 0).ToList();
            if (parts.Count == 0 || parts.Any(p => p.Length == 0)) return null;
            return (parts, alpha);
        }

        /// <summary>颜色字面量，或 null。</summary>
        public static string AcceptColour(object raw)
        {
            if (!(raw is string rs) || rs.Length > THEME_VALUE_LIMIT) return null;
            var v = rs.Trim();
            if (NON_ASCII.IsMatch(v)) return null;
            if (HEX_RE.IsMatch(v)) return v;
            var fn = FN_RE.Match(v);
            if (!fn.Success || fn.Value != v) return null;
            var args = ColourArgs(fn.Groups[2].Value);
            if (!args.HasValue || args.Value.parts.Count != 3) return null;
            var parts = args.Value.parts;
            var alpha = args.Value.alpha;
            if (alpha != null && !COMP_RE.IsMatch(alpha)) return null;
            if (fn.Groups[1].Value == "rgb" || fn.Groups[1].Value == "rgba")
            {
                if (!parts.All(p => COMP_RE.IsMatch(p))) return null;
                if (fn.Groups[2].Value.Contains(",")
                    && !parts.All(p => p.EndsWith("%", StringComparison.Ordinal) == parts[0].EndsWith("%", StringComparison.Ordinal)))
                    return null;
                return v;
            }
            if (!NUM_RE.IsMatch(parts[0]) || !PCT_RE.IsMatch(parts[1]) || !PCT_RE.IsMatch(parts[2])) return null;
            return v;
        }

        /// <summary>0–2000ms / 0–2s 的时间，或 null。</summary>
        public static string AcceptTime(object raw)
        {
            if (!(raw is string rs) || rs.Length > THEME_VALUE_LIMIT) return null;
            var v = rs.Trim();
            var m = TIME_RE.Match(v);
            if (!m.Success) return null;
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var num)) return null;
            if (double.IsNaN(num) || double.IsInfinity(num) || num < 0) return null;
            if (m.Groups[2].Value == "ms" && num <= 2000) return v;
            if (m.Groups[2].Value == "s" && num <= 2) return v;
            return null;
        }

        /// <summary>缓动关键字或 cubic-bezier()，或 null。</summary>
        public static string AcceptEasing(object raw)
        {
            if (!(raw is string rs) || rs.Length > THEME_VALUE_LIMIT) return null;
            var v = rs.Trim();
            if (EASING.Contains(v)) return v;
            var m = CUBIC_RE.Match(v);
            if (!m.Success) return null;
            var parts = m.Groups[1].Value.Split(',').Select(s => s.Trim()).ToList();
            if (parts.Count != 4) return null;
            var nums = parts.Select(s => NUM_RE.IsMatch(s) && double.TryParse(s, NumberStyles.Float,
                CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToList();
            if (nums.Any(d => double.IsNaN(d) || double.IsInfinity(d))) return null;
            if (nums[0] < 0 || nums[0] > 1 || nums[2] < 0 || nums[2] > 1) return null;
            return v;
        }

        /// <summary>一个 token 允许的值（trim 后），名字或值不合法 → null。</summary>
        public static string AcceptThemeValue(object name, object value)
        {
            var kind = name is string ns && THEME_TOKENS.TryGetValue(ns, out var k) ? (string)k : null;
            if (kind == null || !(value is string vs) || vs.Length > THEME_VALUE_LIMIT || HasUrl(vs) || HasForbidden(vs))
                return null;
            if (kind == "colour") return AcceptColour(value);
            if (kind == "time") return AcceptTime(value);
            if (kind == "easing") return AcceptEasing(value);
            return null;
        }

        static bool TreeHasUrl(object v)
        {
            var stack = new List<object> { v };
            for (int i = 0; i < stack.Count; i++)
            {
                var x = stack[i];
                if (x is string s)
                {
                    if (HasUrl(s)) return true;
                    continue;
                }
                if (x is Dictionary<string, object> d)
                    foreach (var kv in d) stack.Add(kv.Value);
                else if (x is List<object> arr)
                    foreach (var y in arr) stack.Add(y);
                if (stack.Count > 10000) return true;
            }
            return false;
        }

        /// <summary>主题声明 → { vars, problems }。</summary>
        public static Dictionary<string, object> ReadThemeDeclaration(object raw, bool drop = false)
        {
            var problems = new List<object>();
            void Push(string code, string text, List<object> at, string name = "")
                => problems.Add(KitShared.M("code", code, "text", text, "at", at, "name", name));

            Dictionary<string, object> map = null;
            if (IsObj(raw))
            {
                var obj = (Dictionary<string, object>)raw;
                var keys = obj.Keys.ToList();
                if (keys.Count == 0) map = new Dictionary<string, object>(StringComparer.Ordinal);
                else if (keys.Count == 1 && keys[0] == "vars")
                    map = IsObj(obj["vars"]) ? (Dictionary<string, object>)obj["vars"] : null;
                else if (keys.All(k => k.StartsWith("--", StringComparison.Ordinal))) map = obj;
            }
            if (map == null)
            {
                if (TreeHasUrl(raw))
                    Push("PLUGIN_THEME_URL", "\"theme\" names a URL (a theme sets colours, times and easings)",
                        new List<object> { "theme" });
                Push("PLUGIN_THEME_SHAPE", "\"theme\" is not { \"vars\": { \"--token\": \"value\" } } or a flat map of --tokens",
                    new List<object> { "theme" });
                return KitShared.M("vars", null, "problems", problems);
            }
            var names = map.Keys.ToList();
            if (names.Count > THEME_VAR_LIMIT)
                Push("PLUGIN_THEME_LIMIT", "\"theme\" sets more than 64 variables", new List<object> { "theme" });
            var considered = drop ? names.Take((int)THEME_VAR_LIMIT).ToList() : names;
            var vars = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var name in considered)
            {
                var value = map[name];
                var at = new List<object> { "theme", "vars", name };
                if (value is string vs && vs.Length > THEME_VALUE_LIMIT)
                {
                    Push("PLUGIN_THEME_VALUE", "\"theme\" has a value this token does not allow", at, name);
                    continue;
                }
                if (value is string us && HasUrl(us))
                {
                    Push("PLUGIN_THEME_URL", "\"theme\" names a URL (a theme sets colours, times and easings)", at, name);
                    continue;
                }
                if (!THEME_TOKENS.ContainsKey(name))
                {
                    Push("PLUGIN_THEME_NAME", "\"theme\" names a variable that is not a design token of this installation", at, name);
                    continue;
                }
                var ok = AcceptThemeValue(name, value);
                if (ok == null)
                {
                    Push("PLUGIN_THEME_VALUE", "\"theme\" has a value this token does not allow", at, name);
                    continue;
                }
                vars[name] = ok;
            }
            if (!drop && problems.Count > 0) return KitShared.M("vars", null, "problems", problems);
            return KitShared.M("vars", vars, "problems", problems);
        }

        /// <summary>已开启插件的变量（按插件 id 排序，后面的 id 赢同名 token）。</summary>
        public static List<object> ResolveThemeVars(object plugins)
        {
            var list = (plugins is List<object> l ? l : new List<object>())
                .Where(p => p is Dictionary<string, object> d && KitShared.Get(d, "id") is string)
                .Select(p => (Dictionary<string, object>)p)
                .OrderBy(p => (string)KitShared.Get(p, "id"), StringComparer.Ordinal)
                .ToList();
            var won = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in list)
            {
                if (!IsObj(KitShared.Get(p, "vars"))) continue;
                foreach (var kv in (Dictionary<string, object>)KitShared.Get(p, "vars"))
                {
                    var value = AcceptThemeValue(kv.Key, kv.Value);
                    if (value == null) continue;
                    won[kv.Key] = KitShared.M("name", kv.Key, "value", value, "pluginId", (string)KitShared.Get(p, "id"));
                }
            }
            return won.Values.ToList();
        }

        /// <summary>目录条目的主题变量（重新校验；一个都没有 → null）。</summary>
        public static Dictionary<string, object> ThemeVarsOf(object entry)
        {
            var raw = KitShared.Get(KitShared.Get(entry, "theme"), "vars");
            if (!IsObj(raw)) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)raw)
            {
                var value = AcceptThemeValue(kv.Key, kv.Value);
                if (value != null) outp[kv.Key] = value;
            }
            return outp.Count > 0 ? outp : null;
        }
    }
}
