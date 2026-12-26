// Stronghold.Sim.Parity / VfxSkillPlanParity.cs
//
// public/js/render/vfx/skills.js 的计划切片与 秘术师 充能的对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxSkillPlan(string path)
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
                case "vxsp.hitGroups":
                {
                    var groups = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        groups.Add(VfxSkillPlan.HitGroups(FromJson(cs) as List<object>));
                    outp = Dict("groups", groups);
                    break;
                }
                case "vxsp.hitOpts":
                {
                    var opts = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        opts.Add(VfxSkillPlan.HitOptsOf(FromJson(cs) as List<object>));
                    outp = Dict("opts", opts);
                    break;
                }
                case "vxsp.mountName":
                {
                    var names = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        names.Add(VfxSkillPlan.MountPointName(FromJson(cs)));
                    outp = Dict("names", names);
                    break;
                }
                case "vxsp.anchor":
                {
                    var anchors = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        anchors.Add(VfxSkillPlan.AnchorOf(FromJson(cs)));
                    outp = Dict("anchors", anchors);
                    break;
                }
                case "vxsp.dirFamilies":
                {
                    var uses = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        uses.Add(VfxSkillPlan.DirFamilies(FromJson(cs) as List<object>));
                    outp = Dict("uses", uses);
                    break;
                }
                case "vxsp.shot":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var projs = GetD(idx, "projectiles");
                    var shots = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        shots.Add(VfxSkillPlan.ShotOf(FromJson(cs) as Dictionary<string, object>, projs));
                    outp = Dict("shots", shots);
                    break;
                }
                case "vxsp.attach":
                {
                    var attaches = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        attaches.Add(VfxSkillPlan.AttachUses(FromJson(cs) as Dictionary<string, object>));
                    outp = Dict("attaches", attaches);
                    break;
                }
                case "vxsp.planUses":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var plans = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var opts = new VfxSkillPlan.PlanUsesOpts();
                        if (cs.TryGetProperty("mode", out var m))
                        {
                            if (m.ValueKind == JsonValueKind.Null) opts.modeAll = true;
                            else if (m.ValueKind == JsonValueKind.String) opts.mode = m.GetString();
                        }
                        var plan = VfxSkills.EmptyPlan(null, null);
                        VfxSkillPlan.PlanUses(idx, plan, FromJson(cs.GetProperty("uses")) as List<object>, opts);
                        plans.Add(plan);
                    }
                    outp = Dict("plans", plans);
                    break;
                }
                case "vxsp.skillPlan":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var plans = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var opts = new VfxSkillPlan.SkillPlanOpts();
                        if (cs.TryGetProperty("rec", out var rec) && rec.ValueKind == JsonValueKind.Object)
                            opts.rec = FromJson(rec) as Dictionary<string, object>;
                        if (cs.TryGetProperty("descs", out var descs) && descs.ValueKind == JsonValueKind.Object)
                        {
                            var dm = FromJson(descs) as Dictionary<string, object>;
                            opts.describe = key => dm != null && dm.TryGetValue(key, out var v) ? v : null;
                        }
                        plans.Add(VfxSkillPlan.SkillPlan(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("skillId")), opts));
                    }
                    outp = Dict("plans", plans);
                    break;
                }
                case "vxsp.attackFx":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var fxs = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var plan = VfxSkillPlan.SkillPlan(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("skillId")), new VfxSkillPlan.SkillPlanOpts());
                        fxs.Add(VfxSkillPlan.AttackFx(plan,
                            cs.TryGetProperty("heal", out var h) && h.ValueKind == JsonValueKind.True,
                            cs.TryGetProperty("ranged", out var rg) && rg.ValueKind == JsonValueKind.True));
                    }
                    outp = Dict("fxs", fxs);
                    break;
                }
                case "vxsp.targets":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var targets = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var plan = VfxSkillPlan.SkillPlan(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("skillId")), new VfxSkillPlan.SkillPlanOpts());
                        targets.Add(VfxSkillPlan.TargetsOf(idx, plan));
                    }
                    outp = Dict("targets", targets);
                    break;
                }
                case "vxsp.projectile":
                {
                    var keys = new List<object>();
                    foreach (var cs in spec.GetProperty("plans").EnumerateArray())
                        keys.Add(VfxSkillPlan.SkillProjectile(FromJson(cs) as Dictionary<string, object>));
                    outp = Dict("keys", keys);
                    break;
                }
                case "vxsp.buffDuration":
                {
                    var durations = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        durations.Add(VfxSkillPlan.BuffDuration(FromJson(cs) as Dictionary<string, object>));
                    outp = Dict("durations", durations);
                    break;
                }
                case "vxsp.enemySkills":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var lists = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        lists.Add(VfxSkillPlan.EnemySkillsOf(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("rec")) as Dictionary<string, object>));
                    outp = Dict("lists", lists);
                    break;
                }
                case "vxsp.planFor":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var fors = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var o = new VfxSkills.ResolveOpts
                        {
                            info = FromJson(cs.GetProperty("info")) as Dictionary<string, object>,
                            rec = FromJson(cs.GetProperty("rec")) as Dictionary<string, object>,
                            unitKey = FromJson(cs.GetProperty("unitKey")) as string,
                        };
                        fors.Add(VfxSkillPlan.PlanFor(idx, o));
                    }
                    outp = Dict("fors", fors);
                    break;
                }
                case "vxsp.slotKey":
                {
                    var keys = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        keys.Add(VfxSkillPlan.SlotKey(FromJson(cs.GetProperty("entry")) as Dictionary<string, object>,
                            FromJson(cs.GetProperty("dir"))));
                    outp = Dict("keys", keys);
                    break;
                }
                case "vxsp.chargeFromIndex":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var prefabs = GetD(idx, "prefabs");
                    var sources = new List<object>
                    {
                        VfxSkillPlan.ChargeFromIndex(FromJson(spec.GetProperty("groups")) as List<object>, prefabs),
                        VfxSkillPlan.ChargeFromIndex(FromJson(spec.GetProperty("groups2")) as List<object>, prefabs),
                        VfxSkillPlan.ChargeFromIndex(new List<object>(), prefabs),
                        VfxSkillPlan.ChargeFromIndex(null, prefabs),
                    };
                    outp = Dict("sources", sources);
                    break;
                }
                case "vxsp.chargeSource":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var sources = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        sources.Add(VfxSkillPlan.ChargeSource(idx, FromJson(cs)));
                    outp = Dict("sources", sources);
                    break;
                }
                case "vxsp.chargePlan":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var plans = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        plans.Add(VfxSkillPlan.ChargePlan(idx, FromJson(cs)));
                    outp = Dict("plans", plans);
                    break;
                }
                case "vxsp.chargeStep":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var steps = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var plan = VfxSkillPlan.ChargePlan(idx, FromJson(cs.GetProperty("unitKey")));
                        steps.Add(VfxSkillPlan.ChargeStep(plan, FromJson(cs.GetProperty("prev")),
                            FromJson(cs.GetProperty("next"))));
                    }
                    outp = Dict("steps", steps);
                    break;
                }
                case "vxsp.chargeKeys":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var keys = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        keys.Add(VfxSkillPlan.ChargeKeys(VfxSkillPlan.ChargePlan(idx, FromJson(cs))));
                    outp = Dict("keys", keys);
                    break;
                }
                case "vxsp.targetBound":
                {
                    var bounds = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        bounds.Add(VfxSkillPlan.TargetBound(FromJson(cs)).OrderBy(x => x, StringComparer.Ordinal)
                            .Cast<object>().ToList());
                    outp = Dict("bounds", bounds);
                    break;
                }
                case "vxsb.cover":
                {
                    var covers = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var pair = cs.EnumerateArray().Select(FromJson).ToList();
                        covers.Add(VfxSkillPlan.CoverOf(pair.Count > 0 ? pair[0] : null,
                            pair.Count > 1 ? pair[1] : null));
                    }
                    outp = Dict("covers", covers);
                    break;
                }
                case "vxsb.boundBySkill":
                {
                    outp = Dict("obj", ToPlain(VfxSkillPlan.BOUND_BY_SKILL));
                    break;
                }
                case "vxsb.bindingEffects":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var lists = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        lists.Add(VfxSkillPlan.BindingEffects(idx, FromJson(cs) as Dictionary<string, object>));
                    outp = Dict("lists", lists);
                    break;
                }
                case "vxsb.bindingKeys":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var keys = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        keys.Add(VfxSkillPlan.BindingKeysOfSkill(idx, FromJson(cs)));
                    outp = Dict("keys", keys);
                    break;
                }
                case "vxsb.enemyKinds":
                {
                    outp = Dict("kinds", ToPlain(VfxSkillPlan.ENEMY_FX_KINDS));
                    break;
                }
                case "vxsb.aura":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var auras = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        auras.Add(VfxSkillPlan.AuraTargets(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("talent"))));
                    outp = Dict("auras", auras);
                    break;
                }
                case "vxsb.modeLoops":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var lists = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        lists.Add(VfxSkillPlan.ModeLoopKeys(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("talent"))));
                    outp = Dict("lists", lists);
                    break;
                }
                case "vxsb.enemyKeys":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var lists = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        lists.Add(VfxSkillPlan.EnemyBindingKeys(idx, FromJson(cs)));
                    outp = Dict("lists", lists);
                    break;
                }
                default:
                    Fail("vxsp: 未知场景 " + name);
                    continue;
            }
            CheckStr("vxsp " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx skill plan: " + n + " 项");
        return n;
    }

    static Dictionary<string, object> Dict(string k, object v)
        => new Dictionary<string, object>(StringComparer.Ordinal) { [k] = v };

    static Dictionary<string, object> ToPlain(Dictionary<string, List<object>> d)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in d) outp[kv.Key] = kv.Value;
        return outp;
    }

    static Dictionary<string, object> GetD(Dictionary<string, object> d, string k)
        => d != null && d.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;
}
