// Stronghold.Sim / GameLogicShared.cs
//
// 逐行移植自 public/js/ui/gameLogic/shared.js：小工具与座位排序。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class GameLogicShared
    {
        /// <summary>JS 的 `typeof v === 'object'`（数组也算；null 不算）。</summary>
        public static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>整数则原样，否则 defaultValue。</summary>
        public static double Int(object v, double d = 0) => IsInt(v) ? (double)v : d;

        public static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));

        /// <summary>棋盘格的稳定键。</summary>
        public static string TileKey(double row, double col) => JsNum(row) + "," + JsNum(col);

        /// <summary>
        /// JS 的数字转字符串（`Number.prototype.toString()`）：与 .NET 的 `"R"` 只有**格式**不同 ——
        /// JS 在 `1e-6 &lt; |x| &lt; 1e21` 区间用十进制（`0.00001`，不是 `1E-05`），指数形式也不补零
        /// （`1e-7` / `1e+21`）。身份哈希（`canonicalJson`）要求逐字节相同，所以这里按 ECMAScript 的
        /// 最短数字串重排。
        /// </summary>
        public static string JsNum(double v)
        {
            if (double.IsNaN(v)) return "NaN";
            if (double.IsPositiveInfinity(v)) return "Infinity";
            if (double.IsNegativeInfinity(v)) return "-Infinity";
            if (v == 0) return "0"; // -0 也是 "0"
            string sign = v < 0 ? "-" : "";
            string r = Math.Abs(v).ToString("R", CultureInfo.InvariantCulture);
            int exp = 0;
            int ei = r.IndexOfAny(new[] { 'E', 'e' });
            string mant = r;
            if (ei >= 0)
            {
                exp = int.Parse(r.Substring(ei + 1), CultureInfo.InvariantCulture);
                mant = r.Substring(0, ei);
            }
            int dot = mant.IndexOf('.');
            string raw = dot >= 0 ? mant.Remove(dot, 1) : mant;
            // n = 小数点在「纯数字串」里的位置（value = 0.digits × 10^n）。
            int n = (dot >= 0 ? dot : mant.Length) + exp;
            int lead = 0;
            while (lead < raw.Length - 1 && raw[lead] == '0') lead++;
            string digits = raw.Substring(lead);
            n -= lead;
            int k = digits.Length;
            if (k <= n && n <= 21)
                return sign + digits + new string('0', n - k);
            if (0 < n && n <= 21)
                return sign + digits.Substring(0, n) + "." + digits.Substring(n);
            if (-6 < n && n <= 0)
                return sign + "0." + new string('0', -n) + digits;
            int e10 = n - 1;
            string tail = k > 1 ? "." + digits.Substring(1) : "";
            return sign + digits.Substring(0, 1) + tail + "e" + (e10 >= 0 ? "+" : "") + e10.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>JS 的 String.prototype.trim（只用到普通空白）。</summary>
        static string JsTrim(string s)
        {
            int a = 0, b = s.Length - 1;
            while (a <= b && char.IsWhiteSpace(s[a])) a++;
            while (b >= a && char.IsWhiteSpace(s[b])) b--;
            return s.Substring(a, b - a + 1);
        }

        static bool TryParseRadix(string body, int radix, out ulong value)
        {
            value = 0;
            if (body.Length == 0) return false;
            foreach (char c in body)
            {
                int digit = c >= '0' && c <= '9' ? c - '0'
                    : c >= 'a' && c <= 'z' ? c - 'a' + 10
                    : c >= 'A' && c <= 'Z' ? c - 'A' + 10 : 99;
                if (digit >= radix) return false;
                value = value * (ulong)radix + (ulong)digit;
            }
            return true;
        }

        /// <summary>JS 的 Number(string)：空串 0、十六进制 / 指数按 JS 规则，解析不出是 NaN。</summary>
        public static double JsNumberText(string s)
        {
            if (s == null) return 0;
            string t = JsTrim(s);
            if (t.Length == 0) return 0;
            if (t == "Infinity" || t == "+Infinity") return double.PositiveInfinity;
            if (t == "-Infinity") return double.NegativeInfinity;
            bool signed = false;
            string body = t;
            if (body.StartsWith("+", StringComparison.Ordinal)) { signed = true; body = body.Substring(1); }
            else if (body.StartsWith("-", StringComparison.Ordinal)) { signed = true; body = body.Substring(1); }
            // JS 不接受带符号的 0x / 0b / 0o。
            if (!signed && body.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && body.Length > 2
                && ulong.TryParse(body.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
                return hex;
            if (!signed && body.StartsWith("0b", StringComparison.OrdinalIgnoreCase) && body.Length > 2
                && TryParseRadix(body.Substring(2), 2, out var bin))
                return bin;
            if (!signed && body.StartsWith("0o", StringComparison.OrdinalIgnoreCase) && body.Length > 2
                && TryParseRadix(body.Substring(2), 8, out var oct))
                return oct;
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return double.NaN;
            // .NET 的 TryParse 接受大小写不敏感的 "infinity"；JS 只认精确的 "Infinity"（上面已处理），
            // 其它拼写都是 NaN。指数溢出（1e999）才是真正的 Infinity。
            if (double.IsInfinity(d) && t.IndexOf('e') < 0 && t.IndexOf('E') < 0) return double.NaN;
            return d;
        }

        /// <summary>按座位排序的玩家（null 丢弃，稳定）。</summary>
        public static List<Dictionary<string, object>> SortedPlayers(Dictionary<string, object> pub)
        {
            var list = pub != null && pub.TryGetValue("players", out var raw) && raw is List<object> arr
                ? arr.Where(IsObj).Select(x => (Dictionary<string, object>)x).ToList()
                : new List<Dictionary<string, object>>();
            return list.OrderBy(p => p.TryGetValue("seat", out var s) ? Int(s, 99) : Int(null, 99)).ToList();
        }
    }
}
