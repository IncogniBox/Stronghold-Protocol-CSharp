// Stronghold.Sim / UiUnderframe.cs
//
// 逐行移植自原工程 public/js/ui/underframe.js 的纯几何部分：
//   · `underframeRect` —— 选中菱形（含 撤退/出售/销毁 按钮）覆盖的屏幕矩形，详情卡据此避让；
//   · `tempRowFrame`  —— 临时整备区一行的屏幕框（由两端格子的 tileScreen 四边形算），以及标签放左还是右；
//   · `tempRowRule`   —— 该行在休整期结束时的处置说明（原文，多语言注册表不在 C# 侧）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class UiUnderframe
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsFinite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static double Num(object v) => v is double d ? d : double.NaN;

        /// <summary>
        /// 选中菱形的屏幕矩形（客户端 px）：`g` = `{x,y,s}`（tileScreen），`rem` = 根字号。
        /// 返回 `{left,right,top,bottom}`；`g` 不合法返回 null。
        /// </summary>
        public static Dictionary<string, object> UnderframeRect(Dictionary<string, object> g, double rem = 100)
        {
            if (g == null) return null;
            double x = Num(Get(g, "x")), y = Num(Get(g, "y"));
            if (!IsFinite(x) || !IsFinite(y)) return null;
            double s = Num(Get(g, "s"));
            if (!(s > 0)) s = 64;
            double half = s * 1.05;
            double P = rem * 0.56;             // 按钮底板
            double H = P + rem * 0.26;         // 底板 + 标签
            double q = half / 2;               // 菱形框的 25% / 75% 位置（从中心算）
            double btnTop = y - q - 0.9 * H;
            double left = Math.Min(x - half, x - q - 0.8 * P);
            double right = Math.Max(x + half, x + q - 0.2 * P + P + rem * 0.14);
            return KitShared.M(
                "left", left, "right", right,
                "top", Math.Min(y - half, btnTop - rem * 0.08), "bottom", y + half);
        }

        static bool OkPoly(Dictionary<string, object> t)
        {
            if (t == null || !(Get(t, "poly") is List<object> poly) || poly.Count < 4) return false;
            foreach (var p in poly)
            {
                if (!(p is List<object> pt) || pt.Count < 2) return false;
                if (!IsFinite(pt[0]) || !IsFinite(pt[1])) return false;
            }
            return true;
        }

        static List<object> Pt(object p)
        {
            var pt = (List<object>)p;
            return KitShared.L(pt[0], pt[1]);
        }

        /// <summary>
        /// 临时整备区一行的屏幕框：两端格子 `a` / `b`（各带 4 点 `poly`，[后左,后右,前右,前左]）。
        /// 返回 `{quad,left,right,top,bottom,y,side}`；任何一端不合法返回 null。
        /// </summary>
        public static Dictionary<string, object> TempRowFrame(Dictionary<string, object> a, Dictionary<string, object> b,
            double labelW = 0, double gap = 8, double vw = double.PositiveInfinity)
        {
            if (!OkPoly(a) || !OkPoly(b)) return null;
            var pa = (List<object>)Get(a, "poly");
            var pb = (List<object>)Get(b, "poly");
            var backs = new List<object> { pa[0], pa[1], pb[0], pb[1] };
            var fronts = new List<object> { pa[2], pa[3], pb[2], pb[3] };
            List<object> MinX(List<object> pts)
            {
                List<object> m = (List<object>)pts[0];
                for (int i = 1; i < pts.Count; i++)
                {
                    var p = (List<object>)pts[i];
                    if (Num(p[0]) < Num(m[0])) m = p;
                }
                return m;
            }
            List<object> MaxX(List<object> pts)
            {
                List<object> m = (List<object>)pts[0];
                for (int i = 1; i < pts.Count; i++)
                {
                    var p = (List<object>)pts[i];
                    if (Num(p[0]) > Num(m[0])) m = p;
                }
                return m;
            }
            var quad = new List<object> { Pt(MinX(backs)), Pt(MaxX(backs)), Pt(MaxX(fronts)), Pt(MinX(fronts)) };
            double left = double.PositiveInfinity, right = double.NegativeInfinity;
            double top = double.PositiveInfinity, bottom = double.NegativeInfinity;
            foreach (var p in quad)
            {
                double px = Num(((List<object>)p)[0]), py = Num(((List<object>)p)[1]);
                if (px < left) left = px;
                if (px > right) right = px;
                if (py < top) top = py;
                if (py > bottom) bottom = py;
            }
            var side = left - gap - labelW >= 0 || right + gap + labelW > vw ? "left" : "right";
            return KitShared.M("quad", quad, "left", left, "right", right, "top", top, "bottom", bottom,
                "y", (top + bottom) / 2, "side", side);
        }

        /// <summary>临时整备区一行在休整期结束时的处置说明（`ready` = 本阶段已准备就绪）。</summary>
        public static string TempRowRule(bool ready) => ready
            ? "已准备就绪后进入的单位保留到下个休整期，届时仍在此处的将被销毁（取消准备则在本休整期结束时销毁）"
            : "放入整备区或战场、配发或使用后才能准备；休整期结束时仍在此处的将被销毁";

        /// <summary>
        /// 出售 / 销毁的八角底板：有官方贴图时把它当遮罩、用色相画（`has-mask`），没有时用内置字形（`is-glyph`）。
        /// `localAsset` 对应 data.js 的 `localAsset('ui/battle', sprite)`（清单没到位时返回 null）。
        /// </summary>
        public static Dictionary<string, object> PlateIcon(string sprite, string glyph, string tone,
            Func<string, string, string> localAsset)
        {
            string url = localAsset != null ? localAsset("ui/battle", sprite) : null;
            bool has = !string.IsNullOrEmpty(url);
            return KitShared.M(
                "url", url,
                "tone", tone,
                "className", "uframe__plate uframe__plate--" + (tone ?? "null") + (has ? " has-mask" : " is-glyph"),
                "mask", has ? "--uf-mask:url(\"" + url + "\")" : "",
                "dataSprite", has ? sprite : null,
                "glyph", has ? null : glyph);
        }

        static bool SameValue(object a, object b)
        {
            if (a == null || b == null) return false;
            if (a is double da) return b is double db && da == db;
            if (a is string sa) return b is string sb && string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is bool ba) return b is bool bb && ba == bb;
            return ReferenceEquals(a, b);
        }

        /// <summary>
        /// 临时整备区提示的标题：`count > 0` 才有提示；`items > 0 && items === count` 时数的是道具，否则是单位。
        /// 返回 `{kind, text}`（`n` 在参考实现里是一个数字 span，这里按同样的数字文本填）。
        /// </summary>
        public static Dictionary<string, object> TempNoticeTitle(object count, object items)
        {
            double c = TestDock.JsNumber(count);
            if (!(c > 0)) return null;
            bool units = !(TestDock.JsNumber(items) > 0 && SameValue(items, count));
            string key = units ? "临时整备区 {n} 个单位待处理" : "临时整备区 {n} 件道具待处理";
            return KitShared.M("kind", units ? "units" : "items",
                "text", I18n.T(key, KitShared.M("n", count is double d ? d : c)));
        }
    }
}
