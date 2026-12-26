// Stronghold.Sim / FacingWheel.cs
//
// 逐行移植自 public/js/ui/facingWheel.js：
//  * `stripePolys`：把一组范围格的屏幕多边形换算成 SVG `points`（偏移 (ox, oy)、一位小数）；
//  * `tileScreen`：一格的屏幕几何（中心 / 每格像素 / 四角），优先 `raw.tileScreen`，否则走调试投影
//    （`debug.cam.project` + 画布矩形 + `debug.tiles.heightAt`），异常 / 缺钩子给 null；
//  * `setPieceDir` / `syncPieceDirs` / `showRange`：把朝向写回模型、按存档刷新全场朝向、点亮旋转后的范围；
//  * `holdPiece` / `holdStep`：落下棋子时把它的视图钉在目标格（没有 `raw.holdPiece` 时用钉位表逐帧摆）。
// 原实现要翻 `view.raw`；端口把解包后的几何面收敛成 `FieldView`，由宿主负责解包与取画布矩形。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class FacingWheel
    {
        /// <summary>轮盘 / 选中单位的范围高亮（橙色，渲染引擎画在单位下面）。</summary>
        public static readonly Dictionary<string, object> FACING_STYLE = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["group"] = "facing", ["color"] = 16751667d, ["fill"] = 0.36, ["line"] = 1d,
        };

        /// <summary>范围格的屏幕多边形：`[{ k: "r,c", pts: "x,y x,y …" }]`。</summary>
        public static List<Dictionary<string, object>> StripePolys(
            Func<object, object, Dictionary<string, object>> tileScreen, List<object> tiles,
            double ox = 0, double oy = 0)
        {
            var outp = new List<Dictionary<string, object>>();
            foreach (var tRaw in tiles ?? new List<object>())
            {
                if (!(tRaw is List<object> pair) || pair.Count < 2) continue;
                object r = pair[0], c = pair[1];
                var t = tileScreen == null ? null : tileScreen(r, c);
                if (t == null) continue;
                if (!(t.TryGetValue("poly", out var polyRaw) && polyRaw is List<object> poly) || poly.Count < 3) continue;
                var parts = new List<string>();
                foreach (var pRaw in poly)
                {
                    if (!(pRaw is List<object> p) || p.Count < 2) continue;
                    double x = TestDock.JsNumber(p[0]) - ox;
                    double y = TestDock.JsNumber(p[1]) - oy;
                    parts.Add(F1(x) + "," + F1(y));
                }
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["k"] = DataUtils.JsString(r) + "," + DataUtils.JsString(c),
                    ["pts"] = string.Join(" ", parts),
                });
            }
            return outp;
        }

        /// <summary>JS 的 toFixed(1)：按 double 的精确值取最近的一位小数（恰好等距远离零，和 V8 一致）。</summary>
        static string F1(double x) => Format.JsToFixed(x, 1);

        /// <summary>
        /// `view`（已解包 `view.raw`）的几何面：`tileScreen` 优先；没有就给投影面（cam.project + 画布矩形 + heightAt）。
        /// </summary>
        public sealed class FieldView
        {
            public Func<double, double, Dictionary<string, object>> tileScreen;
            public Func<double, double, double, Dictionary<string, object>> project;   // cam.project(col, row, z)
            public Func<double, double, double> heightAt;
            public bool hasCanvas;
            public double canvasLeft, canvasTop;
            public Action<double, object> setPieceDir;                                  // raw.setPieceDir(uid, dir)
            public Func<double, Dictionary<string, object>> viewOf;                     // debug.views.get('p:' + uid)
            public Action<List<object>, Dictionary<string, object>> highlightTiles;     // view.highlightTiles(tiles, style)
            public Action<double, Dictionary<string, object>> holdPiece;                // raw.holdPiece(uid, tile|null)
            internal List<double> pinOrder;                                             // 钉位（JS 的 pins WeakMap）
            internal Dictionary<double, double[]> pinTiles;                             // uid → [row, col]
        }

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static bool FiniteNum(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>
        /// 一格的屏幕几何：中心、该深度每格像素、四个角（client px）。优先 `raw.tileScreen`；否则走调试投影；
        /// 出异常 / 没有几何给 null。
        /// </summary>
        public static Dictionary<string, object> TileScreen(FieldView view, object row, object col)
        {
            if (view == null || !IsInt(row) || !IsInt(col)) return null;
            try
            {
                if (view.tileScreen != null)
                {
                    // 0.4.1：实现了投影却返回 null = 该格被裁掉（boss 场外），不再回落到调试相机。
                    var r = view.tileScreen((double)row, (double)col);
                    return r != null && FiniteNum(r.TryGetValue("x", out var rx) ? rx : null)
                           && FiniteNum(r.TryGetValue("y", out var ry) ? ry : null) ? r : null;
                }
                if (view.project != null && view.hasCanvas)
                {
                    double r0 = (double)row, c0 = (double)col;
                    double z = view.heightAt == null ? 0 : view.heightAt(r0, c0);
                    var c = view.project(c0, r0, z);
                    if (c == null) return null;
                    double cx = TestDock.JsNumber(c.TryGetValue("x", out var px) ? px : null);
                    double cy = TestDock.JsNumber(c.TryGetValue("y", out var py) ? py : null);
                    var poly = new List<object>();
                    foreach (var (dx, dy) in new[] { (-0.5, 0.5), (0.5, 0.5), (0.5, -0.5), (-0.5, -0.5) })
                    {
                        var p = view.project(c0 + dx, r0 + dy, z);
                        if (p == null) return null;
                        poly.Add(new List<object>
                        {
                            view.canvasLeft + TestDock.JsNumber(p.TryGetValue("x", out var qx) ? qx : null),
                            view.canvasTop + TestDock.JsNumber(p.TryGetValue("y", out var qy) ? qy : null),
                        });
                    }
                    return new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x"] = view.canvasLeft + cx,
                        ["y"] = view.canvasTop + cy,
                        ["s"] = c.TryGetValue("s", out var ps) ? ps : 0d,
                        ["poly"] = poly,
                    };
                }
            }
            catch { /* 没有几何：调用方隐藏自己的可视 */ }
            return null;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is string s) return s.Length > 0;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            return true;
        }

        /// <summary>两个键值按 JS `!==` 比较（都会先归到 object；全是基本类型）。</summary>
        static bool JsEquals(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double da && b is double db) return da == db;
            if (a is string sa && b is string sb) return sa == sb;
            if (a is bool ba && b is bool bb) return ba == bb;
            return false;
        }

        /// <summary>展示某个棋子朝向 `dir`（实时预览，或存档 `m.private.dir`）；只有画面效果。</summary>
        public static void SetPieceDir(FieldView view, object uid, object dir)
        {
            if (view == null || !IsInt(uid)) return;
            var id = (double)uid;
            var norm = Facing.NormDir(dir);
            try
            {
                if (view.setPieceDir != null) { view.setPieceDir(id, norm); return; }
                var v = view.viewOf == null ? null : view.viewOf(id);
                if (v != null && v.TryGetValue("setDir", out var f) && f is Action<object> setDir) setDir(norm);
            }
            catch { /* 只有画面效果 */ }
        }

        /// <summary>把每个己方棋子的存档朝向写回视图（棋盘取 `piece.dir`，手牌 / 临时区恒 RIGHT），跳过 `skip`。</summary>
        public static void SyncPieceDirs(FieldView view, Dictionary<string, object> priv, object skip = null)
        {
            if (view == null || priv == null) return;
            if (priv.TryGetValue("board", out var bRaw) && bRaw is List<object> board)
                foreach (var pRaw in board)
                    if (pRaw is Dictionary<string, object> p && !JsEquals(p.TryGetValue("uid", out var u) ? u : null, skip))
                        SetPieceDir(view, u, p.TryGetValue("dir", out var d) ? d : null);
            foreach (var key in new[] { "hand", "temp" })
                if (priv.TryGetValue(key, out var lRaw) && lRaw is List<object> list)
                    foreach (var pRaw in list)
                        if (pRaw is Dictionary<string, object> p
                            && !JsEquals(p.TryGetValue("uid", out var u) ? u : null, skip)
                            && !(p.TryGetValue("kind", out var k) && k is string ks && ks == "item"))
                            SetPieceDir(view, u, "RIGHT");
        }

        /// <summary>点亮 (row, col) 朝 `dir` 旋转后的范围；没有 grid / dir 就清空该样式组。</summary>
        public static List<object> ShowRange(FieldView view, object grid, double row, double col, object dir,
            Dictionary<string, object> style = null)
        {
            if (view == null || view.highlightTiles == null) return new List<object>();
            var tiles = grid != null && Truthy(dir) ? Facing.RangeTiles(grid, row, col, dir) : new List<object>();
            try { view.highlightTiles(tiles, style ?? FACING_STYLE); } catch { /* 只有画面效果 */ }
            return tiles;
        }

        static object Get(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v : null;

        /// <summary>把落下的棋子钉在 `tile` 上（`tile` 为 null 放开）；优先 `raw.holdPiece`，否则记钉位等宿主逐帧 `HoldStep`。</summary>
        public static void HoldPiece(FieldView view, object uid, Dictionary<string, object> tile)
        {
            if (view == null || !IsInt(uid)) return;
            var id = (double)uid;
            if (view.holdPiece != null)
            {
                try { view.holdPiece(id, tile); } catch { }
                return;
            }
            if (view.viewOf == null) return;
            view.pinOrder ??= new List<double>();
            view.pinTiles ??= new Dictionary<double, double[]>();
            object row = tile == null ? null : Get(tile, "row");
            object col = tile == null ? null : Get(tile, "col");
            if (tile != null && IsInt(row) && IsInt(col))
            {
                if (view.pinTiles.ContainsKey(id)) view.pinTiles[id] = new[] { (double)row, (double)col };
                else { view.pinTiles[id] = new[] { (double)row, (double)col }; view.pinOrder.Add(id); }
            }
            else
            {
                view.pinTiles.Remove(id);
                view.pinOrder.Remove(id);
            }
        }

        /// <summary>钉位循环的一帧（JS `pinLoop` 的 step）：把每个棋子平移到目标格并清掉抬升。返回是否仍有钉位。</summary>
        public static bool HoldStep(FieldView view)
        {
            if (view == null || view.pinOrder == null || view.pinOrder.Count == 0) return false;
            try
            {
                foreach (var uid in new List<double>(view.pinOrder))
                {
                    if (!view.pinTiles.TryGetValue(uid, out var t)) continue;
                    var v = view.viewOf == null ? null : view.viewOf(uid);
                    if (v == null || Truthy(Get(v, "destroyed"))) continue;
                    double row = t[0], col = t[1];
                    double z = view.heightAt == null ? 0 : view.heightAt(row, col);
                    v["_home"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x"] = col, ["y"] = row, ["z"] = z,
                    };
                    bool tweenHits = v.TryGetValue("_tween", out var twRaw) && twRaw is Dictionary<string, object> tw
                        && tw.TryGetValue("tx", out var tx) && tx is double dx && dx == col
                        && tw.TryGetValue("ty", out var ty) && ty is double dy && dy == row;
                    if (!tweenHits)
                    {
                        double vx = TestDock.JsNumber(Get(v, "x")), vy = TestDock.JsNumber(Get(v, "y"));
                        if (Math.Abs(vx - col) + Math.Abs(vy - row) > 1e-3)
                            v["_tween"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["fx"] = Get(v, "x"), ["fy"] = Get(v, "y"), ["fz"] = Get(v, "z"),
                                ["tx"] = col, ["ty"] = row, ["tz"] = z, ["t"] = 0d,
                            };
                        else v["_tween"] = null;
                    }
                    v["lift"] = 0d;
                }
            }
            catch { /* 视图被拆掉 */ }
            return view.pinOrder.Count > 0;
        }
    }
}
