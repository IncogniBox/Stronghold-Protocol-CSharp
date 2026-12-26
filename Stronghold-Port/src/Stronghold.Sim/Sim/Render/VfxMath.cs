// Stronghold.Sim / Render/VfxMath.cs
//
// 逐行移植自 public/js/render/vfx/math.js：官方战斗特效用的小型 3D 数学（Unity 约定：左手系、四元数 (x,y,z,w)、
// 欧拉角按 Quaternion.Euler（先 Z 再 X 再 Y：q = qy·qx·qz）、TRS = T·R·S；矩阵是列主序）。
// 坐标系：特效在战斗 Unity 系（x=列−10, y=行−9, z=−高度），棋盘系是 projection.js 的 (x=列, y=行, z=高度)。
// 纯数学，逐粒子辅助函数不分配（写进 out）。矩阵按 JS 的 Float32Array 语义存 float（每次写入都舍入到 32 位）。
using System;

namespace Stronghold.Sim
{
    public static class VfxMath
    {
        public const double DEG = Math.PI / 180;

        /// <summary>Unity 系原点在棋盘上的列 / 行（projection.js OFFICIAL.center）。</summary>
        public static readonly double[] UNITY_ORIGIN = { 10, 9 };

        /// <summary>Unity 战斗系 → 棋盘系。</summary>
        public static double[] UnityToBoard(double x, double y, double z, double[] outp = null)
        {
            var o = outp ?? new double[3];
            o[0] = x + UNITY_ORIGIN[0]; o[1] = y + UNITY_ORIGIN[1]; o[2] = -z;
            return o;
        }

        /// <summary>棋盘系 → Unity 战斗系。</summary>
        public static double[] BoardToUnity(double x, double y, double z, double[] outp = null)
        {
            var o = outp ?? new double[3];
            o[0] = x - UNITY_ORIGIN[0]; o[1] = y - UNITY_ORIGIN[1]; o[2] = -z;
            return o;
        }

        // ---- 四元数 ------------------------------------------------------------------------------------------

        public static double[] Quat(double x = 0, double y = 0, double z = 0, double w = 1) => new[] { x, y, z, w };

        /// <summary>a · b（先应用 b，再应用 a）。</summary>
        public static double[] QuatMul(double[] a, double[] b, double[] outp = null)
        {
            var o = outp ?? new double[4];
            double ax = a[0], ay = a[1], az = a[2], aw = a[3], bx = b[0], by = b[1], bz = b[2], bw = b[3];
            o[0] = aw * bx + ax * bw + ay * bz - az * by;
            o[1] = aw * by - ax * bz + ay * bw + az * bx;
            o[2] = aw * bz + ax * by - ay * bx + az * bw;
            o[3] = aw * bw - ax * bx - ay * by - az * bz;
            return o;
        }

        public static double[] QuatNormalize(double[] q, double[] outp = null)
        {
            var o = outp ?? q;
            double l = FxMath.Hypot(q[0], q[1], q[2], q[3]);
            if (l == 0) l = 1;
            o[0] = q[0] / l; o[1] = q[1] / l; o[2] = q[2] / l; o[3] = q[3] / l;
            return o;
        }

        /// <summary>Unity 的 Quaternion.Euler(x, y, z)（度）：先绕 Z、再绕 X、再绕 Y。</summary>
        public static double[] QuatEuler(double x, double y, double z, double[] outp = null)
        {
            var o = outp ?? new double[4];
            double hx = x * DEG / 2, hy = y * DEG / 2, hz = z * DEG / 2;
            // Node(V8) 的 Math.sin/cos = fdlibm；.NET 的 Math.Sin/Cos 偶尔差 1 ulp，所以走 DetMath
            double cx = DetMath.Cos(hx), sx = DetMath.Sin(hx), cy = DetMath.Cos(hy), sy = DetMath.Sin(hy),
                cz = DetMath.Cos(hz), sz = DetMath.Sin(hz);
            // qy · qx · qz
            o[0] = cy * sx * cz + sy * cx * sz;
            o[1] = sy * cx * cz - cy * sx * sz;
            o[2] = cy * cx * sz - sy * sx * cz;
            o[3] = cy * cx * cz + sy * sx * sz;
            return o;
        }

        /// <summary>绕单位轴转 rad 弧度。</summary>
        public static double[] QuatAxis(double ax, double ay, double az, double rad, double[] outp = null)
        {
            var o = outp ?? new double[4];
            double s = Math.Sin(rad / 2);
            o[0] = ax * s; o[1] = ay * s; o[2] = az * s; o[3] = Math.Cos(rad / 2);
            return o;
        }

