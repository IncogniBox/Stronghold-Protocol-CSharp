// Stronghold.Sim.Parity / TestDockParity.cs
//
// public/js/ui/testDock.js 的纯逻辑对拍：DOCK_REM / remOf / dockMetricsFromStyle / dockHome / dockObstacles /
// rectAreaOverlap / clampDock / readDockPos / writeDockPos。脚本顺序与 tools/dump-testdock.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> DockMetricsOut(DockMetrics m)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["width"] = m.width, ["margin"] = m.margin,
            ["teamLeft"] = m.teamLeft, ["teamRight"] = m.teamRight, ["teamTop"] = m.teamTop,
            ["teamAvatar"] = m.teamAvatar, ["teamGap"] = m.teamGap, ["teamRows"] = m.teamRows,
            ["bondLeft"] = m.bondLeft, ["bondTop"] = m.bondTop, ["bondBottom"] = m.bondBottom,
            ["bondSlot"] = m.bondSlot, ["bondGap"] = m.bondGap,
            ["topBar"] = m.topBar, ["handClear"] = m.handClear, ["handLeft"] = m.handLeft,
            ["readyRight"] = m.readyRight, ["readyWidth"] = m.readyWidth, ["readyHeight"] = m.readyHeight,
            ["shopTop"] = m.shopTop, ["fundsWidth"] = m.fundsWidth, ["shopRight"] = m.shopRight,
        };

    static int CompareTestDock(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var sizes = spec.GetProperty("sizes").EnumerateArray()
                .Select(s => s.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(s)).ToList();

            var metrics = spec.GetProperty("styles").EnumerateArray().Select(s =>
            {
                Func<string, string> getter;
                if (s.ValueKind == JsonValueKind.Null) getter = null;
                else if (s.TryGetProperty("throw", out var th) && th.ValueKind == JsonValueKind.True)
                    getter = _ => throw new Exception("x");
                else
                {
                    var vals = (Dictionary<string, object>)FromJson(s.GetProperty("values"));
                    getter = k => vals.TryGetValue(k, out var v) ? v as string ?? "" : "";
                }
                return (object)DockMetricsOut(TestDock.DockMetricsFromStyle(getter));
            }).ToList();

            var rem = sizes.Select(s => (object)TestDock.RemOf(
                s != null && s.TryGetValue("width", out var w) ? w : null,
                s != null && s.TryGetValue("height", out var h) ? h : null)).ToList();

            var home = sizes.Select(s => (object)TestDock.DockHome(s)).ToList();
            var obstacles = sizes.Select(s => (object)TestDock.DockObstacles(s)).ToList();

            var overlap = spec.GetProperty("rects").EnumerateArray().Select(pair =>
            {
                var a = pair[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(pair[0]);
                var b = pair[1].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(pair[1]);
                return (object)TestDock.RectAreaOverlap(a, b);
            }).ToList();

            var clamp = spec.GetProperty("clamps").EnumerateArray().Select(cl =>
            {
                Dictionary<string, object> P(JsonElement e) => e.ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(e);
                return (object)TestDock.ClampDock(P(cl.GetProperty("pos")), P(cl.GetProperty("viewport")),
                    P(cl.GetProperty("panel")));
            }).ToList();

            var read = spec.GetProperty("storages").EnumerateArray().Select(s => (object)TestDock.ReadDockPos(StorageOf(s).get)).ToList();

            var write = spec.GetProperty("writes").EnumerateArray().Select(w =>
            {
                var st = StorageOf(w.GetProperty("storage"));
                var pos = w.GetProperty("pos").ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(w.GetProperty("pos"));
                bool ok = TestDock.WriteDockPos(pos, st.set);
                object value = st.map.TryGetValue(TestDock.DOCK_POS_KEY, out var v) ? v : null;
                return (object)new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = ok, ["value"] = value };
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["remConst"] = DockMetricsOut(TestDock.DOCK_REM),
                ["key"] = TestDock.DOCK_POS_KEY,
                ["rem"] = rem, ["metrics"] = metrics, ["home"] = home, ["obstacles"] = obstacles,
                ["overlap"] = overlap, ["clamp"] = clamp, ["read"] = read, ["write"] = write,
            };
            CheckStr("testdock", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("test dock pure: " + n + " 项");
        return n;
    }

    /// <summary>重建 JS 侧的存储口：`{data, throwGet, throwSet, noSet}`。</summary>
    static (Func<string, string> get, Action<string, string> set, Dictionary<string, object> map) StorageOf(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null) return (null, null, new Dictionary<string, object>(StringComparer.Ordinal));
        var map = e.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object
            ? (Dictionary<string, object>)FromJson(d)
            : new Dictionary<string, object>(StringComparer.Ordinal);
        bool throwGet = e.TryGetProperty("throwGet", out var tg) && tg.ValueKind == JsonValueKind.True;
        bool throwSet = e.TryGetProperty("throwSet", out var ts) && ts.ValueKind == JsonValueKind.True;
        bool noSet = e.TryGetProperty("noSet", out var ns) && ns.ValueKind == JsonValueKind.True;

        Func<string, string> get = k =>
        {
            if (throwGet) throw new Exception("get");
            return map.TryGetValue(k, out var v) ? v as string : null;
        };
        Action<string, string> set = null;
        if (!noSet)
            set = (k, v) =>
            {
                if (throwSet) throw new Exception("set");
                map[k] = v;
            };
        return (get, set, map);
    }
}
