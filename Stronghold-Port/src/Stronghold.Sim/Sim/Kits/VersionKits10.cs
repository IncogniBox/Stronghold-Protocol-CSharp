// Stronghold.Sim / Kits/VersionKits10.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/op-tocka.js —— 冻河 (char_4244_tocka)，6★ 游击手自选 operator kit。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        const string TOCKA_S1 = "skchr_tocka_1", TOCKA_S2 = "skchr_tocka_2", TOCKA_S3 = "skchr_tocka_3";
        const double TOCKA_S2_POLL = 0.2;
        const string TOCKA_BARRIER = "tocka:s1:barrier";
        const string TOCKA_ASPD = "tocka:s2:aspd:", TOCKA_ATK = "tocka:s3:atk:";
        const string TOCKA_SNOW_READY = "tocka:snow", TOCKA_SNOW_DOT = "tocka:snow:";
        const double TOCKA_SHOT_MAX_AGE = 10;

        static string TockaEffectKey(string kind, Unit u) => "tocka:" + kind + ":" + u.id;
        static bool TockaIsOp(Unit a) => a != null && a.kind == "op";
        static int TockaLater(Unit a, Unit b)
        {
            int c = b.aggroSeq.CompareTo(a.aggroSeq);
            return c != 0 ? c : b.id.CompareTo(a.id);
        }

        static bool TockaActiveSkill(Unit u)
            => u.skill != null && !u.skill.noSkill && u.skill.kind != "passive"
               && !string.Equals(Convert.ToString(KitShared.Get(u.skill.def, "skillType") ?? "", System.Globalization.CultureInfo.InvariantCulture),
                   "PASSIVE", StringComparison.OrdinalIgnoreCase);

        static bool TockaCastable(Unit u)
            => TockaActiveSkill(u) && u.skill.ready && !u.skill.active && u.canAct && !u.hasFlag("silence");

        static readonly HashSet<string> TOCKA_NO_TARGET = new HashSet<string>(StringComparer.Ordinal)
        { "SP_FULL", "NEVER", "TAKE_DAMAGE" };
        static readonly HashSet<string> TOCKA_RANGE_RULES = new HashSet<string>(StringComparer.Ordinal)
        { "SEARCH", "CUSTOM_RANGE", "SKILL_RANGE", "ACTIVE_RANGE", "GDGLOW_SKILL_2" };

        static bool TockaEnemyInReach(Unit u)
        {
            var sk = u.skill;
            var b = sk.battle as Battle;
            if (b == null) return false;
            if (b.RangeChanged(u)) b.RefreshRange(u);
            var keys = u.baseRangeKeys ?? u.rangeKeys;
            if (keys != null && b.EnemiesInKeys(keys, u, u.profile).Count > 0) return true;
            if (sk.triggerGrid != null && b.AnyEnemyInKeys(sk.TriggerKeySet(), u)) return true;
            return u.blocking.Count > 0 && b.BlockedTargets(u, u.profile).Count > 0;
        }

        static bool TockaTargetMet(Unit u)
        {
            var sk = u.skill;
            if (TOCKA_NO_TARGET.Contains(sk.rule ?? "")) return TockaEnemyInReach(u);
            if (TOCKA_RANGE_RULES.Contains(sk.rule ?? "")) return sk.TickRuleSatisfiedPublic();
            return sk.triggerAllies ? sk.AllyTriggerSatisfiedPublic() : sk.DefaultConditionPublic();
        }

        static double TockaSpRatio(Unit u)
        {
            if (!TockaActiveSkill(u)) return 0;
            var sk = u.skill;
            double cap = sk.maxCharges * sk.spCost;
            return cap > 0 ? sk.spTotal / cap : 0;
        }

        static bool TockaFire(Battle battle, Unit holder, Buff buff, object ctx)
        {
            if (buff == null || holder == null || !holder.buffs.Contains(buff)) return false;
            battle.RemoveBuff(holder, buff);
            var fire = KitShared.Get(buff.data, "fire") as Action<Battle, Unit, object>;
            fire?.Invoke(battle, holder, ctx);
            return true;
        }

        static (Unit holder, Buff buff) TockaHeldEffect(Battle battle, Unit tocka, string kind)
        {
            string key = TockaEffectKey(kind, tocka);
            foreach (var a in battle.allyUnits)
            {
                if (!a.alive || !a.deployed) continue;
                var buff = a.FindBuff(key);
                if (buff != null) return (a, buff);
            }
            return (null, null);
        }

        static void TockaSyncAutoOpen(Unit u)
        {
            var sk = u != null ? u.skill : null;
            if (sk == null) return;
            bool on = u.alive && u.buffs.Any(b => b.key != null && b.key.StartsWith(TOCKA_ASPD, StringComparison.Ordinal));
            bool was = Json.Truthy(u.mem.TryGetValue("tockaAutoOpen", out var av) ? av : null);
            if (on && sk.manual && !was) { u.mem["tockaAutoOpen"] = true; sk.manual = false; }
            else if (!on && was) { u.mem["tockaAutoOpen"] = false; sk.manual = true; }
        }

        static void TockaBarrier(Battle battle, Unit holder, double amount, double dur, Unit source)
        {
            var old = holder.FindBuff(TOCKA_BARRIER);
            double total = Math.Max(amount, old != null ? old.shield : 0);
            if (old != null) battle.RemoveBuff(holder, old);
            if (!(total > 0)) return;
            double step = dur > 0 ? total / dur : 0;
            battle.AddBuff(holder, M(
                "key", TOCKA_BARRIER, "shield", total,
                "duration", dur > 0 ? dur : double.PositiveInfinity,
                "source", source, "tags", KitShared.Tags("skill"),
                "interval", step > 0 ? 1.0 : 0.0,
                "onTick", (BuffHook)((bf, bo, u) =>
                {
                    if (!(step > 0)) return;
                    bf.shield = Math.Max(0, bf.shield - step);
                    u.MarkDirty();
                    if (!(bf.shield > 1e-9)) ((Battle)bo).RemoveBuff(u, bf);
                })));
            battle.Fx("shield", M("x", holder.x, "y", holder.y, "id", (double)holder.id));
        }

        static void TockaDecayingAtk(Battle battle, Unit u, string key, double init, double dec, double dur, Unit source)
        {
            if (!(init > 0) || !(dur > 0)) return;
            battle.AddBuff(u, M(
                "key", key, "duration", dur, "mods", Mods("atkPct", init),
                "interval", 1.0, "source", source, "data", M("v", init),
                "tags", KitShared.Tags("skill"),
                "onTick", (BuffHook)((bf, bo, x) =>
                {
                    double v = Math.Max(0, KitShared.Num(KitShared.Get(bf.data, "v")) - dec);
                    bf.data["v"] = v;
                    bf.mods = new Dictionary<string, double>(StringComparer.Ordinal) { ["atkPct"] = v };
                    x.MarkDirty();
                })));
        }

        static Dictionary<string, object> VTocka(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var b1 = KitShared.SkillBbOf(chess, TOCKA_S1);
            var b2 = KitShared.SkillBbOf(chess, TOCKA_S2);
            var b3 = KitShared.SkillBbOf(chess, TOCKA_S3);
            string KindOf(string id)
                => KitShared.Num(KitShared.Get(KitShared.SkillRec(chess, id), "maxChargeTime"), 1) > 1 ? "charges" : "instant";
            double snowRadius = N(G(t1, "attack@projectile_range"));
            double weakVal = Math.Abs(N(G(t1, "attack@t2_atk"))), weakDur = N(G(t1, "attack@t2_buff_duration"));
            double dotScale = N(G(t1, "attack@t2_magic_atk_scale"));

            List<Unit> OpsInRange(Battle battle, Unit unit)
                => KitShared.AlliesInGridOf(battle, unit).Where(TockaIsOp).ToList();
            List<Unit> S1Picks(Battle battle, Unit unit)
                => OpsInRange(battle, unit).Where(a => a.FindBuff(TockaEffectKey("s1", unit)) == null)
                    .OrderBy(a => a.hpRatio).ThenBy(a => -a.aggroSeq).ThenBy(a => -a.id).ToList();
            List<Unit> S2Picks(Battle battle, Unit unit)
                => battle.AlliesFor(unit).Where(a => TockaIsOp(a) && !ReferenceEquals(a, unit) && !a.hidden
                        && TockaActiveSkill(a) && !a.skill.active
                        && a.FindBuff(TockaEffectKey("s2", unit)) == null
                        && a.FindBuff(TOCKA_ASPD + unit.id) == null)
                    .OrderBy(a => -a.aggroSeq).ThenBy(a => -a.id).ToList();
            List<Unit> ByRatio(Battle battle, Unit unit, Unit holder)
                => OpsInRange(battle, unit).Where(a => !ReferenceEquals(a, unit) && !ReferenceEquals(a, holder))
                    .OrderByDescending(TockaSpRatio).ThenBy(a => -a.aggroSeq).ThenBy(a => -a.id).ToList();

            void Night(Battle battle, Unit tocka)
            {
                if (!KitShared.Up(tocka)) return;
                KitShared.GiveSp(tocka, N(G(t0, "sp")), "talent");
                double hs = N(G(t0, "heal_scale"));
                var t = battle.InjuredAlliesInKeys(tocka.rangeKeySet ?? new HashSet<int>(tocka.rangeKeys ?? new List<int>()), tocka)
                    .Where(a => TockaIsOp(a) && battle.AllySelectable(a, tocka))
                    .OrderBy(a => a.hpRatio).ThenBy(a => -a.aggroSeq).ThenBy(a => -a.id).FirstOrDefault();
                if (t != null && hs > 0) battle.Heal(tocka, t, tocka.s.atk * hs);
            }

            void Place(Battle battle, Unit tocka, Unit holder, string kind, bool applied = true)
            {
                Action<Battle, Unit, object> fire = (b, h, ctx) =>
                {
                    switch (kind)
                    {
                        case "s1":
                            TockaBarrier(b, h, tocka.s.atk * N(G(b1, "shield_atk_scale")), N(G(b1, "shield_time")), tocka);
                            var src = (ctx as InjuryEvent)?.source;
                            if (src != null && src.alive && src.side == "enemy")
                                b.ApplyStatus(src, "stun", new StatusOpts { duration = N(G(b1, "stun")), source = tocka });
                            break;
                        case "s2":
                            double dur = N(G(b2, "buff_duration"));
                            if (!(dur > 0)) break;
                            b.AddBuff(h, M("key", TOCKA_ASPD + tocka.id, "duration", dur,
                                "mods", Mods("aspd", N(G(b2, "attack_speed"))), "source", tocka,
                                "tags", KitShared.Tags("skill"),
                                "onRemove", (BuffHook)((bf, bo, u) => TockaSyncAutoOpen(u)),
                                "onExpire", (BuffHook)((bf, bo, u) => TockaSyncAutoOpen(u))));
                            TockaSyncAutoOpen(h);
                            break;
                        case "s3":
                            double init = N(G(b3, "bonus_init_atk")), dec = N(G(b3, "bonus_atk_dec_per_sec")),
                                bdur = N(G(b3, "bonus_duration"));
                            TockaDecayingAtk(b, h, TOCKA_ATK + tocka.id, init, dec, bdur, tocka);
                            if (!KitShared.Up(tocka)) break;
                            TockaDecayingAtk(b, tocka, TOCKA_ATK + tocka.id, init, dec, bdur, tocka);
                            var next = ByRatio(b, tocka, h).FirstOrDefault();
                            if (next != null) Place(b, tocka, next, "s3", false);
                            break;
                    }
                    Night(b, tocka);
                };
                var buff = M(
                    "key", TockaEffectKey(kind, tocka), "source", tocka,
                    "tags", KitShared.Tags("skill", "tocka:effect"),
                    "data", M("tocka", tocka, "kind", kind,
                        "tockaOn", kind == "s1" ? "damage" : "skillStart",
                        "fire", fire));
                if (kind == "s1")
                    buff["observeInjury"] = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        if (ev.type != "elemental" && ev.target != null && ev.target.alive)
                            TockaFire((Battle)bo, ev.target, bf, ev);
                    });
                if (kind == "s2")
                {
                    buff["interval"] = TOCKA_S2_POLL;
                    buff["onTick"] = (BuffHook)((bf, bo, u) =>
                    {
                        if (TockaCastable(u) && TockaTargetMet(u))
                            TockaFire((Battle)bo, u, bf, M("reason", "ready"));
                    });
                }
                battle.AddBuff(holder, buff);
                battle.Fx("buff", M("x", holder.x, "y", holder.y, "id", (double)holder.id, "kind", "tocka"));
                if (applied && KitShared.Up(tocka))
                    battle.AddBuff(tocka, M("key", TOCKA_SNOW_READY, "tags", KitShared.Tags("talent")));
            }

            void SnowBurst(Battle battle, Unit unit, Unit main, AttackHitCtx hc)
            {
                bool s3 = hc.isSkill && unit.skill != null && unit.skill.id == TOCKA_S3;
                double scale = (s3 ? N(G(b3, "attack@atk_scale"), 1) : 1) * unit.s.atkScaleMul;
                string type = unit.profile != null && unit.profile.dmgType == "arts" ? "arts" : "phys";
                var hit = main.alive ? new List<Unit> { main } : new List<Unit>();
                if (snowRadius > 0)
                {
                    foreach (var e in battle.FoesInRadius(main.x, main.y, snowRadius, true))
                    {
                        if (ReferenceEquals(e, main)) continue;
                        battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                            "amount", unit.s.atk * scale, "type", type, "isAttack", true, "isSplash", true,
                            "isSkill", hc.isSkill, "attackId", hc.attackId,
                            "tags", KitShared.Tags("talent", "tocka:snow"))));
                        if (e.alive) hit.Add(e);
                    }
                    battle.Fx("aoe", M("x", main.x, "y", main.y, "radius", snowRadius,
                        "id", (double)unit.id, "skill", "tocka:snow"));
                }
                foreach (var e in hit)
                {
                    if (weakVal > 0 && weakDur > 0)
                        battle.ApplyStatus(e, "weaken", new StatusOpts { duration = weakDur, value = weakVal, source = unit });
                    if (dotScale > 0 && weakDur > 0)
                        battle.AddBuff(e, M("key", TOCKA_SNOW_DOT + unit.id, "duration", weakDur,
                            "interval", 1.0, "source", unit, "tags", KitShared.Tags("talent", "dot"),
                            "onTick", (BuffHook)((bf, bo, t) =>
                            {
                                ((Battle)bo).DealDamage(unit, t, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * dotScale, "type", "arts", "calculation", "precomputed",
                                    "tags", KitShared.Tags("talent", "dot", "tocka:snow"))));
                            })));
                    if (s3 && !ReferenceEquals(e, main))
                        battle.ApplyStatus(e, "stun", new StatusOpts { duration = N(G(b3, "attack@stun")), source = unit });
                }
            }

            void InstallShared(Battle battle)
            {
                KitShared.Once(battle, "tocka:effects", () =>
                {
                    battle.On("skillStart", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var u = KitShared.Get(c, "unit") as Unit;
                        if (u == null) return;
                        foreach (var b in u.buffs.ToList())
                            if (b.data != null && (KitShared.Get(b.data, "tockaOn") as string) == "skillStart")
                                TockaFire(battle, u, b, M("reason", "skillStart"));
                    });
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        TockaSyncAutoOpen(KitShared.Get(c, "unit") as Unit);
                    });
                });
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [TOCKA_S1] = new SkillSpec
                {
                    kind = KindOf(TOCKA_S1), trigger = "NEVER",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        foreach (var a in S1Picks(battle, unit).Take((int)Math.Max(1, Math.Floor(N(G(b1, "max_target"), 1)))))
                            Place(battle, unit, a, "s1");
                        return null;
                    },
                },
                [TOCKA_S2] = new SkillSpec
                {
                    kind = KindOf(TOCKA_S2), trigger = "NEVER",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        foreach (var a in S2Picks(battle, unit).Take((int)Math.Max(1, Math.Floor(N(G(b2, "max_target"), 1)))))
                            Place(battle, unit, a, "s2");
                        return null;
                    },
                },
                [TOCKA_S3] = new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("aspd", N(G(b3, "attack_speed"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(N(G(b3, "attack@max_target"), 1))),
                    },
                    attack = M(
                        "atkScale", N(G(b3, "attack@atk_scale"), 1),
                        "onHitStatus", new HitStatusSpec { key = "stun", duration = N(G(b3, "attack@stun")) }),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["tockaSpAcc"] = 0.0;
                        var held = TockaHeldEffect(battle, unit, "s3");
                        if (held.holder != null) { TockaFire(battle, held.holder, held.buff, M("reason", "tocka")); return null; }
                        var a = ByRatio(battle, unit, null).FirstOrDefault();
                        if (a != null) Place(battle, unit, a, "s3");
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double acc = MemN(unit, "tockaSpAcc") + ctx.dt;
                        while (acc >= 1 - 1e-9)
                        {
                            acc -= 1;
                            var held = TockaHeldEffect(battle, unit, "s3");
                            if (held.holder != null)
                                KitShared.GiveSp(held.holder, N(G(b3, "bonus_sp")), "skill");
                        }
                        unit.mem["tockaSpAcc"] = acc;
                        return null;
                    },
                },
            };

            var talents = KitShared.L(Talent((battle, unit) =>
            {
                battle.On("attack", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (!ReferenceEquals(KitShared.Get(c, "attacker"), unit)) return;
                    var targets = KitShared.Get(c, "targets") as List<Unit>;
                    if (targets == null || targets.Count == 0) return;
                    bool snow = unit.FindBuff(TOCKA_SNOW_READY) != null;
                    if (snow) battle.RemoveBuff(unit, TOCKA_SNOW_READY);
                    if (!(unit.mem.TryGetValue("tockaShots", out var qv) && qv is Dictionary<int, List<Dictionary<string, object>>> q))
                    {
                        q = new Dictionary<int, List<Dictionary<string, object>>>();
                        unit.mem["tockaShots"] = q;
                    }
                    foreach (var t in targets)
                    {
                        if (!q.TryGetValue(t.id, out var list)) q[t.id] = list = new List<Dictionary<string, object>>();
                        list.Add(M("snow", snow, "t", battle.time));
                    }
                }, 0, unit);
                battle.On("death", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var e = KitShared.Get(c, "unit") as Unit;
                    if (e != null && e.side == "enemy" && unit.mem.TryGetValue("tockaShots", out var qv)
                        && qv is Dictionary<int, List<Dictionary<string, object>>> q)
                        q.Remove(e.id);
                }, 0, unit);
            }));

            var outp = M(
                "skills", skills,
                "talents", talents,
                "trait", M("onEachHit", (Func<IAiBattle, Unit, Unit, AttackHitCtx, object>)((b, unit, victim, hc) =>
                {
                    if (hc.kind != "main" || victim == null) return null;
                    if (!(unit.mem.TryGetValue("tockaShots", out var qv)
                          && qv is Dictionary<int, List<Dictionary<string, object>>> shots)) return null;
                    if (!shots.TryGetValue(victim.id, out var q)) return null;
                    var battle = b as Battle;
                    while (q.Count > 0 && N(G(q[0], "t")) < battle.time - TOCKA_SHOT_MAX_AGE) q.RemoveAt(0);
                    if (q.Count == 0) { shots.Remove(victim.id); return null; }
                    var shot = q[0];
                    q.RemoveAt(0);
                    if (q.Count == 0) shots.Remove(victim.id);
                    if (Json.Truthy(G(shot, "snow"))) SnowBurst(battle, unit, victim, hc);
                    return null;
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    InstallShared(battle);
                    string sid = unit.skill != null ? unit.skill.id : null;
                    if (sid != TOCKA_S1 && sid != TOCKA_S2) return;
                    battle.On("tick", (_, __) =>
                    {
                        var sk = unit.skill;
                        if (!KitShared.Up(unit) || !unit.canAct || sk == null || !sk.ready || sk.active
                            || unit.hasFlag("silence")) return;
                        if (battle.time < sk.nextCastAt - 1e-9) return;
                        var picks = sid == TOCKA_S1 ? S1Picks(battle, unit) : S2Picks(battle, unit);
                        if (picks.Count > 0) sk.Activate("SP_FULL");
                    }, 0, unit);
                }));
            return outp;
        }
    }
}
