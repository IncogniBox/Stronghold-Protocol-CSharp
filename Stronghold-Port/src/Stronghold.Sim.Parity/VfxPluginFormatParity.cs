// Stronghold.Sim.Parity / VfxPluginFormatParity.cs
//
// public/js/render/vfx/pluginFormat.js 的对拍：限制常量、id/path/归属判据、三处校验、flipbook 帧推进与能力表面。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxPluginFormat(string path)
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
                case "vfxplugin.consts":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["limits"] = FromJson(spec.GetProperty("limits")),
                        ["phases"] = FromJson(spec.GetProperty("phases")),
                    };
                    break;
                case "vfxplugin.ids":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["ids"] = spec.GetProperty("ids").EnumerateArray().Select(x => (object)VfxPluginFormat.FxId(x.GetString())).ToList(),
                    };
                    break;
                case "vfxplugin.paths":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["paths"] = spec.GetProperty("paths").EnumerateArray().Select(x => (object)VfxPluginFormat.FxPath(x.GetString())).ToList(),
                    };
                    break;
                case "vfxplugin.owns":
                {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var owners = cs.GetProperty("owners").EnumerateArray().Select(x => x.GetString()).ToList();
                        list.Add(VfxPluginFormat.OwnsFxUnit(cs.GetProperty("id").GetString(), owners));
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["owns"] = list };
                    break;
                }
                case "vfxplugin.operator":
                {
                    var problems = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        problems.Add(Strings(VfxPluginFormat.OperatorFxProblems(FromJson(cs) as Dictionary<string, object>)));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["problems"] = problems };
                    break;
                }
                case "vfxplugin.flipbook":
                {
                    var problems = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        problems.Add(Strings(VfxPluginFormat.FlipbookProblems(FromJson(cs) as Dictionary<string, object>)));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["problems"] = problems };
                    break;
                }
                case "vfxplugin.plugin":
                {
                    var owners = spec.GetProperty("owners").EnumerateArray().Select(x => x.GetString()).ToList();
                    var problems = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        problems.Add(Strings(VfxPluginFormat.PluginFxProblems(FromJson(cs) as Dictionary<string, object>, owners)));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["problems"] = problems };
                    break;
                }
                case "vfxplugin.frame":
                {
                    var frames = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var b = FromJson(cs.GetProperty("b")) as Dictionary<string, object>;
                        var outs = new List<object>();
                        foreach (var t in cs.GetProperty("times").EnumerateArray())
                            outs.Add(VfxPluginFormat.FlipbookFrame(b, t.GetDouble()));
                        frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["b"] = FromJson(cs.GetProperty("b")), ["out"] = outs,
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["frames"] = frames };
                    break;
                }
                case "vfxplugin.surface":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["surface"] = VfxPluginFormat.PluginFxSurface(),
                    };
                    break;
                default:
                    Fail("vfxplugin: 未知场景 " + name);
                    continue;
            }
            CheckStr("vfxplugin " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx plugin format: " + n + " 项");
        return n;
    }

    static List<object> Strings(List<string> list) => list.Select(x => (object)x).ToList();
}
