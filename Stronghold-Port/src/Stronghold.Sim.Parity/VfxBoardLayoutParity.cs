// Stronghold.Sim.Parity / VfxBoardLayoutParity.cs
//
// public/js/render/board3d/layout.js 的纯几何对拍（areaFor / unionAreas / classifyStage / heightOf /
// buildBoard 全网格缓冲 / tube / stageDevices / objToBoard / boxProjectUV）。网格缓冲按 Float32 字节做 SHA-256。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static byte[] BLFloatBytes(float[] a)
    {
        var b = new byte[a.Length * 4];
        for (int i = 0; i < a.Length; i++)
        {
            uint u = unchecked((uint)BitConverter.SingleToInt32Bits(a[i]));
            b[i * 4] = (byte)u; b[i * 4 + 1] = (byte)(u >> 8); b[i * 4 + 2] = (byte)(u >> 16); b[i * 4 + 3] = (byte)(u >> 24);
        }
        return b;
    }

    static byte[] BLIndexBytes(int[] a, bool i32)
    {
        int w = i32 ? 4 : 2;
        var b = new byte[a.Length * w];
        for (int i = 0; i < a.Length; i++)
        {
            uint u = unchecked((uint)a[i]);
            b[i * w] = (byte)u;
            if (w == 2) b[i * w + 1] = (byte)(u >> 8);
            else { b[i * w + 1] = (byte)(u >> 8); b[i * w + 2] = (byte)(u >> 16); b[i * w + 3] = (byte)(u >> 24); }
        }
        return b;
    }

    static string BLSha(byte[] bytes)
    {
        var h = SHA256.HashData(bytes);
        var sb = new StringBuilder(h.Length * 2);
        foreach (var x in h) sb.Append(x.ToString("x2"));
        return sb.ToString();
    }

    static Dictionary<string, object> BLMeshOut(BoardMesh m)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["vc"] = (double)m.vertexCount,
            ["tc"] = (double)m.triangleCount,
            ["i32"] = m.index32,
            ["pos"] = (double)m.position.Length,
            ["nrm"] = (double)m.normal.Length,
            ["uv"] = (double)m.uv.Length,
            ["col"] = (double)m.color.Length,
            ["idx"] = (double)m.index.Length,
            ["dpos"] = BLSha(BLFloatBytes(m.position)),
            ["dnrm"] = BLSha(BLFloatBytes(m.normal)),
            ["duv"] = BLSha(BLFloatBytes(m.uv)),
            ["dcol"] = BLSha(BLFloatBytes(m.color)),
            ["didx"] = BLSha(BLIndexBytes(m.index, m.index32)),
        };

    static List<object> BLRectList(IEnumerable<Rect> rects)
        => rects.Select(r => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["r0"] = (double)r.r0, ["r1"] = (double)r.r1, ["c0"] = (double)r.c0, ["c1"] = (double)r.c1,
        }).ToList();

    static List<Rect> BLRects(object raw)
    {
        if (!(raw is List<object> list)) return null;
        var outp = new List<Rect>();
        foreach (var it in list)
        {
            var d = (Dictionary<string, object>)it;
            outp.Add(new Rect((int)(double)d["r0"], (int)(double)d["r1"], (int)(double)d["c0"], (int)(double)d["c1"]));
        }
        return outp;
    }

    static List<object> BLNums(double[] xs) => xs.Select(x => (object)x).ToList();

    static Dictionary<string, object> BLTileOut(BoardTile t)
    {
        var o = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["r"] = (double)t.r, ["c"] = (double)t.c, ["glyph"] = t.glyph,
            ["content"] = t.content, ["inArea"] = t.inArea, ["drawn"] = t.drawn,
            ["h"] = t.h, ["raised"] = t.raised, ["tint"] = BLNums(t.tint),
            ["surf"] = t.surf, ["rot"] = (double)t.rot, ["flipX"] = t.flipX,
        };
        if (t.glass.HasValue) o["glass"] = t.glass.Value;
        if (t.side != null) o["side"] = t.side;
        if (t.sideTint != null) o["sideTint"] = BLNums(t.sideTint);
        if (t.panels) o["panels"] = true;
        return o;
    }

    static Dictionary<string, object> BLDeviceOut(BoardDevice d)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["kind"] = d.kind, ["r"] = (double)d.r, ["c"] = (double)d.c, ["dir"] = d.dir,
            ["z0"] = d.z0, ["key"] = d.key, ["alias"] = d.alias, ["rangeTiles"] = d.rangeTiles,
        };

    static string BLGridSig(List<List<BoardTile>> grid)
        => string.Join(";", grid.Select(row => string.Join("|", row.Select(t =>
            t.r + "," + t.c + "," + t.glyph + "," + (t.drawn ? 1 : 0) + ",0x" + Bits(t.h).ToString("x16")
            + "," + t.surf + "," + t.rot + "," + (t.flipX ? 1 : 0) + "," + (t.side ?? "")))));

    static Dictionary<string, object> BLTerrain(Dictionary<string, List<List<int>>> t)
    {
        var o = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in t)
            o[kv.Key] = kv.Value.Select(p => (object)new List<object> { (double)p[0], (double)p[1] }).ToList();
        return o;
    }

    static int CompareVfxBoardLayout(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var stage = (Dictionary<string, object>)FromJson(spec.GetProperty("stage"));
            string[] kinds = { "normal", "unite", "boss", "bossPrep", "hidden", "all" };

            var areas = new List<object>();
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var k in kinds) d[k] = BLRectList(VfxBoardLayout.AreaFor(k));
                areas.Add(d);
            }
            var areaNormal = VfxBoardLayout.AreaFor("normal");
            var areaAll = VfxBoardLayout.AreaFor("all");
            var unions = new List<object>
            {
                BLRectList(VfxBoardLayout.UnionAreas(areaNormal, areaAll)),
                BLRectList(VfxBoardLayout.UnionAreas(areaAll, null, VfxBoardLayout.AreaFor("boss"))),
                BLRectList(VfxBoardLayout.UnionAreas()),
            };

            var classifies = new List<object>();
            var heights = new List<object>();
            foreach (var cc in spec.GetProperty("classCases").EnumerateArray())
            {
                var st = stage;
                var area = BLRects(FromJson(cc.GetProperty("area")));
                var grid = VfxBoardLayout.ClassifyStage(st, area);
                classifies.Add(grid.Select(row => (object)row.Select(t => (object)BLTileOut(t)).ToList()).ToList());
                var hs = new List<object>();
                foreach (var (r, k) in new[] { (-1, 0), (0, 0), (2, 12), (3, 3), (9, 2), (14, 6), (18, 20), (19, 0) })
                    hs.Add(VfxBoardLayout.HeightOf(grid, r, k));
                heights.Add(hs);
            }

            var resolved = VfxBoardAtlas.ResolveUvTable(null);
            var builds = new List<object>();
            foreach (var bc in spec.GetProperty("buildCases").EnumerateArray())
            {
                var st = stage;
                var optsJ = bc.GetProperty("opts");
                var opts = new BoardBuildOpts();
                var area = BLRects(FromJson(optsJ.TryGetProperty("area", out var av) ? av : default));
                if (area != null) opts.area = area;
                if (optsJ.TryGetProperty("devices", out var dv)) opts.devices = dv.GetBoolean();
                if (optsJ.TryGetProperty("platformMesh", out var pv)) opts.platformMesh = pv.GetBoolean();
                var b = VfxBoardLayout.BuildBoard(st, opts);
                var buckets = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var (k, m) in new (string, BoardMesh)[]
                {
                    ("board", b.buckets.board), ("decal", b.buckets.decal), ("pipe", b.buckets.pipe),
                    ("glass", b.buckets.glass), ("raised", b.buckets.raised), ("raisedDecal", b.buckets.raisedDecal),
                }) buckets[k] = BLMeshOut(m);
                builds.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["opts"] = FromJson(optsJ),
                    ["gates"] = b.gates.Select(g => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["r"] = (double)g.r, ["c"] = (double)g.c, ["kind"] = g.kind, ["z"] = g.z,
                    }).ToList(),
                    ["devices"] = b.devices.Select(d => (object)BLDeviceOut(d)).ToList(),
                    ["terrain"] = BLTerrain(b.terrain),
                    ["edges"] = b.edges.Select(e => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["r"] = (double)e.r, ["c"] = (double)e.c, ["dir"] = e.dir, ["z"] = e.z,
                    }).ToList(),
                    ["buckets"] = buckets,
                    ["bounds"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x0"] = b.bounds[0], ["x1"] = b.bounds[1], ["y0"] = b.bounds[2], ["y1"] = b.bounds[3],
                    },
                    ["stats"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["tiles"] = (double)b.tiles, ["vertices"] = (double)b.vertices,
                    },
                    ["gridSig"] = BLGridSig(b.grid),
                });
            }

            var tubes = new List<object>();
            foreach (var tc in spec.GetProperty("tubeCases").EnumerateArray())
            {
                var a = tc[0].EnumerateArray().Select(x => x.GetDouble()).ToArray();
                var b = tc[1].EnumerateArray().Select(x => x.GetDouble()).ToArray();
                double rad = tc[2].GetDouble();
                int seg = tc[3].GetInt32();
                var geom = new BoardGeom();
                VfxBoardLayout.Tube(geom, a, b, rad, seg);
                tubes.Add(BLMeshOut(geom.Finish()));
            }

            var grid0 = VfxBoardLayout.ClassifyStage(stage);
            var devicesX = new Dictionary<string, object>(StringComparer.Ordinal) { ["devices"] = "x" };
            var deviceSets = new List<object>
            {
                VfxBoardLayout.StageDevices(stage, grid0).Select(d => (object)BLDeviceOut(d)).ToList(),
                VfxBoardLayout.StageDevices(devicesX, grid0).Select(d => (object)BLDeviceOut(d)).ToList(),
                VfxBoardLayout.StageDevices(new Dictionary<string, object>(StringComparer.Ordinal), null)
                    .Select(d => (object)BLDeviceOut(d)).ToList(),
            };

            var objs = new List<object>();
            var boxed = new List<object>();
            foreach (var oc in spec.GetProperty("objCases").EnumerateArray())
            {
                var pos = oc.GetProperty("position").EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();
                float[] nrm = oc.GetProperty("normal").ValueKind == JsonValueKind.Null
                    ? null
                    : oc.GetProperty("normal").EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();
                double s = oc.GetProperty("s").GetDouble();
                var (op, on) = VfxBoardLayout.ObjToBoard(pos, nrm, s);
                objs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pos"] = BLSha(BLFloatBytes(op)),
                    ["nrm"] = on == null ? null : BLSha(BLFloatBytes(on)),
                    ["plen"] = (double)op.Length,
                    ["nlen"] = on == null ? null : (object)(double)on.Length,
                });
                var (uv, bounds) = VfxBoardLayout.BoxProjectUv(op, on, resolved["concrete"], resolved["graySide"]);
                boxed.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["duv"] = BLSha(BLFloatBytes(uv)),
                    ["uvc"] = (double)uv.Length,
                    ["bounds"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x0"] = bounds[0], ["x1"] = bounds[1], ["y0"] = bounds[2],
                        ["y1"] = bounds[3], ["z0"] = bounds[4], ["z1"] = bounds[5],
                    },
                });
            }

            var constants = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["CLIFF"] = VfxBoardLayout.CLIFF,
                ["BEVEL"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["low"] = BLNums(VfxBoardLayout.BEVEL_LOW), ["block"] = BLNums(VfxBoardLayout.BEVEL_BLOCK),
                },
                ["BASIN"] = VfxBoardLayout.BASIN,
                ["RAISED_FOOT"] = VfxBoardLayout.RAISED_FOOT,
                ["PANEL"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rim"] = VfxBoardLayout.PANEL_RIM, ["seam"] = VfxBoardLayout.PANEL_SEAM,
                    ["lift"] = VfxBoardLayout.PANEL_LIFT,
                },
                ["AREAS"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["normal"] = BLRectList(VfxBoardLayout.AREAS_NORMAL),
                    ["unite"] = BLRectList(VfxBoardLayout.AREAS_UNITE),
                    ["boss"] = BLRectList(VfxBoardLayout.AREAS_BOSS),
                    ["all"] = BLRectList(VfxBoardLayout.AREAS_ALL),
                },
                ["DEVICE_H"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["platform"] = VfxBoardLayout.DeviceH("platform"),
                    ["sealedFloor"] = VfxBoardLayout.DeviceH("sealedFloor"),
                    ["waterPlatform"] = VfxBoardLayout.DeviceH("waterPlatform"),
                },
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["constants"] = constants,
                ["areas"] = areas,
                ["unions"] = unions,
                ["classifies"] = classifies,
                ["heights"] = heights,
                ["builds"] = builds,
                ["tubes"] = tubes,
                ["devices"] = deviceSets,
                ["obj"] = objs,
                ["box"] = boxed,
            };
            CheckStr("vxboardlayout", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx board layout pure: " + n + " 项");
        return n;
    }
}
