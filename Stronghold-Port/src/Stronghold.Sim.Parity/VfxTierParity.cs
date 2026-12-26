// Stronghold.Sim.Parity / VfxTierParity.cs
//
// public/js/render/vfx/tier.js 的对拍：设置值 × 是否可用 × 触摸设备 → 档位。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareVfxTier(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxtier.run") { Fail("vfxtier: 未知场景 " + name); continue; }
            var cases = new List<object>();
            foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                string value = cs[0].ValueKind == JsonValueKind.Null ? null : cs[0].GetString();
                bool available = cs[1].GetBoolean();
                bool touch = cs[2].GetBoolean();
                cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["value"] = value, ["available"] = available, ["touch"] = touch,
                    ["out"] = VfxTier.ResolveOfficialFx(value, available, touch),
                });
            }
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cases"] = cases,
                ["list"] = new List<object>(Array.ConvertAll(VfxTier.OFFICIAL_FX, x => (object)x)),
            };
            CheckStr("vfxtier " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx tier: " + n + " 项");
    }
}
