// Stronghold.Sim / Render/FxMath.cs
//
// 表现层用到、但和 sim 的确定性数学不同的少量函数。最要紧的是 **V8 的 Math.hypot**：
// 它先取最大绝对值缩放，再用 Kahan 补偿求和，最后乘回 —— 与 sqrt(x²+y²) 在末位不同。
// server/sim 的 detmath.js 走的是另一份实现（plain sqrt + 溢出缩放），所以这里单独放。
using System;

namespace Stronghold.Sim
{
    public static class FxMath
    {
        /// <summary>V8 的 Math.hypot：最大绝对值缩放 + Kahan 补偿求和。</summary>
        public static double Hypot(params double[] xs)
        {
            double m = 0;
            foreach (var x in xs) m = Math.Max(m, Math.Abs(x));
            if (m == 0) return 0;
            if (double.IsInfinity(m)) return double.PositiveInfinity;
            if (double.IsNaN(m)) return double.NaN;
            double s = 0, comp = 0;
            foreach (var x in xs)
            {
                double t = x / m;
                double y = t * t - comp;
                double tt = s + y;
                comp = (tt - s) - y;
                s = tt;
            }
            return m * Math.Sqrt(s);
        }

        static double WordsToDouble(uint hi, uint lo)
            => BitConverter.Int64BitsToDouble(unchecked((long)(((ulong)hi << 32) | lo)));

        /// <summary>V8 的 Math.atan（fdlibm s_atan）：与 .NET Math.Atan 末位不同。</summary>
        public static double Atan(double x)
        {
            double[] atanhi = { 4.63647609000806093515e-01, 7.85398163397448278999e-01, 9.82793723247329054082e-01, 1.57079632679489655800e+00 };
            double[] atanlo = { 2.26987774529616870924e-17, 3.06161699786838301793e-17, 1.39033110312309984516e-17, 6.12323399573676603587e-17 };
            double[] aT = {
                3.33333333333329318027e-01, -1.99999999998764832476e-01, 1.42857142725034663711e-01,
                -1.11111104054623557880e-01, 9.09088713343650656196e-02, -7.69187620504482999495e-02,
                6.66107313738753120669e-02, -5.83357013379057348645e-02, 4.97687799461593236017e-02,
                -3.65315727442169155270e-02, 1.62858201153657823623e-02,
            };
            const double one = 1.0, huge = 1.0e300;
            int hx = unchecked((int)(BitConverter.DoubleToInt64Bits(x) >> 32));
            uint lx = unchecked((uint)BitConverter.DoubleToInt64Bits(x));
            int ix = hx & 0x7fffffff;
            int id;
            if (ix >= 0x44100000)   // |x| >= 2^66
            {
                if (ix > 0x7ff00000 || (ix == 0x7ff00000 && lx != 0)) return x + x;
                return hx > 0 ? atanhi[3] + atanlo[3] : -atanhi[3] - atanlo[3];
            }
            if (ix < 0x3fdc0000)   // |x| < 0.4375
            {
                if (ix < 0x3e200000)   // |x| < 2^-29
                {
                    if (huge + x > one) return x;
                }
                id = -1;
            }
            else
            {
                x = Math.Abs(x);
                if (ix < 0x3ff30000)   // |x| < 1.1875
                {
                    if (ix < 0x3fe60000) { id = 0; x = (2.0 * x - one) / (2.0 + x); }
                    else { id = 1; x = (x - one) / (x + one); }
                }
                else
                {
                    if (ix < 0x40038000) { id = 2; x = (x - 1.5) / (one + 1.5 * x); }
                    else { id = 3; x = -1.0 / x; }
                }
            }
            double z = x * x, w = z * z;
            double s1 = z * (aT[0] + w * (aT[2] + w * (aT[4] + w * (aT[6] + w * (aT[8] + w * aT[10])))));
            double s2 = w * (aT[1] + w * (aT[3] + w * (aT[5] + w * (aT[7] + w * aT[9]))));
            if (id < 0) return x - x * (s1 + s2);
            z = atanhi[id] - ((x * (s1 + s2) - atanlo[id]) - x);
            return hx < 0 ? -z : z;
        }

