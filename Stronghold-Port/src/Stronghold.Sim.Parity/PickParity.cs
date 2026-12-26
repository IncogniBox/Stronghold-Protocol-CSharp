// Stronghold.Sim.Parity / PickParity.cs
//
// public/js/render/pick.js 的对拍：命中矩形/格、按格选人、战斗拾取（同距规则 / 身体线 / 巨型矩形）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double? OptNum(Dictionary<string, object> d, string k)
        => d != null && d.TryGetValue(k, out var v) && v is double x && !double.IsNaN(x) ? x : (double?)null;

    static PickUnit ToPickUnit(Dictionary<string, object> d)
    {
        var u = new PickUnit { id = d["id"] };
        if (d.TryGetValue("tile", out var tv) && tv is Dictionary<string, object> td)
            u.tile = ((int)(double)td["row"], (int)(double)td["col"]);
        u.x = OptNum(d, "x");
        u.y = OptNum(d, "y");
        u.depth = OptNum(d, "depth");
        u.fly = d.TryGetValue("fly", out var fv) && Json.Truthy(fv);
        if (d.TryGetValue("body", out var bv) && bv is Dictionary<string, object> bd)
            u.body = new PickBody
            {
                x = (double)bd["x"], top = (double)bd["top"], feet = (double)bd["feet"], s = (double)bd["s"],
                hw = OptNum(bd, "hw"),
            };
        if (d.TryGetValue("area", out var av) && av is Dictionary<string, object> ad)
            u.area = new PickArea
            {
                x0 = (double)ad["x0"], x1 = (double)ad["x1"], y0 = (double)ad["y0"], y1 = (double)ad["y1"],
            };
        return u;
    }

    static PickGround ToPickGround(Dictionary<string, object> d)
        => new PickGround
        {
            row = (int)(double)d["row"], col = (int)(double)d["col"],
            x = OptNum(d, "x"), y = OptNum(d, "y"),
        };

    static void ComparePick(string root, string path)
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
                case "pick.rect":
                {
                    var outp = new List<object>();
                    foreach (var rc in (List<object>)spec["rectCases"])
                    {
                        var rd = (Dictionary<string, object>)rc;
                        var a = rd.TryGetValue("a", out var av) ? av as Dictionary<string, object> : null;
                        var R = Pick.HitRectAt(OptNum(rd, "x") ?? double.NaN, OptNum(rd, "y") ?? double.NaN, a);
                        outp.Add(R == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["x0"] = R.x0, ["x1"] = R.x1, ["y0"] = R.y0, ["y1"] = R.y1,
                        });
                    }
                    got = outp;
                    break;
                }
                case "pick.tiles":
                {
                    var outp = new List<object>();
                    foreach (var rc in (List<object>)spec["tileCases"])
                    {
                        var rd = (Dictionary<string, object>)rc;
                        var a = rd.TryGetValue("a", out var av) ? av as Dictionary<string, object> : null;
                        int rows = (int)(double)rd["rows"], cols = (int)(double)rd["cols"];
                        var tiles = Pick.HitTiles(OptNum(rd, "x") ?? double.NaN, OptNum(rd, "y") ?? double.NaN, a, rows, cols);
                        outp.Add(tiles.Select(t => (object)new List<object> { (double)t.row, (double)t.col }).ToList());
                    }
                    got = outp;
                    break;
                }
                case "pick.onTile":
                {
                    var units = ((List<object>)spec["units"]).Select(x => ToPickUnit((Dictionary<string, object>)x)).ToList();
                    var outp = new List<object>();
                    foreach (var gv in (List<object>)spec["grounds"])
                    {
                        var g = gv == null ? null : ToPickGround((Dictionary<string, object>)gv);
                        var u = Pick.PickOnTile(units, g);
                        outp.Add(u != null ? u.id : null);
                    }
                    got = outp;
                    break;
                }
                case "pick.battle":
                {
                    var units = ((List<object>)spec["units"]).Select(x => ToPickUnit((Dictionary<string, object>)x)).ToList();
                    var grounds = ((List<object>)spec["grounds"]).Select(x => x == null ? null : ToPickGround((Dictionary<string, object>)x)).ToList();
                    var pointers = (List<object>)spec["pointers"];
                    var outp = new List<object>();
                    foreach (var g in grounds)
                        foreach (var pv in pointers)
                        {
                            var pd = (Dictionary<string, object>)pv;
                            var u = Pick.PickBattle(units, g, (double)pd["px"], (double)pd["py"]);
                            outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["g"] = g != null ? g.row + "," + g.col : null,
                                ["px"] = (double)pd["px"], ["py"] = (double)pd["py"],
                                ["id"] = u != null ? u.id : null,
                            });
                        }
                    got = outp;
                    break;
                }
                default:
                    Fail("pick: 未知场景 " + name);
                    continue;
            }
            CheckStr("pick " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("pick: " + n + " 项");
    }
}
