// Stronghold.Sim / Kits/Tier4a.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_4_01 … 4_09（tier-4 前半）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static double N4(object v, double d = 0) => KitShared4.Num(v, d);
        static Dictionary<string, object> TBB4(Dictionary<string, object> def, int i) => KitShared4.Tbb(def, i);
        static Dictionary<string, object> TR4(Dictionary<string, object> def) => TB3(def);
        static Dictionary<string, object> ALT4(Dictionary<string, object> def, params (string id, Func<SkillSpec> build)[] builders)
            => KitShared4.Alt(def, builders);
        static bool SEL4(Dictionary<string, object> def, string id) => KitShared4.IsSel(def, id);
        static List<object> G4(object g) => KitShared4.Grid4(g);
        static Dictionary<string, object> Mod4(params object[] kv) => KitShared.M(kv);

        // =============================================================================================================
        // 4_01 信仰搅拌机
        static bool ModuleIs(Dictionary<string, object> def, string id)
            => Json.Truthy(G(G(G(def, "raw"), "module"), "active")) && (G(G(G(def, "raw"), "module"), "id") as string) == id;

        static Dictionary<string, object> Rmixer(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            int counterMax = (int)Math.Max(1, Math.Floor(N4(G(bb, "attack@max_target"), 3)));
            double counterRatio = N4(G(bb, "base_attack_time"), 0.6);
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            bool S2 = SEL4(def, "skchr_rmixer_2"), S3 = SEL4(def, "skchr_rmixer_3");

            var skill = new SkillSpec
            {
                kind = "ammo",
                ammo = N4(G(bb, "attack@trigger_time"), 30),
                mods = Mod4("hpPct", N4(G(bb, "max_hp")), "atkPct", N4(G(bb, "atk")), "defPct", N4(G(bb, "def"))),
                attack = Mod4("noAttack", true),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    SetMem(unit, "counterReady", double.NegativeInfinity);
                    // 0.4：S3 反击挂在技能作用域的 observeInjury（任何非流失/非元素伤害都可触发，无需目标）。
                    var cb = Buffs.MakeBuff(M("key", "rmixer:counter", "tags", KitShared.Tags("skill")));
                    cb.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        var b2 = (Battle)bo;
                        var d = ev.dmg;
                        if (!S3 || unit.canAct == false || (unit.s.flags.TryGetValue("disarm", out var dis) && dis)
                            || !KitShared4.SkillActive(unit) || d == null || ev.type == "element") return;
                        if (Damage.IsHpLoss(d)) return;
                        if (b2.time < MemN(unit, "counterReady", double.NegativeInfinity) - 1e-9) return;
                        var list = KitShared4.TargetsInRange(b2, unit);
                        int i = ev.source != null ? list.IndexOf(ev.source) : -1;
                        if (i > 0) { var src = list[i]; list.RemoveAt(i); list.Insert(0, src); }
                        var targets = list.Take(counterMax).ToList();
                        SetMem(unit, "counterReady", b2.time + unit.s.interval * counterRatio);
                        SetMem(unit, "inCounter", true);
                        try
                        {
                            if (targets.Count > 0) b2.ForceAttack(unit, targets);
                            else { unit.stats.attacks++; if (unit.skill != null) unit.skill.OnAttackPerformed(new List<Unit>(), true); }
                        }
                        finally { SetMem(unit, "inCounter", false); }
                        KitShared3.FxAt(b2, "counter", unit, M("n", (double)targets.Count));
                    });
                    b.AddBuff(unit, cb);
                    foreach (var a in b.Allies(unit.ownerId))
                    {
                        if (ReferenceEquals(a, unit) || a.kind != "op" || KitShared4.NationOf(a) != "laterano") continue;
                        if (a.skill != null && a.skill.active && a.skill.kind == "ammo")
                        {
                            double n = N4(G(bb, "ammo"), 0);
                            a.skill.AddAmmo(n);
                            KitShared3.FxAt(b, "reload", a, M("id", (double)a.id, "n", n));
                        }
                    }
                    KitShared3.FxAt(b, "sermon", unit);
                    return null;
                },
                onEnd = ctx =>
                {
                    ((Battle)ctx.battle).RemoveBuff(ctx.unit, "rmixer:counter");
                    return null;
                },
            };
            if (g != null) skill.targeting = new TargetingSpec { rangeGrid = g, noRangeExtend = true };

            return M(
                "skills", ALT4(def,
                    ("skchr_rmixer_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def),
                        attack = M("atkScale", N4(G(bb, "atk_scale"), 1.3), "hits", 3.0,
                            "onHit", (Func<SkillHitCtx, object>)(c =>
                            {
                                var b = (Battle)c.battle;
                                double n = N4(G(bb, "charge"), 1);
                                var cand = b.AlliesInRadius(c.unit.x, c.unit.y, 1.5, c.unit.ownerId)
                                    .Where(a => !ReferenceEquals(a, c.unit) && a.kind == "op"
                                        && KitShared4.NationOf(a) == "laterano" && a.skill != null
                                        && a.skill.active && a.skill.kind == "ammo")
                                    .OrderByDescending(a => a.deploySeq).ThenBy(a => a.id).ToList();
                                if (cand.Count == 0 || !(n > 0)) return null;
                                cand[0].skill.AddAmmo(n);
                                KitShared3.FxAt(b, "reload", cand[0], M("id", (double)cand[0].id, "n", n));
                                return null;
                            })),
                    }),
                    ("skchr_rmixer_2", () => new SkillSpec
                    {
                        kind = "ammo",
                        ammo = N4(G(bb, "attack@trigger_time"), 42),
                        mods = Mod4("atkPct", N4(G(bb, "atk")), "defPct", N4(G(bb, "def"))),
                        onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "overload", ctx.unit); return null; },
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damageApplied", (ctx, _) =>
                        {
                            var c = (DamageAppliedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || !unit.alive || c.target == null
                                || c.target.side != "enemy" || !(c.amount > 0)) return;
                            battle.AddBuff(unit, M("key", "rmixer:t1", "duration", N4(G(t0, "duration"), 10),
                                "refresh", "stack", "maxStacks", Math.Max(1, N4(G(t0, "max_stack_cnt"), 3)),
                                "mods", Mod4("defFlat", N4(G(t0, "def")), "aspd", N4(G(t0, "attack_speed")))));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double Since()
                            => Math.Max(unit.deployedAt, Math.Max(MemN(unit, "lastActiveAtk", double.NegativeInfinity),
                                MemN(unit, "shieldLostAt", double.NegativeInfinity)));
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "attacker"), unit) && !(unit.mem.TryGetValue("inCounter", out var ic) && Json.Truthy(ic)))
                                SetMem(unit, "lastActiveAtk", battle.time);
                        }, 0, unit);
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            SetMem(unit, "lastActiveAtk", double.NegativeInfinity);
                            SetMem(unit, "shieldLostAt", double.NegativeInfinity);
                        }, 0, unit);
                        KitShared4.WhileDeployed(battle, unit, 0.1, () =>
                        {
                            if (unit.FindBuff("rmixer:shield") != null
                                || battle.time - Since() < N4(G(t1, "interval"), 8) - 1e-9) return;
                            battle.AddBuff(unit, M("key", "rmixer:shield",
                                "shield", unit.s.maxHp * N4(G(t1, "shield"), 0.15), "visible", true,
                                "onRemove", (BuffHook)((buff, bobj, u) =>
                                {
                                    SetMem(unit, "shieldLostAt", ((Battle)bobj).time);
                                })));
                            KitShared3.FxAt(battle, "shield", unit);
                        });
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (S2)
                    {
                        double cost = Math.Max(1, Math.Floor(N4(G(bb, "ammo_cost"), 30)));
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.target, unit))
                                SetMem(unit, "rmixerPre", M("dmg", c.dmg, "hp", unit.hp));
                        }, -100, unit);
                        battle.On("fatal", (ctx, _) =>
                        {
                            var c = (FatalCtx)ctx;
                            var sk = unit.skill;
                            if (!ReferenceEquals(c.unit, unit) || c.prevented || sk == null || !sk.active
                                || sk.kind != "ammo" || !(sk.ammoLeft > 0)) return;
                            if (KitShared4.HoldsUndying(battle, unit)) return;
                            c.prevented = true;
                            var pre = unit.mem.TryGetValue("rmixerPre", out var pv) ? pv as Dictionary<string, object> : null;
                            unit.hp = pre != null && ReferenceEquals(G(pre, "dmg"), c.dmg)
                                ? Math.Max(1, Math.Min(unit.s.maxHp, N4(G(pre, "hp")))) : 1;
                            double spent = Math.Min(cost, sk.ammoLeft);
                            sk.ammoLeft -= spent;
                            KitShared3.FxAt(battle, "shield", unit, M("n", spent));
                            if (sk.ammoLeft <= 0) sk.End("ammo");
                        }, 0, unit);
                    }
                    if (N4(G(TR4(def), "ability_range_forward_extend"), 0) > 0)
                    {
                        double n = N4(G(TR4(def), "ability_range_forward_extend"), 1);
                        battle.AddBuff(unit, M("key", "module:range", "mods", Mod4("rangeExtend", n),
                            "persist", true, "allowDead", true));
                    }
                    if (ModuleIs(def, "uniequip_002_rmixer"))
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA,
                            () => KitShared4.Reveal(battle, KitShared4.EnemiesOnRange(battle, unit)));
                }));
        }

        // =============================================================================================================
        // 4_02 莫斯提马
        static Dictionary<string, object> Mostma(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            double force = N4(G(bb, "attack@force"), N4(G(bb, "force"), 0));
            bool S3 = SEL4(def, "skchr_mostma_3");

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("atkPct", N4(G(bb, "atk"))),
                onAttack = ctx => { KitShared3.FxAt((Battle)ctx.battle, "ripple", ctx.unit); return null; },
                attack = M("projectile", "none", "splashRadius", 0.0,
                    "onHit", (Func<SkillHitCtx, object>)(c =>
                    {
                        if (c.target != null && c.target.alive && c.target.side == "enemy")
                            ((Battle)c.battle).Push(c.target, force, M("from", c.unit));
                        return null;
                    })),
            };
            skill.targeting = g != null
                ? new TargetingSpec { rangeGrid = g, allInRange = true }
                : new TargetingSpec { allInRange = true };

            return M(
                "skills", ALT4(def,
                    ("skcom_atk_up[3]", () => new SkillSpec { kind = "duration", mods = Mod4("atkPct", N4(G(bb, "atk"))) }),
                    ("skchr_mostma_2", () => new SkillSpec
                    {
                        kind = "duration",
                        onStart = ctx =>
                        {
                            SetMem(ctx.unit, "timeLock", new Dictionary<string, object>
                            {
                                ["acc"] = 0.0, ["locked"] = new HashSet<int>(),
                            });
                            ((Battle)ctx.battle).Fx("zone", M("x", ctx.unit.x, "y", ctx.unit.y,
                                "id", (double)ctx.unit.id, "duration", ctx.skill.duration));
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            if (!(unit.mem.TryGetValue("timeLock", out var lv) && lv is Dictionary<string, object> L)) return null;
                            var locked = (HashSet<int>)L["locked"];
                            foreach (var e in KitShared4.EnemiesOnRange(b, unit))
                            {
                                if (!locked.Add(e.id)) continue;
                                b.ApplyStatus(e, "stun", new StatusOpts { duration = Math.Max(0.01, ctx.skill.timeLeft), source = unit });
                            }
                            L["acc"] = N4(G(L, "acc")) + ctx.dt;
                            while (N4(G(L, "acc")) + 1e-9 >= 1)
                            {
                                L["acc"] = N4(G(L, "acc")) - 1;
                                foreach (var e in KitShared4.EnemiesOnRange(b, unit))
                                    b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 1),
                                        "arts", true, true, "skill", "timeLock"));
                            }
                            return null;
                        },
                        onEnd = ctx => { ctx.unit.mem["timeLock"] = null; return null; },
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) => KitShared4.ApplyModuleRange(battle, unit, def)),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) => KitShared4.SpAura(battle, unit, N4(G(t0, "sp_recovery_per_sec"), 0.4),
                        a => (G(a.def, "profession") as string) == "CASTER")),
                    Talent((battle, unit) =>
                    {
                        KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                        {
                            double v = N4(G(t1, "move_speed"), -0.15)
                                       * (S3 && KitShared4.SkillActive(unit) ? N4(G(bb, "talent_scale"), 3) : 1);
                            foreach (var e in KitShared4.EnemiesOnRange(battle, unit))
                                KitShared4.Pulse(battle, e, "mostma:slow:" + unit.id,
                                    Mod4("moveMul", Math.Max(0, 1 + v)), M("status", "slow", "visible", true));
                        });
                    })));
        }

        // =============================================================================================================
        // 4_03 耶拉（复用 3_20 的解锁式无人机）
        static Dictionary<string, object> Kjera4(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var rel = KjeraRelease(bb, true, true);
            return M(
                "skill", rel["skill"],
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit)) return;
                        int low = 0;
                        foreach (var k in unit.rangeKeys ?? new List<int>())
                        {
                            int r = k / Constants.COLS, cc = k % Constants.COLS;
                            if (battle.grid.InRect(r, cc) && battle.grid.IsLow(r, cc)) low++;
                        }
                        double v = low >= N4(G(t0, "cnt"), 2)
                            ? N4(G(t0, "kjera_t_1[high].atk"), N4(G(t0, "atk"))) : N4(G(t0, "atk"));
                        battle.AddBuff(unit, M("key", "kjera:t1", "mods", Mod4("atkPct", v)));
                    }, 0, unit);
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (rel["install"] is Action<Battle, Unit> inst) inst(battle, unit);
                }));
        }

        // =============================================================================================================
        // 4_04 伊内丝
        static Dictionary<string, object> Ines(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            double step = N4(G(bb, "attack@steal_atk_speed"), 5), maxSteal = N4(G(bb, "attack@steal_atk_speed_max"), 50);
            bool S3 = SEL4(def, "skchr_ines_3");
            double s3Dur = N4(G(G(def, "skill"), "duration"), 11);

            void ClearAspd(Battle battle, Unit unit)
            {
                var victims = unit.mem.TryGetValue("inesAspdVictims", out var vv) ? vv as List<int> : null;
                if (victims != null)
                    foreach (var id in victims)
                    {
                        var e = battle.UnitById(id);
                        if (e != null) battle.RemoveBuff(e, "ines:aspd:" + unit.id);
                    }
                SetMem(unit, "inesAspdVictims", new List<int>());
                SetMem(unit, "inesAspd", 0.0);
                battle.RemoveBuff(unit, "ines:aspdGain");
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("atkPct", N4(G(bb, "atk"))),
                flags = Mod4("stealth", true),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    ClearAspd(b, ctx.unit);
                    KitShared3.FxAt(b, "stealth", ctx.unit);
                    return null;
                },
                onAttack = ctx =>
                {
                    ((Battle)ctx.battle).AddDp(ctx.unit.ownerId, N4(G(bb, "cost"), 1));
                    return null;
                },
                onHit = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var target = ctx.target;
                    if (target == null || !target.alive || target.side != "enemy") return null;
                    double room = maxSteal - MemN(unit, "inesAspd");
                    if (room <= 0) return null;
                    double s = Math.Min(step, room);
                    SetMem(unit, "inesAspd", MemN(unit, "inesAspd") + s);
                    string key = "ines:aspd:" + unit.id;
                    var cur = target.FindBuff(key);
                    b.AddBuff(target, M("key", key, "mods", Mod4("aspd", (cur != null && cur.mods != null
                        ? (cur.mods.TryGetValue("aspd", out var ca) ? ca : 0) : 0) - s), "source", unit));
                    var victims = unit.mem.TryGetValue("inesAspdVictims", out var vv) ? vv as List<int> : null;
                    if (victims == null) { victims = new List<int>(); SetMem(unit, "inesAspdVictims", victims); }
                    if (!victims.Contains(target.id)) victims.Add(target.id);
                    b.AddBuff(unit, M("key", "ines:aspdGain", "mods", Mod4("aspd", MemN(unit, "inesAspd"))));
                    return null;
                },
                onEnd = ctx => { ClearAspd((Battle)ctx.battle, ctx.unit); return null; },
            };
            if (g != null) skill.targeting = new TargetingSpec { rangeGrid = g };

            return M(
                "skills", ALT4(def,
                    ("skchr_ines_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def),
                        attack = M("onHit", (Func<SkillHitCtx, object>)(c =>
                        {
                            var b = (Battle)c.battle;
                            b.AddDp(c.unit.ownerId, N4(G(bb, "cost"), 2));
                            if (c.target == null || !c.target.alive || c.target.side != "enemy") return null;
                            double scale = N4(G(bb, "bleed_atk_scale"), 0.4);
                            b.AddBuff(c.target, M("key", "ines:bleed:" + c.unit.id,
                                "duration", N4(G(bb, "bleed_duration"), 3) + 1e-6, "interval", 1.0,
                                "source", c.unit, "visible", true, "refresh", "extend",
                                "onTick", (BuffHook)((buff, bobj, t) =>
                                {
                                    var battle2 = (Battle)bobj;
                                    battle2.DealDamage(c.unit, t, KitShared.Dmg(c.unit.s.atk * scale, "arts", true, false, "skill", "dot"));
                                })));
                            return null;
                        })),
                    }),
                    ("skchr_ines_3", () => new SkillSpec
                    {
                        kind = "duration", duration = s3Dur, spCost = 0.0, spType = "none", trigger = "NEVER",
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            b.AddBuff(unit, M("key", "ines:s3", "mods", Mod4("atkPct", N4(G(bb, "atk"))), "visible", true));
                            var from = unit.mem.TryGetValue("inesSentryAt", out var fv) ? fv as Dictionary<string, object> : null;
                            if (!(unit.mem.TryGetValue("sentry", out var sv) && Json.Truthy(sv)) || from == null) return null;
                            unit.mem["sentry"] = null;
                            unit.mem["inesSentryAt"] = null;
                            double ax = N4(G(from, "x")), ay = N4(G(from, "y")), bx = unit.x, by = unit.y;
                            double L2 = (bx - ax) * (bx - ax) + (by - ay) * (by - ay);
                            double w = N4(G(bb, "projectile_range"), 1.4);
                            var hits = new List<(Unit e, double t, double d)>();
                            foreach (var e in b.AliveEnemies())
                            {
                                if (!Targeting.CanTargetEnemy(unit, e, new UnitProfile { canHitFly = true })) continue;
                                double tt = L2 > 1e-9 ? Math.Max(0, Math.Min(1,
                                    ((e.x - ax) * (bx - ax) + (e.y - ay) * (by - ay)) / L2)) : 0;
                                double dd = Body.BodyDist((IBodyUnit)e, ax + tt * (bx - ax), ay + tt * (by - ay));
                                if (dd <= w + 1e-9) hits.Add((e, tt, dd));
                            }
                            hits.Sort((p, q) => p.t != q.t ? p.t.CompareTo(q.t) : p.d != q.d ? p.d.CompareTo(q.d) : p.e.id.CompareTo(q.e.id));
                            double amount = unit.s.atk * N4(G(bb, "atk_scale"), 1.1);
                            foreach (var h in hits.Take(Math.Max(1, (int)Math.Floor(N4(G(bb, "max_target"), 4)))))
                                b.DealDamage(unit, h.e, KitShared.Dmg(amount, "phys", true, true, "skill", "sentryRecall"));
                            b.Fx("beam", M("x", ax, "y", ay, "tx", bx, "ty", by, "id", (double)unit.id));
                            return null;
                        },
                        onEnd = ctx => { ((Battle)ctx.battle).RemoveBuff(ctx.unit, "ines:s3"); return null; },
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        SetMem(unit, "woven", new HashSet<int>());
                        SetMem(unit, "atkVictims", new List<int>());
                        void Refresh()
                        {
                            var victims = unit.mem.TryGetValue("atkVictims", out var vv) ? vv as List<int> : new List<int>();
                            victims = victims.Where(id => battle.UnitById(id) != null && battle.UnitById(id).alive).ToList();
                            SetMem(unit, "atkVictims", victims);
                            double gain = Math.Min(N4(G(t0, "steal_atk_max"), double.PositiveInfinity),
                                N4(G(t0, "steal_atk"), 90) * victims.Count);
                            if (!unit.alive) return;
                            if (gain > 0) battle.AddBuff(unit, M("key", "ines:atkGain", "mods", Mod4("atkFlat", gain)));
                            else battle.RemoveBuff(unit, "ines:atkGain");
                        }
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var e = c.target;
                            var woven = unit.mem.TryGetValue("woven", out var wv) ? wv as HashSet<int> : null;
                            if (!ReferenceEquals(c.source, unit) || !unit.alive || e == null || e.side != "enemy"
                                || c.type == "element" || woven == null || !woven.Add(e.id)) return;
                            if (!e.alive) return;
                            battle.ApplyStatus(e, "bind", new StatusOpts { duration = N4(G(t0, "duration"), 5), source = unit });
                            battle.AddBuff(e, M("key", "ines:atkSteal:" + unit.id,
                                "mods", Mod4("atkFlat", -N4(G(t0, "steal_atk"), 90)), "source", unit));
                            var victims = unit.mem.TryGetValue("atkVictims", out var vv) ? vv as List<int> : new List<int>();
                            victims.Add(e.id);
                            SetMem(unit, "atkVictims", victims);
                            Refresh();
                            KitShared3.FxAt(battle, "shadowWeave", e, M("id", (double)e.id));
                        }, 0, unit);
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var dead = G(c, "unit") as Unit;
                            var victims = unit.mem.TryGetValue("atkVictims", out var vv) ? vv as List<int> : new List<int>();
                            if (dead != null && dead.side == "enemy" && victims.Contains(dead.id)) Refresh();
                            if (!ReferenceEquals(dead, unit)) return;
                            foreach (var id in victims)
                            {
                                var e = battle.UnitById(id);
                                if (e != null) battle.RemoveBuff(e, "ines:atkSteal:" + unit.id);
                            }
                            SetMem(unit, "atkVictims", new List<int>());
                            SetMem(unit, "woven", new HashSet<int>());
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        var mods = Mod4("moveMul", Math.Max(0, 1 + N4(G(t1, "move_speed"), -0.3)));
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit) || (G(c, "reason") as string) == "expired") return;
                            SetMem(unit, "sentry", new HashSet<int>(unit.baseRangeKeys ?? unit.rangeKeys ?? new List<int>()));
                            KitShared3.FxAt(battle, "sentry", unit);
                        }, 20, unit);
                        battle.Every(KitShared4.AURA, (b, __) =>
                        {
                            var set = new HashSet<int>();
                            if (unit.alive && unit.deployed)
                                foreach (var k in unit.rangeKeys ?? new List<int>()) set.Add(k);
                            if (unit.mem.TryGetValue("sentry", out var sv) && sv is HashSet<int> sentry)
                                foreach (var k in sentry) set.Add(k);
                            if (set.Count == 0) return;
                            foreach (var e in KitShared4.EnemiesOnRange(battle, unit, set))
                                KitShared4.Pulse(battle, e, "ines:sentry:" + unit.id, mods, M("flags", M("reveal", true)));
                        }, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (S3)
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit) || Json.Truthy(G(c, "move"))) return;
                            if (unit.mem.TryGetValue("inesS3Placed", out var pv) && Json.Truthy(pv))
                            {
                                unit.skill?.Activate("deploy");
                                return;
                            }
                            SetMem(unit, "inesS3Placed", true);
                            battle.After(0, (b, __) =>
                            {
                                if (!unit.alive || !unit.deployed) return;
                                b.Retreat(unit, "retreat");
                                unit.respawnAt = b.time;
                                KitShared3.FxAt(b, "sentry", unit);
                            }, unit);
                        }, 0, unit);
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), unit) && (G(c, "reason") as string) != "expired")
                                SetMem(unit, "inesSentryAt", M("x", unit.x, "y", unit.y));
                        }, 20, unit);
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.target == null || c.target.side != "enemy") return;
                            if (!(c.amount > 0) || c.type == "element") return;
                            if (unit.skill == null || !unit.skill.active || !(unit.skill.timeLeft > 0)) return;
                            battle.AddDp(unit.ownerId, N4(G(bb, "cost"), 1));
                        }, 0, unit);
                    }
                    double rt = N4(G(tb, "respawn_time"), 0);
                    if (rt == 0) return;
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit) || (unit.mem.TryGetValue("firstRetreatDone", out var fd) && Json.Truthy(fd))) return;
                        if (double.IsNaN(unit.respawnAt) || double.IsInfinity(unit.respawnAt)) return;
                        SetMem(unit, "firstRetreatDone", true);
                        unit.respawnAt = unit.deathAt + (unit.respawnAt - unit.deathAt) * Math.Max(0, 1 + rt);
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 4_05 蜜蜡
        static bool BeeFreeTile(Battle battle, int r, int c, bool ranged = false, bool ground = false)
        {
            if (!battle.grid.InRect(r, c)) return false;
            if (battle.IsReservedTile(r, c)) return false;
            if (!battle.grid.CanStand(r, c, ranged)) return false;
            if (ground && !battle.grid.GroundPassable(r, c)) return false;
            foreach (var u in battle.allyUnits)
                if (!u.removed && u.homeR == r && u.homeC == c && u.kind != "device") return false;
            return true;
        }

        static Dictionary<string, object> Beewax(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            var tb = TR4(def);
            string tokenId = (G(G(G(def, "raw"), "skill"), "overrideTokenKey") as string);
            if (tokenId == null)
            {
                var toks = LA(def, "tokens");
                if (toks != null && toks.Count > 0 && toks[0] is string t0s) tokenId = t0s;
            }
            if (tokenId == null) tokenId = "token_10011_beewax_oblisk";
            double keepDef = N4(G(tb, "soil_e_002[buff].def"), 0), keepRes = N4(G(tb, "soil_e_002[buff].magic_resistance"), 0);
            var obeliskKit = M("skill", null, "talents", new List<object>(), "trait", M("noAttack", true));
            var tid = tokenId;
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (keepDef != 0 || keepRes != 0)
                            b.AddBuff(unit, M("key", "beewax:keep", "mods", Mod4("defPct", keepDef, "resFlat", keepRes)));
                        var foes = KitShared4.TargetsInRange(b, unit);
                        var reference = foes.FirstOrDefault();
                        if (reference == null)
                        {
                            var adv = b.AliveEnemies().Where(e => !e.hidden)
                                .OrderBy(e => Ai.RemainingDistance(b, e)).FirstOrDefault();
                            reference = adv ?? unit;
                        }
                        int[] best = null;
                        double bd = double.PositiveInfinity;
                        foreach (var k in unit.rangeKeys ?? new List<int>())
                        {
                            int r = k / Constants.COLS, c = k % Constants.COLS;
                            if (!BeeFreeTile(b, r, c)) continue;
                            double d = DetMath.Hypot(c - reference.x, r - reference.y)
                                       + (b.grid.GroundPassable(r, c) ? 0 : 5);
                            if (d < bd - 1e-9) { bd = d; best = new[] { r, c }; }
                        }
                        if (best == null) return null;
                        var tok = b.TokenDef(tid, unit);
                        var tokTals = LA(tok, "talents");
                        double dur = tokTals != null && tokTals.Count > 0
                            ? N4(G(O(tokTals[0], "bb"), "duration"), N4(G(G(def, "skill"), "duration"), 20))
                            : N4(G(G(def, "skill"), "duration"), 20);
                        var ob = b.SpawnToken(unit, tid, best[0], best[1], M("duration", dur, "kit", obeliskKit));
                        if (ob == null) return null;
                        SetMem(unit, "obelisk", ob);
                        KitShared3.FxAt(b, "obelisk", ob);
                        var tokGrid = G4(G(G(tok, "skill"), "rangeGrid")) ?? KitShared.L(
                            KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0),
                            KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
                            KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0));
                        foreach (var e in KitShared4.TargetsInGrid(b, ob, tokGrid))
                        {
                            b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(bb, "atk_scale"), 2),
                                "arts", true, true, "skill", "burst"));
                            if (e.alive) b.ApplyStatus(e, "stun", new StatusOpts { duration = N4(G(bb, "stun"), 1), source = unit });
                        }
                        return null;
                    },
                    onEnd = ctx => { ((Battle)ctx.battle).RemoveBuff(ctx.unit, "beewax:keep"); return null; },
                },
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    void Set()
                        => KitShared4.ToggleBuff(battle, unit, "beewax:regen",
                            unit.alive && !KitShared4.SkillActive(unit),
                            Mod4("hpRegenRatio", N4(G(t0, "hp_recovery_per_sec_by_max_hp_ratio"), 0.04)));
                    foreach (var ev in new[] { "deploy", "skillStart", "skillEnd" })
                        battle.On(ev, (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), unit)) Set();
                        }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 4_06 寒芒克洛丝
        static Dictionary<string, object> Kroos2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            double need = N4(G(bb, "attack@max_stack_count"), 40);
            bool S2 = SEL4(def, "skchr_kroos2_2");
            return M(
                "skills", ALT4(def,
                    ("skchr_kroos2_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("atkPct", N4(G(bb, "atk"))),
                        flags = Mod4("camou", true),
                        attack = M("hits", 2.0),
                        onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "camouflage", ctx.unit); return null; },
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod4("batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time"))),
                    attack = M("hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((b, u, info) =>
                        MemN(u, "kroosHits") >= need ? 4 : 2)),
                    onStart = ctx => { SetMem(ctx.unit, "kroosHits", 0.0); return null; },
                },
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    var crits = new HashSet<DamageInfo>();
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack
                            || c.target == null || c.target.side != "enemy") return;
                        if (battle.rng.Chance(N4(G(t0, "prob"), 0.2)))
                        {
                            c.dmg.mul *= N4(G(t0, "atk_scale"), 1.5);
                            crits.Add(c.dmg);
                        }
                    }, 0, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack
                            || c.target == null || c.target.side != "enemy") return;
                        if (S2 && KitShared4.SkillActive(unit))
                        {
                            SetMem(unit, "kroosHits", MemN(unit, "kroosHits") + 1);
                            if (MemN(unit, "kroosHits") == need) KitShared3.FxAt(battle, "quadShot", unit);
                        }
                        if (!crits.Remove(c.dmg)) return;
                        if (c.target.alive)
                            battle.ApplyStatus(c.target, "stun", new StatusOpts { duration = N4(G(t0, "stun"), 0.2), source = unit });
                        KitShared3.FxAt(battle, "crit", c.target, M("id", (double)c.target.id));
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 4_07 风笛
        static Dictionary<string, object> Bpipe(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var tb = TR4(def);
            return M(
                "skills", ALT4(def,
                    ("skcom_quickattack[3]", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("atkPct", N4(G(bb, "atk")), "aspd", N4(G(bb, "attack_speed"))),
                    }),
                    ("skchr_bpipe_3", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod4("atkPct", N4(G(bb, "atk")), "defPct", N4(G(bb, "def")),
                            "blockCnt", N4(G(bb, "block_cnt"), 1), "batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time"))),
                        attack = M("hits", 3.0),
                        onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "buff", ctx.unit); return null; },
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double hr = N4(G(tb, "hp_ratio"), 0), sc = N4(G(tb, "atk_scale"), 0);
                    if (!(hr > 0) || !(sc > 0)) return;
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack
                            && c.target != null && c.target.side == "enemy" && c.target.hpRatio < hr)
                            c.dmg.amount *= sc;
                    }, 0, unit);
                }),
                "skill", new SkillSpec
                {
                    kind = N4(G(G(def, "skill"), "maxCharges"), 1) > 1 ? "charges" : "instant",
                    attack = M("atkScale", N4(G(bb, "atk_scale"), 1.45), "hits", 2.0),
                    onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "charge", ctx.unit); return null; },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit)) return;
                            SetMem(unit, "bpBoost", battle.rng.Chance(N4(G(t0, "prob"), 0.25)));
                            if (!(unit.mem.TryGetValue("bpBoost", out var bv) && Json.Truthy(bv))) return;
                            var extra = battle.EnemiesInKeys(unit.rangeKeys, unit, c.profile)
                                .Where(e => !c.targets.Contains(e)).ToList();
                            Targeting.SortEnemyTargets(battle, unit, extra, c.profile != null ? c.profile.priority : null);
                            if (extra.Count > 0)
                                c.targets = c.targets.Concat(new[] { extra[0] }).ToList();
                        }, 0, unit);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack
                                && unit.mem.TryGetValue("bpBoost", out var bv) && Json.Truthy(bv))
                                c.dmg.mul *= N4(G(t0, "atk_scale"), 1.3);
                        }, 0, unit);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "attacker"), unit)) SetMem(unit, "bpBoost", false);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G(c, "unit") as Unit;
                            if (u == null || u.side != "ally" || u.kind != "op" || !Equals(u.ownerId, unit.ownerId)) return;
                            if ((G(u.def, "profession") as string) != "PIONEER" || u.skill == null) return;
                            if (u.skill.active && u.skill.isTimed) return;
                            u.skill.GainSp(N4(G(t1, "sp"), 6), "init");
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 4_08 瑰盐
        static Dictionary<string, object> Rosesa(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0);
            double scale = N4(G(bb, "attack@damage_scale"), 0.8);
            double fin = N4(G(bb, "attack@final_duration"), 5);
            double iv = Math.Max(0.1, N4(G(bb, "attack@interval"), 1));
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    heal = true,
                    mods = Mod4("batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time"))),
                    onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "saltWard", ctx.unit); return null; },
                },
                "skills", KitShared4.Alt(def,
                    ("skchr_rosesa_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def), heal = true,
                        attack = M("healScale", N4(G(bb, "heal_scale"), 1)),
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.AddBuff(unit, M("key", "rosesa:t1", "mods", Mod4("atkPct", N4(G(t0, "atk"), -0.05)),
                        "persist", true, "allowDead", true));
                    KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                    {
                        foreach (var a in battle.AlliesInGrid(unit))
                            if (a.kind == "op")
                                KitShared4.Pulse(battle, a, "rosesa:heal:" + unit.id,
                                    Mod4("healingTakenMul", N4(G(t0, "heal_scale"), 1.15)));
                    });
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    var deferred = new HashSet<DamageInfo>();
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        var t = c.target;
                        if (!KitShared4.SkillActive(unit) || !unit.alive || t == null || t.side != "ally"
                            || t.kind != "op" || c.dmg == null) return;
                        if (c.dmg.type != "phys" && c.dmg.type != "arts") return;
                        if (!KitShared4.KeySet(unit).Contains(t.tileR * Constants.COLS + t.tileC)) return;
                        c.dmg.mul *= scale;
                        deferred.Add(c.dmg);
                    }, -5, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (c.dmg == null || !deferred.Remove(c.dmg) || !(c.amount > 0) || c.target == null || !c.target.alive) return;
                        double total = (c.amount * (1 - scale)) / Math.Max(1e-6, scale);
                        double per = total / Math.Max(1, Math.Floor(fin / iv + 0.5));
                        var src = c.source;
                        battle.AddBuff(c.target, M("key", "rosesa:dot", "refresh", "independent", "maxStacks", 1000.0,
                            "duration", fin + 1e-6, "interval", iv,
                            "onTick", (BuffHook)((buff, bobj, tgt) =>
                            {
                                ((Battle)bobj).LoseHp(tgt, per, new LoseHpOpts
                                {
                                    source = src != null && src.side == "enemy" ? src : null,
                                });
                            })));
                    }, 0, unit);
                    KitShared4.ApplyModuleRange(battle, unit, def);
                }));
        }

        // =============================================================================================================
        // 4_09 水月
        static Dictionary<string, object> Mizuki(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB4(def, 0); var t1 = TBB4(def, 1);
            var mb = KitShared4.ModuleBb4(def);
            bool S1 = SEL4(def, "skchr_mizuki_1"), S2 = SEL4(def, "skchr_mizuki_2"), S3 = SEL4(def, "skchr_mizuki_3");
            var g = G4(G(G(def, "skill"), "rangeGrid"));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mod4("batPct", KitShared4.BatFlat(def, G(bb, "base_attack_time")), "atkPct", N4(G(bb, "atk"))),
                onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "dilemma", ctx.unit); return null; },
            };
            return M(
                "skills", ALT4(def,
                    ("skchr_mizuki_1", () => new SkillSpec
                    {
                        kind = KitShared4.InstantKind(def),
                        attack = M("atkScale", N4(G(bb, "atk_scale"), 2)),
                    }),
                    ("skchr_mizuki_3", (Func<SkillSpec>)(() =>
                    {
                        var s3 = new SkillSpec
                        {
                            kind = "duration",
                            mods = Mod4("atkPct", N4(G(bb, "atk"))),
                            onStart = ctx => { KitShared3.FxAt((Battle)ctx.battle, "ripple", ctx.unit); return null; },
                            onAttack = ctx =>
                            {
                                var b = (Battle)ctx.battle;
                                if ((ctx.targets ?? new List<Unit>()).Count(e => e.side == "enemy") >= 3) return null;
                                b.LoseHp(ctx.unit, ctx.unit.s.maxHp * N4(G(bb, "attack@hp_ratio"), 0.15),
                                    new LoseHpOpts { tags = new List<string> { "skill", "selfLoss" } });
                                return null;
                            },
                        };
                        if (g != null) s3.targeting = new TargetingSpec { rangeGrid = g };
                        return s3;
                    }))),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "attacker"), unit) || !unit.alive) return;
                            var targets = G(c, "targets") as List<Unit> ?? new List<Unit>();
                            bool isSkill = Json.Truthy(G(c, "isSkill"));
                            bool act = KitShared4.SkillActive(unit) && (S2 || S3);
                            int n = (int)Math.Max(1, Math.Floor(N4(G(t0, "attack@max_target"), 1)))
                                    + (act ? (int)Math.Floor(N4(G(bb, "attack@max_target"), 1)) : 0);
                            double mul = S1 && isSkill ? N4(G(bb, "talent_scale"), 2) : 1;
                            var list = targets.Where(e => e.alive && e.side == "enemy")
                                .OrderBy(e => e.hp).ThenBy(e => e.id).Take(n).ToList();
                            foreach (var e in list)
                            {
                                battle.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N4(G(t0, "attack@mizuki_t_1.atk_scale"), 0.5) * mul,
                                    "arts", false, true, "talent"));
                                if (!act || !e.alive) continue;
                                if (S2) battle.ApplyStatus(e, "bind", new StatusOpts { duration = N4(G(bb, "attack@unmovable"), 0.8), source = unit });
                                else battle.ApplyStatus(e, "stun", new StatusOpts { duration = N4(G(bb, "attack@stun"), 0.7), source = unit });
                            }
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        KitShared4.WhileDeployed(battle, unit, 0.1, () =>
                        {
                            bool on = KitShared4.EnemiesOnRange(battle, unit).Any(e => e.hpRatio < N4(G(t1, "hp_ratio"), 0.5));
                            KitShared4.ToggleBuff(battle, unit, "mizuki:t2", on, Mod4("atkPct", N4(G(t1, "atk"), 0.1)));
                        });
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double ms = N4(G(mb, "move_speed"), 0);
                    if (ms == 0) return;
                    KitShared4.WhileDeployed(battle, unit, KitShared4.AURA, () =>
                    {
                        foreach (var e in KitShared4.EnemiesOnRange(battle, unit))
                            KitShared4.Pulse(battle, e, "mizuki:slow:" + unit.id, Mod4("moveMul", Math.Max(0, 1 + ms)));
                    });
                }));
        }
    }
}
