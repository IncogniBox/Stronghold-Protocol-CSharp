// Stronghold.Sim.Parity / ProjectionParity.cs
//
// public/js/render/projection.js 的对拍：相机投影/反投影、官方取景、fitCamera、presetCamera、
// pickTile、tileQuad、normRect/parseCameraParam、缓动与相机插值 —— 与 dump-projection.mjs 同输入同顺序。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> CamOut(ProjCamera c)
    {
        var pos = c.Position();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tx"] = c.tx, ["ty"] = c.ty, ["tz"] = c.tz, ["tilt"] = c.tilt, ["dist"] = c.dist,
            ["scale"] = c.scale, ["cx"] = c.cx, ["cy"] = c.cy,
            ["pos"] = new List<object> { pos.x, pos.y, pos.z },
            ["focal"] = c.Focal(), ["version"] = (double)c.version,
        };
    }

    static Dictionary<string, object> Opts(params (string k, object v)[] kv)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (k, v) in kv) d[k] = v;
        return d;
    }

    static Dictionary<string, object> PJRect(int r0, int r1, int c0, int c1) => RectDict(r0, r1, c0, c1);

    static object ProjBasics()
    {
        var cam = new ProjCamera(Opts(("tx", 5.0), ("ty", 10.0), ("tz", 0.0), ("tilt", 30.0),
            ("dist", 16.0), ("scale", 64.0), ("cx", 0.0), ("cy", 0.0)));
        var pts = new List<object>();
        foreach (double x in new[] { 0.0, 4.5, 10.0, 20.0 })
            foreach (double y in new[] { 0.0, 9.0, 18.0 })
                foreach (double z in new[] { 0.0, 0.42, 1.5 })
                {
                    var p = cam.Project(x, y, z);
                    pts.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x"] = x, ["y"] = y, ["z"] = z, ["sx"] = p.x, ["sy"] = p.y, ["s"] = p.s, ["depth"] = p.depth,
                    });
                }
        var unp = new List<object>();
        foreach (double sx in new[] { 0.0, 300.0, 960.0, 1919.0 })
            foreach (double sy in new[] { 0.0, 270.0, 800.0, 1079.0 })
                foreach (double z in new[] { 0.0, 0.42 })
                {
                    var u = cam.Unproject(sx, sy, z);
                    unp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["sx"] = sx, ["sy"] = sy, ["z"] = z,
                        ["x"] = u.HasValue ? (object)u.Value.x : null,
                        ["y"] = u.HasValue ? (object)u.Value.y : null,
                    });
                }
        var misc = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["depth"] = new List<object> { cam.DepthOf(5, 10), cam.DepthOf(0, 0, 0.42), cam.DepthOf(30, 40) },
            ["scaleAt"] = new List<object> { cam.ScaleAt(5, 10), cam.ScaleAt(0, 18, 1) },
            ["lift"] = new List<object> { cam.LiftFor(5, 10, 0, 24), cam.LiftFor(2, 16, 0.16, 100) },
            ["params"] = cam.Params(),
        };
        var cam2 = new ProjCamera();
        cam2.Copy(cam);
        var clone = cam.Clone();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["cam"] = CamOut(cam), ["pts"] = pts, ["unp"] = unp, ["misc"] = misc,
            ["copy"] = CamOut(cam2), ["clone"] = CamOut(clone),
        };
    }

    static object ProjOfficial()
    {
        var outp = new List<object>();
        foreach (string key in Projection.OFFICIAL_PARAMS.Keys.OrderBy(k => k, StringComparer.Ordinal))
            foreach (var wh in new[] { (1920, 1080), (800, 360), (1080, 1920) })
            {
                var cam = Projection.OfficialCamera(Projection.OFFICIAL_PARAMS[key], wh.Item1, wh.Item2);
                var samples = new List<object>();
                foreach (var rc in new[] { (0, 0), (9, 10), (12, 2), (18, 20), (5, 13) })
                {
                    var p = cam.Project(rc.Item2, rc.Item1, 0);
                    samples.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["r"] = (double)rc.Item1, ["c"] = (double)rc.Item2, ["sx"] = p.x, ["sy"] = p.y, ["s"] = p.s,
                    });
                }
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = key, ["W"] = (double)wh.Item1, ["H"] = (double)wh.Item2,
                    ["cam"] = CamOut(cam), ["samples"] = samples,
                    ["three"] = cam.ThreeParams(wh.Item1, wh.Item2),
                });
            }
        return outp;
    }

    static object ProjFit()
    {
        var outp = new List<object>();
        var rects = new[] { new Rect(9, 12, 0, 10), new Rect(0, 5, 7, 13), new Rect(7, 12, 0, 20) };
        var views = new[] { (1920, 1080), (1080, 1920), (800, 360), (640, 360) };
        foreach (var rect in rects)
            foreach (var wh in views)
            {
                var cam = Projection.FitCamera(rect, wh.Item1, wh.Item2);
                var padded = Projection.FitCamera(rect, wh.Item1, wh.Item2,
                    Opts(("top", 60.0), ("bottom", 120.0), ("left", 10.0), ("right", 30.0)));
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rect"] = RectDict(rect.r0, rect.r1, rect.c0, rect.c1),
                    ["W"] = (double)wh.Item1, ["H"] = (double)wh.Item2,
                    ["cam"] = CamOut(cam), ["padded"] = CamOut(padded),
                });
            }
        return outp;
    }

    static object ProjPreset()
    {
        var outp = new List<object>();
        var kinds = new[] { "prep", "normal", "unite", "boss", "bossPrep", "pen" };
        var views = new[] { (1920, 1080), (844, 390), (1080, 1920) };
        var optSets = new[]
        {
            Opts(),
            Opts(("side", "R")),
            Opts(("half", true), ("side", "R")),
            Opts(("shop", false)),
            Opts(("fit", true)),
            Opts(("hud", Opts(("top", 120.0), ("bottom", 180.0)))),
            Opts(("zoom", 1.2)),
            Opts(("rect", RectDict(9, 12, 0, 10)), ("fit", true)),
        };
        foreach (string kind in kinds)
            foreach (var wh in views)
                foreach (var opts in optSets)
                {
                    var cam = Projection.PresetCamera(kind, wh.Item1, wh.Item2, opts);
                    var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["kind"] = kind, ["W"] = (double)wh.Item1, ["H"] = (double)wh.Item2,
                        ["opts"] = opts, ["cam"] = CamOut(cam),
                    };
                    outp.Add(rec);
                }
        return outp;
    }

    static object ProjPick()
    {
        var cam = Projection.FitCamera(new Rect(9, 12, 0, 10), 1920, 1080);
        double HeightAt(int r, int c) => (r + c) % 3 == 0 ? 0.42 : 0;
        var hits = new List<object>();
        for (int i = 0; i < 12; i++)
            for (int j = 0; j < 8; j++)
            {
                double sx = 40 + i * 150, sy = 40 + j * 120;
                var h = Projection.PickTile(cam, sx, sy, HeightAt, new[] { 0.0, 0.42 });
                hits.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sx"] = sx, ["sy"] = sy, ["h"] = h,
                });
            }
        var quads = new List<object>
        {
            QuadOut(Projection.TileQuad(cam, 9, 2)),
            QuadOut(Projection.TileQuad(cam, 12, 10, 0.42, 0.08)),
        };
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["cam"] = CamOut(cam), ["hits"] = hits, ["quads"] = quads,
        };
    }

    static object ProjMath()
    {
        var rects = new[]
        {
            RectDict(9, 12, 0, 10), RectDict(12, 9, 10, 0), RectDict(-5, 40, -3, 99), Opts(),
        };
        var norm = rects.Select(r => (object)RectDict(
            Projection.NormRect(r).r0, Projection.NormRect(r).r1, Projection.NormRect(r).c0, Projection.NormRect(r).c1)).ToList();
        var normBig = rects.Select(r => (object)RectDict(
            Projection.NormRect(r, 45, 60).r0, Projection.NormRect(r, 45, 60).r1,
            Projection.NormRect(r, 45, 60).c0, Projection.NormRect(r, 45, 60).c1)).ToList();
        var paramInputs = new List<object>
        {
            "(-4.83,-1.75,-3.77,1)", "(0,0,-4.22,1)", " ( 1 , 2 , 3 ) ", "bad", "",
            new List<object> { 1.0, 2.0, 3.0 }, new List<object> { 1.0, 2.0, 3.0, 4.0 },
            new List<object> { 1.0, 2.0 }, null,
        };
        var paras = paramInputs.Select(v =>
        {
            var p = Projection.ParseCameraParam(v);
            return p == null ? (object)null : new List<object> { p[0], p[1], p[2], p[3] };
        }).ToList();
        var eases = new[] { 0.0, 0.25, 0.5, 0.75, 1.0 }.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["t"] = t, ["inOut"] = Projection.EaseInOutCubic(t), ["out"] = Projection.EaseOutCubic(t),
        }).ToList();
        var a = new ProjCamera(Opts(("tx", 0.0), ("ty", 0.0), ("scale", 10.0)));
        var b = new ProjCamera(Opts(("tx", 20.0), ("ty", 10.0), ("scale", 80.0), ("cx", 100.0)));
        var lerped = new[] { 0.0, 0.33, 0.5, 1.0 }
            .Select(t => (object)CamOut(Projection.LerpCamera(a, b, t))).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["norm"] = norm, ["normBig"] = normBig, ["params"] = paras, ["eases"] = eases, ["lerped"] = lerped,
        };
    }

    static List<object> QuadOut(List<ProjPoint> quad)
        => quad.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x"] = p.x, ["y"] = p.y, ["s"] = p.s, ["depth"] = p.depth,
        }).ToList();

    static void CompareProjection(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "proj.basics": got = ProjBasics(); break;
                case "proj.official": got = ProjOfficial(); break;
                case "proj.fit": got = ProjFit(); break;
                case "proj.preset": got = ProjPreset(); break;
                case "proj.pick": got = ProjPick(); break;
                case "proj.math": got = ProjMath(); break;
                default: Fail("projection: 未知场景 " + name); continue;
            }
            CheckStr("projection " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("projection: " + n + " 项");
    }
}
