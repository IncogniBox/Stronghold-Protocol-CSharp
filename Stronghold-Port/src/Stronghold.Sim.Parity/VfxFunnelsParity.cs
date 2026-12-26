// Stronghold.Sim.Parity / VfxFunnelsParity.cs
//
// public/js/render/vfx/funnels.js（含它依赖的 skills.mountPointType / eventNum、skillfx.castPhase）的对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxFunnels(string path)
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
                case "vxff.mounts": {
                    var mounts = new List<object>();
                    foreach (var m in spec.GetProperty("mounts").EnumerateArray())
                        mounts.Add(VfxSkills.MountPointType(m.ValueKind == JsonValueKind.String ? m.GetString() : null));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["mounts"] = mounts };
                    break;
                }
                case "vxff.events": {
                    var events = new List<object>();
                    foreach (var e in spec.GetProperty("events").EnumerateArray())
                        events.Add(VfxSkills.EventNum(FromJson(e)));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["events"] = events };
                    break;
                }
                case "vxff.phases": {
                    var phases = new List<object>();
                    foreach (var e in spec.GetProperty("phases").EnumerateArray())
                        phases.Add(VfxSkillFx.CastPhase(FromJson(e) as Dictionary<string, object>));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["phases"] = phases };
                    break;
                }
                case "vxff.plan": {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var plans = new List<object>();
                    foreach (var k in spec.GetProperty("unitKeys").EnumerateArray())
                        plans.Add(VfxFunnels.FunnelPlan(idx, k.ValueKind == JsonValueKind.String ? k.GetString() : null));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["plans"] = plans };
                    break;
                }
                case "vxff.hits": {
                    var projs = FromJson(spec.GetProperty("projs")) as Dictionary<string, object>;
                    var hits = new List<object>();
                    foreach (var k in spec.GetProperty("keys").EnumerateArray())
                    {
                        string key = k.GetString();
                        var proj = projs != null && projs.TryGetValue(key, out var pv) ? pv as Dictionary<string, object> : null;
                        hits.Add(VfxFunnels.ProjectileHits(proj));
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["hits"] = hits };
                    break;
                }
                case "vxff.keys": {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var projs = idx != null && idx.TryGetValue("projectiles", out var pv) ? pv as Dictionary<string, object> : null;
                    var keys = new List<object>();
                    foreach (var k in spec.GetProperty("unitKeys").EnumerateArray())
                    {
                        var plan = VfxFunnels.FunnelPlan(idx, k.ValueKind == JsonValueKind.String ? k.GetString() : null);
                        keys.Add(plan == null ? null : new List<object>(VfxFunnels.PlanKeysList(plan, projs).Select(x => (object)x)));
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["keys"] = keys };
                    break;
                }
                case "vxff.count": {
                    var skills = spec.GetProperty("skills").EnumerateArray().Select(x => FromJson(x) as Dictionary<string, object>).ToList();
                    var counts = spec.GetProperty("counts").EnumerateArray().Select(x => x.GetDouble()).ToList();
                    var rows = new List<object>();
                    foreach (var s in skills)
                    {
                        var row = new List<object>();
                        foreach (var nn in counts) row.Add(VfxFunnels.InitialCount(s, nn));
                        rows.Add(row);
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["counts"] = rows };
                    break;
                }
                case "vxff.emptyplan": {
                    var plans = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        plans.Add(VfxSkills.EmptyPlan(FromJson(cs.GetProperty("unitKey")), FromJson(cs.GetProperty("skillId"))));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["plans"] = plans };
                    break;
                }
                case "vxff.plankeys": {
                    var lists = new List<object>();
                    foreach (var p in spec.GetProperty("plans").EnumerateArray())
                        lists.Add(p.ValueKind == JsonValueKind.Null
                            ? VfxSkills.PlanKeys(null)
                            : VfxSkills.PlanKeys(FromJson(p) as Dictionary<string, object>));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["keys"] = lists };
                    break;
                }
                default:
                    Fail("vxff: 未知场景 " + name);
                    continue;
            }
            CheckStr("vxff " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx funnels: " + n + " 项");
        return n;
    }
}
