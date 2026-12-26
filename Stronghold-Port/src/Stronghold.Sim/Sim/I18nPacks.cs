// Stronghold.Sim / I18nPacks.cs
//
// 逐行移植自原工程 shared/i18nPacks.js 的**确定性**部分：语言码规范化、清单语言字段、回退链、脚本族。
// 依赖 Intl.DisplayNames 的显示名（languageName / packMeta）不在移植范围内（不同 ICU 数据结果不同）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class I18nPacks
    {
        /// <summary>源语言：msgid 本身就是它的文本，没有对应的包。</summary>
        public const string SOURCE_LANG = "zh";

        /// <summary>
        /// `languageName(code)`：Intl.DisplayNames(code, 'language') 的自称。ICU 数据不随版本变，这里固化常见语言码；
        /// 不认识的码回退成码本身（与原版 catch 后 return code 一致）。
        /// </summary>
        public static object LanguageName(object code)
        {
            string c = code as string;
            if (c == null) return code;
            switch (c)
            {
                case "zh": return "中文";
                case "zh-TW": return "繁體中文";
                case "zh-HK": return "繁體中文";
                case "en": return "English";
                case "ja": return "日本語";
                case "ko": return "한국어";
                case "fr": return "français";
                case "de": return "Deutsch";
                case "es": return "español";
                case "pt": return "português";
                case "it": return "italiano";
                case "ru": return "русский";
                case "th": return "ไทย";
                case "vi": return "Tiếng Việt";
                case "id": return "Indonesia";
                default: return c;
            }
        }

        static readonly Regex HEAD = new Regex("^[A-Za-z]{2,3}$", RegexOptions.CultureInvariant);
        static readonly Regex PART = new Regex("^[A-Za-z0-9]{2,8}$", RegexOptions.CultureInvariant);
        static readonly Regex SCRIPT = new Regex("^[A-Za-z]{4}$", RegexOptions.CultureInvariant);
        static readonly Regex REGION_A = new Regex("^[A-Za-z]{2}$", RegexOptions.CultureInvariant);
        static readonly Regex REGION_N = new Regex("^[0-9]{3}$", RegexOptions.CultureInvariant);
        static readonly Regex WIDE_SCRIPT = new Regex(
            "[\\u1100-\\u11ff\\u2e80-\\u9fff\\uac00-\\ud7af\\uf900-\\ufaff\\uff00-\\uffef]",
            RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        /// <summary>规范大小写的语言码，或 null。</summary>
        public static string CanonicalLang(object v)
        {
            if (!(v is string s)) return null;
            var parts = s.Trim().Replace('_', '-').Split('-');
            if (!HEAD.IsMatch(parts[0] ?? "")) return null;
            var outp = new List<string> { parts[0].ToLowerInvariant() };
            for (int i = 1; i < parts.Length; i++)
            {
                var p = parts[i];
                if (!PART.IsMatch(p)) return null;
                if (i == 1 && SCRIPT.IsMatch(p)) outp.Add(char.ToUpperInvariant(p[0]) + p.Substring(1).ToLowerInvariant());
                else if (REGION_A.IsMatch(p) || REGION_N.IsMatch(p)) outp.Add(p.ToUpperInvariant());
                else outp.Add(p.ToLowerInvariant());
            }
            return string.Join("-", outp);
        }

        public static bool IsLangCode(object v) => v is string s && CanonicalLang(s) == s;

        /// <summary>语言码的语言部分（'pt-BR' → 'pt'）。</summary>
        public static string PrimaryLang(object code) => JsString(code).Split('-')[0];

        static string Str(object v, int max = 200)
        {
            if (!(v is string s) || !Truthy(s.Trim())) return "";
            return s.Trim().Length > max ? s.Trim().Substring(0, max) : s.Trim();
        }

        /// <summary>字符串或列表里的语言码（去掉源语言与重复）。</summary>
        public static List<object> LangList(object v)
        {
            var list = v is List<object> l ? l : v is string s ? new List<object> { s } : new List<object>();
            var outp = new List<object>();
            foreach (var x in list)
            {
                var c = CanonicalLang(x);
                if (c != null && c != SOURCE_LANG && !outp.Contains(c)) outp.Add(c);
            }
            return outp;
        }

        /// <summary>清单里的语言字段（归一化）。</summary>
        public static Dictionary<string, object> LangFields(string code, object m)
        {
            var o = IsObj(m) ? m : new Dictionary<string, object>(StringComparer.Ordinal);
            object baseVal = null;
            bool hasBase = ((Dictionary<string, object>)o).ContainsKey("base");
            var baseRaw = Get(o, "base");
            bool baseDefined = hasBase && (baseRaw == null || baseRaw is string);
            if (hasBase && baseRaw == null) baseVal = null;
            else if (baseRaw is string) baseVal = CanonicalLang(baseRaw);
            if (Equals(baseVal, SOURCE_LANG) || Equals(baseVal, code)) baseVal = null;

            List<object> units = null;
            if (Get(o, "numberUnits") is List<object> unitsRaw && unitsRaw.Count == 2
                && unitsRaw.All(u => Truthy(Str(u, 8))))
                units = unitsRaw.Select(u => (object)Str(u, 8)).ToList();

            var fallback = LangList(Get(o, "fallback")).Where(c => !Equals(c, code)).ToList();
            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["lang"] = code };
            // JS 的 `base` 在原始清单没有这一格（或不是字符串 / null）时是 undefined（序列化时丢掉）；C# 用「有没有键」表达。
            if (baseDefined) outp["base"] = baseVal;
            outp["fallback"] = fallback;
            outp["complete"] = Equals(Get(o, "complete"), true);
            outp["machineTranslated"] = Equals(Get(o, "machineTranslated"), true);
            outp["numberUnits"] = units;
            return outp;
        }

        /// <summary>UI 文件里有多少条译文（非空字符串，下划线开头的元数据不算）。</summary>
        public static double CountStrings(object json)
        {
            double n = 0;
            if (IsObj(json))
                foreach (var kv in (Dictionary<string, object>)json)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal) && kv.Value is string s && s.Length > 0) n++;
            return n;
        }

        /// <summary>t() 依次尝试的语言（源语言最后，环终止）。</summary>
        public static List<object> ComputeChain(string code, Func<string, Dictionary<string, object>> metaOf, Func<string, bool> known)
        {
            var outp = new List<object>();
            void Visit(string c, int depth)
            {
                if (string.IsNullOrEmpty(c) || c == SOURCE_LANG || outp.Contains(c) || depth > 8 || !known(c)) return;
                outp.Add(c);
                var m = metaOf?.Invoke(c) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string baseLang;
                if (((Dictionary<string, object>)m).ContainsKey("base")) baseLang = Get(m, "base") as string;
                else baseLang = c.Contains("-") ? PrimaryLang(c) : null;
                if (baseLang != null) Visit(baseLang, depth + 1);
                if (Get(m, "fallback") is List<object> fb)
                    foreach (var f in fb)
                        if (f is string fs) Visit(fs, depth + 1);
            }
            Visit(code, 0);
            return outp;
        }

        /// <summary>文本的脚本族：cjk（汉字 / 假名 / 谚文 / 全角）或 alphabetic。</summary>
        public static string ScriptOf(object text) => WIDE_SCRIPT.IsMatch(JsString(text ?? "")) ? "cjk" : "alphabetic";
    }
}
