// Stronghold.Sim.Parity / VfxPluginLibraryParity.cs
//
// public/js/render/vfx/pluginLibrary.js 的对拍：载荷过滤（经 mergePluginFx 的等价观察）、fx 写入展开、
// 与官方 index 的命名空间合并。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxPluginLibrary(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object outp = null;
            switch (name)
            {
                case "vxpl.valid2": {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var e = FromJson(cs.GetProperty("e"));
                        var effects = new Dictionary<string, object>(StringComparer.Ordinal) { ["my-mod"] = e };
                        Dictionary<string, object> merged;
                        try { merged = VfxPluginLibrary.MergePluginFx(null, effects); }
                        catch { list.Add(null); continue; }
                        var descriptors = (Dictionary<string, object>)merged["descriptors"];
                        var index = (Dictionary<string, object>)merged["index"];
                        var pluginUnits = (Dictionary<string, object>)index["pluginUnits"];
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["descriptor"] = descriptors.ContainsKey("plugin:my-mod:p1"),
                            ["unit"] = pluginUnits.TryGetValue("char_x_my_mod_1", out var u) ? u : null,
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["valid"] = list };
                    break;
                }
                case "vxpl.prepare": {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var d = FromJson(cs.GetProperty("doc")) as Dictionary<string, object>;
                        bool check = cs.GetProperty("check").GetBoolean();
                        var res = VfxPluginLibrary.PreparePluginFx(d, new Dictionary<string, object>(), (dd, vs) => check);
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(), ["out"] = res,
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = list };
                    break;
                }
                case "vxpl.merge": {
                    var index = FromJson(spec.GetProperty("index")) as Dictionary<string, object>;
                    var effects = FromJson(spec.GetProperty("effects")) as Dictionary<string, object>;
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["out"] = MergeOut(VfxPluginLibrary.MergePluginFx(index, effects)) };
                    break;
                }
                case "vxpl.merge-empty":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["out"] = MergeOut(VfxPluginLibrary.MergePluginFx(null, new Dictionary<string, object>())) };
                    break;
                default:
                    Fail("vxpl: 未知场景 " + name);
                    continue;
            }
            CheckStr("vxpl " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx plugin library: " + n + " 项");
        return n;
    }

    static Dictionary<string, object> MergeOut(Dictionary<string, object> r)
    {
        List<object> Entries(string key) => ((Dictionary<string, object>)r[key])
            .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["index"] = r["index"], ["descriptors"] = Entries("descriptors"), ["textures"] = r["textures"],
            ["books"] = Entries("books"), ["bindings"] = r["bindings"], ["silent"] = r["silent"],
        };
    }
}
