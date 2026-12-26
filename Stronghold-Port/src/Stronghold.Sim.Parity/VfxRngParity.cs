// Stronghold.Sim.Parity / VfxRngParity.cs
//
// public/js/render/vfx/rng.js 的对拍：mulberry32 序列 / 32 位种子 / range / hashRand / RF 字段表。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareVfxRng(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            if (name == "vfxrng.seq")
            {
                var cases = new List<object>();
                foreach (var seedEl in spec.GetProperty("seeds").EnumerateArray())
                {
                    uint seed = (uint)seedEl.GetDouble();
                    var r = new VfxRng(seed);
                    var nexts = new List<object>();
                    for (int i = 0; i < 24; i++) nexts.Add(r.Next());
                    var seeds = new List<object>();
                    for (int i = 0; i < 6; i++) seeds.Add((double)r.Seed());
                    var ranges = new List<object>();
                    for (int i = 0; i < 5; i++) ranges.Add(r.Range(-3.5, 7.25));
                    cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["seed"] = (double)seed, ["nexts"] = nexts, ["seeds"] = seeds, ["ranges"] = ranges,
                    });
                }
                got = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases };
            }
            else if (name == "vfxrng.hash")
            {
                var cases = new List<object>();
                foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                {
                    uint s = (uint)cs[0].GetDouble();
                    int f = cs[1].GetInt32();
                    cases.Add(new List<object> { (double)s, (double)f, VfxRand.HashRand(s, f) });
                }
                got = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases };
            }
            else if (name == "vfxrng.rf")
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var f in typeof(VfxRand.RF).GetFields())
                    if (f.IsLiteral && !f.IsInitOnly) d[f.Name] = (double)Convert.ToInt32(f.GetRawConstantValue());
                got = d;
            }
            else
            {
                Fail("vfxrng: 未知场景 " + name);
                continue;
            }
            CheckStr("vfxrng " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx rng: " + n + " 项");
    }
}
