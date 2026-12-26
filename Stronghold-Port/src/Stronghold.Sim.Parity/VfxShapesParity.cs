// Stronghold.Sim.Parity / VfxShapesParity.cs
//
// public/js/render/vfx/shapes.js 的对拍：ShapeModule 的几何采样（各形状 / shell / 自身变换 / 随机量 / MultiMode /
// mesh 顶点·边·三角形 / MeshRenderer 矩阵）。每个用例用同一组 Rng 种子采样若干次。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double[] DArrOrNull(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null) return null;
        return e.EnumerateArray().Select(x => x.GetDouble()).ToArray();
    }

    static VfxMesh ParseMesh(JsonElement e)
    {
        var m = new VfxMesh();
        if (e.TryGetProperty("positions", out var p)) m.positions = DArrOrNull(p);
        if (e.TryGetProperty("normals", out var n)) m.normals = DArrOrNull(n);
        if (e.TryGetProperty("submeshes", out var s) && s.ValueKind == JsonValueKind.Array)
        {
            m.submeshes = new List<int[]>();
            foreach (var sub in s.EnumerateArray())
                m.submeshes.Add(sub.EnumerateArray().Select(x => x.GetInt32()).ToArray());
        }
        return m;
    }

    static void CompareVfxShapes(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxshapes.run") { Fail("vfxshapes: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var ctxEl = spec.GetProperty("ctx");
            var ctx = new ShapeCtx
            {
                time = ctxEl.GetProperty("time").GetDouble(), tau = ctxEl.GetProperty("tau").GetDouble(),
                index = ctxEl.GetProperty("index").GetInt32(), count = ctxEl.GetProperty("count").GetInt32(),
            };
            var seeds = spec.GetProperty("seeds").EnumerateArray().Select(x => (int)x.GetDouble()).ToList();
            int samples = spec.GetProperty("samples").GetInt32();
            var m1 = ParseMesh(spec.GetProperty("mesh"));
            var meshData = new Dictionary<string, VfxMesh>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("meshData").EnumerateObject())
                meshData[p.Name] = ParseMesh(p.Value);
            var meshMatrix = spec.GetProperty("meshMatrix").EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();

            var outCases = new List<object>();
            foreach (var ce in spec.GetProperty("cases").EnumerateArray())
            {
                var m = (Dictionary<string, object>)FromJson(ce.GetProperty("m"));
                bool hasMeshOf = ce.GetProperty("meshOf").GetBoolean();
                var res = new VfxShapeRes
                {
                    mesh = key => meshData.TryGetValue(key, out var mm) ? mm : null,
                    meshOf = hasMeshOf ? (Func<Dictionary<string, object>, VfxMeshResult>)(_ =>
                        new VfxMeshResult { data = m1, matrix = meshMatrix }) : null,
                };
                var shape = new VfxShape(m, res);
                var rows = new List<object>();
                foreach (var seed in seeds)
                {
                    var rng = new VfxRng((uint)seed);
                    var vals = new List<object>();
                    for (int i = 0; i < samples; i++)
                    {
                        var o = shape.Sample(rng, ctx, new ShapeOut());
                        vals.Add(new List<object> { o.px, o.py, o.pz, o.dx, o.dy, o.dz });
                    }
                    rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["seed"] = (double)seed, ["vals"] = vals,
                    });
                }
                outCases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = ce.GetProperty("name").GetString(), ["rows"] = rows,
                });
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outCases };
            CheckStr("vfxshapes " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx shapes: " + n + " 项");
    }
}
