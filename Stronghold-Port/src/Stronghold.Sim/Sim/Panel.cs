// Stronghold.Sim / Panel.cs
//
// 逐行移植自 public/js/ui/gameLogic/panel.js：详情卡左右槽位、卡片不遮住操作栏的选边、盟约弹窗落点。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Panel
    {
        public const double PANEL_RIGHT_GAP = 0.9;
        public const double PANEL_RIGHT_BOTTOM = 1.02;
        public const double PANEL_RIGHT_BOTTOM_SHOP = 3.78;
        public const double PANEL_RIGHT_BOTTOM_SHOP_REG = 4.44;
        public const double PANEL_RIGHT_BOTTOM_SHOP_REG_SHORT = 2.92;

        public const double BPOP_WIDTH = 5.4;
        public const double BPOP_TOP = 2.1;
        public const double BPOP_BOTTOM_GAP = 0.3;
        public const double BPOP_LEFT = 2.3;
        public const double BPOP_BESIDE = 7.32;
        public const double BPOP_BESIDE_R = 5.92;
        public const double BPOP_RIGHT = 0.9;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool IsFinite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>JS 的 Number()。</summary>
        static double Num(object v)
        {
            switch (v)
            {
                case null: return 0;
                case bool b: return b ? 1 : 0;
                case double d: return d;
                case string s:
                    return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) ? p
                        : (s.Trim().Length == 0 ? 0 : double.NaN);
                default: return double.NaN;
            }
        }

        static double NumOr(object v, double def)
        {
            double n = Num(v);
            return n == 0 || double.IsNaN(n) || double.IsInfinity(n) ? def : n;
        }

        static double FinOr(object v, double def) => v is double d && IsFinite(d) ? d : def;

        static bool Hit(Dictionary<string, object> a, Dictionary<string, object> b)
            => a != null && b != null
               && (double)a["left"] < (double)b["right"] && (double)a["right"] > (double)b["left"]
               && (double)a["top"] < (double)b["bottom"] && (double)a["bottom"] > (double)b["top"];

        static Dictionary<string, object> Rect(double l, double r, double t, double b)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["left"] = l, ["right"] = r, ["top"] = t, ["bottom"] = b,
            };

        /// <summary>详情卡放哪一侧才不遮住操作栏（默认 left）。</summary>
        public static string PanelSide(Dictionary<string, object> uf, Dictionary<string, object> slots)
        {
            if (!IsObj(uf) || !IsObj(slots)) return "left";
            if (!Hit(uf, Get(slots, "left") as Dictionary<string, object>)) return "left";
            return Hit(uf, Get(slots, "right") as Dictionary<string, object>) ? "left" : "right";
        }

        /// <summary>两个详情卡槽位的 client px 矩形。</summary>
        public static Dictionary<string, object> PanelSlots(Dictionary<string, object> vp, double rem, bool shopOpen = false,
            bool reg = false)
        {
            double W = NumOr(Get(vp, "width"), 1920);
            double H = NumOr(Get(vp, "height"), 1080);
            double X = FinOr(Get(vp, "left"), 0);
            double Y = FinOr(Get(vp, "top"), 0);
            double R = rem > 0 ? rem : 100;
            double top = R * 2.1;
            double leftH = Math.Min(R * 8.4, H - top - R * 1.02);
            double shopInset = !reg ? PANEL_RIGHT_BOTTOM_SHOP
                : H <= 430 ? PANEL_RIGHT_BOTTOM_SHOP_REG_SHORT : PANEL_RIGHT_BOTTOM_SHOP_REG;
            double rightBottom = H - R * (shopOpen ? shopInset : PANEL_RIGHT_BOTTOM);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["left"] = Rect(X + R * 2.3, X + R * (2.3 + 4.9), Y + top, Y + top + leftH),
                ["right"] = Rect(X + W - R * (PANEL_RIGHT_GAP + 4.9), X + W - R * PANEL_RIGHT_GAP,
                    Y + top, Y + Math.Max(top + R, rightBottom)),
            };
        }

        /// <summary>盟约弹窗开在哪（center / left / beside / besideR / right）。</summary>
        public static string BondPopupPlace(Dictionary<string, object> uf, Dictionary<string, object> vp, double rem,
            string card = null)
        {
            double W = NumOr(Get(vp, "width"), 1920);
            double H = NumOr(Get(vp, "height"), 1080);
            double X = FinOr(Get(vp, "left"), 0);
            double Y = FinOr(Get(vp, "top"), 0);
            double R = rem > 0 ? rem : 100;
            double top = Y + R * BPOP_TOP;
            double bottom = Y + Math.Max(R * BPOP_TOP + R, H - R * BPOP_BOTTOM_GAP);
            Dictionary<string, object> RectOf(string p)
            {
                double left = X + (p == "left" ? R * BPOP_LEFT
                    : p == "beside" ? R * BPOP_BESIDE
                    : p == "besideR" ? W - R * (BPOP_BESIDE_R + BPOP_WIDTH)
                    : W - R * (BPOP_RIGHT + BPOP_WIDTH));
                return Rect(left, left + R * BPOP_WIDTH, top, bottom);
            }
            var order = card == "left" ? new[] { "beside", "right", "left" }
                : card == "right" ? new[] { "besideR", "left", "right" }
                : new[] { "left", "right" };
            if (!IsObj(uf)) return order[0];
            foreach (var p in order) if (!Hit(uf, RectOf(p))) return p;
            return order[0];
        }
    }
}
