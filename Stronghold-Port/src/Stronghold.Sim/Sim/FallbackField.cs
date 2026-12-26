// Stronghold.Sim / FallbackField.cs
//
// 逐行移植自 public/js/ui/fallbackField.js 的两个纯助手：`fallbackTileClass`（简化棋盘一格的外观）与
// `fallbackFloat`（简化战斗里事件要不要飘数字、飘什么）。DOM 视图本体留在宿主。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class FallbackField
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>数组下标（JS 数组索引语义：整数才取得到，数字字符串也算）。</summary>
        static int IndexOf(object v)
        {
            if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d
                && d >= 0 && d < int.MaxValue) return (int)d;
            if (v is string s && int.TryParse(s, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var i) && i >= 0 && s.Trim() == s) return i;
            return -1;
        }

        /// <summary>(row, col) 这一格画成什么：gate / goal / void / high / mire / smog / deep / infect / lane / floor。</summary>
        public static string TileClass(Dictionary<string, object> stage, object row, object col)
        {
            var rows = Get(stage, "rows") as List<object>;
            object glyph = "r";
            int ri = IndexOf(row);
            if (rows != null && ri >= 0 && ri < rows.Count && rows[ri] is string line)
            {
                int ci = IndexOf(col);
                glyph = ci >= 0 && ci < line.Length ? line[ci].ToString() : null;   // 越界是 undefined
            }
            var tiles = Get(stage, "tiles") as Dictionary<string, object>;
            var tile = glyph is string g && tiles != null && tiles.TryGetValue(g, out var tv)
                ? tv as Dictionary<string, object> : null;
            string glyphS = glyph as string;
            if (glyphS == "S") return "gate";
            if (glyphS == "E") return "goal";
            if (tile == null) return "void";
            if (Get(tile, "tileKey") as string == "tile_forbidden") return "void";
            if (Get(tile, "height") as string == "HIGH")
                return Get(tile, "buildable") as string == "NONE" ? "void" : "high";
            if (Get(tile, "special") as string == "mire" || glyphS == "m") return "mire";
            if (glyphS == "g") return "smog";
            if (glyphS == "d") return "deep";
            if (glyphS == "i") return "infect";
            if (Get(tile, "buildable") as string == "NONE") return "lane";
            return "floor";
        }

        /// <summary>
        /// 这条战斗事件在简化视图里要不要飘数字：官方档只留带标记的红色整数（含 0）与黄色 MISS；
        /// 普通档留伤害 / 治疗（正数）。
        /// </summary>
        public static Dictionary<string, object> Float(List<object> e, Dictionary<string, object> settings)
        {
            if (!Truthy(Get(settings, "damageNumbers")) || e == null) return null;
            object Ev(int i) => i < e.Count ? e[i] : null;

            if (Get(settings, "officialDamageNumbers") is bool official && official)
            {
                var e4 = Ev(4) as Dictionary<string, object>;
                if (Ev(0) as string == "fx" && Ev(1) as string == "dodge" && Truthy(Ev(4))
                    && Get(e4, "num") as string == "m")
                    return Spec(Get(e4, "id"), "MISS", "miss");
                if (!(Ev(0) as string == "dmg") || !(Ev(4) as string == "r")) return null;
                double amount = Math.Round(NumOr0(Ev(2)));
                if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0) return null;
                return Spec(Ev(1), GameLogicShared.JsNum(amount), "crit");
            }
            string kind = Ev(0) as string;
            if (kind != "dmg" && kind != "heal") return null;
            double n = Math.Round(NumOr0(Ev(2)));
            if (!(n > 0)) return null;
            string type = kind == "heal" ? "heal"
                : Ev(3) as string == "arts" ? "arts"
                : Ev(3) as string == "true" ? "true" : "phys";
            return Spec(Ev(1), kind == "heal" ? "+" + GameLogicShared.JsNum(n) : GameLogicShared.JsNum(n), type);
        }

        static double NumOr0(object v)
        {
            double n = TestDock.JsNumber(v);
            return double.IsNaN(n) ? 0 : n;
        }

        static Dictionary<string, object> Spec(object id, string text, string type)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id, ["text"] = text, ["type"] = type,
            };

        static double JsRound(double v) => Math.Floor(v + 0.5);

        /// <summary>整备区分几行、每行几格（`drag.boardGeo`）：默认 1 行 × GEO.HAND_SIZE。</summary>
        public static (int rows, double cols) BenchShape(DragGeo geo)
        {
            int rows = geo?.handRows != null && geo.handRows.Count > 0 ? geo.handRows.Count : 1;
            double cols = geo != null && geo.handCols > 0
                ? geo.handCols
                : (geo != null && geo.handSize != 0 ? geo.handSize : Geo.HAND_SIZE);
            return (rows, cols);
        }

        /// <summary>
        /// 简化棋盘在 `w × h` 的宿主里怎么摆：每格边长、整块左上角、列数与棋盘行数。
        /// 整备期下方还要让出整备区（与临时行）的高度。
        /// </summary>
        public static Dictionary<string, object> Layout(double w, double h, double rem,
            int r0, int r1, int c0, int c1, bool prep, bool hasTemp, DragGeo geo)
        {
            int cols = c1 - c0 + 1;
            int boardRows = r1 - r0 + 1;
            var bench = BenchShape(geo);
            double rows = boardRows + (prep ? 0.6 + bench.rows * 1.12 + (hasTemp ? 1.3 : 0) : 0);
            double top0 = rem * 2.0;
            double bottom0 = h - rem * (prep ? 3.3 : 1.1);
            double availW = w * (prep ? 0.58 : 0.8);
            double availH = Math.Max(rem, bottom0 - top0);
            double tile = Math.Max(24, Math.Floor(Math.Min(availW / cols, availH / rows)));
            double bw = tile * cols;
            double bh = tile * rows;
            double left = JsRound(w * (prep ? 0.44 : 0.5) - bw / 2);
            double top = JsRound(top0 + (availH - bh) / 2);
            return KitShared.M("tile", tile, "left", left, "top", top,
                "cols", (double)cols, "rows", (double)boardRows, "bw", bw, "bh", bh);
        }

        /// <summary>棋盘坐标 → 整块内的像素位置（`tilePos`）。</summary>
        public static Dictionary<string, object> TilePos(double tile, int r1, int c0, double row, double col)
            => KitShared.M("x", (col - c0) * tile, "y", (r1 - row) * tile);

        /// <summary>整备区第 idx 格的位置（`handPos`；超出一行时换行）。</summary>
        public static Dictionary<string, object> HandPos(double tile, int boardRows, double idx, DragGeo geo)
        {
            var b = BenchShape(geo);
            double r = Math.Min(b.rows - 1, Math.Floor(idx / b.cols));
            return KitShared.M("x", (idx % b.cols) * tile, "y", (boardRows + 0.6 + r * 1.12) * tile);
        }

        /// <summary>临时行第 idx 格的位置（`tempPos`）。</summary>
        public static Dictionary<string, object> TempPos(double tile, int boardRows, double idx, DragGeo geo)
        {
            var b = BenchShape(geo);
            return KitShared.M("x", idx * tile, "y", (boardRows + 0.6 + b.rows * 1.12 + 0.5) * tile);
        }

        /// <summary>敌人预览区的摆法（`penView` 里的尺寸与左上角）。</summary>
        public static Dictionary<string, object> PenLayout(double w, double h, double rem,
            int r0, int r1, int c0, int c1)
        {
            int cols = c1 - c0 + 1;
            int rows = r1 - r0 + 1;
            double top0 = rem * 1.3;
            double tile = Math.Max(28, Math.Floor(Math.Min((w * 0.62) / cols, (h - top0 - rem * 0.5) / rows)));
            double bw = tile * cols;
            double left = JsRound(w / 2 - bw / 2);
            double top = JsRound(top0 + (h - top0 - rem * 0.5 - tile * rows) / 2);
            return KitShared.M("tile", tile, "left", left, "top", top, "bw", bw,
                "cols", (double)cols, "rows", (double)rows, "height", tile * rows);
        }

        /// <summary>预览区一格的样式：起点两格 gate、空行 void、其余 floor。</summary>
        public static string PenCellClass(int r0, int r1, int c0, double r, double c)
        {
            bool gate = c == c0 && (r == r1 || r == r0 + 1);
            if (gate) return "gate";
            return r == r0 + 2 ? "void" : "floor";
        }

        /// <summary>预览模型在格内的五个偏移（按 slot 循环）。</summary>
        public static Dictionary<string, object> PenFigureOffset(double slot)
        {
            double[][] off =
            {
                new[] { 0d, 0d }, new[] { -0.22, 0.14 }, new[] { 0.22, 0.14 },
                new[] { -0.2, -0.16 }, new[] { 0.2, -0.16 },
            };
            double i = slot % off.Length;
            if (i < 0) i += off.Length;
            var o = off[(int)i];
            return KitShared.M("x", o[0], "y", o[1]);
        }

        /// <summary>
        /// 单位头像走哪条解析链：敌人（side / enemy_ 前缀）→ 召唤物（token_ 前缀）→ 干员；
        /// 没有资源清单或没有 id 时 null。
        /// </summary>
        public static string UnitArtKind(bool hasAssets, Dictionary<string, object> info)
        {
            if (!hasAssets || info == null) return null;
            object idObj = Get(info, "avatar");
            if (!Truthy(idObj)) idObj = Get(info, "defId");
            if (!Truthy(idObj)) return null;
            string id = DataUtils.JsString(idObj);
            if (Get(info, "side") as string == "enemy" || id.StartsWith("enemy_", StringComparison.Ordinal)) return "enemy";
            if (id.StartsWith("token_", StringComparison.Ordinal)) return "token";
            return "avatar";
        }

        /// <summary>简化视图的一个 DOM 命中元素（`elementsFromPoint` 的结果）。</summary>
        public sealed class DropElement
        {
            public bool inRoot = true;
            /// <summary>最近的 `[data-drop]` 祖先的 dataset.drop（没有就是 null）。</summary>
            public string drop;
            public object row, col, idx;
            /// <summary>`closest('.ff-piece[data-uid]')` 的 dataset.uid。</summary>
            public object pieceUid;
        }

        /// <summary>
        /// 指针落下时的落点（`targetAt`）：第一个在 root 内、且有 `[data-drop]` 的元素；
        /// board / hand 之外的 drop 值继续往下找，都没有就是 outside。
        /// </summary>
        public static Dictionary<string, object> TargetAt(IList<DropElement> elements, double clientX, double clientY)
        {
            if (elements != null)
            {
                foreach (var el in elements)
                {
                    if (el == null || !el.inRoot) continue;
                    if (el.drop == "board")
                        return KitShared.M("area", "board",
                            "row", TestDock.JsNumber(el.row), "col", TestDock.JsNumber(el.col));
                    if (el.drop == "hand")
                        return KitShared.M("area", "hand", "idx", TestDock.JsNumber(el.idx));
                }
            }
            return KitShared.M("area", "outside", "clientX", clientX, "clientY", clientY);
        }

        /// <summary>悬停落点的合法性（`dropState`）：没拖 / 没落点 / 没有 canPlace 时 null，判定抛错也 null。</summary>
        public static string DropState(bool moved, object target, object uid, Func<object, object, bool> canPlace)
        {
            if (!moved || target == null || canPlace == null) return null;
            try { return canPlace(uid, target) ? "legal" : "illegal"; }
            catch { return null; }
        }

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>`holdPiece(uid, tile)` 记住的目标格：两个坐标都是整数才记，否则清掉。</summary>
        public static Dictionary<string, object> HoldTarget(object tile)
        {
            if (tile != null && IsInt(KitShared.Get(tile, "row")) && IsInt(KitShared.Get(tile, "col")))
                return KitShared.M("row", KitShared.Get(tile, "row"), "col", KitShared.Get(tile, "col"));
            return null;
        }

        /// <summary>`setPieceDir`：只接受四个朝向（大小写不敏感），其余视为清除。</summary>
        public static string NormalizePieceDir(object dir)
        {
            string d = dir is string s ? s.ToUpperInvariant() : null;
            return d == "UP" || d == "RIGHT" || d == "DOWN" || d == "LEFT" ? d : null;
        }

        /// <summary>抬手：没拖动 → pieceClick；拖过 → pieceDrop（带落点）。</summary>
        public static Dictionary<string, object> ReleaseEvent(bool moved, object target)
            => moved ? KitShared.M("type", "pieceDrop", "target", target) : KitShared.M("type", "pieceClick");

        /// <summary>指针取消：拖过才发 pieceDrop（outside，-1 / -1）。</summary>
        public static Dictionary<string, object> CancelEvent(bool moved)
            => moved
                ? KitShared.M("type", "pieceDrop",
                    "target", KitShared.M("area", "outside", "clientX", -1d, "clientY", -1d))
                : null;

        /// <summary>
        /// `pieceAtClientPoint`：只在准备期、非预览、非拖动、坐标有限时查 DOM 的 `.ff-piece[data-uid]`；
        /// uid 必须是整数（`Number('')` = 0 也算）。
        /// </summary>
        public static object PieceAtPoint(bool destroyed, string mode, string camera, bool hasDrag,
            object clientX, object clientY, DropElement hit)
        {
            double x = TestDock.JsNumber(clientX), y = TestDock.JsNumber(clientY);
            bool finite = !double.IsNaN(x) && !double.IsInfinity(x) && !double.IsNaN(y) && !double.IsInfinity(y);
            if (destroyed || mode != "prep" || camera == "pen" || hasDrag || !finite) return null;
            if (hit == null || !hit.inRoot) return null;
            double uid = TestDock.JsNumber(hit.pieceUid);
            return IsInt(uid) ? (object)uid : null;
        }
    }
}
