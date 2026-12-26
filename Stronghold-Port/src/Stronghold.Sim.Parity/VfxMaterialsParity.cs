// Stronghold.Sim.Parity / VfxMaterialsParity.cs
//
// public/js/render/vfx/materials.js 的对拍：家族 / 材质编译 / 精简档 / 回落日志。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> MatOut(VfxCompiledMaterial m)
    {
        var defs = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["cvs"] = m.defsCvs, ["weight"] = m.defsWeight, ["lite"] = m.defsLite,
        };
        var floats = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in m.floats) floats[kv.Key] = kv.Value;
        var vecs = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in m.vecs) vecs[kv.Key] = new List<object>(kv.Value.ConvertAll(x => (object)x));
        var textures = new List<object>();
        foreach (var t in m.textures)
            textures.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = t.name, ["key"] = t.key, ["def"] = t.def,
            });
        var state = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["src"] = (double)m.src, ["dst"] = (double)m.dst, ["srcA"] = (double)m.srcA, ["dstA"] = (double)m.dstA,
            ["op"] = m.op, ["zTest"] = m.zTest, ["zWrite"] = m.zWrite, ["cull"] = m.cull,
            ["colorMask"] = (double)m.colorMask,
        };
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["name"] = m.name, ["shader"] = m.shader, ["family"] = m.family, ["defs"] = defs, ["key"] = m.key,
            ["floats"] = floats, ["vecs"] = vecs, ["textures"] = textures, ["state"] = state,
            ["queue"] = m.queue, ["fallback"] = m.fallback,
        };
    }

    static void CompareVfxMaterials(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxmaterials.run") { Fail("vfxmaterials: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");

            var family = new List<object>();
            foreach (var f in spec.GetProperty("familyNames").EnumerateArray())
            {
                object nm = f.ValueKind == JsonValueKind.Null ? null
                    : f.ValueKind == JsonValueKind.String ? (object)f.GetString() : f.GetDouble();
                string fam = VfxMaterials.FamilyOf(nm, out var fb);
                var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["family"] = fam };
                if (fb) d["fallback"] = true;
                family.Add(d);
            }

            var materials = new List<object>();
            var lites = new List<bool>();
            foreach (var l in spec.GetProperty("lites").EnumerateArray()) lites.Add(l.GetBoolean());
            foreach (var me in spec.GetProperty("mats").EnumerateArray())
            {
                var m = (Dictionary<string, object>)FromJson(me.GetProperty("m"));
                foreach (var lite in lites)
                {
                    materials.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["lite"] = lite, ["out"] = MatOut(VfxMaterials.CompileMaterial(m, lite)),
                    });
                }
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["family"] = family, ["materials"] = materials, ["fallback"] = VfxMaterials.FallbackLog(),
            };
            CheckStr("vfxmaterials " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx materials: " + n + " 项");
    }
}
