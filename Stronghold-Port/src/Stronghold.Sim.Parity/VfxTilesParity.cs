// Stronghold.Sim.Parity / VfxTilesParity.cs
//
// public/js/render/tiles.js 的纯逻辑切片对拍（parseStage / gridSize / penRects / 深度键 / 条纹 /
// deviceBoxOf / splitQuadGroups / sortQuadOrder / mixColor / parsePenRect）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class TilesFakeDepth : VfxUnits.IDepthCam
    {
        public double DepthOf(double x, double y, double z) => y * 0.5;
    }

    static Dictionary<string, object> RectObj(Rect r)
        => r == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["r0"] = (double)r.r0, ["r1"] = (double)r.r1, ["c0"] = (double)r.c0, ["c1"] = (double)r.c1,
        };

    static Dictionary<string, object> RectObj(object r)
        => r is Rect rr ? RectObj(rr) : null;

    static int CompareVfxTiles(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var stages = new List<Dictionary<string, object>>();
            foreach (var sEl in spec.GetProperty("stages").EnumerateArray())
                stages.Add(FromJson(sEl) as Dictionary<string, object>);
            var quads = FromJson(spec.GetProperty("quads")) as List<object>;
            var deviceIds = FromJson(spec.GetProperty("deviceIds")) as List<object> ?? new List<object>();

            var g1 = VfxTiles.ParseStage(stages[0]);
            var g1b = VfxTiles.ParseStage(stages[0], new[] { 4.0, 12.0 }, new[] { 0.0, 13.0 });
            var g2 = VfxTiles.ParseStage(stages[1]);
            var g3 = VfxTiles.ParseStage(stages[2]);

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["stages"] = new List<object> { g1.Rows, g1b.Rows, g2.Rows, g3.Rows },
                ["pens"] = new List<object>
                {
                    VfxTiles.PenRects(stages[0]).Select(x => (object)RectObj(x)).ToList(),
                    VfxTiles.PenRects(stages[1]).Select(x => (object)RectObj(x)).ToList(),
                    VfxTiles.PenRects(stages[2]).Select(x => (object)RectObj(x)).ToList(),
                },
                ["stripes"] = new List<object>
                {
                    VfxTiles.StripeSegments(2, 3),
                    VfxTiles.StripeSegments(2, 3, 0.1, 0.3),
                    VfxTiles.StripeSegments(0, 0, 0.25, 0.2),
                },
                ["depth"] = new List<object>
                {
                    VfxTiles.RowDepthKey(new TilesFakeDepth(), 4),
                    VfxTiles.BoxDepthKey(new TilesFakeDepth(), 4),
                    VfxTiles.ROW_KEY.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                },
                ["devices"] = deviceIds.Select(x => (object)VfxTiles.DeviceBoxOf(x)).ToList(),
                ["deviceBox"] = VfxTiles.DEVICE_BOX,
                ["split"] = SplitSum(VfxTiles.SplitQuadGroups(quads)),
                ["sorts"] = new List<object>
                {
                    SortOut(quads, 3), SortOut(quads, -2),
                },
                ["mix"] = new List<object>
                {
                    VfxTiles.MixColor(0x102030, 0xffeedd, 0.5),
                    VfxTiles.MixColor(0, 0xffffff, 1.5),
                    VfxTiles.MixColor(0xff0000, 0x00ff00, -1),
                },
                ["penRect"] = new List<object>
                {
                    RectObj(VfxTiles.ParsePenRect("((1,2),(3,4))")),
                    RectObj(VfxTiles.ParsePenRect("x")),
                    RectObj(VfxTiles.ParsePenRect("((4,4),(1,1))")),
                    RectObj(VfxTiles.ParsePenRect("((1.5,2),(3,4))")),
                },
            };
            var meshStage = FromJson(spec.GetProperty("stageMesh")) as Dictionary<string, object>;
            var uv = FromJson(spec.GetProperty("uv")) as Dictionary<string, object>;
            var light = FromJson(spec.GetProperty("light")) as Dictionary<string, object>;
            var gM = VfxTiles.ParseStage(meshStage);
            var tileQuads = VfxTiles.BuildTileQuads(gM, uv);
            var boxQuads = new List<object>();
            VfxTiles.BoxQuads(boxQuads, uv, 3, 4, 0, 0.84, 0.74, "road", "lowSide");
            VfxTiles.BoxQuads(boxQuads, uv, 2.2, 5.1, 0.3, 0.5, 0.2, "cliff", "cliff",
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rot"] = 1.0, ["alpha"] = 0.75, ["kind"] = "device", ["row"] = 5.0, ["col"] = 2.0,
                });
            var meshQuads = new List<object>(tileQuads);
            meshQuads.AddRange(boxQuads);
            int nq = meshQuads.Count;
            var mesh = new VfxTiles.MeshRec
            {
                Quads = meshQuads, Pos = new float[nq * 8], Uvq = new float[nq * 12], Col = new float[nq * 16],
                Idx = new int[nq * 6], Order = new int[nq],
            };
            VfxTiles.ProjectMesh(new TilesMeshCam(), mesh, light, new VfxTiles.MeshPoint());
            List<object> Dbl(Func<double, object> f, System.Collections.IEnumerable src)
            {
                var l = new List<object>();
                foreach (var x in src) l.Add(f(Convert.ToDouble(x)));
                return l;
            }
            outs["mesh"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tileQuads"] = tileQuads, ["boxQuads"] = boxQuads,
                ["planeCount"] = (double)VfxTiles.BuildPlaneQuads(gM, 5).Count,
                ["pos"] = Dbl(x => x, mesh.Pos), ["uvq"] = Dbl(x => x, mesh.Uvq), ["col"] = Dbl(x => x, mesh.Col),
                ["idx"] = Dbl(x => x, mesh.Idx), ["order"] = Dbl(x => x, mesh.Order),
            };
            var gotCanon = Canon(outs);
            CheckStr("vxtiles", gotCanon, c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx tiles pure: " + n + " 项");
        return n;
    }

    static object SplitSum(VfxTiles.QuadGroups g)
    {
        var rows = new List<object>();
        foreach (var kv in g.Rows) rows.Add(new List<object> { kv.Key, kv.Value });
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ground"] = g.Ground, ["rows"] = rows,
        };
    }

    static object SortOut(List<object> quads, double camX)
    {
        var order = Enumerable.Range(0, quads.Count).ToList();
        VfxTiles.SortQuadOrder(order, quads, camX);
        return order.Select(x => (object)(double)x).ToList();
    }

    sealed class TilesMeshCam : VfxTiles.IMeshCam
    {
        public double Tx => 4;
        public void Project(double x, double y, double z, VfxTiles.MeshPoint p)
        {
            p.x = x * 100 + y * 3; p.y = -y * 50 - z * 20; p.s = 30 + y; p.depth = 6 + y * 0.2 - z;
        }
    }
}
