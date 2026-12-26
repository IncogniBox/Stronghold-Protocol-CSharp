// Stronghold.Sim.Parity / VfxBoardObjParity.cs
//
// public/js/render/board3d/obj.js 的纯解析对拍（parseObj / mapMesh）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> BODoubles(float[] a) => a.Select(x => (object)(double)x).ToList();

    static object BOMeshOut(ObjMesh m)
    {
        if (m == null) return null;
        var groups = new List<object>();
        foreach (var g in m.groups)
            groups.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = g.name, ["start"] = (double)g.start, ["count"] = (double)g.count,
            });
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["position"] = BODoubles(m.position),
            ["normal"] = m.normal == null ? null : BODoubles(m.normal),
            ["uv"] = m.uv == null ? null : BODoubles(m.uv),
            ["color"] = m.color == null ? null : BODoubles(m.color),
            ["index"] = m.index.Select(x => (object)(double)x).ToList(),
            ["i32"] = m.index32,
            ["groups"] = groups,
            ["bounds"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["min"] = m.min.Select(x => (object)x).ToList(),
                ["max"] = m.max.Select(x => (object)x).ToList(),
            },
        };
    }

    static int CompareVfxBoardObj(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var meshes = new List<ObjMesh>();
            foreach (var t in spec.GetProperty("texts").EnumerateArray())
                meshes.Add(VfxBoardObj.ParseObj(t.ValueKind == JsonValueKind.Null ? null : t.GetString()));
            var meshOut = meshes.Select(m => BOMeshOut(m)).ToList();

            Func<double, double, double, double[]> Fn(string name)
                => name == "shift"
                    ? (x, y, z) => new[] { x + 1, y * 2, z - 1 }
                    : (x, y, z) => new[] { x, y, z };

            var maps = new List<object>();
            foreach (var mc in spec.GetProperty("mapCases").EnumerateArray())
            {
                int i = mc.GetProperty("i").GetInt32();
                string fn = mc.GetProperty("fn").GetString();
                string nfn = mc.GetProperty("nfn").ValueKind == JsonValueKind.Null ? null : mc.GetProperty("nfn").GetString();
                var r = VfxBoardObj.MapMesh(meshes[i], Fn(fn), nfn == null ? null : Fn(nfn));
                maps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["position"] = BODoubles(r.position),
                    ["normal"] = r.normal == null ? null : BODoubles(r.normal),
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["meshes"] = meshOut,
                ["maps"] = maps,
            };
            CheckStr("vxboardobj", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx board obj pure: " + n + " 项");
        return n;
    }
}
