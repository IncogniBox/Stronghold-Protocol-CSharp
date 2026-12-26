// Stronghold.Sim / PlayerName.cs
//
// 逐行移植自原工程 public/js/ui/playerName.js（昵称归一化：NFC、去孤立代理项 / 控制 / 不可见 / 双向字符、
// 折叠空白、截到 NAME_MAX_LEN 个 UTF-16 码元）。
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class PlayerName
    {
        /// <summary>shared/constants.js 的 NAME_MAX_LEN。</summary>
        public const int NAME_MAX_LEN = 12;

        // 与 JS 正则逐字一致：控制 / 零宽 / 双向 / BOM。
        static readonly Regex CONTROL_CHARS = new Regex(
            "[\\u0000-\\u001f\\u007f-\\u009f\\u00ad\\u200b-\\u200f\\u2028-\\u202e\\u2060-\\u206f\\ufeff]",
            RegexOptions.CultureInvariant);

        // JS 的 \s（比 .NET 多 \ufeff，少 \u0085）。
        static readonly Regex JS_WS = new Regex(
            "[ \\t\\n\\r\\f\\v\\u00a0\\u1680\\u2000-\\u200a\\u2028\\u2029\\u202f\\u205f\\u3000\\ufeff]+",
            RegexOptions.CultureInvariant);

        static readonly Regex DOUBLE_SPACE = new Regex(" {2,}", RegexOptions.CultureInvariant);
        static readonly Regex TRAILING_HIGH = new Regex("[\\ud800-\\udbff]$", RegexOptions.CultureInvariant);

        /// <summary>去掉孤立代理项（保留成对的高低位）。</summary>
        public static string StripLoneSurrogates(string str)
        {
            var sb = new StringBuilder(str.Length);
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                if (c >= '\ud800' && c <= '\udbff')
                {
                    char n = i + 1 < str.Length ? str[i + 1] : '\0';
                    if (n >= '\udc00' && n <= '\udfff') { sb.Append(c).Append(n); i++; }
                    continue;
                }
                if (c >= '\udc00' && c <= '\udfff') continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        static string JsString(object raw)
        {
            if (raw == null) return "";
            if (raw is string s) return s;
            if (raw is double d) return GameLogicShared.JsNum(d);
            if (raw is bool b) return b ? "true" : "false";
            if (raw is List<object> l)
            {
                var parts = new List<string>();
                foreach (var x in l) parts.Add(x is Dictionary<string, object> ? "[object Object]" : JsString(x));
                return string.Join(",", parts);
            }
            return "[object Object]";
        }

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length - 1;
            while (a <= b && IsJsWs(s[a])) a++;
            while (b >= a && IsJsWs(s[b])) b--;
            return s.Substring(a, b - a + 1);
        }

        static bool IsJsWs(char c)
            => c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f' || c == '\v'
               || c == '\u00a0' || c == '\u1680' || (c >= '\u2000' && c <= '\u200a')
               || c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';

        /// <summary>按服务端的规则归一化昵称。</summary>
        public static string SanitizeName(object raw)
        {
            var s = JsString(raw);
            try { s = s.Normalize(NormalizationForm.FormC); }
            catch { /* 孤立代理项：保持原样 */ }
            s = StripLoneSurrogates(s);
            s = JS_WS.Replace(s, " ");
            s = CONTROL_CHARS.Replace(s, "");
            s = DOUBLE_SPACE.Replace(s, " ");
            s = JsTrim(s);
            if (s.Length > NAME_MAX_LEN)
            {
                s = s.Substring(0, NAME_MAX_LEN);
                if (TRAILING_HIGH.IsMatch(s)) s = s.Substring(0, s.Length - 1);
                s = JsTrim(s);
            }
            return s;
        }

        public static bool IsValidName(object raw) => SanitizeName(raw).Length > 0;
    }
}
