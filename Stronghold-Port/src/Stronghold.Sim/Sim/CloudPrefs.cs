// Stronghold.Sim / CloudPrefs.cs
//
// 逐行移植自原工程 public/js/ui/cloudPrefs.js：云配置同步的唯一开口 —— 闭白名单、危险键递归拒绝、值 JSON 有界，
// 以及「整次拒绝绝不部分写入」与「写过才安排一次重载」。存储与重载都是注入的（C# 侧没有 localStorage）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    public static class CloudPrefs
    {
        public static readonly List<object> CLOUD_PREF_KEYS = new List<object>
        {
            "settings", "loadout", "ownership", "diy", "conflict", "appearance", "lang",
        };

        public const int CLOUD_PATCH_MAX_BYTES = 128 * 1024;
        public const int CLOUD_PATCH_MAX_DEPTH = 8;

        public static readonly List<object> CLOUD_BAD_KEYS = new List<object> { "__proto__", "constructor", "prototype" };

        public const string CLIENT_CLOUD_UNKNOWN_CATEGORY = "CLIENT_CLOUD_UNKNOWN_CATEGORY";
        public const string CLIENT_CLOUD_BAD_KEY = "CLIENT_CLOUD_BAD_KEY";
        public const string CLIENT_CLOUD_BAD_VALUE = "CLIENT_CLOUD_BAD_VALUE";

        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static bool Has(List<object> list, string value) => list.Any(x => Equals(x, value));

        static string JsTypeof(object v)
        {
            if (v == null) return "null";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            if (v is string) return "string";
            if (v is List<object>) return "array";
            return "object";
        }

        static string JsonValueProblem(object value, int depth)
        {
            if (depth > CLOUD_PATCH_MAX_DEPTH) return "nesting deeper than " + CLOUD_PATCH_MAX_DEPTH + " levels";
            if (value == null) return null;
            if (value is string || value is bool) return null;
            if (value is double d)
                return !double.IsNaN(d) && !double.IsInfinity(d)
                    ? null
                    : "a non-finite number (JSON.stringify would silently turn it into null)";
            if (value is List<object> list)
            {
                foreach (var item in list)
                {
                    var bad = JsonValueProblem(item, depth + 1);
                    if (bad != null) return bad;
                }
                return null;
            }
            if (value is Dictionary<string, object> dict)
            {
                foreach (var v in dict.Values)
                {
                    var bad = JsonValueProblem(v, depth + 1);
                    if (bad != null) return bad;
                }
                return null;
            }
            return "a " + JsTypeof(value) + " (JSON has no such value, and JSON.stringify would silently drop it)";
        }

        static string FindBadKey(object value, int depth)
        {
            if (value == null) return null;
            if (depth > CLOUD_PATCH_MAX_DEPTH) return null;
            if (value is Dictionary<string, object> dict)
            {
                foreach (var name in dict.Keys)
                    if (Has(CLOUD_BAD_KEYS, name)) return name;
                foreach (var name in dict.Keys)
                {
                    var found = FindBadKey(dict[name], depth + 1);
                    if (found != null) return found;
                }
                return null;
            }
            if (value is List<object> list)
            {
                foreach (var item in list)
                {
                    var found = FindBadKey(item, depth + 1);
                    if (found != null) return found;
                }
            }
            return null;
        }

        /// <summary>
        /// 一次取全的冻结快照：每个键 = loadPref(key, null) 解析后的 JSON，缺档 = null；读失败不抛。
        /// </summary>
        public static Dictionary<string, object> ReadCloudPrefs(Func<string, object, object> loadPref = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var keyObj in CLOUD_PREF_KEYS)
            {
                var key = (string)keyObj;
                object value = null;
                try
                {
                    var raw = loadPref != null ? loadPref(key, null) : null;
                    if (!ReferenceEquals(raw, RecordDiff.Undefined)) value = raw;
                }
                catch
                {
                    // loadPref already swallows its own failures: this cell stays null.
                }
                outp[key] = value;
            }
            return outp;
        }

        /// <summary>
        /// 把一份 patch 写进偏好（整次拒绝，绝不部分静默）。返回 `false`，或 `{ applied, reload }`。
        /// </summary>
        public static object ApplyCloudPrefs(object patch, Func<string, object, object> savePref = null,
            Action reload = null, Action<string, string> refuse = null)
        {
            void Refuse(string code, string detail) => refuse?.Invoke(code, detail);

            if (!IsPlainObj(patch))
            {
                var got = patch == null ? "null" : patch is List<object> ? "an array" : JsTypeof(patch);
                Refuse(CLIENT_CLOUD_BAD_VALUE,
                    "cloud apply(...) — the patch must be a plain object of whitelisted preference categories (got " + got + ")");
                return false;
            }
            var patchDict = (Dictionary<string, object>)patch;
            string badKey = null;
            try { badKey = FindBadKey(patchDict, 0); } catch { /* a scan that could not run is treated as no hit */ }
            if (badKey != null)
            {
                Refuse(CLIENT_CLOUD_BAD_KEY,
                    "cloud apply(...) — \"" + badKey + "\" is never accepted, at the top level and at any depth: it rewires or shadows an object's inherited members instead of carrying a preference value");
                return false;
            }
            var named = patchDict.Keys.ToList();
            var unknown = named.Where(k => !Has(CLOUD_PREF_KEYS, k)).ToList();
            if (unknown.Count > 0)
            {
                Refuse(CLIENT_CLOUD_UNKNOWN_CATEGORY,
                    "cloud apply(...) — " + string.Join(", ", unknown.Select(k => "\"" + k + "\""))
                        + (unknown.Count == 1 ? " is" : " are")
                        + " not in the closed whitelist of engine preferences (" + string.Join(", ", CLOUD_PREF_KEYS) + "); nothing was written");
                return false;
            }
            foreach (var keyObj in CLOUD_PREF_KEYS)
            {
                var key = (string)keyObj;
                if (!patchDict.ContainsKey(key)) continue;
                var value = patchDict[key];
                string problem = null;
                int bytes = 0;
                try
                {
                    var verdict = JsonValueProblem(value, 1);
                    if (verdict != null) problem = verdict;
                    else bytes = Encoding.UTF8.GetByteCount(RecordDiff.Stringify(value));
                }
                catch (Exception err)
                {
                    problem = "a value that could not be inspected (" + err.Message + ")";
                }
                if (problem == null && bytes > CLOUD_PATCH_MAX_BYTES)
                    problem = bytes + " bytes, over the " + CLOUD_PATCH_MAX_BYTES + "-byte limit";
                if (problem != null)
                {
                    Refuse(CLIENT_CLOUD_BAD_VALUE,
                        "cloud apply({ " + key + ": … }) — " + problem
                            + "; nothing was written (every category in a patch is validated before any of them is stored)");
                    return false;
                }
            }
            var applied = new List<object>();
            foreach (var keyObj in CLOUD_PREF_KEYS)
            {
                var key = (string)keyObj;
                if (!patchDict.ContainsKey(key)) continue;
                try { savePref?.Invoke(key, patchDict[key]); } catch { /* a broken injection must not take the panel down */ }
                applied.Add(key);
            }
            if (applied.Count == 0) return KitShared.M("applied", applied, "reload", false);
            try { reload?.Invoke(); } catch { /* a refused reload is not a refused write: the bytes are already stored */ }
            return KitShared.M("applied", applied, "reload", true);
        }
    }
}
