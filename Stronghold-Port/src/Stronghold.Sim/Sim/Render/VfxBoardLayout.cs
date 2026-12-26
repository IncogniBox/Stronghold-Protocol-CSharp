// Stronghold.Sim / Sim/Render/VfxBoardLayout.cs
//
// 逐行移植自 public/js/render/board3d/layout.js 的纯几何：分区矩形（areaFor / unionAreas）、
// 地形分类（classifyStage / heightOf）、整块棋盘网格构建（buildBoard：斜面顶、侧壁、围栏管、场边发光、
// 装置板），以及装置列表、OBJ 空间变换与盒投影 UV。three.js 的 BufferGeometry 上传留在渲染层。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>classifyStage 的一格（键的「有没有」与 JS 对象一致：可空字段为 null 表示缺键）。</summary>
    public sealed class BoardTile
    {
        public int r, c;
        public string glyph;
        public bool content, inArea, drawn;
        public double h;
        public bool raised;
        public double[] tint;       // 恒有
        public string surf;         // 恒有
        public int rot;             // 恒有
        public bool flipX;          // 恒有
        public bool? glass;         // 仅 f / p
        public string side;         // 可缺
        public double[] sideTint;   // 可缺
        public bool panels;         // 仅 a / A 且 r<=1
    }

    /// <summary>Geom.finish() 的结果（Float32Array 语义已在 Finish 里舍入）。</summary>
    public sealed class BoardMesh
    {
        public float[] position, normal, uv, color;
        public int[] index;
        public bool index32;
        public int vertexCount, triangleCount;
    }

    /// <summary>与 JS `Geom` 同序的几何累加器。</summary>
    public sealed class BoardGeom
    {
        readonly List<double> pos = new List<double>(), nrm = new List<double>(), uvs = new List<double>(), cols = new List<double>();
        readonly List<int> idx = new List<int>();
        int n;

        static readonly double[] Z3 = { 0, 0, 0 };
        static readonly double[] ONE = { 1, 1, 1 };

        public int VertexCount => n;
        public int TriangleCount => idx.Count / 3;

        /// <summary>四角（从正面看逆时针 BL, BR, TR, TL）；`nrm`/`col` 可平铺或逐顶点。</summary>
        public BoardGeom Quad(double[][] p, double[] uv8, object nrmV, object colV)
        {
            int bas = n;
            for (int k = 0; k < 4; k++)
            {
                pos.Add(p[k][0]); pos.Add(p[k][1]); pos.Add(p[k][2]);
                var nn = nrmV is double[][] na ? na[k] : (nrmV as double[] ?? Z3);
                nrm.Add(nn[0]); nrm.Add(nn[1]); nrm.Add(nn[2]);
                uvs.Add(uv8 != null ? uv8[k * 2] : 0);
                uvs.Add(uv8 != null ? uv8[k * 2 + 1] : 0);
                var cc = colV is double[][] ca ? ca[k] : (colV as double[] ?? ONE);
                cols.Add(cc[0]); cols.Add(cc[1]); cols.Add(cc[2]);
            }
            idx.Add(bas); idx.Add(bas + 1); idx.Add(bas + 2);
            idx.Add(bas); idx.Add(bas + 2); idx.Add(bas + 3);
            n += 4;
            return this;
        }

        /// <summary>三角形（从正面看逆时针）。</summary>
        public BoardGeom Tri(double[][] p, object nrmV, object colV)
        {
            int bas = n;
            for (int k = 0; k < 3; k++)
            {
                pos.Add(p[k][0]); pos.Add(p[k][1]); pos.Add(p[k][2]);
                var nn = nrmV is double[][] na ? na[k] : (nrmV as double[] ?? Z3);
                nrm.Add(nn[0]); nrm.Add(nn[1]); nrm.Add(nn[2]);
                uvs.Add(0); uvs.Add(0);
                var cc = colV is double[][] ca ? ca[k] : (colV as double[] ?? ONE);
                cols.Add(cc[0]); cols.Add(cc[1]); cols.Add(cc[2]);
            }
            idx.Add(bas); idx.Add(bas + 1); idx.Add(bas + 2);
            n += 3;
            return this;
        }

        public BoardMesh Finish()
        {
            bool i32 = n > 65535;
            return new BoardMesh
            {
                position = pos.Select(x => (float)x).ToArray(),
                normal = nrm.Select(x => (float)x).ToArray(),
                uv = uvs.Select(x => (float)x).ToArray(),
                color = cols.Select(x => (float)x).ToArray(),
                index = idx.ToArray(),
                index32 = i32,
                vertexCount = n,
                triangleCount = idx.Count / 3,
            };
        }
    }

    public sealed class BoardGate
    {
        public int r, c;
        public string kind;
        public double z;
    }

    public sealed class BoardDevice
    {
        public string kind;
        public int r, c;
        public string dir;
        public double z0;
        public object key, alias;
        public List<object> rangeTiles;
    }

    public sealed class BoardEdge
    {
        public int r, c;
        public string dir;
        public double z;
    }

    public sealed class BoardBuckets
    {
        public BoardMesh board, decal, pipe, glass, raised, raisedDecal;
    }

    public sealed class BoardBuild
    {
        public List<List<BoardTile>> grid;
        public List<BoardGate> gates = new List<BoardGate>();
        public List<BoardDevice> devices = new List<BoardDevice>();
        public Dictionary<string, List<List<int>>> terrain;
        public List<BoardEdge> edges = new List<BoardEdge>();
        public BoardBuckets buckets = new BoardBuckets();
        public double[] bounds = new double[4]; // x0, x1, y0, y1
        public int tiles, vertices;
    }

    public sealed class BoardBuildOpts
    {
        public Dictionary<string, BoardSurface> uv;
        public bool devices = true;
        public bool platformMesh;
        public List<Rect> area;
    }

    public static class VfxBoardLayout
    {
        /// <summary>岛的崖面向下延伸多少格。</summary>
        public const double CLIFF = 0.75;
        /// <summary>顶面斜角：低地块与高块的 inset / drop。</summary>
        public static readonly double[] BEVEL_LOW = { 0.035, 0.018 };
        public static readonly double[] BEVEL_BLOCK = { 0.04, 0.035 };
        /// <summary>深水池底低于地面的深度。</summary>
        public const double BASIN = 0.14;
        /// <summary>官方场景里装置板侧面向下多伸一点。</summary>
        public const double RAISED_FOOT = 0.08;
        public const double PANEL_RIM = 0.085, PANEL_SEAM = 0.05, PANEL_LIFT = 0.004;

        public static readonly Rect[] AREAS_NORMAL =
        {
            new Rect(6, 13, 0, 10), new Rect(13, 18, 6, 14),
        };
        public static readonly Rect[] AREAS_UNITE =
        {
            new Rect(6, 13, 0, 20), new Rect(13, 18, 6, 14),
        };
        public static readonly Rect[] AREAS_BOSS = { new Rect(0, 6, 0, 20) };
        public static readonly Rect[] AREAS_ALL = { new Rect(0, 18, 0, 20) };

        public const int OFFICIAL_ROWS = 19, OFFICIAL_COLS = 21;

        /// <summary>把官方分区集平移 / 裁剪到这张图自己的窗口上（0.4 固定 19×21）。</summary>
        public static List<Rect> AreaFor(string kind)
        {
            Rect[] set = kind == "unite" ? AREAS_UNITE
                : kind == "boss" || kind == "hidden" || kind == "bossPrep" ? AREAS_BOSS
                : AREAS_NORMAL;
            return set.ToList();
        }

        /// <summary>并集（去重、保持顺序）。</summary>
        public static List<Rect> UnionAreas(params List<Rect>[] sets)
        {
            var outp = new List<Rect>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in sets)
                foreach (var a in s ?? new List<Rect>())
                {
                    string k = a.r0 + "," + a.r1 + "," + a.c0 + "," + a.c1;
                    if (seen.Add(k)) outp.Add(a);
                }
            return outp;
        }

        static uint Hash2(int r, int c)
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

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>逐格地形描述（与 board3d/layout.js classifyStage 相同字段）。</summary>
        public static List<List<BoardTile>> ClassifyStage(Dictionary<string, object> stage, List<Rect> area = null)
        {
            var rows = Get(stage, "rows") as List<object> ?? new List<object>();
            int R = OFFICIAL_ROWS, C = OFFICIAL_COLS;
            var pens = VfxTiles.PenRects(stage);
            var legend = Get(stage, "tiles") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var grid = new List<List<BoardTile>>();
            for (int r = 0; r < R; r++)
            {
                string line = r < rows.Count && rows[r] is string ls ? ls : "";
                var row = new List<BoardTile>();
                for (int c = 0; c < C; c++)
                {
                    string g = c < line.Length ? line[c].ToString() : "#";
                    if (!Style.GLYPH.ContainsKey(g))
                    {
                        var leg = Get(legend, g) as Dictionary<string, object>;
                        string tk = Get(leg, "tileKey") as string;
                        string mapped = tk != null && Style.TILEKEY_GLYPH.TryGetValue(tk, out var mg) ? mg : null;
                        if (mapped == null) mapped = Equals(Get(leg, "height"), "HIGH") ? "#" : "R";
                        g = mapped;
                    }
                    var def = Style.GLYPH[g];
                    bool inArea = area == null || area.Any(a => r >= a.r0 && r <= a.r1 && c >= a.c0 && c <= a.c1);
                    bool content = inArea && g != "#" && g != "X";
                    double h = def.h != null && Style.TILE_H.TryGetValue(def.h, out var hh) ? hh : 0;
                    row.Add(new BoardTile
                    {
                        r = r, c = c, glyph = g, content = content, inArea = inArea, drawn = false,
                        h = h, raised = def.h != null,
                    });
                }
                grid.Add(row);
            }
            // 岛：内容格 + 贴着内容的一圈禁行/分隔格
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var t = grid[r][c];
                    if (t.content) { t.drawn = true; continue; }
                    if (!t.inArea) continue;
                    bool near = false;
                    for (int dr = -1; dr <= 1 && !near; dr++)
                        for (int dc = -1; dc <= 1; dc++)
                        {
                            int rr = r + dr, cc = c + dc;
                            if (rr < 0 || rr >= R || cc < 0 || cc >= C) continue;
                            if (grid[rr][cc].content) { near = true; break; }
                        }
                    t.drawn = near;
                }
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var t = grid[r][c];
                    t.tint = new double[] { 1, 1, 1 };
                    t.surf = "concrete";
                    t.rot = 0; t.flipX = false;
                    uint h = Hash2(t.r, t.c);
                    switch (t.glyph)
                    {
                        case "r": t.rot = (int)(h % 4) * 90; t.flipX = ((h >> 3) & 1) == 1; break;
                        case "R": t.surf = "concreteStripe"; t.rot = (h & 1) != 0 ? 180 : 0; break;
                        case "f":
                        case "p":
                            t.surf = "hatch"; t.rot = (int)(h % 4) * 90;
                            if (t.glyph == "p") t.tint = new double[] { 0.9, 0.92, 0.95 };
                            t.glass = pens.Any(p => t.r >= p.r0 && t.r <= p.r1 && t.c >= p.c0 && t.c <= p.c1);
                            break;
                        case "b": t.rot = (int)(h % 4) * 90; break;
                        case "S": t.surf = "concreteArrow"; break;
                        case "E": t.surf = "ringHatch"; break;
                        case "I":
                        case "O": t.surf = "lift"; t.rot = t.glyph == "O" ? 180 : 0; break;
                        case "g": t.surf = "slats"; t.tint = new double[] { 0.72, 0.76, 0.78 }; break;
                        case "m": t.rot = (int)(h % 4) * 90; t.tint = new double[] { 0.78, 0.8, 0.7 }; break;
                        case "i": t.rot = (int)(h % 4) * 90; t.tint = new double[] { 0.95, 0.88, 0.86 }; break;
                        case "w": t.surf = "concrete"; t.tint = new double[] { 0.55, 0.85, 0.85 }; break;
                        case "d": t.surf = "concrete"; t.tint = new double[] { 0.35, 0.42, 0.46 }; break;
                        case "a":
                            t.surf = t.r <= 1 ? "concrete" : "padReinf";
                            t.side = "benchRail";
                            if (t.r <= 1) { t.tint = new double[] { 0.3, 0.32, 0.35 }; t.panels = true; }
                            break;
                        case "A":
                            t.surf = t.r <= 1 ? "concrete" : "padEquip";
                            t.side = "benchRail";
                            if (t.r <= 1) { t.tint = new double[] { 0.3, 0.32, 0.35 }; t.panels = true; }
                            break;
                        case "h": t.side = "goldSide"; break;
                        case "#":
                            t.surf = "hatch"; t.rot = (h & 1) != 0 ? 90 : 0;
                            t.tint = new double[] { 0.34, 0.36, 0.39 };
                            t.side = "graySide"; t.sideTint = new double[] { 0.52, 0.55, 0.58 };
                            break;
                        case "X":
                            t.surf = "hatch"; t.tint = new double[] { 0.36, 0.38, 0.41 };
                            t.side = t.c % 5 == 2 ? "evacPanel" : "restPanel";
                            t.sideTint = new double[] { 0.8, 0.82, 0.86 };
                            break;
                    }
                }
            bool Wall(int r, int c)
            {
                if (r < 0 || r >= R || c < 0 || c >= C) return false;
                var t = grid[r][c];
                return t.glyph == "h";
            }
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var t = grid[r][c];
                    if (t.glyph != "h") continue;
                    bool l = Wall(t.r, t.c - 1), rr2 = Wall(t.r, t.c + 1);
                    if (l || rr2) { t.surf = l && rr2 ? "plateM" : rr2 ? "plateL" : "plateR"; continue; }
                    bool near = Wall(t.r - 1, t.c), far = Wall(t.r + 1, t.c);
                    if (near && far) { t.surf = "plateM"; t.rot = 90; }
                    else if (far) { t.surf = "plateL"; t.rot = 270; }
                    else if (near) { t.surf = "plateL"; t.rot = 90; }
                    else t.surf = "plateS";
                }
            return grid;
        }

        /// <summary>一小格的顶面高度（未画出的返回 0），与 tiles.js heightAt 一致。</summary>
        public static double HeightOf(List<List<BoardTile>> grid, int r, int c)
        {
            if (r < 0 || r >= grid.Count || c < 0 || c >= grid[r].Count) return 0;
            var t = grid[r][c];
            return t.drawn ? t.h : 0;
        }

        static readonly string[] DIR_NAMES = { "S", "E", "N", "W" };
        static readonly int[][] DIR_VECS = { new[] { 0, -1 }, new[] { 1, 0 }, new[] { 0, 1 }, new[] { -1, 0 } };

        static double[] NrmOf(string dir)
            => dir == "S" ? new double[] { 0, -1, 0 }
             : dir == "E" ? new double[] { 1, 0, 0 }
             : dir == "N" ? new double[] { 0, 1, 0 }
             : new double[] { -1, 0, 0 };

        /// <summary>盒子某一侧面的四角（从外面看 BL, BR, TR, TL）。</summary>
        public static double[][] SideCorners(string dir, double x0, double x1, double y0, double y1, double zb, double zt)
        {
            switch (dir)
            {
                case "S": return new[] { new[] { x0, y0, zb }, new[] { x1, y0, zb }, new[] { x1, y0, zt }, new[] { x0, y0, zt } };
                case "N": return new[] { new[] { x1, y1, zb }, new[] { x0, y1, zb }, new[] { x0, y1, zt }, new[] { x1, y1, zt } };
                case "E": return new[] { new[] { x1, y0, zb }, new[] { x1, y1, zb }, new[] { x1, y1, zt }, new[] { x1, y0, zt } };
                default: return new[] { new[] { x0, y1, zb }, new[] { x0, y0, zb }, new[] { x0, y0, zt }, new[] { x0, y1, zt } };
            }
        }

        /// <summary>面 UV 的双线性取值（fx 向右、fy 向远）。</summary>
        public static double[] UvAt(double[] uv, double fx, double fy)
        {
            double bu = uv[0] + (uv[2] - uv[0]) * fx, bv = uv[1] + (uv[3] - uv[1]) * fx;
            double tu = uv[6] + (uv[4] - uv[6]) * fx, tv = uv[7] + (uv[5] - uv[7]) * fx;
            return new[] { bu + (tu - bu) * fy, bv + (tv - bv) * fy };
        }

        static double[] Mul(double[] a, double[] b) => new[] { a[0] * b[0], a[1] * b[1], a[2] * b[2] };
        static double[] Scl(double[] a, double k) => new[] { a[0] * k, a[1] * k, a[2] * k };

        static double[] Norm3(double x, double y, double z)
        {
            double l = FxMath.Hypot(x, y, z);
            if (l == 0 || double.IsNaN(l)) l = 1;
            return new[] { x / l, y / l, z / l };
        }

        static BoardSurface WithRot(BoardSurface s, int rot, bool flipX)
            => new BoardSurface
            {
                src = s.src, rect = s.rect, rot = rot, flipX = flipX, tint = s.tint, hasTint = s.hasTint,
                hasRot = true, hasFlipX = true,
            };

        static void BevelTop(BoardGeom g, Dictionary<string, BoardSurface> uvTable, BoardTile t, double zt,
            double inset, double drop, double[] ao, double[] tint)
        {
            double x0 = t.c - 0.5, x1 = t.c + 0.5, y0 = t.r - 0.5, y1 = t.r + 0.5;
            var surf = uvTable.TryGetValue(t.surf, out var s0) ? s0 : uvTable["concrete"];
            var uv = VfxBoardAtlas.SurfaceUV(WithRot(surf, (surf.rot + t.rot) % 360, surf.flipX != t.flipX));
            double b = inset, zo = zt - drop;
            double[] F(double fx, double fy) => UvAt(uv, fx, fy);
            double[] ColAt(double fx, double fy)
            {
                double a = ao[0] + (ao[1] - ao[0]) * fx, d = ao[3] + (ao[2] - ao[3]) * fx;
                return Scl(tint, a + (d - a) * fy);
            }
            double ib = b, ie = 1 - b;
            double[] P(double fx, double fy, double z) => new[] { x0 + fx, y0 + fy, z };
            g.Quad(new[] { P(ib, ib, zt), P(ie, ib, zt), P(ie, ie, zt), P(ib, ie, zt) },
                new[] { F(ib, ib)[0], F(ib, ib)[1], F(ie, ib)[0], F(ie, ib)[1], F(ie, ie)[0], F(ie, ie)[1], F(ib, ie)[0], F(ib, ie)[1] },
                new double[] { 0, 0, 1 },
                new[] { ColAt(ib, ib), ColAt(ie, ib), ColAt(ie, ie), ColAt(ib, ie) });
            if (drop <= 0) return;
            var ns = Norm3(0, -drop, b);
            var nn = Norm3(0, drop, b);
            var ne = Norm3(drop, 0, b);
            var nw = Norm3(-drop, 0, b);
            g.Quad(new[] { P(0, 0, zo), P(1, 0, zo), P(ie, ib, zt), P(ib, ib, zt) },
                new[] { F(0, 0)[0], F(0, 0)[1], F(1, 0)[0], F(1, 0)[1], F(ie, ib)[0], F(ie, ib)[1], F(ib, ib)[0], F(ib, ib)[1] },
                ns, new[] { ColAt(0, 0), ColAt(1, 0), ColAt(ie, ib), ColAt(ib, ib) });
            g.Quad(new[] { P(1, 1, zo), P(0, 1, zo), P(ib, ie, zt), P(ie, ie, zt) },
                new[] { F(1, 1)[0], F(1, 1)[1], F(0, 1)[0], F(0, 1)[1], F(ib, ie)[0], F(ib, ie)[1], F(ie, ie)[0], F(ie, ie)[1] },
                nn, new[] { ColAt(1, 1), ColAt(0, 1), ColAt(ib, ie), ColAt(ie, ie) });
            g.Quad(new[] { P(1, 0, zo), P(1, 1, zo), P(ie, ie, zt), P(ie, ib, zt) },
                new[] { F(1, 0)[0], F(1, 0)[1], F(1, 1)[0], F(1, 1)[1], F(ie, ie)[0], F(ie, ie)[1], F(ie, ib)[0], F(ie, ib)[1] },
                ne, new[] { ColAt(1, 0), ColAt(1, 1), ColAt(ie, ie), ColAt(ie, ib) });
            g.Quad(new[] { P(0, 1, zo), P(0, 0, zo), P(ib, ib, zt), P(ib, ie, zt) },
                new[] { F(0, 1)[0], F(0, 1)[1], F(0, 0)[0], F(0, 0)[1], F(ib, ib)[0], F(ib, ib)[1], F(ib, ie)[0], F(ib, ie)[1] },
                nw, new[] { ColAt(0, 1), ColAt(0, 0), ColAt(ib, ib), ColAt(ib, ie) });
        }

        static void BenchPanels(BoardGeom g, Dictionary<string, BoardSurface> uvTable, BoardTile t, double zt, double[] ao)
        {
            var surf = uvTable.TryGetValue("concrete", out var s) ? s : (uvTable.TryGetValue("steel", out var s2) ? s2 : null);
            if (surf == null) return;
            double x0 = t.c - 0.5, y0 = t.r - 0.5, z = zt + PANEL_LIFT;
            double a = PANEL_RIM, h = PANEL_SEAM / 2;
            var light = new double[] { 0.9, 0.92, 0.94 };
            var span = new[] { new[] { a, 0.5 - h }, new[] { 0.5 + h, 1 - a } };
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    double fx0 = span[i][0], fx1 = span[i][1], fy0 = span[j][0], fy1 = span[j][1];
                    var uv = VfxBoardAtlas.SurfaceUV(surf,
                        new[] { i * 0.5, (1 - j) * 0.5, i * 0.5 + 0.5, (1 - j) * 0.5 + 0.5 });
                    double[] Col(double fx, double fy)
                    {
                        double s0 = ao[0] + (ao[1] - ao[0]) * fx, s1 = ao[3] + (ao[2] - ao[3]) * fx;
                        return Scl(light, s0 + (s1 - s0) * fy);
                    }
                    g.Quad(new[]
                    {
                        new[] { x0 + fx0, y0 + fy0, z }, new[] { x0 + fx1, y0 + fy0, z },
                        new[] { x0 + fx1, y0 + fy1, z }, new[] { x0 + fx0, y0 + fy1, z },
                    }, uv, new double[] { 0, 0, 1 },
                    new[] { Col(fx0, fy0), Col(fx1, fy0), Col(fx1, fy1), Col(fx0, fy1) });
                }
        }

        static void SideFace(BoardGeom g, Dictionary<string, BoardSurface> uvTable, string surfName, string dir,
            double x0, double x1, double y0, double y1, double zb, double zt,
            double[] colBottom, double[] colTop, double width = 1)
        {
            if (zt - zb < 1e-4) return;
            var surf = uvTable.TryGetValue(surfName, out var s) ? s : uvTable["graySide"];
            var uv = VfxBoardAtlas.SurfaceUV(surf, VfxBoardAtlas.SideRect(surf, width, zt - zb));
            var c = SideCorners(dir, x0, x1, y0, y1, zb, zt);
            g.Quad(c, uv, NrmOf(dir), new[] { colBottom, colBottom, colTop, colTop });
        }

        static Dictionary<string, BoardSurface> DefaultUv()
        {
            var d = new Dictionary<string, BoardSurface>(StringComparer.Ordinal);
            foreach (var kv in VfxBoardAtlas.SURFACES)
                d[kv.Key] = new BoardSurface
                {
                    src = kv.Value.src, rect = (double[])kv.Value.rect.Clone(), rot = kv.Value.rot,
                    flipX = kv.Value.flipX, tint = kv.Value.tint, hasTint = kv.Value.hasTint,
                    hasRot = kv.Value.hasRot, hasFlipX = kv.Value.hasFlipX,
                };
            return d;
        }

        /// <summary>整块棋盘（含装置板与围栏）。</summary>
        public static BoardBuild BuildBoard(Dictionary<string, object> stage, BoardBuildOpts opts = null)
        {
            opts = opts ?? new BoardBuildOpts();
            var UVT = opts.uv ?? DefaultUv();
            var grid = ClassifyStage(stage, opts.area);
            int R = OFFICIAL_ROWS, C = OFFICIAL_COLS;
            BoardTile At(int r, int c)
                => r < 0 || r >= R || c < 0 || c >= C ? null : grid[r][c];
            double TopZ(BoardTile t) => t.glyph == "d" ? -BASIN : t.h;
            var board = new BoardGeom();
            var decal = new BoardGeom();
            var pipe = new BoardGeom();
            var glass = new BoardGeom();
            var raised = new BoardGeom();
            var raisedDecal = new BoardGeom();
            var gates = new List<BoardGate>();
            var terrain = new Dictionary<string, List<List<int>>>(StringComparer.Ordinal)
            {
                ["water"] = new List<List<int>>(), ["mire"] = new List<List<int>>(),
                ["smog"] = new List<List<int>>(), ["infection"] = new List<List<int>>(),
                ["duelGrass"] = new List<List<int>>(),
            };
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
            double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var t = grid[r][c];
                    if (!t.drawn) continue;
                    minX = Math.Min(minX, c - 0.5); maxX = Math.Max(maxX, c + 0.5);
                    minY = Math.Min(minY, r - 0.5); maxY = Math.Max(maxY, r + 0.5);
                    double zt = TopZ(t);
                    double x0 = c - 0.5, x1 = c + 0.5, y0 = r - 0.5, y1 = r + 0.5;
                    var tint = t.tint;
                    double Occl(int dx, int dy)
                    {
                        bool hi = false;
                        foreach (var (ax, ay) in new[] { (0, 0), (dx, 0), (0, dy), (dx, dy) })
                        {
                            var nn = At(r + ay, c + ax);
                            if (nn != null && nn.drawn && TopZ(nn) > zt + 0.05) hi = true;
                        }
                        return hi ? 0.66 : 1;
                    }
                    var ao = new[] { Occl(-1, -1), Occl(1, -1), Occl(1, 1), Occl(-1, 1) };
                    double inset = t.raised ? BEVEL_BLOCK[0] : BEVEL_LOW[0];
                    double drop = t.raised ? BEVEL_BLOCK[1] : BEVEL_LOW[1];
                    BevelTop(t.glass == true ? glass : board, UVT,
                        t, zt, inset, t.glyph == "d" ? 0 : drop, ao, tint);
                    if (t.panels) BenchPanels(board, UVT, t, zt, ao);
                    double zEdge = zt - (t.glyph == "d" ? 0 : drop);
                    for (int di = 0; di < 4; di++)
                    {
                        string dir = DIR_NAMES[di];
                        int dx = DIR_VECS[di][0], dy = DIR_VECS[di][1];
                        var n = At(r + dy, c + dx);
                        bool nDrawn = n != null && n.drawn;
                        double nz = nDrawn
                            ? TopZ(n) - (n.glyph == "d" ? 0 : (n.raised ? BEVEL_BLOCK[1] : BEVEL_LOW[1]))
                            : -CLIFF;
                        if (!nDrawn)
                        {
                            var sideTint = t.sideTint ?? new double[] { 1, 1, 1 };
                            if (zEdge > 0.001)
                                SideFace(board, UVT, t.side ?? "graySide", dir, x0, x1, y0, y1, 0, zEdge,
                                    Scl(sideTint, 0.7), sideTint);
                            SideFace(board, UVT, "pipePanel", dir, x0, x1, y0, y1, -CLIFF, Math.Min(0, zEdge),
                                new double[] { 0.16, 0.18, 0.2 }, new double[] { 0.62, 0.66, 0.7 }, 1);
                            continue;
                        }
                        if (zEdge > nz + 1e-4)
                        {
                            string surf = t.glyph == "d" ? "graySide" : (t.side ?? "graySide");
                            var st = t.sideTint ?? (t.glyph == "d" ? new double[] { 0.45, 0.5, 0.55 } : new double[] { 1, 1, 1 });
                            SideFace(board, UVT, surf, dir, x0, x1, y0, y1, nz, zEdge, Scl(st, 0.62), st);
                        }
                    }
                    switch (t.glyph)
                    {
                        case "S": gates.Add(new BoardGate { r = r, c = c, kind = "start", z = 0 }); break;
                        case "E": gates.Add(new BoardGate { r = r, c = c, kind = "end", z = 0 }); break;
                        case "I":
                        case "O":
                        {
                            var surf = UVT.TryGetValue(t.glyph == "I" ? "arrowDown" : "arrowUp", out var sv) ? sv : null;
                            if (surf != null)
                            {
                                double a = 0.3, z = zt + 0.004;
                                decal.Quad(new[]
                                {
                                    new[] { c - a, r - a, z }, new[] { c + a, r - a, z },
                                    new[] { c + a, r + a, z }, new[] { c - a, r + a, z },
                                }, VfxBoardAtlas.SurfaceUV(surf), new double[] { 0, 0, 1 }, new double[] { 1, 1, 1 });
                            }
                            break;
                        }
                        case "d": terrain["water"].Add(new List<int> { r, c }); break;
                        case "m": terrain["mire"].Add(new List<int> { r, c }); break;
                        case "g": terrain["smog"].Add(new List<int> { r, c }); break;
                        case "i": terrain["infection"].Add(new List<int> { r, c }); break;
                        case "w":
                        {
                            terrain["duelGrass"].Add(new List<int> { r, c });
                            double a = 0.43, b = 0.405, z = zt + 0.006;
                            var uv = VfxBoardAtlas.SurfaceUV(UVT["concrete"]);
                            foreach (var seg in new[]
                            {
                                new[] { -a, a, -a, -b }, new[] { -a, a, b, a },
                                new[] { -a, -b, -b, b }, new[] { b, a, -b, b },
                            })
                            {
                                double gx0 = seg[0], gx1 = seg[1], gy0 = seg[2], gy1 = seg[3];
                                decal.Quad(new[]
                                {
                                    new[] { c + gx0, r + gy0, z }, new[] { c + gx1, r + gy0, z },
                                    new[] { c + gx1, r + gy1, z }, new[] { c + gx0, r + gy1, z },
                                }, uv, new double[] { 0, 0, 1 }, new double[] { 1, 0.23, 0.27 });
                            }
                            break;
                        }
                    }
                }
            // 围栏：每个连通 'b' 区外围一圈橙色管，拐角立柱
            bool Fence(int r, int c)
            {
                var n = At(r, c);
                return n != null && n.drawn && n.glyph == "b";
            }
            double railInset = 0.07, railH = 0.26, railRad = 0.032, railPost = 0.038;
            var posts = new HashSet<string>(StringComparer.Ordinal);
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    if (!Fence(r, c)) continue;
                    double e = railInset;
                    double x0 = c - 0.5, x1 = c + 0.5, y0 = r - 0.5, y1 = r + 0.5;
                    bool S = !Fence(r - 1, c), N = !Fence(r + 1, c), W = !Fence(r, c - 1), E = !Fence(r, c + 1);
                    double xa = W ? x0 + e : x0, xb = E ? x1 - e : x1, ya = S ? y0 + e : y0, yb = N ? y1 - e : y1;
                    if (S) Tube(pipe, new[] { xa, y0 + e, railH }, new[] { xb, y0 + e, railH }, railRad);
                    if (N) Tube(pipe, new[] { xa, y1 - e, railH }, new[] { xb, y1 - e, railH }, railRad);
                    if (W) Tube(pipe, new[] { x0 + e, ya, railH }, new[] { x0 + e, yb, railH }, railRad);
                    if (E) Tube(pipe, new[] { x1 - e, ya, railH }, new[] { x1 - e, yb, railH }, railRad);
                    void Corner(double x, double y, string key)
                    {
                        if (posts.Add(key)) Tube(pipe, new[] { x, y, 0 }, new[] { x, y, railH + railRad }, railPost);
                    }
                    if (S && W) Corner(x0 + e, y0 + e, r + "," + c + ",sw");
                    if (S && E) Corner(x1 - e, y0 + e, r + "," + c + ",se");
                    if (N && W) Corner(x0 + e, y1 - e, r + "," + c + ",nw");
                    if (N && E) Corner(x1 - e, y1 - e, r + "," + c + ",ne");
                    if (S && !W && !E && c % 2 == 0) Corner(x0, y0 + e, r + "," + c + ",sm");
                    if (N && !W && !E && c % 2 == 0) Corner(x0, y1 - e, r + "," + c + ",nm");
                    if (W && !S && !N && r % 2 == 0) Corner(x0 + e, y0, r + "," + c + ",wm");
                    if (E && !S && !N && r % 2 == 0) Corner(x1 - e, y0, r + "," + c + ",em");
                }
            // 场边青色发光条
            var edges = new List<BoardEdge>();
            bool Zone(BoardTile t) => t != null && t.drawn && t.content && t.glyph != "a" && t.glyph != "A";
            var outside = new HashSet<string>(StringComparer.Ordinal);
            var stack = new List<(int r, int c)>();
            for (int r = -1; r <= R; r++)
                for (int c = -1; c <= C; c++)
                {
                    var t = At(r, c);
                    if (t == null || !t.drawn) { outside.Add(r + "," + c); stack.Add((r, c)); }
                }
            while (stack.Count > 0)
            {
                var (r, c) = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                foreach (var d in DIR_VECS)
                {
                    int rr = r + d[1], cc = c + d[0];
                    var n = At(rr, cc);
                    if (n == null || outside.Contains(rr + "," + cc) || !n.drawn || n.content) continue;
                    outside.Add(rr + "," + cc);
                    stack.Add((rr, cc));
                }
            }
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var t = grid[r][c];
                    if (!Zone(t)) continue;
                    for (int di = 0; di < 4; di++)
                    {
                        int dx = DIR_VECS[di][0], dy = DIR_VECS[di][1];
                        var n = At(r + dy, c + dx);
                        if (Zone(n)) continue;
                        if (!outside.Contains((r + dy) + "," + (c + dx))) continue;
                        edges.Add(new BoardEdge { r = r, c = c, dir = DIR_NAMES[di], z = TopZ(t) });
                    }
                }
            var devices = opts.devices ? StageDevices(stage, grid) : new List<BoardDevice>();
            foreach (var d in devices)
            {
                if (d.kind == "platform" && opts.platformMesh) continue;
                if (d.kind == "platform" || d.kind == "sealedFloor" || d.kind == "waterPlatform")
                {
                    SlabDevice(board, decal, UVT, d, grid, 0);
                    SlabDevice(raised, raisedDecal, UVT, d, grid, RAISED_FOOT);
                }
            }
            return new BoardBuild
            {
                grid = grid, gates = gates, devices = devices, terrain = terrain, edges = edges,
                buckets = new BoardBuckets
                {
                    board = board.Finish(), decal = decal.Finish(), pipe = pipe.Finish(), glass = glass.Finish(),
                    raised = raised.Finish(), raisedDecal = raisedDecal.Finish(),
                },
                bounds = new[] { minX, maxX, minY, maxY },
                tiles = grid.Sum(row => row.Count(t => t.drawn)),
                vertices = board.VertexCount + decal.VertexCount + pipe.VertexCount,
            };
        }

        /// <summary>从 a 到 b 的封闭圆柱（8 段，带端盖）。</summary>
        public static BoardGeom Tube(BoardGeom g, double[] a, double[] b, double rad, int seg = 8, double[] col = null)
        {
            col = col ?? new double[] { 1, 1, 1 };
            var d = new[] { b[0] - a[0], b[1] - a[1], b[2] - a[2] };
            double len = FxMath.Hypot(d[0], d[1], d[2]);
            if (len < 1e-6) return g;
            var w = new[] { d[0] / len, d[1] / len, d[2] / len };
            var reference = Math.Abs(w[2]) < 0.9 ? new double[] { 0, 0, 1 } : new double[] { 1, 0, 0 };
            var u = new[]
            {
                w[1] * reference[2] - w[2] * reference[1],
                w[2] * reference[0] - w[0] * reference[2],
                w[0] * reference[1] - w[1] * reference[0],
            };
            double ul = FxMath.Hypot(u[0], u[1], u[2]);
            u = new[] { u[0] / ul, u[1] / ul, u[2] / ul };
            var v = new[]
            {
                w[1] * u[2] - w[2] * u[1],
                w[2] * u[0] - w[0] * u[2],
                w[0] * u[1] - w[1] * u[0],
            };
            double[] Ring(int k)
            {
                double t = ((double)k / seg) * Math.PI * 2, cs = DetMath.Cos(t), sn = DetMath.Sin(t);
                return new[] { u[0] * cs + v[0] * sn, u[1] * cs + v[1] * sn, u[2] * cs + v[2] * sn };
            }
            for (int k = 0; k < seg; k++)
            {
                var n0 = Ring(k);
                var n1 = Ring(k + 1);
                double[] P(double[] bas, double[] n) => new[] { bas[0] + n[0] * rad, bas[1] + n[1] * rad, bas[2] + n[2] * rad };
                g.Quad(new[] { P(a, n0), P(a, n1), P(b, n1), P(b, n0) }, null, new[] { n0, n1, n1, n0 }, col);
            }
            foreach (var (end, sgn) in new[] { (a, -1), (b, 1) })
            {
                var n = new[] { w[0] * sgn, w[1] * sgn, w[2] * sgn };
                for (int k = 0; k < seg; k++)
                {
                    var r0 = Ring(k);
                    var r1 = Ring(k + 1);
                    var p0 = new[] { end[0] + r0[0] * rad, end[1] + r0[1] * rad, end[2] + r0[2] * rad };
                    var p1 = new[] { end[0] + r1[0] * rad, end[1] + r1[1] * rad, end[2] + r1[2] * rad };
                    g.Tri(sgn > 0 ? new[] { end, p0, p1 } : new[] { end, p1, p0 }, n, col);
                }
            }
            return g;
        }

        static readonly HashSet<string> DEVICE_KINDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "crate", "platform", "mound", "blower", "turret", "waterPlatform", "bush", "sealedFloor", "cannon",
        };

        /// <summary>站在已建地块上的关卡装置（分隔墙上的也算）。</summary>
        public static List<BoardDevice> StageDevices(Dictionary<string, object> stage, List<List<BoardTile>> grid)
        {
            var list = Get(stage, "devices") as List<object> ?? new List<object>();
            var outp = new List<BoardDevice>();
            foreach (var dRaw in list)
            {
                if (!(dRaw is Dictionary<string, object> d)) continue;
                if (!(Get(d, "pos") is List<object> pos) || pos.Count < 2 || !IsInt(pos[0]) || !IsInt(pos[1])) continue;
                string role = Get(d, "role") as string;
                if (role == null || !DEVICE_KINDS.Contains(role)) continue;
                bool active = Get(d, "active") is bool ba ? ba : !Truthy(Get(d, "hidden"));
                if (!active) continue;
                int r = (int)(double)pos[0], c = (int)(double)pos[1];
                if (r < 0 || r >= grid.Count || c < 0 || c >= grid[r].Count) continue;
                var t = grid[r][c];
                if (!t.drawn) continue;
                var dirV = Get(d, "dir") as string;
                string dir = dirV == "UP" || dirV == "DOWN" || dirV == "LEFT" || dirV == "RIGHT" ? dirV : "UP";
                var range = Get(d, "rangeTiles") as List<object>;
                object key = Truthy(Get(d, "key")) ? Get(d, "key") : null;
                object alias = Truthy(Get(d, "alias")) ? Get(d, "alias") : null;
                outp.Add(new BoardDevice
                {
                    kind = role, r = r, c = c, dir = dir, z0 = t.h, key = key, alias = alias,
                    rangeTiles = range,
                });
            }
            return outp;
        }

        public static double DeviceH(string kind)
            => kind == "platform" ? Style.TILE_H["platform"]
             : kind == "sealedFloor" ? 0.05
             : kind == "waterPlatform" ? 0.2
             : 0.2;

        static void SlabDevice(BoardGeom boardG, BoardGeom decalG, Dictionary<string, BoardSurface> UVT, BoardDevice d,
            List<List<BoardTile>> grid, double foot)
        {
            double size = d.kind == "sealedFloor" ? 0.92 : 0.94;
            double h = DeviceH(d.kind);
            double zt = grid[d.r][d.c].h + h, z0 = grid[d.r][d.c].h - foot;
            double a = size / 2, x0 = d.c - a, x1 = d.c + a, y0 = d.r - a, y1 = d.r + a;
            var topSurf = d.kind == "sealedFloor" ? null : UVT["plateS"];
            if (topSurf != null)
                boardG.Quad(new[]
                {
                    new[] { x0, y0, zt }, new[] { x1, y0, zt }, new[] { x1, y1, zt }, new[] { x0, y1, zt },
                }, VfxBoardAtlas.SurfaceUV(topSurf), new double[] { 0, 0, 1 }, new double[] { 1.02, 1.02, 1.02 });
            else
                decalG.Quad(new[]
                {
                    new[] { x0, y0, zt }, new[] { x1, y0, zt }, new[] { x1, y1, zt }, new[] { x0, y1, zt },
                }, VfxBoardAtlas.SurfaceUV(UVT["hazardX"]), new double[] { 0, 0, 1 }, new double[] { 1, 1, 1 });
            var side = UVT["graySide"];
            foreach (var dir in DIR_NAMES)
            {
                var uv = VfxBoardAtlas.SurfaceUV(side, VfxBoardAtlas.SideRect(side, size, h + foot));
                boardG.Quad(SideCorners(dir, x0, x1, y0, y1, z0, zt), uv, NrmOf(dir),
                    new[]
                    {
                        new double[] { 0.5, 0.53, 0.56 }, new double[] { 0.5, 0.53, 0.56 },
                        new double[] { 0.85, 0.88, 0.9 }, new double[] { 0.85, 0.88, 0.9 },
                    });
            }
        }

        /// <summary>OBJ（Unity Y-up，X 镜像）→ 棋盘空间（x=col, y=row, z=up）。</summary>
        public static (float[] position, float[] normal) ObjToBoard(float[] position, float[] normal, double s = 1)
        {
            var pos = new float[position.Length];
            var nrm = normal == null ? null : new float[normal.Length];
            for (int i = 0; i < position.Length; i += 3)
            {
                pos[i] = (float)(-position[i] * s);
                pos[i + 1] = (float)(position[i + 2] * s);
                pos[i + 2] = (float)(position[i + 1] * s);
                if (nrm != null)
                {
                    nrm[i] = (float)(-normal[i]);
                    nrm[i + 1] = normal[i + 2];
                    nrm[i + 2] = normal[i + 1];
                }
            }
            return (pos, nrm);
        }

        /// <summary>把（棋盘空间的）网格按盒投影 UV 到 atlas 面：朝上的用 top，其余用 side。</summary>
        public static (float[] uv, double[] bounds) BoxProjectUv(float[] p, float[] n, BoardSurface top, BoardSurface side)
        {
            double x0 = double.PositiveInfinity, x1 = double.NegativeInfinity;
            double y0 = double.PositiveInfinity, y1 = double.NegativeInfinity;
            double z0 = double.PositiveInfinity, z1 = double.NegativeInfinity;
            for (int i = 0; i < p.Length; i += 3)
            {
                x0 = Math.Min(x0, p[i]); x1 = Math.Max(x1, p[i]);
                y0 = Math.Min(y0, p[i + 1]); y1 = Math.Max(y1, p[i + 1]);
                z0 = Math.Min(z0, p[i + 2]); z1 = Math.Max(z1, p[i + 2]);
            }
            var uvTop = VfxBoardAtlas.SurfaceUV(top);
            var uvSide = VfxBoardAtlas.SurfaceUV(side);
            var outp = new float[(p.Length / 3) * 2];
            for (int i = 0, j = 0; i < p.Length; i += 3, j += 2)
            {
                double nx = n != null ? n[i] : 0, ny = n != null ? n[i + 1] : 0, nz = n != null ? n[i + 2] : 1;
                double[] uv;
                if (nz > 0.6)
                    uv = UvAt(uvTop, (p[i] - x0) / (x1 - x0 == 0 ? 1 : x1 - x0),
                        (p[i + 1] - y0) / (y1 - y0 == 0 ? 1 : y1 - y0));
                else
                {
                    double fy = (p[i + 2] - z0) / (z1 - z0 == 0 ? 1 : z1 - z0);
                    double fx;
                    if (Math.Abs(nx) >= Math.Abs(ny))
                        fx = nx > 0 ? (p[i + 1] - y0) / (y1 - y0 == 0 ? 1 : y1 - y0)
                                    : (y1 - p[i + 1]) / (y1 - y0 == 0 ? 1 : y1 - y0);
                    else
                        fx = ny < 0 ? (p[i] - x0) / (x1 - x0 == 0 ? 1 : x1 - x0)
                                    : (x1 - p[i]) / (x1 - x0 == 0 ? 1 : x1 - x0);
                    uv = UvAt(uvSide, fx, fy);
                }
                outp[j] = (float)uv[0];
                outp[j + 1] = (float)uv[1];
            }
            return (outp, new[] { x0, x1, y0, y1, z0, z1 });
        }
    }
}
