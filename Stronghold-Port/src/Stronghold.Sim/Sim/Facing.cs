// Stronghold.Sim / Facing.cs
//
// 逐行移植自 public/js/ui/facing.js 的纯逻辑：准备阶段棋子的朝向规则（4 方向轮盘、范围格旋转/延伸、
// 拖拽方向判定、镜像半场映射、选中棋子底部按钮、撤退落位）。DOM / PIXI 视图（viewMirrored）留在渲染层。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>facing.js previewGrid 的查询面（getChess / getToken / getItem / chessRecord）。</summary>
    public sealed class FacingLookups
    {
        public Func<object, object> getChess, getToken, getItem, chessRecord;
    }

    /// <summary>facing.js 里的 placementContext（pieces / handAt / handSize + 两个查询）。</summary>
    public sealed class FacingCtx
    {
        public Dictionary<object, Dictionary<string, object>> pieces = new Dictionary<object, Dictionary<string, object>>();
        /// <summary>手牌槽位（按插入顺序，与 JS Map 一致）。</summary>
        public List<KeyValuePair<object, Dictionary<string, object>>> handAt =
            new List<KeyValuePair<object, Dictionary<string, object>>>();
        public double? handSize;
        public Func<object, object> getChess, getItem;

        public Dictionary<string, object> Entry(object uid)
            => uid != null && pieces.TryGetValue(uid, out var e) ? e : null;
        public bool HandHas(object idx) => handAt.Any(kv => Equals(kv.Key, idx));
    }

    public static class Facing
    {
        public static readonly string[] DIRS = { "UP", "RIGHT", "DOWN", "LEFT" };
        public const string DEFAULT_DIR = "RIGHT";
        /// <summary>轮盘死区半径（格）。</summary>
        public const double DEAD_ZONE_TILES = 0.5;

        /// <summary>方向的行 / 列单位步长（行 0 = 最靠镜头）。</summary>
        public static readonly Dictionary<string, int[]> DIR_VEC = new Dictionary<string, int[]>(StringComparer.Ordinal)
        {
            ["UP"] = new[] { 1, 0 }, ["RIGHT"] = new[] { 0, 1 }, ["DOWN"] = new[] { -1, 0 }, ["LEFT"] = new[] { 0, -1 },
        };

        /// <summary>中文标签（aria / tooltip）。</summary>
        public static readonly Dictionary<string, string> DIR_LABEL = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["UP"] = "上", ["RIGHT"] = "右", ["DOWN"] = "下", ["LEFT"] = "左",
        };

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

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

        static bool IsFinite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>任意方向写法 → UP|RIGHT|DOWN|LEFT；未知 → fallback。</summary>
        public static object NormDir(object d) => NormDir(d, DEFAULT_DIR);

        public static object NormDir(object d, object fallback)
        {
            if (d is string s)
            {
                string u = s.Trim().ToUpperInvariant();
                if (Array.IndexOf(DIRS, u) >= 0) return u;
            }
            if (d is double dd)
            {
                if (dd == -1) return "LEFT";
                if (dd == 1) return "RIGHT";
            }
            return fallback;
        }

        static double Z(double v) => v == 0 ? 0.0 : v;

        /// <summary>把相对「朝右」的范围偏移按朝向旋转。</summary>
        public static double[] RotateOffset(double dr, double dc, object dir)
        {
            switch ((string)NormDir(dir))
            {
                case "UP": return new[] { Z(dc), Z(-dr) };
                case "LEFT": return new[] { Z(-dr), Z(-dc) };
                case "DOWN": return new[] { Z(-dc), Z(dr) };
                default: return new[] { Z(dr), Z(dc) };
            }
        }

        /// <summary>站在 (row, col) 朝 dir 时范围格的绝对棋盘格（裁剪、去重）；extend 先向 +dCol 长列。</summary>
        public static List<object> RangeTiles(object grid, double row, double col, object dir,
            double extend = 0, int rows = Constants.ROWS, int cols = Constants.COLS)
        {
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = grid as List<object> ?? new List<object>();
            int ext = extend == Math.Floor(extend) && extend > 0 ? (int)extend : 0;
            void Push(double dr, double dc)
            {
                var rr = RotateOffset(dr, dc, dir);
                double r = row + rr[0], c = col + rr[1];
                if (r < 0 || r >= rows || c < 0 || c >= cols) return;
                string k = r + "," + c;
                if (!seen.Add(k)) return;
                outp.Add(new List<object> { r, c });
            }
            foreach (var gRaw in list)
            {
                if (!(gRaw is List<object> g) || g.Count < 2) continue;
                if (!IsFinite(g[0]) || !IsFinite(g[1])) continue;
                Push((double)g[0], (double)g[1]);
            }
            if (ext != 0)
            {
                var order = new List<double>();
                var rowsOf = new Dictionary<double, double>();
                foreach (var gRaw in list)
                {
                    if (!(gRaw is List<object> g) || g.Count < 2) continue;
                    if (!IsFinite(g[0]) || !IsFinite(g[1])) continue;
                    double dr = (double)g[0], dc = (double)g[1];
                    if (!rowsOf.TryGetValue(dr, out var far)) { rowsOf[dr] = dc; order.Add(dr); }
                    else if (dc > far) rowsOf[dr] = dc;
                }
                foreach (var dr in order)
                    for (int k = 1; k <= ext; k++) Push(dr, rowsOf[dr] + k);
            }
            return outp;
        }

        /// <summary>轮盘拖拽方向；死区内 / 非有限值 → null（主导轴，平手归水平轴）。</summary>
        public static object DirFromDelta(double dx, double dy, double dead = 0)
        {
            if (double.IsNaN(dx) || double.IsInfinity(dx) || double.IsNaN(dy) || double.IsInfinity(dy)) return null;
            if (FxMath.Hypot(dx, dy) <= Math.Max(0, dead)) return null;
            if (Math.Abs(dx) >= Math.Abs(dy)) return dx >= 0 ? "RIGHT" : "LEFT";
            return dy < 0 ? "UP" : "DOWN";
        }

        static readonly Dictionary<string, string> MIRROR = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["UP"] = "UP", ["RIGHT"] = "LEFT", ["DOWN"] = "DOWN", ["LEFT"] = "RIGHT",
        };

        /// <summary>屏幕方向 → 棋盘方向（右半场镜像；UP/DOWN 不变；自反）。</summary>
        public static object BoardDir(object dir, bool mirror = false)
        {
            if (dir == null) return null;
            var d = NormDir(dir, null);
            if (d == null) return null;
            return mirror ? MIRROR[(string)d] : d;
        }

        /// <summary>方向键 → 方向。</summary>
        public static object DirFromKey(object key)
        {
            if (!(key is string k)) return null;
            switch (k)
            {
                case "ArrowUp": return "UP";
                case "ArrowRight": return "RIGHT";
                case "ArrowDown": return "DOWN";
                case "ArrowLeft": return "LEFT";
                default: return null;
            }
        }

        /// <summary>棋子存的朝向（缺省 = RIGHT）。</summary>
        public static object PieceDir(Dictionary<string, object> piece)
            => NormDir(IsObj(piece) ? Get(piece, "dir") : null);

        /// <summary>轮盘 / 选中单位预览的范围格；没有可预览的返回 null。</summary>
        public static List<object> PreviewGrid(FacingLookups lookups, Dictionary<string, object> piece)
        {
            if (!IsObj(piece) || lookups == null) return null;
            Dictionary<string, object> rec = null;
            var kind = Get(piece, "kind");
            var id = Get(piece, "id");
            if (Equals(kind, "chess"))
            {
                rec = lookups.getChess?.Invoke(id) as Dictionary<string, object>;
                if (rec != null && lookups.chessRecord != null)
                {
                    try
                    {
                        var r2 = lookups.chessRecord(rec) as Dictionary<string, object>;
                        if (r2 != null) rec = r2;
                    }
                    catch { /* 用数据记录本身 */ }
                }
            }
            else if (Equals(kind, "token")) rec = lookups.getToken?.Invoke(id) as Dictionary<string, object>;
            else if (Equals(kind, "item"))
            {
                rec = lookups.getItem?.Invoke(id) as Dictionary<string, object>;
                if (!Equals(Get(rec, "itemType"), "MAGIC")) return null;
            }
            List<object> grid;
            if (rec == null) grid = null;
            else if (Equals(kind, "chess"))
            {
                var cells = LoadoutRecord.AttackRangeGrid(rec);
                grid = cells?.Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList();
            }
            else
            {
                var raw = Get(rec, "rangeGrid") as List<object>;
                grid = raw?.Select(x => (object)x).ToList();
            }
            return grid != null && grid.Count > 0 ? grid : null;
        }

        /// <summary>画卷这类有朝向的发明（范围超出自身格）。</summary>
        public static bool ArtHasFacing(Dictionary<string, object> item)
        {
            var g = Get(item, "rangeGrid") as List<object> ?? new List<object>();
            foreach (var xRaw in g)
                if (xRaw is List<object> x && (!IsZero(x.Count > 0 ? x[0] : null) || !IsZero(x.Count > 1 ? x[1] : null)))
                    return true;
            return false;
        }

        static bool IsZero(object v) => v is double d && d == 0;

        /// <summary>落子后是否进入朝向步骤。</summary>
        public static bool NeedsFacing(FacingCtx ctx, object uid, Dictionary<string, object> target,
            Dictionary<string, object> res)
        {
            if (res == null || !Truthy(Get(res, "ok")) || !IsObj(target) || !Equals(Get(target, "area"), "board"))
                return false;
            var piece = Get(ctx?.Entry(uid), "piece") as Dictionary<string, object>;
            if (piece == null) return false;
            var kind = Get(piece, "kind");
            var action = Get(res, "action");
            if (Equals(kind, "chess") || Equals(kind, "token"))
                return Equals(action, "move") || Equals(action, "swap") || Equals(action, "orient");
            if (Equals(kind, "item") && Equals(action, "art"))
                return ArtHasFacing(ctx.getItem?.Invoke(Get(piece, "id")) as Dictionary<string, object>);
            return false;
        }

        /// <summary>提交朝向步骤的意图。</summary>
        public static Dictionary<string, object> FacingIntent(Dictionary<string, object> piece,
            Dictionary<string, object> target, object dir)
        {
            var d = NormDir(dir);
            if (Equals(Get(piece, "kind"), "item"))
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "g.art",
                    ["fields"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["itemUid"] = Get(piece, "uid"),
                        ["row"] = Get(target, "row"), ["col"] = Get(target, "col"), ["dir"] = d,
                    },
                };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "g.move",
                ["fields"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["uid"] = Get(piece, "uid"),
                    ["to"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["area"] = "board", ["row"] = Get(target, "row"), ["col"] = Get(target, "col"), ["dir"] = d,
                    },
                    ["dir"] = d,
                },
            };
        }

        /// <summary>手牌 / 临时区的散装发明能否销毁（已装备的锁住）。</summary>
        public static bool ItemDestroyable(FacingCtx ctx, object uid)
        {
            var e = ctx?.Entry(uid);
            var piece = Get(e, "piece") as Dictionary<string, object>;
            if (e == null || !Equals(Get(piece, "kind"), "item") || Truthy(Get(e, "equipped"))) return false;
            var area = Get(e, "area");
            if (!Equals(area, "hand") && !Equals(area, "temp")) return false;
            foreach (var o in ctx.pieces.Values)
            {
                var op = Get(o, "piece") as Dictionary<string, object>;
                if (!Equals(Get(op, "kind"), "chess")) continue;
                if (Get(op, "items") is List<object> items && items.Any(it =>
                        it is Dictionary<string, object> itd && Equals(Get(itd, "uid"), uid))) return false;
            }
            return true;
        }

        /// <summary>选中棋子底部的按钮。</summary>
        public static Dictionary<string, object> UnderframeActions(FacingCtx ctx, object uid)
        {
            var e = ctx?.Entry(uid);
            if (e == null) return null;
            var p = Get(e, "piece") as Dictionary<string, object>;
            var kind = Get(p, "kind");
            bool onBoard = Equals(Get(e, "area"), "board");
            if (Equals(kind, "item"))
                return ItemDestroyable(ctx, uid)
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["retreat"] = false, ["sell"] = null, ["destroy"] = true,
                    }
                    : null;
            if (Equals(kind, "token"))
                return onBoard
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["retreat"] = true, ["sell"] = null, ["destroy"] = false,
                    }
                    : null;
            if (!Equals(kind, "chess")) return null;
            var rec = ctx.getChess?.Invoke(Get(p, "id")) as Dictionary<string, object>;
            var price = Get(rec, "sellPrice");
            object sell = IsFinite(price) ? price : 1.0;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["retreat"] = onBoard, ["sell"] = sell, ["destroy"] = false,
            };
        }

        /// <summary>撤退落位：第一个空手牌槽；召唤物回任意的槽 / 自己的召唤物槽；满则 null。</summary>
        public static Dictionary<string, object> RetreatSlot(FacingCtx ctx, object uid)
        {
            var e = ctx?.Entry(uid);
            if (e == null || !Equals(Get(e, "area"), "board")) return null;
            // 0.4 固定按 GEO.HAND_SIZE 扫空位（不再读 ctx.handSize）。
            for (int i = 0; i < Geo.HAND_SIZE; i++)
                if (!ctx.HandHas((double)i))
                    return new Dictionary<string, object>(StringComparer.Ordinal) { ["area"] = "hand", ["idx"] = (double)i };
            var piece = Get(e, "piece") as Dictionary<string, object>;
            if (Equals(Get(piece, "kind"), "token"))
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["area"] = "hand", ["idx"] = 0.0 };
            foreach (var kv in ctx.handAt)
            {
                var hp = Get(kv.Value, "piece") as Dictionary<string, object>;
                if (Equals(Get(hp, "kind"), "token") && Equals(Get(hp, "ownerUid"), Get(piece, "uid")))
                    return new Dictionary<string, object>(StringComparer.Ordinal) { ["area"] = "hand", ["idx"] = kv.Key };
            }
            return null;
        }
    }
}
