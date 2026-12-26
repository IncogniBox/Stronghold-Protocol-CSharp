// Stronghold.Sim / DetMath.cs
//
// 逐行移植自原工程 server/sim/detmath.js（fdlibm 5.3 / FreeBSD msun 的确定性数学）。
// 目标不是「差不多」，而是**同输入同 bit**：只用 + − × ÷ / Math.Sqrt（IEEE 754 正确舍入），
// 不用 Math.Hypot/Sin/Cos/Pow 的实现相关结果。
using System;

namespace Stronghold.Sim
{
    public static class DetMath
    {
        // ---- 位级工具（对照 JS 的 Float64Array/Int32Array 视图） ----
        static int Hi(double x) => unchecked((int)(BitConverter.DoubleToInt64Bits(x) >> 32));
        static uint Lo(double x) => unchecked((uint)BitConverter.DoubleToInt64Bits(x));
        static double FromWords(int h, uint l) => BitConverter.Int64BitsToDouble(((long)h << 32) | l);
        static double Pow2(int e) => FromWords(unchecked((e + 1023) << 20), 0);

        static readonly double P500 = Pow2(500), PM500 = Pow2(-500), P600 = Pow2(600), PM600 = Pow2(-600);

        static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>
        /// JS 的规范 NaN：**正**安静 NaN（0x7ff8000000000000）。C# 的 double.NaN 是负号 NaN（0xfff8…），
        /// 位模式下不同；仿真结果要逐位一致，所以统一用这一个常量。
        /// </summary>
        public static readonly double NaN = BitConverter.Int64BitsToDouble(0x7ff8000000000000);

        /// <summary>√(x² + y²)；越界时按 2^±600 缩放（与原实现一致）。</summary>
        public static double Hypot(double x, double y)
        {
            // JS Math.hypot 的规范：任一参数为 ±∞ 就返回 +∞（即使另一个是 NaN）；否则 NaN 传播
            if (!Finite(x) || !Finite(y))
            {
                if (double.IsInfinity(x) || double.IsInfinity(y)) return double.PositiveInfinity;
                return NaN;
            }
            double m = Math.Max(Math.Abs(x), Math.Abs(y));
            if (m > P500) { double a = x * PM600, b = y * PM600; return Math.Sqrt(a * a + b * b) * P600; }
            if (m < PM500 && m != 0) { double a = x * P600, b = y * P600; return Math.Sqrt(a * a + b * b) * PM600; }
            return Math.Sqrt(x * x + y * y);
        }

        /// <summary>四舍六入五成双（2.5→2、3.5→4、−2.5→−2）；永不返回 −0。</summary>
        public static double RoundHalfEven(double x)
        {
            double f = Math.Floor(x);
            if (x - f != 0.5) return Math.Floor(x + 0.5) + 0.0;   // JS 的 Math.round = floor(x+0.5)
            return ((long)f % 2 == 0 ? f : f + 1) + 0.0;
        }

        // ---- 整数次幂（double-double 平方乘，最后一次舍入） ----
        const double SPLIT = 134217729;   // 2^27 + 1 (Dekker)
        static readonly double[] ACC = new double[2];
        static readonly double[] BASE = new double[2];

        static void Mul2(double ah, double al, double bh, double bl, double[] outp)
        {
            double p = ah * bh;
            double t = SPLIT * ah;
            double ahh = t - (t - ah), ahl = ah - ahh;
            t = SPLIT * bh;
            double bhh = t - (t - bh), bhl = bh - bhh;
            double e = ((ahh * bhh - p) + ahh * bhl + ahl * bhh) + ahl * bhl + (ah * bl + al * bh);
            double s = p + e;
            outp[0] = s;
            outp[1] = e - (s - p);
        }

        /// <summary>xⁿ（整数 n）。非整数指数 / 超大底数退回 Math.Pow（与原实现的注释一致）。</summary>
        public static double Powi(double x, double n)
        {
            if (n != Math.Floor(n) || !Finite(x) || Math.Abs(x) > P500) return Math.Pow(x, n);
            if (x == 0)
            {
                bool odd = n % 2 != 0;
                return n == 0 ? 1 : n > 0 ? (odd ? x : 0) : (odd ? 1 / x : double.PositiveInfinity);
            }
            if (n < 0) return 1 / Powi(x, -n);
            ACC[0] = 1; ACC[1] = 0; BASE[0] = x; BASE[1] = 0;
            double k = n;
            while (k > 0)
            {
                if (k % 2 == 1) Mul2(ACC[0], ACC[1], BASE[0], BASE[1], ACC);
                k = Math.Floor(k / 2);
                if (k > 0) Mul2(BASE[0], BASE[1], BASE[0], BASE[1], BASE);
            }
            return ACC[0] + ACC[1];
        }

