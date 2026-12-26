// Stronghold.Sim / FieldRange.cs
//
// 逐行移植自原工程 public/js/screens/game/range.js 的 `inspectRange`：详情卡打开时，在场上给**被查看的单位**
// 画攻击范围。只读：不授予放置 / 出售动作，也不写任何状态。
//   * 详情卡只能是 chess / token；
//   * 准备阶段的棋子取 `pieces` 里的格子与朝向（必须在 board 上）；
//   * 场上单位要求是己方 op / token，区域不是 board 之外；准备阶段只认 prepMapChar 的替身；
//     对局中要有一份 `snapshot` 且第 4 项 > 0，行列取 `snapshot[2] / [1]` 的**四舍五入**；
//   * 朝向链：`live.dir` → `unit.dir` → `facing === -1 ? LEFT : RIGHT`；
//   * 记录：召唤物 = 本体 ⊕ 主人变体，补位 = 补位记录，否则 = 玩家配置后的记录；
//   * 范围：`live.range` 优先，否则 `attackRangeGrid(record)`；空的即不画。
// 棋子表 / 数据读取 / 补位表都由宿主注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class FieldRange
    {
        public sealed class Result
        {
            public List<object> grid;
            public double row;
            public double col;
            public object dir;
            public bool healing;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        /// <summary>JS `Number.isFinite`：只认有限数字。</summary>
        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>`Math.round`（向 +∞ 取半；-0 保留）。</summary>
        static double JsRound(double x)
        {
            double r = Math.Floor(x + 0.5);
            if (r == 0 && (x < 0 || (x == 0 && double.IsNegativeInfinity(1.0 / x)))) return -0.0;
            return r;
        }

        /// <summary>`unit.y` 这类取值：缺键 / 非数字 ⇒ NaN。</summary>
        static double Num(Dictionary<string, object> d, string k)
            => Get(d, k) is double v ? v : double.NaN;

        /// <summary>`snapshot[i]`：缺项 / 非数字 ⇒ null。</summary>
        static double? At(object snapshot, int i)
            => snapshot is List<object> arr && i >= 0 && i < arr.Count && arr[i] is double v ? v : (double?)null;

        static Dictionary<string, object> Spread(Dictionary<string, object> baseD, object over)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (baseD != null) foreach (var kv in baseD) outp[kv.Key] = kv.Value;
            if (over is Dictionary<string, object> od) foreach (var kv in od) outp[kv.Key] = kv.Value;
            return outp;
        }

        static List<object> Cells(List<Cell> cells)
        {
            if (cells == null) return null;
            var outp = new List<object>();
            foreach (var c in cells) outp.Add(new List<object> { (double)c.r, (double)c.c });
            return outp;
        }

        public static Result Inspect(Dictionary<string, object> target, Dictionary<string, object> detail,
            Func<object, Dictionary<string, object>> getPiece, bool showPrep,
            Dictionary<string, object> field, object snapshot, Dictionary<string, object> live,
            Dictionary<string, object> loadout, Func<object, object> getChess, Dictionary<string, object> backups)
        {
            string type = Get(detail, "type") as string;
            if (detail == null || (type != "chess" && type != "token")) return null;

            string kind = Get(target, "kind") as string;
            double row, col;
            object dir;

            if (kind == "piece" && showPrep)
            {
                var e = getPiece != null ? getPiece(Get(target, "uid")) : null;
                if (e == null || Get(e, "area") as string != "board") return null;
                var piece = Get(e, "piece") as Dictionary<string, object>;
                row = Num(e, "row");
                col = Num(e, "col");
                dir = Facing.NormDir(Get(piece, "dir"));
            }
            else if (kind == "unit" && (!showPrep || Truthy(Get(target, "prepMapChar"))))
            {
                var unit = Get(target, "unit") as Dictionary<string, object>;
                string ukind = Get(unit, "kind") as string;
                if (unit == null || Get(unit, "side") as string != "ally" || (ukind != "op" && ukind != "token")) return null;
                object area = Get(unit, "area");
                if (area != null && (area as string) != "board") return null;
                var token = Get(detail, "token") as Dictionary<string, object>;
                if (showPrep && (ukind != "token" || type != "token" || Get(token, "kind") as string != "mapChar")) return null;
                if (!showPrep && !Truthy(Get(field, "prep")))
                {
                    if (snapshot == null) return null;
                    double? count = At(snapshot, 3);
                    if (count.HasValue && count.Value <= 0) return null;
                }
                bool useSnap = !showPrep && snapshot != null;
                double? sr = useSnap ? At(snapshot, 2) : (double?)null;
                double? sc = useSnap ? At(snapshot, 1) : (double?)null;
                row = sr.HasValue ? sr.Value : Num(unit, "y");
                col = sc.HasValue ? sc.Value : Num(unit, "x");
                object liveDir = !showPrep ? Facing.NormDir(Get(live, "dir"), null) : null;
                object unitDir = Facing.NormDir(Get(unit, "dir"), null);
                dir = liveDir ?? unitDir ?? (Num(unit, "facing") == -1 ? (object)"LEFT" : (object)"RIGHT");
                // 快照里的坐标是格心（可带小数），场上坐标才是整格：两边都按 JS 的 Math.round 取整。
                row = JsRound(row);
                col = JsRound(col);
            }
            else return null;

            if (!Finite(row) || !Finite(col)) return null;

            Dictionary<string, object> record;
            if (type == "token")
            {
                var tk = Get(detail, "token") as Dictionary<string, object>;
                record = Spread(tk, UiLoadout.TokenVariantFor(tk, Get(detail, "ownerId") as string));
            }
            else if (Truthy(Get(detail, "standIn")))
            {
                var si = Get(detail, "standIn") as Dictionary<string, object>;
                var lo = UiStandIn.StandInLoadout(si, getChess, backups);
                object rec = lo != null ? Get(lo, "record") : null;
                record = (rec != null && Truthy(rec) ? rec : si) as Dictionary<string, object>;
            }
            else
            {
                var chess = Get(detail, "chess") as Dictionary<string, object>;
                var lo = UiLoadout.ChessLoadout(chess, Truthy(Get(detail, "diy")) ? null : loadout, getChess);
                object rec = lo != null ? Get(lo, "record") : null;
                record = (rec != null && Truthy(rec) ? rec : chess) as Dictionary<string, object>;
            }

            List<object> grid;
            if (Get(live, "range") is List<object> rawRange) grid = rawRange;
            else grid = Cells(LoadoutRecord.AttackRangeGrid(record));

            if (grid == null || grid.Count == 0) return null;
            // 0.4：范围颜色按用途分（治疗范围画青色），记录里 dmgType / attackKind 为 heal 即治疗。
            bool healing = (Get(record, "dmgType") as string) == "heal" || (Get(record, "attackKind") as string) == "heal";
            return new Result { grid = grid, row = row, col = col, dir = dir, healing = healing };
        }
    }
}
