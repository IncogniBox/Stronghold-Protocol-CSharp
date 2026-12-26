// Stronghold.Sim / Sim/Render/VfxPrepField.cs
//
// 逐行移植自 public/js/render/prepfield.js 的纯逻辑：准备阶段棋子的「棋盘坐标 → 显示坐标」变换
// （普通整备 / 最终突袭 boss 场地）、tilesToDisp 裁剪，以及本轮领袖在 boss 场上的站位。
// 0.4 的普通整备就是 IDENTITY；boss 场固定 row − 7、R 侧 col → 20 − col。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一个准备阶段的坐标变换（prepfield.js 里的冻结对象）。</summary>
    public sealed class PrepXf
    {
        public string kind;          // 'board'（identity）/ 'bossPrep'
        public string side;          // 'L' | 'R'
        public bool mirror;
        public Func<int, int, int[]> toDisp;
        public Func<int, int, int[]> toBoard;   // 不在自己半场 → null
        public Func<object, object> dirToDisp;
        public Func<object, object> dirToBoard;

        public int[] ToDisp(int row, int col) => toDisp(row, col);
        public int[] ToBoard(int row, int col) => toBoard(row, col);
        public object DirToDisp(object d) => dirToDisp(d);
        public object DirToBoard(object d) => dirToBoard(d);
    }

    /// <summary>领袖站位的命中结果（`leaderStand`）。</summary>
    public sealed class LeaderStandResult
    {
        public object entry;
        public int row, col;
        /// <summary>它在 boss 场上的命中格 `[row, col]`。</summary>
        public List<object> tiles = new List<object>();
    }

    public static class VfxPrepField
    {
        /// <summary>棋盘行 → 显示行：row − 7。</summary>
        public const int BOSS_ROW_SHIFT = -7;

        /// <summary>boss 两半的镜像列（0.4 固定 20）。</summary>
        public const int MAX_COL = 20;

        /// <summary>boss 场地最后一行显示行（rows 0–5 + 墙行 6）。</summary>
        public const int BOSS_DISP_MAX_ROW = 6;

        /// <summary>RIGHT ↔ LEFT（UP / DOWN 不变）；未知值原样返回。</summary>
        public static object MirrorDir(object d)
        {
            if (d is string s)
            {
                switch (s.ToUpperInvariant())
                {
                    case "RIGHT": return "LEFT";
                    case "LEFT": return "RIGHT";
                    case "UP": return "UP";
                    case "DOWN": return "DOWN";
                }
            }
            return d;
        }

        static readonly PrepXf _identity = new PrepXf
        {
            kind = "board", side = "L", mirror = false,
            toDisp = (row, col) => new[] { row, col },
            toBoard = (row, col) => new[] { row, col },
            dirToDisp = d => d,
            dirToBoard = d => d,
        };

        /// <summary>普通准备阶段的单位变换（什么都不动）。</summary>
        public static PrepXf Identity => _identity;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>最终突袭准备：玩家棋子在 boss 场地自己那一半上的显示变换。</summary>
        public static PrepXf BossPrepField(string side)
        {
            bool R = side == "R";
            int lo = R ? 10 : 0, hi = R ? MAX_COL : 10;
            return new PrepXf
            {
                kind = "bossPrep", side = R ? "R" : "L", mirror = R,
                toDisp = (row, col) => new[] { row + BOSS_ROW_SHIFT, R ? MAX_COL - col : col },
                toBoard = (row, col) =>
                {
                    if (row < 0 || row > 5 || col < lo || col > hi) return null;
                    return new[] { row - BOSS_ROW_SHIFT, R ? MAX_COL - col : col };
                },
                dirToDisp = d => R ? MirrorDir(d) : d,
                dirToBoard = d => R ? MirrorDir(d) : d,
            };
        }

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>
        /// 把一串棋盘格（`[[r,c]]` 或 `[{row,col}]`）映射到显示格 `[[r,c]]`；boss 准备里不落在 boss 场上的丢掉。
        /// </summary>
        public static List<object> TilesToDisp(PrepXf xf, object tilesRaw)
        {
            var outp = new List<object>();
            if (!(tilesRaw is List<object> tiles)) return outp;
            bool boss = xf != null && xf.kind == "bossPrep";
            foreach (var t in tiles)
            {
                object rv = null, cv = null;
                if (t is List<object> arr)
                {
                    if (arr.Count > 0) rv = arr[0];
                    if (arr.Count > 1) cv = arr[1];
                }
                else if (t is Dictionary<string, object> o)
                {
                    rv = Get(o, "row");
                    cv = Get(o, "col");
                }
                if (!IsInt(rv) || !IsInt(cv)) continue;
                var d = xf.ToDisp((int)(double)rv, (int)(double)cv);
                if (boss && (d[0] < 0 || d[0] > BOSS_DISP_MAX_ROW || d[1] < 0 || d[1] > MAX_COL)) continue;
                outp.Add(new List<object> { (double)d[0], (double)d[1] });
            }
            return outp;
        }

        /// <summary>
        /// 最终突袭准备里站在 boss 场上的本轮领袖：`nextEnemies` 里第一个 `boss` 且带合法 `start` 的条目，
        /// 返回它的显示格与命中格（`hitTilesOf` 的矩形；点领袖就是自己那格）；没有则 null。
        /// </summary>
        public static LeaderStandResult LeaderStand(object listRaw, Func<object, object> hitAreaOf,
            Func<double, double, object, List<object>> hitTilesOf)
        {
            if (!(listRaw is List<object> list)) return null;
            int maxRow = BOSS_DISP_MAX_ROW, maxCol = MAX_COL;
            Dictionary<string, object> entry = null;
            int er = 0, ec = 0;
            foreach (var eRaw in list)
            {
                if (!(eRaw is Dictionary<string, object> e)) continue;
                if (!Truthy(Get(e, "boss"))) continue;
                if (!(Get(e, "enemyKey") is string)) continue;
                if (!(Get(e, "start") is List<object> start) || start.Count < 2) continue;
                if (!IsInt(start[0]) || !IsInt(start[1])) continue;
                int r = (int)(double)start[0], c = (int)(double)start[1];
                if (r < 0 || r > maxRow || c < 0 || c > maxCol) continue;
                entry = e; er = r; ec = c;
                break;
            }
            if (entry == null) return null;
            object area = null;
            try { area = hitAreaOf != null ? hitAreaOf(Get(entry, "enemyKey")) : null; }
            catch { area = null; }
            var tilesRaw = hitTilesOf != null
                ? hitTilesOf(ec, er, area)
                : new List<object> { new List<object> { (double)er, (double)ec } };
            var tiles = new List<object>();
            if (tilesRaw != null)
                foreach (var tRaw in tilesRaw)
                {
                    if (!(tRaw is List<object> t) || t.Count < 2) continue;
                    if (!IsInt(t[0]) || !IsInt(t[1])) continue;
                    int r = (int)(double)t[0], c = (int)(double)t[1];
                    if (r < 0 || r > maxRow || c < 0 || c > maxCol) continue;
                    tiles.Add(new List<object> { (double)r, (double)c });
                }
            return new LeaderStandResult { entry = entry, row = er, col = ec, tiles = tiles };
        }
    }
}
