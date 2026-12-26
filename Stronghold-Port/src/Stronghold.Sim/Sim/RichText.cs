// Stronghold.Sim / RichText.cs
//
// 逐行移植自原工程 public/js/ui/richText.js（官方富文本解析、占位符填值、同名装备描述合并）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class RichText
    {
        /// <summary>官方样式 id → 本地 CSS 修饰类。</summary>
        public static readonly Dictionary<string, object> STYLE_CLASS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ba.vup"] = "rt-vup", ["ba.vdown"] = "rt-vdown", ["ba.rem"] = "rt-rem", ["ba.acrem"] = "rt-note",
            ["ba.kw"] = "rt-kw", ["ba.talpu"] = "rt-vup", ["autochess.gray"] = "rt-note",
            ["autochess.dgreen"] = "rt-mint", ["autochess.green"] = "rt-mint", ["autochess.red"] = "rt-vdown",
            ["autochess.yellow"] = "rt-rem", ["eb.key"] = "rt-kw", ["eb.danger"] = "rt-vdown",
        };

        static readonly Regex TAG_OPEN = new Regex("^<([@$])([A-Za-z0-9_.\\-]{1,48})>", RegexOptions.CultureInvariant);
        static readonly Regex ESCAPED_N = new Regex("\\\\n", RegexOptions.CultureInvariant);
        static readonly Regex CRLF = new Regex("\\r\\n?", RegexOptions.CultureInvariant);
        static readonly Regex PLACEHOLDER = new Regex("\\{(\\d{1,2})(?::([^{}]{1,12}))?\\}", RegexOptions.CultureInvariant);
        static readonly Regex NUM_SPLIT = new Regex("(\\d+(?:\\.\\d+)?)", RegexOptions.CultureInvariant);
        static readonly Regex PROB = new Regex("prob", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>JS 的 `obj[key]`：key 为 null（原值 undefined）时没有这一项。</summary>
        static object GetKey(Dictionary<string, object> d, string k)
            => d != null && k != null && d.TryGetValue(k, out var v) ? v : null;
        static bool IsObj(object v) => v is Dictionary<string, object>;

        /// <summary>官方样式 id → CSS 类（词条 → rt-term，未知 → rt-hl）。</summary>
        public static string RtClassName(string cls, bool term = false)
        {
            if (term) return "rt-term";
            return cls != null && STYLE_CLASS.TryGetValue(cls, out var v) ? (string)v : "rt-hl";
        }

        /// <summary>官方富文本 → 扁平样式段（`{text,cls,term}` 或 `{br:true}`）。</summary>
        public static List<object> ParseRichText(object src)
        {
            var outp = new List<object>();
            if (src == null) return outp;
            var s = CRLF.Replace(ESCAPED_N.Replace(JsString(src), "\n"), "\n");
            var stack = new List<(string cls, bool term)>();
            var buf = new StringBuilder();

            void Flush()
            {
                if (buf.Length == 0) return;
                var cls = stack.Select(t => (object)t.cls).ToList();
                bool term = stack.Any(t => t.term);
                if (outp.Count > 0 && outp[outp.Count - 1] is Dictionary<string, object> prev && !Json.Truthy(Get(prev, "br"))
                    && (bool)Get(prev, "term") == term && ((List<object>)Get(prev, "cls")).Count == cls.Count
                    && ((List<object>)Get(prev, "cls")).SequenceEqual(cls))
                {
                    prev["text"] = (string)prev["text"] + buf.ToString();
                }
                else
                {
                    outp.Add(KitShared.M("text", buf.ToString(), "cls", cls, "term", term));
                }
                buf.Clear();
            }

            int i = 0;
            while (i < s.Length)
            {
                char ch = s[i];
                if (ch == '\n')
                {
                    Flush();
                    outp.Add(KitShared.M("br", true));
                    i += 1;
                    continue;
                }
                if (ch == '<')
                {
                    if (s.Length - i >= 3 && string.CompareOrdinal(s, i, "</>", 0, 3) == 0)
                    {
                        if (stack.Count > 0)
                        {
                            Flush();
                            stack.RemoveAt(stack.Count - 1);
                        }
                        else buf.Append("</>");
                        i += 3;
                        continue;
                    }
                    var m = TAG_OPEN.Match(s.Substring(i, Math.Min(52, s.Length - i)));
                    if (m.Success)
                    {
                        Flush();
                        stack.Add((m.Groups[2].Value, m.Groups[1].Value == "$"));
                        i += m.Length;
                        continue;
                    }
                }
                buf.Append(ch);
                i += 1;
            }
            Flush();
            return outp;
        }

        /// <summary>去掉标记的纯文本（保留换行）。</summary>
        public static string RichTextPlain(object src)
        {
            var sb = new StringBuilder();
            foreach (var seg in ParseRichText(src))
            {
                var d = seg as Dictionary<string, object>;
                sb.Append(Json.Truthy(Get(d, "br")) ? "\n" : (string)Get(d, "text"));
            }
            return sb.ToString();
        }

        static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        /// <summary>按官方格式串格式化数字（'0%' / '0.0%' / '0' / '0.0'）。</summary>
        public static string FormatPlaceholder(object value, object fmt = null)
        {
            double v = JsNumStrict(value);
            if (double.IsNaN(v) || double.IsInfinity(v)) return "?";
            string f = fmt is string fs ? fs : "0";
            bool pct = f.EndsWith("%", StringComparison.Ordinal);
            string core = pct ? f.Substring(0, f.Length - 1) : f;
            int dot = core.IndexOf('.');
            int decimals = dot >= 0 ? Math.Min(4, core.Length - dot - 1) : 0;
            double n = pct ? v * 100 : v;
            double rounded = Math.Round(n, decimals, MidpointRounding.AwayFromZero);
            string fixedText = rounded.ToString("F" + decimals, CultureInfo.InvariantCulture);
            if (double.Parse(fixedText, CultureInfo.InvariantCulture) == 0)
                fixedText = "0" + (decimals > 0 ? "." + new string('0', decimals) : "");
            return pct ? fixedText + "%" : fixedText;
        }

        /// <summary>JS 的 Number(v)（null → 0、空串 → 0、无法解析 → NaN）。</summary>
        static double JsNumStrict(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is float f) return f;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : double.NaN;
            }
            if (v is bool b) return b ? 1 : 0;
            return v == null ? 0 : double.NaN;
        }

        /// <summary>填 `{i:fmt}` / `{i}` 占位符（未知索引原样保留）。</summary>
        public static string FillPlaceholders(object src, List<object> values, List<object> formats = null)
        {
            if (src == null) return "";
            return PLACEHOLDER.Replace(JsString(src), m =>
            {
                int idx = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                object v = values != null && idx < values.Count ? values[idx] : null;
                if (v == null) return m.Value;
                if (v is string vs) return vs;
                object fmt = formats != null && idx < formats.Count ? formats[idx] : null;
                if (!Json.Truthy(fmt)) fmt = m.Groups[2].Success ? m.Groups[2].Value : "0";
                return FormatPlaceholder(v, fmt);
            });
        }

        /// <summary>盟约局内效果文本（层数相关数值已代入）。</summary>
        public static string FormatBondEffect(object bond, object layers = null)
        {
            if (!IsObj(bond)) return "";
            var vals = BondValues(bond, layers);
            var text = Json.Truthy(Get(bond, "effectDescRaw")) ? Get(bond, "effectDescRaw")
                : Json.Truthy(Get(bond, "effectDesc")) ? Get(bond, "effectDesc") : "";
            return FillPlaceholders(text, vals.Item1, vals.Item2);
        }

        /// <summary>effectDescParams → [values, formats]。</summary>
        public static (List<object> values, List<object> formats) BondValues(object bond, object layers)
        {
            var paramsList = Get(bond, "effectDescParams") as List<object> ?? new List<object>();
            var bb = Get(bond, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double layersNum = JsNumStrict(layers);
            double L = !double.IsNaN(layersNum) && !double.IsInfinity(layersNum) ? Math.Max(0, layersNum) : 0;
            var values = new List<object>();
            var formats = new List<object>();
            void Set(int idx, object v)
            {
                while (values.Count <= idx) { values.Add(null); formats.Add(null); }
                values[idx] = v;
            }
            foreach (var pRaw in paramsList)
            {
                var p = pRaw as Dictionary<string, object>;
                if (p == null || !(Get(p, "index") is double idxd) || Math.Floor(idxd) != idxd) continue;
                int index = (int)idxd;
                double baseV = NumOrZero(GetKey(bb, (string)Get(p, "base")));
                double per = NumOrZero(GetKey(bb, (string)Get(p, "perStack")));
                bool chance = PROB.IsMatch(JsString(Get(p, "base")) + "|" + JsString(Get(p, "perStack")));
                double value = chance ? Math.Max(0, Math.Min(1, baseV + per * L)) : baseV + per * L;
                // 0.4：上限读参数自己的 `p.max`（> 0 才生效）
                double maxRaw = JsNumStrict(Get(p, "max"));
                if (!double.IsNaN(maxRaw) && !double.IsInfinity(maxRaw) && maxRaw > 0) value = Math.Min(value, maxRaw);
                Set(index, value);
                formats[index] = Json.Truthy(Get(p, "format")) ? Get(p, "format") : "0";
            }
            return (values, formats);
        }

        static double NumOrZero(object v)
        {
            double n = JsNumStrict(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }
    }
}
