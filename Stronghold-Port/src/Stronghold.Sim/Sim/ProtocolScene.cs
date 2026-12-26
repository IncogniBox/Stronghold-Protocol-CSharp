// Stronghold.Sim / ProtocolScene.cs
//
// 逐行移植自 ui/protocolScene.js 的等距线框几何：船体方块的三面、甲板拼缝、两侧平台、防守单位摆位、
// 敌人尖刺、网格与标注框。SVG 节点与 CSS 由表现层负责，这里只给坐标与 toFixed(1) 的 points 字符串。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class ProtocolScene
    {
        /// <summary>视图里一个单位多少 px（1000 × 640 的 viewBox）。</summary>
        public const double S = 15;
        /// <summary>原点落点。</summary>
        public const double OX = 230, OY = 400;

        static readonly double[][] HULL =
        {
            new[] { 0.0, 0.0, 0.0, 32.0, 9.0, 2.4 },          // keel
            new[] { 2.5, 1.0, 2.4, 29.0, 8.0, 4.2 },          // main deck
            new[] { 5.0, 2.0, 4.2, 12.0, 7.0, 5.6 },          // aft block
            new[] { 15.0, 1.5, 4.2, 26.0, 7.5, 6.2 },         // superstructure
            new[] { 18.0, 2.5, 6.2, 24.0, 6.5, 8.0 },         // bridge
            new[] { 21.5, 3.6, 8.0, 23.0, 5.0, 13.5 },        // mast
            new[] { 3.0, 6.2, 4.2, 4.6, 7.8, 10.5 },          // stack
            new[] { 27.0, 2.0, 4.2, 30.5, 7.0, 4.9 },         // bow plate
        };

        static readonly double[][] SEAMS =
        {
            new[] { 3.0, 2.5, 4.2, 28.5, 2.5, 4.2 }, new[] { 3.0, 5.5, 4.2, 14.5, 5.5, 4.2 },
            new[] { 8.0, 1.0, 4.2, 8.0, 2.0, 4.2 }, new[] { 15.5, 4.5, 6.2, 25.5, 4.5, 6.2 },
            new[] { 1.0, 9.0, 1.2, 31.0, 9.0, 1.2 },
        };

        /// <summary>船体旁的两块方形平台（from / to）。</summary>
        static readonly double[][] PAD_FROM = { new[] { 3.0, -13.0 }, new[] { 12.0, 12.0 } };
        static readonly double[][] PAD_TO = { new[] { 19.0, -3.5 }, new[] { 30.0, 20.5 } };

        /// <summary>难度 → 防守单位数（未知难度退回 FUNNY）。</summary>
        static readonly Dictionary<string, double> COUNT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["FUNNY"] = 10, ["NORMAL"] = 18, ["HARD"] = 26, ["ABYSS"] = 34,
        };

        /// <summary>难度 → 尖刺数。</summary>
        static readonly Dictionary<string, double> SPIKES = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["FUNNY"] = 1, ["NORMAL"] = 3, ["HARD"] = 5, ["ABYSS"] = 7,
        };

        static readonly double[][][] SPIKE_PATHS =
        {
            new[] { new[] { -6.0, 4.5 }, new[] { 0.0, 4.5 } },
            new[] { new[] { 36.0, 3.0 }, new[] { 32.0, 4.0 } },
            new[] { new[] { 10.0, 25.0 }, new[] { 12.0, 11.0 } },
            new[] { new[] { 22.0, -16.0 }, new[] { 19.0, -1.0 } },
            new[] { new[] { -4.0, 16.0 }, new[] { 4.0, 10.0 } },
            new[] { new[] { 34.0, 15.0 }, new[] { 29.0, 10.0 } },
            new[] { new[] { 0.0, -10.0 }, new[] { 3.0, -1.0 } },
        };

        /// <summary>X 向右上、Y 向右下、Z 向上。</summary>
        public static double[] Iso(double x, double y, double z = 0)
            => new[] { OX + (x + y) * 0.866 * S, OY + (y - x) * 0.5 * S - z * S };

        static string Fmt(double v)
        {
            if (double.IsNaN(v)) return "NaN";
            if (double.IsPositiveInfinity(v)) return "Infinity";
            if (double.IsNegativeInfinity(v)) return "-Infinity";
            // JS toFixed(1)：n 取「离 10x 最近」的整数，平局取较大的 n（负数平局即向零）。
            double scaled = Math.Floor(v * 10 + 0.5);
            long n = (long)scaled;
            if (n == 0) return v < 0 ? "-0.0" : "0.0";
            long ip = n / 10, fp = Math.Abs(n % 10);
            return ip.ToString(CultureInfo.InvariantCulture) + "." + fp.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>`toFixed(1),toFixed(1)`。</summary>
        public static string Pt(double[] p) => Fmt(p[0]) + "," + Fmt(p[1]);

        /// <summary>一组三维点 → SVG `points` 字符串。</summary>
        public static string Poly(IEnumerable<double[]> pts) => string.Join(" ", pts.Select(p => Pt(Iso(p[0], p[1], p[2]))));

        /// <summary>难度对应的防守单位数（`COUNT[d] ?? COUNT.FUNNY`）。</summary>
        public static double CountFor(string difficulty)
            => difficulty != null && COUNT.TryGetValue(difficulty, out var n) ? n : COUNT["FUNNY"];

        /// <summary>难度对应的尖刺数（`SPIKES[d] ?? 1`）。</summary>
        public static double SpikeCountFor(string difficulty)
            => difficulty != null && SPIKES.TryGetValue(difficulty, out var n) ? n : 1.0;

        /// <summary>
        /// 防守单位摆位：两块平台各 4 行 × 6 列，先按 (行,列) 再按平台交替填满，取前 n 个，
        /// 最后按屏幕 y 排序（稳定）。
        /// </summary>
        public static List<object> Defenders(double n)
        {
            var spots = new List<(int pad, double x, double y, double k)>();
            for (int pad = 0; pad < PAD_FROM.Length; pad++)
            {
                double fx = PAD_FROM[pad][0], fy = PAD_FROM[pad][1];
                double tx = PAD_TO[pad][0], ty = PAD_TO[pad][1];
                for (int r = 0; r < 4; r++)
                {
                    for (int c = 0; c < 6; c++)
                    {
                        double x = fx + 1.6 + c * ((tx - fx - 3.2) / 5);
                        double y = fy + 1.4 + r * ((ty - fy - 2.8) / 3);
                        spots.Add((pad, x, y, r * 6 + c));
                    }
                }
            }
            var rows = spots.OrderBy(s => s.k).ThenBy(s => s.pad).Take((int)n)
                .OrderBy(s => Iso(s.x, s.y)[1])
                .Select(s => (object)KitShared.M("pad", (double)s.pad, "x", s.x, "y", s.y, "k", s.k))
                .ToList();
            return rows;
        }

        static List<object> Pts(double[][] pts)
            => pts.Select(p => (object)new List<object> { Iso(p[0], p[1], p[2])[0], Iso(p[0], p[1], p[2])[1] }).ToList();

        /// <summary>
        /// 一个方块的三面：侧面（x = x0）、正面（y = y1）、顶面（z = z1），各是四个屏幕点。
        /// </summary>
        public static List<object> BoxFaces(double[] a, double[] b)
        {
            double x0 = a[0], y0 = a[1], z0 = a[2], x1 = b[0], y1 = b[1], z1 = b[2];
            return new List<object>
            {
                Pts(new[]
                {
                    new[] { x0, y0, z0 }, new[] { x0, y1, z0 }, new[] { x0, y1, z1 }, new[] { x0, y0, z1 },
                }),
                Pts(new[]
                {
                    new[] { x0, y1, z0 }, new[] { x1, y1, z0 }, new[] { x1, y1, z1 }, new[] { x0, y1, z1 },
                }),
                Pts(new[]
                {
                    new[] { x0, y0, z1 }, new[] { x1, y0, z1 }, new[] { x1, y1, z1 }, new[] { x0, y1, z1 },
                }),
            };
        }

        /// <summary>船体全部方块的三面。</summary>
        public static List<object> HullFaces()
            => HULL.Select(h => (object)BoxFaces(new[] { h[0], h[1], h[2] }, new[] { h[3], h[4], h[5] })).ToList();

        /// <summary>甲板拼缝的屏幕端点（每行 `[x1, y1, x2, y2]`）。</summary>
        public static List<object> SeamLines()
            => SEAMS.Select(s =>
            {
                double[] a = Iso(s[0], s[1], s[2]), b = Iso(s[3], s[4], s[5]);
                return (object)new List<object> { a[0], a[1], b[0], b[1] };
            }).ToList();

        /// <summary>平台轮廓与描边（与源码同序的 poly 字符串）。</summary>
        public static List<object> PadPolys()
        {
            var rows = new List<object>();
            for (int i = 0; i < PAD_FROM.Length; i++)
            {
                double fx = PAD_FROM[i][0], fy = PAD_FROM[i][1], tx = PAD_TO[i][0], ty = PAD_TO[i][1];
                rows.Add(KitShared.M(
                    "poly", Poly(new[]
                    {
                        new[] { fx, fy, 0.0 }, new[] { tx, fy, 0.0 }, new[] { tx, ty, 0.0 }, new[] { fx, ty, 0.0 },
                    }),
                    "edge", Poly(new[]
                    {
                        new[] { fx - 1.5, fy - 1.5, 0.0 }, new[] { tx + 1.5, fy - 1.5, 0.0 }, new[] { tx + 1.5, ty + 1.5, 0.0 },
                    })));
            }
            return rows;
        }

        /// <summary>网格：X 方向每 4 格一条（x 从 −8 到 40），Y 方向每 4 格一条（y 从 −18 到 26）。</summary>
        public static Dictionary<string, object> GridLines()
        {
            var xs = new List<object>();
            for (int x = -8; x <= 40; x += 4)
            {
                double[] a = Iso(x, -18), b = Iso(x, 26);
                xs.Add(new List<object> { a[0], a[1], b[0], b[1] });
            }
            var ys = new List<object>();
            for (int y = -18; y <= 26; y += 4)
            {
                double[] a = Iso(-8, y), b = Iso(40, y);
                ys.Add(new List<object> { a[0], a[1], b[0], b[1] });
            }
            return KitShared.M("xs", xs, "ys", ys);
        }

        /// <summary>JS 的 Math.hypot（两参）：先按最大分量缩放再求和，避免溢出。</summary>
        static double Hypot(double a, double b)
        {
            double max = Math.Max(Math.Abs(a), Math.Abs(b));
            if (max == 0) return 0;
            if (double.IsInfinity(max)) return double.PositiveInfinity;
            double x = a / max, y = b / max;
            return max * Math.Sqrt(x * x + y * y);
        }

        /// <summary>一条尖刺的三角形（法线取 7px，长度 0 时按 1 兜底）。</summary>
        public static List<object> SpikeTriangle(double[] from, double[] to)
        {
            double[] a = Iso(from[0], from[1]), b = Iso(to[0], to[1], 0.5);
            double dx = b[0] - a[0], dy = b[1] - a[1];
            double len = Hypot(dx, dy);
            if (len == 0) len = 1;
            double nx = -dy / len * 7, ny = dx / len * 7;
            return new List<object>
            {
                new List<object> { a[0] + nx, a[1] + ny },
                new List<object> { b[0], b[1] },
                new List<object> { a[0] - nx, a[1] - ny },
            };
        }

        /// <summary>所有尖刺路径的三角形。</summary>
        public static List<object> SpikeTriangles()
            => SPIKE_PATHS.Select(s => (object)SpikeTriangle(s[0], s[1])).ToList();

        /// <summary>前 `count` 条尖刺路径（`SPIKE_PATHS.slice(0, n)`），每行 `[from, to]`。</summary>
        public static List<object> SpikePaths(double count)
            => SPIKE_PATHS.Take((int)count).Select(s => (object)new List<object>
            {
                new List<object> { s[0][0], s[0][1] },
                new List<object> { s[1][0], s[1][1] },
            }).ToList();

        /// <summary>桅杆顶的信标与标注框位置。</summary>
        public static double[] MastTop() => Iso(22.2, 4.3, 13.5);
        public static double[] CallAt() => Iso(8, -6, 15);

        /// <summary>标注框里的 `DEF NN`（`String(n).padStart(2, '0')`）。</summary>
        public static string DefLabel(double n)
        {
            string s = n.ToString("0", CultureInfo.InvariantCulture);
            return s.Length >= 2 ? s : "0" + s;
        }

        /// <summary>标注框 / 图标 / 引线 / 三行文字与文字的坐标。</summary>
        public static Dictionary<string, object> Callout()
        {
            double[] at = CallAt();
            double[] leader = Iso(10, 1, 6.2);
            return KitShared.M(
                "leader", new List<object> { leader[0], leader[1], at[0] + 40, at[1] + 70 },
                "rect", new List<object> { at[0], at[1], 96.0, 70.0 },
                "icon", new List<object> { at[0] + 8, at[1] + 8, 24.0, 54.0 },
                "lines", new List<object>
                {
                    new List<object> { at[0] + 40, at[1] + 16, at[0] + 86, at[1] + 16 },
                    new List<object> { at[0] + 40, at[1] + 28, at[0] + 76, at[1] + 28 },
                    new List<object> { at[0] + 40, at[1] + 40, at[0] + 82, at[1] + 40 },
                },
                "text", new List<object> { at[0] + 40, at[1] + 60 });
        }
    }
}
