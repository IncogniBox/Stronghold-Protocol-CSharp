// Stronghold.Sim / Render/VfxShape.cs
//
// 逐行移植自 public/js/render/vfx/shapes.js：Unity ParticleSystem 的 ShapeModule（DESIGN §35.5）——
// 粒子在系统局部空间的出生点与初始方向。几何按 Unity：cone / hemisphere 沿局部 +Z 张开，circle / donut /
// rectangle 躺在局部 XY 平面，edge 沿局部 X，box 是单位立方体按 shape 自身 scale 缩放；结果再经 shape 的
// 自身变换（m_Position / m_Rotation 欧拉度 / m_Scale），最后叠加 randomDirectionAmount /
// sphericalDirectionAmount / randomPositionAmount。
// 用 FxMath.Cbrt（V8 的 Math.cbrt）；.NET 的 Math.Cbrt 在末位会差 1 ulp。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>采样上下文：系统时间 / 归一化年龄 / 粒子在 burst 中的序号与总数。</summary>
    public sealed class ShapeCtx
    {
        public double time, tau;
        public int index, count;
    }

    /// <summary>采样结果（出生点 + 方向）。</summary>
    public sealed class ShapeOut
    {
        public double px, py, pz, dx, dy, dz;
    }

    /// <summary>mesh 形状用的网格数据（positions / normals 是扁平三元组；submeshes[0] 是三角形索引）。</summary>
    public sealed class VfxMesh
    {
        public double[] positions;
        public double[] normals;
        /// <summary>纹理坐标（内置网格也带；抽出的网格文件里叫 uv0）。</summary>
        public double[] uv0;
        /// <summary>顶点色：0…1（抽出的文件可能写成 0…255 的字节，VfxLibrary.NormalizeMesh 归一化）。</summary>
        public double[] colors;
        public List<int[]> submeshes;
    }

    /// <summary>MeshRenderer 形式的网格引用解析结果（网格 + 相对系统的矩阵）。</summary>
    public sealed class VfxMeshResult
    {
        public VfxMesh data;
        public float[] matrix;
    }

    /// <summary>mesh 解析资源（JS 的 res.mesh / res.meshOf）。</summary>
    public sealed class VfxShapeRes
    {
        public Func<string, VfxMesh> mesh;
        public Func<Dictionary<string, object>, VfxMeshResult> meshOf;
    }

    public sealed class VfxShape
    {
        static readonly Dictionary<int, string> TYPE_BY_ID = new Dictionary<int, string>
        {
            [0] = "sphere", [1] = "sphere", [2] = "hemisphere", [3] = "hemisphere", [4] = "cone", [5] = "box",
            [6] = "mesh", [7] = "cone", [8] = "coneVolume", [9] = "coneVolume", [10] = "circle", [11] = "circle",
            [12] = "singleSidedEdge", [13] = "meshRenderer", [14] = "skinnedMeshRenderer", [15] = "boxShell",
            [16] = "boxEdge", [17] = "donut", [18] = "rectangle", [19] = "sprite", [20] = "spriteRenderer",
        };

        static readonly HashSet<int> SHELL_IDS = new HashSet<int> { 1, 3, 7, 9, 11 };

        static double Num(object v, double d) => v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : d;

        static double[] Vec3(object v, double[] d)
        {
            if (v is List<object> l && l.Count >= 3)
                return new[] { Num(l[0], d[0]), Num(l[1], d[1]), Num(l[2], d[2]) };
            return (double[])d.Clone();
        }

        /// <summary>MultiModeParameter（{ value, mode, spread, speed }）→ 0…1 的取位。</summary>
        sealed class MultiMode
        {
            public double value, spread;
            public int mode;
            public VfxCurves.MinMax speed;

            public MultiMode(object p, double value)
            {
                var o = p as Dictionary<string, object>;
                if (o == null) o = new Dictionary<string, object>(StringComparer.Ordinal) { ["value"] = Num(p, value) };
                this.value = Num(o.TryGetValue("value", out var v) ? v : null, value);
                mode = (int)Num(o.TryGetValue("mode", out var m) ? m : null, 0);
                spread = Math.Max(0, Num(o.TryGetValue("spread", out var sp) ? sp : null, 0));
                speed = new VfxCurves.MinMax(o.TryGetValue("speed", out var s) && s != null ? s : (object)1.0, 1);
            }

            public double Frac(double r, ShapeCtx ctx)
            {
                double u;
                switch (mode)
                {
                    case 1: u = ((ctx.time * speed.At(ctx.tau, 0)) % 1 + 1) % 1; break;
                    case 2:
                    {
                        double x = ((ctx.time * speed.At(ctx.tau, 0)) % 2 + 2) % 2;
                        u = x > 1 ? 2 - x : x;
                        break;
                    }
                    case 3: u = ctx.count > 0 ? (double)ctx.index / ctx.count : r; break;
                    default: u = r; break;
                }
                if (spread > 0) u = Math.Min(1, JsRound(u / spread) * spread);
                return u;
            }
        }

        /// <summary>JS 的 Math.round：floor(x + 0.5)。</summary>
        static double JsRound(double v) => Math.Floor(v + 0.5);

        readonly VfxShapeRes _res;
        readonly bool _identity;
        readonly float[] _matrix;
        VfxMesh _mesh;
        float[] _meshMatrix;
        readonly object _meshRef;
        float[] _tri;

        public bool on;
        public string type;
        public bool shell;
        public double thickness, angle, length, donutRadius, randomDirection, sphericalDirection, randomPosition, normalOffset;
        public int placement;
        public double[] boxThickness;
        MultiMode _radius, _arc;

        public VfxShape(Dictionary<string, object> m, VfxShapeRes res = null)
        {
            _res = res ?? new VfxShapeRes();
            on = m != null;
            double id = m != null && m.TryGetValue("type", out var tv) ? Num(tv, -1) : -1;
            string typeName = m != null && m.TryGetValue("typeName", out var tn) ? tn as string : null;
            int idInt = (int)id;
            type = !string.IsNullOrEmpty(typeName) ? typeName
                : TYPE_BY_ID.TryGetValue(idInt, out var t) ? t : "none";
            shell = SHELL_IDS.Contains(idInt);
            _radius = new MultiMode(m != null && m.TryGetValue("radius", out var rv) ? rv : null, 1);
            _arc = new MultiMode(m != null && m.TryGetValue("arc", out var av) ? av : null, 360);
            thickness = Math.Min(1, Math.Max(0, Num(m != null && m.TryGetValue("radiusThickness", out var th) ? th : null, 1)));
            if (shell) thickness = 0;
            angle = Math.Min(90, Math.Max(0, Num(m != null && m.TryGetValue("angle", out var an) ? an : null, 25))) * VfxMath.DEG;
            length = Num(m != null && m.TryGetValue("length", out var le) ? le : null, 5);
            boxThickness = Vec3(m != null && m.TryGetValue("boxThickness", out var bt) ? bt : null, new double[] { 0, 0, 0 });
            donutRadius = Num(m != null && m.TryGetValue("donutRadius", out var dr) ? dr : null, 0.2);
            randomDirection = Math.Min(1, Math.Max(0, Num(m != null && m.TryGetValue("randomDirectionAmount", out var rd) ? rd : null, 0)));
            sphericalDirection = Math.Min(1, Math.Max(0, Num(m != null && m.TryGetValue("sphericalDirectionAmount", out var sd) ? sd : null, 0)));
            randomPosition = Math.Max(0, Num(m != null && m.TryGetValue("randomPositionAmount", out var rp) ? rp : null, 0));
            placement = (int)Num(m != null && m.TryGetValue("placementMode", out var pm) ? pm : null, 0);
            normalOffset = Num(m != null && m.TryGetValue("m_MeshNormalOffset", out var no) ? no : null, 0);
            var pos = Vec3(m != null && m.TryGetValue("m_Position", out var pv) ? pv : null, new double[] { 0, 0, 0 });
            var rot = Vec3(m != null && m.TryGetValue("m_Rotation", out var rv2) ? rv2 : null, new double[] { 0, 0, 0 });
            var scl = Vec3(m != null && m.TryGetValue("m_Scale", out var sv) ? sv : null, new double[] { 1, 1, 1 });
            _identity = pos[0] == 0 && pos[1] == 0 && pos[2] == 0 && rot[0] == 0 && rot[1] == 0 && rot[2] == 0
                && scl[0] == 1 && scl[1] == 1 && scl[2] == 1;
            _matrix = VfxMath.Mat4Trs(pos, VfxMath.QuatEuler(rot[0], rot[1], rot[2]), scl);
            if (type == "mesh" && m != null && m.TryGetValue("m_Mesh", out var mm) && mm is Dictionary<string, object> mmd
                && mmd.TryGetValue("mesh", out var meshKey) && meshKey is string)
                _meshRef = new Dictionary<string, object>(StringComparer.Ordinal) { ["mesh"] = meshKey };
            else if (type == "meshRenderer" || type == "skinnedMeshRenderer")
            {
                object mr = m != null && m.TryGetValue("m_MeshRenderer", out var mrv) ? mrv : null;
                if (mr == null && m != null && m.TryGetValue("m_SkinnedMeshRenderer", out var smr)) mr = smr;
                _meshRef = mr;
            }
        }

        VfxMesh MeshData()
        {
            if (_mesh != null || _meshRef == null) return _mesh;
            if (_meshRef is Dictionary<string, object> d && d.TryGetValue("mesh", out var k) && k is string key && _res.mesh != null)
                _mesh = _res.mesh(key);
            else if (_meshRef is Dictionary<string, object> node
                     && node.TryGetValue("node", out var nodeVal) && nodeVal != null && _res.meshOf != null)
            {
                var r = _res.meshOf(node);
                if (r != null) { _mesh = r.data; _meshMatrix = r.matrix; }
            }
            return _mesh;
        }

        /// <summary>采样出生点与方向。</summary>
        public ShapeOut Sample(VfxRng rng, ShapeCtx ctx, ShapeOut outp = null)
        {
            var outR = outp ?? new ShapeOut();
            double px = 0, py = 0, pz = 0, dx = 0, dy = 0, dz = 1;
            switch (type)
            {
                case "sphere":
                case "hemisphere":
                {
                    double z = 2 * rng.Next() - 1, a = rng.Next() * Math.PI * 2, s = Math.Sqrt(Math.Max(0, 1 - z * z));
                    dx = s * DetMath.Cos(a); dy = s * DetMath.Sin(a); dz = type == "hemisphere" ? Math.Abs(z) : z;
                    double R = _radius.value, k = 1 - thickness;
                    double rr = R * FxMath.Cbrt(k * k * k + (1 - k * k * k) * rng.Next());
                    px = dx * rr; py = dy * rr; pz = dz * rr;
                    break;
                }
                case "cone":
                case "coneVolume":
                {
                    double R = _radius.value, k = 1 - thickness;
                    double f = Math.Sqrt(k * k + (1 - k * k) * _radius.Frac(rng.Next(), ctx));
                    double a = _arc.Frac(rng.Next(), ctx) * _arc.value * VfxMath.DEG;
                    double ca = DetMath.Cos(a), sa = DetMath.Sin(a);
                    px = f * R * ca; py = f * R * sa; pz = 0;
                    double sn = DetMath.Sin(angle), cs = DetMath.Cos(angle);
                    dx = f * sn * ca; dy = f * sn * sa; dz = cs;
                    if (f * sn == 0 && cs == 0) { dx = ca; dy = sa; }
                    double l = FxMath.Hypot(dx, dy, dz);
                    if (l == 0) l = 1;
                    dx /= l; dy /= l; dz /= l;
                    if (type == "coneVolume")
                    {
                        double t = length * rng.Next();
                        double k2 = dz > 1e-4 ? t / dz : t;
                        px += dx * k2; py += dy * k2; pz += dz * k2;
                    }
                    break;
                }
                case "box":
                case "boxShell":
                case "boxEdge":
                {
                    double x = rng.Next() - 0.5, y = rng.Next() - 0.5, z = rng.Next() - 0.5;
                    if (type == "boxShell")
                    {
                        int ax = (int)(rng.Next() * 3);
                        double side = rng.Next() < 0.5 ? -0.5 : 0.5;
                        double depth = Math.Min(0.5, Math.Max(0, boxThickness[ax] / 2)) * rng.Next();
                        double v = side - Math.Sign(side) * depth;
                        if (ax == 0) x = v; else if (ax == 1) y = v; else z = v;
                    }
                    else if (type == "boxEdge")
                    {
                        int ax = (int)(rng.Next() * 3);
                        double s1 = rng.Next() < 0.5 ? -0.5 : 0.5, s2 = rng.Next() < 0.5 ? -0.5 : 0.5;
                        if (ax == 0) { y = s1; z = s2; } else if (ax == 1) { x = s1; z = s2; } else { x = s1; y = s2; }
                    }
                    px = x; py = y; pz = z;
                    break;
                }
                case "circle":
                {
                    double R = _radius.value, k = 1 - thickness;
                    double rr = R * Math.Sqrt(k * k + (1 - k * k) * rng.Next());
                    double a = _arc.Frac(rng.Next(), ctx) * _arc.value * VfxMath.DEG;
                    dx = DetMath.Cos(a); dy = DetMath.Sin(a); dz = 0;
                    px = dx * rr; py = dy * rr;
                    break;
                }
                case "donut":
                {
                    double R = _radius.value, k = 1 - thickness;
                    double a = _arc.Frac(rng.Next(), ctx) * _arc.value * VfxMath.DEG, b = rng.Next() * Math.PI * 2;
                    double rt = donutRadius * Math.Sqrt(k * k + (1 - k * k) * rng.Next());
                    double ca = DetMath.Cos(a), sa = DetMath.Sin(a), cb = DetMath.Cos(b), sb = DetMath.Sin(b);
                    dx = cb * ca; dy = cb * sa; dz = sb;
                    px = R * ca + rt * dx; py = R * sa + rt * dy; pz = rt * dz;
                    break;
                }
                case "rectangle":
                    px = rng.Next() - 0.5; py = rng.Next() - 0.5;
                    break;
                case "singleSidedEdge":
                {
                    double R = _radius.value;
                    px = (_radius.Frac(rng.Next(), ctx) * 2 - 1) * R;
                    dx = 0; dy = 1; dz = 0;
                    break;
                }
                case "mesh":
                case "meshRenderer":
                case "skinnedMeshRenderer":
                {
                    var m = MeshData();
                    if (m != null && m.positions != null && m.positions.Length >= 3)
                    {
                        FromMesh(m, rng, outR);
                        px = outR.px; py = outR.py; pz = outR.pz; dx = outR.dx; dy = outR.dy; dz = outR.dz;
                        if (_meshMatrix != null)
                        {
                            var v = new double[3];
                            VfxMath.Mat4Point(_meshMatrix, px, py, pz, v); px = v[0]; py = v[1]; pz = v[2];
                            VfxMath.Mat4Dir(_meshMatrix, dx, dy, dz, v); dx = v[0]; dy = v[1]; dz = v[2];
                        }
                    }
                    break;
                }
                default:
                    break;   // 无 shape / sprite 形状（未用）：原点、沿 +Z
            }
            if (!_identity)
            {
                var v = new double[3];
                VfxMath.Mat4Point(_matrix, px, py, pz, v); px = v[0]; py = v[1]; pz = v[2];
                VfxMath.Mat4Dir(_matrix, dx, dy, dz, v);
                double l = FxMath.Hypot(v[0], v[1], v[2]);
                if (l > 1e-9) { dx = v[0] / l; dy = v[1] / l; dz = v[2] / l; }
            }
            if (randomDirection > 0)
            {
                double z = 2 * rng.Next() - 1, a = rng.Next() * Math.PI * 2, s = Math.Sqrt(Math.Max(0, 1 - z * z));
                double k = randomDirection;
                dx += (s * DetMath.Cos(a) - dx) * k; dy += (s * DetMath.Sin(a) - dy) * k; dz += (z - dz) * k;
                double l = FxMath.Hypot(dx, dy, dz);
                if (l == 0) l = 1;
                dx /= l; dy /= l; dz /= l;
            }
            if (sphericalDirection > 0)
            {
                double l0 = FxMath.Hypot(px, py, pz);
                if (l0 > 1e-9)
                {
                    double k = sphericalDirection;
                    dx += (px / l0 - dx) * k; dy += (py / l0 - dy) * k; dz += (pz / l0 - dz) * k;
                    double l = FxMath.Hypot(dx, dy, dz);
                    if (l == 0) l = 1;
                    dx /= l; dy /= l; dz /= l;
                }
            }
            if (randomPosition > 0)
            {
                double z = 2 * rng.Next() - 1, a = rng.Next() * Math.PI * 2, s = Math.Sqrt(Math.Max(0, 1 - z * z));
                double rr = randomPosition * FxMath.Cbrt(rng.Next());
                px += s * DetMath.Cos(a) * rr; py += s * DetMath.Sin(a) * rr; pz += z * rr;
            }
            outR.px = px; outR.py = py; outR.pz = pz; outR.dx = dx; outR.dy = dy; outR.dz = dz;
            return outR;
        }

        /// <summary>mesh 上按 placement（0 顶点 / 1 边 / 2 三角形）取点与法线。</summary>
        void FromMesh(VfxMesh m, VfxRng rng, ShapeOut outp)
        {
            var P = m.positions;
            var N = m.normals;
            int nv = P.Length / 3;
            int[] tris = m.submeshes != null && m.submeshes.Count > 0 ? m.submeshes[0] : null;
            var n0 = new double[3];
            var n1 = new double[3];
            var n2 = new double[3];
            void Nrm(int i, double[] o)
            {
                if (N != null && N.Length >= (i + 1) * 3) { o[0] = N[i * 3]; o[1] = N[i * 3 + 1]; o[2] = N[i * 3 + 2]; }
                else { o[0] = 0; o[1] = 0; o[2] = 1; }
            }
            if (placement == 0 || tris == null || tris.Length < 3)
            {
                int i = Math.Min(nv - 1, (int)(rng.Next() * nv));
                outp.px = P[i * 3]; outp.py = P[i * 3 + 1]; outp.pz = P[i * 3 + 2];
                Nrm(i, n0); outp.dx = n0[0]; outp.dy = n0[1]; outp.dz = n0[2];
            }
            else if (placement == 1)
            {
                int t = (int)(rng.Next() * (tris.Length / 3)) * 3, e = (int)(rng.Next() * 3);
                int a = tris[t + e], b = tris[t + (e + 1) % 3];
                double f = rng.Next();
                outp.px = P[a * 3] + (P[b * 3] - P[a * 3]) * f;
                outp.py = P[a * 3 + 1] + (P[b * 3 + 1] - P[a * 3 + 1]) * f;
                outp.pz = P[a * 3 + 2] + (P[b * 3 + 2] - P[a * 3 + 2]) * f;
                Nrm(a, n0); Nrm(b, n1);
                outp.dx = n0[0] + (n1[0] - n0[0]) * f;
                outp.dy = n0[1] + (n1[1] - n0[1]) * f;
                outp.dz = n0[2] + (n1[2] - n0[2]) * f;
            }
            else
            {
                if (_tri == null)
                {
                    var cum = new float[tris.Length / 3];
                    double s = 0;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        int a = tris[i] * 3, b = tris[i + 1] * 3, c = tris[i + 2] * 3;
                        double ux = P[b] - P[a], uy = P[b + 1] - P[a + 1], uz = P[b + 2] - P[a + 2];
                        double vx = P[c] - P[a], vy = P[c + 1] - P[a + 1], vz = P[c + 2] - P[a + 2];
                        s += FxMath.Hypot(uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx) / 2;
                        cum[i / 3] = (float)s;
                    }
                    _tri = cum;
                }
                var cum2 = _tri;
                double total = cum2[cum2.Length - 1];
                if (total == 0) total = 1;
                double x = rng.Next() * total;
                int lo = 0, hi = cum2.Length - 1;
                while (lo < hi) { int mid = (lo + hi) >> 1; if (cum2[mid] < x) lo = mid + 1; else hi = mid; }
                int t = lo * 3, a2 = tris[t], b2 = tris[t + 1], c2 = tris[t + 2];
                double u = rng.Next(), v = rng.Next();
                if (u + v > 1) { u = 1 - u; v = 1 - v; }
                double w = 1 - u - v;
                outp.px = P[a2 * 3] * w + P[b2 * 3] * u + P[c2 * 3] * v;
                outp.py = P[a2 * 3 + 1] * w + P[b2 * 3 + 1] * u + P[c2 * 3 + 1] * v;
                outp.pz = P[a2 * 3 + 2] * w + P[b2 * 3 + 2] * u + P[c2 * 3 + 2] * v;
                Nrm(a2, n0); Nrm(b2, n1); Nrm(c2, n2);
                outp.dx = n0[0] * w + n1[0] * u + n2[0] * v;
                outp.dy = n0[1] * w + n1[1] * u + n2[1] * v;
                outp.dz = n0[2] * w + n1[2] * u + n2[2] * v;
            }
            double l = FxMath.Hypot(outp.dx, outp.dy, outp.dz);
            if (l == 0) l = 1;
            outp.dx /= l; outp.dy /= l; outp.dz /= l;
            if (normalOffset != 0)
            {
                outp.px += outp.dx * normalOffset; outp.py += outp.dy * normalOffset; outp.pz += outp.dz * normalOffset;
            }
        }
    }
}