        /// <summary>V8 的 Math.atan2（fdlibm e_atan2）。</summary>
        public static double Atan2(double y, double x)
        {
            const double pi = 3.1415926535897931160E+00, piLo = 1.2246467991473531772E-16, tiny = 1.0e-300;
            int hx = unchecked((int)(BitConverter.DoubleToInt64Bits(x) >> 32));
            uint lx = unchecked((uint)BitConverter.DoubleToInt64Bits(x));
            int hy = unchecked((int)(BitConverter.DoubleToInt64Bits(y) >> 32));
            uint ly = unchecked((uint)BitConverter.DoubleToInt64Bits(y));
            int ix = hx & 0x7fffffff, iy = hy & 0x7fffffff;
            bool xNan = ix > 0x7ff00000 || (ix == 0x7ff00000 && lx != 0);
            bool yNan = iy > 0x7ff00000 || (iy == 0x7ff00000 && ly != 0);
            if (xNan || yNan) return x + y;
            if (((hx - 0x3ff00000) | unchecked((int)lx)) == 0) return Atan(y);
            int m = ((hy >> 31) & 1) | ((hx >> 30) & 2);
            if ((iy | unchecked((int)ly)) == 0)
            {
                switch (m)
                {
                    case 0:
                    case 1: return y;
                    case 2: return pi + tiny;
                    default: return -pi - tiny;
                }
            }
            if ((ix | unchecked((int)lx)) == 0) return hy < 0 ? -pi / 2 - tiny : pi / 2 + tiny;
            if (ix == 0x7ff00000)
            {
                if (iy == 0x7ff00000)
                {
                    switch (m)
                    {
                        case 0: return pi / 4;
                        case 1: return 3 * pi / 4;
                        case 2: return -pi / 4;
                        default: return -3 * pi / 4;
                    }
                }
                switch (m)
                {
                    case 0: return 0.0;
                    case 1: return pi;
                    case 2: return -0.0;
                    default: return -pi;
                }
            }
            if (iy == 0x7ff00000) return hy < 0 ? -pi / 2 - tiny : pi / 2 + tiny;
            int k = (iy - ix) >> 20;
            double z;
            if (k > 60) z = pi / 2 + tiny;
            else if (hx < 0 && k < -60) z = 0.0;
            else z = Atan(Math.Abs(y / x));
            switch (m)
            {
                case 0: return z;
                case 1: return -z;
                case 2: return pi - (z - piLo);
                default: return (z - piLo) - pi;
            }
        }

        /// <summary>
        /// V8 的 Math.cbrt（fdlibm cbrt / FreeBSD msun，Bruce D. Evans 版）：
        /// 与 .NET 的 Math.Cbrt 在末位不同（已用 sphere 采样第一例验证：0x…b3 vs 0x…b2）。
        /// shapes.js 的球体半径 / 随机位置都用它，逐位对拍必须走这一份。
        /// </summary>
        public static double Cbrt(double x)
        {
            const uint B1 = 715094163u, B2 = 696219795u;
            const double P0 = 1.87595182427177009643, P1 = -1.88497979543377169875, P2 = 1.621429720105354466140,
                P3 = -0.758397934778766047437, P4 = 0.145996192886612446982;
            long bits = BitConverter.DoubleToInt64Bits(x);
            uint hi = unchecked((uint)(bits >> 32)), lo = unchecked((uint)bits);
            uint sign = hi & 0x80000000u;   // sign = sign(x)
            uint hx = hi ^ sign;
            if (hx >= 0x7ff00000u) return x + x;   // cbrt(NaN, INF) 是它自己
            double t;
            if (hx < 0x00100000u)          // 0 或次正规？
            {
                if ((hx | lo) == 0) return x;   // cbrt(0) 是它自己
                t = WordsToDouble(0x43500000u, 0);   // t = 2^54
                t *= x;
                uint th = unchecked((uint)(BitConverter.DoubleToInt64Bits(t) >> 32));
                t = WordsToDouble(sign | ((th & 0x7fffffffu) / 3 + B2), 0);
            }
            else t = WordsToDouble(sign | (hx / 3 + B1), 0);
            // 23 位近似
            double r = (t * t) * (t / x);
            t = t * ((P0 + r * (P1 + r * P2)) + ((r * r) * r) * (P3 + r * P4));
            // 朝远离零的方向舍到 23 位
            ulong ub = unchecked((ulong)BitConverter.DoubleToInt64Bits(t));
            ub = (ub + 0x80000000UL) & 0xffffffffc0000000UL;
            t = BitConverter.Int64BitsToDouble(unchecked((long)ub));
            // 一步 Newton 到 53 位
            double s = t * t;          // 精确
            r = x / s;
            double w = t + t;          // 精确
            r = (r - t) / (w + r);
            return t + t * r;
        }

