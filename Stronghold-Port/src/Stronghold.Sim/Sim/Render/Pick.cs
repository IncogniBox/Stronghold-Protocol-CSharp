// Stronghold.Sim / Render/Pick.cs
//
// 逐行移植自原工程 public/js/render/pick.js：指针选中哪个单位（纯逻辑，无 PIXI / Unity 依赖）。
// 规则：站在格上的单位按格选中；行进的敌人按 ENEMY_REACH 内的地面距离或屏幕上的身体线选中；
// 巨型单位（hitArea）按身体框 / 地面矩形选中（算 AREA_PICK）；同距时我方优先，再按绘制顺序靠前者。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>地面上的命中矩形（格：x = 列，y = 行）。</summary>
    public sealed class PickArea
    {
        public double x0, x1, y0, y1;
    }

    /// <summary>敌人画在屏幕上的身体（px：x、头顶 top、脚 feet、该处每格像素 s；巨型单位半宽 hw 格）。</summary>
    public sealed class PickBody
    {
        public double x, top, feet, s;
        public double? hw;
    }

    public sealed class PickGround
    {
        public int row, col;
        public double? x, y;
    }

    public sealed class PickUnit
    {
        public object id;
        /// <summary>站立的格（null = 行进的敌人，按身体/地面距离选）。</summary>
        public (int row, int col)? tile;
        public double? x, y;
        /// <summary>绘制顺序（越大越靠前）。</summary>
        public double? depth;
        public bool fly;
        public PickBody body;
        public PickArea area;
    }

    public static class Pick
    {
        /// <summary>行进的敌人被选中的最大距离（格）。</summary>
        public const double ENEMY_REACH = 0.6;
        /// <summary>按巨型身体框 / 地面矩形命中时的等效距离。</summary>
        public const double AREA_PICK = 1;
        const double EPS = 1e-9;

        /// <summary>hitArea {w,h,dx,dy} 在世界上的矩形；参数不合法返回 null。</summary>
        public static PickArea HitRectAt(double x, double y, Dictionary<string, object> a)
        {
            if (a == null) return null;
            double w = Num(a, "w"), h = Num(a, "h");
            if (!(w > 0) || !(h > 0) || double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return null;
            double cx = x + Num(a, "dx"), cy = y + Num(a, "dy");
            return new PickArea { x0 = cx - w / 2, x1 = cx + w / 2, y0 = cy - h / 2, y1 = cy + h / 2 };
        }

        /// <summary>单位覆盖的棋盘格（巨型：矩形相交的每格；点单位：所在格），截断在地图窗口内。</summary>
        public static List<(int row, int col)> HitTiles(double x, double y, Dictionary<string, object> a,
            int rows = 19, int cols = 21)
        {
            var outp = new List<(int, int)>();
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return outp;
            var R = HitRectAt(x, y, a);
            if (R == null)
            {
                int r = (int)Projection.JsRound(y), c = (int)Projection.JsRound(x);
                if (r >= 0 && r < rows && c >= 0 && c < cols) outp.Add((r, c));
                return outp;
            }
            int r0 = Math.Max(0, (int)Math.Floor(R.y0 + 0.5 + EPS));
            int r1 = Math.Min(rows - 1, (int)Math.Ceiling(R.y1 - 0.5 - EPS));
            int c0 = Math.Max(0, (int)Math.Floor(R.x0 + 0.5 + EPS));
            int c1 = Math.Min(cols - 1, (int)Math.Ceiling(R.x1 - 0.5 - EPS));
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++) outp.Add((r, c));
            return outp;
        }

        static bool InArea(PickArea A, PickGround g)
            => A != null && g != null && g.x.HasValue && g.y.HasValue
               && g.x.Value >= A.x0 && g.x.Value <= A.x1 && g.y.Value >= A.y0 && g.y.Value <= A.y1;

        static bool InBox(PickBody b, double px, double py)
            => b != null && b.hw.HasValue && b.hw.Value > 0 && b.s > 0
               && Math.Abs(px - b.x) <= b.hw.Value * b.s
               && py >= Math.Min(b.top, b.feet) && py <= Math.Max(b.top, b.feet);

        static bool OnTile(PickUnit u, PickGround g)
            => u.tile.HasValue && g != null && u.tile.Value.row == g.row && u.tile.Value.col == g.col;

        static double DepthOf(PickUnit u) => u != null && u.depth.HasValue && !double.IsNaN(u.depth.Value) ? u.depth.Value : 0;

        static double GroundDist(PickUnit u, PickGround g)
        {
            if (g == null || !g.x.HasValue || !g.y.HasValue) return 0;
            if (!u.x.HasValue || !u.y.HasValue
                || double.IsNaN(u.x.Value) || double.IsNaN(u.y.Value)) return 0;
            return DetMath.Hypot(u.x.Value - g.x.Value, u.y.Value - g.y.Value);
        }

        static double BodyDist(PickBody b, double px, double py)
        {
            if (b == null || !(b.s > 0)) return double.PositiveInfinity;
            if (double.IsNaN(b.x) || double.IsNaN(b.top) || double.IsNaN(b.feet) || double.IsNaN(px) || double.IsNaN(py))
                return double.PositiveInfinity;
            double lo = Math.Min(b.top, b.feet), hi = Math.Max(b.top, b.feet);
            double y = Math.Max(lo, Math.Min(hi, py));
            return DetMath.Hypot(px - b.x, py - y) / b.s;
        }

        /// <summary>指针所在格上的单位（多个 → 离指针点最近，同距 → 更靠前者）。</summary>
        public static PickUnit PickOnTile(List<PickUnit> units, PickGround ground)
        {
            if (units == null || ground == null) return null;
            PickUnit best = null;
            double bd = double.PositiveInfinity;
            foreach (var u in units)
            {
                if (u == null || !OnTile(u, ground)) continue;
                double d = GroundDist(u, ground);
                if (d < bd - EPS || (Math.Abs(d - bd) <= EPS && DepthOf(u) > DepthOf(best)))
                {
                    best = u; bd = d;
                }
            }
            return best;
        }

        /// <summary>战斗中的拾取：格上的我方 + ENEMY_REACH 内的敌人，近者胜。</summary>
        public static PickUnit PickBattle(List<PickUnit> units, PickGround ground, double px, double py)
        {
            if (units == null) return null;
            bool onGround = ground != null && ground.x.HasValue && ground.y.HasValue;
            PickUnit best = null;
            double bd = double.PositiveInfinity;

            bool Better(PickUnit u, double d)
            {
                if (d < bd - EPS) return true;
                if (Math.Abs(d - bd) > EPS) return false;
                bool ut = u.tile.HasValue, bt = best != null && best.tile.HasValue;
                if (ut != bt) return ut;                       // 同距时选站在格上的我方
                return DepthOf(u) > DepthOf(best);
            }

            foreach (var u in units)
            {
                if (u == null) continue;
                double d = double.PositiveInfinity;
                if (u.tile.HasValue)
                {
                    if (OnTile(u, ground)) d = GroundDist(u, ground);
                }
                else
                {
                    d = BodyDist(u.body, px, py);
                    if (!u.fly && onGround && u.x.HasValue && u.y.HasValue)
                        d = Math.Min(d, DetMath.Hypot(u.x.Value - ground.x.Value, u.y.Value - ground.y.Value));
                    if (!(d <= ENEMY_REACH))
                    {
                        if (u.fly || !(InBox(u.body, px, py) || (onGround && InArea(u.area, ground)))) continue;
                        d = AREA_PICK;
                    }
                }
                if (d < double.PositiveInfinity && Better(u, d))
                {
                    best = u; bd = d;
                }
            }
            return best;
        }

        static double Num(Dictionary<string, object> o, string k)
            => o.TryGetValue(k, out var v) && v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 0;
    }
}
