// Stronghold.Sim / Content/EnemyFamilyLeaders.cs
//
// 逐行移植自原工程 server/sim/content/enemies/leaders.js（悬赏领袖：单形态 kitLeaderMisc + 多形态领袖）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilyLeaders
    {
        public const double TRANSLATOR_CHANGE = 2;
        static readonly string[] TRANSLATOR_IMMUNE = { "stun", "sleep", "cold", "freeze", "levitate", "fear" };

        const double SKULSR_GRENADE_SCALE = 0.26, SKULSR_DEFDOWN_DUR = 5;
        const double POMPEII_BLAST_RADIUS = 1.4;
        const double MCM_RANGE = 2.5, MCM_BOMB_DELAY = 2.17, MCM_BOMB_RADIUS = 3;
        const double RUSH_RADIUS = 3;
        const double C4_FUSE = 1, C4_RADIUS = 1;
        const double DRIFT_REACH = 1, SANDSTORM_RADIUS = 1;
        const double XI_CROSS_REACH = 2;
        const double WOLF_RANGE = 1.25, WOLF_AWE_RADIUS = 1.5, WOLF_AWE_ASPD = -50;
        const double ELK_FAIL_SCALE = 2;
        const double PLUGIN_TIMES_MAX = PluginLimits.PLUGIN_TIMES_MAX;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static double Tv(EnemyAbilities ab, string k, double d = 0) => EnemyContent.T(ab, k) ?? d;

        // ---- 共用 ----

        /// <summary>同一目标的第二段普通攻击（二连击）：同伤害类型，不再触发命中效果。</summary>
        static EnemyAbility DoubleHit(Func<Battle, Unit, EnemyAbility, bool> on,
            Func<DamagedCtx, Battle, Unit, Dictionary<string, object>> extra = null)
        {
            return new EnemyAbility
            {
                dealt = (ctx, b, e, a, ab) =>
                {
                    var c = (DamagedCtx)ctx;
                    if (!on(b, e, a) || c.target == null || !c.target.alive) return null;
                    var d = M("amount", e.s.atk, "type", c.dmg != null ? c.dmg.type : "phys", "canDodge", true,
                        "tags", KitShared.Tags("enemyAbility", "secondHit"));
                    if (extra != null)
                        foreach (var kv in extra(c, b, e)) d[kv.Key] = kv.Value;
                    b.DealDamage(e, c.target, b.MakeDamage(d));
                    return null;
                },
            };
        }

        static double SegDist(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy;
            double t = L > 0 ? Math.Max(0, Math.Min(1, ((px - ax) * dx + (py - ay) * dy) / L)) : 0;
            return DetMath.Hypot(px - (ax + t * dx), py - (ay + t * dy));
        }

        static void RefreshBarrier(EnemyAbility bar, Battle b, Unit e)
        {
            if (bar.meta != null && bar.meta.TryGetValue("refresh", out var f) && f is Action<Battle, Unit, EnemyAbility> act)
                act(b, e, bar);
        }

        // ---- 单形态 ----

        static List<EnemyAbility> KitDekght(EnemyAbilities ab)
        {
            double atk = Tv(ab, "triggerrage.atk"), aspd = Tv(ab, "triggerrage.attack_speed"), mv = Tv(ab, "triggerrage.move_speed");
            var ability = new EnemyAbility();
            ability.otherDeath = (ctx, b, e, a, ab2) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = KitShared.Get(c, "unit") as Unit;
                if (a.raged || u == null || ReferenceEquals(u, e)
                    || !System.Text.RegularExpressions.Regex.IsMatch(u.defId ?? "", "enemy_1513_dekght")) return null;
                a.raged = true;
                b.AddBuff(e, M("key", "ab:rage", "mods", M("atkPct", atk, "aspd", aspd, "moveMul", 1 + mv),
                    "persist", true, "visible", true));
                return null;
            };
            ability.spawn = (ctx, b, e, a, ab2) => { EnemyContent.WatchDeaths(b, e); return null; };
            return new List<EnemyAbility> { ability };
        }

        static List<EnemyAbility> KitLeaderMisc(string key, EnemyAbilities ab, Unit e0)
        {
            var list = new List<EnemyAbility>();
            switch (key)
            {
                case "enemy_1050_lslime":
                {
                    double dotDmg = Tv(ab, "dot.damage"), dotIv = Tv(ab, "dot.interval", 1), dotDur = Tv(ab, "dot.duration");
                    list.Add(EnemyArchetypes.MaxTargets(4));
                    list.Add(EnemyArchetypes.LowHpBuff(Tv(ab, "selfbuff.hp_ratio", 0.5),
                        new Dictionary<string, double>(StringComparer.Ordinal) { ["aspd"] = Tv(ab, "selfbuff.attack_speed") }));
                    list.Add(new EnemyAbility
                    {
                        dealt = (ctx, b, e, a, ab2) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!(dotDur > 0) || c.target == null) return null;
                            b.AddBuff(c.target, M("key", "ab:burnDot", "duration", dotDur, "refresh", "replace",
                                "interval", dotIv, "visible", true,
                                "onTick", (BuffHook)((buff, bobj, unit) =>
                                    b.DealDamage(e, unit, b.MakeDamage(M("amount", dotDmg, "type", "arts",
                                        "canDodge", false, "ignoreSelect", true, "tags", KitShared.Tags("enemyAbility")))))));
                            return null;
                        },
                    });
                    list.Add(new EnemyAbility
                    {
                        iv = 0,
                        tick = (b, e, a, dt) =>
                        {
                            if (e.blockedBy == null) { a.held = 0; return null; }
                            if (!e.canAct) return null;
                            a.held += dt;
                            if (a.held + 1e-9 < Tv(ab, "rangedamage.interval", 10)) return null;
                            a.held = 0;
                            b.Fx("explode", M("x", e.x, "y", e.y, "r", POMPEII_BLAST_RADIUS, "kind", "selfBlast"));
                            foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, POMPEII_BLAST_RADIUS))
                                if (!u.isFlying)
                                    EnemyContent.Hurt(b, e, u, Tv(ab, "rangedamage.attack@damage"), "arts", tags: new[] { "splash" });
                            return null;
                        },
                    });
                    break;
                }
                case "enemy_1500_skulsr":
                {
                    double dd = -Tv(ab, "defdown.def");
                    list.Add(EnemyArchetypes.LowHpBuff(Tv(ab, "atkup.hp_ratio", 0.5),
                        new Dictionary<string, double>(StringComparer.Ordinal) { ["atkPct"] = Tv(ab, "atkup.atk") }));
                    list.Add(EnemyArchetypes.NoAirTargets());
                    list.Add(EnemyArchetypes.SplashAttack(new EnemyArchetypes.SplashOpts
                    {
                        scale = SKULSR_GRENADE_SCALE, tiles = 1, fxKind = "grenade",
                        onEach = (b, e, u) =>
                        {
                            if (dd != 0) b.ApplyStatus(u, "defDown", new StatusOpts { duration = SKULSR_DEFDOWN_DUR, source = e, value = dd });
                        },
                    }));
                    break;
                }
                case "enemy_1502_crowns":
                {
                    ab.sk.TryGetValue("blink", out var s);
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
                        EnemyArchetypes.BlinkForward(b, e, Num(KitShared.Get(s?.bb, "dist"), 1.5)),
                        cond: (b, e, a) => e.blockedBy != null, sil: true);
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_1504_cqbw":
                {
                    ab.sk.TryGetValue("C4", out var s);
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
                    {
                        double rr = Num(KitShared.Get(s?.bb, "range_radius"), e.@base["rangeRadius"]);
                        var l = EnemyContent.ByPriority(e, EnemyContent.TargetsNear(b, e, rr));
                        int n = e.hpRatio < 0.5 ? 2 : 1;
                        foreach (var t in l.Take(n))
                        {
                            double x = t.x, y = t.y;
                            b.Fx("telegraph", M("x", x, "y", y, "r", C4_RADIUS, "dur", C4_FUSE, "kind", "c4"));
                            b.After(C4_FUSE, (bb2, __) =>
                            {
                                b.Fx("explode", M("x", x, "y", y, "r", C4_RADIUS, "kind", "c4"));
                                foreach (var u in EnemyContent.TargetAndArea(t, EnemyContent.AreaAllies(b, e, x, y, C4_RADIUS)))
                                    EnemyContent.Hurt(b, e, u, e.s.atk * Num(KitShared.Get(s?.bb, "atk_scale"), 1), "phys");
                            });
                        }
                    }, cond: (b, e, a) => EnemyContent.TargetsNear(b, e,
                        Num(KitShared.Get(s?.bb, "range_radius"), e.@base["rangeRadius"])).Count > 0, atk: true, clip: 4.8, own: true);
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_1509_mousek":
                {
                    var bar = EnemyArchetypes.ArtsBarrier(Tv(ab, "shield.dynamic"), "ab:sandDef",
                        new Dictionary<string, double>(StringComparer.Ordinal) { ["defFlat"] = Tv(ab, "defup.def") });
                    list.Add(bar);
                    list.Add(EnemyArchetypes.LowHpBuff(Tv(ab, "enrage.hp_ratio", 0.5),
                        new Dictionary<string, double>(StringComparer.Ordinal) { ["dmgDealtMul"] = Tv(ab, "enrage.damage_scale", 1) }));
                    ab.sk.TryGetValue("DriftSand", out var ds);
                    ab.sk.TryGetValue("SandStorm", out var ss);
                    var drift = EnemyArchetypes.Skill(ds, (b, e, a) =>
                    {
                        var t = EnemyContent.AllTargets(b, e)
                            .OrderByDescending(p => p.s.maxHp).ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                            .FirstOrDefault();
                        if (t == null) return;
                        b.Fx("telegraph", M("x", (double)t.tileC, "y", (double)t.tileR, "r", DRIFT_REACH,
                            "kind", "driftSand", "tiles", "plus", "id", (double)e.id));
                        foreach (var u in EnemyContent.AreaAlliesInTiles(b, e, t.tileR, t.tileC, "plus", (int)DRIFT_REACH))
                            EnemyContent.Hurt(b, e, u, Num(KitShared.Get(ds?.bb, "damage")), "phys");
                    }, cond: (b, e, a) => EnemyContent.AllTargets(b, e).Count > 0, atk: true, clip: 2.333, own: true);
                    if (drift != null) list.Add(drift);
                    var storm = EnemyArchetypes.Skill(ss, (b, e, a) =>
                    {
                        var t = EnemyContent.AllTargets(b, e)
                            .OrderBy(p => p.s.maxHp).ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0)))
                            .FirstOrDefault();
                        if (t == null) return;
                        double dur = Num(KitShared.Get(ss?.bb, "duration")), x = t.x, y = t.y;
                        b.Fx("zone", M("x", x, "y", y, "r", SANDSTORM_RADIUS, "dur", dur, "kind", "sandStorm", "id", (double)e.id));
                        foreach (var u in EnemyContent.AreaAllies(b, e, x, y, SANDSTORM_RADIUS))
                            b.AddBuff(u, M("key", "ab:sandStorm", "duration", dur, "refresh", "replace", "interval", 1.0,
                                "visible", true, "mods", M("atkPct", Num(KitShared.Get(ss?.bb, "atk"))),
                                "onTick", (BuffHook)((buff, bobj, unit) =>
                                    b.DealDamage(e, unit, b.MakeDamage(M("amount", Num(KitShared.Get(ss?.bb, "damage")),
                                        "type", "arts", "canDodge", false, "ignoreSelect", true,
                                        "tags", KitShared.Tags("enemyAbility", "sandStorm")))))));
                    }, cond: (b, e, a) => EnemyContent.AllTargets(b, e).Count > 0, atk: true, clip: 1.333, own: true);
                    if (storm != null) list.Add(storm);
                    break;
                }
                case "enemy_1511_mdrock":
                {
                    ab.sk.TryGetValue("RefreshShield", out var s);
                    var bar = EnemyArchetypes.ArtsBarrier(
                        s != null ? Num(KitShared.Get(s.bb, "dynamic")) : Tv(ab, "shield.dynamic"), "ab:rockPower",
                        new Dictionary<string, double>(StringComparer.Ordinal)
                        {
                            ["hpPct"] = (s != null ? Num(KitShared.Get(s.bb, "max_hp")) : 0) is double mh && mh != 0
                                ? mh : Tv(ab, "shield.max_hp"),
                            ["aspd"] = (s != null ? Num(KitShared.Get(s.bb, "attack_speed")) : 0) is double asp && asp != 0
                                ? asp : Tv(ab, "shield.attack_speed"),
                        });
                    list.Add(bar);
                    list.Add(new EnemyAbility
                    {
                        attack = (ctx, b, e, a, ab2) =>
                        {
                            b.AddBuff(e, M("key", "ab:rockCharge", "refresh", "stack", "stacks", 1.0, "maxStacks", 6.0,
                                "persist", true,
                                "mods", M("atkPct", Tv(ab, "charge.attack@enemy_mdrock_s_1[charge].atk") / 6)));
                            return null;
                        },
                    });
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) => RefreshBarrier(bar, b, e));
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_1513_dekght":
                {
                    ab.sk.TryGetValue("ChargeAttack", out var s);
                    list.AddRange(KitDekght(ab));
                    list.Add(new EnemyAbility
                    {
                        before = (ctx, b, e, a, ab2) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            var t = c.targets != null && c.targets.Count > 0 ? c.targets[0] : null;
                            if (t != null)
                                foreach (var u in EnemyContent.AreaAlliesInTiles(b, e, t.tileR, t.tileC, "plus", 1))
                                    if (!c.targets.Contains(u)) c.targets.Add(u);
                            return null;
                        },
                    });
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
                    {
                        var t = e.blockedBy;
                        if (t == null) return;
                        double dur = Num(KitShared.Get(s?.bb, "duration"));
                        int r = t.tileR, cc = t.tileC;
                        b.AddBuff(e, M("key", "ab:charging", "duration", dur, "visible", true, "flags", M("disarm", true)));
                        b.Fx("telegraph", M("x", (double)cc, "y", (double)r, "r", 1.0, "dur", dur,
                            "kind", "chargeAttack", "tiles", "plus", "id", (double)e.id));
                        b.After(dur, (bb2, __) =>
                        {
                            if (!e.alive || (e.s.flags.TryGetValue("stun", out var st) && st)) return;
                            b.Fx("explode", M("x", (double)cc, "y", (double)r, "r", 1.0, "kind", "chargeAttack", "tiles", "plus"));
                            double aoe = Num(KitShared.Get(s?.bb, "dekght[aoe].atk_scale"));
                            double use = aoe != 0 ? aoe : Num(KitShared.Get(s?.bb, "atk_scale"), 1);
                            foreach (var u in EnemyContent.AreaAlliesInTiles(b, e, r, cc, "plus", 1))
                                EnemyContent.Hurt(b, e, u, e.s.atk * use, "phys");
                        }, e);
                    }, cond: (b, e, a) => e.blockedBy != null && e.blockedBy.alive, atk: true, clip: 0);
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_1513_dekght_2":
                {
                    ab.sk.TryGetValue("TripleAttack", out var s);
                    list.AddRange(KitDekght(ab));
                    list.Add(EnemyArchetypes.MaxTargets(2));
                    List<Unit> Cands(Battle b, Unit e)
                        => EnemyContent.ByPriority(e, EnemyContent.TargetsNear(b, e,
                            e.@base["rangeRadius"] is double rr && rr != 0 ? rr : 2.5));
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
                    {
                        double delay = Num(KitShared.Get(s?.bb, "dekght_2[aoe].interval"));
                        double scale = Num(KitShared.Get(s?.bb, "dekght_2[aoe].atk_scale"), 1);
                        foreach (var t in Cands(b, e).Take(3))
                        {
                            int r = t.tileR, cc = t.tileC;
                            b.Fx("telegraph", M("x", (double)cc, "y", (double)r, "r", 1.0, "dur", delay,
                                "kind", "blastArrow", "tiles", "plus", "id", (double)e.id));
                            b.After(delay, (bb2, __) =>
                            {
                                if (!e.alive) return;
                                b.Fx("explode", M("x", (double)cc, "y", (double)r, "r", 1.0, "kind", "blastArrow", "tiles", "plus"));
                                foreach (var u in EnemyContent.TargetAndArea(t, EnemyContent.AreaAlliesInTiles(b, e, r, cc, "plus", 1)))
                                    EnemyContent.Hurt(b, e, u, e.s.atk * scale, "arts");
                            }, e);
                        }
                    }, cond: (b, e, a) => Cands(b, e).Count > 0, atk: true, clip: 1.667, own: true);
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_1539_reid":
                {
                    ab.sk.TryGetValue("Rush", out var rush);
                    list.Add(EnemyArchetypes.LowHpBuff(Tv(ab, "atkup.hp_ratio", 0.5),
                        new Dictionary<string, double>(StringComparer.Ordinal)
                        {
                            ["atkPct"] = EnemyContent.T(ab, "AtkUp.atk", "atkup.atk") ?? 0,
                        }));
                    list.Add(EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts
                    {
                        dur = Tv(ab, "Reborn.duration"),
                        hpRatio = Tv(ab, "Reborn.hp_ratio", 0.5),
                        invincible = Tv(ab, "Reborn.invincible"),
                    }));
                    var sk = EnemyArchetypes.Skill(rush, (b, e, a) =>
                    {
                        b.AddBuff(e, M("key", "ab:rush", "duration", Num(KitShared.Get(rush?.bb, "duration")),
                            "refresh", "replace", "visible", true,
                            "mods", M("moveMul", 1 + Num(KitShared.Get(rush?.bb, "move_speed")))));
                        b.Fx("charge", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "avengerRush"));
                    }, cond: (b, e, a) =>
                    {
                        if (e.blockedBy != null) return false;
                        var keys = EnemyArchetypes.PathKeysAhead(e);
                        return EnemyContent.TargetsNear(b, e, RUSH_RADIUS)
                            .Any(u => u.ground && keys.Contains(u.tileR * Constants.COLS + u.tileC));
                    });
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_2003_rockman":
                {
                    ab.sk.TryGetValue("StunAttack", out var s);
                    List<Unit> Cands(Battle b, Unit e)
                        => EnemyContent.TargetsNear(b, e,
                            Num(KitShared.Get(KitShared.Get(O(e.def, "raw"), "stats"), "rawRangeRadius"), 2.5) is double rr && rr != 0
                                ? rr : 2.5).Where(u => !(u.s.flags.TryGetValue("stun", out var st) && st)).ToList();
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
                    {
                        var t = EnemyContent.ByPriority(e, Cands(b, e)).FirstOrDefault();
                        if (t == null) return;
                        b.AddProjectile(new Projectile
                        {
                            fromUnit = e, target = t, speed = 8, visual = "lob", source = e,
                            onHit = c =>
                            {
                                if (c.target == null || !c.target.alive) return;
                                EnemyContent.Hurt(b, e, c.target, e.s.atk * Num(KitShared.Get(s?.bb, "atk_scale"), 1), "phys");
                                if (c.target.alive)
                                    b.ApplyStatus(c.target, "stun", new StatusOpts { duration = Num(KitShared.Get(s?.bb, "stun")), source = e });
                            },
                        });
                    }, cond: (b, e, a) => Cands(b, e).Count > 0, atk: true, clip: 2.333, own: true);
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_2004_balloon":
                {
                    ab.sk.TryGetValue("TakeOff", out var s);
                    const double BRAKE_UP = 1.5, LANDING = 1.333;
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
                    {
                        b.AddBuff(e, M("key", "ab:takeoff", "duration", Num(KitShared.Get(s?.bb, "duration")),
                            "flags", M("unblockable", true, "float", true, "noDisplace", true),
                            "mods", M("moveMul", 1 + Num(KitShared.Get(s?.bb, "balloon_s[fly].move_speed"))),
                            "visible", true,
                            "onExpire", (BuffHook)((buff, bobj, unit) =>
                            {
                                if (unit.alive)
                                    ((Battle)bobj).AddBuff(unit, M("key", "ab:landing", "duration", LANDING,
                                        "flags", M("unblockable", true), "mods", M("moveMul", 0.1)));
                            })));
                        b.AddBuff(e, M("key", "ab:takeoffBrake", "duration", BRAKE_UP, "mods", M("moveMul", 0.1)));
                        b.Fx("telegraph", M("x", e.x, "y", e.y, "r", 0.5, "kind", "takeoff", "id", (double)e.id));
                    }, cond: (b, e, a) => e.blockedBy != null);
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_2005_axetro":
                {
                    list.Add(new EnemyAbility
                    {
                        attack = (ctx, b, e, a, ab2) =>
                        {
                            a.last = b.time;
                            b.AddBuff(e, M("key", "ab:axeStack", "refresh", "stack", "stacks", 1.0,
                                "maxStacks", Tv(ab, "atkup.max_stack_cnt", 1), "persist", true,
                                "mods", M("atkPct", Tv(ab, "atkup.atk"), "aspd", Tv(ab, "atkup.attack_speed"))));
                            return null;
                        },
                        iv = 0.5,
                        tick = (b, e, a, dt) =>
                        {
                            if (a.last != null && b.time - a.last.Value >= Tv(ab, "checker.delay", 4))
                            {
                                a.last = null;
                                b.RemoveBuff(e, "ab:axeStack");
                            }
                            return null;
                        },
                    });
                    break;
                }
                case "enemy_2008_flking":
                {
                    ab.sk.TryGetValue("refreshshield", out var s);
                    list.Add(EnemyArchetypes.NoAirTargets());
                    list.Add(EnemyArchetypes.SplashAttack(new EnemyArchetypes.SplashOpts
                    {
                        scale = Tv(ab, "atkdown.atk_scale", 1), tiles = 1,
                    }));
                    list.Add(new EnemyAbility
                    {
                        iv = 0.5,
                        tick = (b, e, a, dt) =>
                        {
                            foreach (var u in b.Allies())
                            {
                                EnemyContent.AuraBuff(b, u, "ab:tombstone", 0.5,
                                    new Dictionary<string, double>(StringComparer.Ordinal) { ["atkMul"] = 0.5, ["defMul"] = 0.5 }, null, true);
                                b.AddBuff(u, M("key", "ab:tombRedeploy", "duration", 0.6, "refresh", "replace",
                                    "persist", true, "mods", M("redeployMul", 2)));
                            }
                            return null;
                        },
                    });
                    list.Add(new EnemyAbility
                    {
                        tick = (b, e, a, dt) =>
                        {
                            double dpp = Num(KitShared.Get(b.flags, "dpPerSec"));
                            foreach (var p in b.players) b.AddDp(p.playerId, -0.5 * dpp * dt);
                            return null;
                        },
                    });
                    var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
                        b.AddBuff(e, M("key", "ab:tombShield", "shield", e.s.maxHp * Num(KitShared.Get(s?.bb, "hp_ratio")), "persist", true)));
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_2048_smgrd":
                {
                    list.Add(new EnemyAbility
                    {
                        iv = 0.5,
                        tick = (b, e, a, dt) =>
                        {
                            foreach (var u in EnemyContent.AlliesInTiles(b, (int)Math.Floor(e.y + 0.5), (int)Math.Floor(e.x + 0.5), "box", 1))
                                EnemyContent.AuraBuff(b, u, "ab:blackFog", 0.5,
                                    new Dictionary<string, double>(StringComparer.Ordinal) { ["aspd"] = Tv(ab, "BlackFog.attack_speed") }, null, true);
                            return null;
                        },
                        hitOut = (ctx, b, e, a, ab2) =>
                        {
                            var c = (HitCtx)ctx;
                            var t = c.target;
                            if (c.dmg != null && c.dmg.isAttack && t != null && t.side == "ally"
                                && Math.Max(Math.Abs(t.tileR - (int)Math.Floor(e.y + 0.5)), Math.Abs(t.tileC - (int)Math.Floor(e.x + 0.5))) <= 1)
                                c.dmg.amount *= Tv(ab, "DamageUp.atk_scale", 1);
                            return null;
                        },
                    });
                    break;
                }
                case "enemy_2050_smsha":
                {
                    double cold = Tv(ab, "Attack.attack@freeze");
                    double n = Tv(ab, "Attack.attack@chain.max_target", 1);
                    double fall = Tv(ab, "Attack.attack@chain.atk_scale", 1);
                    double jr = Tv(ab, "Attack.attack@projectile_range", 1.6);
                    ab.sk.TryGetValue("ChainBuff", out var cb);
                    list.Add(EnemyArchetypes.OnHitStatus("cold", cold));
                    list.Add(new EnemyAbility
                    {
                        dealt = (ctx, b, e, a, ab2) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var prev = c.target;
                            if (prev == null) return null;
                            var hit = new HashSet<Unit> { prev };
                            for (int k = 1; k < n; k++)
                            {
                                var nx = EnemyContent.AreaAllies(b, e, prev.x, prev.y, jr).FirstOrDefault(u => !hit.Contains(u));
                                if (nx == null) break;
                                hit.Add(nx);
                                EnemyContent.Hurt(b, e, nx, e.s.atk * DetMath.Powi(fall, k), "arts");
                                if (nx.alive && cold > 0) b.ApplyStatus(nx, "cold", new StatusOpts { duration = cold, source = e });
                                prev = nx;
                            }
                            return null;
                        },
                    });
                    var sk = EnemyArchetypes.Skill(cb, (b, e, a) =>
                    {
                        var bb = cb?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
                        double jump = Num(KitShared.Get(bb, "projectile_range")) is double j && j != 0 ? j : jr;
                        double max = Num(KitShared.Get(bb, "chain.max_target")) is double mx && mx != 0 ? mx : 3;
                        var seen = new HashSet<Unit>();
                        Unit Near(double x, double y, double r)
                            => b.EnemiesInRadius(x, y, r)
                                .Where(o => !ReferenceEquals(o, e) && !seen.Contains(o))
                                .OrderBy(p => DetMath.Hypot(p.x - x, p.y - y)).ThenBy(p => p.spawnSeq).FirstOrDefault();
                        var prev = e;
                        var cur = Near(e.x, e.y, e.@base["rangeRadius"] is double rr && rr != 0 ? rr : 3.5);
                        while (cur != null && seen.Count < max)
                        {
                            seen.Add(cur);
                            b.Fx("beam", M("x", prev.x, "y", prev.y, "from", (double)prev.id, "to", (double)cur.id, "kind", "chainBuff"));
                            b.AddBuff(cur, M("key", "ab:chainBuff", "duration", Num(KitShared.Get(bb, "duration")),
                                "refresh", "replace", "visible", true,
                                "mods", M("moveMul", 1 + Num(KitShared.Get(bb, "move_speed")),
                                    "aspd", Num(KitShared.Get(bb, "attack_speed")))));
                            prev = cur;
                            cur = Near(cur.x, cur.y, jump);
                        }
                    }, cond: (b, e, a) => b.EnemiesInRadius(e.x, e.y,
                        e.@base["rangeRadius"] is double rr && rr != 0 ? rr : 3.5).Any(o => !ReferenceEquals(o, e)), sil: true,
                        atk: true, clip: 1.667, own: true);
                    if (sk != null) list.Add(sk);
                    break;
                }
                case "enemy_2052_smgia":
                {
                    double lim = Tv(ab, "Weak.weak[limit]"), scale = Tv(ab, "Weak.damage_scale", 1);
                    ab.sk.TryGetValue("StunAttack", out var stunAtk);
                    list.Add(EnemyArchetypes.NthAttackStatus(EnemyContent.NthOf(stunAtk), "stun",
                        Num(KitShared.Get(stunAtk?.bb, "stun")), false, stunAtk));
                    list.Add(new EnemyAbility
                    {
                        taken = (ctx, b, e, a, ab2) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!(lim > 0) || !(c.amount > 0) || c.dmg == null || c.dmg.tags == null
                                || !c.dmg.tags.Contains("terrain")) return null;
                            b.AddBuff(e, M("key", "ab:natureWeak", "duration", lim, "refresh", "replace", "visible", true,
                                "mods", M("dmgTakenMul", scale)));
                            return null;
                        },
                    });
                    break;
                }
            }
            return list;
        }

        // ---- 多形态领袖 ----

        /// <summary>“巨大的丑东西”: 近战 ×3；击倒 ⇒ 自爆 + 大祭司逃离。</summary>
        static List<EnemyAbility> KitUglyThing(EnemyAbilities ab)
        {
            double rage = Tv(ab, "combat.attack@mcmstr_rage_attack.atk_scale", 1);
            ab.sk.TryGetValue("bomb[reborning]", out var bombSk);
            var bomb = bombSk?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double spd = Tv(ab, "bird_run.move_speed");
            double? def = EnemyContent.T(ab, "bird_run.def");
            double? res = EnemyContent.T(ab, "bird_run.magic_resistance");
            double dmg = Tv(ab, "bird_run.damage");
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        e.@base["rangeRadius"] = Math.Max(e.@base["rangeRadius"], MCM_RANGE);
                        if (e.profile != null) e.profile.canTarget = u => !u.isFlying;
                        return null;
                    },
                },
                EnemyArchetypes.SplashAttack(new EnemyArchetypes.SplashOpts { scale = 1, meleeScale = rage, tiles = 1 }),
                EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts
                {
                    dur = Tv(ab, "reborn.duration"),
                    onKo = (b, e, a) =>
                    {
                        double x = e.x, y = e.y;
                        EnemyContent.CastSlot(b, e, bombSk);
                        b.Fx("telegraph", M("x", x, "y", y, "r", MCM_BOMB_RADIUS, "dur", MCM_BOMB_DELAY,
                            "kind", "mechBomb", "id", (double)e.id));
                        b.After(MCM_BOMB_DELAY, (bb2, __) =>
                        {
                            if (!e.alive || e.removed) return;
                            b.Fx("explode", M("x", x, "y", y, "r", MCM_BOMB_RADIUS, "kind", "mechBomb", "id", (double)e.id));
                            foreach (var u in EnemyContent.AreaAllies(b, e, x, y, MCM_BOMB_RADIUS))
                            {
                                EnemyContent.Hurt(b, e, u, e.s.atk * Num(KitShared.Get(bomb, "atk_scale")), "phys");
                                if (u.alive && Num(KitShared.Get(bomb, "stun")) > 0)
                                    b.ApplyStatus(u, "stun", new StatusOpts { duration = Num(KitShared.Get(bomb, "stun")), source = e });
                            }
                        }, e);
                    },
                    onReborn = (b, e, a) =>
                    {
                        if (e.profile != null) e.profile.noAttack = true;
                        double baseDef = e.@base.TryGetValue("def", out var bd) ? bd : 0;
                        double baseRes = e.@base.TryGetValue("res", out var br) ? br : 0;
                        b.AddBuff(e, M("key", "ab:pilot", "persist", true, "visible", true,
                            "flags", M("unblockable", true), "interval", 1.0,
                            "mods", M("moveMul", 1 + spd,
                                "defFlat", def != null ? def.Value - baseDef : 0,
                                "resFlat", res != null ? res.Value - baseRes : 0),
                            "onTick", (BuffHook)((buff, bobj, unit) =>
                            {
                                if (dmg > 0)
                                    ((Battle)bobj).DealDamage(null, unit, ((Battle)bobj).MakeDamage(M("amount", dmg,
                                        "type", "true", "canDodge", false, "tags", KitShared.Tags("enemyAbility", "pilotBurn"))));
                            })));
                    },
                }),
            };
        }

        /// <summary>杰斯顿·威廉姆斯：狱警 → 杀手。</summary>
        static List<EnemyAbility> KitWarden(EnemyAbilities ab)
        {
            double En(string k) => Tv(ab, "enhance." + k);
            ab.sk.TryGetValue("ironsandstorm", out var iron);
            ab.sk.TryGetValue("armorpiercing", out var pierce);
            bool killer = false, power = false;
            double n = 0;
            double Pen() => pierce != null ? Num(KitShared.Get(pierce.bb, "def_penetrate")) : 0;
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        ab2.atkType = "arts";
                        if (e.profile != null) e.profile.melee = false;
                        b.AddBuff(e, M("key", "ab:warden", "persist", true, "visible", true,
                            "mods", M("resFlat", En("magic_resistance"))));
                        return null;
                    },
                    before = (ctx, b, e, a, ab2) =>
                    {
                        var s = killer ? pierce : iron;
                        power = s != null && (n + 1) % EnemyContent.NthOf(s) == 0;
                        if (power) EnemyContent.CastSlot(b, e, s);
                        return null;
                    },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (killer && power && c.dmg != null && c.dmg.isAttack)
                            c.dmg.defIgnorePct = Math.Min(1, c.dmg.defIgnorePct + Pen());
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!killer || !power || pierce == null || c.target == null) return null;
                        double times = Math.Min(Limits.BbCap("times"),
                            Num(KitShared.Get(pierce.bb, "times"), 1) is double t && t != 0 ? t : 1);
                        for (int i = 1; i < times && c.target.alive; i++)
                            b.DealDamage(e, c.target, b.MakeDamage(M("amount", e.s.atk, "type", "phys",
                                "defIgnorePct", Pen(), "canDodge", true, "isSkill", true,
                                "tags", KitShared.Tags("enemyAbility", "armorPiercing"))));
                        return null;
                    },
                    attack = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        n++;
                        if (!power || killer || iron == null) return null;
                        var l = EnemyContent.ByPriority(e, EnemyContent.TargetsNear(b, e,
                            e.@base["rangeRadius"] is double rr && rr != 0 ? rr : 2));
                        var targets = KitShared.Get(c, "targets") as List<Unit> ?? new List<Unit>();
                        foreach (var t in targets)
                            if (!l.Contains(t)) l.Insert(0, t);
                        double maxTarget = Num(KitShared.Get(iron.bb, "max_target"), 1);
                        foreach (var u in l.Take((int)maxTarget))
                            if (u.alive)
                                b.ApplyStatus(u, "stun", new StatusOpts { duration = Num(KitShared.Get(iron.bb, "stun")), source = e });
                        return null;
                    },
                },
                EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts
                {
                    dur = Tv(ab, "reborn.duration"),
                    onKo = (b, e, a) => EnemyArchetypes.FreeAllPrisoners(b),
                    onReborn = (b, e, a) =>
                    {
                        killer = true;
                        n = 0;
                        EnemyContent.AbOf(b, e).atkType = null;
                        if (e.profile != null) e.profile.melee = true;
                        b.RemoveBuff(e, "ab:warden");
                        double baseBat = e.@base["bat"] != 0 ? e.@base["bat"] : 1;
                        b.AddBuff(e, M("key", "ab:killer", "persist", true, "visible", true,
                            "mods", M("defFlat", En("def"), "atkFlat", En("atk"),
                                "batPct", En("base_attack_time") / baseBat, "moveFlat", En("move_speed"))));
                    },
                }),
            };
        }

        /// <summary>“自在”：纬地经天 / 破桎而出 / 第二形态。</summary>
        static List<EnemyAbility> KitXi(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("CrossAttack", out var cross);
            ab.sk.TryGetValue("ShieldBurst", out var sb);
            ab.sk.TryGetValue("ShieldBurstReborn", out var sb2);
            bool form2 = false;
            List<Unit> ByDist(Battle b, Unit e)
                => EnemyContent.AllTargets(b, e)
                    .OrderBy(p => DetMath.Hypot(p.x - e.x, p.y - e.y))
                    .ThenBy(p => p, Comparer<Unit>.Create((p, q) => Targeting.AggroCmp(p, q).CompareTo(0))).ToList();
            void CrossAt(Battle b, Unit e, Unit t)
            {
                int r0 = t.tileR, c0 = t.tileC;
                b.Fx("telegraph", M("x", (double)c0, "y", (double)r0, "r", XI_CROSS_REACH,
                    "kind", "xiCross", "tiles", "plus", "id", (double)e.id));
                foreach (var u in EnemyContent.AreaAlliesInTiles(b, e, r0, c0, "plus", (int)XI_CROSS_REACH))
                    if (u.tileR == r0 || u.tileC == c0)
                        EnemyContent.Hurt(b, e, u, e.s.atk * Num(KitShared.Get(cross?.bb, "atk_scale"), 1), "arts");
            }
            EnemyFire Burst(EnemySkillSlot s) => (b, e, a) =>
            {
                double dur = Num(KitShared.Get(s?.bb, "duration"));
                double r = Num(KitShared.Get(s?.bb, "range_radius"));
                b.Fx("telegraph", M("x", e.x, "y", e.y, "r", r, "dur", dur, "kind", "breakFree", "id", (double)e.id));
                b.AddBuff(e, M("key", "ab:xiShield", "duration", dur, "shield", Num(KitShared.Get(s?.bb, "dynamic")), "visible", true,
                    "onExpire", (BuffHook)((buff, bobj, unit) =>
                    {
                        var battle = (Battle)bobj;
                        if (!unit.alive) return;
                        battle.Fx("explode", M("x", unit.x, "y", unit.y, "r", r, "kind", "breakFree", "id", (double)unit.id));
                        foreach (var u in EnemyContent.AreaAllies(battle, unit, unit.x, unit.y, r))
                            EnemyContent.Hurt(battle, unit, u, unit.s.atk * Num(KitShared.Get(s?.bb, "atk_scale")), "arts");
                    })));
            };
            EnemyAbility s2 = null;
            var re = EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts
            {
                dur = Tv(ab, "reborn.duration"), invincible = Tv(ab, "reborn.invincible"),
                invincibleUntargetable = true,
                onKo = (b, e, a) => b.RemoveBuff(e, "ab:xiShield"),
                onReborn = (b, e, a) =>
                {
                    form2 = true;
                    b.AddBuff(e, M("key", "ab:xiReborn", "persist", true, "visible", true,
                        "mods", M("atkPct", Tv(ab, "reborn.atk"))));
                    if (s2 != null) s2.left = s2.icd;
                },
            });
            var s1 = EnemyArchetypes.Skill(sb, sb != null ? Burst(sb) : null, cond: (b, e, a) => !form2, atk: true, clip: 0);
            s2 = EnemyArchetypes.Skill(sb2, sb2 != null ? Burst(sb2) : null, cond: (b, e, a) => form2, atk: true, clip: 0);
            var list = new List<EnemyAbility> { re };
            if (s1 != null) list.Add(s1);
            if (s2 != null) list.Add(s2);
            list.Add(DoubleHit((b, e, a) => form2));
            var crossSk = EnemyArchetypes.Skill(cross, (b, e, a) =>
            {
                var l = ByDist(b, e);
                if (l.Count == 0) return;
                CrossAt(b, e, l[0]);
                if (form2 && l.Count > 1) CrossAt(b, e, l[l.Count - 1]);
            }, cond: (b, e, a) => EnemyContent.AllTargets(b, e).Count > 0, atk: true, clip: 1.333, own: true);
            if (crossSk != null) list.Add(crossSk);
            return list;
        }

        /// <summary>锏：抵抗 / 穿防 / 速杀 / 风雪 / 第二形态。</summary>
        static List<EnemyAbility> KitMace(EnemyAbilities ab)
        {
            double pen1 = Tv(ab, "DefPenetrate.enemy_blkswb_t_2.def_penetrate");
            double pen2 = EnemyContent.T(ab, "DefPenetrate.enemy_blkswb_t_2[reborn].def_penetrate") ?? pen1;
            double csRatio = Tv(ab, "ClearSp.hp_ratio"), csDur = Tv(ab, "ClearSp.duration"), csR = Tv(ab, "ClearSp.range_radius");
            bool form2 = false;
            double next = 1;
            double PenOn(Unit c, Unit e) => ReferenceEquals(c, e.blockedBy) ? (form2 ? pen2 : pen1) : 0;
            EnemyFire Blink(EnemySkillSlot s) => (b, e, a) =>
            {
                var bl = e.blockedBy;
                var from = EnemyArchetypes.BlinkForward(b, e, Num(KitShared.Get(s?.bb, "dist"), 1.5));
                if (from == null) return;
                foreach (var u in b.Allies())
                {
                    if (ReferenceEquals(u, bl)) continue;
                    if (SegDist(u.x, u.y, from.Value.x, from.Value.y, e.x, e.y) > 0.5
                        || !Targeting.AreaSelectable(e, u)) continue;
                    EnemyContent.Hurt(b, e, u, e.s.atk * Num(KitShared.Get(s?.bb, "atk_scale"), 1), "phys");
                }
            };
            EnemyFire Circle(EnemySkillSlot s) => (b, e, a) =>
            {
                double r = Num(KitShared.Get(s?.bb, "range_radius"));
                b.Fx("explode", M("x", e.x, "y", e.y, "r", r, "kind", "blizzard", "id", (double)e.id));
                foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, r))
                    EnemyContent.Hurt(b, e, u, e.s.atk * Num(KitShared.Get(s?.bb, "atk_scale"), 1), "phys");
            };
            bool InR(Battle b, Unit e, EnemySkillSlot s)
                => EnemyContent.TargetsNear(b, e, s != null ? Num(KitShared.Get(s.bb, "range_radius")) : 0).Count > 0;
            var list = new List<EnemyAbility>
            {
                EnemyArchetypes.Resist(),
                new EnemyAbility
                {
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        double p = c.target != null ? PenOn(c.target, e) : 0;
                        if (c.dmg != null && c.dmg.isAttack && p > 0)
                            c.dmg.defIgnorePct = Math.Min(1, c.dmg.defIgnorePct + p);
                        return null;
                    },
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!form2 || !(csRatio > 0)) return null;
                        int guard = 0;
                        double ratioCap = Steps.BurstLimit(1);
                        while (e.alive && e.hpRatio <= next - csRatio + 1e-9 && next - csRatio > 1e-9 && guard++ < ratioCap)
                        {
                            double prev = next;
                            next -= csRatio;
                            if (next == prev) break;
                            b.Fx("explode", M("x", e.x, "y", e.y, "r", csR, "kind", "clearSp", "id", (double)e.id));
                            foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, csR))
                            {
                                var sk = u.skill;
                                if (sk != null && !sk.noSkill && sk.kind != "passive" && !sk.active && sk.spCost > 0)
                                {
                                    sk.sp = 0;
                                    sk.charges = 0;
                                }
                                if (csDur > 0)
                                    b.ApplyStatus(u, "disarm", new StatusOpts { duration = csDur, source = e });
                            }
                        }
                        return null;
                    },
                },
                DoubleHit((b, e, a) => form2, (c, b, e) => M("defIgnorePct", c.target != null ? PenOn(c.target, e) : 0)),
            };
            ab.sk.TryGetValue("Blink", out var blink1);
            ab.sk.TryGetValue("Blink2", out var blink2);
            ab.sk.TryGetValue("CircleAttack", out var circle1);
            ab.sk.TryGetValue("CircleAttack2", out var circle2);
            var b1 = EnemyArchetypes.Skill(blink1, Blink(blink1), cond: (b, e, a) => !form2 && e.blockedBy != null, id: "blink");
            var b2 = EnemyArchetypes.Skill(blink2, Blink(blink2), cond: (b, e, a) => form2 && e.blockedBy != null, id: "blink2");
            var c1 = EnemyArchetypes.Skill(circle1, Circle(circle1), cond: (b, e, a) => !form2 && InR(b, e, circle1), id: "circle", atk: true, clip: 2.067, own: true);
            var c2 = EnemyArchetypes.Skill(circle2, Circle(circle2), cond: (b, e, a) => form2 && InR(b, e, circle2), id: "circle2", atk: true, clip: 2.067, own: true);
            var re = EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts
            {
                dur = Tv(ab, "Reborn.duration"), invincible = Tv(ab, "Reborn.invincible"),
                onReborn = (b, e, a) =>
                {
                    form2 = true;
                    next = 1;
                    b.AddBuff(e, M("key", "ab:stealth", "flags", M("stealth", true), "persist", true));
                },
            });
            foreach (var x in new[] { b1, b2, c1, c2, re }) if (x != null) list.Add(x);
            return list;
        }

        /// <summary>扎罗，“狼之主”。</summary>
        static List<EnemyAbility> KitWolfLord(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("FearCage", out var fc);
            bool form2 = false;
            double caught = 0, waitUntil = double.NegativeInfinity;
            EnemyAbility castAb = null;
            bool Caught(Battle b) => b.Allies().Any(u => u.FindBuff("ab:fearCage") != null);
            void Cure(Battle b)
            {
                foreach (var u in b.Allies())
                {
                    var d = u.FindBuff("ab:fearCage");
                    if (d != null) b.RemoveBuff(u, d);
                }
            }
            void Awe(Battle b, Unit e)
            {
                foreach (var u in EnemyContent.AuraAllies(b, e, e.x, e.y, WOLF_AWE_RADIUS))
                    EnemyContent.AuraBuff(b, u, "ab:ancientAwe", 0.2,
                        new Dictionary<string, double>(StringComparer.Ordinal) { ["aspd"] = WOLF_AWE_ASPD }, null, true);
            }
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        ab2.immune = ab2.immune != null
                            ? new HashSet<string>(ab2.immune, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
                        ab2.immune.Add("stun");
                        b.AddBuff(e, M("key", "ab:wolfGuard", "persist", true, "visible", true,
                            "mods", M("dmgTakenMul", 1 - Tv(ab, "Passive.damage_resistance"))));
                        return null;
                    },
                    iv = 0.1,
                    tick = (b, e, a, dt) =>
                    {
                        if (form2) { Awe(b, e); return null; }
                        if (fc == null) return null;
                        double cut = Math.Abs(Num(KitShared.Get(fc.bb, "hp_ratio_offset")) is double c0 && c0 != 0 ? c0 : 0.2);
                        double n = 0;
                        foreach (var u in b.Allies())
                        {
                            var d = u.FindBuff("ab:fearCage");
                            if (d == null || d.data == null) continue;
                            if (!(d.data.TryGetValue("src", out var src) && ReferenceEquals(src, e))) continue;
                            double hp0 = d.data.TryGetValue("hp0", out var h0) ? Num(h0) : 0;
                            if (e.hpRatio <= hp0 - cut + 1e-9) b.RemoveBuff(u, d);
                            else n++;
                        }
                        if (castAb != null)
                        {
                            if (n < caught)
                            {
                                castAb.left -= Num(KitShared.Get(fc.bb, "sp")) * (caught - n);
                                if (n == 0) waitUntil = b.time + Num(KitShared.Get(fc.bb, "duration_wait"));
                            }
                            if (n > 0 || b.time < waitUntil) castAb.left += dt;
                        }
                        caught = n;
                        return null;
                    },
                },
            };
            castAb = EnemyArchetypes.Skill(fc, (b, e, a) =>
            {
                var l = b.rng.Shuffle(EnemyContent.AllTargets(b, e)
                    .Where(u => u.kind == "op" && u.FindBuff("ab:fearCage") == null).ToList())
                    .Take((int)Num(KitShared.Get(fc?.bb, "max_target"), 3)).ToList();
                double ramp = Math.Max(1, Num(KitShared.Get(fc?.bb, "duration_bleed")) is double rr && rr != 0 ? rr : 40);
                double peak = Num(KitShared.Get(fc?.bb, "hp_ratio"));
                foreach (var u in l)
                {
                    b.Fx("beam", M("x", e.x, "y", e.y, "from", (double)e.id, "to", (double)u.id, "kind", "fearCage"));
                    b.AddBuff(u, M("key", "ab:fearCage", "refresh", "replace", "visible", true, "interval", 1.0,
                        "data", M("src", e, "hp0", e.hpRatio, "t0", b.time),
                        "mods", M("aspd", Num(KitShared.Get(fc?.bb, "attack_speed"))),
                        "onTick", (BuffHook)((buff, bobj, unit) =>
                        {
                            var battle = (Battle)bobj;
                            var src = buff.data != null && buff.data.TryGetValue("src", out var sv) ? sv as Unit : null;
                            if (src == null || !src.alive || src.removed) { battle.RemoveBuff(unit, buff); return; }
                            double t0 = buff.data.TryGetValue("t0", out var tv) ? Num(tv) : battle.time;
                            double k = Math.Min(1, (battle.time - t0) / ramp);
                            battle.LoseHp(unit, unit.s.maxHp * peak * k, new LoseHpOpts { source = e });
                        })));
                }
            }, cond: (b, e, a) => !form2 && !Caught(b) && b.time >= waitUntil
                                  && EnemyContent.AllTargets(b, e).Any(u => u.kind == "op"),
                cd: fc != null ? (fc.sp != 0 ? fc.sp : fc.cd) : (double?)null,
                icd: fc != null ? (fc.sp != 0 ? fc.sp : fc.icd) : (double?)null, atk: true, clip: 0, own: true);
            if (castAb != null) list.Add(castAb);
            list.Add(DoubleHit((b, e, a) => form2));
            list.Add(EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts
            {
                dur = Tv(ab, "Reborn.duration"), invincible = Tv(ab, "Passive2.invincible_time"),
                onKo = (b, e, a) =>
                {
                    Cure(b);
                    b.RemoveBuff(e, "ab:wolfGuard");
                    var eab = EnemyContent.AbOf(b, e);
                    eab.immune?.Remove("stun");
                },
                during = (b, e, a) =>
                {
                    double dur = Tv(ab, "Reborn.duration", 1);
                    double elapsed = b.time - a.t0;
                    e.hp = Math.Max(1, e.s.maxHp * Math.Min(1, elapsed / Math.Max(Constants.TICK, dur)));
                    Awe(b, e);
                },
                onReborn = (b, e, a) =>
                {
                    form2 = true;
                    if (e.profile != null) e.profile.melee = false;
                    e.@base["rangeRadius"] = Math.Max(e.@base["rangeRadius"], WOLF_RANGE);
                    double baseBat = e.@base["bat"] != 0 ? e.@base["bat"] : 1;
                    b.AddBuff(e, M("key", "ab:wolfRage", "persist", true, "visible", true,
                        "mods", M("atkPct", Tv(ab, "Passive2.atk"),
                            "batPct", Tv(ab, "Passive2.base_attack_time") / baseBat)));
                },
            }));
            return list;
        }

        /// <summary>转译基底·α。</summary>
        static List<EnemyAbility> KitTranslator(EnemyAbilities ab, Unit e0)
        {
            double Tt(string k) => Tv(ab, k);
            int phys = 0, arts = 0;
            string form = null;
            bool done = false, anger = false;
            var PRE = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["fuchou"] = "Mode_Fuchou_Passive", ["shushi"] = "Mode_Shushi_Passive", ["youling"] = "Mode_Youling_Passive",
            };
            Dictionary<string, object> Mods(string pre)
            {
                double move = Num(KitShared.Get(e0?.def, "moveSpeed"));
                if (move == 0) move = 1;
                double bat = e0 != null && e0.@base["bat"] != 0 ? e0.@base["bat"] : 1;
                return M("hpFlat", Tt(pre + ".max_hp"), "atkFlat", Tt(pre + ".atk"), "defFlat", Tt(pre + ".def"),
                    "resFlat", Tt(pre + ".magic_resistance"),
                    "moveMul", Math.Max(0, 1 + Tt(pre + ".move_speed") / move),
                    "batPct", Tt(pre + ".base_attack_time") / bat,
                    "massFlat", Tt(pre + ".mass_level"));
            }
            void Finish(Battle b, Unit e)
            {
                if (!e.alive || done) return;
                done = true;
                b.RemoveBuff(e, "ab:origin");
                ab.immune = null;
                b.AddBuff(e, M("key", "ab:form", "persist", true, "visible", true, "mods", Mods(PRE[form]),
                    "flags", form == "youling" ? M("unblockable", true) : null));
                if (form != "youling")
                {
                    bool melee = form == "fuchou";
                    if (e.profile != null)
                    {
                        e.profile.noAttack = false;
                        e.profile.melee = melee;
                        e.profile.dmgType = melee ? "phys" : "arts";
                        e.profile.maxTargets = melee ? 1 : 2;
                    }
                    e.atkCd = 0;
                }
                if (e.route != null) e.route.pts = null;
            }
            void Change(Battle b, Unit e, string f)
            {
                if (form != null || !e.alive) return;
                form = f;
                b.AddBuff(e, M("key", "ab:change", "duration", TRANSLATOR_CHANGE, "persist", true,
                    "flags", M("noMove", true),
                    "onExpire", (BuffHook)((buff, bobj, unit) => Finish((Battle)bobj, unit))));
                EnemyContent.SetForm(b, e, "translator_" + f, "phase", M("dur", TRANSLATOR_CHANGE));
            }
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        b.AddBuff(e, M("key", "ab:origin", "persist", true, "flags", M("noDisplace", true)));
                        ab2.immune = new HashSet<string>(TRANSLATOR_IMMUNE, StringComparer.Ordinal);
                        return null;
                    },
                    hitIn = (ctx, b, e, a, ab2) =>
                    {
                        if (done) return null;
                        var c = (HitCtx)ctx;
                        var s = c.source ?? c.credit;
                        string ty = c.dmg != null ? c.dmg.type : null;
                        if (form == null && s != null && s.side == "ally")
                        {
                            if (ty == "phys" && ++phys >= (Tt("Passive.phy_max_count") is double pc && pc != 0 ? pc : 4))
                                Change(b, e, "fuchou");
                            else if (ty == "arts" && ++arts >= (Tt("Passive.magic_max_count") is double ac && ac != 0 ? ac : 4))
                                Change(b, e, "shushi");
                        }
                        if (c.dmg != null) c.dmg.cancel = true;
                        return null;
                    },
                    killed = (ctx, b, e, a, ab2) =>
                    {
                        if (done) return false;
                        e.hp = Math.Max(1, e.hp);
                        return true;
                    },
                    blocked = (ctx, b, e, a, ab2) => { Change(b, e, "youling"); return null; },
                    tick = (b, e, a, dt) =>
                    {
                        if (form != "fuchou" || !done) return null;
                        bool on = e.hpRatio < 0.5;
                        if (on == anger) return null;
                        anger = on;
                        if (on)
                            b.AddBuff(e, M("key", "ab:anger", "persist", true, "visible", true,
                                "mods", M("atkPct", Tt("Mode_Fuchou_Anger.atk"))));
                        else b.RemoveBuff(e, "ab:anger");
                        return null;
                    },
                },
            };
        }

        /// <summary>乌顶巨角卢鲁：角力对决。</summary>
        static List<EnemyAbility> KitElk(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("skill", out var s);
            Unit chTarget = null;
            double chUntil = 0;
            bool charging = false;
            void Stop(Battle b, Unit e)
            {
                charging = false;
                chTarget = null;
                b.RemoveBuff(e, "ab:elkCharge");
            }
            var list = new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    tick = (b, e, a, dt) =>
                    {
                        if (!charging) return null;
                        if ((e.s.flags.TryGetValue("stun", out var st) && st) || chTarget == null || !chTarget.alive
                            || !ReferenceEquals(e.blockedBy, chTarget))
                        {
                            Stop(b, e);
                            b.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "chargeBroken"));
                            return null;
                        }
                        if (b.time + 1e-9 < chUntil || EnemyContent.UnbalancedNow(b, e)) return null;
                        Stop(b, e);
                        b.Fx("explode", M("x", chTarget.x, "y", chTarget.y, "r", 0.5, "kind", "elkClash"));
                        EnemyContent.Hurt(b, e, chTarget, e.s.atk * Num(KitShared.Get(s?.bb, "atk_scale_s"), 1) * ELK_FAIL_SCALE, "phys");
                        double stun = Tv(ab, "data.attack@fail_duration");
                        if (chTarget.alive && stun > 0)
                            b.ApplyStatus(chTarget, "stun", new StatusOpts { duration = stun, source = e });
                        return null;
                    },
                },
                EnemyArchetypes.Unbalanced((b, e, a, tiles) => { if (charging) Stop(b, e); }),
            };
            var sk = EnemyArchetypes.Skill(s, (b, e, a) =>
            {
                double dur = Num(KitShared.Get(s?.bb, "duration"));
                chTarget = e.blockedBy;
                chUntil = b.time + dur;
                charging = true;
                b.AddBuff(e, M("key", "ab:elkCharge", "duration", dur + 0.1, "visible", true, "flags", M("disarm", true)));
                if (e.blockedBy != null)
                    b.Fx("telegraph", M("x", e.blockedBy.x, "y", e.blockedBy.y, "r", 0.5, "dur", dur,
                        "kind", "elkCharge", "id", (double)e.id));
            }, cond: (b, e, a) => !charging && e.blockedBy != null && e.blockedBy.alive);
            if (sk != null) list.Add(sk);
            return list;
        }

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;
            foreach (var key in new[]
            {
                "enemy_1050_lslime", "enemy_1500_skulsr", "enemy_1502_crowns", "enemy_1504_cqbw",
                "enemy_1509_mousek", "enemy_1511_mdrock", "enemy_1513_dekght", "enemy_1513_dekght_2",
                "enemy_1539_reid", "enemy_2003_rockman", "enemy_2004_balloon", "enemy_2005_axetro",
                "enemy_2008_flking", "enemy_2048_smgrd", "enemy_2050_smsha", "enemy_2052_smgia",
            }) Add(key, (ab, e, b) => KitLeaderMisc(key, ab, e));
            Add("enemy_1512_mcmstr", (ab, e, b) => KitUglyThing(ab));
            Add("enemy_1516_jakill", (ab, e, b) => KitWarden(ab));
            Add("enemy_1517_xi", (ab, e, b) => KitXi(ab));
            Add("enemy_1525_blkswb", (ab, e, b) => KitMace(ab));
            Add("enemy_1535_wlfmster", (ab, e, b) => KitWolfLord(ab));
            Add("enemy_10081_mpplai", (ab, e, b) => KitTranslator(ab, e));
            Add("enemy_10144_xdelk_2", (ab, e, b) => KitElk(ab));
            Add("enemy_2085_skzjxd", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Unblockable(),
                EnemyArchetypes.FrontGuard(Tv(ab, "Weakness.damage_resistance"), EnemyArchetypes.FaceCrowd),
            });
            Add("enemy_2085_skzjxd_2", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Unblockable(),
                EnemyArchetypes.FrontGuard(Tv(ab, "Weakness.damage_resistance"), EnemyArchetypes.FaceCrowd),
            });
            Add("enemy_1328_cbjedi", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    tick = (b2, e2, a, dt) =>
                    {
                        double v = Tv(ab, "unbalanced_bleed.damage");
                        double iv = KitShared.StepOf("unbalanced_bleed.interval", Tv(ab, "unbalanced_bleed.interval"), 0.066);
                        if (!(v > 0 && iv > 0) || !EnemyContent.UnbalancedNow(b2, e2)) { a.bleed = 0; return null; }
                        a.bleed += dt;
                        int guard = 0;
                        while (a.bleed >= iv - 1e-9 && e2.alive && guard++ < KitShared.STEP_PER_TICK)
                        {
                            a.bleed -= iv;
                            var d = Damage.PeriodicDamage(v);
                            d.tags = new List<string> { "dot", "periodic", "unbalanced" };
                            b2.DealDamage(null, e2, d);
                        }
                        return null;
                    },
                },
            });
            Add("enemy_10112_ymgds", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Unbalanced((b2, e2, a, tiles) =>
                {
                    double st = Tv(ab, "StunAfterUnbalance.stun");
                    if (st > 0) b2.ApplyStatus(e2, "stun", new StatusOpts { duration = st, source = null });
                }),
            });
            Add("enemy_10138_xdsnow", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Unbalanced((b2, e2, a, tiles) =>
                {
                    double dx = e2.x - a.lx, dy = e2.y - a.ly, d = DetMath.Hypot(dx, dy);
                    if (!(d > 0)) return;
                    int r = (int)Math.Floor(e2.y + (dy / d) * 0.6 + 0.5);
                    int c = (int)Math.Floor(e2.x + (dx / d) * 0.6 + 0.5);
                    if (b2.grid.IsLow(r, c) && b2.grid.GroundPassable(r, c)) return;
                    b2.Fx("explode", M("x", e2.x, "y", e2.y, "r", 0.4, "kind", "wallHit", "id", (double)e2.id));
                    EnemyContent.Hurt(b2, null, e2, Tv(ab, "hitWall.value"), "true", tags: new[] { "wallHit" });
                }),
            });
            Add("enemy_10141_xdpeng_2", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.NoAirTargets(),
                EnemyArchetypes.Unbalanced((b2, e2, a, tiles) =>
                {
                    if (a.done) return;
                    a.done = true;
                    ab.sk.TryGetValue("switch", out var sw);
                    EnemyContent.CastSlot(b2, e2, sw);
                    if (e2.profile != null) e2.profile.noAttack = true;
                    b2.AddBuff(e2, M("key", "ab:noEgg", "persist", true, "visible", true,
                        "flags", M("unblockable", true), "mods", M("moveMul", 1 + Tv(ab, "speed.move_speed"))));
                }),
            });
        }
    }
}