        // ---- sin / cos (fdlibm 5.3) ----
        const double S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03, S3 = -1.98412698298579493134e-04;
        const double S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08, S6 = 1.58969099521155010221e-10;

        static double KSin(double x, double y, int iy)
        {
            if ((Hi(x) & 0x7fffffff) < 0x3e400000 && Math.Truncate(x) == 0) return x;
            double z = x * x, v = z * x;
            double r = S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)));
            if (iy == 0) return x + v * (S1 + z * r);
            return x - ((z * (0.5 * y - v * r) - y) - v * S1);
        }

        const double C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03, C3 = 2.48015872894767294178e-05;
        const double C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09, C6 = -1.13596475577881948265e-11;

        static double KCos(double x, double y)
        {
            int ix = Hi(x) & 0x7fffffff;
            if (ix < 0x3e400000 && Math.Truncate(x) == 0) return 1;
            double z = x * x;
            double r = z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
            if (ix < 0x3fd33333) return 1 - (0.5 * z - (z * r - x * y));
            double qx = ix > 0x3fe90000 ? 0.28125 : FromWords(ix - 0x00200000, 0);
            return (1 - qx) - ((0.5 * z - qx) - (z * r - x * y));
        }

        static readonly int[] NPIO2_HW =
        {
            0x3FF921FB, 0x400921FB, 0x4012D97C, 0x401921FB, 0x401F6A7A, 0x4022D97C, 0x4025FDBB, 0x402921FB, 0x402C463A, 0x402F6A7A,
            0x4031475C, 0x4032D97C, 0x40346B9C, 0x4035FDBB, 0x40378FDB, 0x403921FB, 0x403AB41B, 0x403C463A, 0x403DD85A, 0x403F6A7A,
            0x40407E4C, 0x4041475C, 0x4042106C, 0x4042D97C, 0x4043A28C, 0x40446B9C, 0x404534AC, 0x4045FDBB, 0x4046C6CB, 0x40478FDB,
            0x404858EB, 0x404921FB,
        };
        const double INV_PIO2 = 6.36619772367581382433e-01;
        const double PIO2_1 = 1.57079632673412561417e+00, PIO2_1T = 6.07710050650619224932e-11;
        const double PIO2_2 = 6.07710050630396597660e-11, PIO2_2T = 2.02226624879595063154e-21;
        const double PIO2_3 = 2.02226624871116645580e-21, PIO2_3T = 8.47842766036889956997e-32;
        const double TWO_PI = 6.283185307179586;
        static readonly double[] Y = new double[2];

        static int RemPio2(double x0)
        {
            double x = x0;
            if ((Hi(x) & 0x7fffffff) > 0x413921fb) x = x % TWO_PI;
            int hx = Hi(x), ix = hx & 0x7fffffff;
            if (ix <= 0x3fe921fb) { Y[0] = x; Y[1] = 0; return 0; }
            if (ix < 0x4002d97c)
            {
                if (hx > 0)
                {
                    double z = x - PIO2_1;
                    if (ix != 0x3ff921fb) { Y[0] = z - PIO2_1T; Y[1] = (z - Y[0]) - PIO2_1T; }
                    else { z -= PIO2_2; Y[0] = z - PIO2_2T; Y[1] = (z - Y[0]) - PIO2_2T; }
                    return 1;
                }
                {
                    double z = x + PIO2_1;
                    if (ix != 0x3ff921fb) { Y[0] = z + PIO2_1T; Y[1] = (z - Y[0]) + PIO2_1T; }
                    else { z += PIO2_2; Y[0] = z + PIO2_2T; Y[1] = (z - Y[0]) + PIO2_2T; }
                    return -1;
                }
            }
            {
                double t = Math.Abs(x);
                int n = (int)Math.Truncate(t * INV_PIO2 + 0.5);
                double r = t - n * PIO2_1, w = n * PIO2_1T;
                Y[0] = r - w;
                if (!(n < 32 && ix != NPIO2_HW[n - 1]))
                {
                    int j = ix >> 20;
                    if (j - ((Hi(Y[0]) >> 20) & 0x7ff) > 16)
                    {
                        t = r; w = n * PIO2_2; r = t - w; w = n * PIO2_2T - ((t - r) - w); Y[0] = r - w;
                        if (j - ((Hi(Y[0]) >> 20) & 0x7ff) > 49)
                        {
                            t = r; w = n * PIO2_3; r = t - w; w = n * PIO2_3T - ((t - r) - w); Y[0] = r - w;
                        }
                    }
                }
                Y[1] = (r - Y[0]) - w;
                if (hx < 0) { Y[0] = -Y[0]; Y[1] = -Y[1]; return -n; }
                return n;
            }
        }

        public static double Sin(double x)
        {
            if (!Finite(x)) return NaN;
            if ((Hi(x) & 0x7fffffff) <= 0x3fe921fb) return KSin(x, 0, 0);
            switch (RemPio2(x) & 3)
            {
                case 0: return KSin(Y[0], Y[1], 1);
                case 1: return KCos(Y[0], Y[1]);
                case 2: return -KSin(Y[0], Y[1], 1);
                default: return -KCos(Y[0], Y[1]);
            }
        }

        public static double Cos(double x)
        {
            if (!Finite(x)) return NaN;
            if ((Hi(x) & 0x7fffffff) <= 0x3fe921fb) return KCos(x, 0);
            switch (RemPio2(x) & 3)
            {
                case 0: return KCos(Y[0], Y[1]);
                case 1: return -KSin(Y[0], Y[1], 1);
                case 2: return -KCos(Y[0], Y[1]);
                default: return KSin(Y[0], Y[1], 1);
            }
        }

        // ---- exp (fdlibm 5.3；V8 的 Math.exp 同源) ----
        const double EXP_LN2_HI = 6.93147180369123816490e-01;
        const double EXP_LN2_LO = 1.90821492927058770002e-10;
        const double EXP_INVLN2 = 1.44269504088896338700e+00;
        const double EXP_P1 = 1.66666666666666019037e-01;
        const double EXP_P2 = -2.77777777770155933842e-03;
        const double EXP_P3 = 6.61375632143793436117e-05;
        const double EXP_P4 = -1.65339022054652515390e-06;
        const double EXP_P5 = 4.13813679705723846039e-08;
        const double EXP_O_THRESHOLD = 7.09782712893383973096e+02;
        const double EXP_U_THRESHOLD = -7.45133219101941108420e+02;
        static readonly double EXP_TWOM1000 = BitConverter.Int64BitsToDouble(0x0170000000000000);

        /// <summary>`Math.exp`（fdlibm 5.3，与 V8 逐位一致）。</summary>
        public static double Exp(double x)
        {
            double hi = 0, lo = 0, y, c, t, twopk;
            int k = 0;
            long bits = BitConverter.DoubleToInt64Bits(x);
            uint hx = unchecked((uint)(bits >> 32));
            int xsb = (int)((hx >> 31) & 1);
            hx &= 0x7fffffff;
            if (hx >= 0x40862E42)
            {
                if (hx >= 0x7ff00000)
                {
                    uint lx = unchecked((uint)bits);
                    if (((hx & 0xfffff) | lx) != 0) return x + x;
                    return xsb == 0 ? x : 0.0;
                }
                if (x > EXP_O_THRESHOLD) return double.PositiveInfinity;
                if (x < EXP_U_THRESHOLD) return 0.0;
            }
            if (hx > 0x3fd62e42)
            {
                if (hx < 0x3FF0A2B2)
                {
                    hi = x - (xsb == 0 ? EXP_LN2_HI : -EXP_LN2_HI);
                    lo = xsb == 0 ? EXP_LN2_LO : -EXP_LN2_LO;
                    k = 1 - xsb - xsb;
                }
                else
                {
                    k = (int)(EXP_INVLN2 * x + (xsb == 0 ? 0.5 : -0.5));
                    t = k;
                    hi = x - t * EXP_LN2_HI;
                    lo = t * EXP_LN2_LO;
                }
                x = hi - lo;
            }
            else if (hx < 0x3e300000)
            {
                if (1e300 + x > 1.0) return 1.0 + x;
            }
            t = x * x;
            c = x - t * (EXP_P1 + t * (EXP_P2 + t * (EXP_P3 + t * (EXP_P4 + t * EXP_P5))));
            if (k == 0) return 1.0 - ((x * c) / (c - 2.0) - x);
            y = 1.0 - ((lo - (x * c) / (2.0 - c)) - hi);
            if (k >= -1021)
            {
                if (k == 1024) return y * 2.0 * Pow2(1023);
                return y * Pow2(k);
            }
            twopk = Pow2(k + 1000);
            return y * twopk * EXP_TWOM1000;
        }

        // ---- atan2 (fdlibm, FreeBSD msun) ----
        static readonly double[] ATAN_HI = { 4.63647609000806093515e-01, 7.85398163397448278999e-01, 9.82793723247329054082e-01, 1.57079632679489655800e+00 };
        static readonly double[] ATAN_LO = { 2.26987774529616870924e-17, 3.06161699786838301793e-17, 1.39033110312309984516e-17, 6.12323399573676603587e-17 };
        static readonly double[] AT =
        {
            3.33333333333329318027e-01, -1.99999999998764832476e-01, 1.42857142725034663711e-01, -1.11111104054623557880e-01,
            9.09088713343650656196e-02, -7.69187620504482999495e-02, 6.66107313738753120669e-02, -5.83357013379057348645e-02,
            4.97687799461593236017e-02, -3.65315727442169155270e-02, 1.62858201153657823623e-02,
        };

        static double Atan(double x0)
        {
            double x = x0;
            int hx = Hi(x), ix = hx & 0x7fffffff;
            int id;
            if (ix >= 0x44100000)
            {
                if (ix > 0x7ff00000 || (ix == 0x7ff00000 && Lo(x) != 0)) return x + x;
                return hx > 0 ? ATAN_HI[3] + ATAN_LO[3] : -ATAN_HI[3] - ATAN_LO[3];
            }
            if (ix < 0x3fdc0000)
            {
                if (ix < 0x3e200000) return x;
                id = -1;
            }
            else
            {
                x = Math.Abs(x);
                if (ix < 0x3ff30000)
                {
                    if (ix < 0x3fe60000) { id = 0; x = (2 * x - 1) / (2 + x); }
                    else { id = 1; x = (x - 1) / (x + 1); }
                }
                else if (ix < 0x40038000) { id = 2; x = (x - 1.5) / (1 + 1.5 * x); }
                else { id = 3; x = -1 / x; }
            }
            double z = x * x, w = z * z;
            double s1 = z * (AT[0] + w * (AT[2] + w * (AT[4] + w * (AT[6] + w * (AT[8] + w * AT[10])))));
            double s2 = w * (AT[1] + w * (AT[3] + w * (AT[5] + w * (AT[7] + w * AT[9]))));
            if (id < 0) return x - x * (s1 + s2);
            double r = ATAN_HI[id] - ((x * (s1 + s2) - ATAN_LO[id]) - x);
            return hx < 0 ? -r : r;
        }

        const double PI_O_4 = 7.8539816339744827900E-01, PI_O_2 = 1.5707963267948965580E+00, PI = 3.1415926535897931160E+00;
        const double PI_LO = 1.2246467991473532e-16;

        /// <summary>atan2(y, x)，返回 (−π, π]。</summary>
        public static double Atan2(double y, double x)
        {
            if (double.IsNaN(x) || double.IsNaN(y)) return NaN;
            int hx = Hi(x), ix = hx & 0x7fffffff; uint lx = Lo(x);
            int hy = Hi(y), iy = hy & 0x7fffffff; uint ly = Lo(y);
            if (unchecked(((hx - 0x3ff00000) | (int)lx)) == 0) return Atan(y);   // x = 1
            int m = ((int)((uint)hy >> 31) & 1) | ((int)((uint)hx >> 30) & 2);
            if (((iy | (int)ly)) == 0) return m == 2 ? PI : m == 3 ? -PI : y;    // y = ±0
            if (((ix | (int)lx)) == 0) return hy < 0 ? -PI_O_2 : PI_O_2;        // x = ±0
            if (ix == 0x7ff00000)
            {
                if (iy == 0x7ff00000) return new[] { PI_O_4, -PI_O_4, 3 * PI_O_4, -3 * PI_O_4 }[m];
                return new[] { 0.0, -0.0, PI, -PI }[m];
            }
            if (iy == 0x7ff00000) return hy < 0 ? -PI_O_2 : PI_O_2;             // y = ±∞
            int k = unchecked((iy - ix) >> 20);
            double z;
            if (k > 60) { z = PI_O_2 + 0.5 * PI_LO; m &= 1; }
            else if (hx < 0 && k < -60) z = 0;
            else z = Atan(Math.Abs(y / x));
            switch (m)
            {
                case 0: return z;
                case 1: return -z;
                case 2: return PI - (z - PI_LO);
                default: return (z - PI_LO) - PI;
            }
        }
    }
}
