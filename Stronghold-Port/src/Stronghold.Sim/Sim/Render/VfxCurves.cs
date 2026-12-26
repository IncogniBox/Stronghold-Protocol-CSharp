// Stronghold.Sim / Render/VfxCurves.cs
//
// 逐行移植自 public/js/render/vfx/curves.js：官方战斗特效用到的 Unity 数值编码（DESIGN §35.3）——
// AnimationCurve、MinMaxCurve、Gradient、MinMaxGradient，按 Unity 的算法求值。
//   EvalCurve(keys, t)     三次 Hermite（切线 outSlope·Δ / inSlope·Δ）；任一侧斜率为 null = 阶梯；
//                          weighted 段按 Unity 的 Bézier 形式（二分求参数）；越界取首/尾值
//   BakeCurve(keys, n)    0…1 上采样 n 个点（Float32Array 语义：float）
//   MinMax                 Constant / TwoConstants / Curve / TwoCurves；At(t, r)
//   EvalGradient(g, t)    Gradient { mode: blend|fixed, color: [[t,r,g,b]], alpha: [[t,a]] }
//   MinMaxColor           Color / TwoColors / Gradient / TwoGradients / Random；At(t, r, out)
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    /// <summary>一个有值的 Unity 曲线键表（[[time, value, inSlope, outSlope, weightedMode?, inWeight?, outWeight?]…]）。</summary>
    public static class VfxCurves
    {
        public const int LUT_N = 64;

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static double N(object v, double fallback = 0) => v is double d ? d : v is int i ? i : fallback;

        /// <summary>JS 的 `k[i]`：越界读 undefined，这里用 NaN（finite 判定把它当缺失）。</summary>
        static double K(double[] k, int i) => i < k.Length ? k[i] : double.NaN;

        /// <summary>weighted 段的 Bézier y。</summary>
        static double BezierAt(double p0, double p1, double p2, double p3, double u)
        {
            double v = 1 - u;
            return v * v * v * p0 + 3 * v * v * u * p1 + 3 * v * u * u * p2 + u * u * u * p3;
        }

        /// <summary>按 Unity 的方式求 weighted 段：控制点在切线方向 weight×Δt 处（未加权的边用 1/3），二分找 Bézier 参数。</summary>
        static double WeightedSegment(double[] k0, double[] k1, double t)
        {
            double t0 = k0[0], t1 = k1[0], dt = t1 - t0;
            double m0 = K(k0, 3), m1 = K(k1, 2);
            double outW = ((K(k0, 4) == 2 || K(k0, 4) == 3) && Finite(K(k0, 6))) ? K(k0, 6) : 1.0 / 3;
            double inW = ((K(k1, 4) == 1 || K(k1, 4) == 3) && Finite(K(k1, 5))) ? K(k1, 5) : 1.0 / 3;
            double x1 = t0 + outW * dt, y1 = k0[1] + outW * dt * m0;
            double x2 = t1 - inW * dt, y2 = k1[1] - inW * dt * m1;
            double lo = 0, hi = 1, u = (t - t0) / dt;
            for (int i = 0; i < 24; i++)
            {
                double x = BezierAt(t0, x1, x2, t1, u);
                if (Math.Abs(x - t) < 1e-6 * (Math.Abs(dt) + 1e-6)) break;
                if (x < t) lo = u; else hi = u;
                u = (lo + hi) / 2;
            }
            return BezierAt(k0[1], y1, y2, k1[1], u);
        }

        /// <summary>AnimationCurve 在 t 处的值。</summary>
        public static double EvalCurve(List<double[]> keys, double t)
        {
            if (keys == null || keys.Count == 0) return 0;
            int n = keys.Count;
            if (n == 1 || !(t > keys[0][0])) return keys[0][1];
            if (t >= keys[n - 1][0]) return keys[n - 1][1];
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (keys[mid][0] <= t) lo = mid; else hi = mid;
            }
            var k0 = keys[lo];
            var k1 = keys[hi];
            double dt = k1[0] - k0[0];
            if (!(dt > 0)) return k1[1];
            double out0 = K(k0, 3), in1 = K(k1, 2);
            if (!Finite(out0) || !Finite(in1)) return k0[1];   // stepped
            bool weighted0 = K(k0, 4) == 2 || K(k0, 4) == 3;
            bool weighted1 = K(k1, 4) == 1 || K(k1, 4) == 3;
            if (weighted0 || weighted1) return WeightedSegment(k0, k1, t);
            double s = (t - k0[0]) / dt, s2 = s * s, s3 = s2 * s;
            return (2 * s3 - 3 * s2 + 1) * k0[1] + (s3 - 2 * s2 + s) * out0 * dt
                + (-2 * s3 + 3 * s2) * k1[1] + (s3 - s2) * in1 * dt;
        }

        /// <summary>0…1 上等距采样 n 个点（float 存储）。</summary>
        public static float[] BakeCurve(List<double[]> keys, int n = LUT_N)
        {
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = (float)EvalCurve(keys, (double)i / (n - 1));
            return o;
        }

        /// <summary>0…1 表的线性查表。</summary>
        public static double Lut(float[] table, double t)
        {
            int n = table.Length - 1;
            if (!(t > 0)) return table[0];
            if (t >= 1) return table[n];
            double x = t * n;
            int i = (int)x;
            double f = x - i;
            return table[i] + (table[i + 1] - table[i]) * f;
        }

        // ---- Gradient ---------------------------------------------------------------------------------------

        /// <summary>Unity Gradient（blend / fixed，颜色轨 + alpha 轨）。</summary>
        public sealed class Gradient
        {
            public bool isFixed;
            public List<double[]> color;
            public List<double[]> alpha;

            public static Gradient Parse(Dictionary<string, object> g)
            {
                if (g == null) return null;
                var r = new Gradient
                {
                    isFixed = g.TryGetValue("mode", out var m) && Convert.ToString(m, CultureInfo.InvariantCulture) == "fixed",
                };
                if (g.TryGetValue("color", out var cv) && cv is List<object> cl && cl.Count > 0)
                    r.color = ToRows(cl);
                if (g.TryGetValue("alpha", out var av) && av is List<object> al && al.Count > 0)
                    r.alpha = ToRows(al);
                return r;
            }

            static List<double[]> ToRows(List<object> list)
            {
                var outp = new List<double[]>(list.Count);
                foreach (var row in list)
                {
                    if (!(row is List<object> ro)) continue;
                    var r = new double[ro.Count];
                    for (int i = 0; i < ro.Count; i++) r[i] = N(ro[i]);
                    outp.Add(r);
                }
                return outp;
            }
        }

        static readonly List<double[]> DEFAULT_COLOR = new List<double[]> { new[] { 0.0, 1, 1, 1 } };
        static readonly List<double[]> DEFAULT_ALPHA = new List<double[]> { new[] { 0.0, 1 } };

        /// <summary>Gradient 在 t 处的 [r, g, b, a]（写进 out）。</summary>
        public static double[] EvalGradient(Gradient g, double t, double[] outp = null)
        {
            var o = outp ?? new double[] { 1, 1, 1, 1 };
            bool isFixed = g != null && g.isFixed;
            var ck = g != null && g.color != null && g.color.Count > 0 ? g.color : DEFAULT_COLOR;
            var ak = g != null && g.alpha != null && g.alpha.Count > 0 ? g.alpha : DEFAULT_ALPHA;
            int i = 0;
            while (i < ck.Count && ck[i][0] < t) i++;
            if (i == 0) { o[0] = ck[0][1]; o[1] = ck[0][2]; o[2] = ck[0][3]; }
            else if (i >= ck.Count) { var k = ck[ck.Count - 1]; o[0] = k[1]; o[1] = k[2]; o[2] = k[3]; }
            else if (isFixed) { var k = ck[i]; o[0] = k[1]; o[1] = k[2]; o[2] = k[3]; }
            else
            {
                var a = ck[i - 1]; var b = ck[i];
                double d = b[0] - a[0], f = d > 0 ? (t - a[0]) / d : 1;
                o[0] = a[1] + (b[1] - a[1]) * f;
                o[1] = a[2] + (b[2] - a[2]) * f;
                o[2] = a[3] + (b[3] - a[3]) * f;
            }
            int j = 0;
            while (j < ak.Count && ak[j][0] < t) j++;
            if (j == 0) o[3] = ak[0][1];
            else if (j >= ak.Count) o[3] = ak[ak.Count - 1][1];
            else if (isFixed) o[3] = ak[j][1];
            else
            {
                var a = ak[j - 1]; var b = ak[j];
                double d = b[0] - a[0], f = d > 0 ? (t - a[0]) / d : 1;
                o[3] = a[1] + (b[1] - a[1]) * f;
            }
            return o;
        }

        /// <summary>烘到 LUT_N 个 RGBA 采样的 Gradient（blend 模式；fixed 直接精确求值）。</summary>
        public sealed class GradientLut
        {
            public readonly Gradient g;
            public readonly bool isFixed;
            public readonly float[] t;

            public GradientLut(Gradient g)
            {
                this.g = g;
                isFixed = g != null && g.isFixed;
                t = new float[LUT_N * 4];
                var c = new double[4];
                for (int i = 0; i < LUT_N; i++)
                {
                    EvalGradient(g, (double)i / (LUT_N - 1), c);
                    for (int k = 0; k < 4; k++) t[i * 4 + k] = (float)c[k];
                }
            }

            public double[] At(double t, double[] outp)
            {
                var o = outp ?? new double[4];
                if (isFixed) return EvalGradient(g, t, o);
                var tab = this.t;
                int n = LUT_N - 1;
                if (!(t > 0)) { o[0] = tab[0]; o[1] = tab[1]; o[2] = tab[2]; o[3] = tab[3]; return o; }
                if (t >= 1) { int z = n * 4; o[0] = tab[z]; o[1] = tab[z + 1]; o[2] = tab[z + 2]; o[3] = tab[z + 3]; return o; }
                double x = t * n;
                int i = (int)x;
                double f = x - i;
                int off = i * 4;
                o[0] = tab[off] + (tab[off + 4] - tab[off]) * f;
                o[1] = tab[off + 1] + (tab[off + 5] - tab[off + 1]) * f;
                o[2] = tab[off + 2] + (tab[off + 6] - tab[off + 2]) * f;
                o[3] = tab[off + 3] + (tab[off + 7] - tab[off + 3]) * f;
                return o;
            }
        }

        // ---- MinMaxCurve -------------------------------------------------------------------------------------

        public static class MM
        {
            public const int CONST = 0, CURVE = 1, TWO_CURVES = 2, TWO_CONST = 3;
        }

        /// <summary>MinMaxCurve（未知形状按常量 fallback）。</summary>
        public sealed class MinMax
        {
            public int mode = MM.CONST;
            public double c, min, max, scalar = 1;
            public float[] a, b;
            public double peak;

            public MinMax(object v, double fallback = 0)
            {
                c = fallback; min = fallback; max = fallback;
                if (v is double d) { c = d; min = d; max = d; }
                else if (v is Dictionary<string, object> o)
                {
                    bool hasCurve = o.TryGetValue("curve", out var cv) && cv is List<object>;
                    bool hasMinCurve = o.TryGetValue("minCurve", out var mcv) && mcv is List<object>;
                    if (o.TryGetValue("min", out var minv) && o.TryGetValue("max", out var maxv)
                        && Finite(minv) && Finite(maxv) && !hasCurve && !hasMinCurve)
                    {
                        mode = MM.TWO_CONST; min = N(minv); max = N(maxv); c = max;
                    }
                    else if (hasCurve)
                    {
                        mode = MM.CURVE;
                        scalar = o.TryGetValue("scalar", out var sv) && Finite(sv) ? N(sv) : 1;
                        a = BakeCurve(KeysOf(cv));
                    }
                    else if (hasMinCurve && o.TryGetValue("maxCurve", out var maxc) && maxc is List<object>)
                    {
                        mode = MM.TWO_CURVES;
                        scalar = o.TryGetValue("scalar", out var sv2) && Finite(sv2) ? N(sv2) : 1;
                        a = BakeCurve(KeysOf(mcv));
                        b = BakeCurve(KeysOf(maxc));
                    }
                }
                peak = Peak();
            }

            internal static List<double[]> KeysOf(object v)
            {
                var outp = new List<double[]>();
                if (!(v is List<object> list)) return outp;
                foreach (var row in list)
                {
                    if (!(row is List<object> ro)) { outp.Add(new[] { 0.0, 0 }); continue; }
                    var r = new double[ro.Count];
                    for (int i = 0; i < ro.Count; i++) r[i] = N(ro[i], double.NaN);
                    outp.Add(r);
                }
                return outp;
            }

            public double At(double t, double r)
            {
                switch (mode)
                {
                    case MM.CONST: return c;
                    case MM.TWO_CONST: return min + (max - min) * r;
                    case MM.CURVE: return Lut(a, t) * scalar;
                    default:
                    {
                        double x = Lut(a, t), y = Lut(b, t);
                        return (x + (y - x) * r) * scalar;
                    }
                }
            }

            public bool constant => mode == MM.CONST || mode == MM.TWO_CONST;

            double Peak()
            {
                switch (mode)
                {
                    case MM.CONST: return c;
                    case MM.TWO_CONST: return Math.Max(min, max);
                    case MM.CURVE:
                    {
                        double m = double.NegativeInfinity;
                        foreach (var x in a) m = Math.Max(m, x * scalar);
                        return m;
                    }
                    default:
                    {
                        double m = double.NegativeInfinity;
                        for (int i = 0; i < a.Length; i++) m = Math.Max(m, Math.Max(a[i] * scalar, b[i] * scalar));
                        return m;
                    }
                }
            }
        }

        // ---- MinMaxGradient ----------------------------------------------------------------------------------

        public static class MG
        {
            public const int COLOR = 0, GRADIENT = 1, TWO_COLORS = 2, TWO_GRADIENTS = 3, RANDOM = 4;
        }

        static bool IsColor(object v, out double[] rgba)
        {
            rgba = null;
            if (!(v is List<object> l) || l.Count < 3) return false;
            foreach (var x in l) if (!Finite(x)) return false;
            rgba = new[] { N(l[0]), N(l[1]), N(l[2]), l.Count > 3 && Finite(l[3]) ? N(l[3]) : 1 };
            return true;
        }

        /// <summary>MinMaxGradient。</summary>
        public sealed class MinMaxColor
        {
            public int mode = MG.COLOR;
            public double[] c = { 1, 1, 1, 1 };
            public double[] min, max;
            public GradientLut a, b;

            public MinMaxColor(object v)
            {
                if (IsColor(v, out var col)) { c = col; return; }
                if (!(v is Dictionary<string, object> o)) return;
                if (IsColor(o.TryGetValue("min", out var minv) ? minv : null, out var mn)
                    && IsColor(o.TryGetValue("max", out var maxv) ? maxv : null, out var mx))
                {
                    mode = MG.TWO_COLORS; min = mn; max = mx;
                }
                else if (o.TryGetValue("gradient", out var gv) && gv is Dictionary<string, object> gd)
                {
                    mode = MG.GRADIENT; a = new GradientLut(Gradient.Parse(gd));
                }
                else if (o.TryGetValue("minGradient", out var ming) && ming is Dictionary<string, object> mingd
                    && o.TryGetValue("maxGradient", out var maxg) && maxg is Dictionary<string, object> maxgd)
                {
                    mode = MG.TWO_GRADIENTS;
                    a = new GradientLut(Gradient.Parse(mingd));
                    b = new GradientLut(Gradient.Parse(maxgd));
                }
                else if (o.TryGetValue("random", out var rv) && rv is Dictionary<string, object> rd)
                {
                    mode = MG.RANDOM; a = new GradientLut(Gradient.Parse(rd));
                }
            }

            /// <summary>颜色 at(t, r) 写进 out（r, g, b, a）。</summary>
            public double[] At(double t, double r, double[] outp)
            {
                var o = outp ?? new double[4];
                switch (mode)
                {
                    case MG.COLOR:
                        o[0] = c[0]; o[1] = c[1]; o[2] = c[2]; o[3] = c[3]; return o;
                    case MG.TWO_COLORS:
                    {
                        var aa = min; var bb = max;
                        o[0] = aa[0] + (bb[0] - aa[0]) * r; o[1] = aa[1] + (bb[1] - aa[1]) * r;
                        o[2] = aa[2] + (bb[2] - aa[2]) * r; o[3] = aa[3] + (bb[3] - aa[3]) * r;
                        return o;
                    }
                    case MG.GRADIENT: return a.At(t, o);
                    case MG.RANDOM: return a.At(r, o);
                    default:
                    {
                        a.At(t, _ca); b.At(t, _cb);
                        o[0] = _ca[0] + (_cb[0] - _ca[0]) * r; o[1] = _ca[1] + (_cb[1] - _ca[1]) * r;
                        o[2] = _ca[2] + (_cb[2] - _ca[2]) * r; o[3] = _ca[3] + (_cb[3] - _ca[3]) * r;
                        return o;
                    }
                }
            }

            static readonly double[] _ca = { 1, 1, 1, 1 }, _cb = { 1, 1, 1, 1 };

            public bool constant => mode == MG.COLOR;
        }
    }
}
