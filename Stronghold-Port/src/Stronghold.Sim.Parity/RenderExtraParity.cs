// Stronghold.Sim.Parity / RenderExtraParity.cs
//
// public/js/render/fx/speeds.js、fx/limits.js、render/manifold.js 的对拍：
// 投射物速度（sim 表优先 / PROJ 备份 / 兜底）、共用常量与缓动、流形复制形态。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareRenderExtra(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            switch (name)
            {
                case "speeds.projSpeed":
                {
                    var kinds = new[] { "arrow", "bolt", "bomb", "lob", "orb", "drone", "enemy", "boomerang", "boomerangReturn", "droneBomb", "mystery" };
                    Func<string, object> all = _ => kinds.Select(k => (object)new List<object> { k, FxSpeeds.ProjSpeed(k) }).ToList();
                    FxSpeeds.ClearSimProjectileSpeeds();
                    var noSim = all(null);
                    FxSpeeds.SetSimProjectileSpeeds(new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["arrow"] = 20, ["bolt"] = 0, ["orb"] = -1, ["droneBomb"] = 7, ["mystery"] = 3,
                    }, 4.5);
                    var withSim = all(null);
                    FxSpeeds.SetSimProjectileSpeeds(null);
                    var cleared = all(null);
                    FxSpeeds.SetSimProjectileSpeeds(new Dictionary<string, double>(StringComparer.Ordinal) { ["arrow"] = 2 }, 0);
                    var zeroBack = new List<object> { FxSpeeds.ProjSpeed("boomerangReturn"), FxSpeeds.ProjSpeed("arrow") };
                    FxSpeeds.SetSimProjectileSpeeds(null);
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["noSim"] = noSim, ["withSim"] = withSim, ["cleared"] = cleared, ["zeroBack"] = zeroBack,
                    };
                    break;
                }
                case "limits.consts":
                {
                    var clamp = new List<object>();
                    foreach (var raw in spec.GetProperty("clamp").EnumerateArray())
                    {
                        double v = raw[0].ValueKind == JsonValueKind.Null ? double.NaN : raw[0].GetDouble();
                        double lo = raw[1].GetDouble(), hi = raw[2].GetDouble();
                        clamp.Add(new List<object> { v, lo, hi, FxLimits.Clamp(v, lo, hi) });
                    }
                    var easeOut = new List<object>();
                    foreach (var raw in spec.GetProperty("easeOut").EnumerateArray())
                        easeOut.Add(new List<object> { raw[0].GetDouble(), FxLimits.EaseOut(raw[0].GetDouble()) });
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["MAX_PARTICLES"] = FxLimits.MAX_PARTICLES.ToDictionary(k => k.Key, k => (object)k.Value),
                        ["SKILL_GOLD"] = FxLimits.SKILL_GOLD,
                        ["NO_OPTS"] = FxLimits.NO_OPTS.ToDictionary(k => k.Key, k => k.Value),
                        ["clamp"] = clamp,
                        ["easeOut"] = easeOut,
                    };
                    break;
                }
                case "manifold.forms":
                {
                    var isManifold = new List<object>();
                    foreach (var raw in spec.GetProperty("isManifold").EnumerateArray())
                    {
                        var info = (Dictionary<string, object>)FromJson(raw[0]);
                        isManifold.Add(new List<object> { info, Manifold.IsManifold(info) });
                    }
                    var copyForm = new List<object>();
                    foreach (var raw in spec.GetProperty("copyForm").EnumerateArray())
                    {
                        var rec = (Dictionary<string, object>)FromJson(raw[0]);
                        copyForm.Add(new List<object> { rec, Manifold.ManifoldCopyForm(rec) });
                    }
                    var attackForm = new List<object>();
                    foreach (var raw in spec.GetProperty("attackForm").EnumerateArray())
                    {
                        var kind = FromJson(raw[0]);
                        attackForm.Add(new List<object> { kind, Manifold.ManifoldAttackForm(kind) });
                    }
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = Manifold.MANIFOLD,
                        ["isManifold"] = isManifold,
                        ["copyForm"] = copyForm,
                        ["attackForm"] = attackForm,
                    };
                    break;
                }
                default:
                    Fail("render-extra: 未知场景 " + name);
                    continue;
            }
            CheckStr("render-extra " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("render extra: " + n + " 项");
    }
}
