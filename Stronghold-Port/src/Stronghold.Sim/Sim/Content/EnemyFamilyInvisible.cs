// Stronghold.Sim / Content/EnemyFamilyInvisible.cs
//
// 逐行移植自原工程 server/sim/content/enemies/invisible.js（INVISIBLE 隐匿家族的 kits）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilyInvisible
    {
        const double ACBUNN_TARGETS = 3;
        const double CROSS_REACH = 6, CROSS_SKILL = 2.5, CROSS_CHARGE = 1.4;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        static List<EnemyAbility> KitCrossbow(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("CrossAttack", out var s);
            List<Unit> Aligned(Battle b, Unit e)
                => b.Allies().Where(u => Targeting.CanTargetAlly(e, u, true)
                    && (Math.Abs(u.y - e.y) < 0.5 || Math.Abs(u.x - e.x) < 0.5)
                    && DetMath.Hypot(u.x - e.x, u.y - e.y) <= CROSS_REACH).ToList();
            Unit Nearest(Unit e, List<Unit> l)
                => l.OrderBy(p => DetMath.Hypot(p.x - e.x, p.y - e.y)).FirstOrDefault();
            var list = new List<EnemyAbility> { EnemyArchetypes.Stealth() };
            var skill = EnemyArchetypes.Skill(s, (b, e, a) =>
            {
                var t = Nearest(e, Aligned(b, e));
                if (t == null) return;
                var bb = s?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double dx = Math.Sign((int)Math.Floor(t.x - e.x + 0.5));
                double dy = Math.Sign((int)Math.Floor(t.y - e.y + 0.5));
                b.AddBuff(e, M("key", "ab:revealed", "duration", CROSS_SKILL, "flags", M("reveal", true)));
                b.AddBuff(e, M("key", "ab:aim", "duration", CROSS_SKILL, "flags", M("noMove", true, "disarm", true)));
                b.After(CROSS_CHARGE, (bb2, __) =>
                {
                    if (!e.alive || e.hidden || (e.s.flags.TryGetValue("stun", out var st) && st)
                        || (e.s.flags.TryGetValue("silence", out var si) && si)) return;
                    var tt = Nearest(e, Aligned(b, e).Where(u =>
                        Math.Sign((int)Math.Floor(u.x - e.x + 0.5)) == dx
                        && Math.Sign((int)Math.Floor(u.y - e.y + 0.5)) == dy).ToList());
                    if (tt == null) return;
                    b.AddProjectile(new Projectile
                    {
                        fromUnit = e, target = tt, speed = 12, visual = "enemy", source = e,
                        onHit = c =>
                        {
                            if (c.target == null || !c.target.alive) return;
                            EnemyContent.Hurt(b, e, c.target, e.s.atk * Num(KitShared.Get(bb, "atk_scale"), 1), "arts");
                            if (Num(KitShared.Get(bb, "stun")) > 0 && c.target.alive)
                                b.ApplyStatus(c.target, "stun", new StatusOpts { duration = Num(KitShared.Get(bb, "stun")), source = e });
                        },
                    });
                }, e);
            }, cond: (b, e, a) => Aligned(b, e).Count > 0, sil: true, atk: true, clip: 0, own: true);
            if (skill != null) list.Add(skill);
            return list;
        }

        /// <summary>山海众头目 / 秘使：隐匿每次生效后获得强击标记。</summary>
        static List<EnemyAbility> KitShadowKiller(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("InvisibleCombat", out var combat);
            double scale = Num(KitShared.Get(combat?.bb, "atk_scale"), 1);
            if (scale == 0) scale = 1;
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Stealth(),
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) => { a.power = true; a.on = true; return null; },
                    tick = (b, e, a, dt) =>
                    {
                        bool on = Targeting.EnemyStealthed(e);
                        if (on && !a.on) a.power = true;
                        a.on = on;
                        return null;
                    },
                    before = (ctx, b, e, a, ab2) =>
                    {
                        if (a.power) EnemyContent.CastSlot(b, e, combat);
                        return null;
                    },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (a.power && c.dmg != null && c.dmg.isAttack) c.dmg.amount *= scale;
                        return null;
                    },
                    attack = (ctx, b, e, a, ab2) => { a.power = false; return null; },
                },
            };
        }

        /// <summary>节日爵士乐手：隐匿期间不攻击；失去隐匿后反击，狂欢式演奏锁定引导。</summary>
        static List<EnemyAbility> KitJazz(EnemyAbilities ab, Unit e0)
        {
            ab.sk.TryGetValue("fire", out var s);
            double r = Num(KitShared.Get(KitShared.Get(O(e0?.def, "raw"), "stats"), "rawRangeRadius"), 2.5);
            if (r == 0) r = 2.5;
            bool Revealed(Unit u) => !Targeting.EnemyStealthed(u);
            var list = new List<EnemyAbility>
            {
                EnemyArchetypes.Stealth(),
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) { e.profile.noAttack = true; e.profile.melee = true; }
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (e.profile != null) e.profile.noAttack = !Revealed(e);
                        return null;
                    },
                },
            };
            if (s != null)
            {
                var ch = new EnemyAbility
                {
                    sil = true, cd = s.cd, icd = s.icd, sk = s, atk = true, clip = 0, own = true,
                    cond = (b, e, a) =>
                        Revealed(e)
                        && !(e.mem.TryGetValue("jazzChannel", out var jc) && jc is Sched js && !js.cancelled)
                        && EnemyContent.TargetsNear(b, e, r).Count > 0,
                    fire = (b, e, a) =>
                    {
                        double dur = Num(KitShared.Get(s.bb, "enemy_cnvsax[cd].duration"));
                        double iv = KitShared.Get(s.bb, "hit_interval") is double hv ? hv : 0.5;
                        var t = EnemyContent.ByPriority(e, EnemyContent.TargetsNear(b, e, r)).FirstOrDefault();
                        if (t == null || !(dur > 0) || !(iv > 0)) return;
                        double n = Math.Max(1, Math.Floor(dur / iv + 1e-9));
                        var buff = b.AddBuff(e, M("key", "ab:channel", "duration", dur, "flags", M("disarm", true)));
                        double k = 0;
                        Sched h = null;
                        void End()
                        {
                            h?.Cancel();
                            e.mem["jazzChannel"] = null;
                            if (buff != null) b.RemoveBuff(e, buff);
                        }
                        h = b.Every(iv, (bb2, __) =>
                        {
                            if (!e.alive || (e.s.flags.TryGetValue("silence", out var si) && si) || !t.alive || !t.deployed)
                            {
                                End();
                                return;
                            }
                            b.Fx("beam", M("x", e.x, "y", e.y, "from", (double)e.id, "to", (double)t.id, "kind", "jazzFire"));
                            EnemyContent.Hurt(b, e, t, e.s.atk * Num(KitShared.Get(s.bb, "atk_scale")), "arts");
                            EnemyContent.Elem(b, e, t, "burn", e.s.atk * Num(KitShared.Get(s.bb, "ep_damage_ratio")));
                            if (++k >= n) End();
                        }, e);
                        e.mem["jazzChannel"] = h;
                    },
                };
                list.Add(ch);
            }
            return list;
        }

        /// <summary>深池伙友影刃精英：卫队精英旁边 BAT 缩短。</summary>
        static List<EnemyAbility> KitShadowBlade(EnemyAbilities ab)
        {
            double bat = EnemyContent.T(ab, "traitAbility.base_attack_time") ?? 0;
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Stealth(),
                new EnemyAbility
                {
                    iv = 0.5,
                    tick = (b, e, a, dt) =>
                    {
                        var partner = b.EnemiesInRadius(e.x, e.y, 3)
                            .FirstOrDefault(o => o.defId != null && System.Text.RegularExpressions.Regex.IsMatch(o.defId, "enemy_1174_duholy"));
                        double rr = 1.1;
                        if (partner != null && partner.mem.TryGetValue("ab", out var pav) && pav is EnemyAbilities pab)
                            rr = EnemyContent.T(pab, "traitAbility.range_radius") ?? 1.1;
                        if (partner != null && DetMath.Hypot(partner.x - e.x, partner.y - e.y) <= rr + 1e-9
                            && e.@base["bat"] > 0)
                            EnemyContent.AuraBuff(b, e, "ab:shadowSync", 0.5,
                                new Dictionary<string, double>(StringComparer.Ordinal) { ["batPct"] = bat / e.@base["bat"] });
                        return null;
                    },
                },
            };
        }

        /// <summary>假想敌：骨刺 — 普攻索敌不受阻挡影响；不攻击飞行；隐匿期间 3 个目标。</summary>
        static List<EnemyAbility> KitBoneSpike()
        {
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Stealth(),
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab) =>
                    {
                        if (e.profile != null)
                        {
                            e.profile.blockFree = true;
                            e.profile.canTarget = u => !u.isFlying;
                        }
                        return null;
                    },
                    before = (ctx, b, e, a, ab) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!Targeting.EnemyStealthed(e)) return null;
                        var l = EnemyContent.ByPriority(e, EnemyContent.TargetsNear(b, e, e.@base["rangeRadius"] + Constants.ALLY_COLLIDER_RADIUS)
                            .Where(u => e.profile == null || e.profile.canTarget == null || e.profile.canTarget(u)).ToList());
                        if (l.Count > 0) c.targets = l.Take((int)ACBUNN_TARGETS).ToList();
                        return null;
                    },
                },
            };
        }

        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            EnemyContent.EnemyKitBuilder StealthKit = (ab, e, b) => new List<EnemyAbility> { EnemyArchetypes.Stealth() };
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;
            Add("enemy_1009_lurker", StealthKit);
            Add("enemy_1019_jshoot", StealthKit);
            Add("enemy_1019_jshoot_2", StealthKit);
            Add("enemy_1023_jmage", StealthKit);
            Add("enemy_1283_sgkill", StealthKit);
            Add("enemy_1283_sgkill_2", StealthKit);
            Add("enemy_1299_ymkilr", (ab, e, b) => KitShadowKiller(ab));
            Add("enemy_1299_ymkilr_2", (ab, e, b) => KitShadowKiller(ab));
            Add("enemy_1389_winbab_2", StealthKit);
            Add("enemy_1404_msnip", (ab, e, b) => KitCrossbow(ab));
            Add("enemy_10031_cnvsld", StealthKit);
            Add("enemy_10034_cnvsax", (ab, e, b) => KitJazz(ab, e));
            Add("enemy_10042_prtrop", StealthKit);
            Add("enemy_10042_prtrop_2", StealthKit);
            Add("enemy_9008_acbunn", (ab, e, b) => KitBoneSpike());
            Add("enemy_1175_dushdo_2", (ab, e, b) => KitShadowBlade(ab));
            Add("enemy_2034_sythef", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Stealth(),
                EnemyArchetypes.OnHitStatus("stun", EnemyContent.T(ab, "Combat.attack@stun") ?? 0),
            });
            Add("enemy_2034_sythef_2", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Stealth(),
                EnemyArchetypes.OnHitStatus("stun", EnemyContent.T(ab, "Combat.attack@stun") ?? 0),
            });
        }
    }
}
