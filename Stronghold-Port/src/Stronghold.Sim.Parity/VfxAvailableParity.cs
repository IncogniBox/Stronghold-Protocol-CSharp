// Stronghold.Sim.Parity / VfxAvailableParity.cs
//
// public/js/render/vfx/available.js 的对拍：`listHasEffects` 与一次性缓存（0.4 无 sources / installPackFx）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxAvailable(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var bodies = FromJson(spec.GetProperty("bodies")) as Dictionary<string, object>;
            var fixtures = FromJson(spec.GetProperty("fixtures")) as Dictionary<string, object>;

            object Read(string url)
                => url != null && bodies != null && bodies.TryGetValue(url, out var b) ? b : null;

            var lists = new List<object>();
            foreach (var prop in spec.GetProperty("fixtures").EnumerateObject())
            {
                var fx = FromJson(prop.Value);
                lists.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = prop.Name, ["got"] = VfxAvailable.ListHasEffects(fx),
                });
            }

            var st = new VfxAvailable.FxListState();
            st.Reset();
            var log1 = new List<object>();
            var list1 = st.LoadFxList(url => { log1.Add(url); return Read(url); });

            bool reuse = ReferenceEquals(st.LoadFxList(_ => throw new Exception("unexpected fetch")), list1);

            st.Reset();
            var log2 = new List<object>();
            var list2 = st.LoadFxList(url => { log2.Add(url); return Read(url); });

            st.Reset();
            var log3 = new List<object>();
            var list3 = st.LoadFxList(url => { log3.Add(url); return null; });

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["lists"] = lists,
                ["first"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["log"] = log1, ["sources"] = list1 },
                ["reuse"] = reuse,
                ["repack"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["log"] = log2, ["sources"] = list2 },
                ["cleared"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["log"] = log3, ["sources"] = list3 },
                ["listHasEffectsFirst"] = VfxAvailable.ListHasEffects(list1),
                ["listHasEffectsCleared"] = VfxAvailable.ListHasEffects(list3),
                ["hasEffectsMixed"] = VfxAvailable.ListHasEffects(Get(fixtures, "sourcesMixed")),
                ["hasEffectsNone"] = VfxAvailable.ListHasEffects(Get(fixtures, "sourcesNone")),
            };
            CheckStr("vfxavailable", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfxavailable 对拍 " + n + " 项");
        return n;
    }

    static object Get(Dictionary<string, object> d, string k)
        => d != null && d.TryGetValue(k, out var v) ? v : null;
}
