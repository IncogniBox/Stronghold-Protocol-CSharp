// Stronghold.Sim / Kits/Tier6f.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_6_14-lumen.js … 6_17-nearl2.js。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 流明 6_14（疗养师）
        static Dictionary<string, object> Lumen(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool isDef = KitShared6.OnDefaultSkill(chess);
            double hs = KitShared6.Num(G5(bb, "heal_scale"), 1);

            List<Unit> AbnormalAllies(Battle battle, Unit unit)
                => battle.AlliesInGrid(unit).Where(KitShared6.HasAbnormal)
                    .OrderBy(a => a.hpRatio).ThenBy(a => a.deploySeq).ToList();

            var skills = KitShared5.Skills(
                ("skchr_lumen_1", () => new SkillSpec
                {
                    kind = "instant",
                    heal = true,
                    attack = M("healScale", 1.0),
                    onHit = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var target = ctx.target;
                        if (target == null) return null;
                        double sc = KitShared6.Bv(bb, "heal_scale");
                        double life = KitShared6.Bv(bb, "projectile_life_time", 4);
                        double iv = Math.Max(0.2, KitShared6.Bv(bb, "interval", 1));
                        if (!(sc > 0) || !(life > 0)) return null;
                        battle.Fx("healField", M("x", target.x, "y", target.y, "id", (double)unit.id));
                        foreach (var a in battle.AlliesInRadius(target.x, target.y, 1.5, target.ownerId))
                        {
                            // 治疗：禁疗 / 孤立 不吃
                            if (a.kind == "device" || (a.s.flags.TryGetValue("noHeal", out var nh) && nh)
                                || (a.profile != null && a.profile.noHeal)) continue;
                            battle.AddBuff(a, M("key", "lumen:rain:" + unit.id, "duration", life, "interval", iv,
                                "refresh", "replace", "visible", true, "source", unit,
                                "onTick", (BuffHook)((buff, b, x) =>
                                {
                                    if (x.hp < x.s.maxHp) ((Battle)b).Heal(unit, x, unit.s.atk * sc, new HealOpts { hot = true });
                                })));
                        }
                        return null;
                    },
                }),
                ("skchr_lumen_2", () => new SkillSpec
                {
                    kind = KitShared6.InstantKind(def),
                    heal = true,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        bool full = skill.maxCharges > 1 && skill.charges >= skill.maxCharges - 1;
                        var inj = battle.InjuredAlliesInKeys(unit.rangeKeys, unit);
                        var abn = full ? AbnormalAllies(battle, unit).Where(a => !inj.Contains(a)).ToList() : new List<Unit>();
                        var tgts = inj.Concat(abn).Take((int)Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "max_target"), 2)))).ToList();
                        foreach (var t in tgts)
                        {
                            battle.Heal(unit, t, unit.s.atk * KitShared6.Num(G5(bb, "heal_scale"), 1),
                                new HealOpts { skillHeal = true });
                            if (full) KitShared6.CleanseAbnormal(battle, t);
                        }
                        battle.Fx("heal", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                            "n", (double)tgts.Count, "charged", full));
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "skill", new SkillSpec
                {
                    kind = "ammo",
                    heal = true,
                    ammo = (object)Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "attack@trigger_time"), 4))),
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk")), "aspd", KitShared6.Num(G5(bb, "attack_speed"))),
                    attack = M("healScale", 1.0),
                    onHit = ctx =>
                    {
                        if (ctx.unit.mem.TryGetValue("lumenAbn", out var av) && Json.Truthy(av) && ctx.target != null)
                            KitShared6.CleanseAbnormal((Battle)ctx.battle, ctx.target);
                        return null;
                    },
                    onAttack = ctx => // 只有治疗异常目标才消耗弹药
                    {
                        if (!(ctx.unit.mem.TryGetValue("lumenAbn", out var av) && Json.Truthy(av))) ctx.noAmmo = true;
                        ctx.unit.mem["lumenAbn"] = false;
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // S3 选目标 / 弹药记账
                    {
                        if (!isDef) return;
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            var abn = AbnormalAllies(battle, unit);
                            unit.mem["lumenAbn"] = abn.Count > 0;
                            if (abn.Count > 0) c.targets = new List<Unit> { abn[0] };
                            if (c.profile != null && !ReferenceEquals(c.profile, unit.profile))
                                c.profile.healScale = abn.Count > 0 ? hs : 1;
                        }, 0, unit);
                        battle.On("tick", (ctx, _) => // 满血的异常友军也要治
                        {
                            var sk = unit.skill;
                            if (sk == null || !sk.active || !unit.canAct || unit.atkCd > 0) return;
                            if (unit.s.flags.TryGetValue("disarm", out var da) && da) return;
                            if (battle.InjuredAlliesInKeys(unit.rangeKeys, unit).Count > 0) return;
                            var abn = AbnormalAllies(battle, unit);
                            if (abn.Count == 0) return;
                            battle.ForceAttack(unit, new List<Unit> { abn[0] });
                            unit.atkCd = unit.s.interval;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 凡人之愿：被治疗的目标获得抵抗
                    {
                        double baseDur = KitShared6.Bv(t0, "status_resistance[limit]", 0);
                        double special = KitShared6.Num(G5(t0, "lumen_t_1[special].status_resistance[limit]"), baseDur);
                        double res = -KitShared6.Num(G5(t0, "one_minus_status_resistance"), -0.5);
                        double thr = KitShared6.Num(G5(t0, "hp_ratio"), 0.75);
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            var t = c.target;
                            if (!ReferenceEquals(c.source, unit) || (c.opts != null && c.opts.regen) || t == null) return;
                            if (!(res > 0) || !(baseDur > 0)) return;
                            double after = Math.Min(t.s.maxHp, t.hp + c.amount);
                            battle.ApplyStatus(t, "resist", new StatusOpts
                            {
                                duration = after / t.s.maxHp > thr ? special : baseDur,
                                value = Math.Min(1, res),
                                source = unit,
                            });
                        }, -10, unit);
                    }),
                    Talent((battle, unit) => // 应急处理
                    {
                        double sc = KitShared6.Num(G5(t1, "heal_scale"));
                        double cd = KitShared6.Num(G5(t1, "duration"), 12);
                        double ready = double.NegativeInfinity;
                        battle.On("statusApplied", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var t = G5(c, "target") as Unit;
                            var status = G5(c, "status") as string;
                            if (!KitShared6.Live(unit) || t == null || t.side != "ally" || !KitShared6.IsAbnormal(status)) return;
                            if (battle.time < ready || !(sc > 0)) return;
                            if (unit.rangeKeySet == null || !unit.rangeKeySet.Contains(t.tileR * Constants.COLS + t.tileC)) return;
                            ready = battle.time + cd;
                            battle.Heal(unit, t, unit.s.atk * sc);
                            battle.Fx("emergency", M("x", t.x, "y", t.y, "id", (double)t.id, "src", (double)unit.id));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 精锐模组：嘲讽 −1 与抵抗
                    {
                        double taunt = KitShared6.Num(G5(tb, "taunt_level"));
                        double res = -KitShared6.Num(G5(tb, "one_minus_status_resistance"));
                        if (taunt != 0)
                            battle.AddBuff(unit, M("key", "lumen:scope", "mods", M("taunt", taunt),
                                "persist", true, "allowDead", true));
                        if (res > 0)
                            battle.AddBuff(unit, M("key", "lumen:scopeResist", "status", "resist", "visible", true,
                                "persist", true, "allowDead", true, "data", M("value", Math.Min(1, res))));
                    })));
        }

        // =============================================================================================================
        // 仇白 6_15（领主）
        static Dictionary<string, object> Qiubai(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double extraTargets = KitShared3.TextCount(KitShared.Get(KitShared.Get(def, "skill"), "description"),
                new System.Text.RegularExpressions.Regex(@"额外攻击(\d+)个目标",
                    System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant), 0, "extra-targets");
            object skillGrid = KitShared6.SkillGridOf(def);
            double gapScale = G5(t0, "atk_scale_t") != null
                ? KitShared6.Num(G5(t0, "atk_scale_t")) : KitShared6.Num(G5(t0, "atk_scale"));
            double bothMul = G5(t0, "atk_scale_t") != null ? KitShared6.Num(G5(t0, "value"), 1) : 1;
            double modArts = KitShared6.Num(G5(tb, "atk_scale_m"));
            double firstBind = KitShared6.Num(G5(t1, "duration_advanced"));
            var hitOnce = new Dictionary<Unit, int>();
            string gapKey = G5(t0, "atk_scale_t") != null ? "qiubai_e_002_t[damage]" : "qiubai_talent_1[damage]";
            double crowdCnt = KitShared6.Num(G5(t0, "cnt"));
            double crowdAs = KitShared6.Num(G5(t0, "attack_speed"));

            List<Unit> GroundIn(Battle battle, Unit unit)
                => KitShared6.EnemiesIn(battle, unit, null).Where(e => !e.isFlying).ToList();

            var skills = KitShared5.Skills(
                ("skchr_qiubai_1", () => new SkillSpec
                {
                    kind = "instant",
                    attack = M("onHit", (Func<SkillHitCtx, object>)(hc =>
                    {
                        var battle = hc.battle as Battle;
                        var unit = hc.unit;
                        var target = hc.target;
                        if (battle == null || target == null || !target.alive) return null;
                        double dur = KitShared6.Num(G5(bb, "duration"), 2);
                        battle.ApplyStatus(target, "bind", new StatusOpts { duration = dur, source = unit });
                        int seq = unit.deploySeq;
                        battle.After(dur, (b, __) =>
                        {
                            if (!unit.alive || unit.deploySeq != seq) return;
                            double x = target.x, y = target.y; // 倒下的目标保留最后位置
                            b.Fx("aoe", M("x", x, "y", y, "id", (double)unit.id));
                            foreach (var e in b.FoesInRadius(x, y, 1.2, true))
                            {
                                if (!e.alive || (e.s.flags.TryGetValue("untargetable", out var ut) && ut)) continue;
                                b.DealDamage(unit, e, b.MakeDamage(M(
                                    "amount", unit.s.atk * KitShared6.Num(G5(bb, "aoe_scale"), 1),
                                    "type", "arts", "isSkill", true, "isSplash", !ReferenceEquals(e, target),
                                    "tags", KitShared.Tags("skill"))));
                            }
                        }, unit);
                        return null;
                    })),
                }),
                ("skchr_qiubai_2", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    targeting = skillGrid != null ? new TargetingSpec { rangeGrid = skillGrid } : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        battle.Fx("sword", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                        foreach (var e in GroundIn(battle, unit))
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared6.Num(G5(bb, "sword_begin_atk_scale"), 1),
                                "type", "arts", "isSkill", true, "tags", KitShared.Tags("skill"))));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        foreach (var e in GroundIn(battle, unit))
                            battle.ApplyStatus(e, "sluggish", new StatusOpts { duration = 0.25, source = unit });
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (ctx.reason == "death" || !unit.alive) return null;
                        foreach (var e in GroundIn(battle, unit))
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared6.Num(G5(bb, "sword_end_atk_scale"), 1),
                                "type", "phys", "isSkill", true, "tags", KitShared.Tags("skill"))));
                        return null;
                    },
                }));

            var talents = new List<object>();
            if (crowdCnt > 0 && crowdAs != 0)
                talents.Add(Talent((battle, unit) =>
                {
                    KitShared6.Aura(battle, unit, 0.25, () =>
                    {
                        if (KitShared6.EnemiesIn(battle, unit, null).Count >= crowdCnt)
                            battle.AddBuff(unit, M("key", "qiubai:crowd", "mods", M("aspd", crowdAs),
                                "duration", 0.4, "refresh", "replace"));
                    });
                }));

            return M(
                "skills", skills,
                "talents", talents,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    // 0.4：入隙/落英都改挂在 damageCalculate；入隙用一个 0.1s 的目标 buff（onRemove 结算），
                    // 落英按部署序号记录“每个部署首次命中”。模组附加伤害走 LordArtsAddition。
                    battle.On("damageCalculate", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        var target = c.target;
                        if (!ReferenceEquals(c.source, unit) || target == null || !target.alive || target.side != "enemy") return;
                        if (!Damage.HasHp(target)) return;
                        if (gapScale > 0)
                        {
                            void FinishGap()
                            {
                                if (!Damage.HasHp(target)) return;
                                bool slug = target.FindBuff("sluggish") != null || target.FindBuff("sluggish[inf]") != null;
                                bool bind = target.FindBuff("bind") != null
                                    || (target.s.flags.TryGetValue("bind", out var bf) && bf);
                                if (!slug && !bind) return;
                                battle.DealDamage(unit, target, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * gapScale * (slug && bind ? bothMul : 1), "type", "arts",
                                    "attackType", "ADDITION", "applyWay", "NONE", "calculation", "precomputed",
                                    "tags", KitShared.Tags("talent", "qiubai:gap"))));
                            }
                            var pending = Buffs.MakeBuff(M("key", gapKey, "source", unit, "refresh", "replace"));
                            pending.onRemove = (BuffHook)((bf, bo, un) => FinishGap());
                            battle.AddBuff(target, pending);
                            battle.After(0.1, (b2, __) =>
                            {
                                if (ReferenceEquals(target.FindBuff(gapKey), pending)) b2.RemoveBuff(target, pending);
                            }, unit);
                        }
                        if (firstBind > 0 && (!hitOnce.TryGetValue(target, out var seenSeq) || seenSeq != unit.deploySeq))
                        {
                            hitOnce[target] = unit.deploySeq;
                            battle.ApplyStatus(target, "bind", new StatusOpts { duration = firstBind, source = unit });
                        }
                        else
                        {
                            double prob = KitShared6.Num(G5(t1, "prob"));
                            if (prob > 0 && battle.Rng() < prob)
                                battle.ApplyStatus(target, "bind",
                                    new StatusOpts { duration = KitShared6.Num(G5(t1, "duration")), source = unit });
                        }
                    }, 0, unit);
                    KitShared.LordArtsAddition(battle, unit, modArts);
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    targeting = skillGrid != null
                        ? new TargetingSpec { maxTargets = 1 + extraTargets, rangeGrid = skillGrid }
                        : new TargetingSpec { maxTargets = 1 + extraTargets },
                    attack = M("dmgType", "arts",
                        "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((bx, ux, tx) => 1)),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["qbStack"] = 0.0;
                        return null;
                    },
                    onAttack = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double max = Math.Floor(KitShared6.Num(G5(bb, "max_stack_cnt")));
                        double stack = KitShared6.Num(unit.mem.TryGetValue("qbStack", out var sv) ? sv : null);
                        if (stack >= max) return null;
                        unit.mem["qbStack"] = stack + 1;
                        battle.AddBuff(unit, M("key", "qiubai:snow",
                            "mods", M("aspd", KitShared6.Num(G5(bb, "attack_speed")) * (stack + 1))));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        battle.RemoveBuff(unit, "qiubai:snow");
                        unit.mem["qbStack"] = 0.0;
                        return null;
                    },
                });
        }

        // =============================================================================================================
        // 溯光星源 6_16（凝滞师）
        static Dictionary<string, object> Halo2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var mod = KitShared6.ModuleBb(chess);
            bool isDef = KitShared6.OnDefaultSkill(chess);
            string sid = KitShared6.SelectedSkill(chess, def);
            object skillGrid = KitShared6.SkillGridOf(def);
            double n = Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "attack@max_target"), 1)));
            double share = KitShared6.Num(G5(bb, "attack@atk_share"));

            double Slug(Unit unit)
                => unit.profile != null && unit.profile.onHitStatus != null
                   && unit.profile.onHitStatus.key == "sluggish"
                    ? KitShared6.Num(unit.profile.onHitStatus.duration) : 0;

            void PullToPoint(Battle battle, Unit e, double x, double y, object force, double stop)
            {
                if (e == null || !e.alive) return;
                battle.Pull(e, KitShared6.Num(force), M("to", M("x", x, "y", y), "center", null, "stop", stop));
            }

            var skills = KitShared5.Skills(
                ("skchr_halo2_1", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(hc =>
                    {
                        var battle = hc.battle as Battle;
                        var unit = hc.unit;
                        var target = hc.target;
                        if (battle == null || target == null) return null;
                        int jumps = (int)Math.Max(0, Math.Floor(KitShared6.Num(G5(bb, "attack@chain.max_target"), 3)));
                        double R = KitShared6.Num(G5(bb, "attack@projectile_range"), 1.7);
                        Unit prev = target;
                        double px = target.x, py = target.y;
                        for (int i = 0; i < jumps; i++)
                        {
                            Unit best = null;
                            double bd = double.PositiveInfinity;
                            foreach (var e in battle.FoesInRadius(px, py, R))
                            {
                                if (ReferenceEquals(e, prev) || !Targeting.CanTargetEnemy(unit, e, KitShared6.Any())) continue;
                                double d = Body.BodyDist((IBodyUnit)e, px, py);
                                if (d < bd - 1e-9) { bd = d; best = e; }
                            }
                            if (best == null) break;
                            battle.DealDamage(unit, best, battle.MakeDamage(M("amount", unit.s.atk,
                                "type", "arts", "isAttack", true, "isSkill", true, "tags", KitShared.Tags("chain"))));
                            double sd = Slug(unit);
                            if (sd > 0 && best.alive)
                                battle.ApplyStatus(best, "sluggish", new StatusOpts { duration = sd, source = unit });
                            prev = best;
                            px = best.x;
                            py = best.y;
                        }
                        return null;
                    })),
                }),
                ("skchr_halo2_2", () => new SkillSpec
                {
                    kind = "instant",
                    attack = M(
                        "atkScale", KitShared6.Num(G5(bb, "atk_scale"), 1),
                        "onHitStatus", new HitStatusSpec { key = "sluggish", duration = KitShared6.Num(G5(bb, "sluggish"), 3) },
                        "onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var battle = hc.battle as Battle;
                            var unit = hc.unit;
                            var target = hc.target;
                            if (battle == null || target == null) return null;
                            double R = KitShared6.Num(G5(bb, "ability_range_radius"), 2);
                            int k = (int)Math.Max(0, Math.Floor(KitShared6.Num(G5(bb, "max_target"), 2)));
                            var near = battle.FoesInRadius(target.x, target.y, R)
                                .Where(e => !ReferenceEquals(e, target) && Targeting.CanTargetEnemy(unit, e, KitShared6.Any()))
                                .OrderBy(e => Body.BodyDist((IBodyUnit)e, target.x, target.y))
                                .ThenBy(e => e.spawnSeq)
                                .Take(k).ToList();
                            foreach (var e in near)
                            {
                                battle.Fx("link", M("x", e.x, "y", e.y, "id", (double)unit.id,
                                    "ids", KitShared.L((double)target.id, (double)e.id)));
                                PullToPoint(battle, e, target.x, target.y, G5(bb, "force"), 0.3);
                                if (e.alive)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                                        "amount", unit.s.atk * KitShared6.Num(G5(bb, "atk_scale_link"),
                                            KitShared6.Num(G5(bb, "atk_scale"), 1)),
                                        "type", "arts", "isSkill", true, "tags", KitShared.Tags("skill", "link"))));
                            }
                            return null;
                        })),
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid != "skchr_halo2_2") return;
                    battle.On("beforeAttack", (ctx, _) => // 选择攻击范围内距离目标点最远的 1 个敌人
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active
                            || !unit.skill.pending) return;
                        var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, c.profile ?? KitShared6.Any());
                        if (cands.Count == 0) return;
                        var best = cands[0];
                        foreach (var e in cands)
                            if (Ai.RemainingDistance(battle, e) > Ai.RemainingDistance(battle, best) + 1e-9) best = e;
                        c.targets = new List<Unit> { best };
                    }, 0, unit);
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk")),
                        "batPct", KitShared6.BatOf(G5(bb, "base_attack_time"), def)),
                    targeting = skillGrid != null
                        ? new TargetingSpec { maxTargets = n, rangeGrid = skillGrid }
                        : new TargetingSpec { maxTargets = n },
                    onStart = ctx =>
                    {
                        ctx.unit.mem["haloLocks"] = new List<Unit>();
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["haloLocks"] = new List<Unit>();
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // S3：持续锁定 + 连锁目标之间的伤害转移
                    {
                        if (!isDef) return;
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            var old = unit.mem.TryGetValue("haloLocks", out var lv) ? lv as List<Unit> : null;
                            bool Valid(Unit e) => e != null && e.alive && Targeting.CanTargetEnemy(unit, e, KitShared6.Any())
                                && Body.BodyInRange((IBodyUnit)e, unit.rangeKeySet);
                            var keep = (old ?? new List<Unit>()).Where(Valid).ToList();
                            foreach (var e in c.targets)
                                if (keep.Count < n && !keep.Contains(e)) keep.Add(e);
                            c.targets = keep.Take((int)n).ToList();
                            bool fresh = c.targets.Any(e => old == null || !old.Contains(e));
                            unit.mem["haloLocks"] = c.targets.ToList();
                            if (fresh && c.targets.Count > 1)
                                battle.Fx("link", M("x", c.targets[0].x, "y", c.targets[0].y, "id", (double)unit.id,
                                    "ids", c.targets.Select(e => (object)(double)e.id).ToList()));
                        }, 0, unit);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var locks = unit.mem.TryGetValue("haloLocks", out var lv) ? lv as List<Unit> : null;
                            if (!(share > 0) || unit.skill == null || !unit.skill.active || locks == null || locks.Count < 2) return;
                            if (c.dmg == null || c.dmg.type != "arts" || (c.dmg.tags != null && c.dmg.tags.Contains("link"))) return;
                            if (!locks.Contains(c.target)) return;
                            if (unit.mem.TryGetValue("haloLinking", out var hl) && Json.Truthy(hl)) return;
                            unit.mem["haloLinking"] = true; // 重入保护：转移的伤害不再连锁
                            try
                            {
                                foreach (var o in locks)
                                {
                                    if (ReferenceEquals(o, c.target) || !o.alive) continue;
                                    battle.DealDamage(c.source ?? unit, o, battle.MakeDamage(M(
                                        "amount", c.dmg.amount * share, "type", "arts", "canDodge", false,
                                        "isSkill", true, "tags", KitShared.Tags("skill", "link"))));
                                }
                            }
                            finally { unit.mem["haloLinking"] = false; }
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 数据建模（满层 + 模组攻击力）
                    {
                        double as_ = KitShared6.Num(G5(t0, "attack_speed"));
                        double max = Math.Max(1, Math.Floor(KitShared6.Num(G5(t0, "max_stack_cnt"), 18)));
                        double fullAtk = KitShared6.Num(G5(mod, "atk"));
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["haloStack"] = 0.0;
                        }, 0, unit);
                        battle.On("statusApplied", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var status = G5(c, "status") as string;
                            if (!ReferenceEquals(G5(c, "source"), unit) || status != "sluggish" || !KitShared6.Live(unit)) return;
                            double stack = KitShared6.Num(unit.mem.TryGetValue("haloStack", out var sv) ? sv : null);
                            if (stack >= max) return;
                            stack += 1;
                            unit.mem["haloStack"] = stack;
                            battle.AddBuff(unit, M("key", "halo2:model",
                                "mods", M("aspd", as_ * stack, "atkPct", stack >= max ? fullAtk : 0.0)));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 能源解析
                    {
                        double baseV = KitShared6.Bv(t1, "damage_scale", 1);
                        double maxS = KitShared6.Bv(t1, "damage_scale_max", baseV);
                        double iv = KitShared6.Bv(t1, "interval", 7);
                        var stay = new Dictionary<Unit, double>();
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            var inR = KitShared6.EnemiesIn(battle, unit, null);
                            foreach (var e in battle.enemies)
                                if (!inR.Contains(e)) stay.Remove(e);
                            foreach (var e in inR)
                            {
                                double t = (stay.TryGetValue(e, out var old) ? old : 0) + 0.25;
                                stay[e] = t;
                                double v = t > iv ? maxS : baseV;
                                // 脆弱（同名效果取最高）
                                if (v > 1)
                                    battle.ApplyStatus(e, "fragile", new StatusOpts
                                    {
                                        duration = 0.4, value = v - 1, source = unit,
                                    });
                            }
                        });
                    })));
        }

        // =============================================================================================================
        // 耀骑士临光 6_17（无畏者）
        static Dictionary<string, object> Nearl2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object t0Grid = LA5(LA5(def, "talents")?.FirstOrDefault(), "rangeGrid") is List<object> tg && tg.Count > 0
                ? tg : KitShared6.N4;
            object skillGrid = KitShared6.SkillGridOf(def);
            string tokId = LA5(chess, "tokens")?.OfType<string>()
                               .FirstOrDefault(t => System.Text.RegularExpressions.Regex.IsMatch(t, "nearl2_sword"))
                           ?? "token_10019_nearl2_sword";

            void SunBurst(Battle battle, Unit unit, int r, int c, double scale, double stun)
            {
                var keys = new HashSet<int>(Targeting.AbsoluteRangeKeys(KitShared6.N4, r, c, "RIGHT", 0));
                battle.Fx("sunBurst", M("x", (double)c, "y", (double)r, "id", (double)unit.id));
                foreach (var e in battle.enemies)
                {
                    if (!e.alive || e.hidden || !Body.BodyInRange((IBodyUnit)e, keys)) continue;
                    battle.DealDamage(unit, e, battle.MakeDamage(M("amount", unit.s.atk * scale,
                        "type", "true", "isSkill", true, "tags", KitShared.Tags("skill"))));
                    if (stun > 0 && e.alive)
                        battle.ApplyStatus(e, "stun", new StatusOpts { duration = stun, source = unit });
                }
            }

            bool isDef = KitShared6.OnDefaultSkill(chess);
            string sid = KitShared6.SelectedSkill(chess, def);
            var lastOps = new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<object, Unit> EnsureDeployTracker(Battle battle)
            {
                var S = KitShared6.Bstate(battle);
                if (S.TryGetValue("lastOp", out var lo) && lo is Dictionary<object, Unit> m) return m;
                var map = new Dictionary<object, Unit>();
                S["lastOp"] = map;
                battle.On("deploy", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var u = G5(c, "unit") as Unit;
                    if (u != null && u.kind == "op") map[u.ownerId ?? KitShared6.NULL_KEY] = u;
                }, -100);
                return map;
            }

            var skills = KitShared5.Skills(
                ("skchr_nearl2_1", () => new SkillSpec
                {
                    kind = "toggle",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk")), "aspd", KitShared6.Num(G5(bb, "attack_speed"))),
                    targeting = skillGrid != null ? new TargetingSpec { rangeGrid = skillGrid } : null,
                }),
                ("skchr_nearl2_2", () => new SkillSpec
                {
                    kind = "duration",
                    activateOnDeploy = true,
                    duration = KitShared6.Num(KitShared.Get(KitShared.Get(def, "skill"), "duration"), 22),
                    spCost = 0.0,
                    spType = "none",
                    trigger = "NEVER",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double dur = KitShared6.Num(ctx.skill.duration,
                            KitShared6.Num(KitShared.Get(KitShared.Get(def, "skill"), "duration"), 22));
                        if (!(dur > 0)) return null;
                        Unit prev = lastOps.TryGetValue("map", out var mv) && mv is Dictionary<object, Unit> map
                                    && map.TryGetValue(unit.ownerId ?? KitShared6.NULL_KEY, out var pv) ? pv : null;
                        unit.mem["nearl2Combo"] = prev != null && !ReferenceEquals(prev, unit)
                            && KitShared6.HasBond(prev, "kazimierzShip");
                        double hits = Math.Floor(KitShared6.Num(G5(bb, "times")));
                        if (hits > 0)
                            battle.AddBuff(unit, M("key", "nearl2:shield", "shieldHits", hits, "duration", dur,
                                "visible", true));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        battle.RemoveBuff(unit, "nearl2:shield");
                        if (ctx.reason != "duration" || !KitShared6.Live(unit)) return null;
                        bool combo = unit.mem.TryGetValue("nearl2Combo", out var cv) && Json.Truthy(cv);
                        battle.Retreat(unit, "retreat");
                        double mul = combo
                            ? KitShared6.Num(G5(bb, "nearl2_s_2[withdraw][combo].respawn_time"), 1)
                            : KitShared6.Num(G5(bb, "respawn_time"), 1);
                        if (!double.IsNaN(unit.respawnAt) && !double.IsInfinity(unit.respawnAt) && mul != 1)
                            unit.respawnAt = battle.time + (unit.respawnAt - battle.time) * mul;
                        battle.Fx("disappear", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "combo", combo));
                        return null;
                    },
                }));

            double standVal = KitShared6.Num(G5(tb, "value"));
            double standAs = KitShared6.Num(G5(tb, "attack_speed"));
            double standHp = KitShared6.Num(G5(tb, "hp_ratio"), 1);

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_nearl2_2") lastOps["map"] = EnsureDeployTracker(battle);
                    if (standVal > 0)
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["nearlStood"] = false;
                        }, 0, unit);
                        battle.On("fatal", (ctx, _) =>
                        {
                            var f = (FatalCtx)ctx;
                            if (!ReferenceEquals(f.unit, unit) || f.prevented) return;
                            if (unit.mem.TryGetValue("nearlStood", out var sv) && Json.Truthy(sv)) return;
                            f.prevented = true;
                            unit.mem["nearlStood"] = true;
                            battle.AddBuff(unit, M("key", "nearl2:stand",
                                "mods", M("hpMul", Math.Max(0.05, 1 - standVal), "aspd", standAs), "visible", true));
                            unit.hp = Math.Max(1, unit.s.maxHp * standHp);
                            battle.Fx("undying", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                            battle.Emit("nearl2:knockdown", M("unit", unit));
                        }, -60, unit);
                    }
                }),
                "trait", KitShared6.Num(G5(tb, "atk_scale"), 1) > 1
                    ? M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) =>
                        t.blockedBy != null ? KitShared6.Num(G5(tb, "atk_scale"), 1) : 1))
                    : null,
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk")), "defPct", KitShared6.Num(G5(bb, "def"))),
                    targeting = skillGrid != null ? new TargetingSpec { rangeGrid = skillGrid } : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var tile = KitShared6.BestTile(battle, KitShared6.FreeTiles(battle, unit, KitShared6.N4));
                        var sword = tile != null
                            ? battle.SpawnToken(unit, tokId, tile[0], tile[1], M("duration", ctx.skill.timeLeft))
                            : null;
                        unit.mem["sun"] = sword;
                        if (sword != null)
                            battle.Fx("summon", M("x", sword.x, "y", sword.y, "id", (double)sword.id,
                                "src", (double)unit.id));
                        // 有召唤物 kit（content/tokens.js）时由它做出现时的爆发；没有就在这里做
                        var skit = sword?.kit as Dictionary<string, object>;
                        if (sword == null || !(skit != null && Json.Truthy(KitShared.Get(skit, "fromTokens"))))
                            SunBurst(battle, unit, sword != null ? sword.tileR : unit.tileR,
                                sword != null ? sword.tileC : unit.tileC,
                                KitShared6.Num(G5(bb, "value")), KitShared6.Num(G5(bb, "value2")));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var s = unit.mem.TryGetValue("sun", out var sv) ? sv as Unit : null;
                        unit.mem["sun"] = null;
                        if (s != null && s.alive) battle.Retreat(s, "expired", true);
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // S3：攻击她或耀阳阻挡的单位造成真实伤害
                    {
                        if (!isDef) return;
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.dmg == null || !c.dmg.isAttack || c.target == null) return;
                            var b = c.target.blockedBy;
                            var sun = unit.mem.TryGetValue("sun", out var sv) ? sv as Unit : null;
                            if (b != null && (ReferenceEquals(b, unit) || ReferenceEquals(b, sun))) c.dmg.type = "true";
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 不畏苦暗：她周围 4 格（含空中）
                    {
                        var last = EnsureDeployTracker(battle);
                        double sc = KitShared6.Num(G5(t0, "atk_scale"));
                        double stun = KitShared6.Num(G5(t0, "stun"));
                        void Dawn(int times)
                        {
                            var foes = battle.UnitsInGrid(unit, t0Grid, "enemy");
                            if (foes.Count > 0) battle.Fx("sunBurst", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                            foreach (var e in foes)
                            {
                                for (int i = 0; i < times && e.alive; i++)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M("amount", unit.s.atk * sc,
                                        "type", "true", "tags", KitShared.Tags("talent"))));
                                if (stun > 0 && e.alive)
                                    battle.ApplyStatus(e, "stun", new StatusOpts { duration = stun, source = unit });
                            }
                        }
                        int KazTimes()
                        {
                            Unit prev = last.TryGetValue(unit.ownerId ?? KitShared6.NULL_KEY, out var pv) ? pv : null;
                            return prev != null && !ReferenceEquals(prev, unit) && KitShared6.HasBond(prev, "kazimierzShip")
                                ? 2 : 1;
                        }
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit) || !(sc > 0)) return;
                            int times = KazTimes();
                            unit.mem["nearlDawnTimes"] = (double)times;
                            Dawn(times);
                        }, 0, unit);
                        battle.On("nearl2:knockdown", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit) && sc > 0)
                                Dawn((int)KitShared6.Num(unit.mem.TryGetValue("nearlDawnTimes", out var dv) ? dv : null, 1));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 破晓
                    {
                        double p = KitShared6.Num(G5(t1, "def_penetrate"));
                        if (p != 0)
                            battle.AddBuff(unit, M("key", "nearl2:dawn", "mods", M("defIgnorePct", p),
                                "persist", true, "allowDead", true));
                    })));
        }
    }
}
