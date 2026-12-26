// Stronghold.Sim / Kits/VersionKits1.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 1 批（键 = 干员 charId）：
// ver-glassb（真理）、ver-frncat（慕斯）、ver-ethan（伊桑）、ver-fang2（历阵锐枪芬）、
// ver-quercu（夏栎）、ver-cuttle（安哲拉）、ver-halo（星源）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // ver-glassb.js — 真理 (char_195_glassb)
        static Dictionary<string, object> VGlassb(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_glassb_1", S2 = "skchr_glassb_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess,
                        VersionKitShared.DescOf(rec))),
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = N(G(sbb, "attack@max_target"), 1),
                        rangeGrid = VersionKitShared.GridOf(rec),
                    },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.StatBuff(battle, unit, "glassb:talent", new Dictionary<string, double>
                    {
                        ["defPct"] = N(G(t0, "def")), ["aspd"] = N(G(t0, "attack_speed")),
                    });
                })));
        }

        // =============================================================================================================
        // ver-frncat.js — 慕斯 (char_185_frncat)
        static Dictionary<string, object> VFrncat(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_frncat_1", S2 = "skchr_frncat_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            double prob = N(G(t0, "prob"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        double deb = N(G(sbb, "frncat_s_1[debuff].atk"));
                        double dur = N(G(sbb, "frncat_s_1[debuff].duration"));
                        if (ch.target == null || !ch.target.alive || deb == 0 || !(dur > 0)) return null;
                        ((Battle)ch.battle).AddBuff(ch.target, M(
                            "key", "frncat:s1", "duration", dur, "mods", Mods("atkPct", deb),
                            "refresh", "replace", "source", ch.unit, "tags", KitShared.Tags("skill")));
                        return null;
                    })),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "defPct", N(G(sbb, "def"))),
                };
                return new SkillSpec { kind = "instant" };
            });
            var outp = M("skills", ks.skills, "skill", ks.skill);
            // 连击：下一次攻击两段。技能不设置 hits，因此也覆盖技能攻击。
            if (prob > 0)
                outp["trait"] = M("hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((b, u, info) => b.Rng() < prob ? 2 : 1));
            outp["talents"] = KitShared.L(Talent((battle, unit) =>
            {
                // AFT-X「未阻挡敌人时攻击速度+N」：traitMods 不接「未阻挡」，由 kit 持有。
                double aspd = N(G(tb, "attack_speed"));
                if (aspd > 0)
                    KitShared.ToggleBuff(battle, unit, "frncat:open",
                        () => KitShared.Up(unit) && unit.blocking.Count == 0, ("aspd", aspd));
            }));
            return outp;
        }

        // =============================================================================================================
        // ver-ethan.js — 伊桑 (char_355_ethan)
        static Dictionary<string, object> VEthan(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_ethan_1", S2 = "skchr_ethan_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec { kind = "passive" };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    VersionKitShared.InstallRangeSlow(battle, unit, KitShared.Get(KitShared.ModuleBb(chess), "move_speed"));
                    if (ks.sid == S1)
                    {
                        double dmgN = N(G(KitShared.SkillBbOf(chess, S1), "attack@poison_damage"));
                        double dur = N(G(KitShared.SkillBbOf(chess, S1), "attack@duration"));
                        if (dmgN > 0 && dur > 0)
                            KitShared.OnHitBy(battle, unit, c =>
                            {
                                if (!c.dmg.isAttack || !KitShared.IsMainHit(c.dmg) || c.target == null || !c.target.alive) return;
                                battle.AddBuff(c.target, M(
                                    "key", "ethan:poison:" + unit.id, "duration", dur, "interval", 1.0,
                                    "refresh", "replace", "source", unit,
                                    "onTick", (BuffHook)((bf, bo, tgt) =>
                                    {
                                        ((Battle)bo).DealDamage(unit, tgt, Damage.MakeDamageInfo(M(
                                            "amount", dmgN, "type", "arts", "isSkill", true,
                                            "tags", KitShared.Tags("poison"))));
                                    })));
                            });
                    }
                    double prob = N(G(t0, "prob")), bindDur = N(G(t0, "frozen_duration"));
                    if (prob > 0 && bindDur > 0)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (!c.dmg.isAttack || !KitShared.IsMainHit(c.dmg) || c.target == null || !c.target.alive) return;
                            double p = prob;
                            if (unit.skill != null && unit.skill.active && unit.skill.id == S2)
                                p *= N(G(KitShared.SkillBbOf(chess, S2), "talent_scale"), 1);
                            if (battle.rng.Chance(p))
                                battle.ApplyStatus(c.target, "bind", new StatusOpts { duration = bindDur, source = unit });
                        });
                })));
        }

        // =============================================================================================================
        // ver-fang2.js — 历阵锐枪芬 (char_1036_fang2)
        static Dictionary<string, object> VFang2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_fang2_1", S2 = "skchr_fang2_2";
            var mod = KitShared.ModuleBb(chess);
            double ratio = N(G(mod, "withdraw_cost_recover_ratio")) > 0
                ? N(G(mod, "withdraw_cost_recover_ratio"))
                : (System.Text.RegularExpressions.Regex.IsMatch(
                    (G(G(chess, "trait"), "desc") as string) ?? "", "撤退时返还") ? 1 : 0);
            var s1bb = KitShared.SkillBbOf(chess, S1);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = VersionKitShared.ChargeKind(rec),
                    attack = M("atkScale", N(G(sbb, "atk_scale"), 1), "hits", 2.0),
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec), activateOnDeploy = true,
                    mods = Mods("atkPct", N(G(sbb, "atk")), "defPct", N(G(sbb, "def")), "blockCnt", N(G(sbb, "block_cnt"))),
                    attack = M("hitAllBlocked", true),
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double extra = N(G(s1bb, "cost"));
                    if (extra > 0)
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(KitShared.Get(c, "killer"), unit)) return;
                            var sk = unit.skill;
                            if (sk != null && sk.active && sk.id == S1) battle.AddDp(unit.ownerId, extra);
                        }, 0, unit);
                    if (ratio > 0)
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(KitShared.Get(c, "unit"), unit) || (KitShared.Get(c, "reason") as string) != "retreat") return;
                            battle.AddDp(unit.ownerId, unit.@base["cost"] * ratio);
                        }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-quercu.js — 夏栎 (char_492_quercu)
        static Dictionary<string, object> VQuercu(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_quercu_1", S2 = "skchr_quercu_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double scale = N(G(KitShared.TraitBb(chess), "heal_scale"), 0.75);
            Dictionary<string, object> HealAttack() => M(
                "dmgType", "heal", "heal", M("mode", "single"), "healScale", scale, "projectile", "none");
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = "toggle",
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    attack = HealAttack(),
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                    attack = HealAttack(),
                    onHit = ctx => { if (ctx.target != null) KitShared.GiveSp(ctx.target, N(G(sbb, "sp")), "quercu"); return null; },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double gate = N(G(t0, "hp_ratio"), 0.7);
                    double cut = N(G(t0, "damage_resistance"));
                    if (!(cut > 0)) return;
                    battle.Every(0.5, (b, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        foreach (var a in KitShared.AlliesInGridOf(b, unit))
                            if (a.hpRatio > gate) KitShared.HoldProtect(b, a, cut, 0.75, unit);
                    }, unit, null, true);
                })));
        }

        // =============================================================================================================
        // ver-cuttle.js — 安哲拉 (char_218_cuttle)
        static Dictionary<string, object> VCuttle(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_atk_up[3]", S2 = "skchr_cuttle_2";
            var tb = KitShared.TraitBb(chess);
            double aspd = N(G(KitShared.TalentBb(chess, 0), "attack_speed"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        double slow = Math.Abs(N(G(sbb, "attack@move_speed")));
                        double dur = N(G(sbb, "attack@duration"));
                        if (ch.target != null && ch.target.alive && slow > 0 && dur > 0)
                            ((Battle)ch.battle).ApplyStatus(ch.target, "slow",
                                new StatusOpts { value = slow, duration = dur, source = ch.unit });
                        return null;
                    })),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (aspd != 0)
                        KitShared.InstallAura(battle, unit, "cuttle:abyss", KitShared5.IsAbyssal,
                            a => Mods("aspd", aspd), aspd);
                    double ds = N(G(tb, "damage_scale"));
                    if (ds > 0 && G(tb, "max_dist") != null)
                    {
                        double lo = N(G(tb, "min_dist")), hi = N(G(tb, "max_dist"), 4);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var e = c.target;
                            if (!ReferenceEquals(c.source, unit) || e == null || e.side != "enemy"
                                || (c.dmg != null && c.dmg.type == "element") || !KitShared.Up(unit)) return;
                            double dx = e.x - unit.x, dy = e.y - unit.y;
                            double d = Math.Sqrt(dx * dx + dy * dy);
                            c.dmg.mul *= 1 + ds * (hi > lo ? Math.Max(0, Math.Min(1, (d - lo) / (hi - lo))) : 1);
                        }, 0, unit);
                    }
                    if (ks.sid == S2)
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            c.targets = (c.targets ?? new List<Unit>())
                                .Where(t => t != null && t.hpRatio >= 0.5).ToList();
                        }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-halo.js — 星源 (char_135_halo)
        static Dictionary<string, object> VHalo(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_halo_1", S2 = "skchr_halo_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M(
                        "atkScale", N(G(sbb, "atk_scale"), 1),
                        "chain", VersionKitShared.ChainShape(chess, G(sbb, "chain.max_target"), G(sbb, "sluggish"))),
                    targeting = new TargetingSpec { maxTargets = N(G(sbb, "max_target"), 2) },
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = KitShared.Get(rec, "duration"),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        targeting = new TargetingSpec
                        {
                            maxTargets = N(G(sbb, "attack@max_target"), 2),
                            rangeGrid = g,
                        },
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double iv = N(G(t0, "interval"), 15), step = N(G(t0, "attack_speed")),
                        max = N(G(t0, "max_stack_cnt"), 5);
                    if (!(iv > 0) || !(step > 0)) return;
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        unit.mem["haloT"] = 0.0;
                        unit.mem["haloN"] = 0.0;
                        battle.RemoveBuff(unit, "halo:stack");
                    }, 0, unit);
                    battle.On("tick", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!KitShared.Up(unit)) return;
                        double t = MemN(unit, "haloT") + N(KitShared.Get(c, "dt"));
                        unit.mem["haloT"] = t;
                        double n = MemN(unit, "haloN");
                        int guard = 0;
                        while (t + 1e-9 >= iv && n < max && guard++ < 4)
                        {
                            t -= iv;
                            n += 1;
                            unit.mem["haloT"] = t;
                            unit.mem["haloN"] = n;
                            battle.AddBuff(unit, M("key", "halo:stack", "mods", Mods("aspd", step * n),
                                "refresh", "replace", "tags", KitShared.Tags("talent")));
                        }
                    }, 0, unit);
                })));
        }
    }
}
