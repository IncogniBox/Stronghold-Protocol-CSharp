// Stronghold.Sim.Parity / VfxPluginValidateParity.cs
//
// public/js/render/vfx/pluginValidate.js 的对拍：boundedFxJson 与 validateFxPrefab 的通过 / 失败消息。
using System;
using System.Collections.Generic;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxPluginValidate(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var cases = c.GetProperty("spec").GetProperty("cases");
            var outp = new List<object>();
            foreach (var cs in cases.EnumerateArray())
            {
                string msg = null;
                try
                {
                    if (name == "vfxvalidate.bounded") VfxPluginValidate.BoundedFxJson(FromJson(cs.GetProperty("value")));
                    else if (name == "vfxvalidate.prefab")
                        VfxPluginValidate.ValidateFxPrefab(FromJson(cs.GetProperty("d")),
                            FromJson(cs.GetProperty("textures")) as Dictionary<string, object>);
                    else { Fail("vfxvalidate: 未知场景 " + name); break; }
                }
                catch (InvalidOperationException e) { msg = e.Message; }
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["label"] = cs.GetProperty("label").GetString(), ["out"] = msg,
                });
            }
            object body;
            if (name == "vfxvalidate.bounded") body = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outp };
            else body = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outp };
            CheckStr("vfxvalidate " + name, Canon(body), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx plugin validate: " + n + " 项");
        return n;
    }
}
