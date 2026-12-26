// Stronghold.Sim / Identity.cs
//
// 逐行移植自原工程 shared/plugins/identity.js（内容身份：canonical JSON、sim 摘要、内容哈希 cs）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    public static class Identity
    {
        public const double CONTENT_HASH_VERSION = 1;
        public const double CS_URL_DIGITS = 16;
        public const double CS_SHORT_DIGITS = 8;

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool IsArr(object v) => v is List<object>;

        public static bool IsContentHash(object v) => v is string s && s.Length == 64
            && s.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        public static string CsUrlPart(object cs) => JsString(cs).Substring(0, Math.Min(16, JsString(cs).Length));

        static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        /// <summary>规范化 JSON：对象键排序、无空白。</summary>
        public static string CanonicalJson(object value)
        {
            if (value == null) return "null";
            if (value is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d))
                    throw new InvalidOperationException("canonicalJson: a number that is not finite");
                return JsonNumber(d);
            }
            if (value is bool b) return b ? "true" : "false";
            if (value is string s) return JsonString(s);
            if (value is Delegate) throw new InvalidOperationException("canonicalJson: a function has no JSON form");
            if (value is List<object> arr) return "[" + string.Join(",", arr.Select(CanonicalJson)) + "]";
            if (value is Dictionary<string, object> obj)
            {
                var keys = obj.Keys.ToList();
                keys.Sort(StringComparer.Ordinal);
                var parts = keys.Select(k => JsonString(k) + ":" + CanonicalJson(obj[k]));
                return "{" + string.Join(",", parts) + "}";
            }
            throw new InvalidOperationException("canonicalJson: a value has no JSON form");
        }

        public static string JsonNumber(double d)
        {
            if (d == Math.Floor(d) && Math.Abs(d) < 1e21) return ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var s = d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            int e = s.IndexOfAny(new[] { 'E', 'e' });
            if (e < 0) return s;
            var mant = s.Substring(0, e);
            var exp = s.Substring(e + 1);
            var sign = exp.StartsWith("-", StringComparison.Ordinal) ? "-" : "+";
            var digits = exp.TrimStart('+', '-').TrimStart('0');
            return mant + "e" + sign + (digits.Length == 0 ? "0" : digits);
        }

        public static string JsonString(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        /// <summary>sim 部分：[path, sha256] 排序后的规范 JSON 的摘要。</summary>
        public static string SimHashOf(object files)
        {
            var list = new List<(string path, string hash)>();
            if (files is Dictionary<string, object> dict)
                foreach (var kv in dict) list.Add((kv.Key, JsString(kv.Value)));
            else if (files is List<object> pairs)
                foreach (var p in pairs)
                    if (p is List<object> pair && pair.Count >= 2)
                        list.Add((JsString(pair[0]), JsString(pair[1])));
            list.Sort((a, b) => string.CompareOrdinal(a.path, b.path));
            for (int i = 1; i < list.Count; i++)
                if (list[i].path == list[i - 1].path)
                    throw new InvalidOperationException("simHashOf: " + list[i].path + " twice");
            var sorted = list.Select(x => (object)new List<object> { x.path, x.hash }).ToList();
            return Sha256.Sha256Hex(CanonicalJson(sorted));
        }

        static string HashRef(object v)
        {
            if (v is string s) return s;
            if (IsObj(v) && Get(v, "sha256") is string h) return h;
            return null;
        }

        /// <summary>JS 的 String(dict[key])：缺键 → "undefined"。</summary>
        static string JsStringOfKey(Dictionary<string, object> d, string k)
            => d != null && d.ContainsKey(k) ? JsString(d[k]) : "undefined";

        /// <summary>内容哈希的输入（规范化形状）。</summary>
        public static Dictionary<string, object> ContentHashInput(Dictionary<string, object> parts)
        {
            parts = parts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var input = KitShared.M(
                "v", CONTENT_HASH_VERSION,
                "app", JsStringOfKey(parts, "app"),
                "sim", JsStringOfKey(parts, "sim"),
                "data", new Dictionary<string, object>(Get(parts, "data") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal),
                "plugins", new List<object>(Get(parts, "plugins") as List<object> ?? new List<object>()),
                "settings", new Dictionary<string, object>(Get(parts, "settings") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal));
            var i18n = Get(parts, "i18n");
            if (IsObj(i18n) && !IsArr(i18n))
            {
                var langs = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)i18n)
                {
                    var hex = HashRef(kv.Value);
                    if (hex != null) langs[kv.Key] = hex;
                }
                if (langs.Count > 0) input["i18n"] = langs;
            }
            var rules = Get(parts, "rules");
            if (IsObj(rules) && !IsArr(rules) && ((Dictionary<string, object>)rules).Count > 0)
                input["rules"] = new Dictionary<string, object>((Dictionary<string, object>)rules, StringComparer.Ordinal);
            // 非默认官方版本的内容集：版本 id 参与 cs（`contentSet.js` 的 `versionPart`）。
            if (Get(parts, "version") is string version && version.Length > 0) input["version"] = version;
            return input;
        }

        /// <summary>内容哈希 cs（64 位小写十六进制）。</summary>
        public static string ContentHashOf(Dictionary<string, object> parts)
            => Sha256.Sha256Hex(CanonicalJson(ContentHashInput(parts)));
    }
}

