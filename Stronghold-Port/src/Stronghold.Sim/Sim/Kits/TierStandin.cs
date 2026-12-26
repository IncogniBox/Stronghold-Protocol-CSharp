// Stronghold.Sim / Kits/TierStandin.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/standin-*.js（补位 stand-in kit，注册键 = stand-in 的 charId）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static double SN(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> SSkillBb(Dictionary<string, object> chess, string id) => KitShared.SkillBbOf(chess, id);

        // =============================================================================================================
        // Sharp (char_609_acguad，卫戍协议 6★ 近卫·无畏者)
        static Dictionary<string, object> SharpAcguad(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acguad_1", S2 = "skchr_acguad_2", S3 = "skchr_acguad_3";
            const string STACK_KEY = "acguad:s3stack";
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            double blockedScale = SN(G5(KitShared.TraitBb(chess), "atk_scale"));
            var b1 = SSkillBb(chess, S1);
            var b2 = SSkillBb(chess, S2);
            var b3 = SSkillBb(chess, S3);
            double doubleProb = SN(G5(b1, "attack@prob1"), 0.2);
            double layer = SN(G5(b3, "atk_each_stack"));
            double maxLayers = Math.Max(1, Math.Floor(SN(G5(b3, "max_atk_stack_cnt"), 8)));

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", SN(G5(b1, "atk"))),
                    attack = M("hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((b, u, info) =>
                        b.Rng() < doubleProb ? 2 : 1)),
                },
                [S2] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("defMul", 0.0, "hpPct", SN(G5(b2, "max_hp"))),
                    attack = M("atkScale", SN(G5(b2, "attack@atk_scale"), 1)),
                },
                [S3] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", SN(G5(b3, "atk"))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        battle.RemoveBuff(unit, STACK_KEY);
                        unit.mem["acguadTarget"] = null;
                        if (unit.mem.TryGetValue("acguadUndying", out var uh) && uh is Hook oldHook) battle.Off(oldHook);
                        // 技能持续期间生命值始终不低于 1
                        unit.mem["acguadUndying"] = battle.On("fatal", (c, _) =>
                        {
                            var fc = (FatalCtx)c;
                            if (ReferenceEquals(fc.unit, unit) && unit.skill != null && unit.skill.active) fc.prevented = true;
                        }, 10, unit);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (unit.mem.TryGetValue("acguadUndying", out var uh) && uh is Hook hook) battle.Off(hook);
                        unit.mem["acguadUndying"] = null;
                        battle.RemoveBuff(unit, STACK_KEY);
                        unit.mem["acguadTarget"] = null;
                        return null;
                    },
                },
            };

            return M(
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                        KitShared.StatBuff(battle, unit, "acguad:t1",
                            ("atkPct", SN(G5(t0, "atk"))), ("dodgePhys", SN(G5(t0, "prob"))))),
                    Talent((battle, unit) =>
                    {
                        double after = SN(G5(t1, "interval"), 30);
                        KitShared.ToggleBuff(battle, unit, "acguad:t2",
                            () => battle.time - unit.deployedAt >= after - 1e-9,
                            ("aspd", SN(G5(t1, "attack_speed"))));
                    })),
                "trait", blockedScale > 0
                    ? M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                        target != null && target.blockedBy != null ? blockedScale : 1))
                    : null,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (unit.skill == null || unit.skill.id != S3 || !(layer > 0)) return;
                    // 力战不竭的层数：每次攻击前判定（在其它 beforeAttack 之后，取该次攻击的主目标）
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                        var target = c.targets.FirstOrDefault(t => t != null && t.alive);
                        if (target == null) return;
                        var cur = unit.mem.TryGetValue("acguadTarget", out var tv) ? tv as Unit : null;
                        if (!ReferenceEquals(cur, target))
                        {
                            battle.RemoveBuff(unit, STACK_KEY);
                            unit.mem["acguadTarget"] = target;
                        }
                        battle.AddBuff(unit, M("key", STACK_KEY, "mods", M("atkPct", layer),
                            "refresh", "stack", "maxStacks", maxLayers, "tags", KitShared.Tags("skill")));
                    }, -100, unit);
                }));
        }

        // =============================================================================================================
        // 领主·Sharp (char_617_sharp2，卫戍协议 6★ 近卫·领主)
        static Dictionary<string, object> Sharp2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_sharp2_1";
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            double magic = SN(G5(KitShared.ModuleBb(chess), "magic_atk_scale"));
            var b1 = SSkillBb(chess, S1);

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", SN(G5(b1, "atk")), "aspd", SN(G5(b1, "attack_speed"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(SN(G5(b1, "attack@max_target"), 2))),
                    },
                    attack = M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => 1)),
                },
            };

            return M(
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                        KitShared.StatBuff(battle, unit, "sharp2:t1",
                            ("atkPct", SN(G5(t0, "atk"))), ("dodgeArts", SN(G5(t0, "prob"))))),
                    Talent((battle, unit) =>
                    {
                        double cnt = Math.Max(1, Math.Floor(SN(G5(t1, "cnt"), 2)));
                        KitShared.ToggleBuff(battle, unit, "sharp2:t2",
                            () => battle.EnemiesInKeys(unit.rangeKeys, unit, unit.profile).Count >= cnt,
                            ("aspd", SN(G5(t1, "attack_speed"))));
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (!(magic > 0)) return;
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var e = c.target;
                        if (!ReferenceEquals(c.source, unit) || !unit.alive || !unit.deployed) return;
                        if (e == null || e.side != "enemy" || Damage.IsHpLoss(c.dmg) || !Damage.HasHp(e)) return;
                        battle.LoseHp(e, unit.s.atk * magic, new LoseHpOpts
                        {
                            source = unit,
                            tags = new List<string> { "module", "sharp2:lorx" },
                        });
                    }, 0, unit);
                }));
        }
        // =============================================================================================================
        // Stormeye (char_611_acnipe，卫戍协议 6★ 速射手)
        static Dictionary<string, object> Stormeye(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acnipe_1", S2 = "skchr_acnipe_2", S3 = "skchr_acnipe_3";
            const string EXTRA = "acnipe:extra";
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var b1 = SSkillBb(chess, S1);
            var b2 = SSkillBb(chess, S2);
            var b3 = SSkillBb(chess, S3);
            double Count(object v, double d) => Math.Max(1, Math.Floor(SN(v, d)));
            bool S3On(Unit unit) => unit.skill != null && unit.skill.active && unit.skill.id == S3;

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", SN(G5(b1, "atk")), "aspd", SN(G5(b1, "attack_speed")),
                        "defIgnoreFlat", SN(G5(b1, "def_penetrate_fixed"))),
                },
                [S2] = new SkillSpec
                {
                    kind = "toggle",
                    mods = M("atkPct", SN(G5(b2, "atk"))),
                    targeting = new TargetingSpec { maxTargets = Count(G5(b2, "attack@max_target"), 2) },
                },
                [S3] = new SkillSpec
                {
                    kind = "duration",
                    targeting = new TargetingSpec { maxTargets = Count(G5(b3, "attack@max_target"), 3) },
                    attack = M(
                        "hits", Count(G5(b3, "attack@times"), 2),
                        "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var battle = hc.battle as Battle;
                            var unit = hc.unit;
                            var target = hc.target;
                            if (battle == null || target == null) return null;
                            var due = unit.mem.TryGetValue("acnipeExtra", out var dv) ? dv as HashSet<Unit> : null;
                            if (hc.kind != "main" || due == null || !due.Contains(target)) return null;
                            due.Remove(target);
                            if (target.alive)
                                battle.DealDamage(unit, target, battle.MakeDamage(M(
                                    "amount", unit.s.atk * SN(G5(b3, "attack@atk_scale_extra"), 1),
                                    "type", "phys", "isSkill", true, "tags", KitShared.Tags("skill", EXTRA))));
                            return null;
                        })),
                },
            };

            return M(
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) => // 风坠：每次攻击的每个伤害实例都掷骰
                    {
                        double scale = SN(G5(t0, "atk_scale"), 1);
                        double baseP = SN(G5(t0, "prob"));
                        if (!(scale > 0) || scale == 1) return;
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var d = c.dmg;
                            if (!ReferenceEquals(c.source, unit) || c.target == null || c.target.side != "enemy" || d == null) return;
                            if (!d.isAttack || d.type == "element" || (d.tags != null && d.tags.Contains(EXTRA))) return;
                            double p = S3On(unit) ? SN(G5(b3, "talent@prob"), baseP) : baseP;
                            if (p > 0 && battle.rng.Chance(p)) d.amount *= scale;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 风雨欲来：`delay` 秒未攻击 ⇒ 回 SP/s
                    {
                        double delay = SN(G5(t1, "delay"));
                        KitShared.SpTimeBonus(battle, unit, SN(G5(t1, "sp_recovery_per_sec")),
                            () => battle.time - Math.Max(unit.lastAttackAt, unit.deployedAt) >= delay - 1e-9);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (unit.skill == null || unit.skill.id != S3) return;
                    double ratio = SN(G5(b3, "attack@hp_ratio"), 0.9);
                    var seen = new Dictionary<Unit, double>();
                    battle.On("hit", (ctx, _) => // S3 [extra]：每次攻击对某目标的第一次命中先读其血量比例
                    {
                        var c = (HitCtx)ctx;
                        var t = c.target;
                        var d = c.dmg;
                        if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy" || d == null) return;
                        if (!d.isAttack || d.isSplash || !S3On(unit)) return;
                        if (d.attackId != 0 && seen.TryGetValue(t, out var prev) && prev == d.attackId) return;
                        seen[t] = d.attackId;
                        if (t.hpRatio >= ratio - 1e-9)
                        {
                            if (!(unit.mem.TryGetValue("acnipeExtra", out var ev) && ev is HashSet<Unit> set))
                            {
                                set = new HashSet<Unit>();
                                unit.mem["acnipeExtra"] = set;
                            }
                            set.Add(t);
                        }
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // Pith (char_612_accast，卫戍协议 6★ 扩散术师)
        static Dictionary<string, object> PithCast(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_accast_1", S2 = "skchr_accast_2", S3 = "skchr_accast_3";
            const double AURA_IV = 0.25, AURA_DUR = 0.4;
            const string S2_KEY = "accast:s2";
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var tb = O5(chess, "trait") is Dictionary<string, object> tr ? O5(tr, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            var b1 = SSkillBb(chess, S1);
            var b2 = SSkillBb(chess, S2);
            var b3 = SSkillBb(chess, S3);
            bool IsCaster(Unit a) => a != null && a.kind == "op" && (KitShared.Get(a.def, "profession") as string) == "CASTER";
            bool Adjacent4(Unit a, Unit u) => Math.Abs(a.tileR - u.tileR) + Math.Abs(a.tileC - u.tileC) == 1;

            void CasterAtk(Battle battle, Unit unit, double v)
            {
                if (!(v > 0)) return;
                foreach (var a in battle.AlliesFor(unit))
                {
                    if (!IsCaster(a)) continue;
                    var cur = a.FindBuff(S2_KEY);
                    if (cur != null && !ReferenceEquals(cur.source, unit)
                        && SN(KitShared.Get(cur.data, "v")) > v && cur.timeLeft > 0.05) continue;
                    battle.AddBuff(a, M("key", S2_KEY, "duration", AURA_DUR, "mods", M("atkPct", v),
                        "source", unit, "data", M("v", v), "tags", KitShared.Tags("aura")));
                }
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("aspd", SN(G5(b1, "attack_speed"))),
                    attack = M("splashRadius", SN(G5(b1, "attack@projectile_range"), 1.5)),
                },
                [S2] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("aspd", SN(G5(b2, "attack_speed"))),
                    onStart = ctx =>
                    {
                        CasterAtk((Battle)ctx.battle, ctx.unit, SN(G5(b2, "atk")));
                        return null;
                    },
                },
                [S3] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("aspd", SN(G5(b3, "attack_speed"))),
                    targeting = new TargetingSpec { maxTargets = Math.Max(1, Math.Floor(SN(G5(b3, "attack@max_target"), 2))) },
                    attack = M("splashRadius", SN(G5(b3, "attack@projectile_range"), 1.2)),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double scale = SN(G5(b3, "atk_scale_aoe"), 1);
                        foreach (var e in battle.EnemiesInKeys(unit.rangeKeys, unit, unit.profile))
                        {
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * scale, "type", "arts", "isSkill", true,
                                "tags", KitShared.Tags("skill", "accast:aoe"))));
                            battle.Fx("aoe", M("x", e.x, "y", e.y, "r", 0.5, "id", (double)unit.id, "skill", "accast"));
                        }
                        return null;
                    },
                },
            };

            return M(
                "trait", M("splashRadius", SN(G5(tb, "attack@projectile_range"), 1.1)),
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) => KitShared.StatBuff(battle, unit, "talent:accast:res",
                        ("resIgnoreFlat", SN(G5(t0, "magic_resist_penetrate_fixed"))))),
                    Talent((battle, unit) =>
                    {
                        double v = SN(G5(t1, "atk"));
                        if (v == 0) return;
                        KitShared.InstallAura(battle, unit, "talent:accast",
                            a => IsCaster(a) && (ReferenceEquals(a, unit) || Adjacent4(a, unit)),
                            a => M("atkPct", v), v);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    KitShared5.ModuleRangeUp(battle, unit, chess);
                    if (unit.skill == null || unit.skill.id != S2) return;
                    double v2 = SN(G5(b2, "atk"));
                    battle.Every(AURA_IV, (b, __) =>
                    {
                        if (KitShared.Up(unit) && unit.skill.active) CasterAtk(battle, unit, v2);
                    }, unit);
                }));
        }
        // =============================================================================================================
        // Touch (char_613_acmedc，卫戍协议 5★ 医师)
        static Dictionary<string, object> TouchMedc(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acmedc_1", S2 = "skchr_acmedc_2", S3 = "skchr_acmedc_3";
            const string APOCALYPSE_KEY = "acmedc:apocalypse";
            var tb = KitShared.TraitBb(chess);
            double phyScale = SN(G5(tb, "heal_scale"), 1);
            double phyRatio = SN(G5(tb, "hp_ratio"));
            var r1 = KitShared.SkillRec(chess, S1);
            var r2 = KitShared.SkillRec(chess, S2);
            var r3 = KitShared.SkillRec(chess, S3);
            var gospel = r3 != null ? TokenKits.TouchGospel(O5(r3, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal), r3) : null;
            bool IsMedicOp(Unit a) => a != null && a.kind == "op" && a.alive && a.deployed && !a.hidden
                && (KitShared.Get(a.def, "profession") as string) == "MEDIC";

            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            if (r1 != null)
            {
                var b1 = O5(r1, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double p = SN(G5(b1, "attack@prob"));
                skills[S1] = new SkillSpec
                {
                    kind = "duration",
                    heal = true,
                    mods = M("atkPct", SN(G5(b1, "atk"))),
                    onHit = ctx =>
                    {
                        double heal = ctx.heal ?? 0;
                        if (!(p > 0) || ctx.target == null || !(heal > 0)) return null;
                        var battle = (Battle)ctx.battle;
                        if (!battle.rng.Chance(p)) return null;
                        battle.Heal(ctx.unit, ctx.target, heal);
                        battle.Fx("heal", M("x", ctx.target.x, "y", ctx.target.y, "id", (double)ctx.unit.id));
                        return null;
                    },
                };
            }
            if (r2 != null)
            {
                var b2 = O5(r2, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double v = SN(G5(b2, "attack@atk"));
                void Grant(Battle battle, Unit unit)
                {
                    foreach (var a in battle.AlliesFor(unit, unit.ownerId))
                    {
                        if (!IsMedicOp(a)) continue;
                        var cur = a.FindBuff(APOCALYPSE_KEY);
                        if (cur != null && (ReferenceEquals(cur.source, unit)
                            || SN(KitShared.Get(cur.data, "v")) >= v)) continue; // 另一只 Touch 的同值 / 更强效果
                        battle.AddBuff(a, M("key", APOCALYPSE_KEY, "mods", M("atkPct", v),
                            "source", unit, "data", M("v", v), "tags", KitShared.Tags("skill")));
                    }
                }
                skills[S2] = new SkillSpec
                {
                    kind = "duration",
                    heal = true,
                    targeting = new TargetingSpec
                    {
                        rangeGrid = G5(r2, "rangeGrid"),
                        maxTargets = Math.Max(1, Math.Floor(SN(G5(b2, "attack@max_target"), 2))),
                    },
                    onStart = ctx =>
                    {
                        if (v != 0) Grant((Battle)ctx.battle, ctx.unit);
                        return null;
                    },
                    onTick = ctx =>
                    {
                        if (v != 0) Grant((Battle)ctx.battle, ctx.unit);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        foreach (var a in battle.allyUnits)
                        {
                            var cur = a.FindBuff(APOCALYPSE_KEY);
                            if (cur != null && ReferenceEquals(cur.source, ctx.unit)) battle.RemoveBuff(a, APOCALYPSE_KEY);
                        }
                        return null;
                    },
                };
            }
            if (gospel != null) skills[S3] = gospel["skill"];

            return M(
                "skills", skills,
                "talents", TokenKits.MapCharTalents(def),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (phyScale != 1 && phyRatio > 0)
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.target == null || (c.opts != null && c.opts.regen)) return;
                            if (c.target.hpRatio < phyRatio - 1e-9) c.amount *= phyScale;
                        }, 10, unit);
                    if (gospel != null && (G5(KitShared.Get(def, "skill"), "id") as string) == S3
                        && gospel["install"] is Action<Battle, Unit> gi)
                        gi(battle, unit);
                }));
        }

        // =============================================================================================================
        // Mechanist (char_610_acfend，卫戍协议 6★ 铁卫)
        static Dictionary<string, object> Mechanist(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acfend_1", S2 = "skchr_acfend_2", S3 = "skchr_acfend_3";
            const string FEEDBACK_KEY = "acfend:feedback", FEEDBACK_S2_KEY = "acfend:feedback2";
            const double CHECK_INTERVAL = 0.1, STRESS_INTERVAL = 1;
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var tb = KitShared.TraitBb(chess);
            var r1 = KitShared.SkillRec(chess, S1);
            var r2 = KitShared.SkillRec(chess, S2);
            var r3 = KitShared.SkillRec(chess, S3);
            double fbAspd = SN(G5(t1, "attack_speed"));
            double fbMult = SN(G5(O5(r2, "bb"), "talent_mult"), 1);
            bool S2On(Unit unit) => unit.skill != null && unit.skill.active && unit.skill.id == S2;

            void Feedback(Battle battle, Unit unit, Unit e, string key, double aspd)
                => battle.AddBuff(e, M("key", key, "mods", M("aspd", aspd), "source", unit,
                    "data", M("v", aspd), "tags", KitShared.Tags("talent"), "interval", CHECK_INTERVAL,
                    "onTick", (BuffHook)((buff, b, t) =>
                    {
                        if (t.blockedBy == null) ((Battle)b).RemoveBuff(t, buff.key);
                    })));

            void ApplyFeedback(Battle battle, Unit unit)
            {
                if (fbAspd == 0 || !KitShared.Up(unit)) return;
                bool enhanced = S2On(unit);
                foreach (var e in unit.blocking)
                {
                    if (!e.alive || !ReferenceEquals(e.blockedBy, unit)) continue;
                    if (enhanced)
                    {
                        if (e.FindBuff(FEEDBACK_S2_KEY) != null) continue;
                        battle.RemoveBuff(e, FEEDBACK_KEY);
                        Feedback(battle, unit, e, FEEDBACK_S2_KEY, fbAspd * fbMult);
                    }
                    else if (e.FindBuff(FEEDBACK_S2_KEY) == null && e.FindBuff(FEEDBACK_KEY) == null)
                    {
                        Feedback(battle, unit, e, FEEDBACK_KEY, fbAspd);
                    }
                }
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            if (r1 != null)
                skills[S1] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("hpPct", SN(G5(O5(r1, "bb"), "max_hp")), "defPct", SN(G5(O5(r1, "bb"), "def"))),
                };
            if (r2 != null)
                skills[S2] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("defPct", SN(G5(O5(r2, "bb"), "def"))),
                    onStart = ctx =>
                    {
                        ApplyFeedback((Battle)ctx.battle, ctx.unit);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        foreach (var e in battle.enemies)
                        {
                            var b = e.FindBuff(FEEDBACK_S2_KEY);
                            if (b != null && ReferenceEquals(b.source, ctx.unit)) battle.RemoveBuff(e, FEEDBACK_S2_KEY);
                        }
                        return null;
                    },
                };
            if (r3 != null)
            {
                double scale = SN(G5(O5(r3, "bb"), "atk_scale"));
                skills[S3] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("defPct", SN(G5(O5(r3, "bb"), "def")), "blockCnt", SN(G5(O5(r3, "bb"), "block_cnt"))),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["acfendStress"] = 0.0;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["acfendStress"] = SN(unit.mem.TryGetValue("acfendStress", out var sv) ? sv : null) + ctx.dt;
                        while (SN(unit.mem["acfendStress"]) + 1e-6 >= STRESS_INTERVAL)
                        {
                            unit.mem["acfendStress"] = SN(unit.mem["acfendStress"]) - STRESS_INTERVAL;
                            var v = battle.BlockedTargets(unit, new UnitProfile { canHitFly = true });
                            if (v.Count > 0)
                                battle.Fx("aoe", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                                    "radius", 0.5, "skill", S3));
                            foreach (var e in v)
                                battle.DealDamage(unit, e, battle.MakeDamage(M(
                                    "amount", unit.s.atk * scale, "type", "arts", "isSkill", true,
                                    "tags", KitShared.Tags("skill", "stress"))));
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["acfendStress"] = 0.0;
                        return null;
                    },
                };
            }

            return M(
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) => // 精研材料
                    {
                        KitShared.StatBuff(battle, unit, "acfend:t1", ("defPct", SN(G5(t0, "def"))));
                        double extra = SN(G5(t0, "acfend_t_1[extra].def"));
                        double ratio = SN(G5(t0, "hp_ratio"));
                        if (extra == 0 || !(ratio > 0)) return;
                        battle.Every(CHECK_INTERVAL, (b, __) =>
                        {
                            bool want = KitShared.Up(unit) && unit.hpRatio < ratio - 1e-9;
                            bool has = unit.FindBuff("acfend:t1:extra") != null;
                            if (want && !has)
                                battle.AddBuff(unit, M("key", "acfend:t1:extra", "mods", M("defPct", extra),
                                    "tags", KitShared.Tags("talent")));
                            else if (!want && has) battle.RemoveBuff(unit, "acfend:t1:extra");
                        }, unit);
                    }),
                    Talent((battle, unit) => // 反馈装甲
                    {
                        if (fbAspd != 0)
                            battle.Every(CHECK_INTERVAL, (b, __) => ApplyFeedback(battle, unit), unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double md = SN(G5(tb, "def")); // 模组 PRO-X：阻挡时防御力 +N
                    if (md != 0)
                        KitShared.ToggleBuff(battle, unit, "acfend:pro", () => unit.blocking.Count > 0, ("defPct", md));
                }));
        }
        // =============================================================================================================
        // Misery (char_615_acspec，卫戍协议 6★ 特种·处决者)
        static Dictionary<string, object> Misery(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acspec_1", S2 = "skchr_acspec_2", S3 = "skchr_acspec_3";
            const string PULL_TAG = "acspec:pull";
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            double moduleAtk = SN(G5(KitShared.TraitBb(chess), "atk"));
            var r1 = KitShared.SkillRec(chess, S1);
            var r2 = KitShared.SkillRec(chess, S2);
            var r3 = KitShared.SkillRec(chess, S3);
            var b1 = O5(r1, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var b2 = O5(r2, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double talentProb = SN(G5(t0, "attack@prob"));
            double s1Prob = SN(G5(b1, "attack@prob"), talentProb);
            double cnt = Math.Max(1, Math.Floor(SN(G5(t1, "cnt"), 1)));
            bool S1On(Unit unit) => unit.skill != null && unit.skill.active && unit.skill.id == S1;

            var AROUND4 = KitShared.L(
                KitShared.L(0.0, 0.0), KitShared.L(-1.0, 0.0), KitShared.L(1.0, 0.0),
                KitShared.L(0.0, -1.0), KitShared.L(0.0, 1.0));
            var RING_X4 = KitShared.L(
                KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
                KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
                KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0));

            int EnemiesAround4(Battle battle, Unit unit)
            {
                var keys = new HashSet<int>(Targeting.AbsoluteRangeKeys(AROUND4, unit.tileR, unit.tileC, unit.dir, 0));
                int n = 0;
                foreach (var e in battle.enemies)
                    if (e.alive && e.deployed && !e.hidden && Body.BodyInRange((IBodyUnit)e, keys)) n++;
                return n;
            }

            void SpaceBurst(Battle battle, Unit unit, Dictionary<string, object> rec)
            {
                var sb = O5(rec, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                object grid = G5(rec, "rangeGrid") is List<object> rg && rg.Count > 0 ? rg : RING_X4;
                var keys = Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0);
                var around = battle.EnemiesInKeys(keys, unit, new UnitProfile { canHitFly = false, groundOnly = true });
                foreach (var e in around)
                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                        "amount", unit.s.atk * SN(G5(sb, "atk_scale")), "type", "phys", "isSkill", true,
                        "tags", KitShared.Tags("skill", "acspec:burst"))));
                var landed = new HashSet<Unit>();
                var h = battle.On("damaged", (ctx, _) =>
                {
                    var c = (DamagedCtx)ctx;
                    if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.tags != null
                        && c.dmg.tags.Contains(PULL_TAG))
                        landed.Add(c.target);
                }, 1000, unit);
                try
                {
                    foreach (var e in around)
                        if (e.alive && e.blockedBy == null)
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", 0.0, "type", "phys", "isSkill", true,
                                "tags", KitShared.Tags("skill", PULL_TAG))));
                }
                finally { battle.Off(h); }
                foreach (var e in around)
                {
                    if (!landed.Contains(e) || !e.alive) continue;
                    battle.PullToFront(e, unit, SN(G5(sb, "force")));
                    if (e.alive)
                        battle.ApplyStatus(e, "sluggish", new StatusOpts { duration = SN(G5(sb, "sluggish"), 2.5), source = unit });
                }
            }

            var onDeployS1 = new SkillSpec
            {
                kind = "duration",
                activateOnDeploy = true,
                spCost = 0.0,
                spType = "none",
                trigger = "NEVER",
                duration = SN(G5(r1, "duration"), 10),
                mods = M("dodgePhys", SN(G5(b1, "prob"))),
            };
            var onDeployS2 = new SkillSpec
            {
                kind = "duration",
                activateOnDeploy = true,
                spCost = 0.0,
                spType = "none",
                trigger = "NEVER",
                duration = SN(G5(r2, "duration"), 10),
                mods = M("atkPct", SN(G5(b2, "atk")), "aspd", SN(G5(b2, "attack_speed"))),
            };
            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = onDeployS1,
                [S2] = onDeployS2,
                [S3] = new SkillSpec { kind = "passive" },
            };

            return M(
                "skills", skills,
                "trait", M("hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((battle, unit, info) =>
                    battle.Rng() < (S1On(unit) ? s1Prob : talentProb) ? 2 : 1)),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                        KitShared.StatBuff(battle, unit, "acspec:t1", ("atkPct", SN(G5(t0, "atk"))))),
                    Talent((battle, unit) =>
                        KitShared.ToggleBuff(battle, unit, "acspec:t2",
                            () => EnemiesAround4(battle, unit) == cnt, ("atkPct", SN(G5(t1, "atk")))))),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (moduleAtk > 0)
                        KitShared.ToggleBuff(battle, unit, "acspec:module",
                            () => KitShared4.Lonely(battle, unit), ("atkPct", moduleAtk));
                    // 空间的归依「部署后立即」：每次部署的 deploy 事件里（模块 / 天赋 2 的 0 优先级开关之后）
                    if (unit.skill != null && unit.skill.id == S3)
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit) && !Json.Truthy(G5(c, "move"))
                                && unit.alive && unit.deployed)
                                SpaceBurst(battle, unit, r3);
                        }, -10, unit);
                }));
        }

        // =============================================================================================================
        // 郁金香 (char_608_acpion，卫戍协议 6★ 尖兵)
        static Dictionary<string, object> Tulip(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acpion_1", S2 = "skchr_acpion_2", S3 = "skchr_acpion_3";
            const string FRAGRANCE_KEY = "acpion:fragrance";
            const double SLASH_FIRST = 0.4, SLASH_GAP = 1.0 / 6, SLASH_END_CLIP = 0.233;
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var tb = KitShared.TraitBb(chess);
            var r1 = KitShared.SkillRec(chess, S1);
            var r2 = KitShared.SkillRec(chess, S2);
            var r3 = KitShared.SkillRec(chess, S3);

            void Dp(Battle battle, Unit unit, double n)
            {
                if (!(n > 0)) return;
                battle.AddDp(unit.ownerId, n);
                battle.Fx("dp", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", n));
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            if (r1 != null)
            {
                var b1 = O5(r1, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                skills[S1] = new SkillSpec
                {
                    kind = "instant",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        Dp(battle, unit, SN(G5(b1, "cost")));
                        var prof = unit.profile;
                        var foes = battle.EnemiesInKeys(unit.rangeKeys ?? new List<int>(), unit, prof ?? KitShared6.Any());
                        foreach (var e in battle.BlockedTargets(unit, prof ?? KitShared6.Any()))
                            if (!foes.Contains(e)) foes.Add(e);
                        Targeting.SortEnemyTargets(battle, unit, foes, prof != null ? prof.priority : null);
                        var v = foes.Take((int)Math.Max(1, Math.Floor(SN(G5(b1, "max_target"), 2)))).ToList();
                        if (v.Count > 0)
                            battle.Fx("slash", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)v.Count));
                        foreach (var e in v)
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * SN(G5(b1, "atk_scale"), 1), "type", "phys",
                                "isSkill", true, "tags", KitShared.Tags("skill"))));
                        return null;
                    },
                };
            }
            if (r2 != null)
            {
                var b2 = O5(r2, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double total = Math.Max(0, Math.Floor(SN(G5(b2, "trig_cnt"))));
                double iv = Math.Max(0.1, SN(G5(b2, "interval"), 1));
                double per = SN(G5(b2, "cost"), 1);
                skills[S2] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("aspd", SN(G5(b2, "attack_speed")), "defIgnorePct", SN(G5(b2, "def_penetrate"))),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["acpionDp"] = M("acc", 0.0, "n", 0.0);
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (!(unit.mem.TryGetValue("acpionDp", out var mv) && mv is Dictionary<string, object> m)) return null;
                        m["acc"] = SN(m["acc"]) + ctx.dt;
                        while (SN(m["acc"]) + 1e-9 >= iv && SN(m["n"]) < total)
                        {
                            m["acc"] = SN(m["acc"]) - iv;
                            m["n"] = SN(m["n"]) + 1;
                            Dp(battle, unit, per);
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["acpionDp"] = null;
                        return null;
                    },
                };
            }
            if (r3 != null)
            {
                var b3 = O5(r3, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double times = Math.Min(Limits.BbCap("times"), Math.Max(1, Math.Floor(SN(G5(b3, "times"), 8))));
                double scale = SN(G5(b3, "atk_scale"), 1);
                double pen = SN(G5(b3, "def_penetrate"));
                object grid = G5(r3, "rangeGrid") is List<object> rg && rg.Count > 0 ? rg : null;
                double lastAt = SLASH_FIRST + (times - 1) * SLASH_GAP;
                void Slash(Battle battle, Unit unit)
                {
                    var keys = grid != null
                        ? Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0)
                        : unit.rangeKeys ?? new List<int>();
                    var v = battle.EnemiesInKeys(keys, unit, new UnitProfile { canHitFly = true });
                    if (v.Count > 0)
                        battle.Fx("slash", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)v.Count));
                    foreach (var e in v)
                        battle.DealDamage(unit, e, battle.MakeDamage(M(
                            "amount", unit.s.atk * scale, "type", "phys", "defIgnorePct", pen,
                            "isSkill", true, "tags", KitShared.Tags("skill", "slash"))));
                }
                skills[S3] = new SkillSpec
                {
                    kind = "instant",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        Dp(battle, unit, SN(G5(b3, "cost")));
                        int seq = unit.deploySeq;
                        battle.AddBuff(unit, M("key", FRAGRANCE_KEY, "duration", lastAt + SLASH_END_CLIP,
                            "flags", M("invulnerable", true, "noBlock", true, "disarm", true),
                            "visible", true, "source", unit, "tags", KitShared.Tags("skill")));
                        battle.ReleaseBlocked(unit);
                        for (int i = 0; i < times; i++)
                        {
                            battle.After(SLASH_FIRST + i * SLASH_GAP, (b, __) =>
                            {
                                if (KitShared.Up(unit) && unit.deploySeq == seq) Slash(battle, unit);
                            }, unit);
                        }
                        return null;
                    },
                };
            }

            return M(
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) => // 无垠之心
                    {
                        double per = SN(G5(t0, "sp_recovery_per_sec"));
                        double cnt = Math.Max(1, Math.Floor(SN(G5(t0, "cnt"), 2)));
                        if (!(per > 0)) return;
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            unit.mem["acpionCasts"] = 0.0;
                            battle.AddBuff(unit, M("key", "acpion:boundless",
                                "mods", M("spRecoveryFlat", per), "tags", KitShared.Tags("talent")));
                        }, 0, unit);
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            double casts = SN(unit.mem.TryGetValue("acpionCasts", out var cv) ? cv : null) + 1;
                            unit.mem["acpionCasts"] = casts;
                            if (casts >= cnt) battle.RemoveBuff(unit, "acpion:boundless");
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 浪潮之心
                    {
                        KitShared.StatBuff(battle, unit, "acpion:tide", ("atkPct", SN(G5(t1, "atk"))));
                        double n = SN(G5(t1, "cost"));
                        if (n > 0)
                            battle.On("kill", (ctx, _) =>
                            {
                                var c = (Dictionary<string, object>)ctx;
                                var killer = G5(c, "killer") as Unit;
                                var victim = G5(c, "victim") as Unit;
                                if (ReferenceEquals(killer, unit) && victim != null && victim.side == "enemy")
                                    Dp(battle, unit, n);
                            }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double ma = SN(G5(tb, "atk")), md = SN(G5(tb, "def")); // 模组 SOL-X：阻挡时攻防各 +N
                    if (ma != 0 || md != 0)
                        KitShared.ToggleBuff(battle, unit, "acpion:sol",
                            () => unit.blocking.Count > 0, ("atkPct", ma), ("defPct", md));
                    // S3：效果持续期间眩晕 / 冻结免疫
                    if (r3 != null)
                        battle.On("beforeStatus", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var status = G5(c, "status") as string;
                            if (ReferenceEquals(G5(c, "target"), unit) && (status == "stun" || status == "freeze")
                                && unit.FindBuff(FRAGRANCE_KEY) != null)
                                c["cancel"] = true;
                        }, 0, unit);
                }));
        }
        // =============================================================================================================
        // Raidian (char_614_acsupo，卫戍协议 6★ 凝滞师)
        static Dictionary<string, object> Raidian(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acsupo_1", S2 = "skchr_acsupo_2", S3 = "skchr_acsupo_3";
            const double AURA_IV = 0.25, AURA_DUR = 0.4;
            const string T1_KEY = "acsupo:t1";
            const double LURE_PRIORITY = 300;
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var b1 = SSkillBb(chess, S1);
            var b2 = SSkillBb(chess, S2);
            var b3 = SSkillBb(chess, S3);
            object grid3raw = G5(KitShared.SkillRec(chess, S3), "rangeGrid");
            object grid3 = KitShared3.CopyGrid(grid3raw);
            double self = SN(G5(t0, "attack_speed"));
            double ally = SN(G5(t0, "acsupo_t_1[ally].attack_speed"));
            double scale = SN(G5(b3, "talent_scale"), 1);
            double fragile = SN(G5(b3, "damage_scale"), 1) - 1;
            double atkMul = SN(G5(b3, "atk"), 1);
            double Count(object v, double d) => Math.Max(1, Math.Floor(SN(v, d)));
            bool Adjacent4(Unit a, Unit u) => Math.Abs(a.tileR - u.tileR) + Math.Abs(a.tileC - u.tileC) == 1;
            bool S3On(Unit unit) => unit.skill != null && unit.skill.active && unit.skill.id == S3;

            void S3Aura(Battle battle, Unit unit)
            {
                foreach (var e in battle.EnemiesInKeys(unit.rangeKeys, unit, KitShared6.Any()))
                {
                    if (fragile > 0)
                        battle.ApplyStatus(e, "fragile", new StatusOpts { duration = AURA_DUR, value = fragile, source = unit });
                    if (atkMul > 0 && atkMul < 1 && e.alive)
                        battle.ApplyStatus(e, "weaken", new StatusOpts
                        {
                            duration = AURA_DUR, value = 1 - atkMul, stackAs = atkMul, source = unit,
                        });
                }
            }

            // ---- 诱引：全场一个 hit handler，服务战斗里每一只 Raidian ----
            double LureCut(Dictionary<string, object> st, Unit e, string type)
            {
                double cut = 0;
                foreach (var so in (List<object>)st["srcs"])
                {
                    if (!(so is Dictionary<string, object> s)) continue;
                    var u = G5(s, "unit") as Unit;
                    double v = Math.Abs(type == "arts" ? SN(G5(s, "arts")) : SN(G5(s, "phys")));
                    if (v > cut && KitShared.Up(u) && u.rangeKeySet != null
                        && Targeting.CanTargetEnemy(u, e, KitShared6.Any()) && Body.BodyInRange((IBodyUnit)e, u.rangeKeySet))
                        cut = v;
                }
                return Math.Min(1, cut);
            }

            void LureHit(Battle battle, Dictionary<string, object> st, HitCtx c)
            {
                var e = c.source;
                var d = c.dmg;
                if (e == null || e.side != "enemy" || d == null || !d.isAttack || d.cancel) return;
                if (d.type != "phys" && d.type != "arts") return;
                var last = (Dictionary<Unit, Dictionary<string, object>>)st["last"];
                Dictionary<string, object> prev = d.attackId != 0 && last.TryGetValue(e, out var pv) ? pv : null;
                bool miss;
                if (prev != null && SN(G5(prev, "id")) == d.attackId) miss = Json.Truthy(G5(prev, "miss"));
                else
                {
                    double cut = LureCut(st, e, d.type);
                    miss = cut > 0 && battle.Rng() < cut;
                    if (d.attackId != 0) last[e] = M("id", d.attackId, "miss", miss);
                }
                if (!miss) return;
                d.cancel = true;
                c.stopPropagation = true;
                if (c.target != null)
                    battle.Fx("dodge", M("x", c.target.x, "y", c.target.y, "id", (double)c.target.id));
            }

            void InstallLure(Battle battle, Unit unit, double phys, double arts)
            {
                if (phys == 0 && arts == 0) return;
                var S = KitShared6.Bstate(battle);
                if (!(S.TryGetValue("lure", out var sv) && sv is Dictionary<string, object> st))
                {
                    st = M("srcs", new List<object>(), "last", new Dictionary<Unit, Dictionary<string, object>>());
                    S["lure"] = st;
                    battle.On("hit", (ctx, __) => LureHit(battle, st, (HitCtx)ctx), LURE_PRIORITY);
                }
                ((List<object>)st["srcs"]).Add(M("unit", unit, "phys", phys, "arts", arts));
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", SN(G5(b1, "atk"))),
                    targeting = new TargetingSpec { maxTargets = Count(G5(b1, "attack@max_target"), 2) },
                },
                [S2] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("batPct", KitShared.BatMod(G5(b2, "base_attack_time"), chess)),
                    targeting = new TargetingSpec { maxTargets = Count(G5(b2, "attack@max_target"), 3) },
                    attack = M("onHitStatus", new HitStatusSpec
                    {
                        key = "sluggish", duration = SN(G5(b2, "attack@sluggish"), 1.1),
                    }),
                },
                [S3] = new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", SN(G5(b3, "acsupo_s_3.atk")), "aspd", self * (scale - 1)),
                    targeting = grid3 != null ? new TargetingSpec { rangeGrid = grid3 } : null,
                    onStart = ctx =>
                    {
                        S3Aura((Battle)ctx.battle, ctx.unit);
                        return null;
                    },
                },
            };

            return M(
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) => // 同调
                    {
                        KitShared.StatBuff(battle, unit, "talent:acsupo", ("aspd", self));
                        if (ally == 0) return;
                        battle.Every(AURA_IV, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            double v = ally * (S3On(unit) ? scale : 1);
                            foreach (var a in battle.AlliesFor(unit))
                            {
                                if (ReferenceEquals(a, unit) || a.kind != "op" || !Adjacent4(a, unit)) continue;
                                var cur = a.FindBuff(T1_KEY);
                                if (cur != null && !ReferenceEquals(cur.source, unit)
                                    && SN(KitShared.Get(cur.data, "v")) > v && cur.timeLeft > 0.05) continue;
                                battle.AddBuff(a, M("key", T1_KEY, "duration", AURA_DUR, "mods", M("aspd", v),
                                    "source", unit, "data", M("v", v), "tags", KitShared.Tags("aura")));
                            }
                        }, unit, null, true);
                    }),
                    Talent((battle, unit) => // 诱引
                        InstallLure(battle, unit, SN(G5(t1, "damage_hitrate_physical")),
                            SN(G5(t1, "damage_hitrate_magical"))))),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    // DEC-X：攻击范围内存在敌人时自然回 SP
                    KitShared.SpTimeBonus(battle, unit, SN(G5(KitShared.ModuleBb(chess), "sp_recovery_per_sec")),
                        () => KitShared.EnemyInRange(battle, unit));
                    if (unit.skill != null && unit.skill.id == S3)
                        battle.Every(AURA_IV, (b, __) =>
                        {
                            if (KitShared.Up(unit) && S3On(unit)) S3Aura(battle, unit);
                        }, unit);
                }));
        }
    }
}
