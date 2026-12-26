// Stronghold.Sim / Sim/Render/VfxBoardDecor.cs
//
// 逐行移植自 public/js/render/board3d/decor.js：编辑器手摆摆件（stage.decor）→ 棋盘空间盒体网格。
// 9 种 kind（block / lantern / crate / mark / edging / hatch / stand / fence / prop），主题自带的真实摆件
// 走 props 表（OBJ → 棋盘空间 → 脚底贴地块顶面）。three.js 装配留在渲染层。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public sealed class DecorBuild
    {
        public BoardMesh board, wood, glow, mark;
    }

    public static class VfxBoardDecor
    {
        public static readonly string[] DECOR_KINDS =
            { "block", "lantern", "crate", "mark", "edging", "hatch", "stand", "fence", "prop" };

        static readonly double[] FULL_UV = { 0, 0, 1, 0, 1, 1, 0, 1 };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static uint Hash(int r, int c)
        {
            int a = ToInt32(r * 73856093.0);
            int b = ToInt32(c * 19349663.0);
            return unchecked((uint)(a ^ b));
        }

        static int ToInt32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            double t = Math.Truncate(d);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return m >= 2147483648.0 ? (int)(m - 4294967296.0) : (int)m;
        }

        public static double BlockHeight(int r, int c) => 0.55 + (Hash(r, c) % 6) * 0.2;
        static bool HasStack(int r, int c) => ((Hash(r, c) >> 3) % 2) == 0;
        static double StackHeight(int r, int c) => 0.3 + ((Hash(r, c) >> 9) % 3) * 0.16;
        static double StackWidth(int r, int c) => 0.3 + ((Hash(r, c) >> 6) % 3) * 0.05;

        sealed class PropGeom
        {
            public ObjMesh mesh;
            public double ox, oy, oz;
        }

        static readonly ConditionalWeakTable<ObjMesh, PropGeom> PropCache = new ConditionalWeakTable<ObjMesh, PropGeom>();

        static PropGeom PropGeometry(ObjMesh m)
        {
            if (PropCache.TryGetValue(m, out var cached)) return cached;
            var (bp, bn) = VfxBoardLayout.ObjToBoard(m.position, m.normal, 0.01);
            var b = new ObjMesh
            {
                position = bp, normal = bn, uv = m.uv, color = m.color, index = m.index,
                index32 = m.index32, groups = m.groups, min = m.min, max = m.max,
            };
            var p = b.position;
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, z0 = double.PositiveInfinity;
            double x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
            for (int i = 0; i < p.Length; i += 3)
            {
                if (p[i] < x0) x0 = p[i]; if (p[i] > x1) x1 = p[i];
                if (p[i + 1] < y0) y0 = p[i + 1]; if (p[i + 1] > y1) y1 = p[i + 1];
                if (p[i + 2] < z0) z0 = p[i + 2];
            }
            var g = new PropGeom { mesh = b, ox = (x0 + x1) / 2, oy = (y0 + y1) / 2, oz = z0 };
            PropCache.Add(m, g);
            return g;
        }

        /// <summary>把一件真实摆件的几何搬到 (c, r, z)：脚底贴地块顶面、包围盒中心对准格子中心。</summary>
        static void PushProp(DecorBucket bucket, ObjMesh m, double c, double r, double z)
        {
            var g = PropGeometry(m);
            int baseV = bucket.Position.Count / 3;
            var p = g.mesh.position;
            var n = g.mesh.normal;
            var uv = g.mesh.uv;
            var col = g.mesh.color;
            for (int k = 0; k * 3 < p.Length; k++)
            {
                bucket.Position.Add(c + p[k * 3] - g.ox);
                bucket.Position.Add(r + p[k * 3 + 1] - g.oy);
                bucket.Position.Add(z + p[k * 3 + 2] - g.oz);
                if (n != null) { bucket.Normal.Add(n[k * 3]); bucket.Normal.Add(n[k * 3 + 1]); bucket.Normal.Add(n[k * 3 + 2]); }
                else { bucket.Normal.Add(0); bucket.Normal.Add(0); bucket.Normal.Add(1); }
                if (uv != null) { bucket.Uv.Add(uv[k * 2]); bucket.Uv.Add(uv[k * 2 + 1]); }
                else { bucket.Uv.Add(0); bucket.Uv.Add(0); }
                if (col != null) { bucket.Color.Add(col[k * 3]); bucket.Color.Add(col[k * 3 + 1]); bucket.Color.Add(col[k * 3 + 2]); }
                else { bucket.Color.Add(1); bucket.Color.Add(1); bucket.Color.Add(1); }
            }
            foreach (var i in g.mesh.index) bucket.Index.Add(baseV + i);
        }

        static double[] NrmOf(string dir)
            => dir == "S" ? new double[] { 0, -1, 0 }
             : dir == "E" ? new double[] { 1, 0, 0 }
             : dir == "N" ? new double[] { 0, 1, 0 }
             : new double[] { -1, 0, 0 };

        sealed class DecorBucket
        {
            public readonly List<double> Position = new List<double>();
            public readonly List<double> Normal = new List<double>();
            public readonly List<double> Uv = new List<double>();
            public readonly List<double> Color = new List<double>();
            public readonly List<int> Index = new List<int>();
        }

        static void Quad(DecorBucket b, double[][] corners, double[] uv, double[] nrm, double[] col)
        {
            int baseV = b.Position.Count / 3;
            for (int i = 0; i < 4; i++)
            {
                var p = corners[i];
                b.Position.Add(p[0]); b.Position.Add(p[1]); b.Position.Add(p[2]);
                if (uv != null) { b.Uv.Add(uv[i * 2]); b.Uv.Add(uv[i * 2 + 1]); }
                b.Normal.Add(nrm[0]); b.Normal.Add(nrm[1]); b.Normal.Add(nrm[2]);
                b.Color.Add(col[0]); b.Color.Add(col[1]); b.Color.Add(col[2]);
            }
            b.Index.Add(baseV); b.Index.Add(baseV + 1); b.Index.Add(baseV + 2);
            b.Index.Add(baseV); b.Index.Add(baseV + 2); b.Index.Add(baseV + 3);
        }

        static double[][] SideCorners(string dir, double x0, double x1, double y0, double y1, double zb, double zt)
        {
            switch (dir)
            {
                case "S": return new[] { new[] { x0, y0, zb }, new[] { x1, y0, zb }, new[] { x1, y0, zt }, new[] { x0, y0, zt } };
                case "N": return new[] { new[] { x1, y1, zb }, new[] { x0, y1, zb }, new[] { x0, y1, zt }, new[] { x1, y1, zt } };
                case "E": return new[] { new[] { x1, y0, zb }, new[] { x1, y1, zb }, new[] { x1, y1, zt }, new[] { x1, y0, zt } };
                default: return new[] { new[] { x0, y1, zb }, new[] { x0, y0, zb }, new[] { x0, y0, zt }, new[] { x0, y1, zt } };
            }
        }

        static void Box(DecorBucket b, double x0, double y0, double z0, double x1, double y1, double z1,
            double[] uv, double[] col, double[] uvSide = null)
        {
            var sideUv = uvSide ?? uv;
            Quad(b, new[]
            {
                new[] { x0, y0, z1 }, new[] { x1, y0, z1 }, new[] { x1, y1, z1 }, new[] { x0, y1, z1 },
            }, uv, new double[] { 0, 0, 1 }, col);
            foreach (var dir in new[] { "S", "E", "N", "W" })
                Quad(b, SideCorners(dir, x0, x1, y0, y1, z0, z1), sideUv, NrmOf(dir), col);
        }

        static void BoxBetween(DecorBucket b, double xa, double ya, double za, double xb, double yb, double zb,
            double[] uv, double[] col)
            => Box(b, Math.Min(xa, xb), Math.Min(ya, yb), Math.Min(za, zb),
                Math.Max(xa, xb), Math.Max(ya, yb), Math.Max(za, zb), uv, col);

        static BoardMesh Finish(DecorBucket b)
        {
            if (b.Index.Count == 0) return null;
            int verts = b.Position.Count / 3;
            return new BoardMesh
            {
                position = b.Position.Select(x => (float)x).ToArray(),
                normal = b.Normal.Select(x => (float)x).ToArray(),
                color = b.Color.Select(x => (float)x).ToArray(),
                uv = b.Uv.Count > 0 ? b.Uv.Select(x => (float)x).ToArray() : null,
                index = b.Index.ToArray(),
                index32 = verts > 65535,
                vertexCount = verts,
                triangleCount = b.Index.Count / 3,
            };
        }

        static BoardSurface Pick(Dictionary<string, BoardSurface> t, params string[] names)
        {
            foreach (var n in names)
                if (t.TryGetValue(n, out var s) && s != null) return s;
            return t.TryGetValue(names[names.Length - 1], out var last) ? last : null;
        }

        /// <summary>把 stage.decor 变成四个桶的盒体网格；没有可画的摆件返回 null。</summary>
        public static DecorBuild BuildDecor(Dictionary<string, object> stage, List<List<BoardTile>> grid,
            Dictionary<string, BoardSurface> uvTable, Dictionary<string, ObjMesh> props)
        {
            var list = Get(stage, "decor") as List<object>;
            if (list == null || list.Count == 0 || uvTable == null) return null;
            int R = grid != null ? grid.Count : ((Get(stage, "rows") as List<object>)?.Count ?? 0);
            double ZAt(int r, int c)
                => grid != null && r >= 0 && r < grid.Count && c >= 0 && c < grid[r].Count && grid[r][c].drawn
                    ? grid[r][c].h : 0;
            var stoneUv = VfxBoardAtlas.SurfaceUV(Pick(uvTable, "slats", "mech", "concrete"));
            var metalUv = VfxBoardAtlas.SurfaceUV(Pick(uvTable, "steel", "graySide", "concrete"));
            var crateTopUv = VfxBoardAtlas.SurfaceUV(Pick(uvTable, "crateTop", "brown", "concrete"));
            var crateSideUv = VfxBoardAtlas.SurfaceUV(Pick(uvTable, "crateSide", "brown", "concrete"));
            var grateUv = VfxBoardAtlas.SurfaceUV(Pick(uvTable, "padEquip", "grid", "concrete"));
            var boardB = new DecorBucket();
            var woodB = new DecorBucket();
            var glowB = new DecorBucket();
            var markB = new DecorBucket();

            List<Dictionary<string, object>> visible;
            if (grid != null)
            {
                visible = new List<Dictionary<string, object>>();
                foreach (var dRaw in list)
                {
                    if (!(dRaw is Dictionary<string, object> d)) continue;
                    int r = JsRound(Get(d, "r")), c = JsRound(Get(d, "c"));
                    if (r >= 0 && r < R && c >= 0 && c < grid[r].Count && grid[r][c].drawn)
                        visible.Add(d);
                }
            }
            else
            {
                visible = list.OfType<Dictionary<string, object>>().ToList();
            }
            var byTile = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in visible)
                if (Equals(Get(d, "kind"), "block"))
                    byTile.Add(JsRound(Get(d, "r")) + "," + JsRound(Get(d, "c")));
            var fenceAt = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in visible)
                if (Equals(Get(d, "kind"), "fence"))
                    fenceAt.Add(JsRound(Get(d, "r")) + "," + JsRound(Get(d, "c")));
            bool IsFence(int r, int c) => fenceAt.Contains(r + "," + c);
            var fencePost = new HashSet<string>(StringComparer.Ordinal);

            foreach (var d in visible)
            {
                var kindV = Get(d, "kind");
                if (!(kindV is string kind)) continue;
                int r = JsRound(Get(d, "r")), c = JsRound(Get(d, "c"));
                if (!(r >= 0 && r < R && c >= 0)) continue;
                double z = ZAt(r, c);
                double dr = r, dc = c;
                switch (kind)
                {
                    case "block":
                    {
                        double w = 0.46, h = BlockHeight(r, c);
                        Box(boardB, dc - w, dr - w, z, dc + w, dr + w, z + h, stoneUv, new double[] { 0.30, 0.32, 0.35 });
                        if (HasStack(r, c))
                        {
                            double w2 = StackWidth(r, c);
                            Box(boardB, dc - w2, dr - w2, z + h, dc + w2, dr + w2, z + h + StackHeight(r, c),
                                stoneUv, new double[] { 0.30, 0.32, 0.35 });
                        }
                        break;
                    }
                    case "lantern":
                        Box(woodB, dc - 0.15, dr - 0.15, z, dc + 0.15, dr + 0.15, z + 0.5, FULL_UV, new double[] { 0.8, 0.76, 0.7 });
                        Box(woodB, dc - 0.11, dr - 0.11, z + 0.5, dc + 0.11, dr + 0.11, z + 0.62, FULL_UV, new double[] { 0.8, 0.76, 0.7 });
                        Box(glowB, dc - 0.17, dr - 0.17, z + 0.62, dc + 0.17, dr + 0.17, z + 0.94, null, new double[] { 1, 1, 1 });
                        break;
                    case "crate":
                        Box(boardB, dc - 0.26, dr - 0.26, z, dc + 0.26, dr + 0.26, z + 0.52,
                            crateTopUv, new double[] { 1, 0.97, 0.93 }, crateSideUv);
                        Box(glowB, dc - 0.17, dr - 0.29, z + 0.12, dc + 0.17, dr - 0.25, z + 0.4, null, new double[] { 1, 1, 1 });
                        Box(glowB, dc - 0.17, dr + 0.25, z + 0.12, dc + 0.17, dr + 0.29, z + 0.4, null, new double[] { 1, 1, 1 });
                        break;
                    case "hatch":
                        Box(boardB, dc - 0.44, dr - 0.44, z, dc + 0.44, dr + 0.44, z + 0.11,
                            grateUv, new double[] { 0.92, 0.96, 1 }, metalUv);
                        break;
                    case "stand":
                    {
                        Box(boardB, dc - 0.26, dr - 0.17, z, dc + 0.26, dr + 0.17, z + 0.07, metalUv, new double[] { 0.80, 0.78, 0.72 });
                        Box(boardB, dc - 0.23, dr - 0.11, z + 0.07, dc + 0.23, dr + 0.11, z + 0.13, metalUv, new double[] { 0.74, 0.72, 0.67 });
                        var hgt = new[] { 0.40, 0.50, 0.44, 0.36 };
                        int k = (int)(Hash(r, c) % 2);
                        for (int i = 0; i < 4; i++)
                        {
                            double x = dc - 0.18 + i * 0.12;
                            double hh = hgt[(i + k) % 4];
                            Box(boardB, x - 0.028, dr - 0.028, z + 0.13, x + 0.028, dr + 0.028, z + 0.13 + hh,
                                metalUv, new double[] { 0.87, 0.85, 0.79 });
                        }
                        break;
                    }
                    case "fence":
                    {
                        var col = new double[] { 0.88, 0.78, 0.66 };
                        double e = 0.06, th = 0.07;
                        var bars = new[] { new[] { z + 0.10, z + 0.17 }, new[] { z + 0.28, z + 0.35 } };
                        void Bar(double x0, double y0, double x1, double y1)
                        {
                            foreach (var (zb, zt) in bars.Select(b => (b[0], b[1])))
                                Box(woodB, x0, y0, zb, x1, y1, zt, FULL_UV, col);
                        }
                        if (!IsFence(r - 1, c)) Bar(dc - 0.5, dr - 0.5 + e, dc + 0.5, dr - 0.5 + e + th);
                        if (!IsFence(r + 1, c)) Bar(dc - 0.5, dr + 0.5 - e - th, dc + 0.5, dr + 0.5 - e);
                        if (!IsFence(r, c - 1)) Bar(dc - 0.5 + e, dr - 0.5, dc - 0.5 + e + th, dr + 0.5);
                        if (!IsFence(r, c + 1)) Bar(dc + 0.5 - e - th, dr - 0.5, dc + 0.5 - e, dr + 0.5);
                        bool open = !IsFence(r - 1, c) || !IsFence(r + 1, c) || !IsFence(r, c - 1) || !IsFence(r, c + 1);
                        if (open)
                            foreach (var (sr, sc) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                            {
                                string key = (r * 2 + sr) + "," + (c * 2 + sc);
                                if (fencePost.Contains(key)) continue;
                                fencePost.Add(key);
                                double x = dc + sc * (0.5 - e), y = dr + sr * (0.5 - e);
                                Box(woodB, x - 0.05, y - 0.05, z, x + 0.05, y + 0.05, z + 0.44, FULL_UV, col);
                            }
                        break;
                    }
                    case "prop":
                    {
                        ObjMesh m = null;
                        if (props != null && Get(d, "v") is string vid) props.TryGetValue(vid, out m);
                        if (m != null) PushProp(boardB, m, dc, dr, z);
                        break;
                    }
                    case "mark":
                    {
                        double top = z + 0.02;
                        if (byTile.Contains(r + "," + c))
                            top = z + BlockHeight(r, c) + (HasStack(r, c) ? StackHeight(r, c) : 0) + 0.012;
                        double w = 0.46, th = 0.035;
                        double len = 0.26;
                        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
                        {
                            double x = dc + sx * w, y = dr + sy * w;
                            BoxBetween(markB, x - sx * len, y - sy * 0.06, top, x + sx * 0.02, y + sy * 0.02, top + th,
                                null, new double[] { 1, 1, 1 });
                            BoxBetween(markB, x - sx * 0.06, y - sy * len, top, x + sx * 0.02, y + sy * 0.02, top + th,
                                null, new double[] { 1, 1, 1 });
                        }
                        break;
                    }
                    case "edging":
                    {
                        var col = new double[] { 0.55, 0.6, 0.66 };
                        Box(boardB, dc - 0.5, dr - 0.5, z + 0.01, dc + 0.5, dr - 0.41, z + 0.15, metalUv, col);
                        Box(boardB, dc - 0.5, dr + 0.41, z + 0.01, dc + 0.5, dr + 0.5, z + 0.15, metalUv, col);
                        Box(boardB, dc - 0.5, dr - 0.41, z + 0.01, dc - 0.41, dr + 0.41, z + 0.15, metalUv, col);
                        Box(boardB, dc + 0.41, dr - 0.41, z + 0.01, dc + 0.5, dr + 0.41, z + 0.15, metalUv, col);
                        break;
                    }
                }
            }
            return new DecorBuild
            {
                board = Finish(boardB), wood = Finish(woodB), glow = Finish(glowB), mark = Finish(markB),
            };
        }

        static int JsRound(object v)
        {
            if (!(v is double d) || double.IsNaN(d) || double.IsInfinity(d)) return int.MinValue;
            return (int)Math.Floor(d + 0.5);
        }
    }
}
