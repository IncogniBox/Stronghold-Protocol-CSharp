// Stronghold.Sim.Parity / DragParity.cs
//
// public/js/render/drag.js 的对拍：整备区 / 临时区 / 战场槽位几何、落点解析、合法性判定，
// 以及脚本化指针事件下状态机发出的事件序列与载荷。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double DragNum(Dictionary<string, object> d, string k)
        => d != null && d.TryGetValue(k, out var v) && v is double x ? x : 0;

    static DragGeo DragGeoOf(Dictionary<string, object> g)
    {
        if (g == null) return null;
        var geo = new DragGeo();
        if (g.TryGetValue("HAND_ROW", out var hr) && hr is double hrd) geo.handRow = (int)hrd;
        if (g.TryGetValue("HAND_SIZE", out var hs) && hs is double hsd) geo.handSize = (int)hsd;
        if (g.TryGetValue("TEMP_ROW", out var tr) && tr is double trd) geo.tempRow = (int)trd;
        if (g.TryGetValue("TEMP_C0", out var tc) && tc is double tcd) geo.tempC0 = (int)tcd;
        if (g.TryGetValue("TEMP_SIZE", out var ts) && ts is double tsd) geo.tempSize = (int)tsd;
        if (g.TryGetValue("FIELD", out var fv) && fv is Dictionary<string, object> f)
            geo.field = new Rect((int)DragNum(f, "r0"), (int)DragNum(f, "r1"),
                (int)DragNum(f, "c0"), (int)DragNum(f, "c1"));
        return geo;
    }

    static string DragKey(double v)
        => Math.Floor(v) == v ? ((long)v).ToString(CultureInfo.InvariantCulture) : v.ToString("R", CultureInfo.InvariantCulture);

    static Func<Dictionary<string, object>, double, double, Dictionary<string, object>, bool> DragCanPlace(List<object> legal)
    {
        var set = new HashSet<string>(
            (legal ?? new List<object>()).Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)),
            StringComparer.Ordinal);
        return (piece, row, col, target) =>
        {
            var area = target != null && target.TryGetValue("area", out var av) ? av as string : null;
            if (area == "board")
                return set.Contains("board:" + DragKey(row) + "," + DragKey(col));
            var idx = target != null && target.TryGetValue("idx", out var iv) && iv is double id ? id : double.NaN;
            return set.Contains(area + ":" + DragKey(idx));
        };
    }

    static void CompareDrag(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;

        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = (Dictionary<string, object>)FromJson(c.GetProperty("spec"));
            object got;
            switch (name)
            {
                case "drag.calls":
                {
                    var geos = (Dictionary<string, object>)spec["geos"];
                    var outp = new List<object>();
                    foreach (var raw in (List<object>)spec["slotCalls"])
                    {
                        var call = (Dictionary<string, object>)raw;
                        var fn = Convert.ToString(call["fn"]);
                        var geoName = call.TryGetValue("geo", out var gk) && gk is string gs ? gs : "official";
                        DragGeo geo = DragGeoOf((Dictionary<string, object>)geos[geoName]);
                        switch (fn)
                        {
                            case "pieceTile":
                                outp.Add(Drag.PieceTile(call.TryGetValue("piece", out var p1) ? p1 as Dictionary<string, object> : null));
                                break;
                            case "pieceSlot":
                                outp.Add(Drag.PieceSlot(call.TryGetValue("piece", out var p2) ? p2 as Dictionary<string, object> : null));
                                break;
                            case "tileSlot":
                                outp.Add(Drag.TileSlot(call.TryGetValue("tile", out var t1) ? t1 as Dictionary<string, object> : null, geo));
                                break;
                            case "sameSlot":
                                outp.Add(Drag.SameSlot(
                                    call.TryGetValue("a", out var a1) ? a1 as Dictionary<string, object> : null,
                                    call.TryGetValue("b", out var b1) ? b1 as Dictionary<string, object> : null));
                                break;
                            default: Fail("drag.calls: 未知函数 " + fn); outp.Add(null); break;
                        }
                    }
                    got = outp;
                    break;
                }
                case "drag.drop":
                {
                    var legal = (List<object>)spec["legalList"];
                    var geoMap = (Dictionary<string, object>)spec["geos"];
                    var geo = DragGeoOf((Dictionary<string, object>)geoMap[(string)spec["geo"]]);
                    var outp = new List<object>();
                    foreach (var raw in (List<object>)spec["dropCases"])
                    {
                        var dc = (Dictionary<string, object>)raw;
                        outp.Add(Drag.ResolveDrop(
                            dc.TryGetValue("piece", out var p) ? p as Dictionary<string, object> : null,
                            dc.TryGetValue("from", out var f) ? f as Dictionary<string, object> : null,
                            dc.TryGetValue("tile", out var t) ? t as Dictionary<string, object> : null,
                            dc.TryGetValue("overCanvas", out var oc) && oc is bool ob && ob,
                            DragNum(dc, "clientX"), DragNum(dc, "clientY"), DragCanPlace(legal), geo));
                    }
                    got = outp;
                    break;
                }
                case "drag.stand":
                {
                    var geo = DragGeoOf((Dictionary<string, object>)((Dictionary<string, object>)spec["geos"])[(string)spec["geo"]]);
                    var outp = new List<object>();
                    foreach (var raw in (List<object>)spec["standMoves"])
                        outp.Add(Drag.DragStandTile(raw as Dictionary<string, object>, geo));
                    got = outp;
                    break;
                }
                case "drag.legal":
                {
                    var legal = (List<object>)spec["legalList"];
                    var outp = new List<object>();
                    foreach (var raw in (List<object>)spec["legalCases"])
                    {
                        var lc = (Dictionary<string, object>)raw;
                        var mode = Convert.ToString(lc["mode"]);
                        var slot = lc.TryGetValue("slot", out var sl) ? sl as Dictionary<string, object> : null;
                        Func<Dictionary<string, object>, double, double, Dictionary<string, object>, bool> fn =
                            mode == "none" ? null
                            : mode == "throw" ? ((piece, row, col, target) => throw new Exception("boom"))
                            : DragCanPlace(legal);
                        outp.Add(Drag.IsLegal(fn, new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["area"] = "hand", ["idx"] = 3.0, ["uid"] = 1.0,
                        }, slot));
                    }
                    got = outp;
                    break;
                }
                case "drag.controller":
                {
                    got = RunDragScripts(spec);
                    break;
                }
                default:
                    Fail("drag: 未知场景 " + name);
                    continue;
            }
            CheckStr("drag " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("drag: " + n + " 项");
    }

    static Dictionary<string, object> RunDragScripts(Dictionary<string, object> spec)
    {
        var pieces = (List<object>)spec["pieces"];
        var tiles = (List<object>)spec["tiles"];
        var overCases = (List<object>)spec["overCanvasCases"];
        var legal = (List<object>)spec["legalList"];
        var scripts = (Dictionary<string, object>)spec["scripts"];

        Dictionary<string, object> Match(List<object> list, double x, double y)
        {
            foreach (var raw in list)
            {
                var e = (Dictionary<string, object>)raw;
                if (DragNum(e, "x") == x && DragNum(e, "y") == y)
                    return e.TryGetValue("piece", out var p) ? p as Dictionary<string, object>
                        : e.TryGetValue("tile", out var t) ? t as Dictionary<string, object> : null;
            }
            return null;
        }

        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in scripts)
        {
            var log = new List<object>();
            var timers = new List<Action>();
            var hooks = new DragHooks
            {
                hitPiece = (x, y) => Match(pieces, x, y),
                pickTile = (x, y) =>
                {
                    foreach (var raw in tiles)
                    {
                        var e = (Dictionary<string, object>)raw;
                        if (DragNum(e, "x") == x && DragNum(e, "y") == y)
                            return e.TryGetValue("tile", out var t) ? t as Dictionary<string, object> : null;
                    }
                    return null;
                },
                isOverCanvas = (cx, cy) =>
                {
                    foreach (var raw in overCases)
                    {
                        var e = (Dictionary<string, object>)raw;
                        if (DragNum(e, "clientX") == cx && DragNum(e, "clientY") == cy)
                            return e.TryGetValue("inside", out var iv) && iv is bool ib && ib;
                    }
                    return true;
                },
                canPlace = DragCanPlace(legal),
                emit = (name, payload) => log.Add(new List<object> { name, payload }),
                setTimeout = (fn, ms) => { timers.Add(fn); return timers.Count; },
                clearTimeout = id =>
                {
                    int i = Convert.ToInt32(id, CultureInfo.InvariantCulture) - 1;
                    if (i >= 0 && i < timers.Count) timers[i] = null;
                },
            };
            var ctl = Drag.CreateDragController(hooks);

            DragPointer Ptr(Dictionary<string, object> ev)
            {
                var p = new DragPointer
                {
                    pointerId = (int)DragNum(ev, "pointerId"),
                    pointerType = ev.TryGetValue("pointerType", out var pt) && pt is string pts ? pts : "mouse",
                    x = DragNum(ev, "x"), y = DragNum(ev, "y"),
                    clientX = DragNum(ev, "clientX"), clientY = DragNum(ev, "clientY"),
                };
                if (ev.TryGetValue("button", out var bv) && bv is double bd) p.button = (int)bd;
                return p;
            }

            foreach (var raw in (List<object>)kv.Value)
            {
                var ev = (Dictionary<string, object>)raw;
                var op = Convert.ToString(ev["op"]);
                switch (op)
                {
                    case "down": ctl.PointerDown(Ptr(ev)); break;
                    case "move": ctl.PointerMove(Ptr(ev)); break;
                    case "up": ctl.PointerUp(Ptr(ev)); break;
                    case "cancel": ctl.PointerCancel(Ptr(ev)); break;
                    case "leave": ctl.PointerLeave(Ptr(ev)); break;
                    case "refresh": ctl.Refresh(); break;
                    case "setEditable": ctl.SetEditable(ev.TryGetValue("value", out var vv) && vv is bool vb && vb); break;
                    case "reset": ctl.Reset(); break;
                    case "timer":
                        if (timers.Count > 0)
                        {
                            var t = timers[0];
                            timers.RemoveAt(0);
                            t?.Invoke();
                        }
                        break;
                    default: Fail("drag.controller: 未知 op " + op); break;
                }
            }
            outp[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = log,
                ["editable"] = ctl.Editable,
                ["dragging"] = ctl.Dragging,
                ["hoverUid"] = ctl.HoverUid,
            };
        }
        return outp;
    }
}
