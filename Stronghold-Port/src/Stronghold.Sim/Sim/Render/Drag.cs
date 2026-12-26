// Stronghold.Sim / Render/Drag.cs
//
// 逐行移植自 public/js/render/drag.js：准备阶段的指针交互 —— 悬停 / 点击 / 右键详情 / 拖拽落子。
// 纯逻辑（不引用 PIXI / DOM / Unity）：宿主喂指针事件与命中回调，emit 出来的事件由表现层消费。
//
// 落点（协议 g.move 的 `to`）：{area:"board",row,col} | {area:"hand",idx} | {area:"temp",idx}；
// 指针在画布外 / 被 DOM 盖住时是 {area:"outside",clientX,clientY}。拖到非目标格（临时区、敌方通道、
// canPlace 拒绝、或自己的整备槽）不发 pieceDrop，只发 pieceDragEnd(cancelled)。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>`GEO` 形状的一张图的棋盘视图（整备区行 / 临时区行 / 战场矩形，都是棋盘坐标）。</summary>
    public sealed class DragGeo
    {
        public int handRow = Geo.HAND_ROW;
        public int handSize = Geo.HAND_SIZE;
        // FallbackField（简化棋盘的整备区摆放）仍按多行整备区计算，保留这两个字段。
        public List<int> handRows = new List<int> { Geo.HAND_ROW };
        public int handCols = Geo.HAND_SIZE;
        public int tempRow = Geo.TEMP_ROW;
        public int tempC0 = Geo.TEMP_C0;
        public int tempSize = Geo.TEMP_SIZE;
        public Rect field = Geo.FIELD.Clone();

        /// <summary>官方那一套数字（`GEO`）。</summary>
        public static DragGeo Official() => new DragGeo();
    }

    /// <summary>一次指针事件的载荷（canvas CSS px + client 坐标）。</summary>
    public sealed class DragPointer
    {
        public int pointerId;
        public string pointerType = "mouse";
        public int? button;
        public double x, y, clientX, clientY;
    }

    /// <summary>`createDragController(hooks)` 的依赖。</summary>
    public sealed class DragHooks
    {
        /// <summary>(x, y) → 指针下的棋子（piece.uid 必需），没有返回 null。</summary>
        public Func<double, double, Dictionary<string, object>> hitPiece;
        /// <summary>(x, y) → 指针下的棋盘格 {row,col}，没有返回 null。</summary>
        public Func<double, double, Dictionary<string, object>> pickTile;
        /// <summary>(clientX, clientY) → 是否在画布上（被 DOM 盖住时为 false；缺省 true）。</summary>
        public Func<double, double, bool> isOverCanvas;
        /// <summary>(piece, row, col, target) → 该落点是否合法。</summary>
        public Func<Dictionary<string, object>, double, double, Dictionary<string, object>, bool> canPlace;
        public Action<string, Dictionary<string, object>> emit;
        public Func<Action, double, object> setTimeout;
        public Action<object> clearTimeout;
        public double threshold = 6, touchThreshold = 10, longPressMs = 480;
    }

    public static class Drag
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static int Int(object v) => (int)(double)v;

        static Dictionary<string, object> RC(int row, int col)
            => KitShared.M("row", (double)row, "col", (double)col);

        /// <summary>棋子现在在哪一格。`area` board 用 row/col；hand/temp 用 idx。</summary>
        public static Dictionary<string, object> PieceTile(Dictionary<string, object> piece)
        {
            if (piece == null) return null;
            var area = Get(piece, "area") as string;
            var idx = Get(piece, "idx");
            if (area == "hand" && IsInt(idx)) return RC(Geo.HAND_ROW, Int(idx));
            if (area == "temp" && IsInt(idx)) return RC(Geo.TEMP_ROW, Geo.TEMP_C0 + Int(idx));
            if (IsInt(Get(piece, "row")) && IsInt(Get(piece, "col")))
                return RC(Int(Get(piece, "row")), Int(Get(piece, "col")));
            return null;
        }

        /// <summary>棋子占的槽位（协议目标形态；temp → {area:"temp",idx}）。</summary>
        public static Dictionary<string, object> PieceSlot(Dictionary<string, object> piece)
        {
            if (piece == null) return null;
            var area = Get(piece, "area") as string;
            var idx = Get(piece, "idx");
            if (area == "hand" && IsInt(idx)) return KitShared.M("area", "hand", "idx", idx);
            if (area == "temp" && IsInt(idx)) return KitShared.M("area", "temp", "idx", idx);
            if (IsInt(Get(piece, "row")) && IsInt(Get(piece, "col")))
                return KitShared.M("area", "board", "row", Get(piece, "row"), "col", Get(piece, "col"));
            return null;
        }

        /// <summary>把棋盘格归到可能的落点槽位（hand / temp / board；其余 null）。</summary>
        public static Dictionary<string, object> TileSlot(Dictionary<string, object> tile, DragGeo geo = null)
        {
            var G = geo ?? DragGeo.Official();
            if (tile == null || !IsInt(Get(tile, "row")) || !IsInt(Get(tile, "col"))) return null;
            int row = Int(Get(tile, "row")), col = Int(Get(tile, "col"));
            if (row == G.handRow && col >= 0 && col < G.handSize)
                return KitShared.M("area", "hand", "idx", (double)col);
            if (row == G.tempRow && col >= G.tempC0 && col < G.tempC0 + G.tempSize)
                return KitShared.M("area", "temp", "idx", (double)(col - G.tempC0));
            var F = G.field;
            if (row >= F.r0 && row <= F.r1 && col >= F.c0 && col <= F.c1)
                return KitShared.M("area", "board", "row", (double)row, "col", (double)col);
            return null;
        }

        /// <summary>两个槽位是否同一格（board 比 row/col，其余比 idx）。</summary>
        public static bool SameSlot(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            if (a == null || b == null) return false;
            var aa = Get(a, "area") as string;
            var ba = Get(b, "area") as string;
            if (aa != ba) return false;
            if (aa == "board")
                return Equals(Get(a, "row"), Get(b, "row")) && Equals(Get(a, "col"), Get(b, "col"));
            return Equals(Get(a, "idx"), Get(b, "idx"));
        }

        /// <summary>松手后做什么：drop（target）或 cancel（reason）。</summary>
        public static Dictionary<string, object> ResolveDrop(Dictionary<string, object> piece, Dictionary<string, object> from,
            Dictionary<string, object> tile, bool overCanvas, double clientX, double clientY,
            Func<Dictionary<string, object>, double, double, Dictionary<string, object>, bool> canPlace = null,
            DragGeo geo = null)
        {
            if (!overCanvas || tile == null)
                return KitShared.M("kind", "drop",
                    "target", KitShared.M("area", "outside", "clientX", clientX, "clientY", clientY));
            var slot = TileSlot(tile, geo);
            if (slot == null) return KitShared.M("kind", "cancel", "reason", "notTarget");
            if (Equals(Get(slot, "area"), "temp") && !IsLegal(canPlace, piece, slot))
                return KitShared.M("kind", "cancel", "reason", "temp");
            if (SameSlot(slot, from) && Get(slot, "area") as string != "board")
                return KitShared.M("kind", "cancel", "reason", "same");
            if (!IsLegal(canPlace, piece, slot))
                return KitShared.M("kind", "cancel", "reason", "illegal");
            return KitShared.M("kind", "drop", "target", slot);
        }

        /// <summary>拖拽中的单位画在哪一格（合法落点；整备槽算 bench），否则 null（跟着指针）。</summary>
        public static Dictionary<string, object> DragStandTile(Dictionary<string, object> move, DragGeo geo = null)
        {
            var G = geo ?? DragGeo.Official();
            bool legal = move != null && move.TryGetValue("legal", out var lv) && lv is bool lb && lb;
            var t = legal ? Get(move, "target") as Dictionary<string, object> : null;
            if (t == null) return null;
            var area = Get(t, "area") as string;
            if (area == "board" && IsInt(Get(t, "row")) && IsInt(Get(t, "col")))
                return KitShared.M("row", Get(t, "row"), "col", Get(t, "col"), "bench", false);
            if (area == "hand" && IsInt(Get(t, "idx")))
                return KitShared.M("row", (double)G.handRow, "col", Get(t, "idx"), "bench", true);
            return null;
        }

        /// <summary>落点合法性：board 用格子坐标，hand/temp 用槽位格的坐标；回调抛异常按非法处理。</summary>
        public static bool IsLegal(Func<Dictionary<string, object>, double, double, Dictionary<string, object>, bool> canPlace,
            Dictionary<string, object> piece, Dictionary<string, object> slot)
        {
            if (slot == null) return false;
            var area = Get(slot, "area") as string;
            if (area == "outside") return false;
            if (area == "temp")
            {
                if (canPlace == null) return false;
                try { return canPlace(piece, Geo.TEMP_ROW, Geo.TEMP_C0 + (double)Get(slot, "idx"), slot) == true; }
                catch { return false; }
            }
            if (canPlace == null) return true;
            double row = area == "board" ? (double)Get(slot, "row") : Geo.HAND_ROW;
            double col = area == "board" ? (double)Get(slot, "col") : (double)Get(slot, "idx");
            try { return canPlace(piece, row, col, slot) != false; }
            catch { return false; }
        }

        /// <summary>`createDragController(hooks)`：一次一个指针，pressed → dragging / held。</summary>
        public static DragController CreateDragController(DragHooks hooks) => new DragController(hooks);
    }

    /// <summary>drag.js 的指针状态机。</summary>
    public sealed class DragController
    {
        sealed class St
        {
            public string mode;   // pressed | dragging | held
            public int pointerId;
            public string pointerType;
            public Dictionary<string, object> piece;
            public Dictionary<string, object> from;
            public double sx, sy, cx, cy;
            public object timer;
            public DragPointer last;
        }

        readonly DragHooks h;
        bool editable;
        Func<Dictionary<string, object>, double, double, Dictionary<string, object>, bool> canPlace;
        St st;
        object hoverUid;
        string hoverTileKey = "";

        public DragController(DragHooks hooks)
        {
            h = hooks ?? new DragHooks();
            canPlace = h.canPlace;
        }

        public bool Editable => editable;
        public bool Dragging => st != null && st.mode == "dragging";
        public Dictionary<string, object> DragPiece => st != null && st.mode == "dragging" ? st.piece : null;
        public object HoverUid => hoverUid;

        void Emit(string name, Dictionary<string, object> payload)
        {
            try { h.emit?.Invoke(name, payload); }
            catch { /* 监听器失败不影响状态机（JS 里只 console.error） */ }
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Draggable(Dictionary<string, object> piece)
            => piece != null && !(Get(piece, "draggable") is bool b && !b) && Get(piece, "uid") != null;

        Dictionary<string, object> TileAt(double x, double y)
        {
            try { return h.pickTile?.Invoke(x, y); }
            catch { return null; }
        }

        Dictionary<string, object> PieceAt(double x, double y)
        {
            try { return h.hitPiece?.Invoke(x, y); }
            catch { return null; }
        }

        bool OverCanvas(double cx, double cy)
        {
            try { return h.isOverCanvas == null || h.isOverCanvas(cx, cy); }
            catch { return true; }
        }

        void SetHoverTile(Dictionary<string, object> tile)
        {
            var slot = tile != null ? Drag.TileSlot(tile) : null;
            var key = tile != null ? Get(tile, "row") + "," + Get(tile, "col") : "";
            if (key == hoverTileKey) return;
            hoverTileKey = key;
            if (tile == null)
            {
                Emit("tileHover", null);
                return;
            }
            var area = slot != null ? Get(slot, "area") : null;
            // JS 的对象字面量里 idx 恒存在（非 hand/temp 时是 undefined，序列化按 null 处理）
            var idx = slot != null && !Equals(area, "board") ? Get(slot, "idx") : null;
            Emit("tileHover", KitShared.M("row", Get(tile, "row"), "col", Get(tile, "col"),
                "area", area, "idx", idx));
        }

        void SetHoverPiece(Dictionary<string, object> piece, DragPointer e)
        {
            var uid = piece != null ? Get(piece, "uid") : null;
            if (Equals(uid, hoverUid)) return;
            hoverUid = uid;
            if (piece == null)
                Emit("pieceHover", KitShared.M("uid", null));
            else
                Emit("pieceHover", KitShared.M("uid", uid, "piece", piece,
                    "clientX", e != null ? e.clientX : 0.0, "clientY", e != null ? e.clientY : 0.0));
        }

        void ClearTimer()
        {
            if (st != null && st.timer != null)
            {
                h.clearTimeout?.Invoke(st.timer);
                st.timer = null;
            }
        }

        void StartDrag(DragPointer e)
        {
            ClearTimer();
            st.mode = "dragging";
            SetHoverPiece(null, e);
            Emit("pieceDragStart", KitShared.M("uid", Get(st.piece, "uid"), "piece", st.piece, "from", st.from));
            MoveDrag(e);
        }

        void MoveDrag(DragPointer e)
        {
            if (st == null) return;
            st.last = e;
            var tile = TileAt(e.x, e.y);
            bool over = OverCanvas(e.clientX, e.clientY);
            var slot = over && tile != null ? Drag.TileSlot(tile) : null;
            bool legal = slot != null
                && (Equals(Get(slot, "area"), "board") || !Drag.SameSlot(slot, st.from))
                && Drag.IsLegal(canPlace, st.piece, slot);
            SetHoverTile(over ? tile : null);
            Emit("pieceDragMove", KitShared.M("uid", Get(st.piece, "uid"), "piece", st.piece,
                "x", e.x, "y", e.y, "clientX", e.clientX, "clientY", e.clientY,
                "target", slot, "legal", legal));
        }

        void EndDrag(DragPointer e, bool cancelled)
        {
            var s = st;
            st = null;
            if (s == null) return;
            bool dropped = false;
            if (!cancelled)
            {
                var tile = TileAt(e.x, e.y);
                var d = Drag.ResolveDrop(s.piece, s.from, tile, OverCanvas(e.clientX, e.clientY),
                    e.clientX, e.clientY, canPlace);
                if (Equals(Get(d, "kind"), "drop"))
                {
                    dropped = true;
                    Emit("pieceDrop", KitShared.M("uid", Get(s.piece, "uid"), "piece", s.piece,
                        "from", s.from, "target", Get(d, "target")));
                }
            }
            Emit("pieceDragEnd", KitShared.M("uid", Get(s.piece, "uid"), "piece", s.piece,
                "dropped", dropped, "cancelled", !dropped));
        }

        public void SetEditable(bool v)
        {
            editable = v;
            if (!editable && st != null && st.mode == "dragging") EndDrag(null, true);
        }

        public void SetCanPlace(Func<Dictionary<string, object>, double, double, Dictionary<string, object>, bool> fn)
            => canPlace = fn;

        /// <summary>按下（button: 0 左 / 2 右）；返回是否被这次交互消费。</summary>
        public bool PointerDown(DragPointer e)
        {
            if (st != null) return false;
            var piece = PieceAt(e.x, e.y);
            if (piece == null)
            {
                SetHoverTile(TileAt(e.x, e.y));
                return false;
            }
            if (e.button == 2)
            {
                Emit("pieceClick", KitShared.M("uid", Get(piece, "uid"), "piece", piece,
                    "button", 2.0, "detail", true, "clientX", e.clientX, "clientY", e.clientY));
                Emit("pieceDetail", KitShared.M("uid", Get(piece, "uid"), "piece", piece,
                    "clientX", e.clientX, "clientY", e.clientY));
                return true;
            }
            if (e.button != null && e.button != 0) return false;
            st = new St
            {
                mode = "pressed", pointerId = e.pointerId, pointerType = string.IsNullOrEmpty(e.pointerType) ? "mouse" : e.pointerType,
                piece = piece, from = Drag.PieceSlot(piece), sx = e.x, sy = e.y, cx = e.clientX, cy = e.clientY,
            };
            if (st.pointerType == "touch" || st.pointerType == "pen")
            {
                var snapshot = st;
                if (h.setTimeout != null)
                {
                    st.timer = h.setTimeout(() =>
                    {
                        if (st != snapshot || st.mode != "pressed") return;
                        st.timer = null;
                        st.mode = "held";
                        Emit("pieceClick", KitShared.M("uid", Get(piece, "uid"), "piece", piece,
                            "button", 0.0, "detail", true, "clientX", snapshot.cx, "clientY", snapshot.cy));
                        Emit("pieceDetail", KitShared.M("uid", Get(piece, "uid"), "piece", piece,
                            "clientX", snapshot.cx, "clientY", snapshot.cy));
                    }, h.longPressMs);
                }
            }
            return true;
        }

        public void PointerMove(DragPointer e)
        {
            if (st == null)
            {
                if (e.pointerType == "touch") return;
                SetHoverPiece(PieceAt(e.x, e.y), e);
                SetHoverTile(TileAt(e.x, e.y));
                return;
            }
            if (e.pointerId != st.pointerId) return;
            if (st.mode == "pressed")
            {
                double th = st.pointerType == "touch" ? h.touchThreshold : h.threshold;
                if (FxMath.Hypot(e.x - st.sx, e.y - st.sy) >= th)
                {
                    if (editable && Draggable(st.piece)) StartDrag(e);
                    else { ClearTimer(); st.mode = "held"; }
                }
            }
            else if (st.mode == "dragging") MoveDrag(e);
        }

        public void PointerUp(DragPointer e)
        {
            if (st == null || e.pointerId != st.pointerId) return;
            if (st.mode == "dragging") { EndDrag(e, false); return; }
            var s = st;
            ClearTimer();
            st = null;
            if (s.mode == "pressed")
                Emit("pieceClick", KitShared.M("uid", Get(s.piece, "uid"), "piece", s.piece,
                    "button", 0.0, "detail", false, "clientX", e.clientX, "clientY", e.clientY));
        }

        public void PointerCancel(DragPointer e)
        {
            if (st == null || (e != null && e.pointerId != st.pointerId)) return;
            if (st.mode == "dragging") { EndDrag(e, true); return; }
            ClearTimer();
            st = null;
        }

        public void PointerLeave(DragPointer e)
        {
            if (st != null) return;
            SetHoverPiece(null, e);
            SetHoverTile(null);
        }

        /// <summary>相机移动后按最后的指针位置重判目标（静止指针下的地面会变）。</summary>
        public void Refresh()
        {
            if (st != null && st.mode == "dragging" && st.last != null) MoveDrag(st.last);
        }

        /// <summary>中止交互（棋子列表换了 / 视图销毁）。</summary>
        public void Reset()
        {
            if (st != null && st.mode == "dragging") EndDrag(null, true);
            else { ClearTimer(); st = null; }
            hoverUid = null;
            hoverTileKey = "";
        }
    }
}
