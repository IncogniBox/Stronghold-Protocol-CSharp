// Stronghold.Sim / Kits/Tier4b.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_4_10 … 4_18（tier-4 中段）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 4_10 阿罗玛
        const string AROMA_MARK = "aroma:bubbled";

        static Dictionary<string, object> Aroma(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var tb = TR4(def);
            double land = N4(G(bb, "attack@atk_scale_when_fly_finish"), 0.65);
            bool S2 = SEL4(def, "skchr_aroma_2");
            return M(
                "skills", ALT4(def,
                    ("skchr_aroma_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def),
                        attack = M("atkScale", N4(G(bb, "atk_scale"), 1.5),
                            "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                var target = hc.target;
                                if (target != null && target.alive && target.isFlying)
                                    hc.battle.DealDamage(hc.unit, target, KitShared.Dmg(hc.unit.s.atk * N4(G(bb, "atk_scale_to_fly"), 0.55),
                                        "arts", true, true, "skill", "antiAir"));
                                return null;
                            })),
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod4("atkPct", N4(G(bb, "atk"))),
                    onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "slippery", ctx.unit); return null; },
                },
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    SetMem(unit, "bubbled", new HashSet<int>());
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        var e = c.target;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack
                            || e == null || e.side != "enemy" || e.FindBuff(AROMA_MARK) != null) return;
                        battle.AddBuff(e, M("key", AROMA_MARK, "source", unit));
                        (unit.mem["bubbled"] as HashSet<int>)?.Add(e.id);
                        c.dmg.mul *= N4(G(t0, "damage_scale"), 1.1);
                        if (battle.ApplyStatus(e, "levitate", new StatusOpts { duration = N4(G(t0, "levitate_duration"), 2.5), source = unit }))
                            KitShared3.FxAt(battle, "levitate", e, M("id", (double)e.id));
                    }, 0, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit)) return;
                        var bubbled = unit.mem.TryGetValue("bubbled", out var bv) ? bv as HashSet<int> : null;
                        if (bubbled != null)
                            foreach (var id in bubbled)
                            {
                                var e = battle.UnitById(id);
                                var buff = e != null ? e.FindBuff(AROMA_MARK) : null;
                                if (buff != null && ReferenceEquals(buff.source, unit)) battle.RemoveBuff(e, AROMA_MARK);
                            }
                        bubbled?.Clear();
                    }, 0, unit);
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    var floating = new Dictionary<int, Unit>();
                    battle.On("statusApplied", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var target = G(c, "target") as Unit;
                        if ((G(c, "status") as string) == "levitate" && target != null && target.side == "enemy")
                            floating[target.id] = target;
                    }, 0, unit);
                    battle.Every(1.0 / 30, (b, __) =>
                    {
                        foreach (var id in new List<int>(floating.Keys))
                        {
                            var e = floating[id];
                            if (!e.alive) { floating.Remove(id); continue; }
                            if (e.FindBuff("levitate") != null) continue;
                            floating.Remove(id);
                            if (S2 && unit.alive && unit.deployed && KitShared4.SkillActive(unit)
                                && Body.BodyInRange((IBodyUnit)e, KitShared4.KeySet(unit)))
                            {
                                b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * land, "arts", true, true, "skill", "landing"));
                                KitShared3.FxAt(b, "splash", e, M("id", (double)e.id));
                            }
                        }
                    }, unit);
                    double ds = N4(G(tb, "damage_scale"), 0);
                    if (!(ds > 0)) return;
                    double lo = N4(G(tb, "min_dist"), 0), hi = N4(G(tb, "max_dist"), 4);
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack || c.target == null) return;
                        double dd = DetMath.Hypot(c.target.x - unit.x, c.target.y - unit.y);
                        c.dmg.mul *= 1 + ds * Math.Max(0, Math.Min(1, (dd - lo) / Math.Max(1e-6, hi - lo)));
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 4_11 凯瑟琳
        static Dictionary<string, object> Cathy(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            return M(
                "skills", ALT4(def,
                    ("skchr_cathy_1", () => new SkillSpec
                    {
                        kind = "passive",
                        mods = Mod4("atkPct", N4(G(bb, "s1_atk")), "defPct", N4(G(bb, "s1_def"))),
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            if (unit.mem.TryGetValue("forgeAura", out var fv) && fv is Sched old) old.Cancel();
                            SetMem(unit, "forgeAura", KitShared4.WhileDeployed(b, unit, KitShared4.AURA, () =>
                            {
                                foreach (var a in b.Allies(unit.ownerId))
                                {
                                    if (ReferenceEquals(a, unit) || a.kind != "op" || a.FindBuff(KitShared4.CAT_SHIELD_KEY) == null) continue;
                                    KitShared4.Pulse(b, a, "cathy:forge:" + unit.id,
                                        Mod4("atkPct", N4(G(bb, "s1_atk")), "defPct", N4(G(bb, "s1_def"))));
                                }
                            }));
                            return null;
                        },
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod4("hpPct", N4(G(bb, "max_hp")), "defPct", N4(G(bb, "def"))),
                    attack = M("noAttack", true),
                    onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "overclock", ctx.unit); return null; },
                });
        }

        // =============================================================================================================
        // 4_12 歌蕾蒂娅
        static readonly HashSet<string> ABYSSAL4 = new HashSet<string>(StringComparer.Ordinal)
        { "char_143_ghost", "char_263_skadi", "char_474_glady", "char_4145_ulpia", "char_1023_ghost2" };

        static bool IsAbyssal(Unit u)
            => u != null && ((G(G(u.def, "raw"), "groupId") as string) == "abyssal"
                             || ABYSSAL4.Contains((G(u.def, "charId") as string) ?? (G(G(u.def, "raw"), "charId") as string) ?? ""));

        static Dictionary<string, object> Glady(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var mb = KitShared4.ModuleBb4(def);
            var tb = TR4(def);
            const double R = 1.5, NET_R = 1;
            double force = N4(G(bb, "force"), N4(G(bb, "attack@force"), 0));
            double iv = Math.Max(0.1, N4(G(bb, "interval"), 1.5));
            var g = G4(G(G(def, "skill"), "rangeGrid"));

            void DragDmg(Battle battle, Unit unit, Unit e, double moved)
            {
                if (!(moved > 0) || !(N4(G(tb, "value"), 0) > 0) || !e.alive) return;
                battle.DealDamage(unit, e, KitShared.Dmg(N4(G(tb, "value")) * moved / Math.Max(1e-6, N4(G(tb, "dist"), 1)),
                    "arts", true, true, "drag"));
            }

            double farR = N4(G(mb, "skill@range_radius"), N4(G(mb, "attack@range_radius"), 0));
            double farF = N4(G(mb, "skill@delta_force"), N4(G(mb, "attack@delta_force"), 0));
            double SelfForce(Unit unit, Unit e, double f)
                => farR > 0 && farF > 0 && DetMath.Hypot(e.x - unit.x, e.y - unit.y) > farR + 1e-9 ? f + farF : f;
            void PullSelf(Battle battle, Unit unit, Unit e, double f)
            {
                if (e != null && e.alive) DragDmg(battle, unit, e, battle.PullToFront(e, unit, SelfForce(unit, e, f)));
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var foes = KitShared4.TargetsInRange(b, unit)
                        .OrderByDescending(e => Body.BodyDist((IBodyUnit)e, unit.x, unit.y)).ThenBy(e => e.id).ToList();
                    var t = foes.FirstOrDefault();
                    SetMem(unit, "tornado", t != null ? M("x", t.x, "y", t.y, "acc", 0.0) : null);
                    if (t == null) return null;
                    b.ApplyStatus(t, "bind", new StatusOpts { duration = ctx.skill.duration, source = unit });
                    b.Fx("tornado", M("x", t.x, "y", t.y, "id", (double)unit.id, "r", R, "duration", ctx.skill.duration));
                    return null;
                },
                onTick = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    if (!(unit.mem.TryGetValue("tornado", out var tv) && tv is Dictionary<string, object> T)) return null;
                    double tx = N4(G(T, "x")), ty = N4(G(T, "y"));
                    var inside = b.FoesInRadius(tx, ty, R);
                    foreach (var e in inside)
                        KitShared4.Pulse(b, e, "glady:slow:" + unit.id, Mod4("moveMul", Math.Max(0, 1 + N4(G(bb, "move_speed"), -0.5))));
                    T["acc"] = N4(G(T, "acc")) + ctx.dt;
                    if (N4(G(T, "acc")) + 1e-9 < iv) return null;
                    T["acc"] = N4(G(T, "acc")) - iv;
                    foreach (var e in inside)
                    {
                        if (!e.alive || (e.s.flags.TryGetValue("untargetable", out var ut) && ut)) continue;
                        b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 0.85),
                            "arts", true, true, "skill", "tornado"));
                        if (e.alive)
                            DragDmg(b, unit, e, b.Pull(e, force, M("to", M("x", tx, "y", ty), "stop", 0.05)));
                    }
                    b.Fx("tornadoPulse", M("x", tx, "y", ty, "id", (double)unit.id, "r", R));
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var T = unit.mem.TryGetValue("tornado", out var tv) ? tv as Dictionary<string, object> : null;
                    unit.mem["tornado"] = null;
                    if (T == null || ctx.reason == "death" || !unit.alive) return null;
                    foreach (var e in b.FoesInRadius(N4(G(T, "x")), N4(G(T, "y")), NET_R)) PullSelf(b, unit, e, force);
                    b.Fx("pull", M("x", N4(G(T, "x")), "y", N4(G(T, "y")), "id", (double)unit.id));
                    return null;
                },
            };

            return M(
                "skills", ALT4(def,
                    ("skchr_glady_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def),
                        attack = M("atkScale", N4(G(bb, "atk_scale"), 1.5),
                            "onHit", (Func<SkillHitCtx, object>)(c =>
                            {
                                PullSelf((Battle)c.battle, c.unit, c.target, N4(G(bb, "force"), 1));
                                return null;
                            })),
                    }),
                    ("skchr_glady_2", (Func<SkillSpec>)(() =>
                    {
                        var s2 = new SkillSpec
                        {
                            kind = "duration",
                            mods = Mod4("batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time"))),
                            targeting = new TargetingSpec
                            {
                                rangeGrid = g, maxTargets = Math.Max(1, Math.Floor(N4(G(bb, "attack@max_target"), 2))),
                            },
                            attack = M("atkScale", N4(G(bb, "attack@atk_scale"), 1.35),
                                "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                                {
                                    PullSelf((Battle)hc.battle, hc.unit, hc.target, N4(G(bb, "attack@force"), 1));
                                    return null;
                                })),
                            onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "wake", ctx.unit); return null; },
                        };
                        if (g == null) s2.targeting = new TargetingSpec { maxTargets = Math.Max(1, Math.Floor(N4(G(bb, "attack@max_target"), 2))) };
                        return s2;
                    }))),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                        {
                            foreach (var a in battle.Allies(unit.ownerId))
                                if (IsAbyssal(a))
                                    KitShared4.Pulse(battle, a, "glady:tide",
                                        Mod4("hpRegenRatio", N4(G(t0, "hp_recovery_per_sec_by_max_hp_ratio"), 0.025)));
                        });
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (c.target == null || c.target.FindBuff("glady:tide") == null || c.dmg == null) return;
                            if (!KitShared4.EnemyHasTag(c.source, "seamonster")) return;
                            if (c.dmg.type != "phys" && c.dmg.type != "arts") return;
                            c.dmg.mul *= 1 - N4(G(t0, "damage_resistance"), 0.25);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack
                                && c.target != null && c.target.side == "enemy"
                                && c.target.s.massLevel <= N4(G(t1, "value"), 3))
                                c.dmg.mul *= N4(G(t1, "atk_scale"), 1.3);
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 4_13 灵知
        static bool IsEliteEnemy(Unit e)
            => e != null && (e.isBoss || (G(e.def, "rank") as string) == "ELITE" || (G(e.def, "rank") as string) == "BOSS");

        static Dictionary<string, object> Gnosis(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            bool S3 = SEL4(def, "skchr_gnosis_3");
            bool Frozen(Unit e) => e.FindBuff("freeze") != null;

            var skill = new SkillSpec
            {
                kind = N4(G(G(def, "skill"), "maxCharges"), 1) > 1 ? "charges" : "instant",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    bool charged = ctx.skill.maxCharges > 1 && ctx.skill.charges + 1 >= ctx.skill.maxCharges;
                    foreach (var e in KitShared4.TargetsInRange(b, unit))
                    {
                        b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 1.3),
                            "arts", true, true, "skill", "burst"));
                        if (!e.alive) continue;
                        b.ApplyStatus(e, "cold", new StatusOpts { duration = N4(G(bb, "cold"), 2.5), source = unit });
                        if (charged && e.alive)
                            b.ApplyStatus(e, "cold", new StatusOpts { duration = N4(G(bb, "cold"), 2.5), source = unit });
                    }
                    KitShared3.FxAt(b, "frostNova", unit, M("charged", charged));
                    return null;
                },
            };

            return M(
                "skills", ALT4(def,
                    ("skchr_gnosis_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def),
                        attack = M("atkScale", N4(G(bb, "atk_scale"), 1.35), "hits", 2.0),
                    }),
                    ("skchr_gnosis_3", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("aspd", N4(G(bb, "attack_speed"))),
                        targeting = new TargetingSpec { maxTargets = Math.Max(1, Math.Floor(N4(G(bb, "max_target"), 2))) },
                        onStart = ctx =>
                        {
                            SetMem(ctx.unit, "hypothermia", new HashSet<int>());
                            KitShared3.FxAt((Battle)ctx.battle, "coldWind", ctx.unit);
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var unit = ctx.unit;
                            if (!(unit.mem.TryGetValue("hypothermia", out var hv) && hv is HashSet<int> H)) return null;
                            foreach (var e in KitShared4.EnemiesOnRange((Battle)ctx.battle, unit))
                            {
                                var f = e.FindBuff("freeze");
                                if (f == null) continue;
                                H.Add(e.id);
                                if (f.timeLeft < ctx.skill.timeLeft)
                                {
                                    f.timeLeft = ctx.skill.timeLeft;
                                    if (f.duration < ctx.skill.timeLeft) f.duration = ctx.skill.timeLeft;
                                }
                            }
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var H = unit.mem.TryGetValue("hypothermia", out var hv) ? hv as HashSet<int> : null;
                            unit.mem["hypothermia"] = null;
                            if (H == null || ctx.reason == "death" || !unit.alive) return null;
                            var list = KitShared4.EnemiesOnRange(b, unit).Where(Frozen).ToList();
                            foreach (var id in H)
                            {
                                var e = b.UnitById(id);
                                if (e != null && e.alive && Frozen(e) && !list.Contains(e)) list.Add(e);
                            }
                            foreach (var e in list)
                            {
                                b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 3),
                                    "arts", true, true, "skill", "shatter"));
                                if (e.alive) b.RemoveStatus(e, "freeze");
                            }
                            KitShared3.FxAt(b, "iceSpike", unit, M("n", (double)list.Count));
                            return null;
                        },
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (S3)
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || !KitShared4.SkillActive(unit)) return;
                            var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, c.profile);
                            foreach (var e in battle.BlockedTargets(unit, c.profile)) if (!cands.Contains(e)) cands.Add(e);
                            if (cands.Count <= 1) return;
                            Targeting.SortEnemyTargets(battle, unit, cands, c.profile != null ? c.profile.priority : null);
                            int n = (int)Math.Max(1, Math.Floor((c.profile != null ? c.profile.maxTargets : 1) + unit.s.maxTargets));
                            c.targets = cands.Where(e => !Frozen(e)).Concat(cands.Where(Frozen)).Take(n).ToList();
                        }, 5, unit);
                    double sp = N4(G(tb, "sp_recovery_per_sec"), 0);
                    if (sp > 0)
                        KitShared4.WhileDeployed(battle, unit, 0.1, () => KitShared4.ToggleBuff(battle, unit, "gnosis:module",
                            KitShared4.EnemiesOnRange(battle, unit).Any(IsEliteEnemy), Mod4("spRecoveryFlat", sp)));
                }),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack && !c.dmg.isSplash
                                && c.target != null && c.target.side == "enemy" && c.target.alive)
                                battle.ApplyStatus(c.target, "cold", new StatusOpts { duration = N4(G(t0, "cold"), 1), source = unit });
                        }, 0, unit);
                        KitShared4.WhileDeployed(battle, unit, 0.1, () =>
                        {
                            foreach (var e in KitShared4.EnemiesOnRange(battle, unit))
                            {
                                var f = e.s.flags;
                                double m = f.TryGetValue("freeze", out var fz) && fz ? N4(G(t0, "damage_scale_freeze"), 1.5)
                                    : f.TryGetValue("cold", out var cd) && cd ? N4(G(t0, "damage_scale_cold"), 1.25) : 0;
                                if (m != 0)
                                    battle.ApplyStrongest(e, "gnosis:fragile", 0.15, m,
                                        v => new Dictionary<string, double>(StringComparer.Ordinal) { ["dmgTakenMul"] = v ?? 0 }, unit);
                            }
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double value = Math.Min(1, Math.Max(0, -N4(G(t1, "one_minus_status_resistance"), -0.5)));
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                        {
                            if (battle.time - unit.deployedAt < N4(G(t1, "interval"), 10) - 1e-9 || !(value > 0)) return;
                            foreach (var a in battle.Allies(unit.ownerId))
                                if (a.kind == "op" && KitShared4.NationOf(a) == "kjerag")
                                    battle.ApplyStatus(a, "resist", new StatusOpts
                                    {
                                        duration = KitShared4.AURA_DUR, value = value, source = unit,
                                    });
                        });
                    })));
        }

        // =============================================================================================================
        // 4_14 莱恩哈特
        static Dictionary<string, object> Lionhd(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            double mr = N4(G(bb, "magic_resistance"), 0);
            var skill = new SkillSpec
            {
                kind = N4(G(G(def, "skill"), "maxCharges"), 1) > 1 ? "charges" : "instant",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    foreach (var e in KitShared4.TargetsInRange(b, unit))
                    {
                        b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 1.7),
                            "arts", true, true, "skill", "burst"));
                        if (e.alive && mr != 0)
                            b.ApplyStrongest(e, "lionhd:res", N4(G(bb, "duration"), 6), mr,
                                v => new Dictionary<string, double>(StringComparer.Ordinal)
                                {
                                    [Math.Abs(mr) < 1 ? "resMul" : "resFlat"] = Math.Abs(mr) < 1 ? Math.Max(0, 1 + mr) : mr,
                                }, unit);
                    }
                    KitShared3.FxAt(b, "explosion", unit);
                    return null;
                },
            };
            if (g != null) skill.targeting = new TargetingSpec { rangeGrid = g };
            return M(
                "skills", ALT4(def,
                    ("skcom_atk_up[3]", () => new SkillSpec { kind = "duration", mods = Mod4("atkPct", N4(G(bb, "atk"))) })),
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared4.WhileDeployed(battle, unit, 0.1, () =>
                    {
                        int n = (int)Math.Min(N4(G(t0, "max_valid_stack_cnt"), 5),
                            KitShared4.TargetsInRange(battle, unit).Count);
                        KitShared4.ToggleBuff(battle, unit, "lionhd:t1", n > 0, Mod4("atkPct", N4(G(t0, "atk"), 0.04) * n));
                    });
                })),
                "install", (Action<Battle, Unit>)((battle, unit) => KitShared4.ApplyModuleRange(battle, unit, def)));
        }

        // =============================================================================================================
        // 4_15 录武官
        static Dictionary<string, object> Reckpr(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var tb = TR4(def);
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    heal = true,
                    mods = Mod4("atkPct", N4(G(bb, "atk"))),
                    onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "knack", ctx.unit); return null; },
                    onHit = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var t = ctx.target;
                        if (t != null && t.alive && t.side == "ally" && t.kind == "op")
                            b.AddBuff(t, M("key", "reckpr:guard:" + ctx.unit.id,
                                "duration", N4(G(bb, "attack@buff_duration"), 10), "visible", true, "source", ctx.unit));
                        return null;
                    },
                },
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("skillStart", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var a = G(c, "unit") as Unit;
                        if (a == null || ReferenceEquals(a, unit) || a.side != "ally" || a.kind != "op") return;
                        if (!unit.alive || !unit.deployed) return;
                        if (!KitShared4.KeySet(unit).Contains(a.tileR * Constants.COLS + a.tileC)) return;
                        if (!battle.rng.Chance(N4(G(t0, "prob"), 1))) return;
                        if (!KitShared4.SkillActive(unit)) unit.skill?.GainSp(N4(G(t0, "sp"), 1), "talent");
                        battle.AddBuff(unit, M("key", "reckpr:t1", "duration", N4(G(t0, "duration"), 8),
                            "mods", Mod4("aspd", N4(G(t0, "attack_speed"), 16)),
                            "maxStacks", Math.Max(1, N4(G(t0, "max_stack_cnt"), 1))));
                    }, 0, unit);
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var t = c.target;
                        if (t == null || t.side != "ally" || !t.alive || !(c.amount > 0) || Damage.IsHpLoss(c.dmg)) return;
                        if (t.FindBuff("reckpr:guard:" + unit.id) == null) return;
                        battle.Heal(unit, t, N4(G(bb, "attack@fixed_heal_value"), 80));
                    }, 0, unit);
                    KitShared4.InstallLowHpHealBonus(battle, unit, tb);
                }));
        }

        // =============================================================================================================
        // 4_16 缄默德克萨斯
        static Dictionary<string, object> Texas2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            var g = G4(G(G(def, "skill"), "rangeGrid")) ?? KitShared.L(
                KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0),
                KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
                KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0));
            bool S1 = SEL4(def, "skchr_texas2_1"), S2 = SEL4(def, "skchr_texas2_2");
            double dur = N4(G(G(def, "skill"), "duration"), S1 ? 11 : S2 ? 8 : 6);

            void CastS1(Battle battle, Unit unit)
            {
                if (!unit.alive || !unit.deployed) return;
                KitShared3.FxAt(battle, "swordRain", unit);
            }
            void CastS2(Battle battle, Unit unit)
            {
                if (!unit.alive || !unit.deployed) return;
                double mr = N4(G(bb, "magic_resistance"), 0);
                foreach (var e in KitShared4.TargetsInGrid(battle, unit, g))
                {
                    battle.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 1.5),
                        "arts", true, true, "skill", "burst"));
                    if (e.alive && mr != 0)
                        battle.ApplyStrongest(e, "texas2:resDown", N4(G(bb, "debuff_duration"), 8), mr,
                            v => new Dictionary<string, double>(StringComparer.Ordinal)
                            {
                                [Math.Abs(mr) < 1 ? "resMul" : "resFlat"] = Math.Abs(mr) < 1 ? Math.Max(0, 1 + mr) : mr,
                            }, unit);
                }
                KitShared3.FxAt(battle, "swordStorm", unit);
            }
            void CastS3(Battle battle, Unit unit)
            {
                if (!unit.alive || !unit.deployed) return;
                foreach (var e in KitShared4.TargetsInGrid(battle, unit, g))
                {
                    for (int i = 0; i < 2 && e.alive; i++)
                        battle.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "appear.atk_scale"), 1.15),
                            "arts", true, true, "skill", "burst"));
                    if (e.alive) battle.ApplyStatus(e, "stun", new StatusOpts { duration = N4(G(bb, "appear.stun"), 1.5), source = unit });
                }
                KitShared3.FxAt(battle, "swordStorm", unit);
                if (unit.mem.TryGetValue("rainTimer", out var rv) && rv is Sched old) old.Cancel();
                SetMem(unit, "rainTimer", battle.Every(Math.Max(0.1, N4(G(bb, "texas2_s_3[sword].interval"), 1)), (b, sched) =>
                {
                    if (!unit.alive || !unit.deployed || unit.skill == null || !unit.skill.active) { sched.Cancel(); return; }
                    var list = KitShared4.TargetsInGrid(b, unit, g);
                    Targeting.SortEnemyTargets(b, unit, list, null);
                    foreach (var e in list.Take(Math.Max(1, (int)Math.Floor(N4(G(bb, "max_target"), 2)))))
                    {
                        b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 0.85),
                            "arts", true, true, "skill", "swordRain"));
                        if (e.alive) b.ApplyStatus(e, "stun", new StatusOpts { duration = N4(G(bb, "stun"), 0.2), source = unit });
                        KitShared3.FxAt(b, "swordRain", e, M("id", (double)e.id));
                    }
                }, unit));
                if (unit.mem.TryGetValue("rainTimer", out var rv2) && rv2 is Sched rt) rt.due -= battle.dt;
            }

            Action<Battle, Unit> cast = S1 ? (Action<Battle, Unit>)CastS1 : S2 ? CastS2 : CastS3;
            var shared = new SkillSpec
            {
                kind = "duration", activateOnDeploy = true, duration = dur, spCost = 0.0, spType = "none", trigger = "NEVER",
                mods = Mod4("atkPct", N4(G(t0, "atk"), 0.2) + (S1 || S2 ? N4(G(bb, "atk")) : 0)),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    if (ctx.reason == "kill" && unit.mem.TryGetValue("texasRecastPending", out var pv) && Json.Truthy(pv))
                    {
                        SetMem(unit, "texasRecastPending", false);
                        return null;
                    }
                    SetMem(unit, "texasCasting", true);
                    cast(b, unit);
                    SetMem(unit, "texasCasting", false);
                    return null;
                },
                onEnd = ctx =>
                {
                    var unit = ctx.unit;
                    if (ctx.reason == "recast" && unit.mem.TryGetValue("texasRecastPending", out var pv) && Json.Truthy(pv)) return null;
                    if (unit.mem.TryGetValue("rainTimer", out var rv) && rv is Sched t) t.Cancel();
                    return null;
                },
            };
            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            if (S1) skills["skchr_texas2_1"] = shared;
            if (S2) skills["skchr_texas2_2"] = shared;

            var kit = M(
                "skill", shared,
                "skills", skills,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            SetMem(unit, "texasKilled", false);
                            SetMem(unit, "texasCasting", false);
                            SetMem(unit, "texasRecastPending", false);
                        }, 0, unit);
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var killer = G(c, "killer") as Unit;
                            var victim = G(c, "victim") as Unit;
                            if (!ReferenceEquals(killer, unit) || !unit.alive || victim == null || victim.side != "enemy") return;
                            if (unit.mem.TryGetValue("texasKilled", out var kv) && Json.Truthy(kv)) return;
                            SetMem(unit, "texasKilled", true);
                            battle.RemoveBuff(unit, "texas2:swordplay");
                            battle.Heal(unit, unit, unit.s.maxHp * N4(G(t0, "hp_ratio"), 1), new HealOpts { self = true });
                            if (unit.mem.TryGetValue("texasCasting", out var cv) && Json.Truthy(cv))
                            {
                                SetMem(unit, "texasRecastPending", true);
                                cast(battle, unit);
                            }
                            else
                            {
                                unit.skill?.End("recast");
                                unit.skill?.Activate("kill", true);
                            }
                        }, 0, unit);
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            if (!(unit.mem.TryGetValue("texasRecastPending", out var pv) && Json.Truthy(pv))) return;
                            unit.skill?.End("recast");
                            unit.skill?.Activate("kill", true);
                        }, -2000, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            if (unit.mem.TryGetValue("texasKilled", out var kv) && Json.Truthy(kv)) return;
                            battle.AddBuff(unit, M("key", "texas2:swordplay",
                                "mods", Mod4("aspd", N4(G(t1, "attack_speed"), 8),
                                    "dmgTakenMul", 1 - N4(G(t1, "damage_resistance"), 0.25))));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (S1)
                    {
                        double sil = N4(G(bb, "attack@silence"), 5);
                        double dotDur = N4(G(bb, "attack@texas2_s_1[dot].duration"), sil);
                        double dot = N4(G(bb, "attack@texas2_s_1[dot].dot_damage"), 260);
                        double dotIv = Math.Max(0.1, N4(G(bb, "attack@texas2_s_1[dot].interval"), 1));
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var e = c.target;
                            if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack) return;
                            if (e == null || e.side != "enemy" || !e.alive || unit.skill == null || !unit.skill.active) return;
                            battle.ApplyStatus(e, "silence", new StatusOpts { duration = sil, source = unit });
                            battle.AddBuff(e, M("key", "texas2:drizzleDot:" + unit.id, "duration", dotDur + 1e-6,
                                "interval", dotIv, "source", unit, "refresh", "extend",
                                "onTick", (BuffHook)((buff, bobj, t) =>
                                {
                                    ((Battle)bobj).DealDamage(unit, t, KitShared.Dmg(dot, "arts", true, true, "skill", "dot"));
                                })));
                        }, 0, unit);
                    }
                    if (S2)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack
                                && c.dmg.type == "phys" && unit.skill != null && unit.skill.active)
                                c.dmg.type = "arts";
                        }, 50, unit);
                    double a = N4(G(tb, "atk"), 0);
                    if (a == 0) return;
                    KitShared4.WhileDeployed(battle, unit, KitShared4.AURA,
                        () => KitShared4.ToggleBuff(battle, unit, "texas2:module", KitShared4.Lonely(battle, unit), Mod4("atkPct", a)));
                }));
            kit["trait"] = S2
                ? (object)M("hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((b, u, info) =>
                    u.skill != null && u.skill.active ? 2 : 1))
                : null;
            return kit;
        }

        // =============================================================================================================
        // 4_17 星熊
        static Dictionary<string, object> Hsguma(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            bool S2 = SEL4(def, "skchr_hsguma_2");
            return M(
                "skills", ALT4(def,
                    ("skchr_hsguma_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("defPct", N4(G(bb, "def")), "atkPct", N4(G(bb, "atk"))),
                    }),
                    ("skchr_hsguma_3", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("atkPct", N4(G(bb, "atk")), "defPct", N4(G(bb, "def"))),
                        targeting = new TargetingSpec { allInRange = true },
                        onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "overclock", ctx.unit); return null; },
                    })),
                "skill", new SkillSpec { kind = "passive", mods = Mod4("defPct", N4(G(bb, "def"))) },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        // 0.4 PRTS 星熊：不限类型的伤害抵挡（含真实伤害）；流失不走伤判。
                        var armor = Buffs.MakeBuff(M("key", "hsguma:armor", "persist", true, "allowDead", true));
                        armor.injury = (BuffInjuryHook)((bf, bo, ev) =>
                        {
                            if (ev.block(N4(G(t0, "prob"), 0.25))) KitShared3.FxAt((Battle)bo, "block", unit);
                        });
                        battle.AddBuff(unit, armor);
                    }),
                    Talent((battle, unit) =>
                    {
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                        {
                            foreach (var a in battle.Allies(unit.ownerId))
                                if ((G(a.def, "profession") as string) == "TANK")
                                    KitShared4.Pulse(battle, a, "hsguma:def", Mod4("defPct", N4(G(t1, "def"), 0.06)));
                        });
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double bd = N4(G(tb, "def"), 0);
                    if (bd != 0)
                        KitShared4.WhileDeployed(battle, unit, 0.1,
                            () => KitShared4.ToggleBuff(battle, unit, "hsguma:module", unit.blocking.Count > 0, Mod4("defPct", bd)));
                    if (!S2) return;
                    // 0.4 PRTS 伤判效果：荆棘（inverse damage）连被闪避/抵挡的那一次也照样观察。
                    var thorns = Buffs.MakeBuff(M("key", "hsguma:thorns", "persist", true, "allowDead", true));
                    thorns.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        var src = ev.source;
                        if (!unit.alive || !KitShared.ByEnemyDamage(ev) || src == null || !src.alive) return;
                        var b2 = (Battle)bo;
                        b2.DealDamage(unit, src, Damage.MakeDamageInfo(M(
                            "amount", unit.s.atk * N4(G(bb, "atk_scale"), 0.65), "type", "phys",
                            "dodgeMode", "ignore", "ignoreSelect", true, "isSkill", true,
                            "tags", KitShared.Tags("counter"))));
                        KitShared3.FxAt(b2, "thorns", unit);
                    });
                    battle.AddBuff(unit, thorns);
                }));
        }

        // =============================================================================================================
        // 4_18 泥岩
        static Dictionary<string, object> Mudrok(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            var g = G4(G(G(def, "skill"), "rangeGrid")) ?? KitShared.L(
                KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0),
                KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
                KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0));
            double sleep = N4(G(bb, "sleep"), 10);
            var skill = new SkillSpec
            {
                kind = "instant",
                targeting = new TargetingSpec { rangeGrid = g, allInRange = true, canHitFly = false },
                attack = M("atkScale", N4(G(bb, "atk_scale"), 1.9), "groundOnly", true,
                    "onHit", (Func<SkillHitCtx, object>)(c =>
                    {
                        if (c.target != null && c.target.alive)
                        {
                            var b = (Battle)c.battle;
                            if (b.rng.Chance(N4(G(bb, "buff_prob"), 0.3)))
                                b.ApplyStatus(c.target, "stun", new StatusOpts { duration = N4(G(bb, "stun"), 0.5), source = c.unit });
                        }
                        return null;
                    })),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    b.Heal(ctx.unit, ctx.unit, ctx.unit.s.maxHp * N4(G(bb, "hp_ratio"), 0.04), new HealOpts { self = true });
                    KitShared3.FxAt(b, "rockslide", ctx.unit);
                    return null;
                },
            };
            return M(
                "skills", ALT4(def,
                    ("skcom_def_up[3]", () => new SkillSpec { kind = "duration", mods = Mod4("defPct", N4(G(bb, "def"))) }),
                    ("skchr_mudrok_3", () => new SkillSpec
                    {
                        kind = "duration",
                        attack = M("hitAllBlocked", true),
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            SetMem(ctx.unit, "mudS3", new Dictionary<string, object> { ["awake"] = false, ["t"] = 0.0 });
                            b.AddBuff(ctx.unit, M("key", "mudrok:dormant", "duration", sleep + 1,
                                "flags", M("invulnerable", true, "disarm", true, "noBlock", true), "visible", true));
                            KitShared3.FxAt(b, "stone", ctx.unit);
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            if (!(unit.mem.TryGetValue("mudS3", out var mv) && mv is Dictionary<string, object> M3)) return null;
                            if (Json.Truthy(G(M3, "awake"))) return null;
                            M3["t"] = N4(G(M3, "t")) + ctx.dt;
                            foreach (var e in KitShared4.TargetsInGrid(b, unit, g))
                                KitShared4.Pulse(b, e, "mudrok:slow:" + unit.id,
                                    Mod4("moveMul", Math.Max(0, 1 + N4(G(bb, "move_speed"), -0.6))));
                            if (N4(G(M3, "t")) + 1e-9 < sleep) return null;
                            M3["awake"] = true;
                            b.RemoveBuff(unit, "mudrok:dormant");
                            foreach (var e in KitShared4.TargetsInGrid(b, unit, g))
                                if (!e.isFlying && e.alive)
                                    b.ApplyStatus(e, "stun", new StatusOpts { duration = N4(G(bb, "stun"), 3), source = unit });
                            b.AddBuff(unit, M("key", "mudrok:awake",
                                "mods", Mod4("atkPct", N4(G(bb, "atk")), "defPct", N4(G(bb, "def")),
                                    "batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time")))));
                            KitShared3.FxAt(b, "rockfall", unit);
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            ctx.unit.mem["mudS3"] = null;
                            b.RemoveBuff(ctx.unit, "mudrok:dormant");
                            b.RemoveBuff(ctx.unit, "mudrok:awake");
                            return null;
                        },
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        void SetLayers(double n)
                        {
                            SetMem(unit, "layers", n);
                            if (n > 0) battle.AddBuff(unit, M("key", "mudrok:layers", "shieldHits", n, "visible", true));
                            else battle.RemoveBuff(unit, "mudrok:layers");
                        }
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            SetLayers(Math.Min(N4(G(t0, "max_times"), 3), N4(G(t0, "times"), 1)));
                            if (unit.mem.TryGetValue("layerTimer", out var lv) && lv is Sched old) old.Cancel();
                            SetMem(unit, "layerTimer", KitShared4.WhileDeployed(battle, unit, N4(G(t0, "interval"), 9), () =>
                            {
                                if (MemN(unit, "layers") < N4(G(t0, "max_times"), 3))
                                    SetLayers(Math.Min(N4(G(t0, "max_times"), 3), MemN(unit, "layers") + N4(G(t0, "times"), 1)));
                            }));
                        }, 0, unit);
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.target, unit) || !unit.alive) return;
                            var buff = unit.FindBuff("mudrok:layers");
                            double left = buff != null ? buff.shieldHits : 0;
                            double broken = MemN(unit, "layers") - left;
                            if (broken <= 0) return;
                            SetMem(unit, "layers", left);
                            battle.Heal(unit, unit, unit.s.maxHp * N4(G(t0, "hp_ratio"), 0.2) * broken, new HealOpts { self = true });
                            KitShared3.FxAt(battle, "shieldBreak", unit);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.target, unit) && KitShared4.EnemyHasTag(c.source, "sarkaz") && c.dmg != null)
                                c.dmg.mul *= 1 - N4(G(t1, "damage_resistance"), 0.3);
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double ds = N4(G(tb, "damage_scale"), 0);
                    if (ds > 0)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.target, unit) && c.source != null && ReferenceEquals(c.source.blockedBy, unit) && c.dmg != null)
                                c.dmg.mul *= ds;
                        }, 0, unit);
                    double ma = N4(G(tb, "atk"), 0), md = N4(G(tb, "def"), 0);
                    if (ma != 0 || md != 0)
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA,
                            () => KitShared4.ToggleBuff(battle, unit, "mudrok:module", KitShared4.Lonely(battle, unit, true),
                                Mod4("atkPct", ma, "defPct", md)));
                }));
        }
    }
}
