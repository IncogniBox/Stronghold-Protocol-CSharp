// Stronghold.Sim / Content/EnemyFamilyDot.cs
//
// 逐行移植自原工程 server/sim/content/enemies/dot.js（DOT 持续家族）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilyDot
    {
        const double TANK_ZONE_RADIUS = 1.7;
        const double UACANN_ZONE_SCALE = 1.5;
        const double NEST_PULSE_INTERVAL = 1;
        const string NEST_PULSE_TAG = "nestPulse";

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        /// <summary>深溟巢涌者：不普通攻击，每秒对范围内己方法术脉冲 + 神经损伤。</summary>
        static List<EnemyAbility> KitDsubrl(EnemyAbilities ab, Unit e0)
        {
            double ratio = EnemyContent.T(ab, "EpDamage.ep_damage_ratio") ?? 0;
            var ability = new EnemyAbility
            {
                iv = NEST_PULSE_INTERVAL,
                spawn = (ctx, b, e, a, ab2) =>
                {
                    if (e.profile != null) e.profile.noAttack = true;
                    // 每次输出伤害时：每个真正到达单位的脉冲（未被闪避 / 取消）
                    if (ratio > 0)
                        b.On("damaged", (c2, _) =>
                        {
                            var c = (DamagedCtx)c2;
                            if (ReferenceEquals(c.source, e) && c.dmg != null && c.dmg.tags != null
                                && c.dmg.tags.Contains(NEST_PULSE_TAG) && c.target != null)
                                EnemyContent.Elem(b, e, c.target, "neural", e.s.atk * ratio);
                        }, 0, e);
                    return null;
                },
                tick = (b, e, a, dt) =>
                {
                    if (e.hidden) return null;
                    double r = e.@base.TryGetValue("rangeRadius", out var rr) && rr != 0 ? rr : 1.6;
                    var l = EnemyContent.AreaAllies(b, e, e.x, e.y, r);
                    if (l.Count == 0) return null;
                    b.Fx("pulse", M("x", e.x, "y", e.y, "r", r, "id", (double)e.id, "element", "neural"));
                    foreach (var u in l)
                        EnemyContent.Hurt(b, e, u, e.s.atk, "arts", canDodge: true, tags: new[] { NEST_PULSE_TAG });
                    return null;
                },
            };
            return new List<EnemyAbility> { EnemyArchetypes.Resist(new[] { "sluggish" }), ability };
        }

        /// <summary>萨卡兹枯朽战车：只打低地非飞行；满技力的攻击是秽蚀轰击。</summary>
        static List<EnemyAbility> KitTank(EnemyAbilities ab, Unit e0)
        {
            double melee = EnemyContent.T(ab, "Empty.attack@chuang_atk_scale") ?? 1;
            ab.sk.TryGetValue("PollutedRangedAtk", out var sk);
            var s = sk?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var spd = O(O(e0?.def, "raw"), "sp");
            double max = Math.Max(1, Num(KitShared.Get(spd, "maxSp")) is double mx && mx != 0
                ? mx : (sk != null && sk.sp != 0 ? sk.sp : (EnemyContent.T(ab, "Empty.sp") ?? 2)));
            double init = Math.Min(max, Math.Max(0, Num(KitShared.Get(spd, "initSp"))));
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        a.sp = init;
                        a.skill = false;
                        if (e.profile != null) e.profile.canTarget = u => u.ground && !u.isFlying;
                        return null;
                    },
                    before = (ctx, b, e, a, ab2) =>
                    {
                        a.skill = a.sp >= max;
                        if (a.skill) EnemyContent.CastSlot(b, e, sk);
                        return null;
                    },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (c.dmg != null && c.dmg.isAttack && !a.skill && ReferenceEquals(c.target, e.blockedBy))
                            c.dmg.amount *= melee;
                        return null;
                    },
                    attack = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!a.skill)
                        {
                            a.sp = Math.Min(max, a.sp + 1);
                            return null;
                        }
                        a.skill = false;
                        a.sp = 0;
                        var targets = KitShared.Get(c, "targets") as List<Unit>;
                        var t = targets != null && targets.Count > 0 ? targets[0] : null;
                        if (t != null)
                            EnemyArchetypes.Pollution(b, e, t.x, t.y, TANK_ZONE_RADIUS,
                                Num(KitShared.Get(s, "projectile_life_time")),
                                Num(KitShared.Get(s, "polluted_damage_low")),
                                Num(KitShared.Get(s, "polluted_damage_high")));
                        return null;
                    },
                },
            };
        }

        /// <summary>假想敌：蚀裂 — 死亡时在击杀者处留下毒雾。</summary>
        static List<EnemyAbility> KitToxi(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) != "killed") return null;
                        var killer = KitShared.Get(c, "killer") as Unit;
                        var k = killer != null && killer.side == "ally" && killer.alive ? killer : null;
                        double atk = e.s.atk;
                        void Cloud(double x, double y)
                            => EnemyArchetypes.DmgZone(b, null, x, y,
                                EnemyContent.T(ab, "1.projectile_range") ?? 0.8,
                                EnemyContent.T(ab, "1.projectile_life_time") ?? 0,
                                EnemyContent.T(ab, "1.interval") ?? 1,
                                atk * (EnemyContent.T(ab, "1.damage_atk_scale") ?? 0), "arts", "poison");
                        if (k != null)
                            b.AddProjectile(new Projectile
                            {
                                fromUnit = e, target = k, speed = 8, visual = "lob", source = null, hitDead = true,
                                onHit = h => Cloud(h.x, h.y),
                            });
                        else Cloud(e.x, e.y);
                        return null;
                    },
                },
            };
        }

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;
            Add("enemy_1234_dsubrl", (ab, e, b) => KitDsubrl(ab, e));
            Add("enemy_1234_dsubrl_2", (ab, e, b) => KitDsubrl(ab, e));
            Add("enemy_1267_nhpbr", (ab, e, b) => EnemyArchetypes.KitPolluted(ab));
            Add("enemy_1267_nhpbr_2", (ab, e, b) => EnemyArchetypes.KitPolluted(ab));
            Add("enemy_1270_nhstlk", (ab, e, b) => new List<EnemyAbility> { EnemyArchetypes.Bleed(ab) });
            Add("enemy_1270_nhstlk_2", (ab, e, b) => new List<EnemyAbility> { EnemyArchetypes.Bleed(ab) });
            Add("enemy_1272_nhtank", (ab, e, b) => KitTank(ab, e));
            Add("enemy_1272_nhtank_2", (ab, e, b) => KitTank(ab, e));
            Add("enemy_9006_actoxi", (ab, e, b) => KitToxi(ab));
            Add("enemy_10122_uacann_2", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.NoAirTargets(),
                EnemyArchetypes.SplashAttack(new EnemyArchetypes.SplashOpts
                {
                    unblocked = false, radius = EnemyContent.SHELL_SPLASH_RADIUS, noAir = true, fxKind = "shell",
                }),
                new EnemyAbility
                {
                    dealt = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (c.target == null) return null;
                        EnemyArchetypes.DmgZone(b2, e2, c.target.x, c.target.y,
                            (EnemyContent.T(ab, "ProjectileBoomRange.attack@projectile_range") ?? 1) * UACANN_ZONE_SCALE,
                            EnemyContent.T(ab, "ProjectileBoomRange.attack@projectile_life_time") ?? 0,
                            1, EnemyContent.T(ab, "ProjectileBoomRange.attack@value") ?? 0, "arts", "burning",
                            null, 0, true);
                        return null;
                    },
                },
            });
            Add("enemy_10054_cjhot", (ab, e0, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.ImmuneTo("sluggish"),
                new EnemyAbility
                {
                    iv = e0 != null && e0.@base.TryGetValue("bat", out var bat) && bat != 0 ? bat : 1,
                    tick = (b, e, a, dt) =>
                    {
                        double r = Num(KitShared.Get(KitShared.Get(O(e.def, "raw"), "stats"), "rawRangeRadius"), 1.6);
                        if (r == 0) r = 1.6;
                        b.Fx("explode", M("x", e.x, "y", e.y, "r", r, "kind", "boil"));
                        foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, r))
                        {
                            if (u.isFlying) continue;
                            EnemyContent.Hurt(b, e, u, e.s.atk * (EnemyContent.T(ab, "aoe.atk_scale") ?? 1), "arts");
                            EnemyContent.Elem(b, e, u, "burn", e.s.atk * (EnemyContent.T(ab, "aoe.ep_damage_ratio") ?? 0));
                        }
                        return null;
                    },
                },
            });
        }
    }
}
