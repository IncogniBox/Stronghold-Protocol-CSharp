// Stronghold.Sim / TextNumber.cs
//
// 逐行移植自原工程 shared/plugins/textNumber.js：从描述文本里读一个数（计数有上限；百分比与时长保持有限，
// 不被压到计数的下限）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class TextNumber
    {
        static readonly Dictionary<string, double> CN_DIGIT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["一"] = 1, ["二"] = 2, ["两"] = 2, ["三"] = 3, ["四"] = 4, ["五"] = 5,
            ["六"] = 6, ["七"] = 7, ["八"] = 8, ["九"] = 9, ["十"] = 10,
        };

        static string Captured(object text, Regex re)
        {
            if (re == null) return null;
            var m = re.Match(text == null ? "" : DataUtils.JsString(text));
            return m.Success && m.Groups.Count > 1 && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : null;
        }

        /// <summary>JS 的 Number(string)（十进制 / Infinity / 0x 十六进制；别的给 NaN）。</summary>
        static double JsNumber(string s)
        {
            if (s.Length == 0) return 0;
            if (s == "Infinity" || s == "+Infinity") return double.PositiveInfinity;
            if (s == "-Infinity") return double.NegativeInfinity;
            if (s.Length > 2 && s[0] == '0' && (s[1] == 'x' || s[1] == 'X'))
                return long.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h)
                    ? h : double.NaN;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN;
        }

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>文本里捕获的有限数；没有捕获 ⇒ fallback。非有限捕获用有限的 fallback，否则 0。不加计数上限。</summary>
        public static double TextFinite(object text, Regex re, double fallback)
        {
            var raw = Captured(text, re);
            if (raw == null) return fallback;
            if (CN_DIGIT.TryGetValue(raw, out var cn)) return cn;
            var n = JsNumber(raw);
            if (Finite(n)) return n;
            return Finite(fallback) ? fallback : 0;
        }

        /// <summary>文本里的计数：封顶 max(10 × patternId 的官方最大值, 64)；未登记的 pattern 用 64。</summary>
        public static double TextCount(object text, Regex re, double fallback, string patternId)
        {
            var cap = OfficialBounds.DataBound(OfficialBounds.TextMax(patternId));
            var raw = Captured(text, re);
            if (raw != null)
            {
                if (CN_DIGIT.TryGetValue(raw, out var cn)) return Math.Min(cap, cn);
                var n = JsNumber(raw);
                // 匹配到的串不是有限数（一长串 9）仍然算计数：夹到上限，不退回官方 fallback。
                if (!Finite(n)) return cap;
                if (n < 0) return 0;
                return Math.Min(cap, n);
            }
            var safe = Finite(fallback) ? fallback : 0;
            if (safe < 0) return 0;
            return Math.Min(cap, safe);
        }
    }
}
