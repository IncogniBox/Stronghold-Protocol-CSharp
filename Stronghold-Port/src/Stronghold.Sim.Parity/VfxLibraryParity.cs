// Stronghold.Sim.Parity / VfxLibraryParity.cs
//
// public/js/render/vfx/library.js 的对拍：来源叠加（包优先）、是否有特效、每键 URL / has、共享表（index /
// textures）的深合并与 version、Unity 内置网格、网格颜色归一化。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double[] LibArr(JsonElement e)
        => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(x => x.GetDouble()).ToArray() : null;

    static VfxMesh ParseLibMesh(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        var m = new VfxMesh();
        if (e.TryGetProperty("positions", out var p)) m.positions = LibArr(p);
        if (e.TryGetProperty("normals", out var n)) m.normals = LibArr(n);
        if (e.TryGetProperty("uv0", out var u)) m.uv0 = LibArr(u);
        if (e.TryGetProperty("colors", out var c)) m.colors = LibArr(c);
        if (e.TryGetProperty("submeshes", out var s) && s.ValueKind == JsonValueKind.Array)
        {
            m.submeshes = new List<int[]>();
            foreach (var sub in s.EnumerateArray())
                m.submeshes.Add(sub.EnumerateArray().Select(x => x.GetInt32()).ToArray());
        }
        return m;
    }

    static object LibMeshRec(VfxMesh m)
    {
        if (m == null) return null;
        List<object> D(double[] a) => a == null ? null : new List<object>(a.Select(x => (object)x));
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["positions"] = D(m.positions), ["normals"] = D(m.normals), ["uv0"] = D(m.uv0), ["colors"] = D(m.colors),
            ["submeshes"] = m.submeshes == null ? null
                : new List<object>(m.submeshes.Select(s => (object)new List<object>(s.Select(x => (object)(double)x)))),
        };
    }

    static void CompareVfxLibrary(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxlibrary.run") { Fail("vfxlibrary: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");

            var meshes = new List<object>();
            foreach (var nm in spec.GetProperty("names").EnumerateArray())
                meshes.Add(LibMeshRec(VfxLibrary.BuiltinMesh(nm.ValueKind == JsonValueKind.String ? nm.GetString() : null)));

            var normalized = new List<object>();
            foreach (var me in spec.GetProperty("normalize").EnumerateArray())
                normalized.Add(LibMeshRec(VfxLibrary.NormalizeMesh(ParseLibMesh(me))));

            var groups = VfxLibrary.GroupsOf(spec.GetProperty("listGroups").ValueKind == JsonValueKind.Object
                ? FromJson(spec.GetProperty("listGroups")) : null);

            var urls = new List<object>();
            foreach (var u in spec.GetProperty("urls").EnumerateArray())
            {
                string g = u[0].GetString(), k = u[1].GetString();
                urls.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["g"] = g, ["k"] = k, ["url"] = VfxLibrary.Url(groups, g, k),
                });
            }

            var has = new List<object>();
            foreach (var h in spec.GetProperty("has").EnumerateArray())
                has.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["k"] = h.GetString(), ["has"] = VfxLibrary.Has(groups, h.GetString()),
                });

            var avail = new List<object>();
            foreach (var g in spec.GetProperty("preGroups").EnumerateArray())
            {
                var gm = g.ValueKind == JsonValueKind.Object ? (Dictionary<string, object>)FromJson(g) : null;
                avail.Add(VfxLibrary.HasPrefabs(gm));
            }

            var shared = new List<object>();
            foreach (var s in spec.GetProperty("shared").EnumerateArray())
            {
                var body = FromJson(s.GetProperty("body"));
                string kind = s.GetProperty("kind").GetString();
                shared.Add(kind == "index" ? (object)VfxLibrary.IndexBody(body) : VfxLibrary.TexInfoBody(body));
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["meshes"] = meshes, ["normalize"] = normalized, ["groups"] = groups,
                ["available"] = VfxLibrary.HasPrefabs(groups), ["urls"] = urls, ["has"] = has,
                ["avail"] = avail, ["shared"] = shared,
            };
            CheckStr("vfxlibrary " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx library: " + n + " 项");
    }
}
