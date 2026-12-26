// Stronghold.Sim / TestDock.cs
//
// 逐行移植自 public/js/ui/testDock.js：宿主测试面板的几何（DESIGN §36.8），纯逻辑、无 DOM。
// 默认位置（rem 单位 × 布局根）、HUD 障碍盒、矩形重叠、视口钳制，以及位置的读取 / 写入（存储口注入）。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    /// <summary>`DOCK_REM`：与 css/screens/game.css 的 `--dock-*` 对齐的无单位 rem 值。</summary>
    public sealed class DockMetrics
    {
        public double width, margin, teamLeft, teamRight, teamTop, teamAvatar, teamGap, teamRows;
        public double bondLeft, bondTop, bondBottom, bondSlot, bondGap;
        public double topBar, handClear, handLeft, readyRight, readyWidth, readyHeight;
        public double shopTop, fundsWidth, shopRight;

        public DockMetrics Clone() => (DockMetrics)MemberwiseClone();
    }

    public static class TestDock
    {
        public const string DOCK_POS_KEY = "sp.testConsolePos";

        public static readonly DockMetrics DOCK_REM = new DockMetrics
        {
            width = 3.6, margin = 0.08,
            teamLeft = 0.22, teamRight = 2.8, teamTop = 2.36, teamAvatar = 0.8, teamGap = 0.14, teamRows = 4,
            bondLeft = 1.56, bondTop = 1, bondBottom = 1.98, bondSlot = 0.74, bondGap = 0.1,
            topBar = 1.02, handClear = 4.76, handLeft = 2.85,
            readyRight = 0.3, readyWidth = 2.6, readyHeight = 1.56,
            shopTop = 2.64, fundsWidth = 1.18, shopRight = 0.26,
        };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的 Number(v)（缺失按 undefined → NaN）。</summary>
        public static double JsNumber(object v)
        {
            if (v == null) return double.NaN;
            if (v is bool b) return b ? 1 : 0;
            if (v is double d) return d;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            if (v is List<object> l)
            {
                if (l.Count == 0) return 0;
                if (l.Count == 1) return JsNumber(l[0]);
                return double.NaN;
            }
            return double.NaN;
        }

        /// <summary>JS 的 `Number(v) || 0`。</summary>
        static double NumOrZero(object v)
        {
            double n = JsNumber(v);
            return double.IsNaN(n) ? 0 : n;
        }

        /// <summary>成员取值：缺键等同 undefined → NaN，键存在但为 null 按 JS 的 Number(null) → 0。</summary>
        static double MemberNum(Dictionary<string, object> d, string k)
        {
            if (d == null || !d.TryGetValue(k, out var v)) return double.NaN;
            return v == null ? 0 : JsNumber(v);
        }

        /// <summary>JS 的 parseFloat（前缀数字，'0.5rem' → 0.5）。</summary>
        static double ParseFloat(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return double.NaN;
            int i = 0;
            while (i < raw.Length && char.IsWhiteSpace(raw[i])) i++;
            int start = i;
            if (i < raw.Length && (raw[i] == '+' || raw[i] == '-')) i++;
            bool digits = false;
            while (i < raw.Length && char.IsDigit(raw[i])) { i++; digits = true; }
            if (i < raw.Length && raw[i] == '.')
            {
                i++;
                while (i < raw.Length && char.IsDigit(raw[i])) { i++; digits = true; }
            }
            if (!digits) return double.NaN;
            int end = i;
            if (i < raw.Length && (raw[i] == 'e' || raw[i] == 'E'))
            {
                int j = i + 1;
                if (j < raw.Length && (raw[j] == '+' || raw[j] == '-')) j++;
                int expStart = j;
                while (j < raw.Length && char.IsDigit(raw[j])) j++;
                if (j > expStart) end = j;
            }
            return double.TryParse(raw.Substring(start, end - start), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
        }

        /// <summary>布局根（CSS px）：`clamp(40, min(w/19.2, h/10.8), 240)`。</summary>
        public static double RemOf(object width, object height)
        {
            double w = JsNumber(width);
            double h = JsNumber(height);
            if (!(w > 0) || !(h > 0)) return 40;
            return Math.Min(240, Math.Max(40, Math.Min(w / 19.2, h / 10.8)));
        }

        /// <summary>从 HUD 的 `--dock-*` 读值；缺失 / 抛错 / 非数保留 fallback。</summary>
        public static DockMetrics DockMetricsFromStyle(Func<string, string> getPropertyValue, DockMetrics fallback = null)
        {
            var fb = fallback ?? DOCK_REM;
            double Num(string name, double dflt)
            {
                string raw = "";
                try { raw = getPropertyValue?.Invoke(name) ?? ""; } catch { raw = ""; }
                double n = ParseFloat(raw);
                return double.IsNaN(n) || double.IsInfinity(n) ? dflt : n;
            }
            return new DockMetrics
            {
                width = Num("--dock-w", fb.width),
                margin = Num("--dock-margin", fb.margin),
                teamLeft = Num("--dock-team-left", fb.teamLeft),
                teamRight = Num("--dock-team-right", fb.teamRight),
                teamTop = Num("--dock-team-top", fb.teamTop),
                teamAvatar = Num("--dock-team-avatar", fb.teamAvatar),
                teamGap = Num("--dock-team-gap", fb.teamGap),
                teamRows = Num("--dock-team-rows", fb.teamRows),
                bondLeft = Num("--dock-bond-left", fb.bondLeft),
                bondTop = Num("--dock-bond-top", fb.bondTop),
                bondBottom = Num("--dock-bond-bottom", fb.bondBottom),
                bondSlot = Num("--dock-bond-slot", fb.bondSlot),
                bondGap = Num("--dock-bond-gap", fb.bondGap),
                topBar = Num("--dock-top", fb.topBar),
                handClear = Num("--dock-hand-clear", fb.handClear),
                handLeft = Num("--dock-hand-left", fb.handLeft),
                readyRight = Num("--dock-ready-right", fb.readyRight),
                readyWidth = Num("--dock-ready-w", fb.readyWidth),
                readyHeight = Num("--dock-ready-h", fb.readyHeight),
                shopTop = Num("--dock-shop-top", fb.shopTop),
                fundsWidth = Num("--dock-funds-w", fb.fundsWidth),
                shopRight = Num("--dock-shop-right", fb.shopRight),
            };
        }

        /// <summary>面板的默认落点；宽度 ≤ 720 时是手机顶部抽屉（`{ sheet: true }`）。</summary>
        public static Dictionary<string, object> DockHome(Dictionary<string, object> size, DockMetrics metrics = null)
        {
            var m = metrics ?? DOCK_REM;
            double w = NumOrZero(Get(size, "width"));
            double h = NumOrZero(Get(size, "height"));
            if (!(w > 0) || !(h > 0) || w <= 720)
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["sheet"] = true };
            double rem = RemOf(w, h);
            double Px(double r) => r * rem;
            double width = Math.Min(Px(m.width), w * 0.28);
            double x = Px(m.teamRight + m.margin);
            double y = Px(Math.Max(m.bondBottom, m.topBar) + m.margin);
            double bottom = h - Px(m.handClear + m.margin);
            double height = Math.Max(0, bottom - y);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sheet"] = false, ["x"] = x, ["y"] = y, ["width"] = width, ["height"] = height, ["rem"] = rem,
            };
        }

        /// <summary>展开的面板必须避开的 HUD 盒子（CSS px，同一套 rem 度量）。</summary>
        public static Dictionary<string, object> DockObstacles(Dictionary<string, object> size, DockMetrics metrics = null)
        {
            var m = metrics ?? DOCK_REM;
            double w = NumOrZero(Get(size, "width"));
            double h = NumOrZero(Get(size, "height"));
            double rem = RemOf(w, h);
            double Px(double r) => r * rem;
            double teamH = m.teamRows * m.teamAvatar + Math.Max(0, m.teamRows - 1) * m.teamGap;
            double handTop = h - Px(m.handClear);
            Dictionary<string, object> Rect(double x, double y, double rw, double rh)
                => new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["x"] = x, ["y"] = y, ["w"] = rw, ["h"] = rh,
                };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["topBar"] = Rect(0, 0, w, Px(m.topBar)),
                ["team"] = Rect(Px(m.teamLeft), Px(m.teamTop), Px(m.teamRight - m.teamLeft), Px(teamH)),
                ["bonds"] = Rect(Px(m.bondLeft), Px(m.bondTop), Px(m.bondSlot * 2 + m.bondGap),
                    Px(m.bondBottom - m.bondTop)),
                ["hand"] = Rect(Px(m.handLeft), handTop, Math.Max(0, w - Px(m.handLeft)), h - handTop),
                ["ready"] = Rect(w - Px(m.readyRight + m.readyWidth), Px(0.2), Px(m.readyWidth),
                    Px(m.readyHeight - 0.2)),
                ["shop"] = Rect(0, h - Px(m.shopTop), w, Px(m.shopTop)),
                ["funds"] = Rect(w - Px(m.shopRight + m.fundsWidth), h - Px(m.shopTop), Px(m.fundsWidth),
                    Px(m.shopTop)),
            };
        }

        /// <summary>两个矩形的重叠面积（px²）；只碰边算 0。</summary>
        public static double RectAreaOverlap(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            if (a == null || b == null) return 0;
            double ax = MemberNum(a, "x"), ay = MemberNum(a, "y");
            double aw = MemberNum(a, "w"), ah = MemberNum(a, "h");
            double bx = MemberNum(b, "x"), by = MemberNum(b, "y");
            double bw = MemberNum(b, "w"), bh = MemberNum(b, "h");
            double x = Math.Min(ax + aw, bx + bw) - Math.Max(ax, bx);
            double y = Math.Min(ay + ah, by + bh) - Math.Max(ay, by);
            if (!(x > 0) || !(y > 0)) return 0;
            return x * y;
        }

        /// <summary>把面板钳在视口内；比视口还大的面板钉在原点。</summary>
        public static Dictionary<string, object> ClampDock(Dictionary<string, object> pos,
            Dictionary<string, object> viewport, Dictionary<string, object> panel)
        {
            double w = NumOrZero(Get(viewport, "width"));
            double h = NumOrZero(Get(viewport, "height"));
            double pw = Math.Min(Math.Max(0, NumOrZero(Get(panel, "width"))), w);
            double ph = Math.Min(Math.Max(0, NumOrZero(Get(panel, "height"))), h);
            double x = MemberNum(pos, "x");
            double y = MemberNum(pos, "y");
            double fx = double.IsNaN(x) || double.IsInfinity(x) ? 0 : x;
            double fy = double.IsNaN(y) || double.IsInfinity(y) ? 0 : y;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["x"] = Math.Min(Math.Max(0, fx), Math.Max(0, w - pw)),
                ["y"] = Math.Min(Math.Max(0, fy), Math.Max(0, h - ph)),
            };
        }

        /// <summary>从存储读 `{x,y}`；没有 / 坏 JSON / 抛错 → null。</summary>
        public static Dictionary<string, object> ReadDockPos(Func<string, string> getItem)
        {
            try
            {
                string raw = getItem?.Invoke(DOCK_POS_KEY);
                if (raw == null || raw.Length == 0) return null;
                var p = Json.Parse(raw) as Dictionary<string, object>;
                double x = MemberNum(p, "x");
                double y = MemberNum(p, "y");
                if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return null;
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["x"] = x, ["y"] = y };
            }
            catch { return null; }
        }

        /// <summary>记住 `{x,y}`；存储抛错 / 点非有限 / 没有 setItem → false。</summary>
        public static bool WriteDockPos(Dictionary<string, object> pos, Action<string, string> setItem)
        {
            try
            {
                if (setItem == null) return false;
                double x = MemberNum(pos, "x");
                double y = MemberNum(pos, "y");
                if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return false;
                setItem(DOCK_POS_KEY, "{\"x\":" + GameLogicShared.JsNum(x) + ",\"y\":" + GameLogicShared.JsNum(y) + "}");
                return true;
            }
            catch { return false; }
        }
    }
}
