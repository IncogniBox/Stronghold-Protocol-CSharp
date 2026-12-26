// Stronghold.Sim / Json.cs
//
// 极简 JSON 读取器 + 与原工程一致的取值助手。
//
// 为什么自己写：仿真层要引擎无关（Unity 侧没有 System.Text.Json），而原工程的数据是 JSON；
// 且 JS 的**所有数字都是 double** —— 解析成 double 才能逐位一致（int/long 会在运算里产生不同的舍入）。
// 对象 = Dictionary<string, object>（保留插入顺序？不需要：原实现按对象键遍历的地方都不依赖顺序，
// 唯一依赖顺序的是 Object.entries 的遍历，数据里没有依赖顺序的语义）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stronghold.Sim
{
    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            var v = ParseValue(text, ref i);
            SkipWs(text, ref i);
            return v;
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length)
            {
                char ch = s[i];
                if (ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r') { i++; continue; }
                break;
            }
        }

        static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON 意外结束");
            char ch = s[i];
            switch (ch)
            {
                case '{': return ParseObject(s, ref i);
                case '[': return ParseArray(s, ref i);
                case '"': return ParseString(s, ref i);
                case 't': Expect(s, ref i, "true"); return true;
                case 'f': Expect(s, ref i, "false"); return false;
                case 'n': Expect(s, ref i, "null"); return null;
                default: return ParseNumber(s, ref i);
            }
        }

        static void Expect(string s, ref int i, string lit)
        {
            if (i + lit.Length > s.Length || string.CompareOrdinal(s, i, lit, 0, lit.Length) != 0)
                throw new FormatException("JSON 期望 " + lit + " @" + i);
            i += lit.Length;
        }

        static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            i++;                      // {
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                SkipWs(s, ref i);
                string k = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("JSON 期望 : @" + i);
                i++;
                d[k] = ParseValue(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("JSON 对象未闭合");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return d; }
                throw new FormatException("JSON 对象分隔符 @" + i);
            }
        }

        static List<object> ParseArray(string s, ref int i)
        {
            var a = new List<object>();
            i++;                      // [
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return a; }
            while (true)
            {
                a.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("JSON 数组未闭合");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return a; }
                throw new FormatException("JSON 数组分隔符 @" + i);
            }
        }

        static string ParseString(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("JSON 期望字符串 @" + i);
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char ch = s[i++];
                if (ch == '"') return sb.ToString();
                if (ch != '\\') { sb.Append(ch); continue; }
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException("JSON 非法转义 \\" + e);
                }
            }
            throw new FormatException("JSON 字符串未闭合");
        }

        static double ParseNumber(string s, ref int i)
        {
            int start = i;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] == '+' || s[i] == '-')) i++;
            string lit = s.Substring(start, i - start);
            return double.Parse(lit, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // ---- 取值助手（对齐 JS 的类型判断） ----

        public static bool IsObj(object v) => v is Dictionary<string, object>;
        public static bool IsArr(object v) => v is List<object>;

        public static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        public static List<object> Arr(object v) => v as List<object>;

        public static bool Has(IDictionary<string, object> o, string k) => o != null && o.ContainsKey(k);

        public static object Get(IDictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的 Number()：null → 0、空串 → 0、无法解析 → NaN。</summary>
        public static double Num(object v, double dflt = 0)
        {
            if (v == null) return dflt;
            if (v is double dd) return double.IsNaN(dd) ? dflt : dd;
            if (v is int iv) return iv;
            if (v is long lv) return lv;
            if (v is float fv) return fv;
            if (v is bool) return double.NaN;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? r : double.NaN;
            }
            return dflt;
        }

        public static string Str(object v) => v as string;

        public static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is int iv) return iv != 0;
            if (v is long lv) return lv != 0;
            if (v is float fv) return fv != 0;
            if (v is string s) return s.Length > 0;
            return true;
        }
    }
}
