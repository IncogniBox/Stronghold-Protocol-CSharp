// Stronghold.Sim / Sim/Render/VfxTiles.cs
//
// 逐行移植自 public/js/render/tiles.js 的纯逻辑切片：棋盘深度键、stage 解析（每格信息 + 距离衰减 + 高台拼片）、
// 条纹高亮线段、设备盒、四边形分组/画家排序、颜色混合。TileField / 网格构建（PIXI）留在渲染层。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class VfxTiles
    {
        public const double PLAYABLE_DIST = 2;
        public const double CLIFF_DEPTH = 0.62;
        public const double EXPOSURE = 1.12;
        public const double STRIPE_STEP = 0.2;

        public static readonly Dictionary<string, double> ROW_KEY = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["blocks"] = 0, ["devices"] = 0.01, ["surface"] = 0.02,
        };

        public static readonly Dictionary<string, object> PLANE = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x0"] = -16.0, ["x1"] = 36.0, ["y0"] = -10.0, ["y1"] = 32.0, ["cell"] = 1.0,
        };

        /// <summary>设备角色的贴图盒：角色 → 尺寸 / 高度 / 顶面与侧面材质。</summary>
        public static readonly Dictionary<string, object> DEVICE_BOX = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["crate"] = Box(0.84, 0.74, "crateTop", "crateSide"),
            ["platform"] = Box(0.94, Style.TILE_H["platform"], "platformTop", "forbidSide"),
            ["waterPlatform"] = Box(0.94, 0.2, "platformTop", "lowSide"),
            ["sealedFloor"] = Box(0.92, 0.05, "sealed", "forbidSide"),
            ["blower"] = Box(0.86, 0.28, "blowerTop", "forbidSide"),
            ["turret"] = Box(0.72, 0.34, "turretTop", "forbidSide"),
            ["cannon"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cannon"] = true, ["size"] = 0.55, ["height"] = 0.62, ["top"] = "turretTop", ["side"] = "forbidSide",
            },
        };

        static readonly Regex PEN_RECT_STRIP = new Regex(@"[()\s]", RegexOptions.CultureInvariant);

        static Dictionary<string, object> Box(double size, double height, string top, string side)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["size"] = size, ["height"] = height, ["top"] = top, ["side"] = side,
            };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static double Num(object v)
        {
            if (v == null) return double.NaN;
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s) return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            return double.NaN;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static double JsRound(double x)
        {
            var r = Math.Floor(x + 0.5);
            return r == 0 && x < 0 ? -0.0 : r;
        }

        static int Int0(object v)
        {
            double d = Num(v);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            return (int)d;
        }

        /// <summary>块行 row 的深度键（单位层 zIndex）：该行的远边。</summary>
        public static double RowDepthKey(VfxUnits.IDepthCam cam, double row) => -cam.DepthOf(0, row + 0.5, 0) * 100;

        /// <summary>门/目标盒（低格）的深度键：行块之后、站在盒里的单位之前。</summary>
        public static double BoxDepthKey(VfxUnits.IDepthCam cam, double row) => -cam.DepthOf(0, row + 0.45, 0) * 100;

        /// <summary>把 configBlackBoard 的 "((r0,c0),(r1,c1))" 解析成矩形；格式不对返回 null。</summary>
        public static Rect ParsePenRect(object v)
        {
            if (!(v is string s)) return null;
            var parts = PEN_RECT_STRIP.Replace(s, "").Split(',');
            if (parts.Length != 4) return null;
            var n = new int[4];
            for (int i = 0; i < 4; i++)
            {
                if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return null;
                if (double.IsNaN(d) || double.IsInfinity(d) || Math.Floor(d) != d) return null;
                n[i] = (int)d;
            }
            return new Rect(Math.Min(n[0], n[2]), Math.Max(n[0], n[2]), Math.Min(n[1], n[3]), Math.Max(n[1], n[3]));
        }

        /// <summary>0.4 官方棋盘固定 19×21。</summary>
        public const int ROWS = 19, COLS = 21;
        /// <summary>怪潮等待区（render/pen.js PEN_RECT）。</summary>
        public static readonly Rect PEN_RECT = new Rect(14, 18, 7, 13);

        /// <summary>怪潮等待区（自定 enemy_place_rect 优先，否则固定的 PEN_RECT）。</summary>
        public static List<Rect> PenRects(Dictionary<string, object> stage)
        {
            var outp = new List<Rect>();
            var custom = ParsePenRect(Get(Get(stage, "config") as Dictionary<string, object>, "enemy_place_rect"));
            outp.Add(custom ?? PEN_RECT);
            return outp;
        }

        /// <summary>解析后的棋盘：行 × 列的地格。</summary>
        public sealed class ParsedGrid
        {
            public List<object> Rows = new List<object>();

            public Dictionary<string, object> Tile(int r, int c)
            {
                if (r < 0 || r >= Rows.Count) return null;
                var row = Rows[r] as List<object>;
                return row != null && c >= 0 && c < row.Count ? row[c] as Dictionary<string, object> : null;
            }

            public int[] Size() => new[] { ROWS, COLS };
        }

        /// <summary>把一个 stage 记录解析成每格信息网格（容忍缺字段 / 坏数据）。</summary>
        public static ParsedGrid ParseStage(Dictionary<string, object> stage, double[] band = null,
            double[] field = null)
        {
            field = field ?? new[] { 0.0, 13.0 };
            int R = ROWS, C = COLS;
            double b0 = band != null && band.Length > 0 ? band[0] : 0;
            double b1 = band != null && band.Length > 1 ? band[1] : R - 1;
            var rows = Arr(Get(stage, "rows"));
            var legend = Get(stage, "tiles") as Dictionary<string, object>;
            var grid = new ParsedGrid();
            for (int r = 0; r < R; r++)
            {
                string line = r < rows.Count && rows[r] is string s ? s : "";
                var row = new List<object>();
                for (int c = 0; c < C; c++)
                {
                    string g = c < line.Length ? line[c].ToString() : "#";
                    if (!Style.GLYPH.TryGetValue(g, out var def))
                    {
                        var entry = Get(legend, g) as Dictionary<string, object>;
                        var byKey = Style.TILEKEY_GLYPH.TryGetValue(JsStr(Get(entry, "tileKey")), out var kg) ? kg : null;
                        g = byKey ?? (Equals(Get(entry, "height"), "HIGH") ? "#" : "R");
                        def = Style.GLYPH[g];
                    }
                    bool inBand = r >= b0 && r <= b1;
                    bool scenery = r < field[0] || r > field[1];
                    row.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["r"] = (double)r, ["c"] = (double)c, ["glyph"] = g,
                        ["mat"] = def.mat, ["hClass"] = def.h,
                        ["h"] = def.h != null && Style.TILE_H.TryGetValue(def.h, out var hv) ? hv : 0.0,
                        ["playable"] = inBand && !scenery && g != "#" && g != "X",
                        ["inBand"] = inBand, ["scenery"] = scenery,
                        ["dist"] = 0.0, ["alpha"] = 1.0, ["drawn"] = true, ["focus"] = true,
                    });
                }
                grid.Rows.Add(row);
            }
            // 怪潮等待区的地面玻璃
            foreach (var pen in PenRects(stage))
                for (int r = pen.r0; r <= pen.r1; r++)
                    for (int c = pen.c0; c <= pen.c1; c++)
                    {
                        var t = grid.Tile(r, c);
                        if (t != null && (Equals(Get(t, "glyph"), "f") || Equals(Get(t, "glyph"), "p"))) t["mat"] = "penGlass";
                    }
            // 到最近可部署格的切比雪夫距离（用于边缘淡出/跳过）
            const double INF = 99;
            foreach (var rowRaw in grid.Rows)
                foreach (var tRaw in (List<object>)rowRaw)
                {
                    var t = (Dictionary<string, object>)tRaw;
                    t["dist"] = Truthy(t["playable"]) ? 0.0 : INF;
                }
            for (int pass = 0; pass < PLAYABLE_DIST + 1; pass++)
                for (int r = 0; r < R; r++)
                    for (int c = 0; c < C; c++)
                    {
                        var t = grid.Tile(r, c);
                        if (Num(Get(t, "dist")) == 0) continue;
                        double best = Num(Get(t, "dist"));
                        for (int dr = -1; dr <= 1; dr++)
                            for (int dc = -1; dc <= 1; dc++)
                            {
                                var n = grid.Tile(r + dr, c + dc);
                                if (n != null && Num(Get(n, "dist")) + 1 < best) best = Num(Get(n, "dist")) + 1;
                            }
                        t["dist"] = best;
                    }
            foreach (var rowRaw in grid.Rows)
                foreach (var tRaw in (List<object>)rowRaw)
                {
                    var t = (Dictionary<string, object>)tRaw;
                    double dist = Num(Get(t, "dist"));
                    t["drawn"] = Truthy(t["inBand"]) && (dist <= PLAYABLE_DIST || (Truthy(t["scenery"]) && !Equals(Get(t, "glyph"), "#")));
                    t["alpha"] = dist == 0 ? 1.0 : dist == 1 ? 0.92 : 0.5;
                    if (Equals(Get(t, "glyph"), "#") && dist >= 2) t["mat"] = "margin";
                }
            // 高台拼片：按连通性决定 top（贴图上方 = 该格远边）
            bool Wall(int r, int c)
            {
                var n = grid.Tile(r, c);
                return n != null && Truthy(n["drawn"]) && Equals(Get(n, "glyph"), "h");
            }
            foreach (var rowRaw in grid.Rows)
                foreach (var tRaw in (List<object>)rowRaw)
                {
                    var t = (Dictionary<string, object>)tRaw;
                    if (!Equals(Get(t, "glyph"), "h") || !Truthy(t["drawn"])) continue;
                    int r = (int)Num(Get(t, "r")), c = (int)Num(Get(t, "c"));
                    bool l2 = Wall(r, c - 1), rt = Wall(r, c + 1);
                    if (l2 || rt) t["top"] = l2 && rt ? "wallM" : rt ? "wallL" : "wallR";
                    else
                    {
                        bool near = Wall(r - 1, c), far = Wall(r + 1, c);
                        t["top"] = near && far ? "wallVM" : far ? "wallB" : near ? "wallT" : "wall";
                    }
                }
            return grid;
        }

        /// <summary>解析网格覆盖的 [rows, cols]。</summary>
        public static int[] GridSize(ParsedGrid G) => G.Size();

        /// <summary>对角条纹（x − y = const）裁进格 (r,c) 的顶面；返回 [xa, ya, xb, yb] 段。</summary>
        public static List<object> StripeSegments(int r, int c, double inset = 0.05, double step = STRIPE_STEP)
        {
            double a = 0.5 - inset;
            double x0 = c - a, x1 = c + a, y0 = r - a, y1 = r + a;
            var outp = new List<object>();
            for (double d = (x0 - y1) + step / 2; d < x1 - y0; d += step)
            {
                double xa = Math.Max(x0, y0 + d), xb = Math.Min(x1, y1 + d);
                if (xb - xa > 1e-4) outp.Add(new List<object> { xa, xa - d, xb, xb - d });
            }
            return outp;
        }

        /// <summary>战斗设备 defId → 贴图盒（识别不到 null）。</summary>
        public static Dictionary<string, object> DeviceBoxOf(object defId)
        {
            string k = defId == null || !Truthy(defId) ? "" : JsStr(defId);
            if (k.Contains("accrate") || k.Contains("crate")) return DEVICE_BOX["crate"] as Dictionary<string, object>;
            if (k.Contains("cnnon")) return DEVICE_BOX["cannon"] as Dictionary<string, object>;
            if (k.Contains("aclasert") || k.Contains("turret")) return DEVICE_BOX["turret"] as Dictionary<string, object>;
            if (k.Contains("achplat") || k.Contains("plat")) return DEVICE_BOX["platform"] as Dictionary<string, object>;
            if (k.Contains("blower")) return DEVICE_BOX["blower"] as Dictionary<string, object>;
            return null;
        }

        /// <summary>地面四边形与抬升块四边形按行分组（每行与单位一起深度排序）。</summary>
        public sealed class QuadGroups
        {
            public List<object> Ground = new List<object>();
            public List<KeyValuePair<object, List<object>>> Rows = new List<KeyValuePair<object, List<object>>>();
        }

        public static QuadGroups SplitQuadGroups(List<object> quads)
        {
            var outp = new QuadGroups();
            foreach (var qRaw in quads)
            {
                var q = Obj(qRaw);
                if (q == null || !Equals(Get(q, "kind"), "block")) { outp.Ground.Add(qRaw); continue; }
                object rowKey = Get(q, "row");
                var list = outp.Rows.Find(kv => Equals(kv.Key, rowKey)).Value;
                if (list == null)
                {
                    list = new List<object>();
                    outp.Rows.Add(new KeyValuePair<object, List<object>>(rowKey, list));
                }
                list.Add(qRaw);
            }
            return outp;
        }

        /// <summary>画家顺序（原地）：悬崖→低格→块，远→近，行内按离相机列的距离。</summary>
        public static void SortQuadOrder(List<int> order, List<object> qs, double camX)
        {
            int Kind(Dictionary<string, object> q)
                => Equals(Get(q, "kind"), "cliff") ? 0 : Equals(Get(q, "kind"), "low") ? 1 : 2;
            int Cmp(int a, int b)
            {
                var A = Obj(qs[a]);
                var B = Obj(qs[b]);
                int ka = Kind(A), kb = Kind(B);
                if (ka != kb) return ka - kb;
                double arow = Num(Get(A, "row")), brow = Num(Get(B, "row"));
                double acol = Num(Get(A, "col")), bcol = Num(Get(B, "col"));
                double aorder = Num(Get(A, "order")), border = Num(Get(B, "order"));
                if (ka == 2 || ka == 0)
                {
                    if (arow != brow) return brow.CompareTo(arow);
                    double da = Math.Abs(acol - camX), db = Math.Abs(bcol - camX);
                    if (da != db) return db.CompareTo(da);
                    if (acol != bcol) return acol.CompareTo(bcol);
                    return border.CompareTo(aorder);
                }
                int c0 = brow.CompareTo(arow);
                if (c0 != 0) return c0;
                int c1 = acol.CompareTo(bcol);
                if (c1 != 0) return c1;
                return border.CompareTo(aorder);
            }
            // 稳定排序（JS Array.sort 稳定）：相等时保留原顺序
            var sorted = new List<int>(order);
            var idx = new Dictionary<int, int>();
            for (int i = 0; i < sorted.Count; i++) idx[sorted[i]] = i;
            sorted.Sort((a, b) => { int c = Cmp(a, b); return c != 0 ? c : idx[a].CompareTo(idx[b]); });
            order.Clear();
            order.AddRange(sorted);
        }

        /// <summary>0xRRGGBB 两色按 t 混合（JS Math.round 语义）。</summary>
        public static double MixColor(double a, double b, double t)
        {
            double k = Math.Max(0, Math.Min(1, t));
            int ai = (int)a, bi = (int)b;
            int ar = (ai >> 16) & 255, ag = (ai >> 8) & 255, ab = ai & 255;
            int br = (bi >> 16) & 255, bg = (bi >> 8) & 255, bb = bi & 255;
            int r = (int)JsRound(ar + (br - ar) * k);
            int g = (int)JsRound(ag + (bg - ag) * k);
            int bl = (int)JsRound(ab + (bb - ab) * k);
            return (r << 16) | (g << 8) | bl;
        }

        static string JsStr(object v) => VfxSkills.StrKey(v);

        // ---- 网格构建（纯数据；相机注入） ------------------------------------------------------------------------------

        public static readonly Dictionary<string, string> SIDE_MAT = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["wall"] = "wallSide", ["forbid"] = "forbidSide", ["forbid2"] = "forbidSide", ["sep"] = "sepSide",
            ["hand"] = "benchSide", ["temp"] = "benchSideTemp", ["fence"] = "fenceSide", ["margin"] = "forbidSide",
        };

        static int Hash2(int r, int c)
        {
            int x = unchecked(r * 73856093) ^ unchecked(c * 19349663);
            return unchecked((int)((uint)x % 7));
        }

        /// <summary>材质的随机变体（road/road2/road3 等；高台拼片优先）。</summary>
        public static string VariantMat(Dictionary<string, object> t)
        {
            if (Truthy(Get(t, "top"))) return Get(t, "top") as string;
            int h = Hash2((int)Num(Get(t, "r")), (int)Num(Get(t, "c")));
            switch (Get(t, "mat") as string)
            {
                case "road": return h < 3 ? "road" : h < 5 ? "road2" : "road3";
                case "roadN": return h < 4 ? "roadN" : "roadN2";
                case "floor": return h < 4 ? "floor" : "floor2";
                case "forbid": return h < 4 ? "forbid" : "forbid2";
                case "infection": return h < 4 ? "infection" : "infection2";
                default: return Get(t, "mat") as string;
            }
        }

        /// <summary>方块某一侧面的四个角（S/E/W/N）。</summary>
        public static List<object> SidePts(string dir, double x0, double x1, double y0, double y1, double zt, double zb)
        {
            switch (dir)
            {
                case "S":
                    return new List<object> {
                        new List<object> { x0, y0, zt }, new List<object> { x1, y0, zt },
                        new List<object> { x1, y0, zb }, new List<object> { x0, y0, zb } };
                case "E":
                    return new List<object> {
                        new List<object> { x1, y0, zt }, new List<object> { x1, y1, zt },
                        new List<object> { x1, y1, zb }, new List<object> { x1, y0, zb } };
                case "W":
                    return new List<object> {
                        new List<object> { x0, y1, zt }, new List<object> { x0, y0, zt },
                        new List<object> { x0, y0, zb }, new List<object> { x0, y1, zb } };
                default:
                    return new List<object> {
                        new List<object> { x0, y1, zt }, new List<object> { x1, y1, zt },
                        new List<object> { x1, y1, zb }, new List<object> { x0, y1, zb } };
            }
        }

        static object UvOf(Dictionary<string, object> uv, string mat)
            => uv != null && mat != null && uv.TryGetValue(mat, out var u) ? u : (uv != null && uv.TryGetValue("blank", out var b) ? b : new List<object> { 0.0, 0.0, 0.0, 0.0 });

        /// <summary>棋盘几何四边形（低格 / 块 / 悬崖）。</summary>
        public static List<object> BuildTileQuads(ParsedGrid G, Dictionary<string, object> uv)
        {
            var quads = new List<object>();
            int R = G.Size()[0], C = G.Size()[1];
            void Add(string kind, string mat, List<object> pts, double shade, double alpha, double order, object faceDir,
                Dictionary<string, object> tile)
            {
                double c = Num(Get(tile, "c"));
                double fx = Equals(faceDir, "E") ? c + 0.5 : Equals(faceDir, "W") ? c - 0.5 : c;
                quads.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = kind, ["pts"] = pts, ["u"] = UvOf(uv, mat), ["shade"] = shade, ["alpha"] = alpha,
                    ["order"] = order, ["faceDir"] = faceDir, ["row"] = Num(Get(tile, "r")), ["col"] = c, ["fx"] = fx,
                });
            }
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var t = G.Tile(r, c);
                    if (t == null || !Truthy(Get(t, "drawn"))) continue;
                    double H = Num(Get(t, "h"));
                    double x0 = c - 0.5, x1 = c + 0.5, y0 = r - 0.5, y1 = r + 0.5;
                    string topMat = VariantMat(t);
                    double dim = Truthy(Get(t, "scenery")) ? 0.36 : Truthy(Get(t, "focus")) ? 1 : 0.58;
                    Add(H > 0 ? "block" : "low", topMat, new List<object>
                    {
                        new List<object> { x0, y1, H }, new List<object> { x1, y1, H },
                        new List<object> { x1, y0, H }, new List<object> { x0, y0, H },
                    }, dim, Num(Get(t, "alpha")), 0, 0.0, t);
                    string sideMat = SIDE_MAT.TryGetValue(Get(t, "mat") as string ?? "", out var sm) ? sm
                        : SIDE_MAT.TryGetValue(Get(t, "hClass") as string ?? "", out var sm2) ? sm2 : "lowSide";
                    foreach (var dirRaw in new[] { "S", "E", "W" })
                    {
                        int dr = dirRaw == "S" ? -1 : 0;
                        int dc = dirRaw == "E" ? 1 : dirRaw == "W" ? -1 : 0;
                        var n = G.Tile(r + dr, c + dc);
                        bool nDrawn = n != null && Truthy(Get(n, "drawn"));
                        double nh = nDrawn ? Num(Get(n, "h")) : -CLIFF_DEPTH;
                        if (H > (nDrawn ? nh : 0) + 1e-6)
                        {
                            double zb = nDrawn ? nh : 0;
                            Add(H > 0 ? "block" : "low", sideMat,
                                SidePts(dirRaw, x0, x1, y0, y1, H, zb),
                                (dirRaw == "S" ? 0.86 : 0.66) * dim, Num(Get(t, "alpha")), 1, dirRaw, t);
                        }
                        if (!nDrawn)
                            Add("cliff", "cliff", SidePts(dirRaw, x0, x1, y0, y1, 0, -CLIFF_DEPTH),
                                (dirRaw == "S" ? 0.9 : 0.62) * dim, Num(Get(t, "alpha")), 1, dirRaw, t);
                    }
                }
            return quads;
        }

        /// <summary>贴着地面的背板平面（混凝土），带接触阴影。</summary>
        public static List<object> BuildPlaneQuads(ParsedGrid G, double tilesPerRepeat = 5)
        {
            var quads = new List<object>();
            double T = Math.Max(1, double.IsNaN(tilesPerRepeat) || tilesPerRepeat == 0 ? 5 : tilesPerRepeat);
            double z = -CLIFF_DEPTH;
            int R = G.Size()[0], C = G.Size()[1];
            var drawn = new List<double[]>();
            for (int r = 0; r < R; r++)
                for (int c = 0; c < C; c++)
                {
                    var t = G.Tile(r, c);
                    if (t != null && Truthy(Get(t, "drawn"))) drawn.Add(new[] { (double)c, (double)r });
                }
            double Occl(double x, double y)
            {
                if (drawn.Count == 0) return 1;
                double best = double.PositiveInfinity;
                foreach (var cr in drawn)
                {
                    double dx = Math.Max(0, Math.Abs(x - cr[0]) - 0.5), dy = Math.Max(0, Math.Abs(y - cr[1]) - 0.5);
                    double d = dx * dx + dy * dy;
                    if (d < best) best = d;
                }
                double dist = Math.Sqrt(best);
                return (1 - 0.6 * Math.Exp(-dist / 0.9)) * (0.42 + 0.58 * Math.Exp(-dist / 7));
            }
            var cache = new Dictionary<double, double>();
            double Ao(double x, double y)
            {
                double k = x * 1000 + y;
                if (!cache.TryGetValue(k, out var v)) { v = Occl(x, y); cache[k] = v; }
                return v;
            }
            double S = Num(PLANE["cell"]);
            double x1p = Num(PLANE["x1"]) + Math.Max(0, C - 21);
            double y1p = Num(PLANE["y1"]) + Math.Max(0, R - 19);
            for (double y = Num(PLANE["y0"]); y < y1p; y += S)
                for (double x = Num(PLANE["x0"]); x < x1p; x += S)
                {
                    double xa = x - 0.5, xb = x - 0.5 + S, ya = y - 0.5, yb = y - 0.5 + S;
                    quads.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["kind"] = "plane", ["row"] = y, ["col"] = x, ["order"] = 0.0, ["faceDir"] = 0.0,
                        ["alpha"] = 1.0, ["shade"] = 0.62,
                        ["pts"] = new List<object>
                        {
                            new List<object> { xa, yb, z }, new List<object> { xb, yb, z },
                            new List<object> { xb, ya, z }, new List<object> { xa, ya, z },
                        },
                        ["u"] = new List<object> { xa / T, -yb / T, xb / T, -ya / T },
                        ["ao"] = new List<object> { Ao(xa, yb), Ao(xb, yb), Ao(xb, ya), Ao(xa, ya) },
                    });
                }
            return quads;
        }

        /// <summary>有贴图的盒子（顶 + S/E/W 侧面）追加到 quads。</summary>
        public static void BoxQuads(List<object> quads, Dictionary<string, object> uv, double cx, double cy, double z0,
            double size, double height, string topMat, string sideMat, Dictionary<string, object> o = null)
        {
            o = o ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double a = size / 2;
            double x0 = cx - a, x1 = cx + a, y0 = cy - a, y1 = cy + a, zt = z0 + height;
            object top = UvOf(uv, topMat), side = UvOf(uv, sideMat);
            var baseQ = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = Get(o, "kind") as string ?? "block",
                ["row"] = Get(o, "row") ?? JsRound(cy),
                ["col"] = Get(o, "col") ?? JsRound(cx),
                ["alpha"] = Get(o, "alpha") ?? 1.0,
            };
            void Push(List<object> pts, object u, double shade, double order, object faceDir, double fx, bool rotTop)
            {
                var q = new Dictionary<string, object>(baseQ, StringComparer.Ordinal)
                {
                    ["pts"] = pts, ["u"] = u, ["shade"] = shade, ["order"] = order, ["faceDir"] = faceDir,
                };
                if (rotTop) q["rot"] = (double)Int0(Get(o, "rot"));
                else q["fx"] = fx;
                quads.Add(q);
            }
            Push(SidePts("S", x0, x1, y0, y1, zt, z0), side, 0.86, 1, "S", cx, false);
            Push(SidePts("E", x0, x1, y0, y1, zt, z0), side, 0.64, 1, "E", x1, false);
            Push(SidePts("W", x0, x1, y0, y1, zt, z0), side, 0.64, 1, "W", x0, false);
            Push(new List<object>
            {
                new List<object> { x0, y1, zt }, new List<object> { x1, y1, zt },
                new List<object> { x1, y0, zt }, new List<object> { x0, y0, zt },
            }, top, 1, 0, 0.0, cx, true);
        }

        public interface IMeshCam
        {
            double Tx { get; }
            void Project(double x, double y, double z, MeshPoint outp);
        }

        public sealed class MeshPoint
        {
            public double x, y, s, depth;
        }

        /// <summary>一个待投影的网格记录（Float32 缓冲语义）。</summary>
        public sealed class MeshRec
        {
            public List<object> Quads = new List<object>();
            public float[] Pos, Uvq, Col;
            public int[] Idx, Order;
            public bool NoSort;
        }

        /// <summary>用相机把网格四边形写成顶点/索引缓冲（透视校正 UV、雾、聚光、画家顺序）。</summary>
        public static void ProjectMesh(IMeshCam cam, MeshRec m, Dictionary<string, object> light, MeshPoint p = null)
        {
            var qs = m.Quads;
            int n = qs.Count;
            if (n == 0) return;
            p = p ?? new MeshPoint();
            double camX = cam.Tx;
            double fogNear = Num(Get(light, "fogNear")), fogFar = Num(Get(light, "fogFar"));
            double lcx = Num(Get(light, "lcx")), lcy = Num(Get(light, "lcy"));
            double lrx = Num(Get(light, "lrx")), lry = Num(Get(light, "lry"));
            int[][] UVK = { new[] { 0, 1 }, new[] { 2, 1 }, new[] { 2, 3 }, new[] { 0, 3 } };
            for (int i = 0; i < n; i++)
            {
                var q = Obj(qs[i]);
                bool visible = Num(Get(q, "alpha")) > 0;
                if (Equals(Get(q, "faceDir"), "E")) visible = visible && camX > Num(Get(q, "fx"));
                else if (Equals(Get(q, "faceDir"), "W")) visible = visible && camX < Num(Get(q, "fx"));
                var u = (List<object>)Get(q, "u");
                int rot = Int0(Get(q, "rot"));
                var pts = (List<object>)Get(q, "pts");
                for (int k = 0; k < 4; k++)
                {
                    var pt = (List<object>)pts[k];
                    cam.Project(Num(pt[0]), Num(pt[1]), Num(pt[2]), p);
                    int vi = i * 4 + k;
                    if (visible || k == 0) { m.Pos[vi * 2] = (float)p.x; m.Pos[vi * 2 + 1] = (float)p.y; }
                    else { m.Pos[vi * 2] = m.Pos[i * 8]; m.Pos[vi * 2 + 1] = m.Pos[i * 8 + 1]; }
                    double w = 1 / p.depth;
                    var uk = UVK[(k - rot + 4) & 3];
                    m.Uvq[vi * 3] = (float)(Num(u[uk[0]]) * w);
                    m.Uvq[vi * 3 + 1] = (float)(Num(u[uk[1]]) * w);
                    m.Uvq[vi * 3 + 2] = (float)w;
                    double fog = Math.Min(1, Math.Max(0, (p.depth - fogNear) / (fogFar - fogNear)));
                    double ddx = (Num(pt[0]) - lcx) / lrx, ddy = (Num(pt[1]) - lcy) / lry;
                    double spot = 1 - 0.22 * Math.Min(1, ddx * ddx + ddy * ddy);
                    double ao = Get(q, "ao") is List<object> aoL ? Num(aoL[k]) : EXPOSURE;
                    double lum = Num(Get(q, "shade")) * ao * (1 - 0.42 * fog) * spot;
                    m.Col[vi * 4] = (float)(lum * (1 - 0.06 * fog));
                    m.Col[vi * 4 + 1] = (float)lum;
                    m.Col[vi * 4 + 2] = (float)(lum * (1 + 0.05 * fog));
                    m.Col[vi * 4 + 3] = (float)Num(Get(q, "alpha"));
                }
            }
            var order = new List<int>(m.Order);
            for (int i = 0; i < n; i++) order[i] = i;
            if (!m.NoSort) SortQuadOrder(order, qs, camX);
            for (int j = 0; j < n; j++)
            {
                int i = order[j], b = i * 4, o = j * 6;
                m.Idx[o] = b; m.Idx[o + 1] = b + 1; m.Idx[o + 2] = b + 2;
                m.Idx[o + 3] = b; m.Idx[o + 4] = b + 2; m.Idx[o + 5] = b + 3;
            }
            for (int i = 0; i < n; i++) m.Order[i] = order[i];
        }

    }
}
