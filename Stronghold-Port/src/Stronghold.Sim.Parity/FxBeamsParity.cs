// Stronghold.Sim.Parity / FxBeamsParity.cs
//
// public/js/render/fx/beams.js 的对拍：光束三层描边（7 段折线、seed 抖动、宽度/透明度）、40 条上限与端点消失，
// 以及炎佑喷火的圆盘/边缘与三层锥形火舌（每层 6 段）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object BeamOps(List<BeamPass> passes)
    {
        var list = new List<object>();
        foreach (var p in passes)
            list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["w"] = p.width, ["c"] = p.color, ["a"] = p.alpha,
                ["pts"] = new List<object>(p.pts.ConvertAll(x => (object)x)),
            });
        return list;
    }

    static object FlameSnapshot(FlameRec F)
    {
        var jet = new List<object>();
        foreach (var p in F.jet)
            foreach (var s in p.segs)
                jet.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["w"] = s.width, ["c"] = s.color, ["a"] = s.alpha,
                    ["pts"] = new List<object> { s.x0, s.y0, s.x1, s.y1 },
                });
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["t"] = F.t, ["end"] = F.end, ["x"] = F.x, ["y"] = F.y,
            ["disc"] = new List<object> { F.discX, F.discY, F.discSX, F.discSY, F.discA },
            ["edge"] = new List<object> { F.edgeX, F.edgeY, F.edgeSX, F.edgeSY, F.edgeA },
            ["jet"] = jet,
        };
    }

    static FxView FxView2(int id, double x, double y, double z, double head)
        => new FxView { id = id, x = x, y = y, z = z, hover = 0, headTiles = head };

    static void CompareFxBeams(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxbeams.update") { Fail("fxbeams: 未知场景 " + name); continue; }
            var cd = c.GetProperty("spec").GetProperty("cam");
            var cam = new ProjCamera(new Dictionary<string, object>
            {
                ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
                ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
                ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
                ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
            });

            var beamFrames = new List<object>();
            {
                var fx = new FxBeams();
                var a = FxView2(1, 3, 8, 0, 1.4);
                var b = FxView2(2, 9, 12, 0, 1.2);
                fx.AddBeam(a, b, 0xff00ff, 0.22, 1, false, 250);
                for (int f = 0; f < 6; f++)
                {
                    var ops = fx.UpdateBeams(0.05, cam);
                    beamFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["ops"] = BeamOps(ops) });
                }
            }
            {
                var fx = new FxBeams();
                var a = FxView2(1, 3, 8, 0.2, 1.4);
                var b = FxView2(2, 9, 12, 0, 1.2);
                fx.AddBeam(a, b, 0x00ffcc, 0.3, 0.5, true, 250);
                for (int f = 0; f < 8; f++)
                {
                    var ops = fx.UpdateBeams(0.05, cam);
                    beamFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["ops"] = BeamOps(ops) });
                }
            }
            {
                var fx = new FxBeams();
                var a = FxView2(1, 3, 8, 0, 1.4);
                fx.Beams.Add(new BeamRec
                {
                    a = a, b = null, color = 0xffffff, t = 0, dur = 0.2, jitter = 1, chain = false, seed = 0,
                });
                for (int f = 0; f < 3; f++)
                {
                    var ops = fx.UpdateBeams(0.05, cam);
                    beamFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["ops"] = BeamOps(ops), ["n"] = (double)fx.Beams.Count,
                    });
                }
            }

            var flameFrames = new List<object>();
            {
                var fx = new FxBeams();
                var sv = FxView2(1, 3, 8, 0, 1.5);
                var tv = FxView2(2, 8, 10, 0.2, 1.2);
                var views = new Dictionary<int, FxView> { [1] = sv, [2] = tv };
                fx.Flame(1, 2, 8, 10, 1.2, 0xff6a2a, 0.3, (x, y) => 0, 25);
                for (int f = 0; f < 12; f++)
                {
                    fx.UpdateFlames(0.05, cam, id => views.TryGetValue(id, out var v) ? v : null, (x, y) => 0);
                    var snaps = new List<object>();
                    foreach (var F in fx.Flames) snaps.Add(FlameSnapshot(F));
                    flameFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["flames"] = snaps, ["count"] = (double)fx.Flames.Count,
                    });
                }
            }
            {
                var fx = new FxBeams();
                var sv = FxView2(1, 3, 8, 0, 1.5);
                var views = new Dictionary<int, FxView> { [1] = sv };
                fx.Flame(1, null, 6, 9, 0.9, 0x62f08a, 0.5, (x, y) => 0, 25);
                for (int f = 0; f < 6; f++)
                {
                    fx.UpdateFlames(0.05, cam, id => views.TryGetValue(id, out var v) ? v : null, (x, y) => 0);
                    var snaps = new List<object>();
                    foreach (var F in fx.Flames) snaps.Add(FlameSnapshot(F));
                    flameFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["flames"] = snaps, ["count"] = (double)fx.Flames.Count,
                    });
                }
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cam"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tx"] = cam.tx, ["ty"] = cam.ty, ["tz"] = cam.tz, ["tilt"] = cam.tilt,
                    ["dist"] = cam.dist, ["scale"] = cam.scale, ["cx"] = cam.cx, ["cy"] = cam.cy,
                },
                ["beamFrames"] = beamFrames,
                ["flameFrames"] = flameFrames,
            };
            CheckStr("fxbeams " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx beams: " + n + " 项");
    }
}
