// Stronghold.Sim / Render/VfxGeom.cs
//
// 逐行移植自 public/js/render/vfx/geom.js：官方战斗特效的每帧几何（DESIGN §35.6）——粒子写成实例化四边形 /
// 实例化网格、粒子 trail / ribbon、TrailRenderer、LineRenderer、MeshRenderer 与蒙皮网格的 CPU 三角形。
// 全部写进这一帧的共享缓冲（FrameData，按 JS Float32Array 语义存 float）；render/vfx/gl.js 上传这些缓冲并
// 按区间绘制（Unity 侧由渲染器取代）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一个自定义顶点流（名字与浮点数个数）。</summary>
    public sealed class PsStream
    {
        public string name;
        public int n;
    }

    /// <summary>可增长的一帧缓冲（四边形 / 网格 / 顶点条 / 索引）。</summary>
    public sealed class FrameData
    {
        public const int QUAD_STRIDE = 27;   // center 3, ax 3, ay 3, color 4, uvr 4, t0 2, t1 4, t2 4
        public const int MESH_STRIDE = 30;   // center 3, m0 3, m1 3, m2 3, color 4, uvr 4, t0 2, t1 4, t2 4
        public const int STRIP_STRIDE = 12;  // pos 3, uv 2, color 4, normal 3

        public float[] quad = new float[QUAD_STRIDE * 1024];
        public int nq;
        public float[] mesh = new float[MESH_STRIDE * 256];
        public int nm;
        public float[] strip = new float[STRIP_STRIDE * 4096];
        public int ns;
        public uint[] index = new uint[8192];
        public int ni;

        public void Reset() { nq = 0; nm = 0; ns = 0; ni = 0; }

        public int Quads(int n)
        {
            int need = (nq + n) * QUAD_STRIDE;
            if (need > quad.Length)
            {
                var a = new float[Math.Max(need, quad.Length * 2)];
                Array.Copy(quad, a, nq * QUAD_STRIDE);
                quad = a;
            }
            int o = nq; nq += n; return o;
        }

        public int Meshes(int n)
        {
            int need = (nm + n) * MESH_STRIDE;
            if (need > mesh.Length)
            {
                var a = new float[Math.Max(need, mesh.Length * 2)];
                Array.Copy(mesh, a, nm * MESH_STRIDE);
                mesh = a;
            }
            int o = nm; nm += n; return o;
        }

        public int Verts(int n)
        {
            int need = (ns + n) * STRIP_STRIDE;
            if (need > strip.Length)
            {
                var a = new float[Math.Max(need, strip.Length * 2)];
                Array.Copy(strip, a, ns * STRIP_STRIDE);
                strip = a;
            }
            int o = ns; ns += n; return o;
        }

        public int Indices(int n)
        {
            int need = ni + n;
            if (need > index.Length)
            {
                var a = new uint[Math.Max(need, index.Length * 2)];
                Array.Copy(index, a, ni);
                index = a;
            }
            int o = ni; ni += n; return o;
        }
    }

    /// <summary>一帧的相机（Unity 战斗空间）：右 / 上 / 前（单位）与位置；tanHalf：fov/2 的正切。</summary>
    public sealed class CamBasis
    {
        public double[] right, up, fwd, pos;
        public double h, tanHalf;
    }

    /// <summary>一个系统的渲染器信息（effect.js 编译出来的 r）。</summary>
    public sealed class PsRenderer
    {
        public string mode, align;
        public bool enabled = true;
        public int sortMode;
        public double fudge, order, layer;
        public double[] pivot, flip, tint;
        public double lengthScale = 1, velocityScale, cameraVelocityScale;
        public double maxSize, minSize;
        public List<PsStream> streams;
        public bool hasMeshData;
        public double[] rot;
        public string mesh;
        public List<object> mats;
    }

    /// <summary>buildSkinned 用的网格数据（蒙皮文件）。</summary>
    public sealed class PsMeshData
    {
        public double[] positions, normals, uv0, colors, boneWeights, boneIndices;
        public List<double[]> bindPoses;
        public List<int[]> submeshes;
        /// <summary>flatZ 的缓存（是否平铺在 XY 平面）。</summary>
        public bool? flat;
    }

    /// <summary>ribbon 的选项。</summary>
    public sealed class RibbonOpts
    {
        public int texMode;
        public CamBasis cam;
        public double[] alignZ;
    }

    /// <summary>写入一帧缓冲的索引区间结果。</summary>
    public sealed class GeomRange
    {
        public string kind;
        public int first, count;
    }

    public static class VfxGeom
    {
        /// <summary>billboard 的 roll 符号：−1 = 正角在屏幕上顺时针（Unity，§35.5，假设）。</summary>
        public const int ROLL_SIGN = -1;

        static readonly double[] _c4 = { 1, 1, 1, 1 }, _d4 = { 1, 1, 1, 1 }, _e4 = { 1, 1, 1, 1 };
        static readonly double[] _p = { 0, 0, 0 }, _q = { 0, 0, 0, 1 }, _v = { 0, 0, 0 }, _w = { 0, 0, 0 };
        static readonly double[] _ax = { 0, 0, 0 }, _ay = { 0, 0, 0 }, _az = { 0, 0, 0 };
        static readonly double[] _uvr = { 0, 0, 1, 1 };
        static readonly double[] _sm = { 1, 1, 1 };
        static readonly float[] _s = new float[16];
        static float[] _ribDist = new float[256];
        static float[] _trailPts = new float[75];
        static float[] _skin = new float[16 * 32];
        static readonly List<int> _idx = new List<int>();

        static readonly Dictionary<string, int> STREAM_SIZE = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["UV"] = 2, ["UV2"] = 2, ["UV3"] = 2, ["UV4"] = 2, ["AnimBlend"] = 1, ["AnimFrame"] = 1, ["Center"] = 3,
            ["VertexID"] = 1, ["SizeX"] = 1, ["SizeXY"] = 2, ["SizeXYZ"] = 3, ["Rotation"] = 1, ["Rotation3D"] = 3,
            ["RotationSpeed"] = 1, ["RotationSpeed3D"] = 3, ["Velocity"] = 3, ["Speed"] = 1, ["AgePercent"] = 1,
            ["InvStartLifetime"] = 1, ["StableRandomX"] = 1, ["StableRandomXY"] = 2, ["StableRandomXYZ"] = 3,
            ["StableRandomXYZW"] = 4, ["VaryingRandomX"] = 1, ["VaryingRandomXY"] = 2, ["VaryingRandomXYZ"] = 3,
            ["VaryingRandomXYZW"] = 4, ["Custom1X"] = 1, ["Custom1XY"] = 2, ["Custom1XYZ"] = 3, ["Custom1XYZW"] = 4,
            ["Custom2X"] = 1, ["Custom2XY"] = 2, ["Custom2XYZ"] = 3, ["Custom2XYZW"] = 4, ["NoiseSumX"] = 1,
            ["NoiseSumXY"] = 2, ["NoiseSumXYZ"] = 3, ["NoiseImpulseX"] = 1, ["NoiseImpulseXY"] = 2,
            ["NoiseImpulseXYZ"] = 3, ["MeshIndex"] = 1, ["ParticleIndex"] = 1, ["ColorPackedAsTwoFloats"] = 2,
        };

        static readonly HashSet<string> DEDICATED = new HashSet<string> { "Position", "Normal", "Tangent", "Color" };

        /// <summary>相机的基（tilt 度、Unity 位置、视口高、fovY 弧度）。</summary>
        public static CamBasis CameraBasis(double tiltDeg, double[] posUnity, double viewportH, double fovYRad)
        {
            double t = tiltDeg * Math.PI / 180, s = DetMath.Sin(t), c = DetMath.Cos(t);
            return new CamBasis
            {
                right = new double[] { 1, 0, 0 }, up = new double[] { 0, c, -s }, fwd = new double[] { 0, s, c },
                pos = posUnity, h = viewportH, tanHalf = Math.Tan(fovYRad / 2),
            };
        }

        /// <summary>渲染器的自定义顶点流布局：跳过第一个 UV 之后的 [{ name, n }]（没有则为 null）。</summary>
        public static List<PsStream> StreamLayout(Dictionary<string, object> psr)
        {
            if (psr == null) return null;
            if (!(psr.TryGetValue("m_UseCustomVertexStreams", out var use) && use is bool ub && ub)) return null;
            if (!(psr.TryGetValue("vertexStreams", out var vs) && vs is List<object> list)) return null;
            var rest = list.Where(s => s is string str && !DEDICATED.Contains(str)).Select(s => (string)s).ToList();
            int i = rest.IndexOf("UV");
            var mapped = i == 0 ? rest.Skip(1).ToList() : rest;
            var o = mapped.Select(name => new PsStream { name = name, n = STREAM_SIZE.TryGetValue(name, out var n) ? n : 1 }).ToList();
            return o.Count > 0 ? o : null;
        }

        static double C01(double v) => v > 1 ? 1 : v < 0 ? 0 : v;

        /// <summary>m · (x, y, z, 1) 写进 Float32Array 语义的缓冲。</summary>
        static void Mat4PointF(float[] m, double x, double y, double z, float[] outp, int o)
        {
            outp[o] = (float)(m[0] * x + m[4] * y + m[8] * z + m[12]);
            outp[o + 1] = (float)(m[1] * x + m[5] * y + m[9] * z + m[13]);
            outp[o + 2] = (float)(m[2] * x + m[6] * y + m[10] * z + m[14]);
        }

        static void PackStreams(PSys ps, int i, double t, List<PsStream> layout, float[] outp, int o, int frame)
        {
            int k = 0;
            void Put(double v) { if (k < 10) outp[o + k] = (float)v; k++; }
            var def = ps.def;
            uint s = ps.seed[i];
            foreach (var st in layout)
            {
                string nm = st.name;
                if (nm.StartsWith("Custom", StringComparison.Ordinal))
                {
                    var c = def.custom != null ? def.custom[nm[6] == '1' ? 0 : 1] : null;
                    int n = st.n;
                    if (c != null && c.mode == 1)
                        for (int j = 0; j < n; j++) Put(c.v[j].At(t, VfxRand.HashRand(s, VfxRand.RF.CUSTOM + j)));
                    else if (c != null && c.mode == 2)
                    {
                        c.c.At(t, VfxRand.HashRand(s, VfxRand.RF.CUSTOM), _e4);
                        for (int j = 0; j < n; j++) Put(_e4[j]);
                    }
                    else for (int j = 0; j < n; j++) Put(0);
                }
                else if (nm == "AgePercent") Put(t);
                else if (nm == "InvStartLifetime") Put(1 / Math.Max(1e-6, ps.life[i]));
                else if (nm.StartsWith("StableRandom", StringComparison.Ordinal)) for (int j = 0; j < st.n; j++) Put(VfxRand.HashRand(s, 60 + j));
                else if (nm.StartsWith("VaryingRandom", StringComparison.Ordinal)) for (int j = 0; j < st.n; j++) Put(VfxRand.HashRand(s ^ (uint)(frame & 0xffff), 70 + j));
                else if (nm == "AnimFrame") Put(frame);
                else if (nm == "Speed") Put(FxMath.Hypot(ps.tvx[i], ps.tvy[i], ps.tvz[i]));
                else if (nm == "Velocity") { Put(ps.tvx[i]); Put(ps.tvy[i]); Put(ps.tvz[i]); }
                else if (nm == "Center") { ps.WorldPos(i, _w); Put(_w[0]); Put(_w[1]); Put(_w[2]); }
                else if (nm == "Rotation") Put(ps.rz[i]);
                else for (int j = 0; j < st.n; j++) Put(0);
            }
            for (; k < 10; k++) outp[o + k] = 0;
        }

        /// <summary>粒子 i 的贴图帧 [u0, v0, du, dv]（已应用翻转）。</summary>
        static double[] SheetRect(PSys ps, int i, double t, double[] outp)
        {
            var U = ps.def.uv;
            uint s = ps.seed[i];
            double u0 = 0, v0 = 0, du = 1, dv = 1;
            if (U != null)
            {
                double x;
                if (U.timeMode == 2) x = (ps.age[i] * U.fps / U.frames) % 1;
                else if (U.timeMode == 1)
                {
                    double sp = FxMath.Hypot(ps.tvx[i], ps.tvy[i], ps.tvz[i]);
                    double[] r = U.speedRange;
                    x = Math.Min(1, Math.Max(0, (sp - r[0]) / ((r[1] - r[0]) == 0 ? 1 : (r[1] - r[0]))));
                }
                else x = ((t * U.cycles) % 1 + 1) % 1;
                double f = U.start.At(t, VfxRand.HashRand(s, VfxRand.RF.START_FRAME))
                    + U.over.At(x, VfxRand.HashRand(s, VfxRand.RF.FRAME));
                double frame = Math.Min(U.frames - 1, Math.Floor((((f % 1) + 1) % 1) * U.frames));
                double col, row;
                if (U.row)
                {
                    col = frame;
                    row = U.rowMode == 1 ? Math.Floor(VfxRand.HashRand(s, VfxRand.RF.ROW) * U.ty) : Math.Min(U.ty - 1, U.rowIndex);
                }
                else { col = frame % U.tx; row = Math.Floor(frame / U.tx); }
                du = 1.0 / U.tx; dv = 1.0 / U.ty;
                u0 = col * du; v0 = 1 - (row + 1) * dv;
                if (U.flipU > 0 && VfxRand.HashRand(s, VfxRand.RF.FLIP_U) < U.flipU) { u0 += du; du = -du; }
                if (U.flipV > 0 && VfxRand.HashRand(s, VfxRand.RF.FLIP_V) < U.flipV) { v0 += dv; dv = -dv; }
            }
            outp[0] = u0; outp[1] = v0; outp[2] = du; outp[3] = dv;
            return outp;
        }

        /// <summary>粒子 i 在归一化年龄 t 的颜色（start × over lifetime × by speed）。</summary>
        public static double[] ParticleColor(PSys ps, int i, double t, double[] outp)
        {
            var def = ps.def;
            outp[0] = ps.cr[i]; outp[1] = ps.cg[i]; outp[2] = ps.cb[i]; outp[3] = ps.ca[i];
            if (def.color != null)
            {
                def.color.At(t, VfxRand.HashRand(ps.seed[i], VfxRand.RF.COLOR_OL), _d4);
                outp[0] *= _d4[0]; outp[1] *= _d4[1]; outp[2] *= _d4[2]; outp[3] *= _d4[3];
            }
            if (def.colorBySpeed != null)
            {
                double sp = FxMath.Hypot(ps.tvx[i], ps.tvy[i], ps.tvz[i]);
                double[] r = def.colorBySpeed.range;
                def.colorBySpeed.c.At(Math.Min(1, Math.Max(0, (sp - r[0]) / ((r[1] - r[0]) == 0 ? 1 : (r[1] - r[0])))),
                    VfxRand.HashRand(ps.seed[i], VfxRand.RF.COLOR_SPEED), _d4);
                outp[0] *= _d4[0]; outp[1] *= _d4[1]; outp[2] *= _d4[2]; outp[3] *= _d4[3];
            }
            return outp;
        }

        /// <summary>粒子 i 在归一化年龄 t 的尺寸倍数 [x, y, z]（over lifetime、by speed）。</summary>
        static double[] SizeMul(PSys ps, int i, double t, double[] outp)
        {
            var def = ps.def;
            uint s = ps.seed[i];
            double x = 1, y = 1, z = 1;
            var S = def.size;
            if (S != null)
            {
                x = ps.sizeX.At(t, VfxRand.HashRand(s, VfxRand.RF.SIZE_OL));
                if (S.sep)
                {
                    y = S.y.At(t, VfxRand.HashRand(s, VfxRand.RF.SIZE_OL_Y));
                    z = S.z.At(t, VfxRand.HashRand(s, VfxRand.RF.SIZE_OL_Z));
                }
                else { y = x; z = x; }
            }
            var B = def.sizeBySpeed;
            if (B != null)
            {
                double sp = FxMath.Hypot(ps.tvx[i], ps.tvy[i], ps.tvz[i]);
                double[] r = B.range;
                double u = Math.Min(1, Math.Max(0, (sp - r[0]) / ((r[1] - r[0]) == 0 ? 1 : (r[1] - r[0]))));
                double bx = B.x.At(u, VfxRand.HashRand(s, VfxRand.RF.SIZE_SPEED));
                if (B.sep)
                {
                    x *= bx;
                    y *= B.y.At(u, VfxRand.HashRand(s, VfxRand.RF.SIZE_SPEED));
                    z *= B.z.At(u, VfxRand.HashRand(s, VfxRand.RF.SIZE_SPEED));
                }
                else { x *= bx; y *= bx; z *= bx; }
            }
            outp[0] = x; outp[1] = y; outp[2] = z;
            return outp;
        }

        /// <summary>绘制顺序（Unity m_SortMode）；返回数量（稳定排序，与 V8 的 Array.sort 一致）。</summary>
        static int SortOrder(PSys ps, int mode, CamBasis cam)
        {
            int n = ps.count;
            _idx.Clear();
            for (int i = 0; i < n; i++) _idx.Add(i);
            if (mode == 1)
            {
                var d = new double[n];
                for (int i = 0; i < n; i++)
                {
                    ps.WorldPos(i, _w);
                    double dx = _w[0] - cam.pos[0], dy = _w[1] - cam.pos[1], dz = _w[2] - cam.pos[2];
                    d[i] = dx * dx + dy * dy + dz * dz;
                }
                var sorted = Enumerable.Range(0, n).OrderBy(i => -d[i]).ToList();   // far first
                _idx.Clear(); _idx.AddRange(sorted);
            }
            else if (mode == 2) { var sorted = _idx.OrderBy(i => (double)ps.age[i]).ToList(); _idx.Clear(); _idx.AddRange(sorted); }
            else if (mode == 3) { var sorted = _idx.OrderBy(i => -(double)ps.age[i]).ToList(); _idx.Clear(); _idx.AddRange(sorted); }
            return n;
        }

        /// <summary>把系统 ps 的粒子写成四边形或网格实例；返回 { kind, first, count } 或 null。</summary>
        public static GeomRange BuildParticles(PSys ps, PsRenderer r, CamBasis cam, FrameData fd, int frameNo)
        {
            int n = ps.count;
            if (n == 0) return null;
            var def = ps.def;
            SortOrder(ps, r.sortMode, cam);
            bool mesh = r.mode == "mesh";
            if (mesh && !r.hasMeshData) return null;
            int first = mesh ? fd.Meshes(n) : fd.Quads(n);
            float[] buf = mesh ? fd.mesh : fd.quad;
            int stride = mesh ? FrameData.MESH_STRIDE : FrameData.QUAD_STRIDE;
            var m = ps.m;
            var R = cam.right; var U = cam.up; var F = cam.fwd;
            // 系统的世界轴（local 对齐）与镜像符号
            var lx = new[] { (double)m[0], m[1], m[2] };
            var ly = new[] { (double)m[4], m[5], m[6] };
            var lz = new[] { (double)m[8], m[9], m[10] };
            void Nl(double[] v) { double l = FxMath.Hypot(v[0], v[1], v[2]); if (l == 0) l = 1; v[0] /= l; v[1] /= l; v[2] /= l; }
            Nl(lx); Nl(ly); Nl(lz);
            int mirror = m[0] * ((double)m[5] * m[10] - (double)m[6] * m[9]) - m[4] * ((double)m[1] * m[10] - (double)m[2] * m[9])
                + m[8] * ((double)m[1] * m[6] - (double)m[2] * m[5]) < 0 ? -1 : 1;
            var pv = r.pivot;
            // 局部空间系统的尺寸按缩放模式现在的缩放画（psys.js sizeScale）
            double k0 = ps.SizeScale(0), k1 = ps.SizeScale(1), k2 = ps.SizeScale(2);
            int w = 0;
            for (int k = 0; k < n; k++)
            {
                int i = _idx[k];
                double t = ps.age[i] / ps.life[i];
                int o = (first + w) * stride;
                ps.WorldPos(i, _p);
                ParticleColor(ps, i, t, _c4);
                if (r.tint != null)
                {
                    _c4[0] *= r.tint[0]; _c4[1] *= r.tint[1]; _c4[2] *= r.tint[2]; _c4[3] *= r.tint[3];
                }
                _c4[0] = C01(_c4[0]); _c4[1] = C01(_c4[1]); _c4[2] = C01(_c4[2]); _c4[3] = C01(_c4[3]);
                SizeMul(ps, i, t, _sm);
                // 即使没开 size3D 也逐轴（节点缩放 (0.27, 4.2, 1) 画出长条）
                double sx = ps.sxArr[i] * k0 * _sm[0], sy = ps.syArr[i] * k1 * _sm[1], sz = ps.szArr[i] * k2 * _sm[2];
                uint s = ps.seed[i];
                double fx = r.flip != null && r.flip[0] > 0 && VfxRand.HashRand(s, VfxRand.RF.FLIP_X) < r.flip[0] ? -1 : 1;
                double fy = r.flip != null && r.flip[1] > 0 && VfxRand.HashRand(s, VfxRand.RF.FLIP_Y) < r.flip[1] ? -1 : 1;
                if (!mesh)
                {
                    // 屏幕尺寸钳制（视口高的比例，按粒子的深度）
                    if (r.maxSize > 0 || r.minSize > 0)
                    {
                        double dx = _p[0] - cam.pos[0], dy = _p[1] - cam.pos[1], dz = _p[2] - cam.pos[2];
                        double depth = Math.Max(0.05, dx * F[0] + dy * F[1] + dz * F[2]);
                        double view = 2 * depth * cam.tanHalf;
                        double big = Math.Max(sx, sy);
                        if (r.maxSize > 0 && big > r.maxSize * view) { double kk = r.maxSize * view / big; sx *= kk; sy *= kk; }
                        if (r.minSize > 0 && big < r.minSize * view && big > 0) { double kk = r.minSize * view / big; sx *= kk; sy *= kk; }
                    }
                    double ax0, ax1, ax2, ay0, ay1, ay2;
                    double cx = _p[0], cy = _p[1], cz = _p[2];
                    if (r.mode == "stretch")
                    {
                        // 沿速度、朝向相机；粒子是头部
                        double vx = ps.tvx[i], vy = ps.tvy[i], vz = ps.tvz[i];
                        if (def.space != 1) { VfxMath.Mat4Dir(m, vx, vy, vz, _v); vx = _v[0]; vy = _v[1]; vz = _v[2]; }
                        double sp = FxMath.Hypot(vx, vy, vz);
                        double len = sy * r.lengthScale + sp * r.velocityScale;
                        bool moving = sp > 1e-6;
                        double dx = moving ? vx / sp : R[0], dy = moving ? vy / sp : R[1], dz = moving ? vz / sp : R[2];
                        // 横向：垂直于方向与视线
                        double tx = _p[0] - cam.pos[0], ty = _p[1] - cam.pos[1], tz = _p[2] - cam.pos[2];
                        double wx = dy * tz - dz * ty, wy = dz * tx - dx * tz, wz = dx * ty - dy * tx;
                        double wl = FxMath.Hypot(wx, wy, wz);
                        if (wl == 0) wl = 1;
                        wx /= wl; wy /= wl; wz /= wl;
                        ax0 = dx * len; ax1 = dy * len; ax2 = dz * len;
                        ay0 = wx * sx; ay1 = wy * sx; ay2 = wz * sx;
                        cx -= dx * len / 2; cy -= dy * len / 2; cz -= dz * len / 2;
                        if (pv != null && (pv[0] != 0 || pv[1] != 0))
                        {
                            double pxo = pv[0] * sx, pyo = pv[1] * sy;
                            cx += wx * pxo + dx * pyo; cy += wy * pxo + dy * pyo; cz += wz * pxo + dz * pyo;
                        }
                    }
                    else
                    {
                        // 对齐帧（X, Y）
                        double X0, X1, X2, Y0, Y1, Y2;
                        string align = r.mode == "horizontal" ? "horizontal" : r.mode == "vertical" ? "vertical" : r.align;
                        if (align == "world") { X0 = 1; X1 = 0; X2 = 0; Y0 = 0; Y1 = 1; Y2 = 0; }
                        else if (align == "local" || align == "velocity") { X0 = lx[0]; X1 = lx[1]; X2 = lx[2]; Y0 = ly[0]; Y1 = ly[1]; Y2 = ly[2]; }
                        else if (align == "horizontal") { X0 = 1; X1 = 0; X2 = 0; Y0 = 0; Y1 = 0; Y2 = 1; }
                        else if (align == "facing" || align == "vertical")
                        {
                            double nx = _p[0] - cam.pos[0], ny = _p[1] - cam.pos[1], nz = _p[2] - cam.pos[2];
                            double nlen = FxMath.Hypot(nx, ny, nz);
                            if (nlen == 0) nlen = 1;
                            nx /= nlen; ny /= nlen; nz /= nlen;
                            double ux = align == "vertical" ? 0 : U[0], uy = align == "vertical" ? 1 : U[1], uz = align == "vertical" ? 0 : U[2];
                            // X = up × forward，Y = forward × X
                            X0 = uy * nz - uz * ny; X1 = uz * nx - ux * nz; X2 = ux * ny - uy * nx;
                            double xl = FxMath.Hypot(X0, X1, X2);
                            if (xl == 0) xl = 1;
                            X0 /= xl; X1 /= xl; X2 /= xl;
                            if (align == "vertical") { Y0 = 0; Y1 = 1; Y2 = 0; }
                            else { Y0 = ny * X2 - nz * X1; Y1 = nz * X0 - nx * X2; Y2 = nx * X1 - ny * X0; }
                        }
                        else { X0 = R[0]; X1 = R[1]; X2 = R[2]; Y0 = U[0]; Y1 = U[1]; Y2 = U[2]; }
                        // roll
                        double a = ROLL_SIGN * ps.rz[i] * mirror;
                        double ca = DetMath.Cos(a), sa = DetMath.Sin(a);
                        double rx0 = ca * X0 + sa * Y0, rx1 = ca * X1 + sa * Y1, rx2 = ca * X2 + sa * Y2;
                        double ry0 = -sa * X0 + ca * Y0, ry1 = -sa * X1 + ca * Y1, ry2 = -sa * X2 + ca * Y2;
                        double kx = sx * fx * mirror, ky = sy * fy;
                        ax0 = rx0 * kx; ax1 = rx1 * kx; ax2 = rx2 * kx;
                        ay0 = ry0 * ky; ay1 = ry1 * ky; ay2 = ry2 * ky;
                        if (pv != null && (pv[0] != 0 || pv[1] != 0))
                        {
                            cx += ax0 * pv[0] + ay0 * pv[1]; cy += ax1 * pv[0] + ay1 * pv[1]; cz += ax2 * pv[0] + ay2 * pv[1];
                        }
                    }
                    buf[o] = (float)cx; buf[o + 1] = (float)cy; buf[o + 2] = (float)cz;
                    buf[o + 3] = (float)ax0; buf[o + 4] = (float)ax1; buf[o + 5] = (float)ax2;
                    buf[o + 6] = (float)ay0; buf[o + 7] = (float)ay1; buf[o + 8] = (float)ay2;
                    var uvr = SheetRect(ps, i, t, _uvr);
                    buf[o + 9] = (float)_c4[0]; buf[o + 10] = (float)_c4[1]; buf[o + 11] = (float)_c4[2]; buf[o + 12] = (float)_c4[3];
                    buf[o + 13] = (float)uvr[0]; buf[o + 14] = (float)uvr[1]; buf[o + 15] = (float)uvr[2]; buf[o + 16] = (float)uvr[3];
                    if (r.streams != null) PackStreams(ps, i, t, r.streams, buf, o + 17, frameNo);
                    else for (int j = 17; j < 27; j++) buf[o + j] = 0;
                }
                else
                {
                    // 网格粒子：帧 · Euler(旋转) · 尺寸
                    double[] F0, F1, F2;
                    if (r.align == "world") { F0 = new double[] { 1, 0, 0 }; F1 = new double[] { 0, 1, 0 }; F2 = new double[] { 0, 0, 1 }; }
                    else if (r.align == "local") { F0 = lx; F1 = ly; F2 = lz; }
                    else if (r.align == "facing" || r.align == "velocity")
                    {
                        double zx, zy, zz;
                        if (r.align == "velocity")
                        {
                            double vx = ps.tvx[i], vy = ps.tvy[i], vz = ps.tvz[i];
                            if (def.space != 1) { VfxMath.Mat4Dir(m, vx, vy, vz, _v); vx = _v[0]; vy = _v[1]; vz = _v[2]; }
                            double l = FxMath.Hypot(vx, vy, vz);
                            if (l > 1e-6) { zx = vx / l; zy = vy / l; zz = vz / l; } else { zx = F[0]; zy = F[1]; zz = F[2]; }
                        }
                        else
                        {
                            zx = _p[0] - cam.pos[0]; zy = _p[1] - cam.pos[1]; zz = _p[2] - cam.pos[2];
                            double l = FxMath.Hypot(zx, zy, zz);
                            if (l == 0) l = 1;
                            zx /= l; zy /= l; zz /= l;
                        }
                        double ux = U[0], uy = U[1], uz = U[2];
                        double xx = uy * zz - uz * zy, xy = uz * zx - ux * zz, xz = ux * zy - uy * zx;
                        double xl = FxMath.Hypot(xx, xy, xz);
                        if (xl == 0) xl = 1;
                        xx /= xl; xy /= xl; xz /= xl;
                        F0 = new double[] { xx, xy, xz };
                        F2 = new double[] { zx, zy, zz };
                        F1 = new double[] { zy * xz - zz * xy, zz * xx - zx * xz, zx * xy - zy * xx };
                    }
                    else { F0 = R; F1 = U; F2 = F; }
                    const double DEGR = 180 / Math.PI;
                    VfxMath.QuatEuler(ps.rx[i] * DEGR, ps.ry[i] * DEGR, ps.rz[i] * DEGR, _q);
                    double qx = _q[0], qy = _q[1], qz = _q[2], qw = _q[3];
                    double r00 = 1 - 2 * (qy * qy + qz * qz), r10 = 2 * (qx * qy + qw * qz), r20 = 2 * (qx * qz - qw * qy);
                    double r01 = 2 * (qx * qy - qw * qz), r11 = 1 - 2 * (qx * qx + qz * qz), r21 = 2 * (qy * qz + qw * qx);
                    double r02 = 2 * (qx * qz + qw * qy), r12 = 2 * (qy * qz - qw * qx), r22 = 1 - 2 * (qx * qx + qy * qy);
                    for (int c = 0; c < 3; c++)
                    {
                        double a0 = c == 0 ? r00 : c == 1 ? r01 : r02;
                        double a1 = c == 0 ? r10 : c == 1 ? r11 : r12;
                        double a2 = c == 0 ? r20 : c == 1 ? r21 : r22;
                        double sc = c == 0 ? sx * fx * mirror : c == 1 ? sy * fy : sz;
                        var col = c == 0 ? _ax : c == 1 ? _ay : _az;
                        col[0] = (F0[0] * a0 + F1[0] * a1 + F2[0] * a2) * sc;
                        col[1] = (F0[1] * a0 + F1[1] * a1 + F2[1] * a2) * sc;
                        col[2] = (F0[2] * a0 + F1[2] * a1 + F2[2] * a2) * sc;
                    }
                    double cx = _p[0], cy = _p[1], cz = _p[2];
                    if (pv != null && (pv[0] != 0 || pv[1] != 0 || pv[2] != 0))
                    {
                        cx += _ax[0] * pv[0] + _ay[0] * pv[1] + _az[0] * pv[2];
                        cy += _ax[1] * pv[0] + _ay[1] * pv[1] + _az[1] * pv[2];
                        cz += _ax[2] * pv[0] + _ay[2] * pv[1] + _az[2] * pv[2];
                    }
                    buf[o] = (float)cx; buf[o + 1] = (float)cy; buf[o + 2] = (float)cz;
                    buf[o + 3] = (float)_ax[0]; buf[o + 4] = (float)_ax[1]; buf[o + 5] = (float)_ax[2];
                    buf[o + 6] = (float)_ay[0]; buf[o + 7] = (float)_ay[1]; buf[o + 8] = (float)_ay[2];
                    buf[o + 9] = (float)_az[0]; buf[o + 10] = (float)_az[1]; buf[o + 11] = (float)_az[2];
                    buf[o + 12] = (float)_c4[0]; buf[o + 13] = (float)_c4[1]; buf[o + 14] = (float)_c4[2]; buf[o + 15] = (float)_c4[3];
                    var uvr = SheetRect(ps, i, t, _uvr);
                    buf[o + 16] = (float)uvr[0]; buf[o + 17] = (float)uvr[1]; buf[o + 18] = (float)uvr[2]; buf[o + 19] = (float)uvr[3];
                    if (r.streams != null) PackStreams(ps, i, t, r.streams, buf, o + 20, frameNo);
                    else for (int j = 20; j < 30; j++) buf[o + j] = 0;
                }
                w++;
            }
            return new GeomRange { kind = mesh ? "mesh" : "quad", first = first, count = w };
        }

        /// <summary>一个 mesh 实例（MeshRenderer）：世界矩阵 m 与颜色 tint；返回实例序号。</summary>
        public static int BuildMeshInstance(float[] m, FrameData fd, double[] tint)
        {
            int first = fd.Meshes(1), o = first * FrameData.MESH_STRIDE;
            var b = fd.mesh;
            b[o] = m[12]; b[o + 1] = m[13]; b[o + 2] = m[14];
            b[o + 3] = m[0]; b[o + 4] = m[1]; b[o + 5] = m[2];
            b[o + 6] = m[4]; b[o + 7] = m[5]; b[o + 8] = m[6];
            b[o + 9] = m[8]; b[o + 10] = m[9]; b[o + 11] = m[10];
            b[o + 12] = (float)(tint != null ? tint[0] : 1); b[o + 13] = (float)(tint != null ? tint[1] : 1);
            b[o + 14] = (float)(tint != null ? tint[2] : 1); b[o + 15] = (float)(tint != null ? tint[3] : 1);
            b[o + 16] = 0; b[o + 17] = 0; b[o + 18] = 1; b[o + 19] = 1;
            for (int j = 20; j < 30; j++) b[o + j] = 0;
            return first;
        }

        /// <summary>
        /// 过点（世界）的朝向相机的 ribbon：pts = [x, y, z, …]（n 个点，头在前），宽度与颜色按点回调。
        /// 写顶点与索引；返回 { first（索引偏移）, count } 或 null。
        /// </summary>
        public static GeomRange BuildRibbon(float[] pts, int n, Func<int, double, double> widthAt,
            Action<int, double, double[]> colorAt, FrameData fd, RibbonOpts o)
        {
            if (n < 2) return null;
            if (_ribDist.Length < n) _ribDist = new float[n * 2];
            var dist = _ribDist;
            double total = 0;
            dist[0] = 0;
            for (int k = 1; k < n; k++)
            {
                double dx = pts[k * 3] - pts[k * 3 - 3], dy = pts[k * 3 + 1] - pts[k * 3 - 2], dz = pts[k * 3 + 2] - pts[k * 3 - 1];
                total += Math.Sqrt(dx * dx + dy * dy + dz * dz);
                dist[k] = (float)total;
            }
            if (!(total > 1e-6)) return null;
            int v0 = fd.Verts(n * 2);
            var b = fd.strip;
            var cam = o.cam;
            for (int k = 0; k < n; k++)
            {
                double u = dist[k] / total;
                int a = Math.Max(0, k - 1), c = Math.Min(n - 1, k + 1);
                double tx = pts[c * 3] - pts[a * 3], ty = pts[c * 3 + 1] - pts[a * 3 + 1], tz = pts[c * 3 + 2] - pts[a * 3 + 2];
                double tl = FxMath.Hypot(tx, ty, tz);
                if (tl == 0) tl = 1;
                tx /= tl; ty /= tl; tz /= tl;
                double vx, vy, vz;
                if (o.alignZ != null) { vx = o.alignZ[0]; vy = o.alignZ[1]; vz = o.alignZ[2]; }
                else
                {
                    vx = pts[k * 3] - cam.pos[0]; vy = pts[k * 3 + 1] - cam.pos[1]; vz = pts[k * 3 + 2] - cam.pos[2];
                }
                double wx = ty * vz - tz * vy, wy = tz * vx - tx * vz, wz = tx * vy - ty * vx;
                double wl = FxMath.Hypot(wx, wy, wz);
                if (wl == 0) wl = 1;
                wx /= wl; wy /= wl; wz /= wl;
                double hw = widthAt(k, u);
                colorAt(k, u, _c4);
                double uu = o.texMode == 1 ? dist[k] : u;   // Tile：每世界单位一次；Stretch：沿 trail 一次
                for (int side = 0; side < 2; side++)
                {
                    int off = (v0 + k * 2 + side) * FrameData.STRIP_STRIDE, sg = side != 0 ? -1 : 1;
                    b[off] = (float)(pts[k * 3] + wx * hw * sg);
                    b[off + 1] = (float)(pts[k * 3 + 1] + wy * hw * sg);
                    b[off + 2] = (float)(pts[k * 3 + 2] + wz * hw * sg);
                    b[off + 3] = (float)uu; b[off + 4] = side != 0 ? 0 : 1;
                    b[off + 5] = (float)C01(_c4[0]); b[off + 6] = (float)C01(_c4[1]);
                    b[off + 7] = (float)C01(_c4[2]); b[off + 8] = (float)C01(_c4[3]);
                    b[off + 9] = 0; b[off + 10] = 0; b[off + 11] = -1;
                }
            }
            int i0 = fd.Indices((n - 1) * 6);
            var I = fd.index;
            for (int k = 0; k < n - 1; k++)
            {
                int a = v0 + k * 2, j = i0 + k * 6;
                I[j] = (uint)a; I[j + 1] = (uint)(a + 1); I[j + 2] = (uint)(a + 2);
                I[j + 3] = (uint)(a + 1); I[j + 4] = (uint)(a + 3); I[j + 5] = (uint)(a + 2);
            }
            return new GeomRange { first = i0, count = (n - 1) * 6 };
        }

        /// <summary>系统 ps 的粒子 trail（TrailModule）：每颗有 trail 的粒子一条 ribbon（含死掉的孤立 trail）。</summary>
        public static GeomRange BuildParticleTrails(PSys ps, CamBasis cam, FrameData fd, double[] tint)
        {
            var def = ps.def;
            var tr = def.trail;
            if (tr == null || (ps.count == 0 && ps.orphans.Count == 0)) return null;
            int i0 = fd.ni;
            const int P = 24;
            if (_trailPts.Length < (P + 1) * 3) _trailPts = new float[(P + 1) * 3];
            var pts = _trailPts;
            var m = ps.m;
            void ToWorld(double x, double y, double z, int k)
            {
                if (tr.world || def.space == 1) { pts[k * 3] = (float)x; pts[k * 3 + 1] = (float)y; pts[k * 3 + 2] = (float)z; }
                else Mat4PointF(m, x, y, z, pts, k * 3);
            }
            if (tr.mode == 1)
            {
                // ribbon：按年龄穿过所有粒子的一条带（最老的在最后 = 尾）
                int n = ps.count;
                if (n >= 2)
                {
                    var order = Enumerable.Range(0, n).OrderBy(i => (double)ps.age[i]).ToList();
                    var rp = new float[n * 3];
                    for (int k = 0; k < n; k++)
                    {
                        ps.WorldPos(order[k], _w);
                        rp[k * 3] = (float)_w[0]; rp[k * 3 + 1] = (float)_w[1]; rp[k * 3 + 2] = (float)_w[2];
                    }
                    BuildRibbon(rp, n, (k, u) =>
                    {
                        int i = order[k]; double t = ps.age[i] / ps.life[i];
                        return (tr.sizeWidth ? ps.sxArr[i] * ps.SizeScale(0) * (ps.sizeX != null ? ps.sizeX.At(t, VfxRand.HashRand(ps.seed[i], VfxRand.RF.SIZE_OL)) : 1) : 1) * tr.width.At(u, 0.5) / 2;
                    }, (k, u, outp) =>
                    {
                        int i = order[k]; double t = ps.age[i] / ps.life[i];
                        if (tr.inheritColor) ParticleColor(ps, i, t, outp);
                        else { outp[0] = outp[1] = outp[2] = outp[3] = 1; }
                        tr.colorTrail.At(u, 0.5, _d4);
                        outp[0] *= _d4[0]; outp[1] *= _d4[1]; outp[2] *= _d4[2]; outp[3] *= _d4[3];
                        if (tint != null) { outp[0] *= tint[0]; outp[1] *= tint[1]; outp[2] *= tint[2]; outp[3] *= tint[3]; }
                    }, fd, new RibbonOpts { texMode = tr.textureMode, cam = cam });
                }
            }
            else
            {
                for (int i = 0; i < ps.count; i++)
                {
                    if (tr.ratio < 1 && VfxRand.HashRand(ps.seed[i], VfxRand.RF.TRAIL) >= tr.ratio) continue;
                    int len = ps.trailLen[i];
                    if (len == 0) continue;
                    double t = ps.age[i] / ps.life[i];
                    double life = Math.Max(1e-3, tr.life.At(t, VfxRand.HashRand(ps.seed[i], VfxRand.RF.TRAIL_LIFE)) * ps.life[i]);
                    // 头 = 粒子现在，然后是记录的点从新到旧，丢掉过期的
                    if (tr.world || def.space == 1) { ps.WorldPos(i, _w); pts[0] = (float)_w[0]; pts[1] = (float)_w[1]; pts[2] = (float)_w[2]; }
                    else ToWorld(ps.px[i], ps.py[i], ps.pz[i], 0);
                    int nn = 1;
                    int head = ps.trailHead[i], b = i * P * 4;
                    for (int k = 0; k < len; k++)
                    {
                        int o = b + ((head + P - 1 - k) % P) * 4;
                        if (ps.age[i] - ps.trailBuf[o + 3] > life) break;
                        ToWorld(ps.trailBuf[o], ps.trailBuf[o + 1], ps.trailBuf[o + 2], nn);
                        nn++;
                    }
                    if (nn < 2) continue;
                    double size = tr.sizeWidth ? ps.sxArr[i] * ps.SizeScale(0) * (ps.sizeX != null ? ps.sizeX.At(t, VfxRand.HashRand(ps.seed[i], VfxRand.RF.SIZE_OL)) : 1) : 1;
                    ParticleColor(ps, i, t, _e4);
                    var pc = tr.inheritColor ? new[] { _e4[0], _e4[1], _e4[2], _e4[3] } : new double[] { 1, 1, 1, 1 };
                    tr.colorLife.At(t, VfxRand.HashRand(ps.seed[i], VfxRand.RF.TRAIL_C), _d4);
                    pc[0] *= _d4[0]; pc[1] *= _d4[1]; pc[2] *= _d4[2]; pc[3] *= _d4[3];
                    if (tint != null) { pc[0] *= tint[0]; pc[1] *= tint[1]; pc[2] *= tint[2]; pc[3] *= tint[3]; }
                    BuildRibbon(pts, nn,
                        (k, u) => size * tr.width.At(u, VfxRand.HashRand(ps.seed[i], VfxRand.RF.TRAIL_W)) / 2,
                        (k, u, outp) =>
                        {
                            tr.colorTrail.At(u, 0.5, outp);
                            outp[0] *= pc[0]; outp[1] *= pc[1]; outp[2] *= pc[2]; outp[3] *= pc[3];
                        }, fd, new RibbonOpts { texMode = tr.textureMode, cam = cam });
                }
                // 孤立的 trail（dieWithParticles 关）淡出
                foreach (var ob in ps.orphans)
                {
                    int n = ob.n;
                    if (n < 2) continue;
                    var tp = new float[n * 3];
                    for (int k = 0; k < n; k++)
                    {
                        int o = (n - 1 - k) * 4;   // 新的在前
                        if (tr.world || def.space == 1) { tp[k * 3] = ob.pts[o]; tp[k * 3 + 1] = ob.pts[o + 1]; tp[k * 3 + 2] = ob.pts[o + 2]; }
                        else Mat4PointF(m, ob.pts[o], ob.pts[o + 1], ob.pts[o + 2], tp, k * 3);
                    }
                    double fade = Math.Max(0, 1 - ob.t / ob.life);
                    BuildRibbon(tp, n,
                        (k, u) => (tr.sizeWidth ? ob.sx : 1) * tr.width.At(u, 0.5) / 2 * fade,
                        (k, u, outp) =>
                        {
                            tr.colorTrail.At(u, 0.5, outp);
                            outp[0] *= ob.r; outp[1] *= ob.g; outp[2] *= ob.b; outp[3] *= ob.a * fade;
                            if (tint != null) { outp[0] *= tint[0]; outp[1] *= tint[1]; outp[2] *= tint[2]; outp[3] *= tint[3]; }
                        }, fd, new RibbonOpts { texMode = tr.textureMode, cam = cam });
                }
            }
            int count = fd.ni - i0;
            return count > 0 ? new GeomRange { first = i0, count = count } : null;
        }

        /// <summary>
        /// 蒙皮网格文件的每顶点骨骼影响数（§35.9 写 4 个；修好之前抽出的文件写客户端自己的数量）。
        /// 没有可用蒙皮时返回 0。
        /// </summary>
        public static int SkinStride(PsMeshData meshData)
        {
            var P = meshData?.positions;
            var BI = meshData?.boneIndices;
            var BP = meshData?.bindPoses;
            int nv = P != null ? (P.Length / 3) | 0 : 0;
            if (nv == 0 || BI == null || BP == null || BP.Count == 0) return 0;
            double k = (double)BI.Length / nv;
            return k == Math.Floor(k) && k >= 1 && k <= 4 ? (int)k : 0;
        }

        /// <summary>
        /// 蒙皮网格（CPU 蒙皮）：vertex = Σ w · (bone world · bind pose) · v，写成带索引的三角形。
        /// bones：骨骼世界矩阵（缺失的骨骼为 null → 单位阵），bind poses 行主序。
        /// </summary>
        public static GeomRange BuildSkinned(PsMeshData meshData, List<float[]> bones, int submesh, FrameData fd, double[] tint)
        {
            var P = meshData.positions; var N = meshData.normals; var UV = meshData.uv0; var C = meshData.colors;
            var BW = meshData.boneWeights; var BI = meshData.boneIndices; var BP = meshData.bindPoses;
            int nv = (P.Length / 3) | 0;
            int K = SkinStride(meshData);
            if (K == 0 || (BW != null && BW.Length != BI.Length)) return null;
            // 蒙皮矩阵 = 骨骼世界 · 绑定姿势（绑定姿势是行主序）
            if (_skin.Length < bones.Count * 16) _skin = new float[bones.Count * 16 + 16];
            var skin = _skin;
            for (int b = 0; b < bones.Count; b++)
            {
                var wm = bones[b]; var bp = b < BP.Count ? BP[b] : null;
                if (wm == null || bp == null)
                {
                    Array.Clear(skin, b * 16, 16);
                    skin[b * 16] = skin[b * 16 + 5] = skin[b * 16 + 10] = skin[b * 16 + 15] = 1;
                    continue;
                }
                // 行主序绑定姿势的列主序副本
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) _s[c * 4 + r] = (float)bp[r * 4 + c];
                for (int c = 0; c < 4; c++)
                    for (int r = 0; r < 4; r++)
                        skin[b * 16 + c * 4 + r] = wm[r] * _s[c * 4] + wm[4 + r] * _s[c * 4 + 1]
                            + wm[8 + r] * _s[c * 4 + 2] + wm[12 + r] * _s[c * 4 + 3];
            }
            int v0 = fd.Verts(nv);
            var bfr = fd.strip;
            for (int v = 0; v < nv; v++)
            {
                double x = 0, y = 0, z = 0, nx = 0, ny = 0, nz = 0;
                double px = P[v * 3], py = P[v * 3 + 1], pz = P[v * 3 + 2];
                for (int k = 0; k < K; k++)
                {
                    double w = BW != null ? BW[v * K + k] : (k == 0 ? 1 : 0);
                    if (!(w > 0)) continue;
                    int bi = (int)BI[v * K + k];
                    if (bi < 0 || bi >= bones.Count) continue;
                    int o = bi * 16;
                    x += w * (skin[o] * px + skin[o + 4] * py + skin[o + 8] * pz + skin[o + 12]);
                    y += w * (skin[o + 1] * px + skin[o + 5] * py + skin[o + 9] * pz + skin[o + 13]);
                    z += w * (skin[o + 2] * px + skin[o + 6] * py + skin[o + 10] * pz + skin[o + 14]);
                    if (N != null)
                    {
                        double qx = N[v * 3], qy = N[v * 3 + 1], qz = N[v * 3 + 2];
                        nx += w * (skin[o] * qx + skin[o + 4] * qy + skin[o + 8] * qz);
                        ny += w * (skin[o + 1] * qx + skin[o + 5] * qy + skin[o + 9] * qz);
                        nz += w * (skin[o + 2] * qx + skin[o + 6] * qy + skin[o + 10] * qz);
                    }
                }
                int off = (v0 + v) * FrameData.STRIP_STRIDE;
                bfr[off] = (float)x; bfr[off + 1] = (float)y; bfr[off + 2] = (float)z;
                bfr[off + 3] = (float)(UV != null ? UV[v * 2] : 0); bfr[off + 4] = (float)(UV != null ? UV[v * 2 + 1] : 0);
                double cr = C != null ? C[v * 4] : 1, cg = C != null ? C[v * 4 + 1] : 1;
                double cb = C != null ? C[v * 4 + 2] : 1, ca = C != null ? C[v * 4 + 3] : 1;
                bfr[off + 5] = (float)(cr * (tint != null ? tint[0] : 1)); bfr[off + 6] = (float)(cg * (tint != null ? tint[1] : 1));
                bfr[off + 7] = (float)(cb * (tint != null ? tint[2] : 1)); bfr[off + 8] = (float)(ca * (tint != null ? tint[3] : 1));
                bfr[off + 9] = (float)nx; bfr[off + 10] = (float)ny; bfr[off + 11] = (float)nz;
            }
            var tris = submesh < meshData.submeshes.Count ? meshData.submeshes[submesh] : null;
            if (tris == null) tris = new int[0];
            int i0 = fd.Indices(tris.Length);
            var I = fd.index;
            for (int k = 0; k < tris.Length; k++) I[i0 + k] = (uint)(v0 + tris[k]);
            return new GeomRange { first = i0, count = tris.Length };
        }

        /// <summary>LineRenderer 的世界坐标（点在世界或节点空间）写进 out（float 缓冲）；返回 n。</summary>
        public static int LinePoints(List<double[]> points, bool world, float[] m, bool loop, float[] outp)
        {
            int n = points.Count;
            int total = n + (loop && n > 2 ? 1 : 0);
            if (outp.Length < total * 3) return 0;
            for (int k = 0; k < total; k++)
            {
                var p = points[k % n];
                if (world) { outp[k * 3] = (float)p[0]; outp[k * 3 + 1] = (float)p[1]; outp[k * 3 + 2] = (float)p[2]; }
                else Mat4PointF(m, p[0], p[1], p[2], outp, k * 3);
            }
            return total;
        }
    }
}
