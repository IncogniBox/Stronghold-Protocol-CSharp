// Stronghold.Sim / Kits/VersionKits2.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 2 批：
// ver-aosta（奥斯塔）、ver-swllow（灰喉）、ver-leto（烈夏）、ver-highmo（海沫）、ver-meteo（陨星）、ver-kaitou（折光）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static readonly Regex RX_SWLLOW_S1 = new Regex("连续射击(\\d+)次", RegexOptions.Compiled);
        static readonly Regex RX_SWLLOW_S2 = new Regex("(\\d+)连射", RegexOptions.Compiled);
        static readonly Regex RX_HIGHMO_S1 = new Regex("连续攻击(两|\\d+)次", RegexOptions.Compiled);

        // =============================================================================================================
        // ver-aosta.js — 奥斯塔 (char_346_aosta)
        static Dictionary<string, object> VAosta(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_quickattack[3]", S2 = "skchr_aosta_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "aspd", N(G(sbb, "attack_speed"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")),
                        "batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        double dur = N(G(sbb, "attack@frozen_duration"));
                        if (ch.target != null && ch.target.alive && dur > 0)
                            ((Battle)ch.battle).ApplyStatus(ch.target, "bind",
                                new StatusOpts { duration = dur, source = ch.unit });
                        return null;
                    })),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double scale = N(G(t0, "atk_scale"));
                    double dur = N(G(t0, "duration"));
                    if (!(scale > 0) || !(dur > 0)) return;
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (!KitShared.IsMainHit(c.dmg) || c.target == null || !c.target.alive || c.target.blockedBy != null) return;
                        if (c.dmg.tags != null && c.dmg.tags.Contains("aosta:bleed")) return;
                        battle.AddBuff(c.target, M(
                            "key", "aosta:bleed:" + unit.id, "duration", dur, "interval", 1.0,
                            "refresh", "replace", "source", unit,
                            "tags", KitShared.Tags("aosta:bleed", "dot"),
                            "onTick", (BuffHook)((bf, bo, tgt) =>
                            {
                                if (!KitShared.Up(unit) || tgt.blockedBy != null) return;
                                double mul = unit.skill != null && unit.skill.active && unit.skill.id == S2
                                    ? N(G(KitShared.SkillBbOf(chess, S2), "talent_scale"), 1) : 1;
                                ((Battle)bo).DealDamage(unit, tgt, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * scale * mul, "type", "arts", "isSkill", true,
                                    "tags", KitShared.Tags("aosta:bleed", "dot"))));
                            })));
                    });
                })));
        }

        // =============================================================================================================
        // ver-swllow.js — 灰喉 (char_367_swllow)
        static Dictionary<string, object> VSwllow(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_swllow_1", S2 = "skchr_swllow_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double prob = N(G(t0, "prob"));
            double crit = N(G(t0, "atk_scale"), 1);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M(
                        "atkScale", N(G(sbb, "atk_scale"), 1),
                        "hits", VersionKitShared.TextCount(VersionKitShared.DescOf(rec), RX_SWLLOW_S1, 2)),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    attack = M("hits", VersionKitShared.TextCount(VersionKitShared.DescOf(rec), RX_SWLLOW_S2, 3)),
                };
                return new SkillSpec { kind = "instant" };
            });
            var outp = M("skills", ks.skills, "skill", ks.skill);
            if (prob > 0)
                outp["trait"] = M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, target) =>
                {
                    double fly = target != null && target.isFlying ? (u.profile != null ? (u.profile.flyScale ?? 1) : 1) : 1;
                    return fly * (b.Rng() < prob ? crit : 1);
                }));
            outp["talents"] = KitShared.L(Talent((battle, unit) =>
            {
                KitShared.StatBuff(battle, unit, "swllow:wind", ("aspd", N(G(t0, "attack_speed"))));
                double ground = N(G(KitShared.ModuleBb(chess), "attack_speed"));
                if (!(ground > 0)) return;
                bool on = false;
                battle.Every(0.1, (b, __) =>
                {
                    int n = KitShared.Up(unit) && unit.rangeKeys != null
                        ? b.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true })
                            .Count(e => !e.isFlying)
                        : 0;
                    bool want = n >= 1;
                    if (want == on && (!want || unit.FindBuff("swllow:ground") != null)) return;
                    on = want;
                    if (want)
                        b.AddBuff(unit, M("key", "swllow:ground", "mods", Mods("aspd", ground),
                            "tags", KitShared.Tags("talent")));
                    else b.RemoveBuff(unit, "swllow:ground");
                }, unit);
            }));
            return outp;
        }

        // =============================================================================================================
        // ver-leto.js — 烈夏 (char_194_leto)
        static readonly HashSet<string> LETO_STUDENTS = new HashSet<string>(StringComparer.Ordinal)
        {
            "char_196_sunbr", "char_115_headbr", "char_194_leto", "char_405_absin", "char_195_glassb",
            "char_197_poca", "char_1051_headb2",
        };

        static bool LetoStudent(Unit a)
            => a != null && a.kind == "op" && a.def != null
               && LETO_STUDENTS.Contains(KitShared.Get(a.def, "charId") as string ?? "");

        static Dictionary<string, object> VLeto(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_quickattack[3]", S2 = "skchr_leto_2";
            double aspd = N(G(KitShared.TalentBb(chess, 0), "attack_speed"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "aspd", N(G(sbb, "attack_speed"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(N(G(sbb, "attack@max_target"), 1))),
                    },
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["letoProf"] = unit.profile;
                        if (unit.profile != null)
                        {
                            unit.mem["letoRangedScale"] = unit.profile.rangedScale;
                            unit.profile.rangedScale = 1;
                        }
                        foreach (var a in battle.allyUnits)
                        {
                            if (ReferenceEquals(a, unit) || !LetoStudent(a) || !KitShared.Up(a)) continue;
                            var sk = a.skill;
                            if (sk == null || sk.noSkill || !sk.ready || a.hasFlag("silence")) continue;
                            if (sk.active && sk.isTimed) continue;
                            sk.Activate("leto");
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var unit = ctx.unit;
                        if (unit.mem.TryGetValue("letoProf", out var pv) && pv is UnitProfile prof)
                            unit.profile = prof;
                        else if (unit.profile != null && unit.mem.TryGetValue("letoRangedScale", out var rv))
                            unit.profile.rangedScale = KitShared.NumOrNull(rv);
                        unit.mem["letoProf"] = null;
                        unit.mem["letoRangedScale"] = null;
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (!(aspd > 0)) return;
                    string key = "leto:rush:" + unit.id;
                    battle.Every(0.25, (b, __) =>
                    {
                        bool on = KitShared.Up(unit) && unit.skill != null && unit.skill.active && unit.skill.isTimed;
                        foreach (var a in b.allyUnits)
                        {
                            if (!LetoStudent(a) || !KitShared.Up(a)) continue;
                            if (on)
                                b.AddBuff(a, M("key", key, "mods", Mods("aspd", aspd), "duration", 0.45,
                                    "refresh", "replace", "source", unit, "tags", KitShared.Tags("talent")));
                            else if (a.FindBuff(key) != null) b.RemoveBuff(a, key);
                        }
                    }, unit);
                })));
        }

        // =============================================================================================================
        // ver-highmo.js — 海沫 (char_4066_highmo)
        static Dictionary<string, object> VHighmo(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S2 = "skchr_highmo_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == "skchr_highmo_1") return new SkillSpec
                {
                    kind = "instant",
                    attack = M(
                        "atkScale", N(G(sbb, "atk_scale"), 1),
                        "hits", VersionKitShared.TextCount(VersionKitShared.DescOf(rec), RX_HIGHMO_S1, 2)),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "dodgePhys", N(G(sbb, "prob"))),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double healN = N(G(t0, "value"));
                    if (healN > 0)
                    {
                        double windowEnd = double.NegativeInfinity;
                        int accepted = 0, limit = 0;
                        battle.On("damageOutput", (ctx, _) =>
                        {
                            var c = (HpDamageCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || !KitShared.Up(unit)) return;
                            if (c.target == null || c.target.side != "enemy" || !(c.amount > 0)) return;
                            if (c.dmg == null || !c.dmg.isAttack || Damage.IsHpLoss(c.dmg) || c.dmg.type == "element") return;
                            if (battle.time + 1e-9 >= windowEnd)
                            {
                                limit = Math.Max(0, (int)Math.Floor(unit.s.blockCnt));
                                if (limit == 0) return;
                                windowEnd = battle.time + 0.05;
                                accepted = 0;
                            }
                            if (accepted >= limit) return;
                            accepted++;
                            VersionKitShared.HealElement(unit, healN);
                        }, 0, unit);
                    }
                    double ratio = N(G(KitShared.SkillBbOf(chess, S2), "hp_ratio"));
                    if (!(ratio > 0)) return;
                    battle.On("kill", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var v = KitShared.Get(c, "victim") as Unit;
                        if (!KitShared.Up(unit) || v == null || v.side != "enemy") return;
                        if (unit.skill == null || !unit.skill.active || unit.skill.id != S2) return;
                        if (!battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }).Contains(v)) return;
                        battle.Heal(unit, unit, unit.s.maxHp * ratio, new HealOpts { self = true });
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-meteo.js — 陨星 (char_219_meteo)
        static Dictionary<string, object> VMeteo(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_meteo_1", S2 = "skchr_meteo_2";
            const double S1_SPLASH = 2;
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            double prob = N(G(t0, "prob"));
            double bonus = N(G(t0, "atk"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = VersionKitShared.ChargeKind(rec),
                    attack = M("atkScale", N(G(sbb, "atk_scale"), 1), "splashRadius", S1_SPLASH),
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = VersionKitShared.ChargeKind(rec),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var primaries = KitShared.EnemiesInGrid(battle, unit, null, 1);
                        var primary = primaries.Count > 0 ? primaries[0] : null;
                        if (primary == null) return null;
                        double radius = unit.profile != null && unit.profile.splashRadius != 0 ? unit.profile.splashRadius : 1.1;
                        var victims = battle.FoesInRadius(primary.x, primary.y, radius, true);
                        bool proc = prob > 0 && battle.rng.Next() < prob;
                        double amount = unit.s.atk * N(G(sbb, "atk_scale"), 1) * (proc ? 1 + bonus : 1);
                        foreach (var e in victims)
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", amount, "type", "phys", "isSkill", true,
                                "tags", KitShared.Tags("skill"))));
                        double defCut = N(G(sbb, "def"));
                        double dur = N(G(sbb, "duration"));
                        if (defCut != 0 && dur > 0)
                            foreach (var e in victims)
                                if (e.alive)
                                    battle.AddBuff(e, M("key", "meteo:def", "duration", dur,
                                        "mods", Mods("defFlat", defCut), "source", unit));
                        return null;
                    },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (G(tb, "def_penetrate_fixed") != null)
                        KitShared.StatBuff(battle, unit, "meteo:pierce",
                            ("defIgnoreFlat", N(G(tb, "def_penetrate_fixed"))));
                    if (!(prob > 0) || !(bonus > 0)) return;
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (c.dmg == null || !c.dmg.isAttack) return;
                        double id = c.dmg.attackId;
                        if (MemN(unit, "meteoLastId", -1) != id)
                        {
                            unit.mem["meteoLastId"] = id;
                            unit.mem["meteoProc"] = battle.rng.Next() < prob;
                        }
                        if (Json.Truthy(unit.mem.TryGetValue("meteoProc", out var pv) ? pv : null))
                            c.dmg.amount *= 1 + bonus;
                    });
                })));
        }

        // =============================================================================================================
        // ver-kaitou.js — 折光 (char_499_kaitou)
        static readonly string[] KAITOU_BURSTS =
        { "burnBurst", "neuralBurst", "necrosisBurst", "apoptosisBurst", "erosionBurst" };

        static Dictionary<string, object> VKaitou(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_kaitou_1", S2 = "skchr_kaitou_2";
            double warn = N(G(KitShared.TalentBb(chess, 0), "atk"));
            double scale = N(G(KitShared.TraitBb(chess), "damage_scale"));
            bool InApoptosis(Unit e) => e != null && e.FindBuff("apoptosisBurst") != null;
            bool AnyBurst(Unit e) => e != null && KAITOU_BURSTS.Any(k => e.FindBuff(k) != null);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                };
                if (id == S2)
                {
                    double extra = VersionKitShared.ExtraTargets(VersionKitShared.DescOf(rec));
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                        targeting = extra > 0 ? new TargetingSpec { maxTargets = 1 + extra } : null,
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (warn > 0)
                        KitShared.ToggleBuff(battle, unit, "kaitou:warn", () =>
                        {
                            if (!KitShared.Up(unit) || unit.rangeKeys == null) return false;
                            return battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true })
                                .Any(InApoptosis);
                        }, ("atkPct", warn));
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.target == null || c.target.side != "enemy") return;
                        var dmg = c.dmg;
                        if (dmg == null || !dmg.isAttack || (dmg.type != "arts" && dmg.type != "phys")) return;
                        if (scale > 1 && AnyBurst(c.target)) dmg.mul *= scale;
                        if (unit.skill == null || !unit.skill.active) return;
                        double extra = N(G(unit.skill.bb, "attack@extra_ep_damage_scale"));
                        if (!(extra > 0) || !InApoptosis(c.target) || !c.target.alive) return;
                        battle.DealDamage(unit, c.target, Damage.MakeDamageInfo(M(
                            "amount", unit.s.atk * extra, "type", "elemental", "element", "apoptosis",
                            "isSkill", true, "tags", KitShared.Tags("skill", "kaitou:burst"))));
                    }, 0, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active || c.target == null) return;
                        var dmg = c.dmg;
                        if (dmg == null || !dmg.isAttack || (dmg.type != "arts" && dmg.type != "phys")) return;
                        double ratio = N(G(unit.skill.bb, "attack@ep_damage_ratio"));
                        if (!(ratio > 0) || !(c.amount > 0) || !c.target.alive) return;
                        battle.DealDamage(unit, c.target, Damage.MakeDamageInfo(M(
                            "amount", c.amount * ratio, "type", "element", "element", "apoptosis",
                            "isSkill", true, "tags", KitShared.Tags("skill", "kaitou:apop"))));
                    }, 0, unit);
                })));
        }
    }
}
