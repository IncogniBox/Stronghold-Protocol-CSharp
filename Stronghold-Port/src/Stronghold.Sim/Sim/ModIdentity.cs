// Stronghold.Sim / ModIdentity.cs
//
// 逐行移植自 shared/modIdentity.js：模组集合的身份（线上形状、摘要、漂移）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ModIdentity
    {
        /// <summary>线上形状的上限。</summary>
        public static readonly Dictionary<string, object> MOD_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["packs"] = 64.0, ["id"] = 64.0, ["hash"] = 64.0, ["api"] = 60.0,
        };

        /// <summary>三个层（DESIGN §28.1）。</summary>
        public static readonly string[] MOD_LAYERS = { "A", "B", "C" };

        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9][A-Za-z0-9_-]{0,31}$", RegexOptions.CultureInvariant);
        static readonly Regex HASH_RE = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
        static readonly Regex DIGEST_RE = new Regex("^[0-9a-f]{16,64}$", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        /// <summary>是否是可接受的包 id。</summary>
        public static bool IsModId(object v) => v is string s && ID_RE.IsMatch(s);

        /// <summary>一条线上身份条目。</summary>
        public static bool IsModEntry(object v)
        {
            if (!IsObj(v)) return false;
            var e = (Dictionary<string, object>)v;
            if (!IsModId(Get(e, "id"))) return false;
            if (!(Get(e, "hash") is string h) || !HASH_RE.IsMatch(h)) return false;
            if (!(Get(e, "layer") is string layer) || Array.IndexOf(MOD_LAYERS, layer) < 0) return false;
            if (!(Get(e, "combat") is bool)) return false;
            if (e.TryGetValue("api", out var api) && api != null)
            {
                if (!(api is string a) || a.Length > (double)MOD_LIMITS["api"]) return false;
            }
            return true;
        }

        /// <summary>一整个模组列表。</summary>
        public static bool IsModList(object v)
        {
            if (!(v is List<object> list) || list.Count > (double)MOD_LIMITS["packs"]) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in list)
            {
                if (!IsModEntry(e)) return false;
                var id = (string)Get(e, "id");
                if (!seen.Add(id)) return false;
            }
            return true;
        }

        /// <summary>是否是本层产出的摘要。</summary>
        public static bool IsModDigest(object v) => v is string s && DIGEST_RE.IsMatch(s);

        /// <summary>字符串（UTF-8）或字节的 sha256，小写十六进制。</summary>
        public static string Sha256Hex(object input)
        {
            var bytes = input is string str ? Encoding.UTF8.GetBytes(str) : input as byte[];
            if (bytes == null) bytes = new byte[0];
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>键排序、无空白的 JSON（同一值永远同一串字节）。</summary>
        public static string CanonicalJson(object value)
        {
            if (value == null || !(value is Dictionary<string, object>) && !(value is List<object>))
                return JsonScalar(value);
            if (value is List<object> list)
                return "[" + string.Join(",", list.Select(CanonicalJson)) + "]";
            var rec = (Dictionary<string, object>)value;
            var keys = rec.Keys.Where(k => !ReferenceEquals(rec[k], RecordDiff.Undefined)).ToList();
            keys.Sort(StringComparer.Ordinal);
            return "{" + string.Join(",", keys.Select(k => Quote(k) + ":" + CanonicalJson(rec[k]))) + "}";
        }

        static string JsonScalar(object v)
        {
            if (v == null || ReferenceEquals(v, RecordDiff.Undefined)) return "null";
            if (v is string s) return Quote(s);
            if (v is bool b) return b ? "true" : "false";
            if (v is double d)
                return double.IsNaN(d) || double.IsInfinity(d) ? "null" : GameLogicShared.JsNum(d);
            return Quote(v.ToString());
        }

        static string Quote(string s)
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
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        /// <summary>包的字节内容哈希：按路径排序的 [path, sha256] 对的 sha256。</summary>
        public static string ModManifestDigest(object manifest)
        {
            var pairs = new List<object>();
            foreach (var e in manifest as List<object> ?? new List<object>())
            {
                if (!IsObj(e)) continue;
                if (!(Get(e, "path") is string p) || !(Get(e, "hash") is string h)) continue;
                pairs.Add(new List<object> { p, h });
            }
            pairs.Sort((a, b) => string.CompareOrdinal((string)((List<object>)a)[0], (string)((List<object>)b)[0]));
            return Sha256Hex(CanonicalJson(pairs));
        }

        /// <summary>模组集合的摘要：按 id 排序的 [[id, hash], …] 的 sha256。</summary>
        public static string ModDigest(object list)
        {
            var pairs = new List<object>();
            foreach (var e in list as List<object> ?? new List<object>())
            {
                if (!IsObj(e) || !IsModId(Get(e, "id"))) continue;
                if (!(Get(e, "hash") is string h) || !HASH_RE.IsMatch(h)) continue;
                pairs.Add(new List<object> { (string)Get(e, "id"), h });
            }
            pairs.Sort((a, b) => string.CompareOrdinal((string)((List<object>)a)[0], (string)((List<object>)b)[0]));
            return Sha256Hex(CanonicalJson(pairs));
        }

        /// <summary>模组集合的线上主体 { digest, packs }；无模组时 null。</summary>
        public static Dictionary<string, object> ModSetOf(object packs)
        {
            var list = (packs as List<object> ?? new List<object>()).Where(IsModEntry).ToList();
            if (list.Count == 0) return null;
            var sorted = list
                .OrderBy(e => (string)Get(e, "id"), StringComparer.Ordinal).ToList();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["digest"] = ModDigest(sorted), ["packs"] = sorted,
            };
        }

        /// <summary>钉住的房间集合与今天装着的那几个包之间的漂移。</summary>
        public static Dictionary<string, object> ModSetDrift(Dictionary<string, object> pinned, List<object> loaded)
        {
            var pinnedList = Get(pinned, "packs") is List<object> pl
                ? pl.Where(p => IsObj(p) && IsModId(Get(p, "id"))).ToList()
                : new List<object>();
            if (pinnedList.Count == 0)
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = true, ["missing"] = new List<object>(), ["changed"] = new List<object>(),
                };
            var now = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in loaded ?? new List<object>())
                if (IsObj(p) && IsModId(Get(p, "id")) && Get(p, "hash") is string ph) now[(string)Get(p, "id")] = ph;
            var missing = new List<string>();
            var changed = new List<Dictionary<string, object>>();
            foreach (var pRaw in pinnedList)
            {
                var p = (Dictionary<string, object>)pRaw;
                var id = (string)Get(p, "id");
                var was = Get(p, "hash") is string ph2 ? ph2 : "";
                if (!now.TryGetValue(id, out var isNow)) { missing.Add(id); continue; }
                if (isNow == null) isNow = "";
                if (was.Length > 0 && isNow.Length > 0 && was != isNow)
                    changed.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = id, ["was"] = was, ["now"] = isNow,
                    });
            }
            missing.Sort(StringComparer.Ordinal);
            changed.Sort((a, b) => string.CompareOrdinal((string)a["id"], (string)b["id"]));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = missing.Count == 0 && changed.Count == 0,
                ["missing"] = missing.Cast<object>().ToList(),
                ["changed"] = changed.Cast<object>().ToList(),
            };
        }
    }
}
