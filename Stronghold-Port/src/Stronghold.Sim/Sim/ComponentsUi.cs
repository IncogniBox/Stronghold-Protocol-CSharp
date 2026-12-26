// Stronghold.Sim / ComponentsUi.cs
//
// 逐行移植自 ui/components.js 的纯部分：24×24 图标路径、罗马数字、层级角标、深链期限、延迟分档、
// 难度名 / 色 / 图标键、医生编号、进度条数值与倒计时读数。Preact 渲染与 SVG 组装由表现层负责。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class ComponentsUi
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        static Dictionary<string, object> Icon(string d, bool eo = false)
            => eo ? KitShared.M("d", d, "eo", true) : KitShared.M("d", d);

        /// <summary>24×24 的字形路径（`eo` = even-odd 填充规则）。</summary>
        public static readonly Dictionary<string, object> ICONS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["check"] = Icon("M9.5 16.2 5.3 12l-1.4 1.4 5.6 5.6L20.1 8.4 18.7 7z"),
            ["close"] = Icon("M6.4 5 5 6.4 10.6 12 5 17.6 6.4 19 12 13.4 17.6 19 19 17.6 13.4 12 19 6.4 17.6 5 12 10.6z"),
            ["exit"] = Icon("M20 3H10v2h8v14h-8v2h10zM8.4 7.4 7 6l-6 6 6 6 1.4-1.4L4.8 13H15v-2H4.8z"),
            ["crown"] = Icon("M3 7l4.6 4.2L12 4l4.4 7.2L21 7l-1.8 10H4.8zM5 19h14v2H5z"),
            ["robot"] = Icon("M11 2h2v3h4a3 3 0 0 1 3 3v8a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3V8a3 3 0 0 1 3-3h4zM8.5 9.5a1.75 1.75 0 1 0 0 3.5 1.75 1.75 0 0 0 0-3.5zm7 0a1.75 1.75 0 1 0 0 3.5 1.75 1.75 0 0 0 0-3.5zM9 15v1.6h6V15zM1 10h2v5H1zm20 0h2v5h-2z", true),
            ["copy"] = Icon("M8 3h11v13h-2V5H8zM5 7h10v14H5zm2 2v10h6V9z", true),
            ["link"] = Icon("M9 7H6.5a5 5 0 0 0 0 10H9v-2H6.5a3 3 0 0 1 0-6H9zm6 0h2.5a5 5 0 0 1 0 10H15v-2h2.5a3 3 0 0 0 0-6H15zM8 11h8v2H8z"),
            ["plus"] = Icon("M11 4h2v7h7v2h-7v7h-2v-7H4v-2h7z"),
            ["minus"] = Icon("M4 11h16v2H4z"),
            ["user"] = Icon("M12 3a4 4 0 1 1 0 8 4 4 0 0 1 0-8zM4 21a8 7 0 0 1 16 0z"),
            ["users"] = Icon("M9 4a3.5 3.5 0 1 1 0 7 3.5 3.5 0 0 1 0-7zM2 20a7 6.5 0 0 1 14 0zM16.5 5a3 3 0 1 1 0 6 3 3 0 0 1 0-6zm.9 8.1A6.5 6 0 0 1 22.5 20H18a8.6 8.6 0 0 0-2.4-6.1 6 6 0 0 1 1.8-.8z"),
            ["rook"] = Icon("M5 3h3v2h2V3h4v2h2V3h3v5l-2 2v7l2 2v2H5v-2l2-2v-7L5 8z"),
            ["signal"] = Icon("M2 17h3v4H2zm6-4h3v8H8zm6-4h3v12h-3zm6-4h3v16h-3z"),
            ["chart"] = Icon("M4 12h4v7H4zm6-6h4v13h-4zm6 3h4v10h-4zM3 20h18v2H3z"),
            ["refresh"] = Icon("M12 4a8 8 0 0 1 7.4 5H17v2h6V5h-2v2.3A10 10 0 0 0 2 12h2a8 8 0 0 1 8-8zm0 16a8 8 0 0 1-7.4-5H7v-2H1v6h2v-2.3A10 10 0 0 0 22 12h-2a8 8 0 0 1-8 8z"),
            ["snow"] = Icon("M11 2h2v4.2l2.3-2.3 1.4 1.4-3.7 3.7v2h2l3.7-3.7 1.4 1.4-2.3 2.3H22v2h-4.2l2.3 2.3-1.4 1.4-3.7-3.7h-2v2l3.7 3.7-1.4 1.4-2.3-2.3V22h-2v-4.2l-2.3 2.3-1.4-1.4 3.7-3.7v-2H9l-3.7 3.7-1.4-1.4L6.2 13H2v-2h4.2L3.9 8.7l1.4-1.4L9 11h2V9L7.3 5.3l1.4-1.4L11 6.2z"),
            ["chevronRight"] = Icon("M8.6 5 7.2 6.4 12.8 12l-5.6 5.6L8.6 19l7-7z"),
            ["chevronLeft"] = Icon("M15.4 5l1.4 1.4-5.6 5.6 5.6 5.6-1.4 1.4-7-7z"),
            ["chevrons"] = Icon("M5.6 5 4.2 6.4 9.8 12l-5.6 5.6L5.6 19l7-7zm7 0-1.4 1.4 5.6 5.6-5.6 5.6 1.4 1.4 7-7z"),
            ["hourglass"] = Icon("M6 2h12v2h-1v3.5L13.5 12l3.5 4.5V20h1v2H6v-2h1v-3.5l3.5-4.5L7 7.5V4H6zm3 2v2.8l3 3.9 3-3.9V4zm0 16h6v-2.8l-3-3.9-3 3.9z", true),
            ["dots"] = Icon("M5 10.3a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4zm7 0a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4zm7 0a1.7 1.7 0 1 1 0 3.4 1.7 1.7 0 0 1 0-3.4z"),
            ["key"] = Icon("M14.5 3a6.5 6.5 0 1 1-2.6 12.5l-1.1 1.1H9v2H7v2H3v-3.6l5.5-5.5A6.5 6.5 0 0 1 14.5 3zm1.5 3a2 2 0 1 0 0 4 2 2 0 0 0 0-4z", true),
            ["search"] = Icon("M10 3a7 7 0 0 1 5.6 11.2l5.6 5.6-1.4 1.4-5.6-5.6A7 7 0 1 1 10 3zm0 2a5 5 0 1 0 0 10 5 5 0 0 0 0-10z", true),
            ["info"] = Icon("M12 2a10 10 0 1 1 0 20 10 10 0 0 1 0-20zm-1 8v7h2v-7zm0-3v2h2V7z", true),
            ["warn"] = Icon("M12 2 1 21h22zm-1 7v6h2V9zm0 7.5v2h2v-2z", true),
            ["play"] = Icon("M7 4v16l13-8z"),
            ["mic"] = Icon("M12 14a3 3 0 0 0 3-3V5a3 3 0 0 0-6 0v6a3 3 0 0 0 3 3zm5-3a5 5 0 0 1-10 0H5a7 7 0 0 0 6 6.9V21H8v2h8v-2h-3v-3.1A7 7 0 0 0 19 11z"),
            ["edit"] = Icon("M3 17.2V21h3.8l11-11-3.8-3.8zM20.7 7.1a1 1 0 0 0 0-1.4l-2.4-2.4a1 1 0 0 0-1.4 0l-1.8 1.8 3.8 3.8z"),
            ["sword"] = Icon("M20 3h1v4L10.4 17.6l1.4 1.4-1.4 1.4-2.1-2.1-3.5 3.5-1.4-1.4 3.5-3.5L4.8 14.8l1.4-1.4 1.4 1.4L18 4z"),
            ["shield"] = Icon("M12 2 4 5v6c0 5 3.4 9.3 8 11 4.6-1.7 8-6 8-11V5z"),
            ["wifiOff"] = Icon("M2 17h3v4H2zm6-4h3v8H8zm6-4h3v12h-3zm6-4h3v16h-3zM2.4 1 23 21.6 21.6 23 1 2.4z"),
            ["expand"] = Icon("M3 3h7v2H5v5H3zm11 0h7v7h-2V5h-5zM3 14h2v5h5v2H3zm16 0h2v7h-7v-2h5z"),
            ["collapse"] = Icon("M8 3h2v7H3V8h5zm6 0h2v5h5v2h-7zM3 14h7v7H8v-5H3zm11 0h7v2h-5v5h-2z"),
            ["homePlus"] = Icon("M12 2 22 10.5V21H2V10.5zm0 2.6-8 6.8V19h16v-7.6zM11 10h2v2.5h2.5v2H13V17h-2v-2.5H8.5v-2H11z", true),
            ["rotate"] = Icon("M7 2h8a2 2 0 0 1 2 2v7h-2V4H7v16h4v2H7a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2zm8 12h5a2 2 0 0 1 2 2v4a2 2 0 0 1-2 2h-5a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2zm0 2v4h5v-4z", true),
            ["book"] = Icon("M2 4h7.5A3.5 3.5 0 0 1 12 5.1 3.5 3.5 0 0 1 14.5 4H22v16h-7.5a1.5 1.5 0 0 0-1.5 1.5h-2A1.5 1.5 0 0 0 9.5 20H2zm2 2v12h5.5c.5 0 1 .1 1.5.3V7.5A1.5 1.5 0 0 0 9.5 6zm10.5 0A1.5 1.5 0 0 0 13 7.5v10.8c.5-.2 1-.3 1.5-.3H20V6z", true),
            ["eye"] = Icon("M12 5c5 0 9 4.5 10 7-1 2.5-5 7-10 7S3 14.5 2 12c1-2.5 5-7 10-7zm0 3a4 4 0 1 0 0 8 4 4 0 0 0 0-8zm0 2a2 2 0 1 1 0 4 2 2 0 0 1 0-4z", true),
        };

        static readonly string[] ROMAN = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        /// <summary>JS 的 Number(v)。</summary>
        static double JsNumber(object v)
        {
            if (ReferenceEquals(v, JsJson.Undefined)) return double.NaN;
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s) return GameLogicShared.JsNumberText(s);
            return double.NaN;
        }

        /// <summary>`ROMAN[n | 0] || ''`。</summary>
        public static string Roman(object n)
        {
            int i = ToInt32(JsNumber(n));
            return i >= 0 && i < ROMAN.Length ? ROMAN[i] : "";
        }

        /// <summary>JS 的 `x | 0`：NaN / ±Infinity → 0；其余向零截断并按 int32 回绕。</summary>
        static int ToInt32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            double t = Math.Truncate(d);
            if (t < int.MinValue || t > int.MaxValue) return unchecked((int)(long)(t % 4294967296.0));
            return (int)t;
        }

        /// <summary>`Math.max(1, Math.min(6, Number(tier) | 0 || 1))`（0.4 去掉 7 阶）。</summary>
        public static double TierLevel(object tier)
        {
            int i = ToInt32(JsNumber(tier));
            if (i == 0) i = 1;
            return Math.Max(1, Math.Min(6, i));
        }

        /// <summary>
        /// `tierChipUrl(t)`：官方八边形贴图（`shopCard/img_chess_level_N`），没有就退到本地素材
        /// （`ui/battle/img_chess_level_N`）。0.4 去掉了 1…6 的区间守卫：任何值都按模板串进路径。
        /// </summary>
        public static string TierChipUrl(object t, object assets, Func<string, string, string> localAsset)
        {
            string name = "img_chess_level_" + JsStr(t);
            return AssetUrls.UiUrl(assets, "shopCard/" + name) ?? localAsset?.Invoke("ui/battle", name);
        }

        /// <summary>JS 模板串里的值：null → "null"，undefined → "undefined"，数字用最短往返写法。</summary>
        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d)
            {
                if (d == Math.Floor(d) && !double.IsInfinity(d)) return ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
            if (v is bool b) return b ? "true" : "false";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return "null";
        }

        /// <summary>`Number.isFinite(deadline) && deadline > 0`。</summary>
        public static bool HasDeadline(object deadline)
            => deadline is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0;

        /// <summary>`max(0, ceil((deadline - now) / 1000))`；没有期限 null。</summary>
        public static double? SecondsLeft(object deadline, double now)
        {
            if (!HasDeadline(deadline)) return null;
            return Math.Max(0, Math.Ceiling(((double)deadline - now) / 1000));
        }

        /// <summary>医生编号：FNV-1a（每个码点）取模 10000，补到四位。</summary>
        public static string DoctorNo(object id)
        {
            string text = id == null || ReferenceEquals(id, JsJson.Undefined) ? "" : DataUtils.JsString(id);
            uint h = 2166136261u;
            for (int i = 0; i < text.Length; i++)
            {
                int cp;
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    cp = char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }
                else cp = text[i];
                h ^= (uint)cp;
                unchecked { h *= 16777619u; }
            }
            string s = (h % 10000).ToString(CultureInfo.InvariantCulture);
            return s.PadLeft(4, '0');
        }

        /// <summary>延迟胶囊：`off` / `low`(&lt;60) / `medium`(&lt;200) / `high`，数值封顶 9999。</summary>
        public static Dictionary<string, object> PingInfo(object ms, bool online)
        {
            bool ok = online && ms is double d && !double.IsNaN(d) && !double.IsInfinity(d);
            string tier = !ok ? "off" : (double)ms < 60 ? "low" : (double)ms < 200 ? "medium" : "high";
            object text = ok ? Math.Min(9999, Math.Floor((double)ms + 0.5)) : "--";
            return KitShared.M("ok", ok, "tier", tier, "text", text,
                "icon", ok ? "signal" : "wifiOff",
                "title", ok ? "当前延迟 " + GameLogicShared.JsNum((double)ms) + "ms" : "未连接");
        }

        static readonly Dictionary<string, string> DIFFICULTY_NAMES = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["FUNNY"] = "标准模拟", ["NORMAL"] = "险境模拟", ["HARD"] = "绝境模拟", ["ABYSS"] = "终极模拟",
        };

        static readonly Dictionary<string, string> DIFFICULTY_COLORS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["FUNNY"] = "#f6a329", ["NORMAL"] = "#e85a1a", ["HARD"] = "#e73118", ["ABYSS"] = "#ff0024",
        };

        /// <summary>
        /// 难度标签：按难度表。名字 / 颜色 / 官方图标键
        /// （`modeIcon/mode_&lt;difficulty 小写&gt;_icon`，未知难度没有）。
        /// </summary>
        public static Dictionary<string, object> DifficultyInfo(object difficulty, object mode)
        {
            string raw = difficulty == null ? "" : DataUtils.JsString(difficulty);
            string label = DIFFICULTY_NAMES.TryGetValue(raw, out var name) ? name : null;
            string display = label ?? (raw.Length > 0 ? raw : "—");
            string color = DIFFICULTY_COLORS.TryGetValue(raw, out var c) ? c : "var(--text-lo)";
            object iconKey = DIFFICULTY_NAMES.ContainsKey(raw) ? "modeIcon/mode_" + raw.ToLowerInvariant() + "_icon" : null;
            return KitShared.M("name", display, "color", color, "iconKey", iconKey, "hasName", label != null);
        }

        /// <summary>进度条：`max` 非正 / 非有限 → 100；`value` 夹到 [0, m]；返回百分比与取整后的两端。</summary>
        public static Dictionary<string, object> ProgressInfo(object value, object max)
        {
            double m = max is double md && !double.IsNaN(md) && !double.IsInfinity(md) && md > 0 ? md : 100;
            double v = value is double vd && !double.IsNaN(vd) && !double.IsInfinity(vd) ? Math.Max(0, Math.Min(m, vd)) : 0;
            return KitShared.M("m", m, "v", v, "pct", v / m * 100,
                "roundV", Math.Floor(v + 0.5), "roundM", Math.Floor(m + 0.5));
        }

        /// <summary>
        /// 倒计时读数：静态 `seconds` 优先，否则用期限算；`--` 表示无计时；≤ warnAt 变警告色；
        /// 五格量表按剩余比例点亮。
        /// </summary>
        public static Dictionary<string, object> CountdownInfo(bool hasSeconds, object seconds, object deadline,
            double now, object total, double warnAt = 10, int bars = 5)
        {
            bool live = !hasSeconds && HasDeadline(deadline);
            double? remain = null;
            if (hasSeconds)
            {
                double sd = JsNumber(seconds);
                if (!double.IsNaN(sd) && !double.IsInfinity(sd)) remain = Math.Max(0, Math.Floor(sd));
            }
            else if (live) remain = SecondsLeft(deadline, now);
            bool warn = remain != null && remain <= warnAt;
            object text = remain == null ? "--"
                : ((int)Math.Min(999, (double)remain)).ToString(CultureInfo.InvariantCulture).PadLeft(2, '0');
            double lit;
            if (remain == null) lit = 0;
            else if (total is double td && !double.IsNaN(td) && !double.IsInfinity(td) && td > 0)
                lit = Math.Max(0, Math.Min(bars, Math.Ceiling((double)remain / td * bars)));
            else lit = bars;
            return KitShared.M("live", live, "remain", remain, "warn", warn, "text", text, "lit", lit);
        }
    }
}
