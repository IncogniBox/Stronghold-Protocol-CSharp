// Stronghold.Sim.Parity / FacingStripeParity.cs
//
// public/js/ui/facingWheel.js 的 stripePolys 对拍。假 tileScreen 与 dump 里的一致：
// rows 0..3 × cols 0..4 → x=c*10.25, y=r*-7.5, poly ±5；(9,·) / (·,9) 没有几何；(1,1) 没有 poly。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareFacingStripe(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tiles = (List<object>)FromJson(spec.GetProperty("tiles"));
            var offs = (List<object>)FromJson(spec.GetProperty("offs"));
            var outs = new List<object>();
            foreach (var t in tiles)
                foreach (var off in offs)
                {
                    var pair = (List<object>)off;
                    outs.Add(FacingWheel.StripePolys(FakeTileScreen, (List<object>)t,
                        TestDock.JsNumber(pair[0]), TestDock.JsNumber(pair[1])).Cast<object>().ToList());
                }
            CheckStr("facingstripe", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("facing stripe pure: " + n + " 项");
        return n;
    }

    static Dictionary<string, object> FakeTileScreen(object rObj, object cObj)
    {
        double r = TestDock.JsNumber(rObj), c = TestDock.JsNumber(cObj);
        if (r == 9 || c == 9) return null;
        if (r == 1 && c == 1) return new Dictionary<string, object>(StringComparer.Ordinal)
            { ["x"] = 0d, ["y"] = 0d, ["s"] = 0d };
        double x = c * 10.25, y = r * -7.5;
        var poly = new List<object>
        {
            new List<object> { x - 5, y + 5 }, new List<object> { x + 5, y + 5 },
            new List<object> { x + 5, y - 5 }, new List<object> { x - 5, y - 5 },
        };
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x"] = x, ["y"] = y, ["s"] = 10d, ["poly"] = poly,
        };
    }
}
