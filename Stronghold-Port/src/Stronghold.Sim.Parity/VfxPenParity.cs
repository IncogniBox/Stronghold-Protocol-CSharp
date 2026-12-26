// Stronghold.Sim.Parity / VfxPenParity.cs
//
// public/js/render/pen.js 的纯逻辑对拍（penZones / penEntries / penSignature / thinPreview / layoutPen / inPen）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object PenZoneSum(VfxPen.PenZonesResult z)
    {
        object ZoneObj(VfxPen.Zone q) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["anchor"] = new List<object> { (double)q.Anchor[0], (double)q.Anchor[1] },
            ["tiles"] = q.Tiles.Select(t => (object)new List<object> { (double)t[0], (double)t[1] }).ToList(),
        };
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["rect"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["r0"] = (double)z.Rect.r0, ["r1"] = (double)z.Rect.r1,
                ["c0"] = (double)z.Rect.c0, ["c1"] = (double)z.Rect.c1,
            },
            ["lower"] = ZoneObj(z.Lower), ["upper"] = ZoneObj(z.Upper),
            ["zones"] = z.Zones.Select(q => (object)ZoneObj(q)).ToList(),
        };
    }

    static object PenEntrySum(VfxPen.PenEntry e) => new Dictionary<string, object>(StringComparer.Ordinal)
    {
        ["enemyKey"] = e.EnemyKey, ["count"] = (double)e.Count, ["gate"] = e.Gate, ["t"] = e.T,
        ["fly"] = e.Fly, ["boss"] = e.Boss, ["elite"] = e.Elite, ["i"] = (double)e.I,
    };

    static object PenLayoutSum(VfxPen.LayoutResult r)
    {
        var figs = new List<object>();
        foreach (var f in r.Figures)
            figs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = f.Key, ["enemyKey"] = f.EnemyKey, ["row"] = (double)f.Row, ["col"] = (double)f.Col,
                ["x"] = f.X, ["y"] = f.Y, ["fly"] = f.Fly, ["elite"] = f.Elite, ["boss"] = f.Boss,
                ["t"] = f.T, ["zone"] = f.Zone,
            });
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["figures"] = figs, ["total"] = (double)r.Total, ["shown"] = (double)r.Shown, ["sig"] = r.Sig,
        };
    }

    static int CompareVfxPen(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var stage = FromJson(spec.GetProperty("stage")) as Dictionary<string, object>;
            var noRows = FromJson(spec.GetProperty("noRows")) as Dictionary<string, object>;
            var small = FromJson(spec.GetProperty("small")) as Dictionary<string, object>;
            var list = FromJson(spec.GetProperty("list"));
            var list2 = FromJson(spec.GetProperty("list2"));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["zones"] = new List<object>
                {
                    PenZoneSum(VfxPen.PenZones(stage)),
                    PenZoneSum(VfxPen.PenZones(noRows)),
                    PenZoneSum(VfxPen.PenZones(small)),
                },
                ["entries"] = new List<object>
                {
                    VfxPen.PenEntries(list).Select(e => (object)PenEntrySum(e)).ToList(),
                    VfxPen.PenEntries(list2).Select(e => (object)PenEntrySum(e)).ToList(),
                    VfxPen.PenEntries(null).Select(e => (object)PenEntrySum(e)).ToList(),
                },
                ["sigs"] = new List<object>
                {
                    VfxPen.PenSignature(list), VfxPen.PenSignature(list2), VfxPen.PenSignature(null),
                },
                ["thins"] = new List<object>
                {
                    Thin(VfxPen.PenEntries(list), 50), Thin(VfxPen.PenEntries(list2), 5),
                    Thin(VfxPen.PenEntries(list2), 3), Thin(VfxPen.PenEntries(new List<object>()), 50),
                },
                ["layouts"] = new List<object>
                {
                    PenLayoutSum(VfxPen.LayoutPen(list, new VfxPen.LayoutOpts { stage = stage })),
                    PenLayoutSum(VfxPen.LayoutPen(list, new VfxPen.LayoutOpts { stage = stage, max = 3, perTile = 1 })),
                    PenLayoutSum(VfxPen.LayoutPen(list2, new VfxPen.LayoutOpts { stage = noRows, max = 10, perTile = 2 })),
                    PenLayoutSum(VfxPen.LayoutPen(list, new VfxPen.LayoutOpts { stage = small, side = "R" })),
                },
                ["inPen"] = new List<object>
                {
                    VfxPen.InPen(14, 7), VfxPen.InPen(18, 13), VfxPen.InPen(13, 7),
                    VfxPen.InPen(14, 14), VfxPen.InPen(0, 0),
                },
            };
            var gotCanon = Canon(outs);
            CheckStr("vxpen", gotCanon, c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx pen pure: " + n + " 项");
        return n;
    }

    static object Thin(List<VfxPen.PenEntry> entries, int max)
    {
        var outp = new List<object>();
        foreach (var p in VfxPen.ThinPreview(entries, max))
            outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["enemyKey"] = p.Entry.EnemyKey, ["n"] = (double)p.N,
            });
        return outp;
    }
}
