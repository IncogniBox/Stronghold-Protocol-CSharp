// Stronghold.Sim / DataUtils.cs
//
// 逐行移植自原工程 shared/plugins/dataUtils.js：纯数据助手（克隆、命名空间、记录 id、JSON 检查、合并）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class DataUtils
    {
        static readonly string[] FORBIDDEN = { "__proto__", "prototype", "constructor" };
        static readonly Regex RECORD_ID = new Regex("^[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant);
        static readonly Regex RECORD_ID_NO_PLUGIN = new Regex("^[a-z0-9_]+_[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant);

        sealed class RefCmp : IEqualityComparer<object>
        {
            public static readonly RefCmp Instance = new RefCmp();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        /// <summary>JS 的 String(v)（对象 → [object Object]，数组 → 逗号连接）。</summary>
        public static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            if (v is List<object> l) return string.Join(",", l.Select(x => x == null ? "" : JsString(x)));
            if (v is Dictionary<string, object>) return "[object Object]";
            return v == null ? "undefined" : v.ToString();
        }

        public static bool IsPlain(object v) => v is Dictionary<string, object>;

        public static bool Own(object v, string k) => v is Dictionary<string, object> d && d.ContainsKey(k);

        public static bool Forbidden(object k) => FORBIDDEN.Contains(JsString(k));

        public static Dictionary<string, object> Problem(string code, string path, string message)
            => KitShared.M("code", code, "path", path, "message", message);

        /// <summary>递归克隆（数组 / 普通对象；标量原样）。</summary>
        public static object Clone(object v)
        {
            if (v is List<object> l) return l.Select(Clone).ToList();
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = Clone(kv.Value);
                return o;
            }
            return v;
        }

        /// <summary>插件 id 的记录命名空间（'-' → '_'）。</summary>
        public static string Namespace(object id) => JsString(id).Replace("-", "_");

        public static bool RecordId(object id, object pluginId, string prefix)
        {
            if (!(id is string s) || s.Length > 64 || !RECORD_ID.IsMatch(s)) return false;
            if (pluginId != null && Truthy(pluginId))
                return s.StartsWith(prefix + "_" + Namespace(pluginId) + "_", StringComparison.Ordinal);
            // ^${prefix}_[a-z0-9_]+_[A-Za-z0-9_-]+$：前缀之后的部分单独校验（前缀按字面量）。
            return s.StartsWith(prefix + "_", StringComparison.Ordinal)
                && RECORD_ID_NO_PLUGIN.IsMatch(s.Substring(prefix.Length + 1));
        }

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>两个插件 id 在 '-' → '_' 之后是否争同一命名空间。</summary>
        public static bool NamespaceCollides(object a, object b)
        {
            var na = Namespace(a);
            var nb = Namespace(b);
            if (na == nb) return true;
            var shortName = na.Length <= nb.Length ? na : nb;
            var longName = na.Length <= nb.Length ? nb : na;
            return longName.StartsWith(shortName + "_", StringComparison.Ordinal);
        }

        /// <summary>一组插件两两命名空间冲突。</summary>
        public static List<object> NamespaceCollisions(List<object> ids)
        {
            var list = (ids ?? new List<object>()).ToList();
            var outp = new List<object>();
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                    if (NamespaceCollides(list[i], list[j]))
                        outp.Add(Problem("PLUGIN_RECORD_ID", JsString(list[j]),
                            "plugin id namespace collides with " + JsString(list[i])));
            return outp;
        }

        /// <summary>克隆前的检查：函数、原型键、过深嵌套与非有限数字都不是数据。</summary>
        public static List<object> JsonProblems(object value, string path = "", bool bounded = true)
        {
            var outp = new List<object>();
            var stack = new List<(object v, string p, int depth, bool leave)> { (value, path, 0, false) };
            var seen = new HashSet<object>(RefCmp.Instance);
            while (stack.Count > 0 && outp.Count < 32)
            {
                var (v, p, depth, leave) = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                if (leave) { seen.Remove(v); continue; }
                if (depth > 64) { outp.Add(Problem("PLUGIN_DATA_LIMIT", p, "JSON nesting exceeds 64")); continue; }
                if (v is double d || v is int || v is long || v is float)
                {
                    double dn = v is double dd ? dd : Convert.ToDouble(v);
                    if (double.IsNaN(dn) || double.IsInfinity(dn) || (bounded && Math.Abs(dn) > 1e9))
                        outp.Add(Problem("PLUGIN_DATA_NUMBER", p, "number must be finite and within ±1e9"));
                }
                else if (v != null && (v is Dictionary<string, object> || v is List<object>))
                {
                    if (seen.Contains(v)) { outp.Add(Problem("PLUGIN_DATA_TYPE", p, "cyclic or shared object; JSON required")); continue; }
                    seen.Add(v);
                    stack.Add((v, p, depth, true));
                    if (v is List<object> arr)
                        for (int i = 0; i < arr.Count; i++) stack.Add((arr[i], p + "." + i, depth + 1, false));
                    else
                        foreach (var kv in (Dictionary<string, object>)v)
                        {
                            if (Forbidden(kv.Key)) outp.Add(Problem("PLUGIN_DATA_PATH", p + "." + kv.Key, "prototype keys are forbidden"));
                            else stack.Add((kv.Value, p + "." + kv.Key, depth + 1, false));
                        }
                }
                else if (!(v is string) && !(v is bool) && v != null)
                    outp.Add(Problem("PLUGIN_DATA_TYPE", p, "JSON value required"));
            }
            return outp;
        }

        /// <summary>递归合并对象；数组与标量整体替换。输入须已经过检查。</summary>
        public static Dictionary<string, object> MergeData(object baseVal, object changes)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (baseVal is Dictionary<string, object> b) foreach (var kv in b) outp[kv.Key] = kv.Value;
            if (changes is Dictionary<string, object> c)
                foreach (var kv in c)
                    outp[kv.Key] = IsObj(kv.Value) && IsObj(Get(baseVal, kv.Key))
                        ? MergeData(Get(baseVal, kv.Key), kv.Value)
                        : Clone(kv.Value);
            return outp;
        }

        public static readonly Dictionary<string, object> RECORD_MAPS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = new List<object> { "chess_x", "chessId" },
            ["enemies"] = new List<object> { "enemy_x", "key" },
            ["items"] = new List<object> { "item_x", "id" },
            ["bands"] = new List<object> { "band_x", "bandId" },
            ["garrisons"] = new List<object> { "garrison_x", "garrisonId" },
            ["effects"] = new List<object> { "effect_x", "effectId" },
            ["waves"] = new List<object> { "wave_x", "id" },
            ["stages"] = new List<object> { "stage_x", "id" },
            ["tokens"] = new List<object> { "token_x", "tokenId" },
        };
    }
}
