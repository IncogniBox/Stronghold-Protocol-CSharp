// Stronghold.Sim / Kits/Tier5a.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_5_01 … 5_06（tier-5 前半）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // tier5 的公共简写（其余 Tier5 文件共用）
        static object G5(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O5(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA5(object o, string k) => KitShared.ListOf(o, k);
        static Dictionary<string, object> Mod5(params object[] kv) => KitShared5.Mods(kv);
        static Dictionary<string, object> TBB5(Dictionary<string, object> chess, int i) => KitShared5.Talent(chess, i);
        static Dictionary<string, object> TR5(Dictionary<string, object> chess) => KitShared5.TraitBb(chess);
        static string SID5(Dictionary<string, object> chess, Dictionary<string, object> def) => KitShared5.SelectedId(chess, def);

        // =============================================================================================================
        // 5_01 圣约送葬人
        static Dictionary<string, object> Excu2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tm = TBB5(chess, -1);
            string sid = SID5(chess, def);
            double prob = KitShared5.Num(G5(bb, "prob")), refill = KitShared5.Num(G5(bb, "recover_cnt"), 1);
            bool isLaterano(Unit u) => KitShared5.InFaction(u, "lateranoShip", "laterano");

            Func<SkillHitCtx, object> verdictHit = hc =>
            {
                var target = hc.target;
                var u = hc.unit;
                if (target != null && target.side == "enemy"
                    && u.mem.TryGetValue("verdict", out var vv) && vv is HashSet<Unit> set) set.Add(target);
                return null;
            };

            var kit = M(
                "skills", KitShared5.Skills(
                    ("skchr_excu2_1", () => new SkillSpec
                    {
                        kind = "ammo",
                        ammo = KitShared5.Num(G5(bb, "attack@trigger_time"), 8),
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                            "defIgnoreFlat", KitShared5.Num(G5(bb, "def_penetrate_fixed"))),
                        targeting = KitShared5.SkillRange(chess, def),
                    }),
                    ("skchr_excu2_3", () => new SkillSpec
                    {
                        kind = "ammo",
                        ammo = KitShared5.Num(G5(bb, "attack@trigger_time"), 16),
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                            "batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                        targeting = KitShared5.SkillRange(chess, def),
                        attack = M("onEachHit", verdictHit),
                        onStart = ctx =>
                        {
                            var unit = ctx.unit;
                            unit.mem["verdict"] = new HashSet<Unit>();
                            if (unit.profile != null)
                            {
                                if (!unit.mem.TryGetValue("verdictHeal0", out var h0) || h0 == null)
                                {
                                    h0 = KitShared5.Num(unit.profile.selfHeal, 50);
                                    unit.mem["verdictHeal0"] = h0;
                                }
                                unit.profile.selfHeal = KitShared5.Num(h0, 50) * KitShared5.Num(G5(bb, "trait_ratio"), 1);
                            }
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var hit = unit.mem.TryGetValue("verdict", out var hv) ? hv as HashSet<Unit> : null;
                            unit.mem["verdict"] = null;
                            if (unit.profile != null && unit.mem.TryGetValue("verdictHeal0", out var h0) && h0 != null)
                                unit.profile.selfHeal = KitShared5.Num(h0, 50);
                            if (hit != null && unit.alive)
                            {
                                foreach (var e in hit)
                                    if (e.alive)
                                        b.DealDamage(unit, e, b.MakeDamage(M(
                                            "amount", unit.s.atk * KitShared5.Num(G5(bb, "attack@final_atk_scale")),
                                            "type", "phys", "isSkill", true, "tags", KitShared.Tags("skill", "verdict"))));
                                KitShared3.FxAt(b, "aoe", unit, M("r", 1.5, "skill", "excu2"));
                            }
                            b.RemoveBuff(unit, "excu2:verdict");
                            return null;
                        },
                    })),
                "skill", new SkillSpec
                {
                    kind = "ammo",
                    ammo = KitShared5.Num(G5(bb, "attack@trigger_time"), 12),
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                        "defPct", KitShared5.Num(G5(bb, "def")),
                        "blockCnt", KitShared5.Num(G5(bb, "block_cnt"))),
                    // 0.4 PRTS：+2000 伤判，敌方来源、非远程（damageApplyWay）的伤害按 prob 闪避，成功则补弹。
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var u = ctx.unit;
                        var buff = Buffs.MakeBuff(M("key", "excu2:meleeDodge", "tags", KitShared.Tags("skill")));
                        buff.injuryPriority = 2000;
                        buff.injury = (BuffInjuryHook)((bf, bo, ev) =>
                        {
                            if (ev.source == null || ev.source.side != "enemy") return;
                            if (Damage.DamageApplyWay(ev.dmg) == "RANGED") return;
                            if (ev.dodge(prob)) u.skill.AddAmmo(refill);
                        });
                        b.AddBuff(u, buff);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ((Battle)ctx.battle).RemoveBuff(ctx.unit, "excu2:meleeDodge");
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double spent = 0;
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) spent = 0;
                        }, 0, unit);
                        battle.On("skillEnd", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) spent = 0;
                        }, 0, unit);
                        battle.On("ammoUsed", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) spent++;
                        }, 0, unit);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "attacker"), unit)) return;
                            if (unit.mem.TryGetValue("extraAttack", out var ea) && Json.Truthy(ea)) return;
                            if (!KitShared5.On(unit)) return;
                            double p = KitShared5.Num(G5(t0, "prob"))
                                + (unit.skill != null && unit.skill.active ? KitShared5.Num(G5(t0, "prob_add")) * spent : 0);
                            if (!(p > 0) || !battle.rng.Chance(Math.Min(1, p))) return;
                            int dep = unit.deploySeq;
                            battle.After(0, (b, __) =>
                            {
                                if (!KitShared5.On(unit) || unit.deploySeq != dep || !unit.canAct
                                    || (unit.s.flags.TryGetValue("disarm", out var dv) && dv)) return;
                                unit.mem["extraAttack"] = true;
                                bool hit = false;
                                try { hit = b.ForceAttack(unit, null, true); }
                                finally { unit.mem["extraAttack"] = false; }
                                if (hit) KitShared3.FxAt(b, "extraAttack", unit);
                            }, unit);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            var sk = G5(c, "skill") as SkillRuntime;
                            if (sk == null || sk.kind != "ammo") return;
                            int n = battle.Allies().Count(a => KitShared5.IsOp(a) && isLaterano(a));
                            double stacks = Math.Min(KitShared5.Num(G5(t1, "add_count_max_stack"), 4), n);
                            if (stacks > 0) sk.AddAmmo(stacks * KitShared5.Num(G5(t1, "add_count"), 1));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_excu2_3")
                        battle.On("ammoUsed", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit) || unit.skill == null || !unit.skill.active) return;
                            battle.AddBuff(unit, M("key", "excu2:verdict", "refresh", "stack",
                                "maxStacks", Math.Max(1, KitShared5.Num(G5(bb, "attack@max_stack_cnt"), 30)),
                                "mods", Mod5("atkPct", KitShared5.Num(G5(bb, "attack@atk")))));
                        }, 0, unit);
                    if (sid != null && sid != "skchr_excu2_2") return;
                }));

            // REA-Y: 官方 battle_equip_table 的展示部分（trait.bb.value 是特性每 hit 回血，不是专精值）
            var traitBase = O5(chess, "traitBase");
            object trait = tm.TryGetValue("trigger_cnt[equip]", out var eq) && eq != null
                && G5(traitBase, "bb") is Dictionary<string, object> tbb && G5(tbb, "value") != null
                ? M("selfHeal", KitShared5.Num(G5(tbb, "value"), 50))
                : null;
            kit["trait"] = trait;
            return kit;
        }

        // =============================================================================================================
        // 5_02 缇缇
        static Dictionary<string, object> Titi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            string sid = SID5(chess, def);
            double hitSleep = KitShared5.Num(G5(bb, "attack@sleep"), KitShared5.Num(G5(bb, "sleep"), 5));
            double minS = KitShared5.Num(G5(bb, "min_atk_scale"), 1);
            double maxS = KitShared5.Num(G5(bb, "max_atk_scale"), minS);
            double chainSleep = KitShared5.Num(G5(bb, "sleep"), hitSleep);
            double radius = KitShared5.Num(G5(bb, "range_radius"), 1.5);
            double chainN = Math.Max(1, KitShared5.Num(G5(bb, "max_target"), 1));
            bool isSargonMinos(Unit u) => KitShared5.InFaction(u, "sargonShip", "sargon", "minos");
            double t0Scale(Unit u) => sid == "skchr_titi_2" && u.skill != null && u.skill.active
                ? KitShared5.Num(G5(bb, "talent_scale"), 1) : 1;

            void Ward(Battle battle, Unit unit, Unit a)
            {
                bool entered = !a.buffs.Any(x => (x.status ?? x.key) == "sleep");
                battle.AddBuff(a, M("key", "titi:ward", "flags", M("sleep", true), "visible", true,
                    "status", "sleep", "data", M("src", unit)));
                battle.ReleaseBlocked(a);
                if (battle.HasHook("statusApplied"))
                    battle.Emit("statusApplied", M("source", unit, "target", a, "status", "sleep",
                        "duration", double.PositiveInfinity, "entered", entered));
            }

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_titi_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                        attack = M("onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var battle = hc.battle as Battle;
                            var target = hc.target;
                            if (battle == null || target == null || !target.alive) return null;
                            if (target.s.flags.TryGetValue("sleep", out var sl) && sl) return null;
                            if (!battle.rng.Chance(KitShared5.Num(G5(bb, "attack@prob")))) return null;
                            battle.ApplyStatus(target, "sleep", new StatusOpts
                            {
                                duration = KitShared5.Num(G5(bb, "attack@sleep")),
                                source = hc.unit,
                            });
                            return null;
                        })),
                    }),
                    ("skchr_titi_2", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                        attack = M("noAttack", true),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var pick = battle.AlliesInGrid(unit)
                                .Where(a => !ReferenceEquals(a, unit) && KitShared5.IsOp(a) && a.hp > 0)
                                .OrderBy(a => a.hpRatio).ThenBy(a => a.id).FirstOrDefault();
                            unit.mem["titiWard"] = pick != null ? new List<Unit> { unit, pick } : new List<Unit> { unit };
                            foreach (var a in (List<Unit>)unit.mem["titiWard"]) Ward(battle, unit, a);
                            unit.mem["titiWardAcc"] = KitShared5.AURA_IV;
                            KitShared3.FxAt(battle, "sleepGuard", unit);
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            double acc = KitShared5.Num(unit.mem.TryGetValue("titiWardAcc", out var av) ? av : null) + ctx.dt;
                            unit.mem["titiWardAcc"] = acc;
                            if (acc < KitShared5.AURA_IV - 1e-9) return null;
                            unit.mem["titiWardAcc"] = 0.0;
                            var pulsed = new HashSet<Unit>();
                            var wards = unit.mem.TryGetValue("titiWard", out var wv) ? wv as List<Unit> : null;
                            if (wards == null) return null;
                            foreach (var a in wards)
                            {
                                if (!a.alive || !a.deployed || a.FindBuff("titi:ward") == null) continue;
                                foreach (var e in battle.FoesInRadius(a.x, a.y, KitShared5.RING1))
                                {
                                    if (!e.alive) continue;
                                    bool reenter = !pulsed.Contains(e)
                                        && !e.buffs.Any(x => (x.status ?? x.key) == "sleep" && x.timeLeft > KitShared5.AURA_DUR + 1e-9);
                                    pulsed.Add(e);
                                    battle.ApplyStatus(e, "sleep", new StatusOpts
                                    {
                                        duration = KitShared5.AURA_DUR, source = unit, reenter = reenter,
                                    });
                                }
                            }
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var wards = unit.mem.TryGetValue("titiWard", out var wv) ? wv as List<Unit> : null;
                            if (wards != null)
                                foreach (var a in wards)
                                {
                                    var b = a.FindBuff("titi:ward");
                                    if (b != null && ReferenceEquals(G5(b.data, "src"), unit)) battle.RemoveBuff(a, b);
                                }
                            unit.mem["titiWard"] = null;
                            return null;
                        },
                    })),
                "trait", M("hitSleep", true),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                    attack = M(
                        "maxTargets", Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 2)),
                        "onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var battle = hc.battle as Battle;
                            var target = hc.target;
                            if (battle == null || target == null || !target.alive) return null;
                            if (target.s.flags.TryGetValue("sleep", out var sl) && sl) return null;
                            battle.ApplyStatus(target, "sleep", new StatusOpts { duration = hitSleep, source = hc.unit });
                            return null;
                        })),
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        foreach (var a in battle.allyUnits)
                        {
                            var b = a.FindBuff("titi:allySleep");
                            if (b != null && ReferenceEquals(G5(b.data, "src"), unit)) battle.RemoveBuff(a, b);
                        }
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack || c.dmg.isSplash) return;
                            if (c.type == "element") return;
                            var e = c.target;
                            if (e == null || e.side != "enemy" || !e.alive || !IsStill(e)) return;
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared5.Num(G5(t0, "extra_atk_scale")) * t0Scale(unit),
                                "type", "arts", "tags", KitShared.Tags("talent", "titiStill"))));
                        }, 0, unit);
                        KitShared5.WhileOn(battle, unit, 1, () =>
                        {
                            double amount = unit.s.atk * KitShared5.Num(G5(t0, "damage_atk_scale")) * t0Scale(unit);
                            foreach (var e in battle.enemies)
                                if (e.alive && !e.hidden && e.s.flags.TryGetValue("sleep", out var sl) && sl)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                                        "amount", amount, "type", "arts", "tags", KitShared.Tags("talent", "titiDream"))));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            foreach (var a in battle.Allies())
                                if (KitShared5.IsOp(a) && isSargonMinos(a)
                                    && a.hpRatio > KitShared5.Num(G5(t1, "hp_ratio"), 0.5))
                                    battle.AddBuff(a, M("key", "titi:vigor", "duration", KitShared5.AURA_DUR,
                                        "mods", M("aspd", KitShared5.Num(G5(t1, "attack_speed")))));
                        });
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid != null && sid != "skchr_titi_3") return;
                    var asleep = new Dictionary<Unit, double>();
                    void SleepOthers(Unit from)
                    {
                        var cands = battle.FoesInRadius(from.x, from.y, radius)
                            .Where(o => !ReferenceEquals(o, from)
                                && !(o.s.flags.TryGetValue("sleep", out var sl) && sl)
                                && !(o.mem.TryGetValue("candleOwner", out var co) && co != null))
                            .OrderByDescending(o => o.s.taunt)
                            .ThenBy(o => KitShared5.Dist(o, from))
                            .ThenBy(o => o.spawnSeq)
                            .ToList();
                        int n = 0;
                        foreach (var o in cands)
                        {
                            if (n >= chainN) break;
                            if (battle.ApplyStatus(o, "sleep", new StatusOpts { duration = chainSleep, source = unit })) n++;
                        }
                    }
                    battle.On("statusApplied", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((G5(c, "status") as string) == "sleep" && G5(c, "target") is Unit t && t.side == "enemy"
                            && !asleep.ContainsKey(t))
                            asleep[t] = battle.time;
                    }, 0, unit);
                    battle.On("tick", (ctx, _) =>
                    {
                        if (asleep.Count == 0) return;
                        foreach (var kv in asleep.ToList())
                        {
                            var e = kv.Key;
                            if (!e.alive) { asleep.Remove(e); continue; }
                            if (e.s.flags.TryGetValue("sleep", out var sl) && sl) continue;
                            asleep.Remove(e);
                            if (unit.skill == null || !unit.skill.active || !KitShared5.On(unit)) continue;
                            double scale = minS + (maxS - minS) * Math.Min(1, (battle.time - kv.Value) / Math.Max(0.1, chainSleep));
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * scale, "type", "arts", "isSkill", true,
                                "tags", KitShared.Tags("skill", "titiWake"))));
                            battle.Fx("wake", M("x", e.x, "y", e.y, "id", (double)e.id,
                                "scale", Math.Round(scale * 100) / 100));
                            SleepOthers(e);
                        }
                    }, 0, unit);
                    battle.On("kill", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var v = G5(c, "victim") as Unit;
                        if (v == null || v.side != "enemy" || !asleep.ContainsKey(v)) return;
                        asleep.Remove(v);
                        if (unit.skill != null && unit.skill.active && KitShared5.On(unit)) SleepOthers(v);
                    }, 0, unit);
                    battle.On("fatal", (ctx, _) =>
                    {
                        var c = (FatalCtx)ctx;
                        var a = c.unit;
                        if (c.prevented || a.side != "ally" || ReferenceEquals(a, unit)) return;
                        var guard = a.FindBuff("titi:allySleep");
                        if (guard != null)
                        {
                            if (ReferenceEquals(G5(guard.data, "src"), unit)) c.prevented = true;
                            return;
                        }
                        if (!KitShared5.IsOp(a) || unit.skill == null || !unit.skill.active || !KitShared5.On(unit)) return;
                        if (unit.rangeKeySet == null || !unit.rangeKeySet.Contains(a.tileR * Constants.COLS + a.tileC)) return;
                        c.prevented = true;
                        bool entered = !a.buffs.Any(x => (x.status ?? x.key) == "sleep");
                        battle.AddBuff(a, M(
                            "key", "titi:allySleep", "flags", M("sleep", true), "visible", true, "status", "sleep",
                            "data", M("src", unit), "interval", 0.2,
                            "onTick", (BuffHook)((buff, b, x) =>
                            {
                                if (x.hp >= x.s.maxHp - 1e-6) ((Battle)b).RemoveBuff(x, buff);
                            })));
                        if (battle.HasHook("statusApplied"))
                            battle.Emit("statusApplied", M("source", unit, "target", a, "status", "sleep",
                                "duration", double.PositiveInfinity, "entered", entered));
                        KitShared3.FxAt(battle, "sleepGuard", a);
                    }, 5, unit);
                }));

            static bool IsStill(Unit e)
                => e.blockedBy != null || !e.moving
                   || (e.s.flags.TryGetValue("stun", out var st) && st)
                   || (e.s.flags.TryGetValue("noMove", out var nm) && nm)
                   || !(e.s.moveSpeed > 0);
        }

        // =============================================================================================================
        // 5_03 烛煌
        static Dictionary<string, object> Blaze2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double NEARBY_RADIUS = 1.7;
            const double BLAZE_S3_SPLASH = 1.7;
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            var tm = TBB5(chess, -1);
            string sid = SID5(chess, def);
            double lose = KitShared5.Num(G5(bb, "lose_hp_scale"));

            void BurnTiles(Battle battle, Unit unit)
            {
                var tiles = unit.mem.TryGetValue("blazeTiles", out var tv) ? tv as HashSet<int> : null;
                if (tiles == null || tiles.Count == 0) return;
                double acc = KitShared5.Num(unit.mem.TryGetValue("blazeAcc2", out var av) ? av : null) + KitShared5.AURA_IV;
                unit.mem["blazeAcc2"] = acc;
                bool dmgTick = acc >= 1 - 1e-9;
                if (dmgTick) unit.mem["blazeAcc2"] = acc - 1;
                foreach (var e in battle.enemies)
                {
                    if (!e.alive || e.hidden || e.isFlying || !Body.BodyInKeys((IBodyUnit)e, tiles)) continue;
                    battle.AddBuff(e, M("key", "blaze2:ground:" + unit.id, "duration", KitShared5.AURA_DUR,
                        "mods", M("moveMul", Math.Max(0, 1 + KitShared5.Num(G5(bb, "move_speed"))))));
                    if (!dmgTick) continue;
                    double d = battle.DealDamage(unit, e, battle.MakeDamage(M(
                        "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")), "type", "arts",
                        "isSkill", true, "tags", KitShared.Tags("skill", "blazeGround"))));
                    if (d > 0 && e.alive)
                        battle.DealDamage(unit, e, battle.MakeDamage(M(
                            "type", "element", "element", "burn",
                            "amount", d * KitShared5.Num(G5(bb, "element_damage_scale")),
                            "tags", KitShared.Tags("skill", "blazeGround"))));
                }
            }

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_blaze2_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var t = battle.AlliesInGrid(unit).Where(KitShared5.IsOp)
                                .OrderByDescending(a => a.s.maxHp).ThenBy(a => a.id).FirstOrDefault();
                            if (t == null) return null;
                            double r = KitShared5.Num(G5(bb, "range_radius"), 1.5);
                            battle.AddBuff(t, M(
                                "key", "blaze2:aid:" + unit.id,
                                "duration", KitShared5.Num(G5(bb, "max_duration"), 20),
                                "interval", Math.Max(0.1, KitShared5.Num(G5(bb, "interval"), 1)),
                                "visible", true, "data", M("src", unit),
                                "onTick", (BuffHook)((buff, b, x) =>
                                {
                                    var bb2 = (Battle)b;
                                    foreach (var e in bb2.FoesInRadius(x.x, x.y, r))
                                    {
                                        double d = bb2.DealDamage(unit, e, bb2.MakeDamage(M(
                                            "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")),
                                            "type", "arts", "isSkill", true,
                                            "tags", KitShared.Tags("skill", "blazeAid"))));
                                        if (d > 0 && e.alive)
                                            bb2.DealDamage(unit, e, bb2.MakeDamage(M(
                                                "type", "element", "element", "burn",
                                                "amount", d * KitShared5.Num(G5(bb, "element_multiplier")),
                                                "tags", KitShared.Tags("skill", "blazeAid"))));
                                    }
                                })));
                            battle.Fx("aoe", M("x", t.x, "y", t.y, "id", (double)unit.id, "r", r, "skill", "blaze2Aid"));
                            return null;
                        },
                    }),
                    ("skchr_blaze2_2", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                            "batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                        targeting = KitShared5.SkillRange(chess, def, t =>
                            t.maxTargets = Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 3))),
                        attack = M("onEachHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var u = hc.unit;
                            var target = hc.target;
                            if (target != null && target.side == "enemy"
                                && u.mem.TryGetValue("blazeTiles", out var tv) && tv is HashSet<int> tiles)
                                tiles.Add((int)Math.Floor(target.y + 0.5) * Constants.COLS + (int)Math.Floor(target.x + 0.5));
                            return null;
                        })),
                        onStart = ctx =>
                        {
                            ctx.unit.mem["blazeTiles"] = new HashSet<int>();
                            ctx.unit.mem["blazeAcc2"] = 0.0;
                            return null;
                        },
                        onAttack = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            b.LoseHp(ctx.unit, ctx.unit.s.maxHp * KitShared5.Num(G5(bb, "attack@hp_ratio")),
                                new LoseHpOpts { source = ctx.unit });
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            ctx.unit.mem["blazeTiles"] = null;
                            return null;
                        },
                    })),
                "skill", new SkillSpec
                {
                    kind = "ammo",
                    ammo = KitShared5.Num(G5(bb, "attack@trigger_time"), 18),
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                        "batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                    attack = M(
                        "splashRadius", BLAZE_S3_SPLASH,
                        "onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var b = hc.battle as Battle;
                            if (b == null) return null;
                            var p = M("x", hc.x, "y", hc.y, "src", (double)hc.unit.id, "r", BLAZE_S3_SPLASH, "element", "burn");
                            if (hc.target != null && hc.target.alive) p["id"] = (double)hc.target.id;
                            b.Fx("splash", p);
                            return null;
                        })),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["blazeAcc"] = 0.0;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        if (!(lose > 0)) return null;
                        var unit = ctx.unit;
                        double acc = KitShared5.Num(unit.mem.TryGetValue("blazeAcc", out var av) ? av : null) + ctx.dt;
                        unit.mem["blazeAcc"] = acc;
                        int guard = 0;
                        while (KitShared5.Num(unit.mem["blazeAcc"]) >= 1 && unit.alive && guard++ < KitShared.STEP_PER_TICK)
                        {
                            unit.mem["blazeAcc"] = KitShared5.Num(unit.mem["blazeAcc"]) - 1;
                            ((Battle)ctx.battle).LoseHp(unit, unit.s.maxHp * lose, new LoseHpOpts { source = unit });
                        }
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("elementBurst", (ctx, _) =>
                        {
                            var c = (ElementBurstCtx)ctx;
                            if (c.element != "burn" || !KitShared5.On(unit) || c.target == null || c.target.side != "enemy") return;
                            KitShared5.ElementHit(battle, unit, c.target,
                                unit.s.atk * KitShared5.Num(G5(t0, "ep_damage_scale")), "blazeMelt", "burn");
                            if (!(unit.mem.TryGetValue("downed", out var dn) && Json.Truthy(dn)))
                                battle.Heal(unit, unit, unit.s.maxHp * KitShared5.Num(G5(t0, "hp_ratio")),
                                    new HealOpts { self = true });
                            battle.Fx("meltdown", M("x", c.target.x, "y", c.target.y, "id", (double)c.target.id));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["downed"] = false;
                        }, 0, unit);
                        battle.On("fatal", (ctx, _) =>
                        {
                            var c = (FatalCtx)ctx;
                            if (!ReferenceEquals(c.unit, unit) || c.prevented
                                || (unit.mem.TryGetValue("downed", out var dn) && Json.Truthy(dn))) return;
                            c.prevented = true;
                            unit.mem["downed"] = true;
                            if (unit.skill != null && unit.skill.active) unit.skill.End("downed");
                            battle.ReleaseBlocked(unit);
                            int dep = unit.deploySeq;
                            battle.AddBuff(unit, M(
                                "key", "blaze2:downed", "visible", true,
                                "shield", KitShared5.Num(G5(t1, "dynamic")), "interval", 0.2,
                                "flags", M("disarm", true, "noHeal", true),
                                "mods", Mod5("hpRegenRatio", KitShared5.Num(G5(t1, "hp_recovery_per_sec_by_max_hp_ratio")),
                                    "blockCnt", -99.0),
                                "onTick", (BuffHook)((buff, b, u) =>
                                {
                                    if (u.deploySeq != dep || u.hp < u.s.maxHp - 1e-6) return;
                                    var bb2 = (Battle)b;
                                    bb2.RemoveBuff(u, buff);
                                    u.mem["downed"] = false;
                                    foreach (var e in bb2.FoesInRadius(u.x, u.y, NEARBY_RADIUS))
                                        if (e.alive)
                                            bb2.ApplyStatus(e, "stun", new StatusOpts
                                            {
                                                duration = KitShared5.Num(G5(t1, "stun")), source = u,
                                            });
                                    bb2.Fx("revive", M("x", u.x, "y", u.y, "id", (double)u.id, "r", NEARBY_RADIUS));
                                })));
                            battle.Fx("downed", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                        }, -50, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    KitShared5.BurstDamageUp(battle, unit, KitShared5.Num(G5(tb, "damage_scale")));
                    KitShared5.BurstSpUp(battle, unit, "blaze2:module", KitShared5.Num(G5(tm, "sp_recovery_per_sec")));
                    if (sid == "skchr_blaze2_2") KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () => BurnTiles(battle, unit));
                    if (sid != null && sid != "skchr_blaze2_3") return;
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        var d = c.dmg;
                        var t = c.target;
                        if (!ReferenceEquals(c.source, unit) || d == null || !d.isAttack || !d.isSkill || d.cancel) return;
                        if (t.side == "enemy" && t.alive && t.FindBuff("burnBurst") != null)
                            KitShared5.ElementHit(battle, unit, t,
                                unit.s.atk * KitShared5.Num(G5(bb, "attack@atk_scale")), "blazeBurn", "burn");
                    }, 0, unit);
                    double maxAmmo = KitShared5.Num(G5(bb, "attack@trigger_time"), 18);
                    battle.On("elementBurst", (ctx, _) =>
                    {
                        var c = (ElementBurstCtx)ctx;
                        var sk = unit.skill;
                        if (c.element != "burn" || sk == null || !sk.active || sk.kind != "ammo" || !KitShared5.On(unit)) return;
                        double n = Math.Min(KitShared5.Num(G5(bb, "ammo_recover")), maxAmmo - sk.ammoLeft);
                        if (n > 0) sk.AddAmmo(n);
                    }, 0, unit);
                }));

            // 故意的偏离：JS 顶层对象的键顺序不影响对拍；trait 没有键。
        }

        // =============================================================================================================
        // 5_04 华法琳（隐藏）
        static Dictionary<string, object> Bldsk5(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var tb = TR5(chess);
            double ratio = KitShared5.Num(G5(bb, "hp_ratio"));
            return M(
                "skill", new SkillSpec
                {
                    kind = "charges",
                    heal = true,
                    trigger = new TriggerSpec { rule = "CUSTOM_RANGE", grid = new List<object>() },
                    onStart = ctx =>
                    {
                        ctx.unit.mem["bldskBonus"] = ctx.unit.mem.TryGetValue("bldskTarget", out var t) ? t : null;
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var v = G5(c, "victim") as Unit;
                            if (v == null || v.side != "enemy" || !KitShared5.On(unit) || !KitShared5.InRange(unit, v)) return;
                            if (unit.skill != null)
                                unit.skill.GainSp(KitShared5.Num(G5(t0, "bldsk_t_1[self].sp")), "talent");
                            var others = battle.AlliesInGrid(unit)
                                .Where(a => !ReferenceEquals(a, unit) && a.skill != null && !a.skill.noSkill
                                    && a.skill.kind != "passive").ToList();
                            var pick = battle.rng.Pick(others);
                            if (pick != null)
                                pick.skill.GainSp(KitShared5.Num(G5(t0, "bldsk_t_1[rand].sp")), "talent");
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        unit.mem["bldskNoSp"] = false;
                        var sk = unit.skill;
                        if (sk == null || !sk.ready || (unit.s.flags.TryGetValue("silence", out var si) && si)) return;
                        var t = c.targets.Count > 0 ? c.targets[0] : null;
                        if (t == null || t.side != "ally" || !(t.hpRatio < KitShared5.HALF_HP)) return;
                        unit.mem["bldskTarget"] = t;
                        if (sk.Activate("DEFAULT")) unit.mem["bldskNoSp"] = true;
                        unit.mem["bldskTarget"] = null;
                    }, 0, unit);
                    battle.On("spGain", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G5(c, "unit"), unit) || (G5(c, "reason") as string) != "attack") return;
                        if (!(unit.mem.TryGetValue("bldskNoSp", out var ns) && Json.Truthy(ns))) return;
                        unit.mem["bldskNoSp"] = false;
                        c["amount"] = 0.0;
                    }, 100, unit);
                    battle.On("heal", (ctx, _) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || (c.opts != null && c.opts.regen)) return;
                        if (!(unit.mem.TryGetValue("bldskBonus", out var bonus) && bonus != null)) return;
                        if (!ReferenceEquals(c.target, bonus)) return;
                        unit.mem["bldskBonus"] = null;
                        c.amount += c.target.s.maxHp * ratio
                            * KitShared5.Num(unit.s.healingDealtMul, 1)
                            * KitShared5.Num(c.target.s.healingTakenMul, 1);
                        battle.Fx("healAoe", M("x", c.target.x, "y", c.target.y, "id", (double)c.target.id, "r", 0.5));
                    }, 10, unit);
                    KitShared5.LowHpHealUp(battle, unit, tb, true);
                }));
        }
    }
}
