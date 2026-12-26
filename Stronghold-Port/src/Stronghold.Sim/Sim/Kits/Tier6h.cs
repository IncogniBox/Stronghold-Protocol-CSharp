// Stronghold.Sim / Kits/Tier6h.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_6_19-blkkgt.js / 6_20-agoat2.js。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 锏 6_19（剑豪）
        static Dictionary<string, object> Blkkgt(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double slashes = Math.Max(1, KitShared3.TextCount(KitShared.Get(KitShared.Get(def, "skill"), "description"),
                new System.Text.RegularExpressions.Regex(@"总计(\d+)次",
                    System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant), 10, "total-times"));
            double iv = Math.Max(0.05, KitShared6.Num(G5(bb, "d_hit_interval"), 0.3));
            double pullIv = Math.Max(0.1, KitShared6.Num(G5(bb, "p_hit_interval"), 1));
            double maxT = Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "max_target"), 1)));
            object skillGrid = KitShared6.SkillGridOf(def);

            List<int> SkillKeys(Unit unit) => unit.rangeKeys ?? new List<int>();

            List<Unit> Victims(Battle battle, Unit unit)
            {
                var prof = unit.profile != null ? unit.profile.Clone() : KitShared6.Any();
                prof.canHitFly = true;
                prof.groundOnly = false;
                var c = battle.EnemiesInKeys(SkillKeys(unit), unit, prof);
                Targeting.SortEnemyTargets(battle, unit, c, null);
                return c.Take((int)maxT).ToList();
            }

            void Slash(Battle battle, Unit unit, double scale)
            {
                var v = Victims(battle, unit);
                if (v.Count > 0) battle.Fx("slash", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)v.Count));
                foreach (var e in v)
                    battle.DealDamage(unit, e, battle.MakeDamage(M("amount", unit.s.atk * scale,
                        "type", "phys", "isSkill", true, "tags", KitShared.Tags("skill", "slash"))));
            }

            void Pull(Battle battle, Unit unit, object force, bool last = false)
            {
                foreach (var e in KitShared6.EnemiesIn(battle, unit, SkillKeys(unit)))
                {
                    if (last) KitShared6.PullToward(battle, unit, e, force);
                    else battle.PullToFront(e, unit, KitShared6.Num(force));
                }
            }

            var skills = KitShared5.Skills(
                ("skchr_blkkgt_1", () => new SkillSpec
                {
                    kind = "instant",
                    attack = M("atkScale", KitShared6.Num(G5(bb, "atk_scale_s1"), 1)),
                    targeting = skillGrid != null
                        ? new TargetingSpec
                        {
                            maxTargets = Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "max_target"), 5))),
                            rangeGrid = skillGrid,
                        }
                        : new TargetingSpec
                        {
                            maxTargets = Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "max_target"), 5))),
                        },
                }),
                ("skchr_blkkgt_2", () => new SkillSpec
                {
                    kind = KitShared6.InstantKind(def),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        object grid = skillGrid ?? KitShared.L(KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0));
                        var cands = battle.UnitsInGrid(unit, grid, "enemy")
                            .Where(e => !e.isFlying && Targeting.CanTargetEnemy(unit, e, unit.profile)).ToList();
                        Targeting.SortEnemyTargets(battle, unit, cands, null);
                        var v = cands.Take((int)Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "max_target"), 5)))).ToList();
                        double nFree = Math.Floor(KitShared6.Num(G5(bb, "blkkgt_s_2[not_blocked].trig_cnt"), 2));
                        double nBlocked = Math.Floor(KitShared6.Num(G5(bb, "blkkgt_s_2[blocked].trig_cnt"), 3));
                        if (v.Count > 0)
                            battle.Fx("slash", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)v.Count));
                        foreach (var e in v)
                        {
                            double n = e.blockedBy != null ? nBlocked : nFree;
                            for (int i = 0; i < n && e.alive; i++)
                                battle.DealDamage(unit, e, battle.MakeDamage(M(
                                    "amount", unit.s.atk * KitShared6.Num(G5(bb, "dot_scale"), 1),
                                    "type", "phys", "isSkill", true, "tags", KitShared.Tags("skill", "slash"))));
                        }
                        return null;
                    },
                }));

            double penFlat = KitShared6.Num(G5(tb, "def_penetrate_fixed"));
            double legendAtk = KitShared6.Num(G5(t1, "atk"));
            double legendTremble = KitShared6.Num(G5(t1, "not_combat"));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (penFlat > 0 || legendAtk != 0)
                        battle.AddBuff(unit, M("key", "blkkgt:contract",
                            "mods", M("defIgnoreFlat", penFlat, "atkPct", legendAtk), "persist", true, "allowDead", true));
                    // S3 斩击期间：晕眩免疫 / 冻结免疫
                    battle.On("beforeStatus", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G5(c, "target"), unit)) return;
                        if (!(unit.mem.TryGetValue("dgb", out var dv) && Json.Truthy(dv))) return;
                        var status = G5(c, "status") as string;
                        if (status == "stun" || status == "freeze") c["cancel"] = true;
                    }, 0, unit);
                    if (legendTremble > 0)
                    {
                        var seen = new HashSet<Unit>();
                        battle.On("tick", (ctx, _) =>
                        {
                            if (!KitShared6.Live(unit)) return;
                            foreach (var e in battle.EnemiesInKeys(unit.rangeKeys, unit, KitShared6.Any()))
                            {
                                if (e.isFlying || seen.Contains(e)) continue;
                                seen.Add(e);
                                battle.ApplyStatus(e, "tremble", new StatusOpts { duration = legendTremble, source = unit });
                            }
                        }, 0, unit);
                    }
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    duration = slashes * iv,
                    targeting = skillGrid != null ? new TargetingSpec { rangeGrid = skillGrid } : null,
                    attack = M("noAttack", true),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["dgb"] = M("n", 1.0, "acc", 0.0, "pacc", 0.0);
                        battle.AddBuff(unit, M("key", "blkkgt:slashes", "duration", slashes * iv + 1,
                            "flags", M("invulnerable", true), "visible", true, "source", unit));
                        Slash(battle, unit, KitShared6.Num(G5(bb, "d_atk_scale"), 1));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (!(unit.mem.TryGetValue("dgb", out var dv) && dv is Dictionary<string, object> m)) return null;
                        double dt = ctx.dt;
                        m["acc"] = KitShared6.Num(m["acc"]) + dt;
                        m["pacc"] = KitShared6.Num(m["pacc"]) + dt;
                        while (KitShared6.Num(m["acc"]) + 1e-9 >= iv && KitShared6.Num(m["n"]) < slashes)
                        {
                            m["acc"] = KitShared6.Num(m["acc"]) - iv;
                            m["n"] = KitShared6.Num(m["n"]) + 1;
                            Slash(battle, unit, KitShared6.Num(G5(bb, "d_atk_scale"), 1));
                        }
                        if (KitShared6.Num(m["pacc"]) + 1e-9 >= pullIv)
                        {
                            m["pacc"] = KitShared6.Num(m["pacc"]) - pullIv;
                            Pull(battle, unit, G5(bb, "p_force"));
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["dgb"] = null;
                        battle.RemoveBuff(unit, "blkkgt:slashes");
                        if (ctx.reason == "death" || !unit.alive) return null;
                        battle.Fx("finale", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                        unit.mem["dgbFinale"] = true; // 收尾斩也算技能（天赋 100 %、模组 +10 %）
                        try { Slash(battle, unit, KitShared6.Num(G5(bb, "e_atk_scale_end"), 1)); }
                        finally { unit.mem["dgbFinale"] = false; }
                        Pull(battle, unit, G5(bb, "e_force"), true);
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // 活着的传奇 → “天生的武者” → 模组（技能伤害 +10 %）
                    {
                        double prob = KitShared6.Num(G5(t0, "prob"));
                        double sc = KitShared6.Num(G5(t0, "atk_scale"), 1);
                        double tr = KitShared6.Num(G5(t0, "not_combat"));
                        double pen = KitShared6.Num(G5(t1, "def_penetrate"));
                        double skillMul = KitShared6.Num(G5(tb, "damage_scale"), 1);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var t = c.target;
                            var d = c.dmg;
                            if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy" || d == null) return;
                            if (d.type == "element") return;
                            if (pen > 0 && t.FindBuff("tremble") != null) d.defIgnorePct += pen;
                            bool skillOn = unit.skill != null && unit.skill.active;
                            bool finale = unit.mem.TryGetValue("dgbFinale", out var fv) && Json.Truthy(fv);
                            double p = skillOn || finale ? KitShared6.Num(G5(bb, "prob"), prob) : prob;
                            if (p > 0 && (p >= 1 || battle.Rng() < p))
                            {
                                d.amount *= sc;
                                if (tr > 0 && t.alive)
                                    battle.ApplyStatus(t, "tremble", new StatusOpts { duration = tr, source = unit });
                            }
                            if (skillMul > 1 && d.isSkill) d.mul *= skillMul;
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 纯烬艾雅法拉 6_20（行医）
        static Dictionary<string, object> Agoat2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double hs = KitShared6.Num(G5(bb, "attack@heal_scale"), 1);
            double shots = Math.Max(1, KitShared3.TextCount(KitShared.Get(KitShared.Get(def, "skill"), "description"),
                new System.Text.RegularExpressions.Regex(@"(\d+)连发",
                    System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant), 1, "burst"));

            double ElemLoad(Unit a)
                => a.elem != null
                    ? (a.elem.TryGetValue("burn", out var b1) ? b1 : 0)
                      + (a.elem.TryGetValue("neural", out var n1) ? n1 : 0)
                      + (a.elem.TryGetValue("necrosis", out var n2) ? n2 : 0)
                      + (a.elem.TryGetValue("apoptosis", out var n3) ? n3 : 0)
                      + (a.elem.TryGetValue("erosion", out var n4) ? n4 : 0)
                    : 0;

            var skills = KitShared5.Skills(
                ("skchr_agoat2_1", () => new SkillSpec
                {
                    kind = "toggle",
                    heal = true,
                    trigger = "SP_FULL",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    targeting = new TargetingSpec { maxTargets = 2.0 },
                    onStart = ctx =>
                    {
                        ctx.unit.mem["agoatAcc"] = 0.0;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["agoatAcc"] = KitShared6.Num(unit.mem.TryGetValue("agoatAcc", out var av) ? av : null) + ctx.dt;
                        if (KitShared6.Num(unit.mem["agoatAcc"]) + 1e-9 < 1) return null;
                        unit.mem["agoatAcc"] = KitShared6.Num(unit.mem["agoatAcc"]) - 1;
                        double v = unit.s.atk * KitShared6.Bv(bb, "ep_heal_ratio");
                        if (v > 0)
                            foreach (var a in battle.AlliesInGrid(unit)) battle.ReduceElement(a, v);
                        return null;
                    },
                }),
                ("skchr_agoat2_2", () => new SkillSpec
                {
                    kind = "instant",
                    heal = true,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double er = KitShared6.Num(unit.profile != null && unit.profile.heal != null
                            ? (object)unit.profile.heal.elementHealRatio : null,
                            KitShared6.Num(G5(tb, "ep_heal_ratio"), 0.5));
                        var allies = battle.AlliesInGrid(unit);
                        foreach (var a in allies)
                        {
                            if (er > 0) battle.ReduceElement(a, unit.s.atk * er);
                            if (a.hp < a.s.maxHp) battle.Heal(unit, a, unit.s.atk, new HealOpts { skillHeal = true });
                        }
                        var S = KitShared6.Bstate(battle);
                        if (!S.TryGetValue("agoatVeils", out var vv) || !(vv is List<object>))
                        {
                            S["agoatVeils"] = new List<object>();
                        }
                        var veils = (List<object>)S["agoatVeils"];
                        veils.Add(M("keys", new HashSet<int>(unit.rangeKeys ?? new List<int>()),
                            "pool", unit.s.atk * KitShared6.Bv(bb, "atk_scale", 5),
                            "until", battle.time + KitShared6.Num(G5(bb, "duration"), 12), "src", unit));
                        battle.Fx("shield", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                            "duration", KitShared6.Num(G5(bb, "duration"), 12)));
                        if (!(S.TryGetValue("agoatVeilHook", out var ah) && Json.Truthy(ah)))
                        {
                            S["agoatVeilHook"] = true;
                            battle.On("elementHit", (hctx, _) => // 屏障吸收范围内友军的元素损伤
                            {
                                var c = (ElementHitCtx)hctx;
                                var t = c.target;
                                var d = c.dmg;
                                if (t == null || t.side != "ally" || d == null || d.type != "element" || d.cancel) return;
                                var list = (List<object>)S["agoatVeils"];
                                list.RemoveAll(x => !(KitShared6.Num(G5(x, "pool")) > 1e-9
                                    && battle.time < KitShared6.Num(G5(x, "until"))));
                                int k = t.tileR * Constants.COLS + t.tileC;
                                foreach (var vo in list)
                                {
                                    if (!(vo is Dictionary<string, object> vm)) continue;
                                    var keys = G5(vm, "keys") as HashSet<int>;
                                    if (keys == null || !keys.Contains(k)) continue;
                                    double eff = d.amount * d.mul;
                                    if (!(eff > 0)) return;
                                    double take = Math.Min(KitShared6.Num(G5(vm, "pool")), eff);
                                    vm["pool"] = KitShared6.Num(G5(vm, "pool")) - take;
                                    if (take >= eff - 1e-9) { d.cancel = true; return; }
                                    d.mul *= (eff - take) / eff;
                                }
                            }, -50);
                        }
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    // 模组 想要留下的生命：范围内有受元素损伤的友军时攻速 +N
                    double as_ = KitShared6.Num(G5(tb, "attack_speed"));
                    if (as_ != 0)
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            if (battle.AlliesInGrid(unit).Any(a => ElemLoad(a) > 0))
                                battle.AddBuff(unit, M("key", "agoat2:linger", "mods", M("aspd", as_),
                                    "duration", 0.4, "refresh", "replace"));
                        });
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    heal = true,
                    targeting = new TargetingSpec { rangeGrid = KitShared6.WholeField(), maxTargets = shots },
                    attack = M("healScale", hs),
                    onStart = ctx =>
                    {
                        var unit = ctx.unit;
                        var h = unit.profile != null && unit.profile.heal != null
                            ? unit.profile.heal : new HealInfo { mode = "single" };
                        if (ctx.skill.spec.attack is Dictionary<string, object> atk)
                            atk["heal"] = M("mode", h.mode, "count", (object)h.count, "falloff", (object)h.falloff,
                                "hpAtMost", (object)h.hpAtMost, "farMul", (object)h.farMul, "nearDist", (object)h.nearDist,
                                "elementHealRatio", KitShared6.Num(h.elementHealRatio) * hs);
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // S3：shots 连发，优先不同目标
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.targets.Count == 0 || c.targets.Count >= shots) return;
                            var baseT = c.targets.ToList();
                            var outp = new List<Unit>();
                            for (int i = 0; i < shots; i++) outp.Add(baseT[i % baseT.Count]);
                            c.targets = outp;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 氤氲
                    {
                        double sc = KitShared6.Num(G5(t0, "heal_scale"));
                        double dur = KitShared6.Num(G5(t0, "duration"), 6);
                        double max = Math.Max(1, Math.Floor(KitShared6.Num(G5(t0, "max_stack_cnt"), 3)));
                        if (!(sc > 0)) return;
                        double EpRatio()
                            => KitShared6.Num(unit.profile != null && unit.profile.heal != null
                                    ? (object)unit.profile.heal.elementHealRatio : null,
                                KitShared6.Num(G5(tb, "ep_heal_ratio"), 0.5));
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            var t = c.target;
                            if (!ReferenceEquals(c.source, unit) || t == null) return;
                            if (c.opts != null && (c.opts.hot || c.opts.aura || c.opts.regen || c.opts.skillHeal)) return;
                            // 每只纯烬各自保留层数、攻击力与治疗来源
                            var buff = battle.AddBuff(t, M("key", "agoat2:mist:" + unit.id, "duration", dur,
                                "refresh", "stack", "stacks", 1.0, "maxStacks", max, "interval", 1.0,
                                "source", unit, "data", M(),
                                "onTick", (BuffHook)((bf, b, a) =>
                                {
                                    double st = Math.Max(1, bf.stacks);
                                    double amt = KitShared6.Num(bf.data.TryGetValue("atk", out var ba) ? ba : null, unit.s.atk)
                                                 * sc * st;
                                    ((Battle)b).ReduceElement(a, amt * EpRatio());
                                    if (a.hp < a.s.maxHp) ((Battle)b).Heal(unit, a, amt, new HealOpts { hot = true });
                                })));
                            if (buff != null) buff.data["atk"] = unit.s.atk;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 火山灰疗愈（S3 期间 ×talent_scale）
                    {
                        double hp = KitShared6.Num(G5(t1, "max_hp"));
                        double er = KitShared6.Num(G5(t1, "ep_damage_resistance"));
                        double mulS = KitShared6.Num(G5(bb, "talent_scale"), 1);
                        KitShared6.Aura(battle, unit, 0.5, () =>
                        {
                            double f = unit.skill != null && unit.skill.active ? mulS : 1;
                            foreach (var a in battle.AlliesInGrid(unit))
                                battle.AddBuff(a, M("key", "agoat2:ash", "mods", M("hpPct", hp * f),
                                    "data", M("epCut", Math.Min(1, er * f)), "source", unit,
                                    "duration", 0.75, "refresh", "replace"));
                        });
                        battle.On("elementHit", (ctx, _) =>
                        {
                            var c = (ElementHitCtx)ctx;
                            var d = c.dmg;
                            var bf = c.target != null ? c.target.FindBuff("agoat2:ash") : null;
                            if (bf == null || !ReferenceEquals(bf.source, unit) || d == null || d.type != "element") return;
                            double cut = KitShared6.Num(bf.data.TryGetValue("epCut", out var ec) ? ec : null);
                            if (cut > 0) d.mul *= Math.Max(0, 1 - cut);
                        }, 20, unit);
                    })));
        }
    }
}
