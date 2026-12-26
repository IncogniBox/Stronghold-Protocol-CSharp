// Stronghold.Sim / Kits/VersionKits5.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 5 批：
// ver-kichi（吉星）、ver-buildr（青枳）、ver-liesel（复奏）、ver-pianst（车尔尼）、ver-jaksel（杰克）、ver-ctrail（云迹）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // ver-kichi.js — 吉星 (char_4203_kichi)
        static Dictionary<string, object> VKichi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_kichi_1", S2 = "skchr_kichi_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec))),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["kichiS1"] = 0.0;
                        ((Battle)ctx.battle).RemoveBuff(ctx.unit, "kichi:s1atk");
                        return null;
                    },
                    onAttack = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double cap = Math.Max(1, Math.Floor(N(G(sbb, "max_stack_cnt"), 1)));
                        double n = Math.Min(cap, MemN(unit, "kichiS1") + 1);
                        unit.mem["kichiS1"] = n;
                        battle.AddBuff(unit, M("key", "kichi:s1atk",
                            "mods", Mods("atkPct", N(G(sbb, "atk")) * n),
                            "refresh", "replace", "tags", KitShared.Tags("skill")));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["kichiS1"] = 0.0;
                        ((Battle)ctx.battle).RemoveBuff(ctx.unit, "kichi:s1atk");
                        return null;
                    },
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")),
                        "batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec))),
                    onStart = ctx => { ctx.unit.mem["kichiCycle"] = 0.0; return null; },
                    onAttack = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var order = new[]
                        {
                            ("sluggish", N(G(sbb, "attack@sluggish"))),
                            ("bind", N(G(sbb, "attack@unmoveable"))),
                            ("stun", N(G(sbb, "attack@stun"))),
                        };
                        int i = (int)MemN(unit, "kichiCycle");
                        unit.mem["kichiCycle"] = (double)(i + 1);
                        var (key, dur) = order[i % order.Length];
                        if (!(dur > 0)) return null;
                        foreach (var t in ctx.targets ?? new List<Unit>())
                            if (t != null && t.alive && t.side == "enemy")
                                battle.ApplyStatus(t, key, new StatusOpts { duration = dur, source = unit });
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double scale = N(G(t0, "damage_scale"));
                    double max = Math.Max(0, Math.Floor(N(G(t0, "max_stack_cnt"))));
                    if (!(scale > 0) || !(max > 0)) return;
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    unit.mem["kichiSeen"] = seen;
                    void Apply()
                    {
                        int n = seen.Count;
                        if (!(n > 0)) return;
                        battle.AddBuff(unit, M("key", "kichi:luck",
                            "mods", Mods("dmgDealtMul", 1 + scale * n),
                            "persist", true, "allowDead", true, "refresh", "replace",
                            "tags", KitShared.Tags("talent")));
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Apply();
                    }, 0, unit);
                    battle.On("kill", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var victim = KitShared.Get(c, "victim") as Unit;
                        if (!ReferenceEquals(KitShared.Get(c, "killer"), unit) || victim == null || victim.side != "enemy") return;
                        string id = victim.defId;
                        if (string.IsNullOrEmpty(id)) return;
                        if (seen.Contains(id) || seen.Count >= max) return;
                        seen.Add(id);
                        Apply();
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-buildr.js — 青枳 (char_488_buildr)
        static Dictionary<string, object> VBuildr(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_charge_cost[3]", S2 = "skchr_buildr_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            double hp = N(G(t0, "max_hp"));
            double wait = N(G(t0, "interval"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant", trigger = "SP_FULL",
                    onStart = ctx =>
                    {
                        ((Battle)ctx.battle).AddDp(ctx.unit.ownerId, N(G(sbb, "cost")));
                        return null;
                    },
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "toggle", duration = VersionKitShared.PosDur(rec),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        battle.AddDp(unit.ownerId, N(G(sbb, "cost")));
                        double uses = MemN(unit, "buildrUses") + 1;
                        unit.mem["buildrUses"] = uses;
                        bool second = uses >= 2;
                        double atk = N(G(sbb, second ? "buildr_s_2[b].atk" : "atk"));
                        double defv = N(G(sbb, second ? "buildr_s_2[b].def" : "def"));
                        var mods = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (atk != 0) mods["atkPct"] = atk;
                        if (defv != 0) mods["defPct"] = defv;
                        if (mods.Count > 0)
                            battle.AddBuff(unit, M("key", "buildr:s2", "mods", mods, "source", unit));
                        skill.timeLeft = second ? double.PositiveInfinity : Math.Max(0.01, skill.duration);
                        if (!second) { unit.mem["buildrDp"] = null; return null; }
                        unit.mem["buildrDp"] = M(
                            "acc", 0.0,
                            "iv", N(G(sbb, "buildr_s_2[b].interval")),
                            "per", N(G(sbb, "buildr_s_2[b].cost")));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        if (!double.IsInfinity(skill.timeLeft))
                        {
                            skill.timeLeft -= ctx.dt;
                            if (skill.timeLeft <= 1e-9) { skill.End("duration"); return null; }
                        }
                        if (!(unit.mem.TryGetValue("buildrDp", out var mv) && mv is Dictionary<string, object> m)) return null;
                        double iv = N(KitShared.Get(m, "iv"));
                        double per = N(KitShared.Get(m, "per"));
                        if (!(iv > 0) || !(per > 0)) return null;
                        m["acc"] = N(KitShared.Get(m, "acc")) + ctx.dt;
                        int guard = 0;
                        while (N(KitShared.Get(m, "acc")) + 1e-9 >= iv && guard++ < 8)
                        {
                            m["acc"] = N(KitShared.Get(m, "acc")) - iv;
                            battle.AddDp(unit.ownerId, per);
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        battle.RemoveBuff(ctx.unit, "buildr:s2");
                        ctx.unit.mem["buildrDp"] = null;
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double atk = N(G(tb, "atk")), defv = N(G(tb, "def"));
                    if (atk != 0 || defv != 0)
                        KitShared.ToggleBuff(battle, unit, "buildr:block",
                            () => unit.blocking.Count > 0, Mods("atkPct", atk, "defPct", defv));
                    if (!(hp > 0) || !(wait > 0)) return;
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        unit.mem["buildrUses"] = 0.0;
                        int seq = unit.deploySeq;
                        battle.After(wait, (b, __) =>
                        {
                            if (!KitShared.Up(unit) || unit.deploySeq != seq) return;
                            b.AddBuff(unit, M("key", "buildr:hp", "mods", Mods("hpPct", hp),
                                "source", unit, "tags", KitShared.Tags("talent")));
                        }, unit);
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-liesel.js — 复奏 (char_4031_liesel)
        static Dictionary<string, object> VLiesel(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_liesel_1", S2 = "skchr_liesel_2";
            const double LIESEL_SPLASH = 1.7;
            var t0 = KitShared.TalentBb(chess, 0);
            bool hasTalent = G(t0, "damage_scale") != null;
            double boost = N(G(t0, "damage_scale"), 1);
            double minN = N(G(t0, "min_target_cnt"), 3);
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M("atkScale", N(G(sbb, "atk_scale"), 1), "splashRadius", LIESEL_SPLASH),
                };
                if (id == S2)
                {
                    double scale = N(G(sbb, "atk_scale"), 1);
                    double n = Math.Max(1, Math.Floor(N(G(sbb, "max_target_cnt"), 1)));
                    double dotScale = N(G(sbb, "liesel_s_2[dot].atk_scale"));
                    double dotDur = Math.Round(N(G(sbb, "liesel_s_2[dot].duration")));
                    return new SkillSpec
                    {
                        kind = "instant",
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var targets = KitShared.EnemiesInGrid(battle, unit, null, (int)n);
                            var hit = new HashSet<int>();
                            foreach (var e in targets)
                            {
                                if (e == null || !e.alive) continue;
                                var cluster = battle.FoesInRadius(e.x, e.y, LIESEL_SPLASH, true);
                                double mul = hasTalent && cluster.Count >= minN ? boost : 1;
                                double amount = unit.s.atk * scale * mul;
                                battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                    "amount", amount, "type", "arts", "tags", KitShared.Tags("liesel:cast"))));
                                hit.Add(e.id);
                                foreach (var o in cluster)
                                {
                                    if (ReferenceEquals(o, e) || !o.alive) continue;
                                    battle.DealDamage(unit, o, Damage.MakeDamageInfo(M(
                                        "amount", amount, "type", "arts", "isSplash", true,
                                        "tags", KitShared.Tags("liesel:cast"))));
                                    hit.Add(o.id);
                                }
                            }
                            if (!(dotDur > 0) || !(dotScale > 0) || hit.Count == 0) return null;
                            double snap = unit.s.atk;
                            int ticks = 0;
                            battle.Every(1.0, (b, sc) =>
                            {
                                if (!KitShared.Up(unit) || ++ticks > dotDur) { sc.Cancel(); return; }
                                foreach (var foe in b.enemies)
                                {
                                    if (!hit.Contains(foe.id) || !foe.alive) continue;
                                    b.DealDamage(unit, foe, Damage.MakeDamageInfo(M(
                                        "amount", snap * dotScale, "type", "arts",
                                        "tags", KitShared.Tags("liesel:dot", "dot"))));
                                }
                            }, unit);
                            return null;
                        },
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (!hasTalent) return;
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        unit.mem["lieselBoost"] = false;
                        var primary = c.targets != null && c.targets.Count > 0 ? c.targets[0] : null;
                        if (primary == null) return;
                        double r = (c.profile != null && c.profile.splashRadius > 0)
                            ? c.profile.splashRadius
                            : (unit.profile != null && unit.profile.splashRadius > 0 ? unit.profile.splashRadius : 1.1);
                        if (battle.FoesInRadius(primary.x, primary.y, r, true).Count >= minN)
                            unit.mem["lieselBoost"] = true;
                    }, 0, unit);
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || !Json.Truthy(unit.mem.TryGetValue("lieselBoost", out var bv) ? bv : null)
                            || c.dmg == null || !c.dmg.isAttack) return;
                        var tags = c.dmg.tags ?? new List<string>();
                        if (tags.Contains("dot") || tags.Contains("liesel:dot") || tags.Contains("liesel:cast")) return;
                        c.dmg.mul *= boost;
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-pianst.js — 车尔尼 (char_4047_pianst)
        static readonly List<object> PIANST_GRID3 = new List<object>
        {
            KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0),
            KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
            KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
        };

        static Dictionary<string, object> VPianst(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_pianst_1", S2 = "skchr_pianst_2", STACK = "pianst:stack";
            var t0 = KitShared.TalentBb(chess, 0);
            double echo = N(G(t0, "atk_scale"));
            double traitScale = N(G(KitShared.TraitBb(chess), "atk_scale"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "resMul", 1 + N(G(sbb, "magic_resistance"))),
                    attack = M("dmgType", "arts"),
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("hpPct", N(G(sbb, "max_hp")), "taunt", N(G(sbb, "taunt_level"))),
                    attack = M("dmgType", "arts"),
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double amount = unit.s.atk * N(G(sbb, "atk_scale"), 1);
                        foreach (var e in KitShared.EnemiesInGrid(battle, unit, PIANST_GRID3))
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", amount, "type", "arts", "isSkill", true,
                                "tags", KitShared.Tags("skill"))));
                        battle.RemoveBuff(unit, STACK);
                        return null;
                    },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.StatBuff(battle, unit, "pianst:echo", ("resFlat", N(G(t0, "magic_resistance"))));
                    var s2bb = KitShared.Obj(KitShared.SkillRec(chess, S2), "bb");
                    double per = N(G(s2bb, "atk"));
                    double cap = Math.Max(1, Math.Floor(N(G(s2bb, "max_stack_cnt"), 10)));
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        var d = c.dmg;
                        if (d == null) return;
                        var tags = d.tags;
                        if (tags != null && (tags.Contains("pianst:echo") || tags.Contains("pianst:trait"))) return;
                        if (ReferenceEquals(c.target, unit) && d.type == "arts"
                            && c.source != null && c.source.side == "enemy" && c.source.alive && echo > 0)
                            battle.DealDamage(unit, c.source, Damage.MakeDamageInfo(M(
                                "amount", unit.s.atk * echo, "type", "arts", "isSkill", true,
                                "tags", KitShared.Tags("pianst:echo"))));
                        if (!(traitScale > 0)) return;
                        var sk = unit.skill;
                        if (sk == null || !sk.active) return;
                        bool mine = ReferenceEquals(c.source, unit) && d.isAttack;
                        bool taken = ReferenceEquals(c.target, unit) && c.source != null && c.source.side == "enemy"
                                     && d.type != "element" && d.amount > 0;
                        if (!mine && !taken) return;
                        var other = mine ? c.target : c.source;
                        if (other == null || !other.alive) return;
                        battle.DealDamage(unit, other, Damage.MakeDamageInfo(M(
                            "amount", unit.s.atk * traitScale, "type", "arts", "isSkill", true,
                            "tags", KitShared.Tags("pianst:trait"))));
                    }, 0, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var sk = unit.skill;
                        if (!ReferenceEquals(c.target, unit) || sk == null || !sk.active || sk.id != S2) return;
                        if (c.source == null || c.source.side != "enemy" || c.type == "element" || !(c.amount > 0)) return;
                        if (!(per > 0)) return;
                        battle.AddBuff(unit, M("key", STACK, "refresh", "stack", "maxStacks", cap,
                            "mods", Mods("atkPct", per)));
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-jaksel.js — 杰克 (char_347_jaksel)
        static Unit JakselCounterTarget(Battle battle, Unit unit, Unit source)
        {
            var inRange = KitShared.EnemiesInGrid(battle, unit, null);
            if (source != null && source.side == "enemy" && source.alive && inRange.Contains(source)) return source;
            Unit best = null;
            double bestD = double.PositiveInfinity;
            foreach (var e in battle.enemies)
            {
                if (!e.alive) continue;
                double d = KitShared.Cheb(unit, e);
                if (d < bestD - 1e-9 || (Math.Abs(d - bestD) <= 1e-9 && best != null && e.id < best.id))
                {
                    bestD = d;
                    best = e;
                }
            }
            return best;
        }

        static Dictionary<string, object> VJaksel(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_jaksel_1", S2 = "skchr_jaksel_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            var s2 = KitShared.Obj(KitShared.SkillRec(chess, S2), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M("atkScale", N(G(sbb, "atk_scale"), 1)),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration",
                    attack = M("noAttack", true),
                    mods = Mods("dodgePhys", N(G(sbb, "jaksel_skill_2[evade].prob"))),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double talentP = N(G(t0, "prob"));
                    if (talentP > 0)
                        battle.AddBuff(unit, M("key", "jaksel:talentDodge", "mods", Mods("dodgePhys", talentP),
                            "persist", true, "allowDead", true, "tags", KitShared.Tags("talent")));
                    double moduleP = N(G(tb, "prob"));
                    if (moduleP > 0)
                        battle.AddBuff(unit, M("key", "jaksel:moduleDodge", "mods", Mods("dodgePhys", moduleP),
                            "persist", true, "allowDead", true, "tags", KitShared.Tags("talent")));
                    double aspd = N(G(t0, "charge_atk_speed_on_evade.attack_speed"));
                    double aspdDur = N(G(t0, "charge_atk_speed_on_evade.duration"));
                    battle.On("dodge", (ctx, _) =>
                    {
                        var c = (DodgeCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || !c.cancelled || c.dmg == null || c.dmg.type != "phys") return;
                        if (!(aspd > 0) || !(aspdDur > 0)) return;
                        battle.AddBuff(unit, M("key", "jaksel:evadeAspd", "mods", Mods("aspd", aspd),
                            "duration", aspdDur, "refresh", "replace", "tags", KitShared.Tags("talent")));
                    }, 0, unit);
                    battle.On("dodge", (ctx, _) =>
                    {
                        var c = (DodgeCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || !c.cancelled || c.dmg == null || c.dmg.type != "phys") return;
                        if (!KitShared.Up(unit) || unit.skill == null || !unit.skill.active || unit.skill.id != S2) return;
                        if (!unit.canAct || unit.hasFlag("disarm")) return;
                        double ratio = N(G(s2, "base_attack_time"));
                        if (battle.time + 1e-9 < MemN(unit, "jakselReady")) return;
                        var target = JakselCounterTarget(battle, unit, c.source);
                        unit.mem["jakselReady"] = battle.time + (ratio > 0 ? ratio * unit.s.interval : 0);
                        double scale = N(G(s2, "attack@atk_scale"));
                        if (target == null || !(scale > 0)) return;
                        battle.DealDamage(unit, target, Damage.MakeDamageInfo(M(
                            "amount", unit.s.atk * scale, "type", "phys",
                            "tags", KitShared.Tags("jaksel:counter"))));
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-ctrail.js — 云迹 (char_4165_ctrail)
        static void CtrailTakeOff(Battle battle, Unit unit)
        {
            battle.ReleaseBlocked(unit);
            battle.Fx("takeoff", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
        }

        static Dictionary<string, object> VCtrail(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_ctrail_1", S2 = "skchr_ctrail_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var s2 = KitShared.Obj(KitShared.SkillRec(chess, S2), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double maxWalk = Math.Max(0, Math.Floor(N(G(s2, "attack@max_walk_target"), 2)));
            double maxT = Math.Max(1, Math.Floor(N(G(s2, "attack@max_target"), 3)));
            double airScale = N(G(t0, "atk_scale"), 1);
            double groundDef = N(G(t0, "def"));
            var LIFTOFF = M("liftoff", true, "blockFly", true);
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", activateOnDeploy = true, spCost = 0.0, spType = "none", trigger = "NEVER",
                        duration = VersionKitShared.PosDur(rec),
                        mods = Mods("atkPct", N(G(sbb, "atk")), "dodgePhys", N(G(sbb, "prob"))),
                        flags = new Dictionary<string, object>(LIFTOFF, StringComparer.Ordinal),
                        targeting = g != null ? new TargetingSpec { rangeGrid = g } : null,
                        onStart = ctx => { CtrailTakeOff((Battle)ctx.battle, ctx.unit); return null; },
                        onEnd = ctx => { ((Battle)ctx.battle).ReleaseBlocked(ctx.unit); return null; },
                    };
                }
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        flags = new Dictionary<string, object>(LIFTOFF, StringComparer.Ordinal),
                        targeting = g != null
                            ? new TargetingSpec { rangeGrid = g, maxTargets = maxT }
                            : new TargetingSpec { maxTargets = maxT },
                        attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            if (ch.target == null || !ch.target.alive || !ch.target.isFlying) return null;
                            double dur = N(G(sbb, "attack@sluggish"));
                            if (dur > 0)
                                ((Battle)ch.battle).ApplyStatus(ch.target, "sluggish",
                                    new StatusOpts { duration = dur, source = ch.unit });
                            return null;
                        })),
                        onStart = ctx => { CtrailTakeOff((Battle)ctx.battle, ctx.unit); return null; },
                        onEnd = ctx => { ((Battle)ctx.battle).ReleaseBlocked(ctx.unit); return null; },
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            var outp = M(
                "skills", ks.skills, "skill", ks.skill,
                "talent", null);
            outp["trait"] = M("blockFly", false);
            outp["talents"] = KitShared.L(Talent((battle, unit) =>
            {
                void Drop() => battle.RemoveBuff(unit, "trait:skywalker");
                Drop();
                battle.On("deploy", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Drop();
                }, 0, unit);
                if (groundDef != 0)
                    KitShared.ToggleBuff(battle, unit, "ctrail:ground", () => !unit.hasFlag("liftoff"),
                        ("defPct", groundDef));
                if (airScale != 1)
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || !KitShared.Up(unit) || !unit.hasFlag("liftoff")
                            || c.dmg == null || !c.dmg.isAttack) return;
                        c.dmg.mul *= airScale;
                    }, 0, unit);
                battle.On("beforeAttack", (ctx, _) =>
                {
                    var c = (BeforeAttackCtx)ctx;
                    if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active || unit.skill.id != S2) return;
                    var prof = c.profile ?? unit.profile ?? new UnitProfile();
                    var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, prof);
                    foreach (var e in battle.BlockedTargets(unit, prof)) if (!cands.Contains(e)) cands.Add(e);
                    if (cands.Count == 0) return;
                    Targeting.SortEnemyTargets(battle, unit, cands, prof.priority);
                    int ground = 0;
                    var outpList = new List<Unit>();
                    foreach (var e in cands)
                    {
                        if (outpList.Count >= maxT) break;
                        if (!e.isFlying)
                        {
                            if (ground >= maxWalk) continue;
                            ground++;
                        }
                        outpList.Add(e);
                    }
                    if (outpList.Count > 0) c.targets = outpList;
                }, 0, unit);
            }));
            outp.Remove("talent");
            return outp;
        }
    }
}
