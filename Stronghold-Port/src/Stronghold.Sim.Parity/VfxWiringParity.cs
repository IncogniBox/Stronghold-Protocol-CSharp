// Stronghold.Sim.Parity / VfxWiringParity.cs
//
// public/js/render/vfx/wiring.js 纯逻辑的对拍：常量、狼群 buff、种子、pickAttacks（含 diffFromLast 的 mem）、modeVariant。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static PickKind KindOf(JsonElement e)
    {
        var k = new PickKind();
        if (e.ValueKind != JsonValueKind.Object) return k;
        k.heal = e.TryGetProperty("heal", out var h) && h.ValueKind == JsonValueKind.True;
        k.ranged = e.TryGetProperty("ranged", out var r) && r.ValueKind == JsonValueKind.True;
        k.blocked = e.TryGetProperty("blocked", out var b) && b.ValueKind == JsonValueKind.True;
        return k;
    }

    static List<object> IdsOf(List<Dictionary<string, object>> picked)
        => picked.Select(x => x.TryGetValue("id", out var id) ? id : null).ToList();

    static int CompareVfxWiring(string path)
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
                case "vfxwiring.consts":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["castLoop"] = VfxWiring.CAST_LOOP_S, ["timerHitMax"] = VfxWiring.TIMER_HIT_MAX,
                        ["chainLine"] = VfxWiring.CHAIN_LINE_S,
                    };
                    break;
                case "vfxwiring.wolf":
                {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        list.Add(VfxWiring.WolfHolds(FromJson(cs.GetProperty("v")), cs.GetProperty("key").GetString()));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["wolf"] = list };
                    break;
                }
                case "vfxwiring.seed":
                {
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var idEl = cs.GetProperty("id");
                        object id = idEl.ValueKind == JsonValueKind.String ? idEl.GetString() : (object)null;
                        list.Add((double)VfxWiring.SeedOf(id, cs.GetProperty("n").GetDouble()));
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["seeds"] = list };
                    break;
                }
                case "vfxwiring.pick":
                {
                    var cases = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var a = FromJson(cs.GetProperty("a")) as Dictionary<string, object>;
                        var kind = KindOf(cs.GetProperty("kind"));
                        bool hasMem = cs.TryGetProperty("mem", out _);
                        var mem = hasMem ? new Dictionary<object, int>() : null;
                        var calls = new List<object>();
                        foreach (var call in cs.GetProperty("calls").EnumerateArray())
                        {
                            uint seed = (uint)call.GetProperty("seed").GetDouble();
                            int nth = call.GetProperty("nth").GetInt32();
                            var picked = VfxWiring.PickAttacks(a, kind, seed, 0, nth, mem);
                            calls.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["seed"] = (double)seed, ["nth"] = (double)nth, ["picked"] = IdsOf(picked),
                            });
                        }
                        Dictionary<string, object> memOut = null;
                        if (hasMem)
                        {
                            memOut = new Dictionary<string, object>(StringComparer.Ordinal);
                            foreach (var kv in mem) memOut[Convert.ToString(((Dictionary<string, object>)kv.Key)["id"])] = (double)kv.Value;
                        }
                        var csnap = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["label"] = cs.GetProperty("label").GetString(), ["calls"] = calls,
                        };
                        // JS 的 mem 只有带 memCalls 的用例才存在，其余是 undefined（canon 丢键）
                        if (hasMem) csnap["mem"] = memOut;
                        cases.Add(csnap);
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases };
                    break;
                }
                case "vfxwiring.mode":
                {
                    var modes = spec.GetProperty("modes").EnumerateArray().Select(x => (object)(FromJson(x) as Dictionary<string, object>)).ToList();
                    var list = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var m = VfxWiring.ModeVariant(modes, cs.GetProperty("name").GetString(),
                            cs.GetProperty("facing").GetString(), cs.GetProperty("variantsOnly").GetBoolean());
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["name"] = cs.GetProperty("name").GetString(), ["facing"] = cs.GetProperty("facing").GetString(),
                            ["variantsOnly"] = cs.GetProperty("variantsOnly").GetBoolean(),
                            ["out"] = m != null && m.TryGetValue("name", out var mn) ? mn : null,
                        });
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["modes"] = list };
                    break;
                }
                default:
                    Fail("vfxwiring: 未知场景 " + name);
                    continue;
            }
            CheckStr("vfxwiring " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx wiring: " + n + " 项");
        return n;
    }
}
