// Stronghold.Sim.Parity / FxFontsParity.cs
//
// public/js/render/fx/fonts.js 的对拍：位图字体规格与「只做一次」。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim.Render;

static partial class Program
{
    static int CompareFxFonts(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var calls = new List<object>();
            FxFonts.Reset();
            FxFonts.Ensure((name, opts, extra) => calls.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = name, ["opts"] = opts, ["extra"] = extra,
            }));
            int first = calls.Count;
            FxFonts.Ensure((name, opts, extra) => calls.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = name, ["opts"] = opts, ["extra"] = extra,
            }));
            int second = calls.Count;

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["calls"] = calls, ["first"] = (double)first, ["second"] = (double)second,
            };
            CheckStr("fxfonts", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fxfonts 对拍 " + n + " 项");
        return n;
    }
}
