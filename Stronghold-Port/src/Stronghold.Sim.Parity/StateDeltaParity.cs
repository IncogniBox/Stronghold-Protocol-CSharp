// Stronghold.Sim.Parity / StateDeltaParity.cs
//
// 上游 0.4 `shared/stateDelta.js` 的纯函数对拍：isStateKind / diffState / applyStatePatch。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareStateDelta(string path)
    {
        object M(params object[] kv) => KitShared.M(kv);
        object L(params object[] xs) => KitShared.L(xs);

        var cases = new List<(string name, object a, object b)>
        {
            ("noop", M("a", 1.0, "b", L(1.0, 2.0)), M("a", 1.0, "b", L(1.0, 2.0))),
            ("nested", M("a", M("x", 1.0, "y", 2.0), "b", L(M("c", 1.0)), "d", "s"),
                M("a", M("x", 1.0, "y", 3.0), "b", L(M("c", 2.0)), "d", "s", "e", true)),
            ("array-len", M("a", L(1.0, 2.0, 3.0)), M("a", L(1.0, 2.0))),
            ("type", M("a", M("x", 1.0)), M("a", L(1.0))),
            ("delete", M("a", 1.0, "b", 2.0), M("a", 1.0)),
            ("add", M(), M("k", "v")),
            ("unsafe", M(), new Dictionary<string, object>(StringComparer.Ordinal) { ["__proto__"] = 1.0 }),
            ("deep", M("a", M("b", M("c", L(0.0, M("d", 1.0))))), M("a", M("b", M("c", L(0.0, M("d", 2.0)))))),
        };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        got["kinds"] = new List<object>
        {
            StateDelta.IsStateKind("m.public"), StateDelta.IsStateKind("m.private"),
            StateDelta.IsStateKind("m.fields"), StateDelta.IsStateKind("b.snap"), StateDelta.IsStateKind(null),
        };
        got["diff"] = cases.Select(c => (object)KitShared.L(c.name, StateDelta.Diff(c.a, c.b))).ToList();
        got["apply"] = cases.Select(c =>
        {
            var ops = StateDelta.Diff(c.a, c.b);
            if (ops == null) return (object)KitShared.L(c.name, null);
            try { return KitShared.L(c.name, StateDelta.Apply(c.a, ops)); }
            catch (Exception e) { return KitShared.L(c.name, KitShared.M("error", e.Message)); }
        }).ToList();

        var bad = new List<object>
        {
            new List<object> { new List<object> { "t" } },
            new List<object> { new List<object> { new List<object>() } },
            new List<object> { new List<object> { new List<object> { "a", "b" } } },
            new List<object> { new List<object> { new Dictionary<string, object>(StringComparer.Ordinal), 2.0 } },
            new List<object> { new List<object> { new List<object> { "x" }, 2.0 } },
        };
        got["applyBad"] = bad.Select(ops =>
        {
            try { return (object)KitShared.M("ok", StateDelta.Apply(M("a", 1.0), ops as List<object>)); }
            catch (Exception e) { return KitShared.M("error", e.Message); }
        }).ToList();
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            string want = c.GetProperty("out").GetString();
            if (!got.TryGetValue(name, out var value)) { Fail("statedelta." + name + " (missing in C#)"); continue; }
            string have = Canon(value);
            if (have != want) Fail("statedelta." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("statedelta 对拍 " + n + " 项");
        return n;
    }
}
