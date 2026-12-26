// Stronghold.Sim / Render/VfxLanes.cs
//
// 逐行移植自 public/js/render/vfx/lanes.js：塔露拉 S3「日冕重烈」的簇火 lane（一次 volley 的每个 shot 从哪到哪）。
// 纯函数：由 kits 的每个 volley 发一次的 'heatwave' 事件（{ x, y, dir, n }，在施法者格）+ 战场 rect 算出路径，
// 官方飞行与程序化 drag 画同一条。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class VfxLanes
    {
        public const double LANE_BACK = 11;
        public const double LANE_EXIT = 5;
        public const double LANE_SPEED = 2.3;
        const double MAX_LANES = 21;

        public readonly struct Lane
        {
            public readonly double x0, y0, x1, y1, len, lane;
            public Lane(double x0, double y0, double x1, double y1, double len, double lane)
            {
                this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; this.len = len; this.lane = lane;
            }
        }

        static double Finite(object v, double d)
        {
            if (v is double x) return double.IsNaN(x) || double.IsInfinity(x) ? d : x;
            if (v is int i) return i;
            if (v is string s && double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p)) return p;
            return d;
        }

        static double Round(double v) => Math.Floor(v + 0.5);

        /// <summary>一次 volley 的 lane 列表；没有有限施法点 ⇒ []。</summary>
        public static List<Lane> HeatwaveLanes(double x, double y, string dir, object nRaw, Rect rect)
        {
            var outp = new List<Lane>();
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return outp;
            int r0 = 0, r1 = 18, c0 = 0, c1 = 20;
            if (rect != null)
            {
                r0 = rect.r0; r1 = rect.r1; c0 = rect.c0; c1 = rect.c1;
            }
            int rr0 = Math.Min(r0, r1), rr1 = Math.Max(r0, r1), cc0 = Math.Min(c0, c1), cc1 = Math.Max(c0, c1);
            string d = (dir ?? "").ToUpperInvariant();
            int fr, fc;
            switch (d)
            {
                case "UP": fr = 1; fc = 0; break;
                case "DOWN": fr = -1; fc = 0; break;
                case "LEFT": fr = 0; fc = -1; break;
                default: fr = 0; fc = 1; break;
            }
            double back = Math.Max(0, Finite(null, LANE_BACK)), exit = Finite(null, LANE_EXIT);
            bool across = fr == 0;
            double row = Round(y), col = Round(x);
            double lo = across ? rr0 : cc0, hi = across ? rr1 : cc1, mine = across ? row : col;
            double n = Math.Max(1, Math.Min(MAX_LANES, Round(Finite(nRaw, 1))));
            double a = mine - Math.Floor((n - 1) / 2), b = a + n - 1;
            if (hi - lo < b - a) { a = lo; b = hi; }
            else if (a < lo) { b += lo - a; a = lo; }
            else if (b > hi) { a -= b - hi; b = hi; }
            double sign = across ? fc : fr, at = across ? col : row;
            double backEdge = sign > 0 ? (across ? cc0 : rr0) : (across ? cc1 : rr1);
            double farEdge = sign > 0 ? (across ? cc1 : rr1) : (across ? cc0 : rr0);
            double from = sign > 0 ? Math.Max(backEdge, at - back) : Math.Min(backEdge, at + back);
            double to = farEdge + sign * exit;
            double len = Math.Abs(to - from);
            for (double lane = a; lane <= b; lane++)
            {
                outp.Add(across
                    ? new Lane(from, lane, to, lane, len, lane)
                    : new Lane(lane, from, lane, to, len, lane));
            }
            return outp;
        }
    }
}
