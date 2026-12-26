// Stronghold.Sim / Kits/Tier6d.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_6_07-siege2.js … 6_10-nymph.js。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 维娜·维多利亚 6_07（术战者）
        static Dictionary<string, object> Siege2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var mod = KitShared6.ModuleBb(chess);
            bool isDef = KitShared6.OnDefaultSkill(chess);
            string sid = KitShared6.SelectedSkill(chess, def);
            object tGrid = LA5(LA5(def, "talents")?.FirstOrDefault(), "rangeGrid") is List<object> tg && tg.Count > 0
                ? tg
                : KitShared.L(
                    KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
                    KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
                    KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0));
            string tokId = (LA5(chess, "tokens")?.OfType<string>().FirstOrDefault(t => t.Contains("vlion")))
                           ?? "token_10040_siege2_vlion";
            bool Mine(Unit u, Unit unit) => ReferenceEquals(u, unit)
                || (u != null && u.kind == "token" && ReferenceEquals(u.ownerUnit, unit));

            var skills = KitShared5.Skills(
                ("skchr_siege2_1", () => new SkillSpec
                {
                    kind = "instant",
                    attack = M("onHit", (Func<SkillHitCtx, object>)(hc =>
                    {
                        var battle = hc.battle as Battle;
                        var unit = hc.unit;
                        if (battle == null) return null;
                        object grid = KitShared6.SkillGridOf(def) ?? KitShared6.N4;
                        foreach (var e in battle.UnitsInGrid(unit, grid, "enemy"))
                            if (!e.isFlying && e.alive)
                                battle.DealDamage(unit, e, battle.MakeDamage(M(
                                    "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")), "type", "true",
                                    "isSkill", true, "tags", KitShared.Tags("skill"))));
                        KitShared3.FxAt(battle, "aoe", unit);
                        return null;
                    })),
                }),
                ("skchr_siege2_2", () => new SkillSpec
                {
                    kind = "toggle",
                    mods = M("atkPct", KitShared5.Num(G5(bb, "atk"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "attack@max_target"), 2))),
                        rangeGrid = KitShared6.SkillGridOf(def),
                    },
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_siege2_2")
                    {
                        double need = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "buff_stack_cnt"), 2)));
                        double spr = KitShared5.Num(G5(bb, "sp_recovery_per_sec"));
                        if (spr > 0)
                            KitShared6.Aura(battle, unit, 0.25, () =>
                            {
                                int n = battle.UnitsInGrid(unit, tGrid, "ally")
                                    .Count(a => !ReferenceEquals(a, unit) && a.kind != "device"
                                        && battle.AllySelectable(a, unit));
                                if (n >= need)
                                    battle.AddBuff(unit, M("key", "siege2:homeland",
                                        "mods", M("spRecoveryFlat", spr), "duration", 0.4, "refresh", "replace"));
                            });
                    }
                    double frag = KitShared5.Num(G5(tb, "damage_scale"), 1) - 1;
                    double tremMul = KitShared5.Num(G5(mod, "damage_scale"), 1);
                    if (frag > 0)
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            foreach (var e in battle.enemies)
                                if (e.alive && e.blockedBy != null && Mine(e.blockedBy, unit))
                                    battle.ApplyStatus(e, "fragile", new StatusOpts
                                    {
                                        duration = 0.4, value = frag, source = unit,
                                    });
                        });
                    if (tremMul > 1)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var t = c.target;
                            if (!Mine(c.source, unit) || t == null || t.side != "enemy" || c.dmg == null) return;
                            if (t.FindBuff("tremble") == null
                                && !(t.s.flags.TryGetValue("tremble", out var tr) && tr)) return;
                            c.dmg.mul *= tremMul;
                        }, 0, unit);
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared5.Num(G5(bb, "atk")),
                        "batPct", KitShared6.BatOf(G5(bb, "base_attack_time"), def)),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "attack@max_target"), 1))),
                    },
                    attack = M("dmgType", "true"),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var lions = new List<Unit>();
                        foreach (var tile in KitShared6.FreeTiles(battle, unit, tGrid, false, false))
                        {
                            var lion = battle.SpawnToken(unit, tokId, tile[0], tile[1],
                                M("duration", ctx.skill.timeLeft));
                            if (lion == null) continue;
                            lions.Add(lion);
                            var kit = lion.kit as Dictionary<string, object>;
                            if (!(kit != null && Json.Truthy(G5(kit, "fromTokens"))) && lion.profile != null)
                                lion.profile.dmgType = "true";
                            battle.Fx("summon", M("x", lion.x, "y", lion.y, "id", (double)lion.id, "src", (double)unit.id));
                        }
                        unit.mem["vlions"] = lions;
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var lions = unit.mem.TryGetValue("vlions", out var lv) ? lv as List<Unit> : null;
                        unit.mem["vlions"] = null;
                        if (lions != null)
                            foreach (var lion in lions)
                                if (lion.alive) battle.Retreat(lion, "expired", true);
                        battle.SetExtraRange(unit, null);
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        if (!isDef) return;
                        string sig = "";
                        battle.On("tick", (ctx, _) =>
                        {
                            if (!KitShared6.Live(unit) || unit.skill == null || !unit.skill.active) { sig = ""; return; }
                            var keys = new List<int>();
                            foreach (var a in battle.UnitsInGrid(unit, tGrid, "ally"))
                                foreach (var e in a.blocking)
                                    if (e.alive) keys.Add(KitShared6.KeyOf(e));
                            string s = string.Join(",", keys);
                            if (s == sig) return;
                            sig = s;
                            battle.SetExtraRange(unit, keys);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double dr = KitShared5.Num(G5(t0, "damage_resistance"));
                        double atk = KitShared5.Num(G5(t0, "atk"));
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            var allies = battle.UnitsInGrid(unit, tGrid, "ally")
                                .Where(a => a.kind != "device" && battle.AllySelectable(a, unit)).ToList();
                            if (!allies.Contains(unit)) allies.Add(unit);
                            if (dr > 0)
                                foreach (var a in allies)
                                    battle.AddBuff(a, M("key", "siege2:sigh",
                                        "mods", M("physTakenMul", 1 - dr), "duration", 0.4, "refresh", "replace"));
                            int n = allies.Count(a => !ReferenceEquals(a, unit));
                            if (n > 0 && atk != 0)
                                battle.AddBuff(unit, M("key", "siege2:kings",
                                    "mods", M("atkPct", atk * n), "duration", 0.4, "refresh", "replace"));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double durN = KitShared5.Num(G5(t1, "not_combat_normal"), KitShared5.Num(G5(t1, "not_combat")));
                        double durE = KitShared5.Num(G5(t1, "not_combat_elite"), durN);
                        var seen = new HashSet<Unit>();
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var t = c.target;
                            if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy" || seen.Contains(t)) return;
                            double dur = KitShared6.IsElite(t) ? durE : durN;
                            if (!(dur > 0)) return;
                            seen.Add(t);
                            if (t.alive)
                                battle.ApplyStatus(t, "tremble", new StatusOpts { duration = dur, source = unit });
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double aspd = KitShared5.Num(G5(tb, "attack_speed"));
                        if (aspd == 0) return;
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            if (unit.blocking.Count == 0)
                                battle.AddBuff(unit, M("key", "siege2:free",
                                    "mods", M("aspd", aspd), "duration", 0.4, "refresh", "replace"));
                        });
                    })));
        }

        // =============================================================================================================
        // 焰影苇草 6_08（咒愈师）
        static Dictionary<string, object> Reed2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var mod = KitShared6.ModuleBb(chess);
            bool isDef = KitShared6.OnDefaultSkill(chess);
            double selfAtk = 0;
            foreach (var kv in bb)
            {
                if (kv.Key.StartsWith("talent@", StringComparison.Ordinal)) continue;
                if (kv.Key == "atk" || kv.Key.EndsWith(".atk", StringComparison.Ordinal))
                {
                    selfAtk = KitShared5.Num(kv.Value);
                    break;
                }
            }
            double sProb = KitShared5.Num(G5(bb, "talent@prob"), KitShared5.Num(G5(t0, "prob")));
            double dot = KitShared5.Num(G5(bb, "talent@s3_atk_scale"));
            double aoe = KitShared5.Num(G5(bb, "talent@aoe_scale"));
            double aoeR = KitShared5.Num(G5(bb, "talent@range_radius"), 1.7);
            double scorchAtk = KitShared5.Num(G5(t0, "atk"));
            double scorchFragile = KitShared5.Num(G5(t0, "damage_scale"), 1) - 1;

            void Scorch(Battle battle, Unit unit, Unit e)
            {
                if (e == null || !e.alive) return;
                var sk = unit.skill;
                double dur = isDef && sk != null && sk.active ? Math.Max(0.1, sk.timeLeft)
                    : KitShared5.Num(G5(t0, "duration"), 6);
                battle.AddBuff(e, M("key", "reed2:scorch", "duration", dur, "refresh", "extend",
                    "mods", scorchAtk != 0 ? M("atkPct", scorchAtk) : null, "visible", true, "source", unit));
                if (scorchFragile > 0 && e.alive)
                    battle.ApplyStatus(e, "artsFragile", new StatusOpts
                    {
                        duration = dur, value = scorchFragile, source = unit,
                    });
            }

            var skills = KitShared5.Skills(
                ("skcom_quickattack[3]", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                }),
                ("skchr_reed2_2", () => new SkillSpec
                {
                    kind = "duration",
                    duration = KitShared5.Num(G5(bb, "projectile_life_time")) > 0
                        ? (object)KitShared5.Num(G5(bb, "projectile_life_time")) : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        int n = (int)Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "max_target"), 1)));
                        var cands = battle.AlliesInGrid(unit).Where(a => a.kind == "op" && KitShared6.Live(a))
                            .OrderBy(a => ReferenceEquals(a, unit) ? 0 : 1)
                            .ThenByDescending(a => a.ground ? 1 : 0)
                            .ThenBy(a => a.hpRatio)
                            .ThenBy(a => a.deploySeq)
                            .Take(n).ToList();
                        var fires = cands.Select(a => M("a", a, "acc", 0.0)).ToList();
                        unit.mem["reedFire"] = fires;
                        foreach (var F in fires)
                        {
                            var a = G5(F, "a") as Unit;
                            battle.AddBuff(a, M("key", "reed2:fireball:" + unit.id,
                                "duration", skill.timeLeft, "visible", true, "source", unit));
                            battle.Fx("ember", M("x", a.x, "y", a.y, "id", (double)a.id,
                                "src", (double)unit.id, "n", 3.0));
                        }
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double cd = Math.Max(0.1, KitShared5.Num(G5(bb, "cooldown"), 1.5));
                        var fires = unit.mem.TryGetValue("reedFire", out var fv) ? fv as List<Dictionary<string, object>> : null;
                        if (fires == null) return null;
                        foreach (var F in fires)
                        {
                            var a = G5(F, "a") as Unit;
                            if (!KitShared6.Live(a)) continue;
                            F["acc"] = KitShared5.Num(G5(F, "acc")) + ctx.dt;
                            if (KitShared5.Num(G5(F, "acc")) + 1e-9 < cd) continue;
                            F["acc"] = KitShared5.Num(G5(F, "acc")) - cd;
                            var c = KitShared6.EnemiesIn(battle, a, null);
                            if (c.Count == 0) c = KitShared6.EnemiesIn(battle, unit, null);
                            if (c.Count == 0) continue;
                            Targeting.SortEnemyTargets(battle, a, c, null);
                            battle.DealDamage(unit, c[0], battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale"), 1), "type", "arts",
                                "isSkill", true, "tags", KitShared.Tags("skill", "fireball"), "traitAlly", a)));
                            battle.Fx("strike", M("x", c[0].x, "y", c[0].y, "id", (double)c[0].id, "src", (double)a.id));
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var fires = unit.mem.TryGetValue("reedFire", out var fv) ? fv as List<Dictionary<string, object>> : null;
                        if (fires != null)
                            foreach (var F in fires)
                                battle.RemoveBuff(G5(F, "a") as Unit, "reed2:fireball:" + unit.id);
                        unit.mem["reedFire"] = null;
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double ds = KitShared5.Num(G5(mod, "damage_scale"), 1);
                    if (ds > 1)
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            if (battle.InjuredAlliesInKeys(unit.rangeKeys, unit, false)
                                .Any(a => a.kind == "op" && !ReferenceEquals(a, unit)))
                                battle.AddBuff(unit, M("key", "reed2:corner",
                                    "mods", M("dmgDealtMul", ds), "duration", 0.4, "refresh", "replace"));
                        });
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", selfAtk),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "max_target"), 1))),
                    },
                    onStart = ctx =>
                    {
                        ctx.unit.mem["reedAcc"] = 0.0;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["reedAcc"] = KitShared5.Num(unit.mem["reedAcc"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["reedAcc"]) + 1e-9 < 1) return null;
                        unit.mem["reedAcc"] = KitShared5.Num(unit.mem["reedAcc"]) - 1;
                        if (!(dot > 0)) return null;
                        foreach (var e in battle.enemies)
                            if (e.alive && !e.hidden && e.FindBuff("reed2:scorch") != null)
                                battle.DealDamage(unit, e, battle.MakeDamage(M(
                                    "amount", unit.s.atk * dot, "type", "arts", "isSkill", true,
                                    "tags", KitShared.Tags("skill", "scorch"))));
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var t = c.target;
                            if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy" || !t.alive) return;
                            if (c.type == "element") return;
                            if (c.dmg != null && c.dmg.tags != null && c.dmg.tags.Contains("scorch")) return;
                            double p = unit.skill != null && unit.skill.active ? sProb : KitShared5.Num(G5(t0, "prob"));
                            if (p >= 1 || (p > 0 && battle.Rng() < p)) Scorch(battle, unit, t);
                        }, 0, unit);
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var victim = G5(c, "victim") as Unit;
                            if (unit.skill == null || !unit.skill.active || !KitShared6.Live(unit)) return;
                            if (victim == null || victim.side != "enemy" || victim.FindBuff("reed2:scorch") == null || !(aoe > 0)) return;
                            double x = victim.x, y = victim.y;
                            battle.After(0, (b, __) =>
                            {
                                if (!KitShared6.Live(unit)) return;
                                b.Fx("scorchBurst", M("x", x, "y", y, "id", (double)unit.id, "r", aoeR));
                                foreach (var e in b.FoesInRadius(x, y, aoeR, true))
                                {
                                    if (!e.alive) continue;
                                    b.DealDamage(unit, e, b.MakeDamage(M(
                                        "amount", unit.s.atk * aoe, "type", "arts", "isSkill", true,
                                        "isSplash", true, "tags", KitShared.Tags("skill", "scorch"))));
                                    Scorch(b, unit, e);
                                }
                            }, unit);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double share = KitShared5.Num(G5(t1, "scale"));
                        double boost = KitShared5.Num(G5(t1, "heal_scale"), 1);
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || ReferenceEquals(c.target, unit)) return;
                            if (c.opts != null && c.opts.reflect) return;
                            if (boost != 1) c.amount *= boost;
                            if (share > 0 && c.amount > 0)
                                battle.Heal(unit, unit, c.amount * share, new HealOpts { self = true, reflect = true });
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 塑心 6_09（巫役）
        static Dictionary<string, object> Cello(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var mod = KitShared6.ModuleBb(chess);
            string sid = KitShared6.SelectedSkill(chess, def);
            var rawSkills = LA5(chess, "skills");
            bool isS1 = sid == "skchr_cello_1" || rawSkills == null || rawSkills.Count == 0;
            double Boost(Unit c) => KitShared5.Num(c.mem.TryGetValue("celloBoost", out var bv2) ? bv2 : null) is double v && v > 0 ? v : 1;
            double Scaled(double v, Unit c) => 1 + (v - 1) * Boost(c);

            void PickPartner(Battle battle, Unit unit)
            {
                unit.mem["celloPick"] = 0.5;
                var ops = battle.AlliesInGrid(unit).Where(a => !ReferenceEquals(a, unit) && a.kind == "op").ToList();
                Unit best = null;
                foreach (var a in ops) if (best == null || a.s.atk > best.s.atk + 1e-9) best = a;
                unit.mem["celloPartner"] = best;
            }

            var skills = KitShared5.Skills(
                ("skchr_cello_2", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                    targeting = new TargetingSpec { maxTargets = 2.0 },
                    onStart = ctx =>
                    {
                        PickPartner((Battle)ctx.battle, ctx.unit);
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["celloPick"] = KitShared5.Num(unit.mem["celloPick"]) - ctx.dt;
                        var partner = unit.mem.TryGetValue("celloPartner", out var pv) ? pv as Unit : null;
                        if (KitShared5.Num(unit.mem["celloPick"]) > 0 && KitShared6.Live(partner)) return null;
                        PickPartner(battle, unit);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["celloPartner"] = null;
                        return null;
                    },
                }),
                ("skchr_cello_3", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared5.Num(G5(bb, "atk"))),
                    targeting = KitShared6.SkillGridOf(def) != null
                        ? new TargetingSpec { rangeGrid = KitShared6.SkillGridOf(def) } : null,
                    attack = M("noAttack", true),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["celloBoost"] = KitShared5.Num(G5(bb, "scale_delta_to_one"), 1);
                        ctx.unit.mem["celloAcc"] = double.PositiveInfinity;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["celloAcc"] = KitShared5.Num(unit.mem["celloAcc"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["celloAcc"]) < 0.5) return null;
                        unit.mem["celloAcc"] = 0.0;
                        var ops = battle.AlliesInGrid(unit).Where(a => !ReferenceEquals(a, unit) && a.kind == "op").ToList();
                        Unit Top(Func<Unit, double> f)
                        {
                            Unit best = null;
                            foreach (var a in ops) if (best == null || f(a) > f(best) + 1e-9) best = a;
                            return best;
                        }
                        void Give(Unit a, string key, Dictionary<string, object> m)
                        {
                            if (a == null) return;
                            battle.AddBuff(a, M("key", key, "mods", m, "duration", 0.75, "refresh", "replace",
                                "source", unit, "visible", true));
                        }
                        Give(Top(a => a.@base["maxHp"]), "cello:tango:hp",
                            M("hpPct", KitShared5.Num(G5(bb, "cello_s_3[max_hp].max_hp"))));
                        Give(Top(a => a.@base["atk"]), "cello:tango:atk",
                            M("atkPct", KitShared5.Num(G5(bb, "cello_s_3[atk].atk"))));
                        Give(Top(a => a.@base["def"]), "cello:tango:def",
                            M("defPct", KitShared5.Num(G5(bb, "cello_s_3[def].def"))));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["celloBoost"] = 1.0;
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "trait", isS1 ? M("noAttackUnlessSkill", true, "priority", "notBurst") : null,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid != "skchr_cello_2") return;
                    double ratio = KitShared5.Num(G5(bb, "ep_damage_ratio"));
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        var s = c.source;
                        var t = c.target;
                        var d = c.dmg;
                        if (!(ratio > 0) || unit.skill == null || !unit.skill.active || !KitShared6.Live(unit)) return;
                        if (s == null || t == null || t.side != "enemy" || !Damage.HasHp(t) || d == null || d.cancel) return;
                        if (d.type == "element" || d.type == "elemental" || !(d.amount > 0)) return;
                        var partner = unit.mem.TryGetValue("celloPartner", out var pv) ? pv as Unit : null;
                        if (!ReferenceEquals(s, unit) && !ReferenceEquals(s, partner)) return;
                        KitShared6.ElementDmg(battle, unit, t, "apoptosis", unit.s.atk * ratio);
                    }, -1000, unit);
                }),
                "skill", new SkillSpec
                {
                    kind = "charges",
                    targeting = new TargetingSpec { priority = "notBurst" },
                    attack = M(
                        "atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1),
                        "onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var battle = hc.battle as Battle;
                            if (battle != null && hc.target != null && hc.target.alive)
                                KitShared6.ElementDmg(battle, hc.unit, hc.target, "apoptosis",
                                    hc.unit.s.atk * KitShared5.Num(G5(bb, "ep_damage_ratio")));
                            return null;
                        })),
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double er = KitShared5.Num(G5(t0, "ep_damage_ratio"));
                        double slug = KitShared5.Num(G5(t0, "sluggish"));
                        KitShared6.Aura(battle, unit, 1, () =>
                        {
                            foreach (var e in KitShared6.EnemiesIn(battle, unit, null))
                            {
                                if (er > 0)
                                    KitShared6.ElementDmg(battle, unit, e, "apoptosis", unit.s.atk * er, "talent");
                                if (slug > 0 && e.alive)
                                    battle.ApplyStatus(e, "sluggish", new StatusOpts { duration = slug, source = unit });
                            }
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double amp = KitShared5.Num(G5(t1, "ep_damage_scale"), 1);
                        double frag = KitShared5.Num(G5(t1, "damage_scale"), 1) - 1;
                        double elite = KitShared5.Num(G5(tb, "ep_damage_scale"), 1);
                        double dot = KitShared5.Num(G5(t1, "damage_value"));
                        bool fieldWide = G5(t1, "damage_value") != null;
                        double dotIv = Math.Max(0.1, KitShared5.Num(G5(t1, "interval"), 1));
                        unit.mem["celloAmp"] = amp;
                        unit.mem["celloWide"] = fieldWide;
                        var S = KitShared6.Bstate(battle);
                        if (!S.TryGetValue("cellos", out var cv) || !(cv is HashSet<Unit> cellos))
                        {
                            cellos = new HashSet<Unit>();
                            S["cellos"] = cellos;
                            battle.On("elementHit", (ctx, _) =>
                            {
                                var c = (ElementHitCtx)ctx;
                                var t = c.target;
                                var d = c.dmg;
                                if (d == null || d.type != "element" || d.element != "apoptosis" || t == null || t.side != "enemy") return;
                                double best = 1;
                                foreach (var cc in cellos)
                                {
                                    bool wide = cc.mem.TryGetValue("celloWide", out var wv) && Json.Truthy(wv);
                                    if (!KitShared6.Live(cc) || !(wide || (t != null && cc.rangeKeySet != null
                                        && Body.BodyInRange((IBodyUnit)t, cc.rangeKeySet)))) continue;
                                    double v = Scaled(KitShared5.Num(cc.mem.TryGetValue("celloAmp", out var av) ? av : null), cc);
                                    if (v > best) best = v;
                                }
                                if (best > 1) d.mul *= best;
                            });
                        }
                        if (amp > 1) ((HashSet<Unit>)S["cellos"]).Add(unit);
                        if (elite > 1)
                            KitShared6.OnElementHit(battle, unit, c =>
                                ReferenceEquals(c.source, unit) && c.target != null && c.target.side == "enemy"
                                && KitShared6.IsElite(c.target) ? elite : 1);
                        if (frag > 0)
                            KitShared6.Aura(battle, unit, 0.25, () =>
                            {
                                foreach (var e in KitShared6.EnemiesIn(battle, unit, null))
                                    if (e.FindBuff("apoptosisBurst") != null)
                                        battle.ApplyStatus(e, "elemFragile", new StatusOpts
                                        {
                                            duration = 0.4, value = frag * Boost(unit), source = unit,
                                        });
                            });
                        if (dot > 0)
                            KitShared6.Aura(battle, unit, dotIv, () =>
                            {
                                foreach (var e in battle.enemies)
                                    if (e.alive && !e.hidden && e.FindBuff("apoptosisBurst") != null)
                                        battle.DealDamage(unit, e, battle.MakeDamage(M(
                                            "amount", dot * Boost(unit), "type", "elemental", "element", "apoptosis",
                                            "canDodge", false, "tags", KitShared.Tags("talent", "elementDmg"))));
                            });
                        double mFrag = KitShared5.Num(G5(mod, "damage_scale"), 1) - 1;
                        if (mFrag > 0)
                            KitShared6.Aura(battle, unit, 0.25, () =>
                            {
                                foreach (var e in KitShared6.EnemiesIn(battle, unit, null))
                                    battle.ApplyStatus(e, "elemFragile", new StatusOpts
                                    {
                                        duration = 0.4, value = mFrag, source = unit,
                                    });
                            });
                    })));
        }

        // =============================================================================================================
        // 妮芙 6_10（本源术师，隐藏）
        static Dictionary<string, object> Nymph6(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

            void Soul(Battle battle, Unit unit, Unit t, double scale)
            {
                var burst = t.FindBuff("apoptosisBurst");
                if (burst == null || !(scale > 0)) return;
                string key = "nymph:soul:" + unit.id;
                var cur = t.FindBuff(key);
                if (cur != null)
                {
                    cur.data["scale"] = Math.Max(KitShared5.Num(G5(cur.data, "scale")), scale);
                    cur.timeLeft = Math.Max(cur.timeLeft, burst.timeLeft);
                    return;
                }
                battle.AddBuff(t, M("key", key, "duration", Math.Max(0.1, burst.timeLeft), "interval", 1.0,
                    "source", unit, "data", M("scale", scale),
                    "onTick", (BuffHook)((buff, b, e) =>
                    {
                        if (e.FindBuff("apoptosisBurst") == null) return;
                        var bb2 = (Battle)b;
                        bb2.DealDamage(unit, e, bb2.MakeDamage(M(
                            "amount", unit.s.atk * KitShared5.Num(G5(buff.data, "scale")),
                            "type", "elemental", "element", "apoptosis", "canDodge", false,
                            "tags", KitShared.Tags("talent", "elementDmg"))));
                    })));
            }

            return M(
                "skill", new SkillSpec
                {
                    kind = "charges",
                    attack = M(
                        "atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1),
                        "splashRadius", KitShared5.Num(G5(bb, "projectile_range"), 1.5),
                        "splashScale", 1.0,
                        "onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var battle = hc.battle as Battle;
                            if (battle == null) return null;
                            var target = hc.target;
                            if (target != null && target.alive && KitShared5.Num(G5(bb, "fear")) > 0)
                                battle.ApplyStatus(target, "fear", new StatusOpts
                                {
                                    duration = KitShared5.Num(G5(bb, "fear")), source = hc.unit,
                                });
                            battle.Fx("shockBlast", M("x", target != null ? target.x : hc.unit.x,
                                "y", target != null ? target.y : hc.unit.y, "id", (double)hc.unit.id));
                            return null;
                        })),
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var t = c.target;
                            if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy" || c.type == "element") return;
                            if (c.dmg == null || !c.dmg.isAttack) return;
                            bool skillHit = c.dmg.isSkill;
                            if (t.alive)
                                Soul(battle, unit, t, skillHit
                                    ? KitShared5.Num(G5(bb, "element_atk_scale"), KitShared5.Num(G5(t0, "element_atk_scale")))
                                    : KitShared5.Num(G5(t0, "element_atk_scale")));
                            if (skillHit && t.alive)
                                KitShared6.ElementDmg(battle, unit, t, "apoptosis",
                                    c.amount * KitShared5.Num(G5(bb, "ep_damage_ratio")));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double atk = KitShared5.Num(G5(t1, "atk"));
                        double max = Math.Max(1, Math.Floor(KitShared5.Num(G5(t1, "max_stack_cnt"), 10)));
                        bool fieldWide = G5(t1, "stack_cnt_check") != null;
                        double aspd = KitShared5.Num(G5(t1, "attack_speed"));
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["nymphKey"] = 0.0;
                        }, 0, unit);
                        battle.On("elementBurst", (ctx, _) =>
                        {
                            var c = (ElementBurstCtx)ctx;
                            if (c.element != "apoptosis" || !KitShared6.Live(unit) || c.target == null || c.target.side != "enemy") return;
                            if (!fieldWide && (c.target == null || unit.rangeKeySet == null
                                || !Body.BodyInRange((IBodyUnit)c.target, unit.rangeKeySet))) return;
                            double n = Math.Min(max,
                                KitShared5.Num(unit.mem.TryGetValue("nymphKey", out var nv) ? nv : null) + 1);
                            unit.mem["nymphKey"] = n;
                            battle.AddBuff(unit, M("key", "nymph:key",
                                "mods", M("atkPct", atk * n, "aspd", fieldWide && n >= max ? aspd : 0.0)));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double ds = KitShared5.Num(G5(tb, "damage_scale"), 1);
                        if (!(ds > 1)) return;
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.target != null && c.dmg != null
                                && c.target.s.flags.TryGetValue("burstLock", out var bl) && bl)
                                c.dmg.mul *= ds;
                        }, 0, unit);
                    })));
        }
    }
}