        /// <summary>用单位四元数旋转向量。</summary>
        public static double[] QuatRotate(double[] q, double[] v, double[] outp = null)
        {
            var o = outp ?? new double[3];
            double x = v[0], y = v[1], z = v[2], qx = q[0], qy = q[1], qz = q[2], qw = q[3];
            // t = 2 · cross(q.xyz, v); v' = v + w·t + cross(q.xyz, t)
            double tx = 2 * (qy * z - qz * y), ty = 2 * (qz * x - qx * z), tz = 2 * (qx * y - qy * x);
            o[0] = x + qw * tx + (qy * tz - qz * ty);
            o[1] = y + qw * ty + (qz * tx - qx * tz);
            o[2] = z + qw * tz + (qx * ty - qy * tx);
            return o;
        }

        // ---- 4×4 矩阵（列主序，float 存储） -----------------------------------------------------------------

        public static float[] Mat4() { var m = new float[16]; m[0] = m[5] = m[10] = m[15] = 1; return m; }

        public static float[] Mat4Identity(float[] m)
        {
            Array.Clear(m, 0, 16);
            m[0] = m[5] = m[10] = m[15] = 1;
            return m;
        }

        /// <summary>T(p) · R(q) · S(s)。</summary>
        public static float[] Mat4Trs(double[] p, double[] q, double[] s, float[] outp = null)
        {
            var o = outp ?? Mat4();
            double x = q[0], y = q[1], z = q[2], w = q[3];
            double x2 = x + x, y2 = y + y, z2 = z + z;
            double xx = x * x2, xy = x * y2, xz = x * z2, yy = y * y2, yz = y * z2, zz = z * z2,
                wx = w * x2, wy = w * y2, wz = w * z2;
            double sx = s[0], sy = s[1], sz = s[2];
            o[0] = (float)((1 - (yy + zz)) * sx); o[1] = (float)((xy + wz) * sx);
            o[2] = (float)((xz - wy) * sx); o[3] = 0;
            o[4] = (float)((xy - wz) * sy); o[5] = (float)((1 - (xx + zz)) * sy);
            o[6] = (float)((yz + wx) * sy); o[7] = 0;
            o[8] = (float)((xz + wy) * sz); o[9] = (float)((yz - wx) * sz);
            o[10] = (float)((1 - (xx + yy)) * sz); o[11] = 0;
            o[12] = (float)p[0]; o[13] = (float)p[1]; o[14] = (float)p[2]; o[15] = 1;
            return o;
        }

        /// <summary>a · b（out 可以与 a / b 相同，语义同 JS：逐列读 b 再写 out）。</summary>
        public static float[] Mat4Mul(float[] a, float[] b, float[] outp = null)
        {
            var o = outp ?? Mat4();
            double a00 = a[0], a01 = a[1], a02 = a[2], a03 = a[3], a10 = a[4], a11 = a[5], a12 = a[6], a13 = a[7];
            double a20 = a[8], a21 = a[9], a22 = a[10], a23 = a[11], a30 = a[12], a31 = a[13], a32 = a[14], a33 = a[15];
            for (int c = 0; c < 4; c++)
            {
                double b0 = b[c * 4], b1 = b[c * 4 + 1], b2 = b[c * 4 + 2], b3 = b[c * 4 + 3];
                o[c * 4] = (float)(a00 * b0 + a10 * b1 + a20 * b2 + a30 * b3);
                o[c * 4 + 1] = (float)(a01 * b0 + a11 * b1 + a21 * b2 + a31 * b3);
                o[c * 4 + 2] = (float)(a02 * b0 + a12 * b1 + a22 * b2 + a32 * b3);
                o[c * 4 + 3] = (float)(a03 * b0 + a13 * b1 + a23 * b2 + a33 * b3);
            }
            return o;
        }

        public static float[] Mat4Copy(float[] src, float[] outp)
        {
            Array.Copy(src, outp, 16);
            return outp;
        }

        /// <summary>仿射矩阵（旋转·缩放 + 平移）求逆；奇异时返回单位阵。</summary>
        public static float[] Mat4InvertAffine(float[] m, float[] outp = null)
        {
            var o = outp ?? Mat4();
            double a = m[0], b = m[1], c = m[2], d = m[4], e = m[5], f = m[6], g = m[8], h = m[9], i = m[10];
            double A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g;
            double det = a * A + b * B + c * C;
            if (!(Math.Abs(det) > 1e-12)) return Mat4Identity(o);
            double k = 1 / det;
            double r00 = A * k, r01 = -(b * i - c * h) * k, r02 = (b * f - c * e) * k;
            double r10 = B * k, r11 = (a * i - c * g) * k, r12 = -(a * f - c * d) * k;
            double r20 = C * k, r21 = -(a * h - b * g) * k, r22 = (a * e - b * d) * k;
            double tx = m[12], ty = m[13], tz = m[14];
            o[0] = (float)r00; o[1] = (float)r01; o[2] = (float)r02; o[3] = 0;
            o[4] = (float)r10; o[5] = (float)r11; o[6] = (float)r12; o[7] = 0;
            o[8] = (float)r20; o[9] = (float)r21; o[10] = (float)r22; o[11] = 0;
            o[12] = (float)-(r00 * tx + r10 * ty + r20 * tz);
            o[13] = (float)-(r01 * tx + r11 * ty + r21 * tz);
            o[14] = (float)-(r02 * tx + r12 * ty + r22 * tz);
            o[15] = 1;
            return o;
        }

