// Stronghold.Sim / Kits/VersionKits3.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 3 批：
// ver-chnut（褐果）、ver-bluep（蓝毒）、ver-aurora（极光）、ver-bison（拜松）、ver-astesi（星极）、ver-sidero（铸铁）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static readonly Dictionary<string, object> EMPTY_MODS = new Dictionary<string, object>(StringComparer.Ordinal);

        // =============================================================================================================
        // ver-chnut.js — 褐果 (char_4041_chnut)
        static Unit ChnutPatient(Battle battle, Unit unit)
        {
            var list = KitShared.AlliesInGridOf(battle, unit);
            var others = list.Where(a => !ReferenceEquals(a, unit)).ToList();
            if (others.Count > 0) list = others;
            Unit best = null;
            foreach (var a in list) if (best == null || a.hpRatio < best.hpRatio) best = a;
            return best;
        }

        static Dictionary<string, object> VChnut(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_chnut_1", S2 = "skchr_chnut_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            double gscale = N(G(t0, "ep_heal_scale"), 1);
            double ratio = N(G(tb, "ep_heal_ratio"), 0.5);
            var s2bb = KitShared.SkillBbOf(chess, S2);
            double cont = N(G(s2bb, "attack@heal_continuously_scale"), 1);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = VersionKitShared.ChargeKind(rec),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var patient = ChnutPatient(battle, unit);
                        if (patient == null) return null;
                        double ground = patient.isFlying ? 1 : gscale;
                        unit.mem["chnutDirect"] = true;
                        try
                        {
                            battle.Heal(unit, patient, unit.s.atk);
                            VersionKitShared.HealElement(patient, unit.s.atk * N(G(sbb, "trait_scale"), 1) * ground);
                        }
                        finally { unit.mem["chnutDirect"] = false; }
                        return null;
                    },
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = "duration",
                    duration = KitShared.NumOrNull(G(rec, "duration")) is double d && d > 0 ? d : (object)null,
                    mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                    targeting = new TargetingSpec { rangeGrid = VersionKitShared.GridOf(rec) },
                    onStart = ctx => { ctx.unit.mem["chnutPrev"] = null; return null; },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("heal", (ctx, _) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || (c.opts != null && c.opts.regen)
                            || Json.Truthy(unit.mem.TryGetValue("chnutDirect", out var dv) ? dv : null) || c.target == null) return;
                        var sk = unit.skill;
                        bool s2on = sk != null && sk.active && sk.id == S2;
                        bool repeat = s2on && c.target.id == (int)MemN(unit, "chnutPrev", -1);
                        if (repeat && cont != 1) c.amount *= cont;
                        double applied = unit.s.atk * ratio;
                        double ground = c.target.isFlying ? 1 : gscale;
                        double extra = applied * ground * (repeat ? cont : 1) - applied;
                        if (extra > 0) VersionKitShared.HealElement(c.target, extra);
                        if (s2on) unit.mem["chnutPrev"] = (double)c.target.id;
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-bluep.js — 蓝毒 (char_129_bluep)
        static Dictionary<string, object> VBluep(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_bluep_1", S2 = "skchr_bluep_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double poisonDur = N(G(t0, "duration"));
            double poisonDmg = N(G(t0, "poison_damage"));
            double ground = N(G(KitShared.ModuleBb(chess), "attack_speed"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                double extra = VersionKitShared.ExtraTargets(VersionKitShared.DescOf(rec));
                double maxTargets = extra > 0 ? 1 + extra : 0;
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    attack = M("atkScale", N(G(sbb, "atk_scale"), 1)),
                    targeting = maxTargets > 0 ? new TargetingSpec { maxTargets = maxTargets } : null,
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    targeting = maxTargets > 0 ? new TargetingSpec { maxTargets = maxTargets } : null,
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (poisonDur > 0 && poisonDmg > 0)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (!KitShared.IsMainHit(c.dmg) || c.target == null || !c.target.alive) return;
                            battle.AddBuff(c.target, M(
                                "key", "bluep:poison:" + unit.id, "duration", poisonDur, "refresh", "extend",
                                "interval", 1.0, "source", unit, "tags", KitShared.Tags("talent", "dot"),
                                "data", M("dmg", poisonDmg),
                                "onTick", (BuffHook)((bf, bo, tgt) =>
                                {
                                    if (!tgt.alive) return;
                                    ((Battle)bo).DealDamage(unit, tgt, Damage.MakeDamageInfo(M(
                                        "amount", poisonDmg, "type", "arts", "calculation", "precomputed",
                                        "tags", KitShared.Tags("talent", "dot", "bluep:poison"))));
                                })));
                        });
                    if (!(ground > 0)) return;
                    const string key = "bluep:ground";
                    bool on = false;
                    battle.Every(0.1, (b, __) =>
                    {
                        int n = KitShared.Up(unit) && unit.rangeKeys != null
                            ? b.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true })
                                .Count(e => !e.isFlying)
                            : 0;
                        bool want = n >= 1;
                        if (want == on && (!want || unit.FindBuff(key) != null)) return;
                        on = want;
                        if (want) b.AddBuff(unit, M("key", key, "mods", Mods("aspd", ground),
                            "tags", KitShared.Tags("talent")));
                        else b.RemoveBuff(unit, key);
                    }, unit);
                })));
        }

        // =============================================================================================================
        // ver-aurora.js — 极光 (char_422_aurora)
        static Dictionary<string, object> VAurora(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_aurora_1", S2 = "skchr_aurora_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("defPct", N(G(sbb, "def")), "blockCnt", N(G(sbb, "block_cnt"))),
                    onStart = ctx =>
                    {
                        double r = VersionKitShared.ResistValue(G(sbb, "one_minus_status_resistance"));
                        if (r > 0)
                            ((Battle)ctx.battle).ApplyStatus(ctx.unit, "resist", new StatusOpts
                            {
                                value = r, duration = ctx.skill.timeLeft, source = ctx.unit,
                            });
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        double st = N(G(sbb, "stun"));
                        if (st > 0)
                            ((Battle)ctx.battle).ApplyStatus(ctx.unit, "stun",
                                new StatusOpts { duration = st, source = ctx.unit });
                        return null;
                    },
                };
                if (id == S2)
                {
                    double ammo = VersionKitShared.AmmoInText(VersionKitShared.DescOf(rec));
                    if (ammo <= 0) ammo = 9;
                    return new SkillSpec
                    {
                        kind = "ammo", ammo = ammo,
                        mods = Mods("atkPct", N(G(sbb, "atk")),
                            "batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec))),
                        attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            if (ch.target == null || !ch.target.alive) return null;
                            if (ch.target.hasFlag("freeze")) return null;
                            double cold = N(G(sbb, "attack@cold"));
                            if (cold > 0)
                                ((Battle)ch.battle).ApplyStatus(ch.target, "cold",
                                    new StatusOpts { duration = cold, source = ch.unit });
                            return null;
                        })),
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    bool NotBlocking() => unit.blocking.Count == 0;
                    if (G(tb, "sp_recover_ratio") == null)
                        KitShared.ToggleBuff(battle, unit, "aurora:duel", NotBlocking,
                            () => EMPTY_MODS, M("flags", M("noSp", true)));
                    else
                        KitShared.ToggleBuff(battle, unit, "aurora:duel", NotBlocking,
                            Mods("spRecoveryMul", Math.Max(0, 1 + N(G(tb, "sp_recover_ratio")))));
                    double ratio = N(G(t0, "hp_recovery_per_sec_by_max_hp_ratio"));
                    double spRatio = N(G(t0, "sp_ratio"), 0.5);
                    if (ratio > 0)
                        KitShared.ToggleBuff(battle, unit, "aurora:rest", () =>
                        {
                            var sk = unit.skill;
                            return sk != null && !sk.active && sk.sp <= sk.spCost * spRatio + 1e-9;
                        }, Mods("hpRegenRatio", ratio), M("flags", M("disarm", true)));
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack) return;
                        var sk = unit.skill;
                        if (sk == null || !sk.active || sk.id != S2) return;
                        var t = c.target;
                        if (t == null || !t.hasFlag("freeze")) return;
                        var sb = KitShared.SkillBbOf(chess, S2);
                        double atk = N(G(sb, "atk")), scale = N(G(sb, "atk_scale"), 1), denom = 1 + atk;
                        if (denom > 1e-6) c.dmg.mul *= scale / denom;
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-bison.js — 拜松 (char_325_bison)
        static bool BisonOnGrid(Unit unit, object grid, Unit ally)
        {
            if (grid == null || ReferenceEquals(ally, unit)) return false;
            var keys = Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0);
            return keys.Contains(ally.tileR * Constants.COLS + ally.tileC);
        }

        static Dictionary<string, object> VBison(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_def_up[3]", S2 = "skchr_bison_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            object behindGrid = KitShared.TalentGrid(chess, 0);
            var s2rec = KitShared.SkillRec(chess, S2);
            var s2grid = VersionKitShared.GridOf(s2rec);
            var s2bb = KitShared.Obj(s2rec, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double flat = N(G(t0, "def"));
            double allyPct = N(G(s2bb, "bison_s_2[ally].def"));
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("defPct", N(G(sbb, "def"))),
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        attack = M("noAttack", true),
                        mods = Mods(
                            "defPct", N(G(sbb, "bison_s_2[self].def")),
                            "taunt", N(G(sbb, "bison_s_2[self].taunt_level"))),
                        targeting = g != null ? new TargetingSpec { rangeGrid = g } : null,
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (flat != 0)
                        KitShared.ToggleBuff(battle, unit, "bison:self", () => true, ("defFlat", flat));
                    if (behindGrid != null && flat != 0)
                        KitShared.InstallAura(battle, unit, "bison:behind",
                            a => BisonOnGrid(unit, behindGrid, a) && a.kind == "op"
                                 && a.def != null
                                 && ((a.def.TryGetValue("profession", out var pf) ? pf as string : null) == "PIONEER"
                                     || (a.def.TryGetValue("profession", out var pf2) ? pf2 as string : null) == "WARRIOR"),
                            a => Mods("defFlat", flat), Math.Abs(flat) + 1);
                    double modulePct = N(G(tb, "def"));
                    if (G(tb, "def") != null && modulePct != 0)
                        KitShared.ToggleBuff(battle, unit, "bison:module",
                            () => unit.blocking.Count > 0, ("defPct", modulePct));
                    if (s2grid != null && allyPct != 0)
                        KitShared.InstallAura(battle, unit, "bison:s2",
                            a => !ReferenceEquals(a, unit) && a.kind != "device"
                                 && unit.skill != null && unit.skill.active && unit.skill.id == S2
                                 && BisonOnGrid(unit, s2grid, a),
                            a => Mods("defPct", allyPct), Math.Abs(allyPct) + 1);
                })));
        }

        // =============================================================================================================
        // ver-astesi.js — 星极 (char_274_astesi)
        static Dictionary<string, object> VAstesi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_astesi_1", S2 = "skchr_astesi_2";
            const double FRAGILE_IV = 0.2, FRAGILE_DUR = 0.3;
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "defPct", N(G(sbb, "def"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "defPct", N(G(sbb, "def")), "blockCnt", N(G(sbb, "block_cnt"))),
                    attack = M("hitAllBlocked", true),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double max = Math.Max(0, Math.Floor(N(G(t0, "max_stack_cnt"))));
                    double iv = N(G(t0, "interval"));
                    double aspd = N(G(t0, "attack_speed"));
                    if (max > 0 && iv > 0 && aspd != 0)
                    {
                        unit.mem["astesiAcc"] = 0.0;
                        unit.mem["astesiN"] = 0.0;
                        void Apply(double n)
                        {
                            battle.AddBuff(unit, M("key", "astesi:sky", "mods", Mods("aspd", aspd * n),
                                "persist", true, "allowDead", true, "refresh", "replace",
                                "tags", KitShared.Tags("talent")));
                        }
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                            unit.mem["astesiAcc"] = 0.0;
                            unit.mem["astesiN"] = 0.0;
                            battle.RemoveBuff(unit, "astesi:sky");
                        }, 0, unit);
                        battle.On("tick", (_, __) =>
                        {
                            if (!KitShared.Up(unit) || MemN(unit, "astesiN") >= max) return;
                            double acc = MemN(unit, "astesiAcc") + battle.dt;
                            double n = MemN(unit, "astesiN");
                            int gained = 0, guard = 0;
                            while (acc + 1e-9 >= iv && n < max && guard++ < 8)
                            {
                                acc -= iv;
                                n++;
                                gained++;
                            }
                            unit.mem["astesiAcc"] = acc;
                            unit.mem["astesiN"] = n;
                            if (gained > 0) Apply(n);
                        }, 0, unit);
                    }
                    double scale = N(G(tb, "damage_scale"));
                    if (scale > 1)
                    {
                        double value = scale - 1;
                        battle.Every(FRAGILE_IV, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            foreach (var e in unit.blocking)
                                if (e != null && e.alive)
                                    b.ApplyStatus(e, "artsFragile",
                                        new StatusOpts { duration = FRAGILE_DUR, value = value, source = unit });
                        }, unit);
                    }
                })));
        }

        // =============================================================================================================
        // ver-sidero.js — 铸铁 (char_333_sidero)
        static Dictionary<string, object> VSidero(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_heal_self[3]", S2 = "skchr_sidero_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            double times = N(G(t0, "times"));
            double aspd = N(G(t0, "attack_speed"));
            double resist = VersionKitShared.ResistValue(G(t0, "one_minus_status_resistance"));
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        battle.Heal(ctx.unit, ctx.unit, ctx.unit.s.maxHp * N(G(sbb, "heal_scale")));
                        return null;
                    },
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("atkPct", N(G(sbb, "atk")),
                            "hpRegenRatio", N(G(sbb, "hp_recovery_per_sec_by_max_hp_ratio"))),
                        targeting = g != null ? new TargetingSpec { rangeGrid = g } : null,
                    };
                }
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    void Reset()
                    {
                        unit.mem["sideroKills"] = 0.0;
                        unit.mem["sideroDone"] = false;
                        battle.RemoveBuff(unit, "sidero:kills");
                    }
                    Reset();
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Reset();
                    }, 0, unit);
                    if (times > 0)
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var victim = KitShared.Get(c, "victim") as Unit;
                            if (!ReferenceEquals(KitShared.Get(c, "killer"), unit) || victim == null
                                || victim.side != "enemy" || !KitShared.Up(unit) || Json.Truthy(unit.mem["sideroDone"])) return;
                            double n = MemN(unit, "sideroKills") + 1;
                            unit.mem["sideroKills"] = n;
                            if (n < times) return;
                            unit.mem["sideroDone"] = true;
                            if (aspd != 0)
                                battle.AddBuff(unit, M("key", "sidero:kills", "mods", Mods("aspd", aspd),
                                    "tags", KitShared.Tags("talent")));
                            if (resist > 0)
                                battle.ApplyStatus(unit, "resist", new StatusOpts { value = resist, source = unit });
                        }, 0, unit);
                    if (G(tb, "damage_scale") != null)
                    {
                        double fragile = N(G(tb, "damage_scale"), 1) - 1;
                        if (fragile > 0)
                            battle.Every(0.25, (b, __) =>
                            {
                                if (!KitShared.Up(unit) || unit.blocking == null || unit.blocking.Count == 0) return;
                                foreach (var e in unit.blocking)
                                    if (ReferenceEquals(e.blockedBy, unit) && e.alive)
                                        b.ApplyStatus(e, "artsFragile",
                                            new StatusOpts { value = fragile, duration = 0.4, source = unit });
                            }, unit);
                    }
                })));
        }
    }
}
