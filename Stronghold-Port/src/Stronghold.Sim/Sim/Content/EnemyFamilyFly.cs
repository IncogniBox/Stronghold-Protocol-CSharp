// Stronghold.Sim / Content/EnemyFamilyFly.cs
//
// 逐行移植自原工程 server/sim/content/enemies/fly.js（FLY 飞行家族）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilyFly
    {
        const double BOMB_REACH = 1;
        public const double BOMBD_RELEASE = 8.0 / 30.0;
        public const double BOMBD_POST_DELAY = 0.667;
        const double SHELL_FLIGHT = 3, SHELL_RADIUS = 1.2;
        static readonly double SHELL_REACH = SHELL_RADIUS + Constants.ALLY_COLLIDER_RADIUS;
        const double GRAB_RADIUS_SCALE = 2.5, GRAB_MAX_PREY = 3, GRAB_DELAY = 0.5;
        const double BUGS_PER_CAST = 3;
        const double SEED_PROJECTILE_SPEED = 10;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        /// <summary>远眺：被击倒后暴露范围内所有己方。</summary>
        static List<EnemyAbility> KitExposeOnDeath(EnemyAbilities ab)
        {
            double dur = EnemyContent.T(ab, "Expose.weak[limit]") ?? 0;
            double scale = EnemyContent.T(ab, "Expose.damage_scale") ?? 1;
            double r = EnemyContent.T(ab, "Expose.range_radius") ?? 1;
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) != "killed") return null;
                        b.Fx("explode", M("x", e.x, "y", e.y, "r", r, "kind", "expose"));
                        foreach (var u in b.AlliesInRadius(e.x, e.y, r)) EnemyContent.Expose(b, u, dur, scale);
                        return null;
                    },
                },
            };
        }

        /// <summary>假想敌：黑云。</summary>
        static List<EnemyAbility> KitBlackCloud(EnemyAbilities ab, Unit e0)
        {
            ab.sk.TryGetValue("KillOthers", out var k);
            ab.sk.TryGetValue("FireWeapon", out var f);
            double maxAmmo = Math.Min(Limits.FieldCap("enemy.sp.maxSp"),
                Math.Max(1, Num(KitShared.Get(KitShared.Get(O(e0?.def, "raw"), "sp"), "maxSp"), 3)));
            double grabR = (k != null ? Num(KitShared.Get(k.bb, "range_radius"), 1.5) : 1.5) * GRAB_RADIUS_SCALE;
            double dur = k != null ? Num(KitShared.Get(k.bb, "duration"), 4) : 4;
            bool IsPrey(Unit e, Unit o)
                => !ReferenceEquals(o, e) && o.alive && !o.hidden && o.isFlying
                   && Convert.ToString(KitShared.Get(o.def, "rank"), System.Globalization.CultureInfo.InvariantCulture) == "NORMAL"
                   && !o.isBoss && o.FindBuff("ab:devoured") == null;
            List<Unit> Prey(Battle b, Unit e)
                => b.EnemiesInRadius(e.x, e.y, grabR).Where(o => IsPrey(e, o)).ToList();
            var grab = EnemyArchetypes.Skill(k, (b, e, a) =>
            {
                var list = Prey(b, e).OrderBy(p => DetMath.Hypot(p.x - e.x, p.y - e.y)).Take((int)GRAB_MAX_PREY).ToList();
                if (list.Count == 0) return;
                b.AddBuff(e, M("key", "ab:grabbing", "duration", dur, "flags", M("bind", true, "noMove", true)));
                b.Fx("beam", M("x", e.x, "y", e.y, "from", (double)e.id, "to", (double)list[0].id, "kind", "devour"));
                b.After(GRAB_DELAY, (bb2, __) =>
                {
                    if (!e.alive) return;
                    foreach (var o in list)
                    {
                        if (!o.alive) continue;
                        b.AddBuff(o, M("key", "ab:devoured", "duration", dur, "visible", true,
                            "flags", M("bind", true, "noMove", true, "disarm", true)));
                        b.After(dur, (bb3, ___) =>
                        {
                            if (!o.alive || !e.alive) return;
                            double gain = Num(KitShared.Get(k.bb, "sp"), 1);
                            double cap = Limits.BbCap("sp");
                            double step = gain > cap ? cap : gain;
                            var eab = EnemyContent.AbOf(b, e);
                            eab.ammo = Math.Min(maxAmmo, (eab.ammo ?? 0) + step);
                            b.Kill(o, null);
                        }, e);
                    }
                }, e);
            }, cond: (b, e, a) => Prey(b, e).Count > 0, sil: true);
            var salvo = EnemyArchetypes.Skill(f, (b, e, a) =>
            {
                var eab = EnemyContent.AbOf(b, e);
                double hits = Math.Min(maxAmmo, Math.Floor(eab.ammo ?? 0));
                if (!(hits > 0)) return;
                eab.ammo = 0;
                for (int i = 0; i < hits; i++)
                {
                    var t = b.rng.Pick(EnemyContent.AllTargets(b, e));
                    if (t == null) break;
                    b.Fx("beam", M("x", e.x, "y", e.y, "from", (double)e.id, "to", (double)t.id, "kind", "fireWeapon"));
                    EnemyContent.Hurt(b, e, t, e.s.atk * Num(KitShared.Get(f.bb, "atk_scale"), 1), "phys");
                }
            }, cond: (b, e, a) => (EnemyContent.AbOf(b, e).ammo ?? 0) >= Math.Max(1, Num(f?.sp ?? 1))
                                  && EnemyContent.AllTargets(b, e).Count > 0, sil: true, atk: true, clip: 2, own: true);
            var list = new List<EnemyAbility>();
            if (grab != null) list.Add(grab);
            if (salvo != null) list.Add(salvo);
            return list;
        }

        /// <summary>“萨科塔之眼”：不攻击飞行；命中时夺走 1 发弹药。</summary>
        static List<EnemyAbility> KitSteal(EnemyAbilities ab)
        {
            double n = EnemyContent.T(ab, "DamageOrBullet.attack@minus_bullet") ?? 1;
            return new List<EnemyAbility>
            {
                EnemyArchetypes.SelfFear(ab),
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) e.profile.canTarget = u => !u.isFlying;
                        return null;
                    },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (c.dmg == null || !c.dmg.isAttack) return null;
                        var t = c.target;
                        if (t == null) return null;
                        if (t.skill != null && t.skill.active && t.skill.kind == "ammo" && t.skill.ammoLeft > 0)
                        {
                            t.skill.ammoLeft = Math.Max(0, t.skill.ammoLeft - n);
                            if (t.skill.ammoLeft <= 0) t.skill.End("ammo");
                        }
                        else if (t.trait != null && t.trait.TryGetValue("ammo", out var am) && Num(am) > 0)
                            t.trait["ammo"] = Math.Max(0, Num(am) - n);
                        else return null;
                        c.dmg.cancel = true;
                        b.Fx("steal", M("x", t.x, "y", t.y, "id", (double)t.id, "from", (double)e.id));
                        return null;
                    },
                },
            };
        }

        /// <summary>“萨科塔昂首”【祈祷邀约】：全场己方攻速减益。</summary>
        static List<EnemyAbility> KitRoar(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("Roar", out var s);
            var list = new List<EnemyAbility> { EnemyArchetypes.SelfFear(ab) };
            var skill = EnemyArchetypes.Skill(s, (b, e, a) =>
            {
                b.Fx("telegraph", M("x", e.x, "y", e.y, "r", 99.0, "kind", "roar", "id", (double)e.id));
                foreach (var u in EnemyContent.FieldAllies(b, e))
                    if (!u.isFlying)
                        b.AddBuff(u, M("key", "ab:roar", "duration", Num(KitShared.Get(s?.bb, "duration")),
                            "refresh", "extend", "mods", M("aspd", Num(KitShared.Get(s?.bb, "attack_speed"))), "visible", true));
            }, sil: true);
            if (skill != null) list.Add(skill);
            return list;
        }

        /// <summary>暴鸰 投弹：一次炸弹（目标 + 周围八格），之后移速最终 +200%。</summary>
        static List<EnemyAbility> KitBombd(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("boomb", out var s);
            double ms = s != null ? Num(KitShared.Get(s.bb, "move_speed")) : 0;
            double Reach(Unit e) => e.@base.TryGetValue("rangeRadius", out var r) && r != 0 ? r : 2;
            void Land(Battle b, Unit e, double atk, Unit t, double x, double y)
            {
                int r = t != null ? t.tileR : (int)Math.Floor(y + 0.5);
                int c = t != null ? t.tileC : (int)Math.Floor(x + 0.5);
                b.Fx("explode", M("x", x, "y", y, "r", BOMB_REACH + 0.5, "kind", "bomb", "tiles", "box"));
                if (t != null) EnemyContent.Hurt(b, e, t, atk, "phys");
                foreach (var u in EnemyContent.AreaAlliesInTiles(b, e, r, c, "box", (int)BOMB_REACH))
                    if (!ReferenceEquals(u, t)) EnemyContent.Hurt(b, e, u, atk, "phys", tags: new[] { "splash" });
            }
            void Finish(Battle b, Unit e)
            {
                if (!e.alive) return;
                e.pauseUntil = b.time;
                if (ms > 0) b.AddBuff(e, M("key", "ab:bombRun", "mods", M("moveMul", ms), "persist", true));
            }
            EnemyAbility active = null;
            Sched rel = null;
            void Interrupt(Battle b, Unit e)
            {
                var a = active;
                var r = rel;
                active = null;
                rel = null;
                r?.Cancel();
                e.pauseUntil = b.time;
                if (a != null) a.left = Math.Max(Constants.TICK, Num(KitShared.Get(s, "cd"), 1));
            }
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) e.profile.noAttack = true;
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (active != null && e.s.flags.TryGetValue("stun", out var st) && st) Interrupt(b, e);
                        return null;
                    },
                },
            };
            var skill = EnemyArchetypes.Skill(s, (b, e, a) =>
            {
                var t = EnemyContent.ByPriority(e, EnemyContent.TargetsNear(b, e, Reach(e))).FirstOrDefault();
                if (t == null) return;
                a.cd = double.PositiveInfinity;
                a.left = double.PositiveInfinity; // 仅能触发一次
                e.skillAnimUntil = -1;
                e.pauseUntil = Math.Max(e.pauseUntil, b.time + BOMBD_RELEASE + 10 + BOMBD_POST_DELAY);
                bool landed = false, waited = false;
                void Done()
                {
                    if (landed && waited) Finish(b, e);
                }
                active = a;
                rel = b.After(BOMBD_RELEASE, (bb2, __) =>
                {
                    if (active != null && e.alive && e.s.flags.TryGetValue("stun", out var st2) && st2)
                    {
                        Interrupt(b, e);
                        return;
                    }
                    active = null;
                    rel = null;
                    if (!e.alive) return;
                    double atk = e.s.atk;
                    b.Ev(KitShared.L("atk", (double)e.id, (double)t.id, "droneBomb"));
                    EnemyContent.SetForm(b, e, "bombed");
                    b.AddProjectile(new Projectile
                    {
                        fromUnit = e, target = t, speed = Constants.PROJECTILE_SPEEDS.droneBomb,
                        visual = "droneBomb", source = e, hitDead = true,
                        onHit = c =>
                        {
                            Land(b, e, atk, c.target, c.x, c.y);
                            landed = true;
                            Done();
                        },
                    });
                    b.After(BOMBD_POST_DELAY, (bb3, ___) => { waited = true; Done(); }, e);
                }, e);
            }, cond: (b, e, a) => EnemyContent.TargetsNear(b, e, Reach(e)).Count > 0);
            if (skill != null) list.Add(skill);
            return list;
        }

        /// <summary>帝国炮火先兆者：普通攻击是 3 秒后落地的炮弹。</summary>
        static List<EnemyAbility> KitShell()
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab) =>
                    {
                        if (e.profile != null) { e.profile.deferHit = true; e.profile.shot = "mortar"; }
                        return null;
                    },
                    attack = (ctx, b, e, a, ab) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        double atk = e.s.atk * (e.profile != null && e.profile.atkScale != null ? e.profile.atkScale.Value : 1);
                        foreach (var t in KitShared.Get(c, "targets") as List<Unit> ?? new List<Unit>())
                        {
                            double x = t.x, y = t.y;
                            b.Fx("bombardShell", M("x", x, "y", y, "id", (double)e.id, "r", SHELL_REACH, "t", SHELL_FLIGHT));
                            b.After(SHELL_FLIGHT, (bb2, __) =>
                            {
                                b.Fx("bombard", M("x", x, "y", y, "r", SHELL_REACH, "kind", "emppnt"));
                                foreach (var u in EnemyContent.AreaAllies(b, e, x, y, SHELL_REACH))
                                    EnemyContent.Hurt(b, null, u, atk, "phys", isSkill: false, tags: new[] { "shell" });
                            });
                        }
                        return null;
                    },
                },
            };
        }

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;
            Add("enemy_1017_defdrn", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.EnemyAura(EnemyContent.T(ab, "defup.range_radius") ?? 2.5, "ab:defdrn",
                    new Dictionary<string, double>(StringComparer.Ordinal) { ["defFlat"] = EnemyContent.T(ab, "defup.def") ?? 0 }),
            });
            Add("enemy_1355_mrfly", (ab, e, b) => MrflyKit(ab, e));
            Add("enemy_1355_mrfly_2", (ab, e, b) => MrflyKit(ab, e));
            Add("enemy_1042_frostd", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.AllyAura(EnemyContent.T(ab, "defup.range_radius") ?? 2.5, "ab:frost",
                    new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["aspd"] = (EnemyContent.T(ab, "atkSpeedDown.attack_speed") ?? 0) * 100,
                    }),
            });
            Add("enemy_1040_bombd", (ab, e, b) => KitBombd(ab));
            Add("enemy_10083_hlbird", (ab, e, b) => EnemyArchetypes.KitSelfFear(ab));
            Add("enemy_10084_hlegle", (ab, e, b) => KitSteal(ab));
            Add("enemy_10085_hllevi_2", (ab, e, b) => KitRoar(ab));
            Add("enemy_1407_hummbd", (ab, e, b) => KitExposeOnDeath(ab));
            Add("enemy_9009_acfort", (ab, e, b) => KitBlackCloud(ab, e));
            Add("enemy_1112_emppnt", (ab, e, b) => KitShell());
            Add("enemy_1112_emppnt_2", (ab, e, b) => KitShell());
            Add("enemy_1321_wdarft", (ab, e, b) =>
            {
                ab.sk.TryGetValue("BornBugs", out var sk);
                var list = new List<EnemyAbility>();
                var s = EnemyArchetypes.Skill(sk, (bb2, e2, a) =>
                {
                    EnemyContent.SpawnChildren(bb2, e2, "enemy_1269_nhfly", BUGS_PER_CAST);
                });
                if (s != null) list.Add(s);
                return list;
            });
            Add("enemy_1269_nhfly", (ab, e, b) => KitSeed());
        }

        static List<EnemyAbility> MrflyKit(EnemyAbilities ab, Unit e0)
        {
            double r = e0 != null && e0.@base.TryGetValue("rangeRadius", out var rr) && rr != 0 ? rr : 2.5;
            return new List<EnemyAbility>
            {
                EnemyArchetypes.EnemyAura(r, "ab:mrfly",
                    new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["resFlat"] = EnemyContent.T(ab, "magdef_add.magic_resistance") ?? 0,
                    }),
            };
        }

        /// <summary>枯朽之种：自毁时变成弹道。</summary>
        static List<EnemyAbility> KitSeed()
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab) =>
                    {
                        if (e.profile != null) e.profile.noAttack = true;
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (a.shot != null || EnemyContent.UnbalancedNow(b, e)) return null;
                        double r = e.@base.TryGetValue("rangeRadius", out var rr) && rr != 0 ? rr : 1;
                        var l = EnemyContent.TargetsNear(b, e, r)
                            .OrderBy(p => DetMath.Hypot(p.x - e.x, p.y - e.y)).ToList();
                        if (l.Count == 0) return null;
                        var target = l[0];
                        double atk = e.s.atk;
                        b.AddBuff(e, M("key", "ab:dive", "flags", M("noMove", true, "untargetable", true,
                            "invulnerable", true, "unblockable", true)));
                        a.shot = b.AddProjectile(new Projectile
                        {
                            fromUnit = e, target = target, speed = SEED_PROJECTILE_SPEED, source = e, hitDead = true,
                            onHit = h =>
                            {
                                e.x = h.x;
                                e.y = h.y;
                                if (h.target != null) EnemyContent.Hurt(b, e, h.target, atk, "phys");
                                b.Fx("explode", M("x", h.x, "y", h.y, "r", 0.5, "kind", "seed"));
                                b.Kill(e, null);
                            },
                        });
                        b.On("tick", (_, __) =>
                        {
                            if (!e.alive) return;
                            if (!b.projectiles.list.Contains(a.shot)) { b.Kill(e, null); return; }
                            e.x = a.shot.x;
                            e.y = a.shot.y;
                        }, 0, e);
                        return null;
                    },
                },
            };
        }
    }
}
