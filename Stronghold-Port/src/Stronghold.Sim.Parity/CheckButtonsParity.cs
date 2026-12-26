// Stronghold.Sim.Parity / CheckButtonsParity.cs
//
// public/js/ui/hud.js 的 checkButtons 对拍：8 种 (pen, penAvail, infoOpen) 组合。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareCheckButtons(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = spec.GetProperty("states").EnumerateArray()
                .Select(s => (object)HudLogic.CheckButtons(
                    s.GetProperty("pen").GetBoolean(),
                    s.GetProperty("penAvail").GetBoolean(),
                    s.GetProperty("infoOpen").GetBoolean())).ToList();
            CheckStr("checkbuttons", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("check buttons pure: " + n + " 项");
        return n;
    }
}
