// Stronghold.Sim / Match/MatchBoard.cs
//
// 逐行移植自原工程 server/match/board.js —— 布阵合法性（DESIGN §3）与棋盘 / 手牌 / 临时整备区的槽位助手。
// 依赖已经移植的 shared/layout.js（Layout）、shared/highGround.js（HighGround）与 server/sim/dir.js（Dir）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>布阵地图的构造参数（JS 的 `{ deviceOverrides, tileOverrides, field, layout }`）。</summary>
    public sealed class DeployMapOpts
    {
        public Dictionary<string, bool> deviceOverrides;
        public Dictionary<string, string> tileOverrides;
        public string field = "normal";
    }

    /// <summary>布阵排行里的一项（`boardOrder` 的结果）。</summary>
    public sealed class BoardOrderEntry
    {
        public double r, c;
        public Dictionary<string, object> piece;
    }

    /// <summary>`placeClass` 需要的补位记录（JS 的 `ps.fieldRecord`）。</summary>
    public interface IPlaceClassSource
    {
        Dictionary<string, object> FieldRecord(Dictionary<string, object> rec);
    }

    public static class MatchBoard
    {
        /// <summary>官方棋盘矩形（棋盘坐标，永不随地图变）。</summary>
        public static readonly Rect FIELD = Geo.FIELD;

        public static readonly string[] DEPLOY_FIELDS = { "normal", "bossL", "bossR" };

        /// <summary>棋盘行比 boss 场地行低多少（官方 player_map_ud_offset 7；= −BOSS_ROW_OFFSET）。</summary>
        public static readonly int BOARD_ROWS_ABOVE_BOSS = -Constants.BOSS_ROW_OFFSET;

        /// <summary>右半 boss 场地的镜像列（棋盘列 c ↔ 场地列 20 − c）。</summary>
        public static readonly int BOSS_MIRROR_COL = Constants.COLS - 1;

        static readonly HashSet<string> OBSTACLE_ROLES = new HashSet<string>(StringComparer.Ordinal) { "crate", "mound" };
        static readonly HashSet<string> PLATFORM_ROLES = new HashSet<string>(StringComparer.Ordinal) { "platform" };
        static readonly HashSet<string> WATER_PLATFORM_ROLES = new HashSet<string>(StringComparer.Ordinal) { "waterPlatform" };

        /// <summary>
        /// `String(k).split(',').map(Number)` —— 非法段是 NaN（与 JS 一致，`inField` 因此判定为界外）。
        /// </summary>
        public static void ParseKey(string k, out double r, out double c)
        {
            var parts = (k ?? "").Split(',');
            r = parts.Length > 0 ? JsNumber(parts[0]) : double.NaN;
            c = parts.Length > 1 ? JsNumber(parts[1]) : double.NaN;
        }

        public static double[] ParseKey(string k)
        {
            ParseKey(k, out double r, out double c);
            return new[] { r, c };
        }

        /// <summary>`Number(x)`：空串是 0，非法是 NaN。</summary>
        public static double JsNumber(object v)
        {
            if (v == null) return double.NaN;
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var r) ? r : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>`Number.isInteger`。</summary>
        public static bool IsInteger(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v;

        /// <summary>棋子的朝向（缺省 RIGHT）。</summary>
        public static string PieceDir(Dictionary<string, object> piece)
        {
            if (piece != null && piece.TryGetValue("dir", out var d) && d is string s && Dir.IsDir(s)) return s;
            return Dir.DEFAULT;
        }

        /// <summary>意图里的可选方向：null / 缺省 ⇒ RIGHT，方向名 ⇒ 自己，其它 ⇒ null（非法）。</summary>
        public static string ParseDir(object d)
        {
            if (d == null) return Dir.DEFAULT;
            return d is string s && Dir.IsDir(s) ? s : null;
        }

        public static bool InField(double r, double c)
        {
            if (!IsInteger(r) || !IsInteger(c)) return false;
            return r >= FIELD.r0 && r <= FIELD.r1 && c >= FIELD.c0 && c <= FIELD.c1;
        }

        static string FieldOf(string f) => DEPLOY_FIELDS.Contains(f) ? f : "normal";

        /// <summary>棋盘格 (r, c) 在布阵场 `field` 里对应的关卡格。</summary>
        public static int[] FieldTile(string field, int r, int c)
        {
            var f = FieldOf(field);
            if (f == "normal") return new[] { r, c };
            return new[] { r - BOARD_ROWS_ABOVE_BOSS, f == "bossR" ? BOSS_MIRROR_COL - c : c };
        }

        /// <summary>`fieldTile` 的逆：关卡格 (r, c) 在布阵场里的棋盘格。</summary>
        public static int[] BoardTileOf(string field, int r, int c)
        {
            var f = FieldOf(field);
            if (f == "normal") return new[] { r, c };
            return new[] { r + BOARD_ROWS_ABOVE_BOSS, f == "bossR" ? BOSS_MIRROR_COL - c : c };
        }

        /// <summary>
        /// 每格的可部署类别：'melee' / 'ranged'（按关卡图例的 height + buildable、装置与覆盖改写）。
        /// 返回以**棋盘格**为键的表（JS 的 Map，插入顺序 = 行优先扫描；C# 用 Dictionary，调用方按行列遍历）。
        /// </summary>
        public static Dictionary<string, string> BuildDeployMap(Dictionary<string, object> stage, DeployMapOpts opts = null)
        {
            opts = opts ?? new DeployMapOpts();
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            var B = FIELD;
            var rows = KitShared.Get(stage, "rows") as List<object>;
            var legend = KitShared.Get(stage, "tiles") as Dictionary<string, object>
                         ?? new Dictionary<string, object>(StringComparer.Ordinal);
            for (int r = B.r0; r <= B.r1; r++)
            {
                for (int c = B.c0; c <= B.c1; c++)
                {
                    var at = FieldTile(opts.field, r, c);
                    int sr = at[0], sc = at[1];
                    string line = rows != null && sr >= 0 && sr < rows.Count ? rows[sr] as string : null;
                    string cls = null;
                    if (line != null)
                    {
                        char? g = sc >= 0 && sc < line.Length ? line[sc] : (char?)null;
                        var t = g != null && legend.TryGetValue(g.Value.ToString(), out var tv)
                            ? tv as Dictionary<string, object> : null;
                        if (t != null)
                        {
                            var b = KitShared.Get(t, "buildable") as string;
                            var h = KitShared.Get(t, "height") as string;
                            if (h == "LOW" && (b == "ALL" || b == "MELEE")) cls = "melee";
                            else if ((h == "HIGH" && (b == "ALL" || b == "RANGED")) || (h == "LOW" && b == "RANGED")) cls = "ranged";
                        }
                    }
                    else if (stage == null)
                    {
                        // 完全没有关卡数据：开放棋盘（测试 / 降级数据）—— 除倒数第二列外都能站近战
                        cls = c == B.c1 - 1 ? null : "melee";
                    }
                    if (cls != null) map[TileKey(r, c)] = cls;
                }
            }
            var devices = KitShared.Get(stage, "devices") as List<object>;
            foreach (var raw in devices ?? new List<object>())
            {
                var d = raw as Dictionary<string, object>;
                var pos = KitShared.Get(d, "pos") as List<object>;
                if (d == null || pos == null || pos.Count < 2) continue;
                var bt = BoardTileOf(opts.field, (int)KitShared.Num(pos[0], 0), (int)KitShared.Num(pos[1], 0));
                int r = bt[0], c = bt[1];
                if (!InField(r, c)) continue;
                var alias = KitShared.Get(d, "alias");
                bool active;
                if (alias != null && opts.deviceOverrides != null && opts.deviceOverrides.TryGetValue(alias as string, out var ov))
                    active = ov;
                else if (KitShared.Get(d, "active") is bool b) active = b;
                else active = !Truthy(KitShared.Get(d, "hidden"));
                if (!active) continue;
                var k = TileKey(r, c);
                var role = KitShared.Get(d, "role") as string;
                if (OBSTACLE_ROLES.Contains(role)) map.Remove(k);
                else if (PLATFORM_ROLES.Contains(role)) map[k] = "ranged";
                else if (WATER_PLATFORM_ROLES.Contains(role)) map[k] = "melee";
            }
            if (opts.tileOverrides != null)
            {
                foreach (var kv in opts.tileOverrides)
                {
                    var rc = ParseKey(kv.Key);
                    if (!InField(rc[0], rc[1])) continue;
                    if (kv.Value == "melee" || kv.Value == "ranged") map[TileKey(rc[0], rc[1])] = kv.Value;
                    else if (kv.Value == "none") map.Remove(TileKey(rc[0], rc[1]));
                }
            }
            return map;
        }

        /// <summary>棋子 / 召唤物的布阵类别：'melee' | 'ranged' | 'all' | 'high'。</summary>
        public static string PositionClass(Dictionary<string, object> rec)
        {
            if (rec != null && KitShared.Get(rec, "rangedTilesOnly") is bool only && only) return "high";
            return HighGround.MeleeOnHighGround(rec) ? "all" : BasePositionClass(rec);
        }

        /// <summary>棋手棋盘上的布阵类别（补位干员按补位记录的 position）。</summary>
        public static string PlaceClass(IPlaceClassSource ps, Dictionary<string, object> rec)
        {
            bool hasChessId = rec != null && KitShared.Get(rec, "chessId") is string cid && cid.Length > 0;
            if (!hasChessId || ps == null) return PositionClass(rec);
            Dictionary<string, object> body;
            try { body = ps.FieldRecord(rec) ?? rec; }
            catch { body = rec; }
            return PositionClass(body);
        }

        /// <summary>记录自己的 position 类别（不做「可放置于远程位」的放宽）。</summary>
        public static string BasePositionClass(Dictionary<string, object> rec)
        {
            var p = KitShared.Get(rec, "position") as string;
            p = p == null ? "ALL" : p.ToUpperInvariant();
            if (p == "MELEE") return "melee";
            if (p == "RANGED") return "ranged";
            return "all";
        }

        /// <summary>`pos` 类别的单位能不能站在 (r, c)：官方棋盘边界。</summary>
        public static bool CanPlace(Dictionary<string, string> map, string pos, double r, double c)
        {
            if (!InField(r, c)) return false;
            if (map == null || !map.TryGetValue(TileKey(r, c), out var cls)) return false;
            if (pos == "melee") return cls == "melee";
            if (pos == "high") return cls == "ranged";
            return true;   // ranged / all：近战位与远程位都行
        }

        /// <summary>
        /// 主人攻击范围覆盖的棋盘格（`grid` 是朝右的 [dRow, dCol]，按 dir 绕 (r, c) 旋转）。
        /// 偏移量保持 JS 的类型（数字 / 字符串），所以 `r + dr` 与 `tileKey` 都要按 JS 的 `+` 语义拼接。
        /// </summary>
        public static HashSet<string> OwnerRangeKeys(List<object> grid, int r, int c, string dir)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in grid ?? new List<object>())
            {
                var g = raw as List<object>;
                if (g == null || g.Count < 2) continue;
                var off = RotateOffsetJs(g[0], g[1], dir);
                set.Add(TileKey(JsAdd((double)r, off[0]), JsAdd((double)c, off[1])));
            }
            return set;
        }

        /// <summary>server/sim/dir.js `rotateOffset`：`0 - x`（数字），RIGHT 原样返回（字符串保持字符串）。</summary>
        static object[] RotateOffsetJs(object dr, object dc, string d)
        {
            switch (Dir.Norm(d ?? Dir.DEFAULT))
            {
                case "UP": return new[] { dc, (object)(0 - JsNumber(dr)) };
                case "LEFT": return new[] { (object)(0 - JsNumber(dr)), (object)(0 - JsNumber(dc)) };
                case "DOWN": return new[] { (object)(0 - JsNumber(dc)), dr };
                default: return new[] { dr, dc };
            }
        }

        /// <summary>JS 的 `a + b`：任一侧是字符串就拼接。</summary>
        public static object JsAdd(object a, object b)
        {
            if (a is string || b is string) return JsStr(a) + JsStr(b);
            return JsNumber(a) + JsNumber(b);
        }

        /// <summary>JS 的 `String(x)`（数字按整数无小数点，`-0` 打成 "0"）。</summary>
        public static string JsStr(object v)
        {
            if (v == null) return "null";
            if (v is double d)
            {
                if (double.IsNaN(d)) return "NaN";
                if (double.IsPositiveInfinity(d)) return "Infinity";
                if (double.IsNegativeInfinity(d)) return "-Infinity";
                if (d == 0) return "0";
                if (Math.Floor(d) == d && Math.Abs(d) < 1e15)
                    return ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
            if (v is bool b) return b ? "true" : "false";
            return v.ToString();
        }

        /// <summary>`tileKey(r, c)` —— `${r},${c}`。</summary>
        public static string TileKey(object r, object c) => JsStr(r) + "," + JsStr(c);
        public static string TileKey(double r, double c) => JsStr(r) + "," + JsStr(c);
        public static string TileKey(int r, int c) => JsStr(r) + "," + JsStr(c);

        /// <summary>某布阵类别的合法格，阅读顺序（上→下、左→右）。</summary>
        public static List<int[]> LegalTiles(Dictionary<string, string> map, string pos)
        {
            var B = FIELD;
            var outp = new List<int[]>();
            for (int r = B.r1; r >= B.r0; r--)
                for (int c = B.c0; c <= B.c1; c++)
                    if (CanPlace(map, pos, r, c)) outp.Add(new[] { r, c });
            return outp;
        }

        /// <summary>棋盘上的棋子，阅读顺序（行降序、列升序）—— 战斗输入与派发顺序。输入保持 Map 的插入顺序。</summary>
        public static List<BoardOrderEntry> BoardOrder(
            IEnumerable<KeyValuePair<string, Dictionary<string, object>>> board)
        {
            var list = new List<BoardOrderEntry>();
            foreach (var kv in board)
            {
                var rc = ParseKey(kv.Key);
                list.Add(new BoardOrderEntry { r = rc[0], c = rc[1], piece = kv.Value });
            }
            // JS `sort((a, b) => b.r - a.r || a.c - b.c)`：NaN / 0 都落到下一项；结果稳定
            return list.OrderBy(e => e, Comparer<BoardOrderEntry>.Create((a, b) =>
            {
                double d1 = b.r - a.r;
                double d2 = a.c - b.c;
                double cmp = !double.IsNaN(d1) && d1 != 0 ? d1 : d2;
                if (double.IsNaN(cmp) || cmp == 0) return 0;
                return cmp < 0 ? -1 : 1;
            })).ToList();
        }

        /// <summary>
        /// 合成后精锐落点：被消耗副本站过的格子里，按部署顺序（列升序、行降序）第一个合法格；没有返回 null（回手牌）。
        /// </summary>
        public static Dictionary<string, object> MergeTile(List<Dictionary<string, object>> tiles,
            Func<int, int, bool> legal = null)
        {
            legal = legal ?? ((r, c) => true);
            var sorted = new List<(double r, double c, Dictionary<string, object> t)>();
            foreach (var t in tiles ?? new List<Dictionary<string, object>>())
            {
                var rc = ParseKey(KitShared.Get(t, "key") as string);
                sorted.Add((rc[0], rc[1], t));
            }
            // JS `sort((a, b) => a.c - b.c || b.r - a.r)`
            var ordered = sorted.OrderBy(x => x, Comparer<(double r, double c, Dictionary<string, object> t)>.Create((a, b) =>
            {
                double d1 = a.c - b.c;
                double d2 = b.r - a.r;
                double cmp = !double.IsNaN(d1) && d1 != 0 ? d1 : d2;
                if (double.IsNaN(cmp) || cmp == 0) return 0;
                return cmp < 0 ? -1 : 1;
            }));
            foreach (var s in ordered)
            {
                if (!InField(s.r, s.c)) continue;
                if (!legal((int)s.r, (int)s.c)) continue;
                var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = KitShared.Get(s.t, "key") };
                if (s.t != null && s.t.TryGetValue("dir", out var d)) outp["dir"] = d;
                outp["r"] = s.r;
                outp["c"] = s.c;
                return outp;
            }
            return null;
        }

        /// <summary>要填的空槽下标（从右往左，config.economy.handFillOrder）；没有返回 −1。</summary>
        public static int FreeSlot(List<object> arr)
        {
            for (int i = arr.Count - 1; i >= 0; i--) if (arr[i] == null) return i;
            return -1;
        }

        public static int CountFree(List<object> arr)
        {
            int n = 0;
            foreach (var x in arr) if (x == null) n++;
            return n;
        }

        /// <summary>JS 真值语义（`!d.hidden` 这类判断用）。</summary>
        public static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return !double.IsNaN(d) && d != 0;
            if (v is int i) return i != 0;
            if (v is string s) return s.Length > 0;
            return true;
        }
    }
}
