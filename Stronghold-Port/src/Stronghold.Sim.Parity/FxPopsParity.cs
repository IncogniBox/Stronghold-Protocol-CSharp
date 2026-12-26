// Stronghold.Sim.Parity / FxPopsParity.cs
//
// public/js/render/fx/arrivals.js pop 通道的对拍：横向错位、上浮 40px、出生放大 / 尾段淡出、12 个上限。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareFxPops(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxpops.update") { Fail("fxpops: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var frames = new List<object>();
            {
                var fx = new FxPops();
                for (int i = 0; i < 5; i++) fx.Pop("L" + i, i == 0 ? Style.COLORS["gold"] is double g ? g : 0 : 0xffffff, i, 1920, 1080, null);
                for (int f = 0; f < 30; f++)
                {
                    fx.UpdatePops(0.05);
                    var pops = new List<object>();
                    foreach (var p in fx.Pops)
                        pops.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["t"] = p.t, ["y"] = p.y, ["a"] = p.alpha, ["sx"] = p.scale, ["x"] = p.x,
                        });
                    frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["pops"] = pops, ["count"] = (double)fx.Pops.Count,
                    });
                }
            }
            {
                var fx = new FxPops();
                for (int i = 0; i < 15; i++) fx.Pop(null, 0xffffff, i, 1280, 720, 150);
                fx.UpdatePops(0.05);
                frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["capCount"] = (double)fx.Pops.Count, ["firstY0"] = fx.Pops[0].y0,
                });
            }
            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["frames"] = frames };
            CheckStr("fxpops " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx pops: " + n + " 项");
    }
}
