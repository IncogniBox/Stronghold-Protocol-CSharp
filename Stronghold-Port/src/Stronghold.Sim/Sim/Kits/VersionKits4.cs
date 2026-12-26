// Stronghold.Sim / Kits/VersionKits4.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 4 批：
// ver-greyy2（承曦格雷伊）、ver-frostl（霜叶）、ver-nothin（乌有）、ver-christ（Miss.Christine）、
// ver-acrbot（“暴躁铁皮”）、ver-cammou（卡达）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        /// <summary>把玩家格子列表转成 rangeGrid 用的行列对（保持原形状）。</summary>
        static List<object> GridPairs(object grid) => grid as List<object>;

        // =============================================================================================================
        // ver-greyy2.js — 承曦格雷伊 (char_1027_greyy2)
        static void Greyy2LaunchBall(Battle battle, Unit unit, Dictionary<string, object> sbb)
        {
            const double BALL_R = 1;
            const string S2 = "skchr_greyy2_2";
            var aims = KitShared.EnemiesInGrid(battle, unit, null, 1, null, false, true);
            var aim = aims.Count > 0 ? aims[0] : null;
            if (aim == null) return;
            double x = aim.x, y = aim.y;
            double iv = Math.Max(0.05, N(G(sbb, "interval"), 1.5));
            double dur = N(G(sbb, "projectile_delay_time"));
            double scale = N(G(sbb, "atk_scale"));
            double prob = N(G(sbb, "prob"));
            double slow = N(G(sbb, "sluggish"));
            double atk = unit.s.atk;
            double elapsed = 0;
            void Pulse()
            {
                if (KitShared.Up(unit)) atk = unit.s.atk;
                battle.Fx("zone", M("x", x, "y", y, "radius", BALL_R, "dur", dur, "id", (double)unit.id, "skill", S2));
                foreach (var e in battle.FoesInRadius(x, y, BALL_R, true))
                {
                    battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                        "amount", atk * scale, "type", "arts", "isSkill", true,
                        "tags", KitShared.Tags("skill", "greyy2:ball"))));
                    if (e.alive && slow > 0 && battle.rng.Chance(prob))
                        battle.ApplyStatus(e, "sluggish", new StatusOpts { duration = slow, source = unit });
                }
            }
            Pulse();
            if (!(dur > 0)) return;
            battle.Every(iv, (b, sc) =>
            {
                elapsed += iv;
                if (elapsed > dur + 1e-9) { sc.Cancel(); return; }
                Pulse();
            });
        }

        static Dictionary<string, object> VGreyy2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_quickattack[3]", S2 = "skchr_greyy2_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            double slowP = N(G(t0, "attack@prob"));
            double slowD = N(G(t0, "attack@sluggish"));
            double third = Json.Truthy(G(tb, "attack@enable_third_attack")) ? 3 : 0;
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk")), "aspd", N(G(sbb, "attack_speed"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    onStart = ctx => { Greyy2LaunchBall((Battle)ctx.battle, ctx.unit, sbb); return null; },
                };
                return new SkillSpec { kind = "instant" };
            });
            var outp = M("skills", ks.skills, "skill", ks.skill);
            if (third != 0) outp["trait"] = M("shockTimes", third);
            outp["talents"] = KitShared.L(Talent((battle, unit) =>
            {
                if (!(slowP > 0) || !(slowD > 0)) return;
                KitShared.OnHitBy(battle, unit, c =>
                {
                    if (!KitShared.IsMainHit(c.dmg) || c.target == null || !c.target.alive) return;
                    if (!battle.rng.Chance(slowP)) return;
                    battle.ApplyStatus(c.target, "sluggish", new StatusOpts { duration = slowD, source = unit });
                });
            }));
            return outp;
        }

        // =============================================================================================================
        // ver-frostl.js — 霜叶 (char_193_frostl)
        static Dictionary<string, object> VFrostl(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_frostl_1", S2 = "skchr_frostl_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            object grid = KitShared.TalentGrid(chess, 0);
            void SlowFor(Battle battle, Unit unit, Unit target, double value, double duration)
            {
                if (target == null || !target.alive || !(value > 0) || !(duration > 0)) return;
                battle.ApplyStatus(target, "slow", new StatusOpts { value = value, duration = duration, source = unit });
            }
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M(
                        "atkScale", N(G(sbb, "atk_scale"), 1),
                        "onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            SlowFor((Battle)ch.battle, ch.unit, ch.target,
                                Math.Abs(N(G(sbb, "move_speed"))), N(G(sbb, "duration")));
                            return null;
                        })),
                };
                if (id == S2)
                {
                    double bindFor = N(G(sbb, "debuff"));
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                        attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            var battle = (Battle)ch.battle;
                            if (ch.target == null || !ch.target.alive) return null;
                            SlowFor(battle, ch.unit, ch.target, Math.Abs(N(G(sbb, "move_speed"))), bindFor);
                            if (bindFor > 0 && battle.rng.Chance(N(G(sbb, "prob"))))
                                battle.ApplyStatus(ch.target, "bind", new StatusOpts { duration = bindFor, source = ch.unit });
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
                    var list = grid as List<object>;
                    if (list != null && list.Count > 0)
                    {
                        void Apply()
                        {
                            unit.rangeGrid = list.Select(p => p).ToList();
                            battle.RefreshRange(unit);
                        }
                        Apply();
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Apply();
                        }, 0, unit);
                    }
                    double bat = KitShared.BatMod(G(t0, "base_attack_time"), chess, "");
                    if (bat != 0) KitShared.StatBuff(battle, unit, "frostl:bat", ("batPct", bat));
                    if (G(tb, "atk_scale_m") != null)
                    {
                        double m = N(G(tb, "atk_scale_m"));
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || !KitShared.IsMainHit(c.dmg) || !(m > 0)
                                || c.target == null || !c.target.alive || !KitShared.Up(unit)) return;
                            battle.DealDamage(unit, c.target, Damage.MakeDamageInfo(M(
                                "amount", unit.s.atk * m, "type", "arts",
                                "tags", KitShared.Tags("frostl:module"))));
                        }, 0, unit);
                    }
                })));
        }

        // =============================================================================================================
        // ver-nothin.js — 乌有 (char_455_nothin)
        static Dictionary<string, object> VNothin(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_nothin_1", S2 = "skchr_nothin_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double delay = N(G(t0, "delay"));
            double ambush = N(G(t0, "atk_scale"), 1);
            double stun = N(G(t0, "stun"));
            var s1 = KitShared.SkillBbOf(chess, S1);
            var s2 = KitShared.SkillBbOf(chess, S2);
            string selected = (KitShared.Get(KitShared.Obj(chess, "skill"), "skillId") as string)
                              ?? (KitShared.Get(KitShared.Obj(def, "skill"), "id") as string);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec), trigger = "NEVER",
                    attack = M("noAttack", true),
                    flags = M("noBlock", true),
                    mods = Mods("taunt", N(G(sbb, "taunt_level")),
                        "hpRegenRatio", N(G(sbb, "hp_recovery_per_sec_by_max_hp_ratio"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "toggle",
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        int roll = battle.rng.Int(3);
                        unit.mem["nothinBranch"] = (double)roll;
                        if (roll == 1)
                            battle.AddBuff(unit, M("key", "nothin:branch",
                                "mods", Mods("aspd", N(G(sbb, "attack_speed"))), "source", unit));
                        else if (roll == 2)
                            battle.AddBuff(unit, M("key", "nothin:branch",
                                "mods", Mods("dodgePhys", N(G(sbb, "prob")), "blockCnt", N(G(sbb, "block_cnt"))),
                                "source", unit));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["nothinBranch"] = null;
                        battle.RemoveBuff(unit, "nothin:branch");
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (selected == S1 && N(G(s1, "block_cnt")) != 0)
                        KitShared.StatBuff(battle, unit, "nothin:block", ("blockCnt", N(G(s1, "block_cnt"))));
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) unit.mem["nothinAt"] = battle.time;
                    }, 0, unit);
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        unit.mem["nothinAmbush"] = delay > 0
                            && battle.time - MemN(unit, "nothinAt", battle.time) >= delay - 1e-9;
                    }, 0, unit);
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (!KitShared.IsMainHit(c.dmg)) return;
                        if (Json.Truthy(unit.mem.TryGetValue("nothinAmbush", out var av) ? av : null))
                        {
                            if (ambush != 1) c.dmg.mul *= ambush;
                            if (stun > 0 && c.target.alive)
                                battle.ApplyStatus(c.target, "stun", new StatusOpts { duration = stun, source = unit });
                            unit.mem["nothinAmbush"] = false;
                        }
                        unit.mem["nothinAt"] = battle.time;
                    });
                    double slow = N(G(s2, "nothin_s_2[a][attack_speed_down].attack_speed"));
                    double slowDur = N(G(s2, "nothin_s_2[a][attack_speed_down].duration"));
                    if (slow != 0 && slowDur > 0)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (unit.skill == null || unit.skill.id != S2 || !unit.skill.active
                                || (int)MemN(unit, "nothinBranch", -1) != 0) return;
                            if (!KitShared.IsMainHit(c.dmg) || c.target == null || !c.target.alive) return;
                            battle.AddBuff(c.target, M("key", "nothin:slow", "mods", Mods("aspd", slow),
                                "duration", slowDur, "refresh", "replace", "source", unit));
                        });
                    if (selected != S1) return;
                    double ratio = N(G(s1, "max_hp_ratio"));
                    battle.On("tick", (_, __) =>
                    {
                        if (!unit.alive || !unit.deployed) return;
                        var sk = unit.skill;
                        if (sk == null || sk.id != S1 || !sk.ready || sk.active) return;
                        if (ratio > 0 && unit.hpRatio < ratio - 1e-9) sk.Activate("hp");
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-christ.js — Miss.Christine (char_4198_christ)
        static Dictionary<string, object> VChrist(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_christ_1", S2 = "skchr_christ_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(N(G(sbb, "attack@max_target"), 1))),
                    },
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        double ratio = N(G(sbb, "attack@ep_damage_ratio"));
                        if (ch.target == null || !ch.target.alive || !(ch.dealt > 0) || !(ratio > 0)) return null;
                        ((Battle)ch.battle).DealDamage(ch.unit, ch.target, Damage.MakeDamageInfo(M(
                            "amount", ch.dealt * ratio, "type", "element", "element", "neural",
                            "isSkill", true, "canDodge", false)));
                        return null;
                    })),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    attack = M("noAttack", true),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var anchors = KitShared.EnemiesInGrid(battle, unit, null, 1);
                        var anchor = anchors.Count > 0 ? anchors[0] : null;
                        if (anchor == null) return null;
                        double x = anchor.x, y = anchor.y;
                        double interval = N(G(sbb, "interval"), 1);
                        var durRaw = G(sbb, "projectile_delay_time") ?? G(rec, "duration");
                        double total = Math.Max(1, Math.Round(N(durRaw) / Math.Max(interval, 1.0 / 30)));
                        double radius = N(G(sbb, "projectile_range"), 1.5);
                        double arts = N(G(sbb, "atk_scale"));
                        double ep = N(G(sbb, "atk_scale_ep"));
                        double n = 0;
                        battle.Every(interval, (b, sc) =>
                        {
                            if (!KitShared.Up(unit) || unit.skill == null || !unit.skill.active || unit.skill.id != S2)
                            { sc.Cancel(); return; }
                            foreach (var e in b.FoesInRadius(x, y, radius, true))
                            {
                                if (!e.alive) continue;
                                b.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * arts, "type", "arts", "isSkill", true,
                                    "tags", KitShared.Tags("christ:spirit"))));
                                if (ep > 0 && e.alive && e.FindBuff("neuralBurst") != null)
                                    b.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                        "amount", unit.s.atk * ep, "type", "elemental", "isSkill", true,
                                        "tags", KitShared.Tags("christ:spirit:ep"))));
                            }
                            if (++n >= total) sc.Cancel();
                        }, unit);
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double feast = N(G(t0, "atk_scale"));
                    if (feast > 0)
                        battle.On("statusApplied", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if ((KitShared.Get(c, "status") as string) != "palsy"
                                || !Json.Truthy(KitShared.Get(c, "entered")) || !KitShared.Up(unit)) return;
                            var e = KitShared.Get(c, "target") as Unit;
                            if (e == null || e.side != "enemy" || !e.alive) return;
                            if (!battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }).Contains(e)) return;
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", unit.s.atk * feast, "type", "elemental", "isSkill", true,
                                "tags", KitShared.Tags("christ:feast"))));
                        }, 0, unit);
                    double amp = N(G(tb, "damage_scale"));
                    if (amp > 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.target != null && c.target.hasFlag("burstLock")) c.dmg.amount *= amp;
                        });
                })));
        }

        // =============================================================================================================
        // ver-acrbot.js — “暴躁铁皮” (char_618_acrbot)
        static Dictionary<string, object> VAcrbot(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_acrbot_1";
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var tb = KitShared.TraitBb(chess);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods(
                        "batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec)),
                        "atkPct", N(G(sbb, "atk")),
                        "hpPct", N(G(sbb, "max_hp"))),
                    onStart = ctx => { KitShared6.CleanseAbnormal((Battle)ctx.battle, ctx.unit); return null; },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.StatBuff(battle, unit, "acrbot:chief", new Dictionary<string, double>
                    {
                        ["rangeExtend"] = N(G(t1, "ability_range_forward_extend")),
                        ["blockCnt"] = N(G(t1, "block_cnt")),
                    });
                    double cut = N(G(tb, "damage_scale"));
                    if (G(tb, "damage_scale") != null && cut > 0 && cut < 1)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (!ReferenceEquals(c.target, unit) || c.dmg == null || c.source == null) return;
                            if (unit.blocking == null || !unit.blocking.Contains(c.source)) return;
                            c.dmg.mul *= cut;
                        }, 0, unit);
                    battle.On("beforeStatus", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "target"), unit)) return;
                        var sk = unit.skill;
                        if (sk == null || !sk.active || sk.id != S1) return;
                        if (KitShared6.IsAbnormal(KitShared.Get(c, "status") as string)) c["cancel"] = true;
                    }, 0, unit);
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        var sk = unit.skill;
                        if (sk == null || !sk.active || sk.id != S1) return;
                        var targets = c.targets ?? new List<Unit>();
                        if (!targets.Any(t => t != null && t.side == "enemy")) return;
                        foreach (var a in KitShared.AlliesInGridOf(battle, unit))
                            if (!ReferenceEquals(a, unit) && !targets.Contains(a)) targets.Add(a);
                        c.targets = targets;
                    }, 0, unit);
                    battle.On("tick", (_, __) =>
                    {
                        if (!unit.alive || !unit.deployed || unit.atkCd != 0 || !unit.canAct || unit.hasFlag("disarm")) return;
                        var sk = unit.skill;
                        if (sk == null || !sk.active || sk.id != S1) return;
                        var allies = KitShared.AlliesInGridOf(battle, unit)
                            .Where(a => !ReferenceEquals(a, unit)).ToList();
                        if (allies.Count == 0) return;
                        if (battle.ForceAttack(unit, allies)) unit.atkCd = unit.s.interval;
                    }, 0, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit) || (KitShared.Get(c, "reason") as string) != "killed") return;
                        double amount = unit.s.atk * N(G(t0, "atk_scale"), 1);
                        double stun = N(G(t0, "stun"));
                        double radius = N(G(t0, "projectile_range"), 1.7);
                        foreach (var e in battle.FoesInRadius(unit.x, unit.y, radius, true))
                        {
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", amount, "type", "arts", "isSkill", true,
                                "tags", KitShared.Tags("skill"))));
                            if (e.alive && stun > 0)
                                battle.ApplyStatus(e, "stun", new StatusOpts { duration = stun, source = unit });
                        }
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-cammou.js — 卡达 (char_328_cammou)
        static void CammouMaybeStun(Battle battle, Unit unit, Unit target, double prob, double dur)
        {
            if (!(dur > 0) || target == null || !target.alive || !battle.rng.Chance(prob)) return;
            battle.ApplyStatus(target, "stun", new StatusOpts { duration = dur, source = unit });
        }

        static Dictionary<string, object> VCammou(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_atk_up[2]", S2 = "skchr_cammou_2", DRONE = "cammou:drone";
            double aspd = N(G(KitShared.TalentBb(chess, 0), "attack_speed"));
            var s2 = KitShared.SkillBbOf(chess, S2);
            double prob = N(G(s2, "attack@prob"));
            double stun = N(G(s2, "attack@stun"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        targeting = g != null ? new TargetingSpec { rangeGrid = g } : null,
                        onStart = ctx =>
                        {
                            var unit = ctx.unit;
                            string key = unit.profile != null && unit.profile.funnelMul != null ? "funnelMul" : "dmgMul";
                            object mul = key == "funnelMul" ? (object)unit.profile.funnelMul : unit.profile?.dmgMul;
                            if (key == "funnelMul") unit.profile.funnelMul = null;
                            else if (unit.profile != null) unit.profile.dmgMul = null;
                            unit.mem["cammou"] = M(
                                "key", key, "mul", mul, "cd", unit.s.interval,
                                "lock", null, "scale", null, "done", false);
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            if (!(unit.mem.TryGetValue("cammou", out var rv) && rv is Dictionary<string, object> rel)) return null;
                            if (Json.Truthy(KitShared.Get(rel, "done")) || !KitShared.Up(unit)
                                || unit.skill == null || !unit.skill.active) return null;
                            rel["cd"] = KitShared.Num(KitShared.Get(rel, "cd")) - ctx.dt;
                            var lockUnit = KitShared.Get(rel, "lock") as Unit;
                            if (lockUnit != null && !lockUnit.alive)
                            {
                                rel["done"] = true;
                                rel["lock"] = null;
                                return null;
                            }
                            if (lockUnit == null)
                            {
                                var found = KitShared.EnemiesInGrid(battle, unit, null, 1);
                                rel["lock"] = found.Count > 0 ? found[0] : null;
                                rel["scale"] = null;
                            }
                            lockUnit = KitShared.Get(rel, "lock") as Unit;
                            if (lockUnit == null || KitShared.Num(KitShared.Get(rel, "cd")) > 1e-9) return null;
                            rel["cd"] = unit.s.interval;
                            var f = unit.profile != null && unit.profile.funnel != null
                                ? unit.profile.funnel : new FunnelSpec();
                            double scale = KitShared.Get(rel, "scale") == null
                                ? f.init
                                : Math.Min(f.max, KitShared.Num(KitShared.Get(rel, "scale")) + f.delta);
                            rel["scale"] = scale;
                            battle.Fx("drone", M("x", lockUnit.x, "y", lockUnit.y, "id", (double)unit.id));
                            battle.DealDamage(unit, lockUnit, Damage.MakeDamageInfo(M(
                                "amount", unit.s.atk * unit.s.atkScaleMul * scale, "type", "arts",
                                "isSkill", true, "isAttack", false,
                                "tags", KitShared.Tags("skill", "drone", DRONE))));
                            CammouMaybeStun(battle, unit, lockUnit, prob, stun);
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var unit = ctx.unit;
                            if (!(unit.mem.TryGetValue("cammou", out var rv) && rv is Dictionary<string, object> rel)) return null;
                            unit.mem["cammou"] = null;
                            string key = KitShared.Get(rel, "key") as string;
                            object mul = KitShared.Get(rel, "mul");
                            if (key != null && unit.profile != null)
                            {
                                if (key == "funnelMul")
                                    unit.profile.funnelMul = mul as Func<IAiBattle, Unit, Unit, double>;
                                else unit.profile.dmgMul = mul;
                            }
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
                    if (aspd != 0) KitShared.StatBuff(battle, unit, "cammou:sync", ("aspd", aspd));
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || unit.skill == null
                            || unit.skill.id != S2 || !unit.skill.active) return;
                        var dmg = c.dmg;
                        if (dmg == null || !dmg.isAttack || c.target == null) return;
                        var tags = dmg.tags ?? new List<string>();
                        if (tags.Contains("drone") || tags.Contains("addition") || tags.Contains("funnel") || tags.Contains(DRONE)) return;
                        CammouMaybeStun(battle, unit, c.target, prob, stun);
                    }, 0, unit);
                })));
        }
    }
}
