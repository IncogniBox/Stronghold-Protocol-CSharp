// Stronghold.Sim.Parity / UnderframePlatesParity.cs
//
// ui/underframe.js（0.4）的纯几何对拍：underframeRect / tempRowFrame / tempRowRule。
// 0.4 已删 warmPlateMasks / PLATE_SPRITES（底板遮罩不再预热）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUnderframePlates(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var rect = spec.GetProperty("rects").EnumerateArray().Select(RunUnderframeRect).ToList();
            var frame = spec.GetProperty("frames").EnumerateArray().Select(RunTempRowFrame).ToList();
            var rule = spec.GetProperty("rules").EnumerateArray()
                .Select(x => (object)UiUnderframe.TempRowRule(x.GetBoolean())).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rect"] = rect, ["frame"] = frame, ["rule"] = rule,
            };
            CheckStr("underframeplates", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("underframeplates 对拍 " + n + " 项");
        return n;
    }

    static object RunUnderframeRect(JsonElement e)
    {
        var gEl = e.GetProperty("g");
        var g = gEl.ValueKind == JsonValueKind.Null ? null : FromJson(gEl) as Dictionary<string, object>;
        double rem = e.TryGetProperty("rem", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetDouble() : 100;
        return UiUnderframe.UnderframeRect(g, rem);
    }

    static object RunTempRowFrame(JsonElement e)
    {
        var aEl = e.GetProperty("a");
        var bEl = e.GetProperty("b");
        var a = aEl.ValueKind == JsonValueKind.Null ? null : FromJson(aEl) as Dictionary<string, object>;
        var b = bEl.ValueKind == JsonValueKind.Null ? null : FromJson(bEl) as Dictionary<string, object>;
        double labelW = 0, gap = 8, vw = double.PositiveInfinity;
        if (e.TryGetProperty("opts", out var o) && o.ValueKind == JsonValueKind.Object)
        {
            if (o.TryGetProperty("labelW", out var lw) && lw.ValueKind == JsonValueKind.Number) labelW = lw.GetDouble();
            if (o.TryGetProperty("gap", out var gp) && gp.ValueKind == JsonValueKind.Number) gap = gp.GetDouble();
            if (o.TryGetProperty("vw", out var v) && v.ValueKind == JsonValueKind.Number) vw = v.GetDouble();
        }
        return UiUnderframe.TempRowFrame(a, b, labelW, gap, vw);
    }
}
