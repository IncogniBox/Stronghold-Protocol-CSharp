// Stronghold.Sim / Grid.cs
//
// 逐行移植自原工程 server/sim/grid.js（地块、通行性、官方 SPFA 流场 + 平滑 + 可阻挡地偏好）。
// 坐标系与原实现一致：row 0 = 最下行，col 0 = 最左列；格中心 (x=c, y=r)。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一格的地形信息（normalizeLegendEntry 的输出）。</summary>
    public sealed class TileInfo
    {
        public string glyph;
        public string key;
        public string height;   // LOW / HIGH
        public string build;    // ALL / MELEE / RANGED / NONE
        public string pass;     // ALL / FLY / NONE
        public string terrain;  // mire / smog / deepsea / infection / null
        public string special;  // start / end / telin / telout / null

        public TileInfo Clone() => (TileInfo)MemberwiseClone();
    }

    /// <summary>一个目的地的一条流场（grid.js 的 FlowField）。</summary>
    public sealed class FlowField
    {
        public int dest = -1;
        public int[] dist;
        public int[] parent;
        public int[] pen;
        public int[] next;
        public int[] official;
        public int[] cost;
        public int[] deep;
        public double[] len;          // 懒分配（fieldLength）
        public int version;
        public bool allowDiagonal;
        public bool ignore;
    }

    public sealed class Grid
    {
        public const int OBSTACLE_COST = 1000;
        public const int OB_BLOCK = 1;
        public const int OB_CRATE = 2;

        /// <summary>官方邻居顺序 GRID_FOUR_WAYS：UP(row+1)、RIGHT、DOWN、LEFT —— 不能改。</summary>
        static readonly int[][] FOUR_WAYS = { new[] { 1, 0 }, new[] { 0, 1 }, new[] { -1, 0 }, new[] { 0, -1 } };
        const int FIELD_CACHE_MAX = 64;

        public static readonly Dictionary<string, TileInfo> DEFAULT_LEGEND = BuildDefaultLegend();

        /// <summary>机制上拒绝部署的地块键（深水区）。</summary>
        public static readonly HashSet<string> DEPLOY_REFUSED_TILES = new HashSet<string>(StringComparer.Ordinal) { "tile_deepsea" };

        static readonly Dictionary<string, string> TERRAIN_BY_KEY = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tile_mire"] = "mire", ["tile_smog"] = "smog", ["tile_deepsea"] = "deepsea",
            ["tile_infection"] = "infection", ["tile_deepwater"] = "deepsea",
            ["tile_speedup"] = "speedup", ["tile_duel_grassland"] = "duelGrass",
        };
        static readonly Dictionary<string, string> SPECIAL_BY_KEY = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tile_start"] = "start", ["tile_end"] = "end", ["tile_telin"] = "telin", ["tile_telout"] = "telout",
        };

        static TileInfo T(string glyph, string height, string build, string pass, string key,
            string terrain = null, string special = null)
            => new TileInfo { glyph = glyph, height = height, build = build, pass = pass, key = key, terrain = terrain, special = special };

        static Dictionary<string, TileInfo> BuildDefaultLegend() => new Dictionary<string, TileInfo>(StringComparer.Ordinal)
        {
            ["#"] = T("#", "HIGH", "NONE", "FLY", "tile_forbidden"),
            ["X"] = T("X", "HIGH", "NONE", "NONE", "tile_forbidden"),
            ["r"] = T("r", "LOW", "ALL", "ALL", "tile_road"),
            ["R"] = T("R", "LOW", "NONE", "ALL", "tile_road"),
            ["f"] = T("f", "LOW", "NONE", "ALL", "tile_floor"),
            ["p"] = T("p", "LOW", "NONE", "ALL", "tile_floor"),
            ["h"] = T("h", "HIGH", "RANGED", "FLY", "tile_wall"),
            ["b"] = T("b", "LOW", "ALL", "FLY", "tile_fence_bound"),
            ["a"] = T("a", "HIGH", "NONE", "FLY", "tile_achand"),
            ["A"] = T("A", "HIGH", "NONE", "FLY", "tile_achand"),
            ["S"] = T("S", "LOW", "NONE", "ALL", "tile_start", special: "start"),
            ["E"] = T("E", "LOW", "NONE", "ALL", "tile_end", special: "end"),
            ["I"] = T("I", "LOW", "NONE", "ALL", "tile_telin", special: "telin"),
            ["O"] = T("O", "LOW", "NONE", "ALL", "tile_telout", special: "telout"),
            ["m"] = T("m", "LOW", "ALL", "ALL", "tile_mire", terrain: "mire"),
            ["g"] = T("g", "LOW", "ALL", "ALL", "tile_smog", terrain: "smog"),
            ["d"] = T("d", "LOW", "NONE", "ALL", "tile_deepsea", terrain: "deepsea"),
            ["i"] = T("i", "LOW", "ALL", "ALL", "tile_infection", terrain: "infection"),
            // 规程：z = tile_speedup（攻速 / 移速），w = tile_duel_grassland（双方地面隐匿）
            ["z"] = T("z", "LOW", "ALL", "ALL", "tile_speedup", terrain: "speedup"),
            ["w"] = T("w", "LOW", "ALL", "ALL", "tile_duel_grassland", terrain: "duelGrass"),
        };

        public static readonly TileInfo EMPTY_TILE = T("X", "HIGH", "NONE", "NONE", "tile_forbidden");

        public static bool IsBlockableTile(TileInfo t) => t.height == "LOW" && (t.build == "ALL" || t.build == "MELEE");

        static string NormPass(object v)
        {
            if (v is bool b) return b ? "ALL" : "NONE";
            string s = (v == null ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)).ToUpperInvariant();
            if (s == "ALL" || s == "GROUND" || s == "WALK") return "ALL";
            if (s.Contains("FLY")) return "FLY";
            if (s == "NONE" || s == "") return "NONE";
            return "ALL";
        }

        static object Get(Dictionary<string, object> e, string k)
            => e != null && e.TryGetValue(k, out var v) ? v : null;

        /// <summary>把任意已知格式的地形条目归一化为 TileInfo。</summary>
        public static TileInfo NormalizeLegendEntry(string glyph, Dictionary<string, object> e)
        {
            var baseT = DEFAULT_LEGEND.TryGetValue(glyph, out var bt)
                ? bt : T("", "LOW", "NONE", "ALL", "tile_floor");
            if (e == null)
            {
                var c0 = baseT.Clone(); c0.glyph = glyph; return c0;
            }
            string key = (Get(e, "tileKey") ?? Get(e, "key") ?? Get(e, "tile") ?? baseT.key) as string ?? baseT.key;
            object heightRaw = Get(e, "height") ?? Get(e, "heightType");
            string height = heightRaw == null ? baseT.height
                : (System.Text.RegularExpressions.Regex.IsMatch(Convert.ToString(heightRaw), "HIGH", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "HIGH" : "LOW");
            object buildRaw = Get(e, "build") ?? Get(e, "buildable") ?? Get(e, "buildableType");
            string build;
            if (DEPLOY_REFUSED_TILES.Contains(key)) build = "NONE";
            else if (buildRaw == null) build = baseT.build;
            else if (buildRaw is bool bb) build = bb ? "ALL" : "NONE";
            else build = Convert.ToString(buildRaw).ToUpperInvariant();

            string pass;
            if (Get(e, "pass") != null) pass = NormPass(Get(e, "pass"));
            else if (Get(e, "passable") != null || Get(e, "passableMask") != null)
                pass = NormPass(Get(e, "passable") ?? Get(e, "passableMask"));
            else if (Get(e, "groundPassable") != null)
            {
                bool gp = Convert.ToBoolean(Get(e, "groundPassable"));
                object fp = Get(e, "flyPassable");
                pass = gp ? "ALL" : (fp is bool fbb && !fbb ? "NONE" : "FLY");
            }
            else pass = baseT.pass;

            string terrain = (Get(e, "terrain") as string)
                ?? (TERRAIN_BY_KEY.TryGetValue(key, out var tv) ? tv : baseT.terrain);
            string special = (Get(e, "special") as string)
                ?? (SPECIAL_BY_KEY.TryGetValue(key, out var sv) ? sv : baseT.special);
            return new TileInfo { glyph = glyph, key = key, height = height, build = build, pass = pass, terrain = terrain, special = special };
        }

        public readonly object stage;
        public readonly int r0, r1, c0, c1;   // rect（含端点）
        public readonly int rows = Constants.ROWS;
        public readonly int cols = Constants.COLS;
        public readonly TileInfo[] tiles;
        public readonly byte[] unblockable;
        public readonly byte[] deepWater;
        public readonly byte[] obstacle;
        public int version;
        readonly Dictionary<string, FlowField> _fields = new Dictionary<string, FlowField>(StringComparer.Ordinal);

        /// <summary>
        /// @param rowsText 舞台的 rows（bottom-first）；缺省行为空串。
        /// @param legend   字形 → 地形条目（可为 null）。
        /// @param rect     仿真边界（含端点）。
        /// </summary>
        /// <summary>从舞台对象构造（grid.js `new Grid(stage, rect)`：rows bottom-first + legend）。</summary>
        public Grid(Dictionary<string, object> stage, int r0, int r1, int c0, int c1)
            : this(RowsOfStage(stage), LegendOfStage(stage), r0, r1, c0, c1)
        {
            this.stage = stage ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        static string[] RowsOfStage(Dictionary<string, object> stage)
        {
            if (!(SimData.Get(stage, "rows") is List<object> rows)) return new string[0];
            return rows.Select(x => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "").ToArray();
        }

        static Dictionary<string, Dictionary<string, object>> LegendOfStage(Dictionary<string, object> stage)
        {
            var outp = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (SimData.Get(stage, "legend") is Dictionary<string, object> legend)
                foreach (var kv in legend)
                    if (kv.Value is Dictionary<string, object> d) outp[kv.Key] = d;
            return outp;
        }

        public Grid(string[] rowsText, Dictionary<string, Dictionary<string, object>> legend, int r0, int r1, int c0, int c1)
        {
            this.r0 = r0; this.r1 = r1; this.c0 = c0; this.c1 = c1;
            var cache = new Dictionary<string, TileInfo>(StringComparer.Ordinal);
            TileInfo Info(string g)
            {
                if (!cache.TryGetValue(g, out var t))
                {
                    Dictionary<string, object> e = null;
                    if (legend != null) legend.TryGetValue(g, out e);
                    t = NormalizeLegendEntry(g, e);
                    cache[g] = t;
                }
                return t;
            }

            int N = Constants.ROWS * Constants.COLS;
            tiles = new TileInfo[N];
            for (int r = 0; r < Constants.ROWS; r++)
            {
                string line = rowsText != null && r < rowsText.Length && rowsText[r] != null ? rowsText[r] : "";
                for (int c = 0; c < Constants.COLS; c++)
                {
                    char g = c < line.Length ? line[c] : '\0';
                    tiles[r * Constants.COLS + c] = g != '\0' ? Info(g.ToString()) : EMPTY_TILE;
                }
            }
            unblockable = new byte[N];
            deepWater = new byte[N];
            for (int k = 0; k < N; k++)
            {
                var t = tiles[k];
                unblockable[k] = (byte)(t.pass == "ALL" && !IsBlockableTile(t) ? 1 : 0);
                deepWater[k] = (byte)(t.pass == "ALL" && t.terrain == "deepsea" ? 1 : 0);
            }
            obstacle = new byte[N];
        }

        public int Key(int r, int c) => r * Constants.COLS + c;
        public bool InBounds(int r, int c) => r >= 0 && r < Constants.ROWS && c >= 0 && c < Constants.COLS;
        public bool InRect(int r, int c) => r >= r0 && r <= r1 && c >= c0 && c <= c1;
        public TileInfo Tile(int r, int c) => InBounds(r, c) ? tiles[r * Constants.COLS + c] : EMPTY_TILE;

        /// <summary>地面单位可站 / 可放置（矩形内、地形可走、无任何障碍）。</summary>
        public bool GroundPassable(int r, int c, bool ignoreObstacles = false)
        {
            if (!InRect(r, c)) return false;
            int k = r * Constants.COLS + c;
            if (tiles[k].pass != "ALL") return false;
            return ignoreObstacles || obstacle[k] == 0;
        }

        /// <summary>流场可走：矩形内、地形可走、未被硬阻挡（箱子仍可走，代价 1000）。</summary>
        public bool Walkable(int r, int c, bool ignoreObstacles = false)
        {
            if (!InRect(r, c)) return false;
            int k = r * Constants.COLS + c;
            if (tiles[k].pass != "ALL") return false;
            return ignoreObstacles || (obstacle[k] & OB_BLOCK) == 0;
        }

        public bool FlyPassable(int r, int c) => InRect(r, c) && Tile(r, c).pass != "NONE";

        public bool CanStand(int r, int c, bool ranged = false)
        {
            var t = Tile(r, c);
            if (t.build == "NONE") return false;
            if (ranged) return t.build == "ALL" || t.build == "RANGED" || (t.height == "LOW" && t.build == "MELEE");
            if (InBounds(r, c) && (obstacle[r * Constants.COLS + c] & OB_BLOCK) != 0) return false;
            return t.height == "LOW" && (t.build == "ALL" || t.build == "MELEE");
        }

        public bool IsLow(int r, int c) => Tile(r, c).height == "LOW";
        public bool Blockable(int r, int c) => IsBlockableTile(Tile(r, c));

        public void SetObstacle(int r, int c, bool on, string kind = "block")
        {
            if (!InBounds(r, c)) return;
            int k = r * Constants.COLS + c;
            int bit = kind == "crate" ? OB_CRATE : OB_BLOCK;
            int v = on ? (obstacle[k] | bit) : (obstacle[k] & ~bit);
            if (obstacle[k] == v) return;
            obstacle[k] = (byte)v;
            version++;
            _fields.Clear();
        }

        public bool IsObstacle(int r, int c) => InBounds(r, c) && obstacle[r * Constants.COLS + c] != 0;
        public bool IsCrate(int r, int c) => InBounds(r, c) && (obstacle[r * Constants.COLS + c] & OB_CRATE) != 0;
        public bool IsBlocked(int r, int c) => InBounds(r, c) && (obstacle[r * Constants.COLS + c] & OB_BLOCK) != 0;

        public List<Cell> SpecialTiles(string kind)
        {
            var outp = new List<Cell>();
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    if (Tile(r, c).special == kind) outp.Add(new Cell(r, c));
            return outp;
        }

        // ---- 官方流场 ----

        public FlowField FlowField(int er, int ec, bool allowDiagonal = true, bool ignoreObstacles = false)
        {
            string ck = er + "," + ec + "," + (allowDiagonal ? 1 : 0) + "," + (ignoreObstacles ? 1 : 0);
            if (_fields.TryGetValue(ck, out var hit)) return hit;
            var f = BuildField(er, ec, allowDiagonal, ignoreObstacles);
            if (_fields.Count >= FIELD_CACHE_MAX)
            {
                foreach (var k0 in _fields.Keys) { _fields.Remove(k0); break; }
            }
            _fields[ck] = f;
            return f;
        }

        FlowField BuildField(int er, int ec, bool allowDiagonal, bool ignore)
        {
            int N = Constants.ROWS * Constants.COLS;
            var f = new FlowField { version = version, allowDiagonal = allowDiagonal, ignore = ignore };
            if (!InBounds(er, ec))
            {
                var none = new int[N];
                for (int i = 0; i < N; i++) none[i] = -1;
                f.dist = none; f.parent = (int[])none.Clone(); f.next = (int[])none.Clone(); f.official = (int[])none.Clone();
                f.pen = new int[N]; f.cost = new int[N]; f.deep = new int[N];
                return f;
            }
            int dest = er * Constants.COLS + ec;
            f.dest = dest;
            var unb = unblockable;
            var official = Spfa(dest, ignore, null);
            var pref = Spfa(dest, ignore, unb);
            var dist = pref.dist;

            bool Walk(int r, int c) => Walkable(r, c, ignore) && (ignore || (obstacle[r * Constants.COLS + c] & OB_CRATE) == 0);
            Func<int, int, Func<int, int, bool>, bool> ray = allowDiagonal ? (Func<int, int, Func<int, int, bool>, bool>)BresenhamClear : SegmentClear;

            var nextO = SmoothChains(official.parent, dist, (a, b) => ray(a, b, (r, c) => Walk(r, c)), null);

            var onChain = new int[N];
            for (int i = 0; i < N; i++) onChain[i] = -1;
            int from = -1, to = -1;
            bool WalkP(int r, int c)
            {
                if (!Walk(r, c)) return false;
                int k = r * Constants.COLS + c;
                return unb[k] == 0 || (onChain[k] == from && dist[k] >= dist[to]);
            }
            var nextP = SmoothChains(pref.parent, dist,
                (a, b) => { from = a; to = b; return ray(a, b, WalkP); },
                n => { for (int x = n, g = N; x >= 0 && g-- > 0; x = pref.parent[x]) onChain[x] = n; });

            var order = new List<int>();
            for (int k = 0; k < N; k++) if (dist[k] >= 0) order.Add(k);
            order.Sort((a, b) => { int d0 = dist[a] - dist[b]; return d0 != 0 ? d0 : a - b; });

            int Through(int a, int b)
            {
                int n = -unb[a];
                CrossTiles(a, b, (r, c) => { n += unb[r * Constants.COLS + c]; return true; });
                return n;
            }
            var deepW = deepWater;
            int Wet(int a, int b)
            {
                int n = -deepW[a];
                CrossTiles(a, b, (r, c) => { n += deepW[r * Constants.COLS + c]; return true; });
                return n;
            }

            var next = new int[N];
            for (int i = 0; i < N; i++) next[i] = -1;
            var cost = new int[N];
            var deep = new int[N];
            foreach (int k in order)
            {
                int o = nextO[k], p = nextP[k];
                if (o < 0) continue;
                int use = o, best = Through(k, o) + cost[o], bestWet = Wet(k, o) + deep[o];
                if (p >= 0 && p != o)
                {
                    int cp = Through(k, p) + cost[p], wp = Wet(k, p) + deep[p];
                    if (wp <= bestWet && (cp < best || (cp == best && next[o] == p && OnSegment(k, o, p))))
                    {
                        use = p; best = cp; bestWet = wp;
                    }
                }
                next[k] = use;
                cost[k] = best;
                deep[k] = bestWet;
            }
            f.dist = dist; f.parent = pref.parent; f.pen = pref.pen; f.next = next; f.official = nextO; f.cost = cost; f.deep = deep;
            return f;
        }

        struct SpfaResult { public int[] dist, parent, pen; }

        /// <summary>从 dest 出发的 FIFO SPFA（官方邻居顺序与移动代价）。penalty 非空时按 (dist, pen) 字典序松弛。</summary>
        SpfaResult Spfa(int dest, bool ignore, byte[] penalty)
        {
            int N = Constants.ROWS * Constants.COLS;
            var dist = new int[N];
            var parent = new int[N];
            for (int i = 0; i < N; i++) { dist[i] = -1; parent[i] = -1; }
            var pen = new int[N];
            var inQ = new byte[N];
            var q = new int[N * 4 + 8];
            int qh = 0, qt = 0;
            void Push(int k)
            {
                if (qt >= q.Length) { Array.Copy(q, qh, q, 0, qt - qh); qt -= qh; qh = 0; }
                q[qt++] = k;
            }
            dist[dest] = 0;
            Push(dest);
            inQ[dest] = 1;
            while (qh < qt)
            {
                int cur = q[qh++];
                inQ[cur] = 0;
                int r = cur / Constants.COLS, c = cur - r * Constants.COLS;
                for (int i = 0; i < 4; i++)
                {
                    int nr = r + FOUR_WAYS[i][0], nc = c + FOUR_WAYS[i][1];
                    if (!Walkable(nr, nc, ignore)) continue;
                    int nb = nr * Constants.COLS + nc;
                    int nd = dist[cur] + (!ignore && (obstacle[nb] & OB_CRATE) != 0 ? OBSTACLE_COST : 1);
                    int np = penalty != null ? pen[cur] + penalty[nb] : 0;
                    if (dist[nb] < 0 || nd < dist[nb] || (nd == dist[nb] && np < pen[nb]))
                    {
                        dist[nb] = nd;
                        pen[nb] = np;
                        parent[nb] = cur;
                        if (inQ[nb] == 0) { Push(nb); inQ[nb] = 1; }
                    }
                }
            }
            return new SpfaResult { dist = dist, parent = parent, pen = pen };
        }

        /// <summary>从格键 k 到目的地、沿平滑后路线的几何长度（记忆化）。</summary>
        public double FieldLength(FlowField f, int k)
        {
            if (f == null || k < 0 || f.dist[k] < 0) return double.PositiveInfinity;
            int N = Constants.ROWS * Constants.COLS;
            if (f.len == null)
            {
                f.len = new double[N];
                for (int i = 0; i < N; i++) f.len[i] = -1;
            }
            var stack = new List<int>();
            int x = k;
            while (x >= 0 && f.len[x] < 0)
            {
                if (x == f.dest || f.next[x] < 0) { f.len[x] = 0; break; }
                stack.Add(x);
                x = f.next[x];
                if (stack.Count > N) return double.PositiveInfinity;
            }
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                int a = stack[i], b = f.next[a];
                int ar = a / Constants.COLS, ac = a - ar * Constants.COLS;
                int br = b / Constants.COLS, bc = b - br * Constants.COLS;
                f.len[a] = f.len[b] + DetMath.Hypot(br - ar, bc - ac);
            }
            return f.len[k];
        }

        /// <summary>沿流场的平滑路点（含起点/终点）；不可达返回 null。</summary>
        public List<Cell> Waypoints(int sr, int sc, int er, int ec, bool ignoreObstacles = false, bool allowDiagonal = true)
        {
            if (!InBounds(sr, sc) || !InBounds(er, ec)) return null;
            int start = sr * Constants.COLS + sc;
            int goal = er * Constants.COLS + ec;
            if (start == goal) return new List<Cell> { new Cell(sr, sc) };
            var f = FlowField(er, ec, allowDiagonal, ignoreObstacles);
            if (f.dist[start] < 0) return null;
            var outp = new List<Cell> { new Cell(sr, sc) };
            int k = start, guard = Constants.ROWS * Constants.COLS;
            while (k != goal && guard-- > 0)
            {
                k = f.next[k];
                if (k < 0) return null;
                outp.Add(new Cell(k / Constants.COLS, k % Constants.COLS));
            }
            return outp;
        }

        /// <summary>敌人路线经过的格（平滑路点 + 相邻 Bresenham）；不可达返回 null。</summary>
        public List<Cell> FindPath(int sr, int sc, int er, int ec, bool ignoreObstacles = false)
        {
            var wp = Waypoints(sr, sc, er, ec, ignoreObstacles);
            if (wp == null) return null;
            var outp = new List<Cell> { wp[0] };
            for (int i = 1; i < wp.Count; i++)
            {
                var seg = BresenhamTiles(wp[i - 1], wp[i]);
                for (int j = 1; j < seg.Count; j++) outp.Add(seg[j]);
            }
            return outp;
        }

        /// <summary>折线 [r,c] 的长度（格）。</summary>
        public static double PathLength(IReadOnlyList<Cell> pts)
        {
            double len = 0;
            for (int i = 1; i < pts.Count; i++) len += DetMath.Hypot(pts[i].r - pts[i - 1].r, pts[i].c - pts[i - 1].c);
            return len;
        }

        // ---- 平滑与几何 ----

        /// <summary>
        /// 行优先、原地平滑（客户端 _PostprocessAndMakeNextMapSmoothly）：每格指针沿链前跳，直到 los(tile, ancestor)。
        /// begin(tile) 在该格前跳之前调用。返回平滑后的指针。
        /// </summary>
        static int[] SmoothChains(int[] parent, int[] dist, Func<int, int, bool> los, Action<int> begin)
        {
            int N = parent.Length;
            var next = (int[])parent.Clone();
            for (int n = 0; n < N; n++)
            {
                if (dist[n] < 0 || next[n] < 0) continue;
                begin?.Invoke(n);
                int b = next[n];
                while (next[b] >= 0 && los(n, next[b])) b = next[b];
                next[n] = b;
            }
            return next;
        }

        /// <summary>格键 b 是否严格位于 a→c 的线段内部。</summary>
        static bool OnSegment(int a, int b, int c)
        {
            int ar = a / Constants.COLS, ac = a - ar * Constants.COLS;
            int br = b / Constants.COLS, bc = b - br * Constants.COLS;
            int cr = c / Constants.COLS, cc = c - cr * Constants.COLS;
            return (br - ar) * (cc - ac) == (bc - ac) * (cr - ar)
                && (br - ar) * (cr - br) + (bc - ac) * (cc - bc) > 0;
        }

        /// <summary>Bresenham 视线 a → b（客户端 _RaycastBresenhamLine）。</summary>
        static bool BresenhamClear(int a, int b, Func<int, int, bool> clear)
        {
            int r = a / Constants.COLS, c = a - r * Constants.COLS;
            int r1 = b / Constants.COLS, c1 = b - r1 * Constants.COLS;
            int dr = Math.Abs(r1 - r), dc = Math.Abs(c1 - c);
            int sr = r1 > r ? 1 : -1, sc = c1 > c ? 1 : -1;
            int err = dc - dr;
            if (!clear(r, c)) return false;
            while (r != r1 || c != c1)
            {
                int e2 = 2 * err;
                int nr = r, nc = c;
                if (e2 > -dr) { err -= dr; nc += sc; }
                if (e2 < dc) { err += dc; nr += sr; }
                if (nr != r && nc != c && !(clear(nr, c) && clear(r, nc))) return false;
                r = nr; c = nc;
                if (!clear(r, c)) return false;
            }
            return true;
        }

        /// <summary>同行/同列视线（客户端 _RaycastSegmentLine）。</summary>
        static bool SegmentClear(int a, int b, Func<int, int, bool> clear)
        {
            int r = a / Constants.COLS, c = a - r * Constants.COLS;
            int r1 = b / Constants.COLS, c1 = b - r1 * Constants.COLS;
            if (r != r1 && c != c1) return false;
            int sr = Math.Sign(r1 - r), sc = Math.Sign(c1 - c);
            if (!clear(r, c)) return false;
            while (r != r1 || c != c1)
            {
                r += sr; c += sc;
                if (!clear(r, c)) return false;
            }
            return true;
        }

        /// <summary>Bresenham 线上的格（与 bresenhamClear 同步进）。</summary>
        public static List<Cell> BresenhamTiles(Cell a, Cell b)
        {
            int r = a.r, c = a.c;
            int r1 = b.r, c1 = b.c;
            int dr = Math.Abs(r1 - r), dc = Math.Abs(c1 - c);
            int sr = r1 > r ? 1 : -1, sc = c1 > c ? 1 : -1;
            int err = dc - dr;
            var outp = new List<Cell> { new Cell(r, c) };
            int guard = 256;
            while ((r != r1 || c != c1) && guard-- > 0)
            {
                int e2 = 2 * err;
                if (e2 > -dr) { err -= dr; c += sc; }
                if (e2 < dc) { err += dc; r += sr; }
                outp.Add(new Cell(r, c));
            }
            return outp;
        }

        /// <summary>
        /// 两格中心连线的**精确**穿越：对每个内部被穿过的格调用 fn（含 a、b）；只在角点擦过的格跳过。
        /// fn 返回 false 时提前停止并返回 false。
        /// </summary>
        static bool CrossTiles(int a, int b, Func<int, int, bool> fn)
        {
            int r = a / Constants.COLS, c = a - r * Constants.COLS;
            int r1 = b / Constants.COLS, c1 = b - r1 * Constants.COLS;
            int dy = Math.Abs(r1 - r), dx = Math.Abs(c1 - c);
            int sr = r1 > r ? 1 : -1, sc = c1 > c ? 1 : -1;
            if (!fn(r, c)) return false;
            for (int kx = 1, ky = 1; r != r1 || c != c1;)
            {
                double tx = kx <= dx ? (2.0 * kx - 1) * dy : double.PositiveInfinity;
                double ty = ky <= dy ? (2.0 * ky - 1) * dx : double.PositiveInfinity;
                if (tx == ty) { c += sc; r += sr; kx++; ky++; }
                else if (tx < ty) { c += sc; kx++; }
                else { r += sr; ky++; }
                if (!fn(r, c)) return false;
            }
            return true;
        }

        /// <summary>两格中心连线内部穿过的格（crossTiles）。</summary>
        public static List<Cell> SegmentTiles(Cell a, Cell b)
        {
            var outp = new List<Cell>();
            CrossTiles(a.r * Constants.COLS + a.c, b.r * Constants.COLS + b.c, (r, c) => { outp.Add(new Cell(r, c)); return true; });
            return outp;
        }

        /// <summary>
        /// 从 (x,y) 直线走到格 p 中心是否只穿过地面可走、无箱子的格（起终点格除外）。
        /// 精确格遍历；穿过格角时要求两侧格都清空。
        /// </summary>
        public bool StraightClear(double x, double y, Cell p)
        {
            int c = (int)Math.Floor(x + 0.5), r = (int)Math.Floor(y + 0.5);   // JS Math.round（.5 向 +∞）
            double dx = p.c - x, dy = p.r - y;
            int sc = dx > 0 ? 1 : -1, sr = dy > 0 ? 1 : -1;
            double ddx = dx != 0 ? Math.Abs(1 / dx) : double.PositiveInfinity;
            double ddy = dy != 0 ? Math.Abs(1 / dy) : double.PositiveInfinity;
            double tx = dx != 0 ? (c + 0.5 * sc - x) / dx : double.PositiveInfinity;
            double ty = dy != 0 ? (r + 0.5 * sr - y) / dy : double.PositiveInfinity;
            bool Clear(int rr, int cc)
                => (rr == p.r && cc == p.c) || (Walkable(rr, cc) && (obstacle[rr * Constants.COLS + cc] & OB_CRATE) == 0);
            for (int guard = 4 * Constants.COLS; guard > 0 && (r != p.r || c != p.c); guard--)
            {
                if (tx >= 1 && ty >= 1) break;
                if (Math.Abs(tx - ty) < 1e-9)
                {
                    if (!Clear(r, c + sc) || !Clear(r + sr, c)) return false;
                    c += sc; r += sr; tx += ddx; ty += ddy;
                }
                else if (tx < ty) { c += sc; tx += ddx; }
                else { r += sr; ty += ddy; }
                if (!Clear(r, c)) return false;
            }
            return true;
        }
    }
}
