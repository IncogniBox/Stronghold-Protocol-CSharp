// Stronghold.Sim.Parity / FallbackLayoutParity.cs
//
// ui/fallbackField.js 的简化视图几何对拍：layout / tilePos / handPos / tempPos / penView / penCell / 偏移 / unitArt 选择。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static DragGeo FallbackGeo(JsonElement g)
    {
        if (g.ValueKind != JsonValueKind.Object) return null;
        var geo = new DragGeo { handRows = new List<int>(), handCols = 0, handSize = 0 };
        if (g.TryGetProperty("HAND_ROWS", out var rows) && rows.ValueKind == JsonValueKind.Array)
            foreach (var r in rows.EnumerateArray())
                if (r.ValueKind == JsonValueKind.Number) geo.handRows.Add((int)r.GetDouble());
        if (g.TryGetProperty("HAND_COLS", out var hc) && hc.ValueKind == JsonValueKind.Number)
        {
            double d = hc.GetDouble();
            if (Math.Floor(d) == d && d > 0 && d <= int.MaxValue) geo.handCols = (int)d;
        }
        if (g.TryGetProperty("HAND_SIZE", out var hs) && hs.ValueKind == JsonValueKind.Number)
            geo.handSize = (int)hs.GetDouble();
        return geo;
    }

    static int CompareFallbackLayout(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            Dictionary<string, object> Lay(JsonElement l) => FallbackField.Layout(
                l.GetProperty("w").GetDouble(), l.GetProperty("h").GetDouble(), l.GetProperty("rem").GetDouble(),
                (int)l.GetProperty("r0").GetDouble(), (int)l.GetProperty("r1").GetDouble(),
                (int)l.GetProperty("c0").GetDouble(), (int)l.GetProperty("c1").GetDouble(),
                l.GetProperty("prep").GetBoolean(), l.GetProperty("hasTemp").GetBoolean(),
                FallbackGeo(l.GetProperty("geo")));

            var layouts = spec.GetProperty("layouts").EnumerateArray().Select(l => (object)Lay(l)).ToList();
            var L = (Dictionary<string, object>)layouts[1];
            double tile = (double)L["tile"];

            var tiles = spec.GetProperty("tiles").EnumerateArray().Select(t =>
                (object)FallbackField.TilePos(tile, (int)t[0].GetDouble(), (int)t[1].GetDouble(),
                    t[2].GetDouble(), t[3].GetDouble())).ToList();

            var hands = spec.GetProperty("hands").EnumerateArray().Select(h =>
                (object)FallbackField.HandPos(tile, (int)h[1].GetDouble(), h[0].GetDouble(),
                    FallbackGeo(h[2]))).ToList();

            var temps = spec.GetProperty("temps").EnumerateArray().Select(t =>
                (object)FallbackField.TempPos(tile, (int)t[1].GetDouble(), t[0].GetDouble(),
                    FallbackGeo(t[2]))).ToList();

            var pens = spec.GetProperty("pens").EnumerateArray().Select(p => (object)FallbackField.PenLayout(
                p.GetProperty("w").GetDouble(), p.GetProperty("h").GetDouble(), p.GetProperty("rem").GetDouble(),
                (int)p.GetProperty("r0").GetDouble(), (int)p.GetProperty("r1").GetDouble(),
                (int)p.GetProperty("c0").GetDouble(), (int)p.GetProperty("c1").GetDouble())).ToList();

            var cells = spec.GetProperty("cells").EnumerateArray()
                .Select(x => (object)FallbackField.PenCellClass(
                    (int)x[0].GetDouble(), (int)x[1].GetDouble(), (int)x[2].GetDouble(),
                    x[3].GetDouble(), x[4].GetDouble())).ToList();

            var offsets = spec.GetProperty("slots").EnumerateArray()
                .Select(x => (object)FallbackField.PenFigureOffset(x.GetDouble())).ToList();

            var units = spec.GetProperty("units").EnumerateArray().Select(u =>
                (object)FallbackField.UnitArtKind(u[0].ValueKind == JsonValueKind.True,
                    u[1].ValueKind == JsonValueKind.Object ? (Dictionary<string, object>)FromJson(u[1]) : null)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["layouts"] = layouts, ["tiles"] = tiles, ["hands"] = hands, ["temps"] = temps,
                ["pens"] = pens, ["cells"] = cells, ["offsets"] = offsets, ["units"] = units,
            };
            CheckStr("fallbacklayout", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fallbacklayout 对拍 " + n + " 项");
        return n;
    }
}
