// Stronghold.Sim / Body.cs
//
// 逐行移植自原工程 server/sim/body.js（受击判定：点单位 + 碰撞圆 / 巨型单位矩形 / 格判定 / 半径判定）。
// 纯函数：(x, y, hitArea) → 结果，不依赖战斗状态。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>巨型单位的受击矩形（格）。</summary>
    public readonly struct HitArea
    {
        public readonly double w, h, dx, dy;
        public HitArea(double w, double h, double dx, double dy) { this.w = w; this.h = h; this.dx = dx; this.dy = dy; }
    }

    /// <summary>body.js 读取的最小单位视图（Battle 的 Unit 之后实现它）。</summary>
    public interface IBodyUnit
    {
        double x { get; }
        double y { get; }
        HitArea? hitArea { get; }
        string side { get; }
    }

    public static class Body
    {
        /// <summary>校验数据记录里的 hitArea（{w,h,dx,dy}）；非法或缺失返回 null（点单位）。</summary>
        public static HitArea? NormHitArea(object a)
        {
            if (a == null) return null;
            double w, h, dx, dy;
            switch (a)
            {
                case HitArea ha: w = ha.w; h = ha.h; dx = ha.dx; dy = ha.dy; break;
                case IDictionary<string, object> d:
                {
                    w = BodyNum(d, "w"); h = BodyNum(d, "h");
                    dx = BodyNum(d, "dx"); dy = BodyNum(d, "dy");
                    break;
                }
                default: return null;
            }
            bool ok = w > 0 && h > 0
                && !double.IsNaN(w) && !double.IsInfinity(w)
                && !double.IsNaN(h) && !double.IsInfinity(h)
                && !double.IsNaN(dx) && !double.IsInfinity(dx)
                && !double.IsNaN(dy) && !double.IsInfinity(dy);
            return ok ? new HitArea(w, h, dx, dy) : (HitArea?)null;
        }

        static double BodyNum(IDictionary<string, object> d, string k)
        {
            // 对齐 JS 的 Number()：null/undefined → 0（调用处用 ?? 0）；空串 → 0；无法解析 → NaN
            if (!d.TryGetValue(k, out var v) || v == null) return 0;
            if (v is double dd) return dd;
            if (v is float ff) return ff;
            if (v is int ii) return ii;
            if (v is long ll) return ll;
            string s = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(s)) return 0;
            return double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double r) ? r : double.NaN;
        }

        /// <summary>巨型单位的世界矩形 {x0,x1,y0,y1}；点单位返回 null。</summary>
        public static (double x0, double x1, double y0, double y1)? HitRect(IBodyUnit u)
        {
            if (u == null || !u.hitArea.HasValue) return null;
            var a = u.hitArea.Value;
            double cx = u.x + a.dx, cy = u.y + a.dy;
            return (cx - a.w / 2, cx + a.w / 2, cy - a.h / 2, cy + a.h / 2);
        }

        /// <summary>位置所属格键（四舍六入五成双）；出界 −1。</summary>
        static int PosKey(IBodyUnit u)
        {
            int r = (int)DetMath.RoundHalfEven(u.y), c = (int)DetMath.RoundHalfEven(u.x);
            return r < 0 || r >= Constants.ROWS || c < 0 || c >= Constants.COLS ? -1 : r * Constants.COLS + c;
        }

        /// <summary>单位占据的格键：点单位 = 位置格（出界空列表）；巨型单位 = 矩形覆盖的每格。</summary>
        public static List<int> BodyKeys(IBodyUnit u)
        {
            var R = HitRect(u);
            var outp = new List<int>();
            if (R == null)
            {
                int k = PosKey(u);
                if (k >= 0) outp.Add(k);
                return outp;
            }
            // JS 里缺 dx/dy 的 hitArea 会让矩形变成 NaN；NaN 的 for 循环一次都不跑 ⇒ 空列表
            if (double.IsNaN(R.Value.x0) || double.IsNaN(R.Value.x1)
                || double.IsNaN(R.Value.y0) || double.IsNaN(R.Value.y1)) return outp;
            int r0 = Math.Max(0, (int)Math.Floor(R.Value.y0 + 0.5 + 1e-9));
            int r1 = Math.Min(Constants.ROWS - 1, (int)Math.Ceiling(R.Value.y1 - 0.5 - 1e-9));
            int c0 = Math.Max(0, (int)Math.Floor(R.Value.x0 + 0.5 + 1e-9));
            int c1 = Math.Min(Constants.COLS - 1, (int)Math.Ceiling(R.Value.x1 - 0.5 - 1e-9));
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    outp.Add(r * Constants.COLS + c);
            return outp;
        }

        /// <summary>单位是否占据格 (r, c)。</summary>
        public static bool BodyOnTile(IBodyUnit u, int r, int c)
        {
            var R = HitRect(u);
            if (R == null) return (int)DetMath.RoundHalfEven(u.y) == r && (int)DetMath.RoundHalfEven(u.x) == c;
            return c + 0.5 > R.Value.x0 + 1e-9 && c - 0.5 < R.Value.x1 - 1e-9
                && r + 0.5 > R.Value.y0 + 1e-9 && r - 0.5 < R.Value.y1 - 1e-9;
        }

        /// <summary>格判定：单位是否占据 keys 中任意一格。</summary>
        public static bool BodyInKeys(IBodyUnit u, ICollection<int> keys)
        {
            if (u == null || keys == null) return false;
            if (!u.hitArea.HasValue) { int k = PosKey(u); return k >= 0 && keys.Contains(k); }
            foreach (var k in BodyKeys(u)) if (keys.Contains(k)) return true;
            return false;
        }

        /// <summary>范围判定看到的格：巨型单位 = 矩形格；点敌人 = 碰撞圆覆盖的格；友军 = 位置格。</summary>
        public static List<int> ColliderKeys(IBodyUnit u)
        {
            if (u.hitArea.HasValue || u.side == "ally") return BodyKeys(u);
            double rho = Constants.ENEMY_COLLIDER_RADIUS, x = u.x, y = u.y;
            int r0 = Math.Max(0, (int)Math.Floor(y - rho + 0.5 + 1e-9));
            int r1 = Math.Min(Constants.ROWS - 1, (int)Math.Ceiling(y + rho - 0.5 - 1e-9));
            int c0 = Math.Max(0, (int)Math.Floor(x - rho + 0.5 + 1e-9));
            int c1 = Math.Min(Constants.COLS - 1, (int)Math.Ceiling(x + rho - 0.5 - 1e-9));
            var outp = new List<int>();
            for (int r = r0; r <= r1; r++)
            {
                double dy = y < r - 0.5 ? r - 0.5 - y : y > r + 0.5 ? y - r - 0.5 : 0;
                for (int c = c0; c <= c1; c++)
                {
                    double dx = x < c - 0.5 ? c - 0.5 - x : x > c + 0.5 ? x - c - 0.5 : 0;
                    if (dx > 0 && dy > 0 && dx * dx + dy * dy >= rho * rho) continue;
                    outp.Add(r * Constants.COLS + c);
                }
            }
            return outp;
        }

        /// <summary>范围判定：单位的碰撞体是否与 keys 中任意一格重叠。</summary>
        public static bool BodyInRange(IBodyUnit u, ICollection<int> keys)
        {
            if (u == null || keys == null) return false;
            if (u.hitArea.HasValue || u.side == "ally")
            {
                foreach (var k in BodyKeys(u)) if (keys.Contains(k)) return true;
                return false;
            }
            double rho = Constants.ENEMY_COLLIDER_RADIUS, x = u.x, y = u.y;
            int r0 = Math.Max(0, (int)Math.Floor(y - rho + 0.5 + 1e-9));
            int r1 = Math.Min(Constants.ROWS - 1, (int)Math.Ceiling(y + rho - 0.5 - 1e-9));
            int c0 = Math.Max(0, (int)Math.Floor(x - rho + 0.5 + 1e-9));
            int c1 = Math.Min(Constants.COLS - 1, (int)Math.Ceiling(x + rho - 0.5 - 1e-9));
            for (int r = r0; r <= r1; r++)
            {
                double dy = y < r - 0.5 ? r - 0.5 - y : y > r + 0.5 ? y - r - 0.5 : 0;
                for (int c = c0; c <= c1; c++)
                {
                    double dx = x < c - 0.5 ? c - 0.5 - x : x > c + 0.5 ? x - c - 0.5 : 0;
                    if (dx > 0 && dy > 0 && dx * dx + dy * dy >= rho * rho) continue;
                    if (keys.Contains(r * Constants.COLS + c)) return true;
                }
            }
            return false;
        }

        /// <summary>单格范围判定；出界返回 false。</summary>
        public static bool BodyInRangeTile(IBodyUnit u, int r, int c)
        {
            if (u == null || r < 0 || r >= Constants.ROWS || c < 0 || c >= Constants.COLS) return false;
            return ColliderKeys(u).Contains(r * Constants.COLS + c);
        }

        /// <summary>点 (x, y) 到单位本体的距离（矩形内部为 0）。</summary>
        public static double BodyDist(IBodyUnit u, double x, double y)
        {
            var R = HitRect(u);
            if (R == null) return DetMath.Hypot(u.x - x, u.y - y);
            double dx = x < R.Value.x0 ? R.Value.x0 - x : x > R.Value.x1 ? x - R.Value.x1 : 0;
            double dy = y < R.Value.y0 ? R.Value.y0 - y : y > R.Value.y1 ? y - R.Value.y1 : 0;
            return DetMath.Hypot(dx, dy);
        }

        /// <summary>单位本体是否在点 (x, y) 的 r 格内（与 Battle.enemiesInRadius 同口径：≤ r + 1e-9）。</summary>
        public static bool BodyInRadius(IBodyUnit u, double x, double y, double r)
            => BodyDist(u, x, y) <= r + 1e-9;

        /// <summary>「周围八格」式切比雪夫距离（0 = 占据该格）。</summary>
        public static double BodyTileReach(IBodyUnit u, int r, int c)
        {
            if (!u.hitArea.HasValue)
                return Math.Max(Math.Abs((int)DetMath.RoundHalfEven(u.y) - r), Math.Abs((int)DetMath.RoundHalfEven(u.x) - c));
            double best = double.PositiveInfinity;
            foreach (var k in BodyKeys(u))
            {
                int kr = k / Constants.COLS, kc = k % Constants.COLS;
                double d = Math.Max(Math.Abs(kr - r), Math.Abs(kc - c));
                if (d < best) best = d;
            }
            return best;
        }
    }
}
