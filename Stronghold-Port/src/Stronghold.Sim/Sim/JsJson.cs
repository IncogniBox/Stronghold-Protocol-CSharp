// Stronghold.Sim / JsJson.cs
//
// 极小的 JSON.stringify 等价物：统计记录的内容指纹（`c.` 前缀的 id）与存储预算都按 JS 的序列化字节算，
// 所以键序必须是**插入顺序**、`undefined` 必须跳过、非有限数写 null。普通对拍走 Canon，不用这里。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stronghold.Sim
{
    public static class JsJson
    {
        /// <summary>JS 的 undefined（对象里跳过、数组里写 null）。</summary>
        public static readonly object Undefined = new object();

        public static string Stringify(object v)
        {
            var sb = new StringBuilder();
            Write(sb, v);
            return sb.ToString();
        }

        /// <summary>`JSON.stringify(v, null, 2)`（插件文件写盘用的两空格缩进；空对象 / 空数组仍是一行）。</summary>
        public static string StringifyIndent(object v)
        {
            var sb = new StringBuilder();
            WriteIndent(sb, v, 0);
            return sb.ToString();
        }

        static void WriteIndent(StringBuilder sb, object v, int depth)
        {
            switch (v)
            {
                case List<object> arr:
                    if (arr.Count == 0) { sb.Append("[]"); return; }
                    sb.Append("[\n");
                    for (int i = 0; i < arr.Count; i++)
                    {
                        if (i > 0) sb.Append(",\n");
                        sb.Append(' ', (depth + 1) * 2);
                        if (ReferenceEquals(arr[i], Undefined)) sb.Append("null");
                        else WriteIndent(sb, arr[i], depth + 1);
                    }
                    sb.Append('\n').Append(' ', depth * 2).Append(']');
                    return;
                case Dictionary<string, object> o:
                    var keys = new List<KeyValuePair<string, object>>();
                    foreach (var kv in o) if (!ReferenceEquals(kv.Value, Undefined)) keys.Add(kv);
                    if (keys.Count == 0) { sb.Append("{}"); return; }
                    sb.Append("{\n");
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (i > 0) sb.Append(",\n");
                        sb.Append(' ', (depth + 1) * 2);
                        WriteString(sb, keys[i].Key);
                        sb.Append(": ");
                        WriteIndent(sb, keys[i].Value, depth + 1);
                    }
                    sb.Append('\n').Append(' ', depth * 2).Append('}');
                    return;
                default:
                    Write(sb, v);
                    return;
            }
        }

        static void Write(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null:
                    sb.Append("null");
                    return;
                case bool b:
                    sb.Append(b ? "true" : "false");
                    return;
                case double d:
                    sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : GameLogicShared.JsNum(d));
                    return;
                case string s:
                    WriteString(sb, s);
                    return;
                case List<object> arr:
                    sb.Append('[');
                    for (int i = 0; i < arr.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        if (ReferenceEquals(arr[i], Undefined)) sb.Append("null");
                        else Write(sb, arr[i]);
                    }
                    sb.Append(']');
                    return;
                case Dictionary<string, object> o:
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in o)
                    {
                        if (ReferenceEquals(kv.Value, Undefined)) continue;
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, kv.Key);
                        sb.Append(':');
                        Write(sb, kv.Value);
                    }
                    sb.Append('}');
                    return;
                default:
                    sb.Append("null");
                    return;
            }
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