        /// <summary>V8 的 Math.asin（fdlibm e_asin / FreeBSD msun）。</summary>
        public static double Asin(double x)
        {
            const double one = 1.0, huge = 1.0e300;
            const double pio2_hi = 1.57079632679489655800e+00, pio2_lo = 6.12323399573676603587e-17;
            const double pio4_hi = 7.85398163397448278999e-01;
            const double pS0 = 1.66666666666666657415e-01, pS1 = -3.25565818622400915405e-01,
                pS2 = 2.01212532134862925881e-01, pS3 = -4.00555345006794114027e-02,
                pS4 = 7.91534994289814532176e-04, pS5 = 3.47933107596021167570e-05,
                qS1 = -2.40339491173441421878e+00, qS2 = 2.02094576023350569471e+00,
                qS3 = -6.88283971605453293030e-01, qS4 = 7.70381505559019352791e-02;
            int hx = unchecked((int)(BitConverter.DoubleToInt64Bits(x) >> 32));
            uint lx = unchecked((uint)BitConverter.DoubleToInt64Bits(x));
            int ix = hx & 0x7fffffff;
            if (ix >= 0x3ff00000)   // |x| >= 1
            {
                if (((ix - 0x3ff00000) | unchecked((int)lx)) == 0)
                    return x * pio2_hi + x * pio2_lo;   // asin(±1)
                return (x - x) / (x - x);               // NaN
            }
            double t = 0, w, p, q, c, r, s;
            if (ix < 0x3fe00000)    // |x| < 0.5
            {
                if (ix < 0x3e500000)   // |x| < 2^-26
                {
                    if (huge + x > one) return x;
                }
                t = x * x;
                p = t * (pS0 + t * (pS1 + t * (pS2 + t * (pS3 + t * (pS4 + t * pS5)))));
                q = one + t * (qS1 + t * (qS2 + t * (qS3 + t * qS4)));
                w = p / q;
                return x + x * w;
            }
            // 1 > |x| >= 0.5
            w = one - Math.Abs(x);
            t = w * 0.5;
            p = t * (pS0 + t * (pS1 + t * (pS2 + t * (pS3 + t * (pS4 + t * pS5)))));
            q = one + t * (qS1 + t * (qS2 + t * (qS3 + t * qS4)));
            s = Math.Sqrt(t);
            if (ix >= 0x3fef3333)   // |x| > 0.975
            {
                w = p / q;
                t = pio2_hi - (2.0 * (s + s * w) - pio2_lo);
            }
            else
            {
                w = s;
                w = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(w) & unchecked((long)0xffffffff00000000UL));
                c = (t - w * w) / (s + w);
                r = p / q;
                p = 2.0 * s * r - (pio2_lo - 2.0 * c);
                q = pio4_hi - 2.0 * w;
                t = pio4_hi - (p - q);
            }
            return hx > 0 ? t : -t;
        }
    }
}
