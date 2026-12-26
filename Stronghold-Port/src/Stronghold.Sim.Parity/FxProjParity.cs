// Stronghold.Sim.Parity / FxProjParity.cs
//
// public/js/render/fx/projectiles.js 的飞行数值对拍：attack 建记录、直线/抛物每帧屏幕参数、
// 回环去程/回程（含投掷者消失）、蕾缪安炮弹（含升空段与地面影子）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object FxProjInit(FxProj pr)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x0"] = pr.x0, ["y0"] = pr.y0, ["z0"] = pr.z0, ["tx"] = pr.tx, ["ty"] = pr.ty, ["tz"] = pr.tz,
            ["dur"] = pr.dur, ["arc"] = pr.arc, ["ang"] = pr.ang, ["rise"] = pr.rise,
            ["glow"] = pr.glow, ["trailTint"] = pr.trailTint,
        };

    static List<object> Arr(params double[] xs) => xs.Select(x => (object)x).ToList();

    static object FxProjFrame(FxProj pr, ProjVis v, bool boom)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["t"] = pr.t, ["hit"] = pr.hit, ["fade"] = pr.fade, ["ang"] = pr.ang,
            ["tr"] = Arr(v.trailX, v.trailY, v.trailRot, v.trailSX, v.trailSY, v.trailA),
            ["h"] = Arr(v.haloX, v.haloY, v.haloScale, v.haloA),
            ["c"] = new List<object> { v.coreX, v.coreY, v.coreRot, v.coreSX, v.coreSY, v.coreA },
            ["sh"] = Arr(v.shadowX, v.shadowY, v.shadowSX, v.shadowSY, v.shadowA),
        };
        if (boom)
        {
            d["bx"] = pr.bx; d["by"] = pr.by; d["bz"] = pr.bz;
            d["trav"] = pr.trav; d["phase"] = (double)pr.phase; d["spin"] = pr.spin;
        }
        return d;
    }

    static void CompareFxProj(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxproj.flight") { Fail("fxproj: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var cd = spec.GetProperty("cam");
            var cam = new ProjCamera(new Dictionary<string, object>
            {
                ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
                ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
                ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
                ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
            });
            // 与 dump 一致：第 10 行是高台（0.42）。
            Func<double, double, double> groundZ = (x, y) => Math.Floor(y + 0.5) == 10 ? 0.42 : 0;

            var shots = new List<object>();
            foreach (var ke in spec.GetProperty("kinds").EnumerateArray())
            {
                string kind = ke.GetString();
                var src = new FxView { id = 1, x = 3, y = 8, z = 0, hover = 0, headTiles = 1.5, facing = 1 };
                var tgt = new FxView { id = 2, x = 9, y = 12, z = 0, hover = 0, headTiles = 1.4, facing = -1 };
                var pr = FxProjectiles.Attack(src, tgt, kind, cam, 2);
                bool boom = kind == "boomerang";
                var init = FxProjInit(pr);
                var frames = new List<object>();
                int impacts = 0, catches = 0;
                for (int i = 0; i < 80 && pr != null; i++)
                {
                    if (i == 4 && boom) src.destroyed = true;
                    var vis = new ProjVis();
                    bool live;
                    string look = pr.spec.TryGetValue("look", out var lv) ? lv as string : null;
                    if (look == "boomerang") live = FxProjectiles.StepBoomerang(pr, 0.1, cam, 2, groundZ, vis);
                    else if (look == "mortar") live = FxProjectiles.StepMortar(pr, 0.1, cam, groundZ, vis);
                    else live = FxProjectiles.StepShot(pr, 0.1, cam, groundZ, vis);
                    if (vis.impact) impacts++;
                    if (vis.caught) catches++;
                    if (!live) { pr = null; continue; }
                    frames.Add(FxProjFrame(pr, vis, boom));
                }
                shots.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = kind, ["init"] = init, ["frames"] = frames,
                    ["impacts"] = (double)impacts, ["catches"] = (double)catches,
                });
            }

            var mortars = new List<object>();
            foreach (var fe in spec.GetProperty("flights").EnumerateArray())
            {
                double flight = fe.GetDouble();
                bool withSrc = flight != 0.5;
                var src = withSrc ? new FxView { id = 1, x = 3, y = 8, z = 0, hover = 0, headTiles = 1.5, facing = 1 } : null;
                var pr = FxProjectiles.Mortar(src, 8, 10, 1.5, flight, cam, groundZ);
                var init = FxProjInit(pr);
                var frames = new List<object>();
                for (int i = 0; i < 80 && pr != null; i++)
                {
                    var vis = new ProjVis();
                    bool live = FxProjectiles.StepMortar(pr, 0.1, cam, groundZ, vis);
                    if (!live) { pr = null; continue; }
                    frames.Add(FxProjFrame(pr, vis, false));
                }
                mortars.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["flight"] = flight, ["init"] = init, ["frames"] = frames,
                });
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cam"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tx"] = cam.tx, ["ty"] = cam.ty, ["tz"] = cam.tz, ["tilt"] = cam.tilt,
                    ["dist"] = cam.dist, ["scale"] = cam.scale, ["cx"] = cam.cx, ["cy"] = cam.cy,
                },
                ["shots"] = shots,
                ["mortars"] = mortars,
            };
            CheckStr("fxproj " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx projectiles: " + n + " 项");
    }
}
