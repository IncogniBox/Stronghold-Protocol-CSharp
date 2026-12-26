// Stronghold.Sim / I18n.cs
//
// 逐行移植自 shared/i18n.js 的**文本侧**：gettext 风格的 t(msgid, params) / format(template, params)
// （源语言 zh 直接显示 msgid，占位符插值 / 复数形式 / 列表连接 / `{ dn }` 名字解析），外加两个构造器：
//   msg(msgid, params) → { msgid, params }   （wire 消息，由 UI 层渲染）
//   dn(name)           → { dn: String(name) }（名字在渲染时才查词条）
// 多语言注册表（registerLangs / addMessages / setLang / langChain）与词条包加载不在战斗移植范围内：
// 端口只跑源语言 zh，`t()` 恒返回 msgid 的插值结果；`format` 的复数 / 列表分隔 / 名字解析语义照原样保留，
// 语言码规范化沿用已移植的 I18nPacks。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class I18n
    {
        /// <summary>默认语言，也是每个 msgid 的源语言（shared/i18n.js DEFAULT_LANG）。</summary>
        public const string DEFAULT_LANG = I18nPacks.SOURCE_LANG;

        /// <summary>游戏数据名字的翻译器（setNameResolver）；null 时名字保持中文。</summary>
        public static Func<string, string, string> NameResolver;

        /// <summary>`{name}` 或复数 `{name|form|form…}`（两个以上形式）；组 2 是带前导 '|' 的形式。</summary>
        static readonly Regex PLACEHOLDER = new Regex(
            "\\{([A-Za-z0-9_$]+)((?:\\|[^{}|]*){2,})?\\}", RegexOptions.CultureInvariant);

        /// <summary>CLDR 复数类别（Intl.PluralRules 的六个）。</summary>
        public static readonly string[] PLURAL_CATEGORIES = { "zero", "one", "two", "few", "many", "other" };

        static readonly Regex NAMED_FORM = new Regex("^(zero|one|two|few|many|other):", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Own(object o, string k)
        {
            if (o is Dictionary<string, object> d) return d.ContainsKey(k);
            if (o is List<object> a)
            {
                if (k.Length == 0) return false;
                foreach (var ch in k) if (ch < '0' || ch > '9') return false;
                if (!int.TryParse(k, NumberStyles.None, CultureInfo.InvariantCulture, out int i)) return false;
                return i < a.Count && i.ToString(CultureInfo.InvariantCulture) == k;
            }
            return false;
        }

        static object ValueOf(object o, string k)
        {
            if (o is Dictionary<string, object> d) return Get(d, k);
            if (o is List<object> a) return a[int.Parse(k, CultureInfo.InvariantCulture)];
            return null;
        }

        /// <summary>JS 的 String(v)（null 由调用方处理）。</summary>
        static string JsString(object v)
        {
            if (v == null) return "null";
            if (v is string s) return s;
            if (v is bool b) return b ? "true" : "false";
            if (v is double d) return GameLogicShared.JsNum(d);
            return v.ToString();
        }

        /// <summary>JS 的 Number(v)（null → 0、空串 → 0、无法解析 → NaN）。</summary>
        static double Num(object v)
        {
            if (v == null) return 0;
            if (v is bool b) return b ? 1 : 0;
            if (v is double d) return d;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            if (v is List<object> a)
            {
                if (a.Count == 0) return 0;
                if (a.Count == 1) return Num(a[0]);
                return double.NaN;
            }
            return double.NaN;
        }

        /// <summary>已知语言码归一；端口只注册了源语言，其余一律回落默认语言。</summary>
        static string NormLang(string lang) => DEFAULT_LANG;

        /// <summary>语言码通过回退链找到的列表分隔符；中文是 '、'，没有词条时 ', '。</summary>
        public static string ListSep(string lang)
            => NormLang(lang) == DEFAULT_LANG ? "、" : ", ";

        /// <summary>一个复数占位符在语言里的类别（Intl.PluralRules；中文只有 other）。</summary>
        public static string PluralCategory(string lang, double n)
        {
            if (double.IsNaN(n) || double.IsInfinity(n)) return "other";
            string l = I18nPacks.CanonicalLang(lang) ?? "";
            if (l == DEFAULT_LANG || l.StartsWith("zh", StringComparison.Ordinal)) return "other";
            return n == 1 ? "one" : "other";
        }

        /// <summary>
        /// 复数占位符的形式表（'|second|seconds' → one/other；命名形式需要 other、不许重复、不许混用），
        /// 形式不合法 → null。
        /// </summary>
        public static Dictionary<string, string> ParsePluralForms(string forms)
        {
            var parts = (forms.Length > 0 ? forms.Substring(1) : "").Split('|');
            var named = parts.Select(p => NAMED_FORM.Match(p)).ToList();
            if (named.All(m => m.Success))
            {
                var outp = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < parts.Length; i++)
                {
                    string cat = named[i].Groups[1].Value;
                    if (outp.ContainsKey(cat)) return null;
                    outp[cat] = parts[i].Substring(named[i].Length);
                }
                return outp.ContainsKey("other") ? outp : null;
            }
            if (parts.Length == 2 && !named.Any(m => m.Success))
                return new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["one"] = parts[0], ["other"] = parts[1],
                };
            return null;
        }

        /// <summary>复数占位符对一个值的形式（形式表不合法 → null）。</summary>
        public static string PluralForm(string forms, object v, string lang)
        {
            var f = ParsePluralForms(forms);
            if (f == null) return null;
            string cat = PluralCategory(lang, Num(v));
            return f.TryGetValue(cat, out var s) ? s : f["other"];
        }

        /// <summary>渲染一个参数值：null → ''、数组按语言分隔符连接、`{ dn }` 走名字解析、其余 String(v)。</summary>
        public static string RenderValue(object v, string lang, Func<string, string, string> resolve)
        {
            if (v == null) return "";
            if (v is List<object> arr)
                return string.Join(ListSep(lang),
                    arr.Select(x => RenderValue(x, lang, resolve)).Where(x => x.Length > 0));
            if (v is Dictionary<string, object> o)
            {
                if (o.ContainsKey("dn"))
                {
                    string name = JsString(o["dn"] ?? "");
                    if (resolve == null || NormLang(lang) == DEFAULT_LANG || name.Length == 0) return name;
                    try { return resolve(name, lang) ?? name; } catch { return name; }
                }
                return "";
            }
            return JsString(v);
        }

        /// <summary>
        /// 填模板的占位符（纯函数：除 `lang` 的列表分隔符与复数规则外不读全局状态）。调用方没传的占位符
        /// 原样保留，因此 {@0}博士… 这类官方模板不会被清空。
        /// </summary>
        public static string Format(object template, object prms, string lang = null,
            Func<string, string, string> resolveName = null)
        {
            string s = template == null ? "" : JsString(template);
            if (!(prms is Dictionary<string, object>) && !(prms is List<object>)) return s;
            if (!s.Contains("{")) return s;
            string l = NormLang(lang);
            var sb = new StringBuilder();
            int last = 0;
            foreach (Match m in PLACEHOLDER.Matches(s))
            {
                string key = m.Groups[1].Value;
                if (!Own(prms, key)) continue;
                sb.Append(s, last, m.Index - last);
                object v = ValueOf(prms, key);
                if (m.Groups[2].Success) sb.Append(PluralForm(m.Groups[2].Value, v, l) ?? m.Value);
                else sb.Append(RenderValue(v, l, resolveName));
                last = m.Index + m.Length;
            }
            sb.Append(s, last, s.Length - last);
            return sb.ToString();
        }

        /// <summary>把一个 msgid 翻成当前语言（端口恒为源语言 zh），并填入参数。</summary>
        public static string T(object msgid, object prms = null)
            => Format(msgid, prms, DEFAULT_LANG, NameResolver);

        /// <summary>带上下文的 msgid（`context::msgid` 先行）；源语言下两种写法都是 msgid 本身。</summary>
        public static string Tc(string context, object msgid, object prms = null) => T(msgid, prms);

        /// <summary>一个游戏数据名字在当前语言里的写法（tName）。</summary>
        public static string TName(object name, string lang = null)
        {
            string s = name == null ? "" : JsString(name);
            string l = lang ?? DEFAULT_LANG;
            if (s.Length == 0 || l == DEFAULT_LANG || NameResolver == null) return s;
            try { return NameResolver(s, l) ?? s; } catch { return s; }
        }

        // ---- 构造器 ----

        public static Dictionary<string, object> Msg(string msgid, Dictionary<string, object> prms = null)
            => KitShared.M("msgid", msgid, "params", prms ?? new Dictionary<string, object>(StringComparer.Ordinal));

        public static Dictionary<string, object> Dn(object name)
            => KitShared.M("dn", name == null ? "" : JsString(name));

        /// <summary>`isMsg(v)`：带字符串 `msgid` 的结构化消息。</summary>
        public static bool IsMsg(object m)
            => m is Dictionary<string, object> d && d.TryGetValue("msgid", out var id) && id is string;

        /// <summary>`renderMessage(m)`：结构化消息按源语言（中文）渲染；其余按字符串。</summary>
        public static string RenderMessage(object m)
        {
            if (IsMsg(m))
            {
                var d = (Dictionary<string, object>)m;
                return Format(d["msgid"], d.TryGetValue("params", out var p) ? p : null, DEFAULT_LANG, NameResolver);
            }
            return m == null ? "" : JsString(m);
        }

        static readonly Regex PARAM_KEY = new Regex("^[A-Za-z0-9_$]{1,32}$", RegexOptions.CultureInvariant);

        /// <summary>消息参数的 JSON 安全副本（字符串截 200、非有限数 → null、`{dn}`、深度 1 的数组）。</summary>
        public static object CleanParam(object v, int depth = 0)
        {
            if (v is string s) return s.Length > 200 ? s.Substring(0, 200) : s;
            if (v is double d) return double.IsNaN(d) || double.IsInfinity(d) ? null : v;
            if (v is bool) return v;
            if (v is List<object> arr && depth < 1)
                return arr.Take(32).Select(x => CleanParam(x, depth + 1)).ToList();
            if (v is Dictionary<string, object> o && o.ContainsKey("dn"))
            {
                string dn = JsString(o["dn"] ?? "");
                return KitShared.M("dn", dn.Length > 200 ? dn.Substring(0, 200) : dn);
            }
            return null;
        }

        /// <summary>`wireMessage(m)`：`m.toast` / `m.ticker` 带上线的字段（text 是中文渲染）。</summary>
        public static Dictionary<string, object> WireMessage(object m)
        {
            if (!IsMsg(m)) return KitShared.M("text", RenderMessage(m));
            var d = (Dictionary<string, object>)m;
            var outp = KitShared.M("text", RenderMessage(m), "msgid", d["msgid"]);
            d.TryGetValue("params", out var p);
            if (p is List<object> arr)
            {
                outp["params"] = arr.Take(16).Select(x => CleanParam(x)).ToList();
            }
            else if (p is Dictionary<string, object> prms)
            {
                var clean = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in prms.Take(16))
                    if (PARAM_KEY.IsMatch(kv.Key)) clean[kv.Key] = CleanParam(kv.Value);
                outp["params"] = clean;
            }
            return outp;
        }
    }
}
