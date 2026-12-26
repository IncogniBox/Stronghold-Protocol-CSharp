// Stronghold.Sim.Parity / TileScreenParity.cs
//
// public/js/ui/facingWheel.js 的 tileScreen 对拍。view 的构造与 dump 里一致：
// v1 raw.tileScreen；v2 包一层 .raw；v3 tileScreen 坐标无效 → 投影回落；v4 只有投影 + heightAt；
// v5 tileScreen 抛错 → null；v6 空；v7 null。投影 project(c,r,z) = {x: c*10+z, y: r*-10, s: 5}，heightAt = r+c。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareTileScreen(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var cells = spec.GetProperty("cells").EnumerateArray().Select(FromJson).ToList();
            var views = spec.GetProperty("views").EnumerateArray()
                .Select(v => v.GetString()).Select(MakeView).ToList();

            var outs = new List<object>();
            foreach (var v in views)
                foreach (var cell in cells)
                {
                    var pair = (List<object>)cell;
                    outs.Add(FacingWheel.TileScreen(v, pair[0], pair[1]));
                }
            CheckStr("tilescreen", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("tile screen pure: " + n + " 项");
        return n;
    }

    static Dictionary<string, object> Rect() => new Dictionary<string, object>(StringComparer.Ordinal)
    {
        ["x"] = 1.5, ["y"] = 2.5, ["s"] = 10d,
        ["poly"] = new List<object>
        {
            new List<object> { 0d, 0d }, new List<object> { 1d, 0d },
            new List<object> { 1d, 1d }, new List<object> { 0d, 1d },
        },
    };

    static FacingWheel.FieldView MakeView(string id)
    {
        switch (id)
        {
            case "v1":
                return new FacingWheel.FieldView { tileScreen = (r, c) => Rect() };
            case "v2":
                // .raw 由宿主解包后等价于 v1
                return new FacingWheel.FieldView { tileScreen = (r, c) => Rect() };
            case "v3":
                return new FacingWheel.FieldView
                {
                    tileScreen = (r, c) => new Dictionary<string, object>(StringComparer.Ordinal)
                        { ["x"] = double.NaN, ["y"] = 2d },
                    project = Project, hasCanvas = true, canvasLeft = 100, canvasTop = 50,
                };
            case "v4":
                return new FacingWheel.FieldView
                {
                    project = Project, heightAt = (r, c) => r + c, hasCanvas = true,
                    canvasLeft = 100, canvasTop = 50,
                };
            case "v5":
                return new FacingWheel.FieldView
                {
                    tileScreen = (r, c) => throw new Exception("x"),
                    project = Project, hasCanvas = true, canvasLeft = 0, canvasTop = 0,
                };
            case "v7":
                return null;
            default:
                return new FacingWheel.FieldView();
        }
    }

    static Dictionary<string, object> Project(double c, double r, double z)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x"] = c * 10 + z, ["y"] = r * -10, ["s"] = 5d,
        };
}
