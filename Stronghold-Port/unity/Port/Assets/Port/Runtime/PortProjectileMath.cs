// unity/Port/Assets/Port/Runtime/PortProjectileMath.cs
//
// 弹道飞行轨迹的纯数学（逐行移植 flight.js 的 paracurve / arcHeight / wobble 与 wiring.js 的 seedOf）：
// ParacurveMovement 的抛物线高度、AmiyaS2Movement 的横向摆动，以及把「飞行比例 k + 秒 t」换算成 Unity 世界点的 helper。
// 坐标：Unity `(col, height, row)`；JS 端是 `(col, row, -height)`，换算在 `FlightPoint` 里做。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortProjectileMath
    {
        /// <summary>确定性的 0…1（JS `unit01`：随机升高的高度 / 反向硬币，重放一致）。</summary>
        public static double Unit01(int seed)
        {
            int h = unchecked(seed ^ (int)0x9e3779b9);
            h = unchecked((h ^ (int)((uint)h >> 16)) * (int)0x85ebca6b);
            h = unchecked((h ^ (int)((uint)h >> 13)) * (int)0xc2b2ae35);
            return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0;
        }

        /// <summary>单位 id + 第几次攻击的 32 位种子（JS `seedOf`：FNV-1a + 乘法混合）。</summary>
        public static int SeedOf(int id, int n)
        {
            int h = unchecked((int)2166136261);
            foreach (var c in id.ToString(System.Globalization.CultureInfo.InvariantCulture))
                h = unchecked((h ^ c) * 16777619);
            h = unchecked((h ^ n) * (int)2654435761);
            return unchecked(h ^ (int)((uint)h >> 15));
        }

        /// <summary>一条抛物线（`h` 升高、`inverse` 是否反向、`hs` 起点高度）。</summary>
        public struct Arc
        {
            public double h, hs;
            public bool inverse;
        }

        /// <summary>AmiyaS2Movement 的摆动（幅度 / 频率 Hz / 初相）。</summary>
        public struct Wobble
        {
            public double amp, hz, phase;
        }

        /// <summary>ParacurveMovement 的弧（非该类型返回 false）。</summary>
        public static bool Paracurve(Dictionary<string, object> mv, double hs, double ht, double dist, int seed, out Arc arc)
        {
            arc = default;
            if (mv == null || KitShared.Get(mv, "class") as string != "ParacurveMovement") return false;
            double h = Math.Max(0, Num(mv, "raiseHeight", 0));
            if (Num(mv, "useRandomHeight", 0) == 1 && mv.TryGetValue("randomHeightRange", out var rr) && rr is List<object> list && list.Count >= 2)
            {
                double a = KitShared.Num(list[0], h), b = KitShared.Num(list[1], h);
                h = Math.Max(0, a + (b - a) * Unit01(seed));
            }
            if (!(dist > Num(mv, "noRaiseHeightThreshold", 0))) h = 0;
            bool inverse = Num(mv, "randomInverseParacurve", 0) == 1
                ? Unit01(unchecked(seed ^ (int)0x5bd1e995)) < 0.5
                : Num(mv, "inverseParacurve", 0) == 1;
            arc = new Arc { h = h, hs = hs, inverse = inverse };
            return true;
        }

        /// <summary>飞行比例 k 处的高度（JS `arcHeight`）。</summary>
        public static double ArcHeight(Arc arc, double k, double ht)
        {
            double kk = k < 0 ? 0 : k > 1 ? 1 : k;
            double rh = Math.Sqrt(arc.h);
            double s = rh + Math.Sqrt(Math.Max(0, arc.hs + arc.h - ht));
            if (!(s > 0)) return arc.hs + (ht - arc.hs) * kk;
            double y = arc.inverse
                ? arc.hs + 2 * s * (rh - s) * kk + s * s * kk * kk
                : arc.hs + 2 * rh * s * kk - s * s * kk * kk;
            double y1 = arc.hs + 2 * rh * s - s * s;
            return y + (ht - y1) * kk;
        }

        /// <summary>AmiyaS2Movement 的摆动（其它类型返回 false）。</summary>
        public static bool WobbleOf(Dictionary<string, object> mv, int seed, out Wobble wob)
        {
            wob = default;
            if (mv == null || KitShared.Get(mv, "class") as string != "AmiyaS2Movement") return false;
            double amp = Num(mv, "yAnimateOffset", 0);
            double hz = Num(mv, "yAnimateSpeed", 0);
            if (amp == 0) return false;
            wob = new Wobble { amp = amp, hz = hz, phase = Unit01(seed) * Math.PI * 2 };
            return true;
        }

        /// <summary>
        /// 飞行比例 k（秒 t）处的位置：地面直线插值 + 抛物弧高度（否则直线高度）+ 摆动（垂直于视线平面）。
        /// `from` / `to` 是 Unity 世界点；相机倾角默认 30°（客户端同值）。
        /// </summary>
        public static Vector3 FlightPoint(Vector3 from, Vector3 to, bool hasArc, Arc arc,
            bool hasWob, Wobble wob, double k, double t, double tiltDeg = 30)
        {
            double x = from.x + (to.x - from.x) * k;
            double row = from.z + (to.z - from.z) * k;
            double height = hasArc ? ArcHeight(arc, k, to.y) : from.y + (to.y - from.y) * k;
            if (hasWob)
            {
                // JS 的 (x, y=row, z=-height)：dx/dy/dz 后叉乘相机前向 (0, sin, cos)
                double dx = to.x - from.x, dy = to.z - from.z, dz = from.y - to.y;
                double tl = tiltDeg * Math.PI / 180;
                double fy = Math.Sin(tl), fz = Math.Cos(tl);
                double px = fy * dz - fz * dy, py = fz * dx, pz = -fy * dx;
                double l = Math.Sqrt(px * px + py * py + pz * pz);
                if (l > 1e-6)
                {
                    double w = wob.amp * Math.Sin(wob.phase + 2 * Math.PI * wob.hz * t) / l;
                    x += px * w;
                    row += py * w;
                    height -= pz * w;   // JS z = -height
                }
            }
            return new Vector3((float)x, (float)height, (float)row);
        }

        static double Num(Dictionary<string, object> d, string key, double dflt)
            => d != null && d.TryGetValue(key, out var v) ? KitShared.Num(v, dflt) : dflt;
    }
}
