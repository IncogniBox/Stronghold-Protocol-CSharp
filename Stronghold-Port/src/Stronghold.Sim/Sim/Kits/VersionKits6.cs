// Stronghold.Sim / Kits/VersionKits6.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 6 批：
// ver-alga（奥尔佳）、ver-varkis（摆渡人）、ver-amiya3（阿米娅（医疗））、ver-taraxa（风絮）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static readonly Regex RX_AMIYA3_S2 = new Regex("同时攻击(\\d+)名", RegexOptions.Compiled);

        // =============================================================================================================
        // ver-alga.js — 奥尔佳 (char_4245_alga)
        static bool AlgaCovers(Unit unit, object grid, Unit ally)
        {
            if (grid == null) return false;
            var keys = Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0);
            return keys.Contains(ally.tileR * Constants.COLS + ally.tileC);
        }

        static bool AlgaIsElite(Unit e)
        {
            if (e == null || !e.alive) return false;
            string rank = e.def != null && e.def.TryGetValue("rank", out var rv) ? rv as string : null;
            return e.isBoss || rank == "ELITE" || rank == "BOSS" || e.tags.Contains("boss");
        }

        static bool AlgaEliteInRange(Battle battle, Unit unit)
        {
            var keys = unit.rangeKeys;
            if (keys == null || keys.Count == 0) return false;
            foreach (var e in battle.EnemiesInKeys(keys, unit, new UnitProfile { canHitFly = true }))
                if (AlgaIsElite(e)) return true;
            return false;
        }

        static Dictionary<string, object> VAlga(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_alga_1", S2 = "skchr_alga_2";
            var t0 = KitShared.TalentBb(chess, 0);
            object grid = KitShared.TalentGrid(chess, 0);
            object auraGrid = grid is List<object> gl && gl.Count > 0 ? gl : null;
            double baseUp = N(G(t0, "alga[atk_up].atk"));
            double check = N(G(t0, "alga[check_enemy].atk"));
            var ks = VersionKitShared.KitSkills(chess, null, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M("atkScale", N(G(sbb, "atk_scale"), 1), "hits", 2.0),
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    double dur = N(G(sbb, "attack@debuff_duration"));
                    double taunt = N(G(sbb, "attack@taunt_level"));
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        targeting = g != null ? new TargetingSpec { rangeGrid = g } : null,
                        attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            var battle = (Battle)ch.battle;
                            if (ch.target == null || !ch.target.alive) return null;
                            if (dur > 0)
                                battle.ApplyStatus(ch.target, "sluggish", new StatusOpts { duration = dur, source = ch.unit });
                            if (taunt != 0)
                                battle.ApplyStatus(ch.target, "taunt", new StatusOpts
                                {
                                    value = taunt, duration = dur > 0 ? dur : double.PositiveInfinity, source = ch.unit,
                                });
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
                    if (auraGrid != null && (baseUp != 0 || check != 0))
                        KitShared.InstallAura(battle, unit, "alga:aura",
                            a => a.kind == "op" && AlgaCovers(unit, auraGrid, a),
                            a =>
                            {
                                double pct = baseUp;
                                if (check != 0 && AlgaEliteInRange(battle, unit)) pct += check;
                                if (unit.skill != null && unit.skill.active && unit.skill.id == S2)
                                    pct *= N(G(unit.skill.bb, "talent_scale"), 1);
                                return Mods("atkPct", pct);
                            },
                            Math.Abs(baseUp) + Math.Abs(check) + 1);
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        var prof = c.profile ?? unit.profile ?? new UnitProfile();
                        var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, prof);
                        foreach (var e in battle.BlockedTargets(unit, prof)) if (!cands.Contains(e)) cands.Add(e);
                        Unit best = null;
                        foreach (var e in cands)
                        {
                            if (!AlgaIsElite(e)) continue;
                            if (best == null || e.s.atk > best.s.atk + 1e-9
                                || (Math.Abs(e.s.atk - best.s.atk) <= 1e-9 && e.id < best.id)) best = e;
                        }
                        if (best != null) c.targets = new List<Unit> { best };
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-varkis.js — 摆渡人 (char_4166_varkis)
        sealed class MinosEntry { public Unit unit; public double scale; }

        static readonly ConditionalWeakTable<Battle, List<MinosEntry>> VARKS_MINOS
            = new ConditionalWeakTable<Battle, List<MinosEntry>>();

        static bool VarkisIsMinos(Unit a)
        {
            if (a == null || a.kind != "op" || a.def == null) return false;
            var raw = KitShared.Get(a.def, "raw") as Dictionary<string, object>;
            string nation = (KitShared.Get(raw, "nationId") ?? KitShared.Get(a.def, "nationId")) as string;
            return nation == "minos";
        }

        const string VARKIS_BARRIER = "varkis:barrier";
        const string VARKIS_GUARD = "varkis:guard";

        static void VarkisDecayBarrier(Buff buff, Battle battle, Unit unit, double rate)
        {
            if (!Json.Truthy(unit.mem.TryGetValue("varkisDecay", out var dv) ? dv : null) || !(rate > 0)) return;
            buff.shield -= rate * buff.tickDt;
            if (!(buff.shield > 1e-6)) battle.RemoveBuff(unit, buff);
        }

        static void VarkisPourBarrier(Battle battle, Unit unit, double add, double capRatio)
        {
            if (!(add > 0)) return;
            double cap = unit.s.maxHp * (capRatio > 0 ? capRatio : 1);
            var cur = unit.FindBuff(VARKIS_BARRIER);
            double next = Math.Min(cap, (cur != null ? cur.shield : 0) + add);
            if (cur != null) { cur.shield = next; return; }
            var buff = battle.AddBuff(unit, M("key", VARKIS_BARRIER, "shield", next));
            if (buff != null && Json.Truthy(unit.mem.TryGetValue("varkisDecay", out var dv) ? dv : null))
                buff.onTick = (bf, bo, u) => VarkisDecayBarrier(bf, (Battle)bo, u, MemN(unit, "varkisRate"));
        }

        static void VarkisInstallMinos(Battle battle, Unit unit, double scale)
        {
            if (!(scale > 0)) return;
            bool fresh = false;
            var list = VARKS_MINOS.GetValue(battle, _ => { fresh = true; return new List<MinosEntry>(); });
            if (fresh)
                battle.On("hit", (ctx, _) =>
                {
                    var c = (HitCtx)ctx;
                    var atk = c.source;
                    var dmg = c.dmg;
                    if (!VarkisIsMinos(atk) || dmg == null || !dmg.isAttack || c.target == null || c.target.side != "enemy") return;
                    double best = 0;
                    foreach (var s in list) if (s.scale > best && KitShared.Up(s.unit)) best = s.scale;
                    if (!(best > 1) && best != 0) return;
                    if (!(best > 0) || c.target.hpRatio > atk.hpRatio) return;
                    dmg.mul *= best;
                });
            list.Add(new MinosEntry { unit = unit, scale = scale });
        }

        static Dictionary<string, object> VVarkis(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_varkis_1", S2 = "skchr_varkis_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            double scale = N(G(t0, "talent_atk_scale"), 1);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    id = id, kind = VersionKitShared.ChargeKind(rec),
                    attack = M("atkScale", N(G(sbb, "atk_scale"), 1), "hits", 3.0),
                };
                if (id == S2) return new SkillSpec
                {
                    id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                    attack = M(
                        "atkScale", N(G(sbb, "attack@s2_atk_scale"), 1),
                        "onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            var battle = (Battle)ch.battle;
                            var unit = ch.unit;
                            if (MemN(unit, "varkisHealT", double.NegativeInfinity) == battle.time) return null;
                            unit.mem["varkisHealT"] = battle.time;
                            double amt = unit.s.maxHp * N(G(sbb, "attack@hp_ratio"));
                            double room = Math.Max(0, unit.s.maxHp - unit.hp);
                            battle.Heal(unit, unit, amt, new HealOpts { self = true });
                            VarkisPourBarrier(battle, unit, amt - room, N(G(sbb, "max_hp_ratio"), 1));
                            return null;
                        })),
                    onStart = ctx =>
                    {
                        var unit = ctx.unit;
                        unit.mem["varkisDecay"] = false;
                        var b = unit.FindBuff(VARKIS_BARRIER);
                        if (b != null) b.onTick = null;
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var unit = ctx.unit;
                        unit.mem["varkisDecay"] = true;
                        double rate = N(G(sbb, "dynamic_dec_per_sec"));
                        unit.mem["varkisRate"] = rate;
                        var b = unit.FindBuff(VARKIS_BARRIER);
                        if (b != null) b.onTick = (bf, bo, u) => VarkisDecayBarrier(bf, (Battle)bo, u, rate);
                        return null;
                    },
                };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    VarkisInstallMinos(battle, unit, scale);
                    double gate = N(G(tb, "hp_ratio")), cut = N(G(tb, "damage_resistance"));
                    if (G(tb, "hp_ratio") != null && G(tb, "damage_resistance") != null && cut > 0)
                        KitShared.ToggleBuff(battle, unit, VARKIS_GUARD,
                            () => unit.hpRatio > gate, Mods("physTakenMul", 1 - cut));
                })));
        }

        // =============================================================================================================
        // ver-amiya3.js — 阿米娅（医疗） (char_1037_amiya3)
        static Dictionary<string, object> VAmiya3(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_amiya3_1", S2 = "skchr_amiya3_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        var battle = (Battle)ch.battle;
                        double scale = N(G(sbb, "heal_scale"));
                        if (!(scale > 0)) return null;
                        double amount = ch.unit.s.atk * scale;
                        foreach (var a in KitShared.AlliesInGridOf(battle, ch.unit, KitShared.Get(rec, "rangeGrid")))
                            battle.Heal(ch.unit, a, amount, new HealOpts { self = ReferenceEquals(a, ch.unit) });
                        return null;
                    })),
                };
                if (id == S2)
                {
                    double n = VersionKitShared.TextCount(VersionKitShared.DescOf(rec), RX_AMIYA3_S2, 2);
                    var attack = M("noAttack", true, "dmgType", "true", "maxTargets", n);
                    return new SkillSpec
                    {
                        kind = "duration", duration = VersionKitShared.PosDur(rec),
                        attack = attack,
                        targeting = new TargetingSpec { maxTargets = n },
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            double sc = N(G(sbb, "atk_scale"), 1);
                            int hit = 0;
                            foreach (var e in battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }))
                            {
                                if (!e.alive) continue;
                                double dealt = battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * sc, "type", "arts", "isAttack", true,
                                    "isSkill", true, "tags", KitShared.Tags("amiya3:open"))));
                                double deb = N(G(sbb, "amiya3_s_2[debuff].duration"));
                                if (e.alive && deb > 0)
                                {
                                    battle.AddBuff(e, M("key", "amiya3:s2", "duration", deb, "refresh", "replace",
                                        "source", unit, "tags", KitShared.Tags("skill"),
                                        "mods", Mods("aspd", N(G(sbb, "amiya3_s_2[debuff].attack_speed")))));
                                    double slow = Math.Abs(N(G(sbb, "amiya3_s_2[debuff].move_speed")));
                                    if (slow > 0)
                                        battle.ApplyStatus(e, "slow", new StatusOpts { duration = deb, value = slow, source = unit });
                                }
                                if (dealt > 0) hit++;
                            }
                            double stacks = Math.Min(Math.Max(0, Math.Floor(N(G(sbb, "max_stack_cnt")))), hit);
                            if (stacks > 0 && N(G(sbb, "atk")) != 0)
                                battle.AddBuff(unit, M("key", "amiya3:s2atk",
                                    "mods", Mods("atkPct", N(G(sbb, "atk")) * stacks),
                                    "refresh", "replace", "tags", KitShared.Tags("skill")));
                            battle.After(0, (b, __) =>
                            {
                                if (unit.skill != null && unit.skill.active && unit.skill.id == S2)
                                    attack["noAttack"] = false;
                            }, unit);
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            attack["noAttack"] = true;
                            ((Battle)ctx.battle).RemoveBuff(ctx.unit, "amiya3:s2atk");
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
                    double hp = N(G(t0, "max_hp"));
                    double regen = N(G(t0, "hp_recovery_per_sec_by_max_hp_ratio"));
                    if (hp != 0 || regen != 0)
                        KitShared.InstallAura(battle, unit, "amiya3:hope", a => true,
                            a =>
                            {
                                var m = new Dictionary<string, object>(StringComparer.Ordinal);
                                if (hp != 0) m["hpPct"] = hp;
                                if (regen != 0 && unit.skill != null && unit.skill.active) m["hpRegenRatio"] = regen;
                                return m;
                            }, hp, 0.25);
                    if (ks.sid != S2) return;
                    double uses = Math.Max(1, Math.Floor(N(G(KitShared.SkillBbOf(chess, S2), "skill_max_trigger_time"), 1)));
                    battle.On("spGain", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        if (unit.skill != null && !unit.skill.active && unit.skill.activations >= uses) c["amount"] = 0.0;
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-taraxa.js — 风絮 (char_4222_taraxa)
        static bool TaraxaAirborne(Unit a) => a != null && (a.hasFlag("liftoff") || a.isFlying);

        static void TaraxaLift(Battle battle, Unit unit)
        {
            battle.ReleaseBlocked(unit);
            battle.Fx("takeoff", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
        }

        static void TaraxaSplashHeal(Battle battle, Unit unit, Unit target, double scale, double n)
        {
            const double SPLASH_R = 1;
            if (!(n > 0) || !(scale > 0) || target == null) return;
            var near = new List<Unit>();
            foreach (var a in battle.allyUnits)
            {
                if (!KitShared.Up(a) || a.kind == "device" || ReferenceEquals(a, target) || KitShared.Cheb(target, a) > SPLASH_R) continue;
                if (!battle.AllySelectable(a, unit)) continue;
                near.Add(a);
            }
            near.Sort((a, b) => a.hpRatio != b.hpRatio ? a.hpRatio.CompareTo(b.hpRatio) : a.deploySeq.CompareTo(b.deploySeq));
            double amount = unit.s.atk * scale;
            foreach (var a in near.Take((int)n)) battle.Heal(unit, a, amount);
        }

        static Dictionary<string, object> VTaraxa(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_taraxa_1", S2 = "skchr_taraxa_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double resist = N(G(t0, "damage_resistance"));
            double block = N(G(t0, "block_cnt"));
            var LIFTOFF = M("liftoff", true, "blockFly", true);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    flags = new Dictionary<string, object>(LIFTOFF, StringComparer.Ordinal),
                    attack = M("healScale", N(G(sbb, "attack@heal_scale"), 1)),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double next = N(G(sbb, "attack@base_attack_time"));
                        unit.mem["taraxaBat"] = unit.@base["bat"];
                        if (next > 0) { unit.@base["bat"] = next; unit.MarkDirty(); }
                        TaraxaLift(battle, unit);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (unit.mem.TryGetValue("taraxaBat", out var bv) && bv != null)
                        {
                            unit.@base["bat"] = KitShared.Num(bv);
                            unit.MarkDirty();
                        }
                        unit.mem["taraxaBat"] = null;
                        battle.ReleaseBlocked(unit);
                        return null;
                    },
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = VersionKitShared.PosDur(rec),
                    flags = new Dictionary<string, object>(LIFTOFF, StringComparer.Ordinal),
                    mods = Mods("atkPct", N(G(sbb, "attack@atk"))),
                    attack = M("healScale", N(G(sbb, "attack@heal_scale"), 1)),
                    onStart = ctx => { TaraxaLift((Battle)ctx.battle, ctx.unit); return null; },
                    onEnd = ctx => { ((Battle)ctx.battle).ReleaseBlocked(ctx.unit); return null; },
                    onHit = ctx =>
                    {
                        TaraxaSplashHeal((Battle)ctx.battle, ctx.unit, ctx.target,
                            N(G(sbb, "attack@heal_scale_2")), Math.Floor(N(G(sbb, "attack@splash_num"))));
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                        if (unit.skill.id == S1)
                        {
                            var all = battle.InjuredAlliesInKeys(unit.rangeKeys, unit);
                            var pick = all.Count > 0 ? battle.rng.Pick(all) : null;
                            c.targets = pick != null ? new List<Unit> { pick } : new List<Unit>();
                            return;
                        }
                        if (unit.skill.id != S2) return;
                        var injured = battle.InjuredAlliesInKeys(unit.rangeKeys, unit);
                        var targets = new List<Unit>();
                        if (injured.Count > 0) targets.Add(injured[0]);
                        var first = injured.Count > 0 ? injured[0] : null;
                        var extra = KitShared.AlliesInGridOf(battle, unit)
                            .FirstOrDefault(a => !ReferenceEquals(a, first) && TaraxaAirborne(a));
                        if (extra != null) targets.Add(extra);
                        if (targets.Count > 0) c.targets = targets;
                    }, 0, unit);
                    if (!(resist > 0) && !(block > 0)) return;
                    string key = "taraxa:block:" + unit.id;
                    battle.Every(0.25, (b, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        foreach (var a in KitShared.AlliesInGridOf(b, unit))
                        {
                            if (!TaraxaAirborne(a)) continue;
                            if (resist > 0) KitShared.HoldProtect(b, a, resist, 0.5, unit);
                            if (block > 0)
                                b.AddBuff(a, M("key", key, "mods", Mods("blockCnt", block), "duration", 0.5,
                                    "refresh", "replace", "source", unit, "tags", KitShared.Tags("talent")));
                        }
                    }, unit);
                })));
        }
    }
}
