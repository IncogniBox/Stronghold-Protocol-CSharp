// Stronghold.Sim.Parity / UiUnderframeParity.cs
//
// public/js/ui/underframe.js 的纯几何对拍：选中菱形矩形、临时整备区屏幕框、结束处置说明。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double UfNum(Dictionary<string, object> d, string k, double dflt)
        => d != null && d.TryGetValue(k, out var v) && v is double x ? x : dflt;

    static void CompareUiUnderframe(string path)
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
                case "underframe.rect":
                {
                    var outp = new List<object>();
                    foreach (var raw in (List<object>)spec["rectCases"])
                    {
                        var rc = (Dictionary<string, object>)raw;
                        var g = rc.TryGetValue("g", out var gv) ? gv as Dictionary<string, object> : null;
                        outp.Add(UiUnderframe.UnderframeRect(g, UfNum(rc, "rem", 100)));
                    }
                    got = outp;
                    break;
                }
                case "underframe.tempFrame":
                {
                    var outp = new List<object>();
                    foreach (var raw in (List<object>)spec["frameCases"])
                    {
                        var fc = (Dictionary<string, object>)raw;
                        var opts = fc.TryGetValue("opts", out var ov) ? ov as Dictionary<string, object> : null;
                        var a = fc.TryGetValue("a", out var av) ? av as Dictionary<string, object> : null;
                        var b = fc.TryGetValue("b", out var bv) ? bv as Dictionary<string, object> : null;
                        outp.Add(UiUnderframe.TempRowFrame(a, b,
                            UfNum(opts, "labelW", 0), UfNum(opts, "gap", 8), UfNum(opts, "vw", double.PositiveInfinity)));
                    }
                    got = outp;
                    break;
                }
                case "underframe.tempRule":
                {
                    var outp = new List<object>();
                    foreach (var f in (List<object>)spec["flags"])
                        outp.Add(UiUnderframe.TempRowRule(f is bool b && b));
                    got = outp;
                    break;
                }
                default:
                    Fail("ui-underframe: 未知场景 " + name);
                    continue;
            }
            CheckStr("ui-underframe " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("uiUnderframe: " + n + " 项");
    }
}
