// Stronghold.Sim / Kits/Tier4c.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_4_19 … 4_26（tier-4 后半）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 4_19 焰尾
        static Dictionary<string, object> Flamtl(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t1 = TBB4(def, 1);
            var tb = TR4(def);
            double total = Math.Max(0, Math.Floor(N4(G(bb, "value"), 8))), per = N4(G(bb, "cost"), 1);
            double p = N4(G(bb, "prob"), 0.6);
            bool S3 = SEL4(def, "skchr_flamtl_3");
            var g = G4(G(G(def, "skill"), "rangeGrid"));

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("atkPct", N4(G(bb, "atk"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    double raw = ctx.skill.duration / Math.Max(1, total);
                    SetMem(ctx.unit, "flame", M("acc", 0.0, "given", 0.0, "step", KitShared.StepOf("interval", raw, raw)));
                    KitShared3.FxAt(b, "flame", ctx.unit);
                    return null;
                },
                onTick = ctx =>
                {
                    var unit = ctx.unit;
                    if (!(unit.mem.TryGetValue("flame", out var fv) && fv is Dictionary<string, object> F)) return null;
                    F["acc"] = N4(G(F, "acc")) + ctx.dt;
                    int guard = 0;
                    while (N4(G(F, "acc")) + 1e-9 >= N4(G(F, "step")) && N4(G(F, "given")) < total
                           && guard++ < KitShared.STEP_PER_TICK)
                    {
                        F["acc"] = N4(G(F, "acc")) - N4(G(F, "step"));
                        F["given"] = N4(G(F, "given")) + 1;
                        ((Battle)ctx.battle).AddDp(unit.ownerId, per);
                    }
                    return null;
                },
                onEnd = ctx =>
                {
                    var unit = ctx.unit;
                    var F = unit.mem.TryGetValue("flame", out var fv) ? fv as Dictionary<string, object> : null;
                    unit.mem["flame"] = null;
                    if (F != null && ctx.reason == "duration" && N4(G(F, "given")) < total)
                        ((Battle)ctx.battle).AddDp(unit.ownerId, per * (total - N4(G(F, "given"))));
                    return null;
                },
            };
            var smods = Mod4("atkPct", N4(G(bb, "atk")),
                "batPct", Math.Max(-0.9, N4(G(bb, "base_attack_time"), 1) - 1),
                "blockCnt", N4(G(bb, "block_cnt"), 1),
                // 0.4：S3 的 60% 物理/法术闪避改为技能 mods（每条 buff 在伤判位置独立掷骰）。
                "dodgePhys", S3 ? p : 0.0, "dodgeArts", S3 ? p : 0.0);
            skill.mods = smods;

            return M(
                "skills", ALT4(def,
                    ("skchr_flamtl_1", () => new SkillSpec
                    {
                        kind = "instant",
                        trigger = "SP_FULL",
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            b.AddDp(unit.ownerId, N4(G(bb, "cost"), 6));
                            // 0.4：S1「闪避下次物理攻击」挂在伤判上（dodge 不传概率=必定成功，成功即移除该 buff）。
                            var evade = Buffs.MakeBuff(M("key", "flamtl:evade", "visible", true));
                            evade.injury = (BuffInjuryHook)((bf, bo, ev) =>
                            {
                                if (ev.type != "phys" || ev.dmg == null || !ev.dmg.isAttack) return;
                                if (ev.source == null || ev.source.side != "enemy") return;
                                if (ev.dodge(null)) ((Battle)bo).RemoveBuff(unit, bf);
                            });
                            b.AddBuff(unit, evade);
                            KitShared3.FxAt(b, "dp", unit, M("n", N4(G(bb, "cost"), 6)));
                            return null;
                        },
                    }),
                    ("skchr_flamtl_2", () => new SkillSpec
                    {
                        kind = "instant",
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            b.AddDp(unit.ownerId, N4(G(bb, "cost"), 11));
                            var area = g ?? KitShared.L(KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0));
                            var foes = KitShared4.TargetsInGrid(b, unit, area);
                            Targeting.SortEnemyTargets(b, unit, foes, null);
                            foreach (var e in foes.Take(Math.Max(1, (int)Math.Floor(N4(G(bb, "max_target"), 6)))))
                            {
                                for (int i = 0; i < 2 && e.alive; i++)
                                    b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 1.8),
                                        "phys", true, true, "skill", "redPine"));
                                if (e.alive) b.ApplyStatus(e, "stun", new StatusOpts { duration = N4(G(bb, "stun"), 0.5), source = unit });
                            }
                            foreach (var a in b.UnitsInGrid(unit, area, "ally"))
                            {
                                if (a.kind == "device" || !b.AllySelectable(a, unit)) continue;
                                b.AddBuff(a, M("key", "flamtl:redPine", "duration", N4(G(bb, "flamtl_s_2.duration"), 10),
                                    "mods", Mod4("dodgePhys", N4(G(bb, "flamtl_s_2.prob"), 0.4)), "visible", true, "source", unit));
                            }
                            KitShared3.FxAt(b, "aoe", unit);
                            return null;
                        },
                    })),
                "skill", skill,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double ma = N4(G(tb, "atk"), 0), md = N4(G(tb, "def"), 0);
                    if (ma != 0 || md != 0)
                        KitShared4.WhileDeployed(battle, unit, 0.1, () => KitShared4.ToggleBuff(battle, unit, "flamtl:module",
                            unit.blocking.Count > 0, Mod4("atkPct", ma, "defPct", md)));
                }),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("dodge", (ctx, _) =>
                        {
                            var c = (DodgeCtx)ctx;
                            if (ReferenceEquals(c.target, unit)) SetMem(unit, "riposte", true);
                        }, 0, unit);
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            SetMem(unit, "riposte", false);
                            SetMem(unit, "riposteNow", false);
                        }, 0, unit);
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || !(unit.mem.TryGetValue("riposte", out var rv) && Json.Truthy(rv))) return;
                            SetMem(unit, "riposte", false);
                            SetMem(unit, "riposteNow", true);
                            var extra = unit.blocking.Where(e => e.alive && Targeting.CanTargetEnemy(unit, e, c.profile)
                                && !c.targets.Contains(e)).ToList();
                            c.targets = c.targets.Concat(extra).ToList();
                        }, 0, unit);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "attacker"), unit)) return;
                            if (!(unit.mem.TryGetValue("riposteNow", out var rv) && Json.Truthy(rv))) return;
                            SetMem(unit, "riposteNow", false);
                            var targets = G(c, "targets") as List<Unit> ?? new List<Unit>();
                            foreach (var e in targets)
                                if (e.alive)
                                    battle.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * unit.s.atkScaleMul,
                                        "phys", false, true, "riposte"));
                            KitShared3.FxAt(battle, "riposte", unit);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                        {
                            foreach (var a in battle.Allies(unit.ownerId))
                                if (KitShared4.NationOf(a) == "kazimierz")
                                    KitShared4.Pulse(battle, a, "flamtl:dodge", Mod4("dodgePhys", N4(G(t1, "prob"), 0.22)));
                        });
                    })));
        }

        // =============================================================================================================
        // 4_20 远牙
        static readonly List<object> FARTTH_LINE = Enumerable.Range(0, Constants.COLS)
            .Select(i => (object)KitShared.L(0.0, (double)i)).ToList();

        static int FartthTileKey(Unit u) => (int)(Math.Floor(u.y + 0.5) * Constants.COLS + Math.Floor(u.x + 0.5));
        static bool FartthDowned(Unit u)
            => u.bossPool is LocalBossPool bp ? !(bp.hp > 0) : !(u.hp > 0);

        static Dictionary<string, object> Fartth(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            bool S3 = SEL4(def, "skchr_fartth_3");
            double taunt = N4(G(t1, "taunt_level"), -1);

            void SetAllied(Battle battle, Unit unit, List<int> keys)
            {
                string sig = keys != null ? string.Join(",", keys) : "";
                if (sig == ((unit.mem.TryGetValue("alliedSig", out var sv) ? sv as string : null) ?? "")) return;
                SetMem(unit, "alliedSig", sig);
                battle.SetExtraRange(unit, keys);
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("atkPct", N4(G(bb, "atk")), "taunt", N4(G(t1, "taunt_level"), -1)),
                targeting = new TargetingSpec { rangeGrid = FARTTH_LINE },
                onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "featherArrow", ctx.unit); return null; },
            };
            return M(
                "skills", ALT4(def,
                    ("skcom_quickattack[3]", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("atkPct", N4(G(bb, "atk")), "aspd", N4(G(bb, "attack_speed")), "taunt", taunt),
                    }),
                    ("skchr_fartth_3", () => skill),
                    ("skchr_fartth_2", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("aspd", N4(G(bb, "attack_speed")), "taunt", taunt),
                        onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "link", ctx.unit); return null; },
                        onTick = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var keys = new List<int>();
                            foreach (var e in b.enemies)
                                if (e.alive && !e.hidden && e.blockedBy != null && e.blockedBy.side == "ally" && e.blockedBy.alive)
                                    keys.Add(FartthTileKey(e));
                            keys.Sort();
                            SetAllied(b, unit, keys.Count > 0 ? keys : null);
                            return null;
                        },
                        onEnd = ctx => { SetAllied((Battle)ctx.battle, ctx.unit, null); return null; },
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (ReferenceEquals(c.target, unit) && c.amount > 0 && !Damage.IsHpLoss(c.dmg))
                                SetMem(unit, "lastHurt", battle.time);
                        }, 0, unit);
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), unit)) SetMem(unit, "lastHurt", double.NegativeInfinity);
                        }, 0, unit);
                        KitShared4.WhileDeployed(battle, unit, 0.1, () => KitShared4.ToggleBuff(battle, unit, "fartth:focus",
                            battle.time - MemN(unit, "lastHurt", double.NegativeInfinity) >= N4(G(t0, "delay"), 10) - 1e-9,
                            Mod4("atkPct", N4(G(t0, "atk"), 0.15))));
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && KitShared4.SkillActive(unit) && c.dmg != null && c.dmg.type == "phys")
                                c.dmg.canDodge = false;
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (SEL4(def, "skchr_fartth_2"))
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || !KitShared4.SkillActive(unit) || unit.extraRangeKeys == null) return;
                            var own = new HashSet<int>(Targeting.AbsoluteRangeKeys(unit.rangeGrid, unit.tileR, unit.tileC, unit.dir, unit.s.rangeExtend));
                            bool Ok(Unit e) => Body.BodyInRange((IBodyUnit)e, own)
                                || (e.blockedBy != null && e.blockedBy.side == "ally" && e.blockedBy.alive);
                            if (c.targets.All(Ok)) return;
                            var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, c.profile);
                            foreach (var e in battle.BlockedTargets(unit, c.profile)) if (!cands.Contains(e)) cands.Add(e);
                            cands.RemoveAll(e => !Ok(e));
                            Targeting.SortEnemyTargets(battle, unit, cands, c.profile != null ? c.profile.priority : null);
                            c.targets = cands.Take(Math.Max(1, c.targets.Count)).ToList();
                        }, 5, unit);
                    double sp = N4(G(tb, "sp"), 0);
                    if (sp > 0)
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack || c.dmg.isSplash) return;
                            if (c.target == null || c.target.side != "enemy" || !c.target.alive || FartthDowned(c.target)) return;
                            unit.skill?.GainSp(sp, "module");
                        }, 0, unit);
                    double ds = N4(G(tb, "damage_scale"), 0), lo = N4(G(tb, "min_dist"), 1), hi = N4(G(tb, "max_dist"), 4.5);
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack || c.target == null) return;
                        if (S3 && KitShared4.SkillActive(unit) && unit.baseRangeKeys != null
                            && !Body.BodyInRange((IBodyUnit)c.target, new HashSet<int>(unit.baseRangeKeys)))
                            c.dmg.mul *= N4(G(bb, "damage_scale"), 1.25);
                        if (ds > 0)
                        {
                            double d = DetMath.Hypot(c.target.x - unit.x, c.target.y - unit.y);
                            c.dmg.mul *= 1 + ds * Math.Max(0, Math.Min(1, (d - lo) / Math.Max(1e-6, hi - lo)));
                        }
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 4_21 白面鸮
        static Dictionary<string, object> Plosis(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            var skill = new SkillSpec
            {
                kind = "duration",
                heal = true,
                mods = Mod4("batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time"))),
                onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "healField", ctx.unit); return null; },
            };
            if (g != null) skill.targeting = new TargetingSpec { rangeGrid = g };
            return M(
                "skills", ALT4(def,
                    ("skcom_heal_up[3]", () => new SkillSpec
                    {
                        kind = "duration", heal = true, mods = Mod4("atkPct", N4(G(bb, "atk"))),
                    })),
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                    KitShared4.SpAura(battle, unit, N4(G(t0, "sp_recovery_per_sec"), 0.3), a => a.kind != "device"))),
                "install", (Action<Battle, Unit>)((battle, unit) => KitShared4.ApplyModuleRange(battle, unit, def)));
        }

        // =============================================================================================================
        // 4_22 银灰
        static Dictionary<string, object> Svrash(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var tb = TR4(def);
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("defPct", N4(G(bb, "def")), "atkPct", N4(G(bb, "atk"))),
                targeting = new TargetingSpec
                {
                    rangeGrid = g, maxTargets = Math.Max(1, Math.Floor(N4(G(bb, "attack@max_target"), 4))),
                },
                attack = M("projectile", "none", "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => 1)),
                onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "truesilver", ctx.unit); return null; },
                onAttack = ctx => { KitShared3.FxAt((Battle)ctx.battle, "slash", ctx.unit); return null; },
            };
            return M(
                "skills", ALT4(def,
                    ("skchr_svrash_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def),
                        attack = M("atkScale", N4(G(bb, "atk_scale"), 2.05)),
                    }),
                    ("skchr_svrash_2", () =>
                    {
                        var s2 = new SkillSpec
                        {
                            kind = "toggle",
                            mods = Mod4("defPct", N4(G(bb, "def")),
                                "hpRegenRatio", N4(G(bb, "hp_recovery_per_sec_by_max_hp_ratio"))),
                            onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "snow", ctx.unit); return null; },
                        };
                        if (g != null) s2.targeting = new TargetingSpec { rangeGrid = g };
                        return s2;
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.AddBuff(unit, M("key", "svrash:t1", "mods", Mod4("atkPct", N4(G(t0, "atk"), 0.1)),
                            "persist", true, "allowDead", true));
                        var p = battle.GetPlayer(unit.ownerId);
                        if (p == null) return;
                        foreach (var a in p.units)
                            if (a.kind == "op")
                                battle.AddBuff(a, M("key", "svrash:leader",
                                    "mods", Mod4("redeployMul", Math.Max(0, 1 + N4(G(t0, "respawn_time"), -0.1))),
                                    "persist", true, "allowDead", true));
                    }),
                    Talent((battle, unit) =>
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA,
                            () => KitShared4.Reveal(battle, KitShared4.EnemiesOnRange(battle, unit))))),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double moduleArts = N4(G(tb, "atk_scale_m"));
                    if (!(moduleArts > 0)) return;
                    // svrash_e_002_t[atk]：模组更高阶段对精英/首领的来源计算加成（已发布形态为阶段 1，一般 =1）。
                    double eliteScale = N4(G(t0, "atk_scale"), 1);
                    bool EliteOrBoss(Unit t) => t != null && (t.isBoss
                        || (KitShared.Get(t.def, "rank") as string) == "ELITE"
                        || (KitShared.Get(t.def, "rank") as string) == "BOSS");
                    if (eliteScale != 1)
                        battle.On("damageCalculate", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && EliteOrBoss(c.target)) c.dmg.amount *= eliteScale;
                        }, 0, unit);
                    KitShared.LordArtsAddition(battle, unit, (Func<HitCtx, double>)(c =>
                    {
                        // S1 可能在弹丸落地前结束；弹丸保留的技能攻击标记用来识别。
                        bool skillAttack = c.dmg != null && c.dmg.isAttack && c.dmg.isSkill;
                        double skillScale = unit.skill != null && (unit.skill.active || skillAttack)
                            ? N(G(unit.skill.bb, "atk_scale"), 1) : 1;
                        return moduleArts * skillScale * (EliteOrBoss(c.target) ? eliteScale : 1);
                    }));
                }));
        }

        // =============================================================================================================
        // 4_23 百炼嘉维尔
        static Dictionary<string, object> Gvial2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            double dr = Math.Max(0, Math.Min(0.99, N4(G(bb, "damage_resistance"), 0.5)));
            double fin = N4(G(bb, "final_duration"), 20), iv = Math.Max(1.0 / 30, N4(G(bb, "interval"), 0.1));
            bool S3 = SEL4(def, "skchr_gvial2_3");
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("atkPct", N4(G(bb, "atk")), "aspd", N4(G(bb, "attack_speed")), "blockCnt", N4(G(bb, "block_cnt"), 2)),
                onStart = ctx =>
                {
                    SetMem(ctx.unit, "gvialDebt", 0.0);
                    KitShared3.FxAt((Battle)ctx.battle, "jungleSoul", ctx.unit);
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double debt = MemN(unit, "gvialDebt");
                    SetMem(unit, "gvialDebt", 0.0);
                    if (ctx.reason == "death" || !unit.alive || !(debt > 0)) return null;
                    double per = debt * iv / fin;
                    b.AddBuff(unit, M("key", "gvial:bleed", "refresh", "independent", "maxStacks", 10.0,
                        "duration", fin + 1e-6, "interval", iv, "visible", true,
                        "onTick", (BuffHook)((buff, bobj, u) => ((Battle)bobj).LoseHp(u, per))));
                    return null;
                },
            };
            return M(
                "skills", ALT4(def,
                    ("skchr_gvial2_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("atkPct", N4(G(bb, "atk"))),
                        onHit = ctx =>
                        {
                            if (ctx.dealt > 0 && ctx.unit.alive)
                                ((Battle)ctx.battle).Heal(ctx.unit, ctx.unit, ctx.dealt * N4(G(bb, "heal_scale"), 0.3),
                                    new HealOpts { self = true });
                            return null;
                        },
                    }),
                    ("skchr_gvial2_2", (Func<SkillSpec>)(() =>
                    {
                        var s2 = new SkillSpec
                        {
                            kind = "duration",
                            mods = Mod4("atkPct", N4(G(bb, "atk")), "defPct", N4(G(bb, "def"))),
                            attack = M("onEachHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                var target = hc.target;
                                if (target != null && target.alive && target.blockedBy == null)
                                    KitShared4.PullToFront4((Battle)hc.battle, hc.unit, target, N4(G(bb, "attack@force"), 1));
                                return null;
                            })),
                            onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "overload", ctx.unit); return null; },
                        };
                        if (g != null) s2.targeting = new TargetingSpec { rangeGrid = g };
                        return s2;
                    }))),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        KitShared4.WhileDeployed(battle, unit, 0.1, () =>
                        {
                            double extra = Math.Max(0, unit.blocking.Count - 1);
                            KitShared4.ToggleBuff(battle, unit, "gvial:t1", true, Mod4(
                                "atkPct", N4(G(t0, "atk"), 0.1) + N4(G(t0, "atk_add"), 0.04) * extra,
                                "defPct", N4(G(t0, "def"), 0.1) + N4(G(t0, "def_add"), 0.04) * extra));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (!ReferenceEquals(c.target, unit)) return;
                            c.amount *= unit.hpRatio < N4(G(t1, "hp_ratio"), 0.5)
                                ? N4(G(t1, "heal_scale_2"), 1.4) : N4(G(t1, "heal_scale_1"), 1.2);
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double s = N4(G(tb, "atk_scale"), 0);
                    if (s > 0)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack
                                && ReferenceEquals(c.target.blockedBy, unit)) c.dmg.mul *= s;
                        }, 0, unit);
                    double yr = N4(G(tb, "hp_ratio"), 0), yd = N4(G(tb, "damage_resistance"), 0);
                    if (yr > 0 && yd > 0)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.target, unit) && c.dmg != null && c.dmg.type == "phys" && unit.hpRatio > yr)
                                c.dmg.mul *= 1 - yd;
                        }, 0, unit);
                    if (!S3) return;
                    var deferred = new HashSet<DamageInfo>();
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || !KitShared4.SkillActive(unit)) return;
                        c.dmg.mul *= 1 - dr;
                        deferred.Add(c.dmg);
                    }, -5, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || c.dmg == null || !deferred.Remove(c.dmg)) return;
                        if (c.amount > 0) SetMem(unit, "gvialDebt", MemN(unit, "gvialDebt") + c.amount * dr / (1 - dr));
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 4_24 卡涅利安
        const int BILLRO_S3_RAMP = 20;
        const string BILLRO_MARK = "billro:mark";
        const int BILLRO_MARK_MAX = 5;

        static bool BillroCharged(SkillRuntime skill)
            => skill.maxCharges > 1 && skill.charges + 1 >= skill.maxCharges;

        static Dictionary<string, object> Billro(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var mb = KitShared4.ModuleBb4(def);
            var tb = TR4(def);
            double keepDef = N4(G(tb, "billro_e_002[buff].def"), 0), keepRes = N4(G(tb, "billro_e_002[buff].magic_resistance"), 0);
            bool S1 = SEL4(def, "skchr_billro_1"), S2 = SEL4(def, "skchr_billro_2"), S3 = SEL4(def, "skchr_billro_3");
            var g = G4(G(G(def, "skill"), "rangeGrid"));

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    bool charged = BillroCharged(ctx.skill);
                    SetMem(ctx.unit, "billroCharged", charged);
                    if (charged)
                        b.AddBuff(ctx.unit, M("key", "billro:charged", "mods", Mod4("atkPct", N4(G(bb, "atk"), 0.1))));
                    KitShared3.FxAt(b, charged ? "sandChainsCharged" : "sandChains", ctx.unit, M("charged", charged));
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    SetMem(ctx.unit, "billroCharged", false);
                    b.RemoveBuff(ctx.unit, "billro:charged");
                    return null;
                },
            };

            var skills = ALT4(def,
                ("skchr_billro_2", () => skill),
                ("skchr_billro_1", () => new SkillSpec
                {
                    kind = "duration",
                    allyTargets = false,
                    mods = Mod4("atkPct", N4(G(bb, "atk")), "defPct", N4(G(bb, "def"))),
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        SetMem(ctx.unit, "billroCharged", BillroCharged(ctx.skill));
                        if (ctx.unit.mem.TryGetValue("billroCharged", out var cv) && Json.Truthy(cv))
                            b.AddBuff(ctx.unit, M("key", "billro:s1guard",
                                "mods", Mod4("defPct", ctx.unit.profile != null ? (ctx.unit.profile.guardDef ?? 2) : 2,
                                    "resFlat", ctx.unit.profile != null ? (ctx.unit.profile.guardRes ?? 20) : 20)));
                        KitShared3.FxAt(b, "shell", ctx.unit, M("charged",
                            (ctx.unit.mem.TryGetValue("billroCharged", out var cv2) && Json.Truthy(cv2))));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        SetMem(ctx.unit, "billroCharged", false);
                        b.RemoveBuff(ctx.unit, "billro:s1guard");
                        return null;
                    },
                }),
                ("skchr_billro_3", () =>
                {
                    var s3 = new SkillSpec
                    {
                        kind = "duration",
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            SetMem(ctx.unit, "billroCharged", BillroCharged(ctx.skill));
                            SetMem(ctx.unit, "billroRamp", 0.0);
                            SetMem(ctx.unit, "billroMarked", new HashSet<int>());
                            b.AddBuff(ctx.unit, M("key", "billro:s3atk", "mods", Mod4("atkPct", 0.0)));
                            KitShared3.FxAt(b, "devour", ctx.unit, M("charged",
                                (ctx.unit.mem.TryGetValue("billroCharged", out var cv) && Json.Truthy(cv))));
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var unit = ctx.unit;
                            SetMem(unit, "billroRamp", MemN(unit, "billroRamp") + ctx.dt);
                            double steps = Math.Min(BILLRO_S3_RAMP, Math.Floor(MemN(unit, "billroRamp") + 1e-9));
                            var buff = unit.FindBuff("billro:s3atk");
                            double want = N4(G(bb, "atk")) * steps / BILLRO_S3_RAMP;
                            if (buff != null && (buff.mods == null || !buff.mods.TryGetValue("atkPct", out var cur) || cur != want))
                            {
                                buff.mods = new Dictionary<string, double>(StringComparer.Ordinal) { ["atkPct"] = want };
                                unit.MarkDirty();
                            }
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            b.RemoveBuff(unit, "billro:s3atk");
                            var marked = unit.mem.TryGetValue("billroMarked", out var mv) ? mv as HashSet<int> : null;
                            if (marked != null)
                                foreach (var id in marked)
                                {
                                    var e = b.UnitById(id);
                                    var buff = e != null ? e.FindBuff(BILLRO_MARK) : null;
                                    if (buff != null && ReferenceEquals(buff.source, unit)) b.RemoveBuff(e, BILLRO_MARK);
                                }
                            unit.mem["billroMarked"] = null;
                            SetMem(unit, "billroCharged", false);
                            return null;
                        },
                    };
                    if (g != null) s3.targeting = new TargetingSpec { rangeGrid = g };
                    return s3;
                }));

            var kit = M(
                "trait", S1
                    ? (object)M("canAttack", (Func<IAiBattle, Unit, bool>)((battle, u) =>
                        !(KitShared4.SkillActive(u) && u.mem.TryGetValue("billroCharged", out var cv) && Json.Truthy(cv))))
                    : null,
                "skills", skills,
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            var sk = G(c, "skill") as SkillRuntime;
                            bool charged = sk != null && BillroCharged(sk);
                            battle.Heal(unit, unit, unit.s.maxHp * (charged
                                ? N4(G(t0, "billro_t_1[enhance].heal_scale"), 0.8)
                                : N4(G(t0, "heal_scale"), 0.4)), new HealOpts { self = true });
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        KitShared4.WhileDeployed(battle, unit, 0.1, () => KitShared4.ToggleBuff(battle, unit, "billro:t2",
                            unit.skill != null && unit.skill.charges >= 1 && !KitShared4.SkillActive(unit),
                            Mod4("spRecoveryFlat", N4(G(t1, "sp_recovery_per_sec"), 0.6))));
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (keepDef != 0 || keepRes != 0)
                    {
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            if (S1 && unit.mem.TryGetValue("billroCharged", out var cv) && Json.Truthy(cv)) return;
                            battle.AddBuff(unit, M("key", "billro:keep", "mods", Mod4("defPct", keepDef, "resFlat", keepRes)));
                        }, 0, unit);
                        battle.On("skillEnd", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), unit)) battle.RemoveBuff(unit, "billro:keep");
                        }, 0, unit);
                    }
                    double perMod = N4(G(mb, "damage_scale"), 0), cap = N4(G(mb, "max_valid_stack_cnt"), 5);
                    if (perMod > 0)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.target == null || c.target.side != "enemy") return;
                            int n = (int)Math.Min(cap, KitShared4.EnemiesOnRange(battle, unit).Count);
                            if (n > 0) c.dmg.mul *= 1 + perMod * n;
                        }, 0, unit);
                    if (S3)
                    {
                        double markPer = N4(G(bb, "attack@damage_scale"), 0.2);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var e = c.target;
                            if (!ReferenceEquals(c.source, unit) || e == null || e.side != "enemy") return;
                            var m = e.FindBuff(BILLRO_MARK);
                            if (c.dmg != null && c.dmg.isAttack && KitShared4.SkillActive(unit)
                                && unit.mem.TryGetValue("billroCharged", out var cv) && Json.Truthy(cv))
                            {
                                if (m != null)
                                    battle.AddBuff(e, M("key", BILLRO_MARK, "refresh", "stack",
                                        "maxStacks", (double)BILLRO_MARK_MAX, "duration", m.timeLeft));
                                else
                                {
                                    m = battle.AddBuff(e, M("key", BILLRO_MARK, "refresh", "stack",
                                        "maxStacks", (double)BILLRO_MARK_MAX,
                                        "duration", Math.Max(0.1, (unit.skill != null ? unit.skill.timeLeft : 0) + 0.1),
                                        "source", unit, "visible", true));
                                    if (m != null)
                                        (unit.mem.TryGetValue("billroMarked", out var mv) ? mv as HashSet<int> : null)?.Add(e.id);
                                }
                            }
                            if (m != null && ReferenceEquals(m.source, unit))
                                c.dmg.mul *= 1 + markPer * (m.stacks > 0 ? m.stacks : 1);
                        }, 0, unit);
                    }
                    if (!S2) return;
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var e = c.target;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack) return;
                        if (e == null || e.side != "enemy" || !e.alive || !KitShared4.SkillActive(unit)) return;
                        if (unit.mem.TryGetValue("billroCharged", out var cv) && Json.Truthy(cv))
                            battle.ApplyStatus(e, "bind", new StatusOpts { duration = N4(G(bb, "attack@root"), 0.3), source = unit });
                        else
                            battle.ApplyStatus(e, "sluggish", new StatusOpts { duration = N4(G(bb, "attack@sluggish"), 0.3), source = unit });
                    }, 0, unit);
                }));
            return kit;
        }

        // =============================================================================================================
        // 4_25 魔王
        static void Inspire(Battle battle, Unit target, double val, Unit src, string stat = "atk")
        {
            if (!(val > 0) || target == null || !target.alive) return;
            if (target.mem.TryGetValue("noInspire", out var ni) && Json.Truthy(ni)) return;
            string key = stat == "hp" ? "inspire:hp" : "inspire";
            var cur = target.FindBuff(key);
            if (cur != null && cur.data != null
                && !Equals(G(cur.data, "src"), (double)src.id)
                && N4(G(cur.data, "val")) > val && cur.timeLeft > 1e-6) return;
            var agg = Buffs.AggregateMods(target.buffs.Where(b => b.key != key).ToList());
            double f = stat == "hp"
                ? Math.Max(0, 1 + (agg.add.TryGetValue("hpPct", out var hp) ? hp : 0)) * (agg.mul.TryGetValue("hpMul", out var hm) ? hm : 1)
                : Math.Max(0, 1 + (agg.add.TryGetValue("atkPct", out var atk) ? atk : 0)) * (agg.mul.TryGetValue("atkMul", out var am) ? am : 1);
            double flat = f > 1e-6 ? val / f : val;
            battle.AddBuff(target, M("key", key,
                "mods", stat == "hp" ? Mod4("hpFlat", flat) : Mod4("atkFlat", flat),
                "duration", KitShared4.AURA_DUR, "source", src, "visible", true,
                "data", M("src", (double)src.id, "val", val)));
        }

        static Dictionary<string, object> Cetsyr(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var mb = KitShared4.ModuleBb4(def);
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            double redistIv = Math.Max(0.5, N4(G(bb, "attack@cetsyr_s_3[cal_hp_ratio].interval"), 2));
            bool S1 = SEL4(def, "skchr_cetsyr_1"), S2 = SEL4(def, "skchr_cetsyr_2"), S3 = SEL4(def, "skchr_cetsyr_3");
            double baseCnt = Math.Max(0, Math.Floor(N4(G(t0, "cnt"), 3)));
            const double MOTE_GAP = 0.5;

            void SetTrait(Unit unit, object v)
            {
                if (!unit.mem.ContainsKey("bardBase")) SetMem(unit, "bardBase", unit.profile.auraRatio);
                unit.profile.auraRatio = N4(v, MemN(unit, "bardBase"));
            }
            void ResetTrait(Unit unit)
            {
                if (unit.mem.ContainsKey("bardBase")) unit.profile.auraRatio = MemN(unit, "bardBase");
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                onStart = ctx =>
                {
                    SetTrait(ctx.unit, G(bb, "attack@atk_to_hp_recovery_ratio"));
                    SetMem(ctx.unit, "redist", 0.0);
                    KitShared3.FxAt((Battle)ctx.battle, "reweave", ctx.unit);
                    return null;
                },
                onTick = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var others = b.AlliesInGrid(unit).Where(a => !ReferenceEquals(a, unit)).ToList();
                    foreach (var a in others)
                        Inspire(b, a, unit.s.maxHp * N4(G(bb, "max_hp"), 0.65), unit, "hp");
                    SetMem(unit, "redist", MemN(unit, "redist") + ctx.dt);
                    if (MemN(unit, "redist") + 1e-9 < redistIv) return null;
                    SetMem(unit, "redist", MemN(unit, "redist") - redistIv);
                    var pool = b.AlliesInGrid(unit).Where(a =>
                        !((a.s.flags.TryGetValue("noHeal", out var nh) && nh) || (a.profile != null && a.profile.noHeal)) || ReferenceEquals(a, unit)).ToList();
                    double hp = 0, max = 0;
                    foreach (var a in pool) { hp += a.hp; max += a.s.maxHp; }
                    if (!(max > 0) || pool.Count < 2) return null;
                    double ratio = Math.Min(1, hp / max);
                    foreach (var a in pool) a.hp = Math.Max(1, Math.Min(a.s.maxHp, a.s.maxHp * ratio));
                    KitShared3.FxAt(b, "redistribute", unit, M("ratio", Math.Floor(ratio * 1000 + 0.5) / 1000));
                    return null;
                },
                onEnd = ctx => { ResetTrait(ctx.unit); return null; },
            };
            if (g != null) skill.targeting = new TargetingSpec { rangeGrid = g };

            return M(
                "skills", ALT4(def,
                    ("skchr_cetsyr_1", () => new SkillSpec
                    {
                        kind = "toggle",
                        trigger = "SP_FULL",
                        onStart = ctx =>
                        {
                            SetTrait(ctx.unit, G(bb, "attack@atk_to_hp_recovery_ratio"));
                            KitShared3.FxAt((Battle)ctx.battle, "mote", ctx.unit);
                            return null;
                        },
                        onEnd = ctx => { ResetTrait(ctx.unit); return null; },
                    }),
                    ("skchr_cetsyr_2", () => new SkillSpec
                    {
                        kind = "duration",
                        onStart = ctx =>
                        {
                            var unit = ctx.unit;
                            var motes = new List<double>();
                            for (int i = 0; i < baseCnt + 3; i++) motes.Add(double.NegativeInfinity);
                            SetMem(unit, "motes", motes);
                            SetMem(unit, "moteHit", new Dictionary<int, double>());
                            KitShared3.FxAt((Battle)ctx.battle, "reweave", unit, M("n", (double)motes.Count));
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            foreach (var a in b.AlliesInGrid(unit))
                                if (!ReferenceEquals(a, unit))
                                    Inspire(b, a, unit.s.atk * N4(G(bb, "attack@atk"), 0.65), unit);
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var unit = ctx.unit;
                            var motes = unit.mem.TryGetValue("motes", out var mv) ? mv as List<double> : null;
                            if (motes != null)
                                SetMem(unit, "motes", motes.OrderBy(x => x).Take((int)baseCnt).ToList());
                            unit.mem["moteHit"] = null;
                            return null;
                        },
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        var motes = new List<double>();
                        for (int i = 0; i < baseCnt; i++) motes.Add(double.NegativeInfinity);
                        SetMem(unit, "motes", motes);
                        SetMem(unit, "noInspire", true);
                        // 0.4：客户端看的「微尘」环（snapshot.js moteView）—— 现在有几枚、S2 的宽半径是否开着（显示用）。
                        unit.moteRing = () =>
                        {
                            double n = 0;
                            if (unit.mem.TryGetValue("motes", out var mr) && mr is List<double> ml)
                                foreach (var t in ml) if (t <= battle.time + 1e-9) n++;
                            return new[] { n, S2 && KitShared4.SkillActive(unit) ? 1.0 : 0.0 };
                        };
                        double Cooldown() => S1 && KitShared4.SkillActive(unit)
                            ? N4(G(bb, "talent_cool_down"), 3) : N4(G(t0, "cooldown"), 6);
                        bool TakeMote()
                        {
                            var list = unit.mem.TryGetValue("motes", out var mv) ? mv as List<double> : null;
                            if (list == null) return false;
                            int i = list.FindIndex(t => t <= battle.time + 1e-9);
                            if (i < 0) return false;
                            list[i] = battle.time + Cooldown();
                            return true;
                        }
                        KitShared4.WhileDeployed(battle, unit, 0.25, () =>
                        {
                            if (S2 && KitShared4.SkillActive(unit))
                            {
                                if (!(unit.mem.TryGetValue("moteHit", out var hv) && hv is Dictionary<int, double> hitAt))
                                {
                                    hitAt = new Dictionary<int, double>();
                                    SetMem(unit, "moteHit", hitAt);
                                }
                                var foes = battle.FoesInRadius(unit.x, unit.y, N4(G(bb, "outside_radius"), 2))
                                    .Where(e => Targeting.CanTargetEnemy(unit, e, new UnitProfile { canHitFly = true }))
                                    .OrderBy(e => e.id).ToList();
                                foreach (var e in foes)
                                {
                                    if ((hitAt.TryGetValue(e.id, out var last) ? last : double.NegativeInfinity) > battle.time + 1e-9) continue;
                                    if (!TakeMote()) break;
                                    hitAt[e.id] = battle.time + MOTE_GAP;
                                    battle.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 2.2),
                                        "true", true, true, "skill", "mote"));
                                    if (e.alive) battle.ApplyStatus(e, "bind", new StatusOpts { duration = N4(G(bb, "unmoveable_duration"), 3), source = unit });
                                    KitShared3.FxAt(battle, "mote", e, M("id", (double)e.id));
                                }
                                return;
                            }
                            bool keep = S3 && KitShared4.SkillActive(unit);
                            foreach (var a in battle.AlliesInRadius(unit.x, unit.y, N4(G(t0, "range_radius"), 1.15), unit.ownerId))
                            {
                                if (ReferenceEquals(a, unit) || a.kind != "op" || a.FindBuff("cetsyr:mote:" + unit.id) != null) continue;
                                if (!keep && !TakeMote()) break;
                                battle.AddBuff(a, M("key", "cetsyr:mote:" + unit.id,
                                    "duration", N4(G(t0, "talent_duration"), 6), "visible", true, "source", unit));
                                KitShared3.FxAt(battle, "mote", a, M("id", (double)a.id));
                            }
                        });
                        battle.On("bardRegen", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var target = G(c, "target") as Unit;
                            if (!ReferenceEquals(G(c, "unit"), unit) || target == null) return;
                            if (target.FindBuff("cetsyr:mote:" + unit.id) != null)
                                c["value"] = N4(G(c, "value")) * N4(G(t0, "attack@trait_mul"), 1.5);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (c.target != null && c.target.side == "ally" && Equals(c.target.ownerId, unit.ownerId)
                                && KitShared4.EnemyHasTag(c.source, "sarkaz") && c.dmg != null)
                                c.dmg.mul *= 1 - N4(G(t1, "damage_resistance"), 0.1);
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double a = N4(G(mb, "atk"), 0), cnt = N4(G(mb, "cnt"), 2);
                    if (!(a > 0)) return;
                    KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                    {
                        var set = new HashSet<int>(unit.baseRangeKeys ?? new List<int>());
                        int n = battle.Allies(unit.ownerId).Count(o => !ReferenceEquals(o, unit) && o.kind == "op"
                            && set.Contains(o.tileR * Constants.COLS + o.tileC));
                        KitShared4.ToggleBuff(battle, unit, "cetsyr:module", n >= cnt, Mod4("atkPct", a));
                    });
                }));
        }

        // =============================================================================================================
        // 4_26 华法琳
        static Dictionary<string, object> Bldsk(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var tb = TR4(def);
            bool S1 = SEL4(def, "skchr_bldsk_1");

            void Plasma(Battle battle, Unit unit, Unit a)
                => battle.AddBuff(a, M("key", "bldsk:plasma", "duration", N4(G(bb, "duration"), 15) + 1e-6,
                    "interval", Math.Max(0.1, N4(G(bb, "interval"), 1)), "mods", Mod4("atkPct", N4(G(bb, "atk"))),
                    "visible", true, "source", unit,
                    "onTick", (BuffHook)((buff, bobj, t) =>
                        ((Battle)bobj).LoseHp(t, t.s.maxHp * N4(G(bb, "hp_ratio"), 0.03),
                            new LoseHpOpts { tags = new List<string> { "skill", "plasma" } }))));

            return M(
                "skills", ALT4(def,
                    ("skchr_bldsk_2", () => new SkillSpec
                    {
                        kind = "instant",
                        heal = true,
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            Plasma(b, unit, unit);
                            var pick = b.rng.Pick(b.AlliesInGrid(unit).Where(a => !ReferenceEquals(a, unit)).ToList());
                            if (pick != null) Plasma(b, unit, pick);
                            KitShared3.FxAt(b, "bloodBattle", unit, M("target", pick != null ? (double)pick.id : null));
                            return null;
                        },
                    })),
                "skill", new SkillSpec
                {
                    kind = N4(G(G(def, "skill"), "maxCharges"), 1) > 1 ? "charges" : "instant",
                    heal = true,
                    trigger = new TriggerSpec { rule = "CUSTOM_RANGE", grid = new List<object>() },
                },
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var e = G(c, "unit") as Unit;
                        if ((G(c, "reason") as string) != "killed" || e == null || e.side != "enemy") return;
                        if (!unit.alive || !unit.deployed || !Body.BodyInRange((IBodyUnit)e, KitShared4.KeySet(unit))) return;
                        unit.skill?.GainSp(N4(G(t0, "bldsk_t_1[self].sp"), 2), "talent");
                        var pick = battle.rng.Pick(battle.AlliesInGrid(unit)
                            .Where(a => !ReferenceEquals(a, unit) && a.skill != null && !a.skill.noSkill
                                        && a.skill.kind != "passive" && !(a.skill.active && a.skill.isTimed)).ToList());
                        if (pick == null) return;
                        pick.skill.GainSp(N4(G(t0, "bldsk_t_1[rand].sp"), 2), "talent");
                        KitShared3.FxAt(battle, "spGift", pick, M("id", (double)pick.id));
                    }, 0, unit);
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    KitShared4.InstallLowHpHealBonus(battle, unit, tb, true);
                    if (!S1) return;
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        var t = c.targets.Count > 0 ? c.targets[0] : null;
                        var sk = unit.skill;
                        if (t == null || t.side != "ally" || t.hpRatio >= 0.5 || sk == null || !sk.ready) return;
                        if (unit.s.flags.TryGetValue("silence", out var sil) && sil) return;
                        if (sk.Activate("DEFAULT")) SetMem(unit, "bandage", t);
                    }, 5, unit);
                    battle.On("attack", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "attacker"), unit)) return;
                        var t = unit.mem.TryGetValue("bandage", out var bv) ? bv as Unit : null;
                        if (t == null) return;
                        unit.mem["bandage"] = null;
                        SetMem(unit, "skipSp", true);
                        if (t.alive)
                        {
                            battle.Heal(unit, t, t.s.maxHp * N4(G(bb, "hp_ratio"), 0.15));
                            KitShared3.FxAt(battle, "bandage", t, M("id", (double)t.id));
                        }
                    }, 0, unit);
                    battle.On("spGain", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit) || (G(c, "reason") as string) != "attack") return;
                        if (unit.mem.TryGetValue("skipSp", out var sv) && Json.Truthy(sv))
                        {
                            SetMem(unit, "skipSp", false);
                            c["amount"] = 0.0;
                        }
                    }, 0, unit);
                }));
        }
    }
}
