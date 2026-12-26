// Stronghold.Sim.Parity / FxKindsParity.cs
//
// public/js/render/fx/kinds.js 的对拍：FX_KINDS 表、fxSpec（猜测/元素/法术/phase 静默）、tilesAround、wallTiles
// （0.4 已删 installSilentPhases）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> FxTable()
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in FxKinds.FX_KINDS)
            outp[kv.Key] = new Dictionary<string, object>(kv.Value, StringComparer.Ordinal);
        return outp;
    }

    static List<object> TilesOut(List<(int r, int c)> tiles)
        => tiles.Select(t => (object)new List<object> { (double)t.r, (double)t.c }).ToList();

    static void CompareFxKinds(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            switch (name)
            {
                case "fxkinds.table":
                    got = FxTable();
                    break;
                case "fxkinds.specs":
                {
                    var outp = new List<object>();
                    foreach (var raw in spec.GetProperty("specs").EnumerateArray())
                    {
                        var item = (List<object>)FromJson(raw);
                        string k = (string)item[0];
                        var extra = (Dictionary<string, object>)item[1];
                        outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["k"] = k, ["extra"] = extra, ["spec"] = FxKinds.FxSpec(k, extra),
                        });
                    }
                    got = outp;
                    break;
                }
                case "fxkinds.all":
                {
                    var all = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in FxKinds.FX_KINDS) all[kv.Key] = FxKinds.FxSpec(kv.Key);
                    got = all;
                    break;
                }
                case "fxkinds.tiles":
                {
                    var outp = new List<object>();
                    foreach (var raw in spec.GetProperty("tileCases").EnumerateArray())
                    {
                        var d = (Dictionary<string, object>)FromJson(raw);
                        double x = OptNum(d, "x") ?? double.NaN, y = OptNum(d, "y") ?? double.NaN;
                        double r = OptNum(d, "r") ?? 0;
                        object tiles = d.TryGetValue("tiles", out var tv) ? tv : null;
                        outp.Add(TilesOut(FxKinds.TilesAround(x, y, r, tiles)));
                    }
                    got = outp;
                    break;
                }
                case "fxkinds.walls":
                {
                    var outp = new List<object>();
                    foreach (var raw in spec.GetProperty("wallCases").EnumerateArray())
                    {
                        var d = (Dictionary<string, object>)FromJson(raw);
                        double x = OptNum(d, "x") ?? double.NaN, y = OptNum(d, "y") ?? double.NaN;
                        string axis = d.TryGetValue("axis", out var av) ? av as string : null;
                        Rect rect = null;
                        if (d.TryGetValue("rect", out var rv) && rv is Dictionary<string, object> rd)
                            rect = new Rect((int)(double)rd["r0"], (int)(double)rd["r1"],
                                (int)(double)rd["c0"], (int)(double)rd["c1"]);
                        outp.Add(TilesOut(FxKinds.WallTiles(x, y, axis, rect)));
                    }
                    got = outp;
                    break;
                }
                default:
                    Fail("fxkinds: 未知场景 " + name);
                    continue;
            }
            CheckStr("fxkinds " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx kinds: " + n + " 项");
    }
}
