// Stronghold.Sim.Parity / FallbackFieldParity.cs
//
// public/js/ui/fallbackField.js 的纯助手对拍：fallbackTileClass / fallbackFloat。
// 脚本顺序与 tools/dump-fallbackfield.mjs 一致（stages × cells；settings × events）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareFallbackField(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var stages = spec.GetProperty("stages").EnumerateArray()
                .Select(s => s.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(s)).ToList();
            var cells = spec.GetProperty("cells").EnumerateArray().Select(FromJson).ToList();
            var events = spec.GetProperty("events").EnumerateArray()
                .Select(e => e.ValueKind == JsonValueKind.Array ? (List<object>)FromJson(e) : null).ToList();
            var settings = spec.GetProperty("settings").EnumerateArray()
                .Select(s => (Dictionary<string, object>)FromJson(s)).ToList();

            var tiles = new List<object>();
            foreach (var st in stages) foreach (var cell in cells)
            {
                var pair = (List<object>)cell;
                tiles.Add(FallbackField.TileClass(st, pair[0], pair[1]));
            }
            var floats = new List<object>();
            foreach (var s in settings) foreach (var e in events) floats.Add(FallbackField.Float(e, s));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tiles"] = tiles, ["floats"] = floats,
            };
            CheckStr("fallbackfield", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fallback field pure: " + n + " 项");
        return n;
    }
}