        /// <summary>m · (x, y, z, 1)。</summary>
        public static double[] Mat4Point(float[] m, double x, double y, double z, double[] outp, int o = 0)
        {
            outp[o] = m[0] * x + m[4] * y + m[8] * z + m[12];
            outp[o + 1] = m[1] * x + m[5] * y + m[9] * z + m[13];
            outp[o + 2] = m[2] * x + m[6] * y + m[10] * z + m[14];
            return outp;
        }

        /// <summary>m · (x, y, z, 0)。</summary>
        public static double[] Mat4Dir(float[] m, double x, double y, double z, double[] outp, int o = 0)
        {
            outp[o] = m[0] * x + m[4] * y + m[8] * z;
            outp[o + 1] = m[1] * x + m[5] * y + m[9] * z;
            outp[o + 2] = m[2] * x + m[6] * y + m[10] * z;
            return outp;
        }

        /// <summary>每个基向量的缩放（lossy scale）；镜像基（行列式为负）把符号留在 x 上。</summary>
        public static double[] Mat4Scale(float[] m, double[] outp = null)
        {
            var o = outp ?? new double[] { 1, 1, 1 };
            o[0] = FxMath.Hypot(m[0], m[1], m[2]);
            o[1] = FxMath.Hypot(m[4], m[5], m[6]);
            o[2] = FxMath.Hypot(m[8], m[9], m[10]);
            double det = m[0] * (m[5] * m[10] - m[6] * m[9]) - m[4] * (m[1] * m[10] - m[2] * m[9])
                + m[8] * (m[1] * m[6] - m[2] * m[5]);
            if (det < 0) o[0] = -o[0];
            return o;
        }

        /// <summary>仿射矩阵的旋转（去掉缩放），返回四元数。</summary>
        public static double[] Mat4Rotation(float[] m, double[] outp = null)
        {
            var s = Mat4Scale(m, _s3);
            // JS 的 `s[0] || 1`：0 / NaN 都回落 1
            double sx = s[0] == 0 || double.IsNaN(s[0]) ? 1 : s[0];
            double sy = s[1] == 0 || double.IsNaN(s[1]) ? 1 : s[1];
            double sz = s[2] == 0 || double.IsNaN(s[2]) ? 1 : s[2];
            double m00 = m[0] / sx, m01 = m[1] / sx, m02 = m[2] / sx;
            double m10 = m[4] / sy, m11 = m[5] / sy, m12 = m[6] / sy;
            double m20 = m[8] / sz, m21 = m[9] / sz, m22 = m[10] / sz;
            var o = outp ?? new double[4];
            double tr = m00 + m11 + m22;
            if (tr > 0)
            {
                double k = 0.5 / Math.Sqrt(tr + 1);
                o[3] = 0.25 / k; o[0] = (m12 - m21) * k; o[1] = (m20 - m02) * k; o[2] = (m01 - m10) * k;
            }
            else if (m00 > m11 && m00 > m22)
            {
                double k = 2 * Math.Sqrt(1 + m00 - m11 - m22);
                o[3] = (m12 - m21) / k; o[0] = 0.25 * k; o[1] = (m10 + m01) / k; o[2] = (m20 + m02) / k;
            }
            else if (m11 > m22)
            {
                double k = 2 * Math.Sqrt(1 + m11 - m00 - m22);
                o[3] = (m20 - m02) / k; o[0] = (m10 + m01) / k; o[1] = 0.25 * k; o[2] = (m21 + m12) / k;
            }
            else
            {
                double k = 2 * Math.Sqrt(1 + m22 - m00 - m11);
                o[3] = (m01 - m10) / k; o[0] = (m20 + m02) / k; o[1] = (m21 + m12) / k; o[2] = 0.25 * k;
            }
            return QuatNormalize(o);
        }

        static readonly double[] _s3 = { 1, 1, 1 };

        // ---- 向量 --------------------------------------------------------------------------------------------

        public static double VLen(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z);

        public static double[] Normalize3(double[] v, int o = 0)
        {
            double l = Math.Sqrt(v[o] * v[o] + v[o + 1] * v[o + 1] + v[o + 2] * v[o + 2]);
            if (l > 1e-12) { v[o] /= l; v[o + 1] /= l; v[o + 2] /= l; }
            return v;
        }

        public static double[] Cross3(double ax, double ay, double az, double bx, double by, double bz,
            double[] outp, int o = 0)
        {
            outp[o] = ay * bz - az * by; outp[o + 1] = az * bx - ax * bz; outp[o + 2] = ax * by - ay * bx;
            return outp;
        }
    }
}
