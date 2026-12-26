// Stronghold.Sim / RecordDiff.cs
//
// 逐行移植自 shared/recordDiff.js：覆盖模式的差异预览（官方原文 vs 将要写出的记录）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    public static class RecordDiff
    {
        /// <summary>JS 的 undefined（「这一边根本没有这个字段」）。</summary>
        public static readonly object Undefined = new object();

        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        /// <summary>把一条记录摊平成 路径 → 值；空对象 / 空数组本身也是一条叶子。</summary>
        public static Dictionary<string, object> FlattenRecord(object value, string prefix = "",
            Dictionary<string, object> outMap = null)
        {
            var outp = outMap ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (value is List<object> arr)
            {
                if (arr.Count == 0) outp[prefix] = value;
                else for (int i = 0; i < arr.Count; i++) FlattenRecord(arr[i], prefix + "[" + i + "]", outp);
                return outp;
            }
            if (IsPlainObj(value))
            {
                var d = (Dictionary<string, object>)value;
                if (d.Count == 0) outp[prefix] = value;
                else foreach (var kv in d) FlattenRecord(kv.Value, prefix.Length > 0 ? prefix + "." + kv.Key : kv.Key, outp);
                return outp;
            }
            outp[prefix] = value;
            return outp;
        }

        /// <summary>一个值画成一行短文本（undefined → null）。</summary>
        public static string ShortValue(object v, double limit = 60)
        {
            if (ReferenceEquals(v, Undefined)) return null;
            string text;
            if (v is string s) text = Quote(s);
            else if (v == null) text = "null";
            else if (v is Dictionary<string, object> || v is List<object>) text = Stringify(v);
            else if (v is double d) text = GameLogicShared.JsNum(d);
            else if (v is bool b) text = b ? "true" : "false";
            else text = v.ToString();
            int lim = (int)limit;
            return text.Length > lim ? text.Substring(0, Math.Max(0, lim - 1)) + "…" : text;
        }

        /// <summary>官方原文 → 将要写出的记录：逐条列出会变的叶子路径。</summary>
        public static Dictionary<string, object> DiffRecords(Dictionary<string, object> official,
            Dictionary<string, object> written, double limit = 200)
        {
            var a = FlattenRecord(official);
            var b = FlattenRecord(written);
            var paths = new List<string>(a.Keys);
            foreach (var k in b.Keys) if (!a.ContainsKey(k)) paths.Add(k);
            paths.Sort(StringComparer.Ordinal);
            var changes = new List<object>();
            foreach (var path in paths)
            {
                var from = a.TryGetValue(path, out var fv) ? fv : Undefined;
                var to = b.TryGetValue(path, out var tv) ? tv : Undefined;
                if (JsonEqual(from, to)) continue;
                changes.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["path"] = path, ["from"] = from, ["to"] = to,
                });
            }
            int total = changes.Count;
            int lim = (int)limit;
            List<object> sliced;
            if (lim >= 0) sliced = changes.Take(lim).ToList();
            else sliced = changes.Take(Math.Max(0, total + lim)).ToList();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["changes"] = sliced, ["changed"] = total > 0, ["total"] = (double)total,
                ["truncated"] = total > lim,
            };
        }

        /// <summary>JSON.stringify 口径的相等（对象 / 数组按内容）。</summary>
        static bool JsonEqual(object a, object b)
        {
            if (ReferenceEquals(a, Undefined) || ReferenceEquals(b, Undefined)) return ReferenceEquals(a, b);
            if (a == null || b == null) return a == null && b == null;
            if (a is string sa) return b is string sb && sa == sb;
            if (a is bool ba) return b is bool bb && ba == bb;
            if (a is double da) return b is double db && da == db;
            if (a is Dictionary<string, object> ad)
            {
                if (!(b is Dictionary<string, object> bd) || ad.Count != bd.Count) return false;
                foreach (var kv in ad)
                    if (!bd.TryGetValue(kv.Key, out var bv) || !JsonEqual(kv.Value, bv)) return false;
                return true;
            }
            if (a is List<object> al)
            {
                if (!(b is List<object> bl) || al.Count != bl.Count) return false;
                for (int i = 0; i < al.Count; i++) if (!JsonEqual(al[i], bl[i])) return false;
                return true;
            }
            return Equals(a, b);
        }

        /// <summary>JS 的 JSON.stringify（键按插入顺序、非 ASCII 原样）。</summary>
        public static string Stringify(object v)
        {
            var sb = new StringBuilder();
            Write(sb, v);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object v)
        {
            if (v == null || ReferenceEquals(v, Undefined)) { sb.Append("null"); return; }
            if (v is string s) { sb.Append(Quote(s)); return; }
            if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (v is double d) { sb.Append(GameLogicShared.JsNum(d)); return; }
            if (v is Dictionary<string, object> dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (var kv in dict)
                {
                    if (ReferenceEquals(kv.Value, Undefined)) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(Quote(kv.Key)).Append(':');
                    Write(sb, kv.Value);
                }
                sb.Append('}');
                return;
            }
            if (v is List<object> list)
            {
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var x = list[i];
                    if (ReferenceEquals(x, Undefined)) sb.Append("null");
                    else Write(sb, x);
                }
                sb.Append(']');
                return;
            }
            sb.Append(Quote(v.ToString()));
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
    }
}
