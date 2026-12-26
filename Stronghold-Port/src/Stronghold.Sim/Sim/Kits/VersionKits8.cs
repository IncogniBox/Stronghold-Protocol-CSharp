// Stronghold.Sim / Kits/VersionKits8.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-*.js —— 第 8 批（第一期其余版本 kit）：
// ver-blackd（讯使）、ver-mm（梅）、ver-fmout（远山）、ver-mantic（狮蝎）、ver-folnic（亚叶）、ver-glider（蜜莓）、
// ver-heidi（海蒂）、ver-mberry（桑葚）、ver-pudd（布丁）、ver-savage（暴行）、ver-spikes（芳汀）、ver-waaifu（槐琥）、
// ver-wanqin（万顷）、ver-zebra（暴雨）、ver-ceylon（锡兰）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // ver-blackd.js — 讯使 (char_198_blackd)
        static Dictionary<string, object> VBlackd(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_charge_cost[2]", S2 = "skchr_blackd_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant", trigger = "SP_FULL",
                    onStart = ctx => { ((Battle)ctx.battle).AddDp(ctx.unit.ownerId, N(G(sbb, "cost"))); return null; },
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("defPct", N(G(sbb, "blackd_s_2[period].def"))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        battle.AddDp(unit.ownerId, N(G(sbb, "blackd_s_2[once].cost")));
                        VersionKitShared.BeginDp(unit, "blackdDp",
                            G(sbb, "blackd_s_2[period].interval"),
                            G(sbb, "blackd_s_2[period].trig_cnt"),
                            G(sbb, "blackd_s_2[period].cost"));
                        return null;
                    },
                    onTick = ctx => { VersionKitShared.TickDp((Battle)ctx.battle, ctx.unit, "blackdDp", ctx.dt); return null; },
                    onEnd = ctx => { VersionKitShared.EndDp((Battle)ctx.battle, ctx.unit, "blackdDp", ctx.reason); return null; },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double atk = N(G(tb, "atk")), defv = N(G(tb, "def"));
                    if (atk != 0 || defv != 0)
                        KitShared.ToggleBuff(battle, unit, "blackd:block",
                            () => unit.blocking.Count > 0, Mods("atkPct", atk, "defPct", defv));
                    double defPct = N(G(t0, "def"));
                    if (defPct != 0)
                        KitShared.ToggleBuff(battle, unit, "blackd:patrol",
                            () => unit.blocking.Count >= N(G(t0, "cnt"), 2), ("defPct", defPct));
                })));
        }

        // =============================================================================================================
        // ver-mm.js — 梅 (char_133_mm)
        static Dictionary<string, object> VMm(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_mm_1", S2 = "skchr_mm_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    attack = M(
                        "atkScale", N(G(sbb, "atk_scale"), 1),
                        "onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            double d = N(G(sbb, "sluggish"));
                            if (ch.target != null && ch.target.alive && d > 0)
                                ((Battle)ch.battle).ApplyStatus(ch.target, "sluggish",
                                    new StatusOpts { duration = d, source = ch.unit });
                            return null;
                        })),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk")),
                        "batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        var battle = (Battle)ch.battle;
                        if (ch.target == null || !ch.target.alive) return null;
                        if (battle.rng.Chance(N(G(sbb, "attack@prob"))))
                            battle.ApplyStatus(ch.target, "stun",
                                new StatusOpts { duration = N(G(sbb, "attack@stun")), source = ch.unit });
                        else
                        {
                            double d = N(G(sbb, "attack@sluggish"));
                            if (d > 0)
                                battle.ApplyStatus(ch.target, "sluggish", new StatusOpts { duration = d, source = ch.unit });
                        }
                        return null;
                    })),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.StatBuff(battle, unit, "mm:agent", new Dictionary<string, double>
                    {
                        ["atkPct"] = N(G(t0, "atk")), ["aspd"] = N(G(t0, "attack_speed")),
                    });
                })));
        }

        // =============================================================================================================
        // ver-fmout.js — 远山 (char_109_fmout)
        static Dictionary<string, object> VFmout(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_magic_rage[2]", S2 = "skchr_fmout_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = KitShared.Get(rec, "duration"),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        targeting = g != null
                            ? new TargetingSpec { rangeGrid = g, allInRange = true }
                            : new TargetingSpec { allInRange = true },
                        onEnd = ctx =>
                        {
                            if (ctx.reason != "duration") return null;
                            double t = N(G(sbb, "time"));
                            if (t > 0)
                                ((Battle)ctx.battle).AddBuff(ctx.unit, M("key", "fmout:stop",
                                    "duration", t, "flags", M("disarm", true)));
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
                    KitShared4.ApplyModuleRange(battle, unit, def);
                    var choices = new List<Dictionary<string, object>>();
                    if (N(G(t0, "attack_speed")) != 0) choices.Add(Mods("aspd", N(G(t0, "attack_speed"))));
                    if (N(G(t0, "atk")) != 0) choices.Add(Mods("atkPct", N(G(t0, "atk"))));
                    if (N(G(t0, "max_hp")) != 0) choices.Add(Mods("hpPct", N(G(t0, "max_hp"))));
                    if (choices.Count == 0) return;
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        battle.RemoveBuff(unit, "fmout:omen");
                        battle.AddBuff(unit, M("key", "fmout:omen", "mods", battle.rng.Pick(choices),
                            "persist", true, "tags", KitShared.Tags("talent")));
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-mantic.js — 狮蝎 (char_215_mantic)
        static Dictionary<string, object> VMantic(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_mantic_1", S2 = "skchr_mantic_2", HIDE = "mantic:hide";
            var t0 = KitShared.TalentBb(chess, 0);
            string sid = (KitShared.Get(KitShared.Obj(chess, "skill"), "skillId") as string)
                         ?? (KitShared.Get(KitShared.Obj(def, "skill"), "id") as string);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec { kind = "passive" };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk")),
                        "batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        double d = N(G(sbb, "attack@stun"));
                        if (ch.target != null && ch.target.alive && d > 0)
                            ((Battle)ch.battle).ApplyStatus(ch.target, "stun", new StatusOpts { duration = d, source = ch.unit });
                        return null;
                    })),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    VersionKitShared.InstallRangeSlow(battle, unit, KitShared.Get(KitShared.ModuleBb(chess), "move_speed"));
                    if (sid == S1)
                    {
                        var s1 = KitShared.SkillBbOf(chess, S1);
                        double slow = Math.Abs(N(G(s1, "move_speed")));
                        double dur = N(G(s1, "duration"));
                        if (slow > 0 && dur > 0)
                            KitShared.OnHitBy(battle, unit, c =>
                            {
                                if (c.dmg.isAttack && KitShared.IsMainHit(c.dmg) && c.target != null && c.target.alive)
                                    battle.ApplyStatus(c.target, "slow", new StatusOpts
                                    {
                                        value = slow, duration = dur, source = unit,
                                    });
                            });
                    }
                    double bonus = N(G(t0, "atk"));
                    double delay = N(G(t0, "delay"), 5);
                    void Hide()
                    {
                        if (unit.FindBuff(HIDE) == null)
                            battle.AddBuff(unit, M("key", HIDE, "flags", M("stealth", true),
                                "tags", KitShared.Tags("talent")));
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        unit.mem["manticSeen"] = null;
                        unit.mem["manticReveal"] = false;
                        Hide();
                    }, 0, unit);
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        if (unit.FindBuff(HIDE) != null) { battle.RemoveBuff(unit, HIDE); unit.mem["manticReveal"] = true; }
                        unit.mem["manticSeen"] = battle.time;
                    }, 0, unit);
                    if (bonus != 0)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (!Json.Truthy(unit.mem.TryGetValue("manticReveal", out var rv) ? rv : null)
                                || !c.dmg.isAttack || !KitShared.IsMainHit(c.dmg)) return;
                            unit.mem["manticReveal"] = false;
                            c.dmg.mul *= 1 + bonus;
                        });
                    battle.On("tick", (_, __) =>
                    {
                        if (!KitShared.Up(unit) || unit.FindBuff(HIDE) != null
                            || !unit.mem.TryGetValue("manticSeen", out var sv) || sv == null) return;
                        if (battle.time - KitShared.Num(sv) + 1e-9 >= delay) Hide();
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-folnic.js — 亚叶 (char_345_folnic)
        static Dictionary<string, object> VFolnic(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_folnic_1", S2 = "skchr_folnic_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = KitShared.Get(rec, "duration"),
                        mods = Mods("atkPct", N(G(sbb, "atk"))),
                        targeting = g != null ? new TargetingSpec { rangeGrid = g } : null,
                    };
                }
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    attack = M(
                        "dmgType", "arts", "atkScale", N(G(sbb, "attack@atk_scale"), 1),
                        "onHit", (Func<SkillHitCtx, object>)(ch =>
                        {
                            if (ch.target == null) return null;
                            var battle = (Battle)ch.battle;
                            double scale = N(G(sbb, "attack@heal_scale"));
                            foreach (var a in battle.AlliesInRadius(ch.target.x, ch.target.y, KitShared.RING1))
                                battle.Heal(ch.unit, a, ch.unit.s.atk * scale);
                            return null;
                        })),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double rv = VersionKitShared.ResistValue(G(t0, "one_minus_status_resistance"));
                    if (rv > 0)
                    {
                        void Apply()
                        {
                            if (KitShared.Up(unit))
                                battle.ApplyStatus(unit, "resist", new StatusOpts { value = rv, source = unit });
                        }
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Apply();
                        }, 0, unit);
                        Apply();
                    }
                    if (G(t0, "damage_scale") != null)
                    {
                        double ds = N(G(t0, "damage_scale"), 1);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (!ReferenceEquals(c.target, unit) || c.dmg == null) return;
                            if (c.dmg.tags != null && c.dmg.tags.Contains("terrain")) c.dmg.mul *= ds;
                        }, 0, unit);
                    }
                    if (G(tb, "heal_scale") != null)
                    {
                        double hs = N(G(tb, "heal_scale"), 1);
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.target == null || hs == 1) return;
                            var tile = battle.grid.Tile(c.target.tileR, c.target.tileC);
                            if (tile != null && tile.height != "HIGH") c.amount *= hs;
                        }, 0, unit);
                    }
                })));
        }

        // =============================================================================================================
        // ver-glider.js — 蜜莓 (char_449_glider)
        static Dictionary<string, object> VGlider(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_glider_1", S2 = "skchr_glider_2";
            double hp = N(G(KitShared.TalentBb(chess, 0), "max_hp"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    attack = M(),
                    onHit = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var targets = unit.mem.TryGetValue("gliderTg", out var tv) && tv is List<Unit> tl
                            ? new List<Unit>(tl) : new List<Unit>();
                        unit.mem["gliderTg"] = null;
                        double dur = N(G(sbb, "glider_s_1.duration"));
                        double iv = Math.Max(0.05, N(G(sbb, "glider_s_1.interval"), 1));
                        double ratio = N(G(sbb, "glider_s_1.ep_heal_ratio"));
                        double n = Math.Max(1, Math.Round(dur / iv));
                        void Once()
                        {
                            double amount = unit.s.atk * ratio;
                            foreach (var t in targets)
                                if (t != null && t.alive) VersionKitShared.HealElement(t, amount);
                        }
                        Once();
                        if (n <= 1) return null;
                        double k = 1;
                        battle.Every(iv, (b, sc) =>
                        {
                            if (++k > n) { sc.Cancel(); return; }
                            Once();
                        }, unit);
                        return null;
                    },
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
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
                        if (!ReferenceEquals(c.attacker, unit) || unit.skill == null) return;
                        var sk = unit.skill;
                        bool s1 = sk.id == S1 && sk.pending;
                        bool s2 = sk.id == S2 && sk.active;
                        if (!s1 && !s2) return;
                        var cands = battle.InjuredAlliesInKeys(unit.rangeKeys, unit, true);
                        cands.Sort((a, b) =>
                        {
                            int c1 = VersionKitShared.ElemLoad(b).CompareTo(VersionKitShared.ElemLoad(a));
                            if (c1 != 0) return c1;
                            int c2 = a.hpRatio.CompareTo(b.hpRatio);
                            return c2 != 0 ? c2 : a.deploySeq.CompareTo(b.deploySeq);
                        });
                        double n = s1
                            ? VersionKitShared.NamedCount(VersionKitShared.DescOf(KitShared.SkillRec(chess, S1)), 2)
                            : N(G(KitShared.SkillBbOf(chess, S2), "attack@max_target"), 1);
                        if (cands.Count > 0) c.targets = cands.Take((int)Math.Max(1, n)).ToList();
                        if (s1) unit.mem["gliderTg"] = new List<Unit>(c.targets ?? new List<Unit>());
                    }, 0, unit);
                    if (hp > 0)
                        battle.Every(0.5, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            foreach (var a in KitShared.AlliesInGridOf(b, unit))
                            {
                                if (ReferenceEquals(a, unit)) continue;
                                string pos = a.def != null ? KitShared.Get(a.def, "position") as string : null;
                                bool ranged = pos == "RANGED" || (a.profile != null && a.profile.attack == "ranged");
                                if (!ranged) continue;
                                b.AddBuff(a, M("key", "glider:hp:" + unit.id, "mods", Mods("hpPct", hp),
                                    "duration", 0.7, "refresh", "replace", "source", unit));
                            }
                        }, unit, null, true);
                })));
        }

        // =============================================================================================================
        // ver-heidi.js — 海蒂 (char_4045_heidi)
        static Dictionary<string, object> VHeidi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_heidi_1", S2 = "skchr_heidi_2";
            var t0 = KitShared.TalentBb(chess, 0);
            string sid = (KitShared.Get(KitShared.Obj(chess, "skill"), "skillId") as string)
                         ?? (KitShared.Get(KitShared.Obj(def, "skill"), "id") as string);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double block = N(G(sbb, "block_cnt"));
                        double val = unit.s.atk * N(G(sbb, "atk"));
                        foreach (var a in KitShared.AlliesInGridOf(battle, unit))
                        {
                            VersionKitShared.InspireStat(battle, a, val, unit, "atk");
                            if (block != 0)
                                battle.AddBuff(a, M("key", "heidi:block:" + unit.id,
                                    "mods", Mods("blockCnt", block), "duration", 0.6, "refresh", "replace", "source", unit));
                        }
                        return null;
                    },
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("blockCnt", N(G(sbb, "block_cnt"))),
                    onStart = ctx =>
                    {
                        var unit = ctx.unit;
                        unit.mem["heidiProf"] = unit.profile;
                        if (unit.profile != null)
                        {
                            unit.mem["heidiAura"] = unit.profile.auraRatio;
                            unit.profile.auraRatio = N(G(sbb, "attack@atk_to_hp_recovery_ratio"));
                        }
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        foreach (var a in KitShared.AlliesInGridOf(battle, unit))
                        {
                            VersionKitShared.InspireStat(battle, a, unit.s.def * N(G(sbb, "def")), unit, "def");
                            VersionKitShared.InspireStat(battle, a, unit.s.maxHp * N(G(sbb, "max_hp")), unit, "hp");
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var unit = ctx.unit;
                        if (unit.mem.TryGetValue("heidiProf", out var pv) && pv is UnitProfile prof) unit.profile = prof;
                        else if (unit.profile != null && unit.mem.TryGetValue("heidiAura", out var av))
                            unit.profile.auraRatio = KitShared.NumOrNull(av);
                        unit.mem["heidiProf"] = null;
                        unit.mem["heidiAura"] = null;
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    unit.mem["noInspire"] = true;
                    var mods = sid == S1 ? Mods("atkPct", N(G(t0, "atk")))
                        : sid == S2 ? Mods("defPct", N(G(t0, "def"))) : null;
                    if (mods != null && mods.Count > 0 && N(mods.Values.First()) != 0)
                        battle.Every(0.5, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            foreach (var a in KitShared.AlliesInGridOf(b, unit))
                            {
                                if (ReferenceEquals(a, unit)) continue;
                                b.AddBuff(a, M("key", "heidi:keen:" + unit.id, "mods", mods,
                                    "duration", 0.7, "refresh", "replace", "source", unit));
                            }
                        }, unit, null, true);
                    var hidden = KitShared.ModuleBb(chess);
                    double bonus = N(G(hidden, "atk")), cnt = N(G(hidden, "cnt"), 2);
                    if (bonus > 0)
                        KitShared.ToggleBuff(battle, unit, "heidi:mod", () =>
                        {
                            int n = 0;
                            foreach (var a in KitShared.AlliesInGridOf(battle, unit))
                                if (!ReferenceEquals(a, unit) && a.kind == "op") n++;
                            return n >= cnt;
                        }, () => Mods("atkFinal", unit.@base["atk"] * bonus));
                })));
        }

        // =============================================================================================================
        // ver-mberry.js — 桑葚 (char_473_mberry)
        static Dictionary<string, object> VMberry(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_mberry_1", S2 = "skchr_mberry_2";
            double atk = N(G(KitShared.TalentBb(chess, 0), "atk"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M(
                        "healScale", N(G(sbb, "heal_scale"), 1),
                        "heal", M("mode", "single", "elementHealRatio", N(G(sbb, "ep_heal_ratio")))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("batPct", KitShared.BatMod(G(sbb, "base_attack_time"), chess, VersionKitShared.DescOf(rec))),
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
                        if (!ReferenceEquals(c.attacker, unit) || unit.skill == null) return;
                        var sk = unit.skill;
                        bool on = (sk.id == S1 && sk.pending) || (sk.id == S2 && sk.active);
                        if (!on) return;
                        var cands = battle.InjuredAlliesInKeys(unit.rangeKeys, unit, true);
                        cands.Sort((a, b) =>
                        {
                            int c1 = VersionKitShared.ElemLoad(b).CompareTo(VersionKitShared.ElemLoad(a));
                            if (c1 != 0) return c1;
                            int c2 = a.hpRatio.CompareTo(b.hpRatio);
                            return c2 != 0 ? c2 : a.deploySeq.CompareTo(b.deploySeq);
                        });
                        if (cands.Count > 0) c.targets = new List<Unit> { cands[0] };
                    }, 0, unit);
                    battle.On("elementHit", (ctx, _) =>
                    {
                        var c = (ElementHitCtx)ctx;
                        var sk = unit.skill;
                        if (!KitShared.Up(unit) || sk == null || !sk.active || sk.id != S2) return;
                        var a = c.target;
                        var d = c.dmg;
                        if (a == null || a.side != "ally" || d == null || d.type != "element") return;
                        var keys = unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>());
                        if (!keys.Contains(a.tileR * Constants.COLS + a.tileC)) return;
                        double r = Math.Max(0, Math.Min(1, N(G(KitShared.SkillBbOf(chess, S2), "ep_damage_resistance"))));
                        if (!(r > 0)) return;
                        double prev = KitShared.ExtraNum(d, "haroldCut", 0);
                        if (r <= prev) return;
                        d.mul *= (1 - r) / (1 - prev);
                        KitShared.SetExtra(d, "haroldCut", r);
                    }, 20, unit);
                    if (atk > 0)
                        battle.Every(0.5, (b, __) =>
                        {
                            var medics = new List<Unit>();
                            foreach (var a in b.allyUnits)
                                if (KitShared.Up(a) && a.kind == "op"
                                    && (a.def != null && (KitShared.Get(a.def, "profession") as string) == "MEDIC"))
                                    medics.Add(a);
                            if (!KitShared.Up(unit) || !medics.Any(a => !ReferenceEquals(a, unit))) return;
                            foreach (var a in medics)
                                b.AddBuff(a, M("key", "mberry:aide", "mods", Mods("atkPct", atk),
                                    "duration", 0.7, "refresh", "replace", "source", unit));
                        }, unit);
                })));
        }

        // =============================================================================================================
        // ver-pudd.js — 布丁 (char_4004_pudd)
        static Dictionary<string, object> VPudd(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_magic_rage[2]", S2 = "skchr_pudd_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("aspd", N(G(sbb, "attack_speed"))),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    attack = M("chain", VersionKitShared.ChainShape(chess, G(sbb, "attack@max_target"))),
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                    KitShared.StatBuff(battle, unit, "pudd:wave", ("atkPct", N(G(t0, "atk")))))));
        }

        // =============================================================================================================
        // ver-savage.js — 暴行 (char_230_savage)
        static Dictionary<string, object> VSavage(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_savage_1", S2 = "skchr_savage_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant", attack = M("atkScale", N(G(sbb, "atk_scale"), 1)),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "instant",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var g = VersionKitShared.GridOf(rec);
                        int n = (int)N(G(sbb, "max_target"), 4);
                        double scale = N(G(sbb, "atk_scale"), 1);
                        foreach (var e in KitShared.EnemiesInGrid(battle, unit, g, n))
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", unit.s.atk * scale, "type", "phys", "isSkill", true,
                                "tags", KitShared.Tags("skill"))));
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double scale = N(G(tb, "atk_scale"));
                    if (G(tb, "atk_scale") != null && scale != 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.dmg.isAttack && c.target != null && ReferenceEquals(c.target.blockedBy, unit))
                                c.dmg.mul *= scale;
                        });
                    double atk = N(G(t0, "atk")), defv = N(G(t0, "def")), cnt = N(G(t0, "cnt"), 2);
                    if (atk != 0 || defv != 0)
                        KitShared.ToggleBuff(battle, unit, "savage:valley",
                            () => VersionKitShared.HighlandNear(battle, unit) >= cnt, Mods("atkPct", atk, "defPct", defv));
                })));
        }

        // =============================================================================================================
        // ver-spikes.js — 芳汀 (char_271_spikes)
        static bool SpikesDrone(Unit t)
        {
            if (t == null || t.def == null) return false;
            var tags = KitShared.ListOf(t.def, "tags");
            return tags != null && tags.Contains("drone");
        }

        static Dictionary<string, object> VSpikes(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_spikes_1", S2 = "skchr_spikes_2";
            double scale = N(G(KitShared.TalentBb(chess, 0), "atk_scale"), 1);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("blockCnt", -9.0),
                    attack = M("hits", 2.0, "atkScale", N(G(sbb, "attack@atk_scale"), 1)),
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = KitShared.Get(rec, "duration"),
                        attack = M("atkScale", N(G(sbb, "attack@atk_scale"), 1), "dmgType", "arts"),
                        targeting = new TargetingSpec
                        {
                            maxTargets = N(G(sbb, "attack@max_target"), 2),
                            rangeGrid = g,
                        },
                        onStart = ctx =>
                        {
                            var unit = ctx.unit;
                            unit.mem["spikesProf"] = unit.profile;
                            if (unit.profile != null)
                            {
                                unit.mem["spikesRanged"] = unit.profile.rangedScale;
                                unit.profile.rangedScale = 1;
                            }
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var unit = ctx.unit;
                            if (unit.mem.TryGetValue("spikesProf", out var pv) && pv is UnitProfile prof) unit.profile = prof;
                            else if (unit.profile != null && unit.mem.TryGetValue("spikesRanged", out var rv))
                                unit.profile.rangedScale = KitShared.NumOrNull(rv);
                            unit.mem["spikesProf"] = null;
                            unit.mem["spikesRanged"] = null;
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
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        var drones = new List<Unit>();
                        var rest = new List<Unit>();
                        foreach (var t in c.targets ?? new List<Unit>())
                            (SpikesDrone(t) ? drones : rest).Add(t);
                        if (drones.Count > 0) c.targets = drones.Concat(rest).ToList();
                    }, 0, unit);
                    if (scale != 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.dmg.isAttack && KitShared.IsMainHit(c.dmg) && SpikesDrone(c.target))
                                c.dmg.mul *= scale;
                        });
                })));
        }

        // =============================================================================================================
        // ver-waaifu.js — 槐琥 (char_243_waaifu)
        static Dictionary<string, object> VWaaifu(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_waaifu_1", S2 = "skchr_waaifu_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double ratio = N(G(KitShared.TraitBb(chess), "withdraw_cost_recover_ratio"));
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"), activateOnDeploy = true,
                    mods = Mods("atkPct", N(G(sbb, "waaifu_s_1[self].atk"))),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        double deb = N(G(sbb, "attack@waaifu_s_1[debuff].atk"));
                        double dur = N(G(sbb, "attack@waaifu_s_1[debuff].duration"));
                        if (ch.target != null && ch.target.alive && deb < 0 && dur > 0)
                            ((Battle)ch.battle).ApplyStatus(ch.target, "weaken",
                                new StatusOpts { duration = dur, value = -deb, source = ch.unit });
                        return null;
                    })),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "passive",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var g = VersionKitShared.GridOf(rec);
                        double scale = N(G(sbb, "atk_scale"), 1);
                        double silence = N(G(sbb, "silence"));
                        foreach (var e in KitShared.EnemiesInGrid(battle, unit, g))
                        {
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", unit.s.atk * scale, "type", "phys", "isSkill", true,
                                "tags", KitShared.Tags("skill"))));
                            if (e.alive && silence > 0)
                                battle.ApplyStatus(e, "silence", new StatusOpts { duration = silence, source = unit });
                        }
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double prob = N(G(t0, "prob")), scale = N(G(t0, "atk_scale"), 1), force = N(G(t0, "force"), -1);
                    if (prob > 0)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (!c.dmg.isAttack || !KitShared.IsMainHit(c.dmg) || c.target == null || !c.target.alive) return;
                            if (!battle.rng.Chance(prob)) return;
                            c.dmg.mul *= scale;
                            battle.Push(c.target, force, M("from", unit));
                        });
                    if (ratio > 0)
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)
                                || (KitShared.Get(c, "reason") as string) != "retreat") return;
                            battle.AddDp(unit.ownerId, unit.@base["cost"] * ratio);
                        }, 0, unit);
                })));
        }

        // =============================================================================================================
        // ver-wanqin.js — 万顷 (char_4119_wanqin)
        static Dictionary<string, object> VWanqin(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_assist_cost[3]", S2 = "skchr_wanqin_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    flags = M("disarm", true),
                    onStart = ctx =>
                    {
                        VersionKitShared.BeginDp(ctx.unit, "wanqinDp", G(sbb, "interval"),
                            N(G(sbb, "value")) / Math.Max(1, N(G(sbb, "cost"), 1)), G(sbb, "cost"));
                        return null;
                    },
                    onTick = ctx => { VersionKitShared.TickDp((Battle)ctx.battle, ctx.unit, "wanqinDp", ctx.dt); return null; },
                    onEnd = ctx => { VersionKitShared.EndDp((Battle)ctx.battle, ctx.unit, "wanqinDp", ctx.reason); return null; },
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    flags = M("disarm", true),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var sk = ctx.skill;
                        VersionKitShared.BeginDp(unit, "wanqinDp", G(sbb, "wanqin_s_2[cost].interval"),
                            N(G(sbb, "value")) / Math.Max(1, N(G(sbb, "wanqin_s_2[cost].cost"), 1)),
                            G(sbb, "wanqin_s_2[cost].cost"));
                        unit.mem["wanqinHeal"] = 0.0;
                        double aspd = N(G(sbb, "attack@attack_speed"));
                        var g = VersionKitShared.GridOf(rec);
                        if (aspd != 0)
                            foreach (var a in KitShared.AlliesInGridOf(battle, unit, g))
                                if (!ReferenceEquals(a, unit) && a.dir == unit.dir)
                                    battle.AddBuff(a, M("key", "wanqin:aspd:" + unit.id, "mods", Mods("aspd", aspd),
                                        "duration", sk.timeLeft, "source", unit));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        VersionKitShared.TickDp(battle, unit, "wanqinDp", ctx.dt);
                        unit.mem["wanqinHeal"] = MemN(unit, "wanqinHeal") + ctx.dt;
                        double scale = N(G(sbb, "attack@heal_scale"));
                        var g = VersionKitShared.GridOf(rec);
                        int guard = 0;
                        while (MemN(unit, "wanqinHeal") + 1e-9 >= 1 && guard++ < 8)
                        {
                            unit.mem["wanqinHeal"] = MemN(unit, "wanqinHeal") - 1;
                            foreach (var a in KitShared.AlliesInGridOf(battle, unit, g))
                                if (!ReferenceEquals(a, unit)) battle.Heal(unit, a, unit.s.atk * scale);
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        VersionKitShared.EndDp((Battle)ctx.battle, ctx.unit, "wanqinDp", ctx.reason);
                        ctx.unit.mem["wanqinHeal"] = 0.0;
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double extra = N(G(tb, "block_cnt"));
                    if (extra != 0)
                        battle.Every(0.25, (b, __) =>
                        {
                            var ally = KitShared.Up(unit) && unit.skill != null && unit.skill.active
                                ? VersionKitShared.FrontAlly(b, unit) : null;
                            var prev = unit.mem.TryGetValue("wanqinFront", out var pv) ? pv as Unit : null;
                            if (prev != null && !ReferenceEquals(prev, ally))
                                b.RemoveBuff(prev, "wanqin:front:" + unit.id);
                            unit.mem["wanqinFront"] = ally;
                            if (ally != null)
                                b.AddBuff(ally, M("key", "wanqin:front:" + unit.id, "mods", Mods("blockCnt", extra),
                                    "duration", 0.4, "refresh", "replace", "source", unit));
                        }, unit);
                    double common = N(G(t0, "wanqin_t_1[hp_common].max_hp"));
                    double extraHp = N(G(t0, "wanqin_t_1[hp_common].wanqin_t_1[hp_extra].max_hp"));
                    if (common != 0 || extraHp != 0)
                        battle.Every(0.5, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            foreach (var a in b.AlliesInRadius(unit.x, unit.y, KitShared.RING1))
                            {
                                if (ReferenceEquals(a, unit)) continue;
                                double pct = common + (a.dir == unit.dir ? extraHp : 0);
                                if (pct != 0)
                                    b.AddBuff(a, M("key", "wanqin:hp:" + unit.id, "mods", Mods("hpPct", pct),
                                        "duration", 0.7, "refresh", "replace", "source", unit));
                            }
                        }, unit, null, true);
                })));
        }

        // =============================================================================================================
        // ver-zebra.js — 暴雨 (char_304_zebra)
        static Dictionary<string, object> VZebra(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_zebra_1", S2 = "skchr_zebra_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = "instant",
                    attack = M("onHit", (Func<SkillHitCtx, object>)(ch =>
                    {
                        var battle = (Battle)ch.battle;
                        var unit = ch.unit;
                        string key = "zebra:camou:" + unit.id;
                        var g = VersionKitShared.GridOf(rec);
                        var cand = KitShared.AlliesInGridOf(battle, unit, g)
                            .Where(a => !ReferenceEquals(a, unit) && a.hpRatio < 0.5 - 1e-9 && a.FindBuff(key) == null)
                            .ToList();
                        cand.Sort((a, b) =>
                        {
                            int c1 = a.hp.CompareTo(b.hp);
                            return c1 != 0 ? c1 : a.hpRatio.CompareTo(b.hpRatio);
                        });
                        if (cand.Count == 0) return null;
                        double dur = N(G(rec, "duration")) > 0 ? N(G(rec, "duration")) : 4;
                        battle.AddBuff(cand[0], M("key", key, "duration", dur,
                            "flags", M("camou", true),
                            "mods", Mods("hpRegen", N(G(sbb, "hp_recovery_per_sec"))), "source", unit));
                        return null;
                    })),
                };
                if (id == S2)
                {
                    var g = VersionKitShared.GridOf(rec);
                    return new SkillSpec
                    {
                        kind = "duration", duration = KitShared.Get(rec, "duration"),
                        flags = M("disarm", true),
                        mods = Mods("hpPct", N(G(sbb, "max_hp")), "defPct", N(G(sbb, "def"))),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var allies = KitShared.AlliesInGridOf(battle, unit, g);
                            if (!allies.Contains(unit)) allies.Insert(0, unit);
                            foreach (var a in allies)
                                battle.AddBuff(a, M("key", "zebra:camou2:" + unit.id,
                                    "duration", ctx.skill.timeLeft, "flags", M("camou", true), "source", unit));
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
                    double p = N(G(t0, "prob"));
                    if (!(p > 0)) return;
                    battle.Every(0.5, (b, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        foreach (var a in b.AlliesInRadius(unit.x, unit.y, KitShared.RING1))
                        {
                            if (!ReferenceEquals(a, unit))
                            {
                                var tile = b.grid.Tile(a.tileR, a.tileC);
                                if (tile == null || tile.height != "HIGH") continue;
                            }
                            b.AddBuff(a, M("key", "zebra:dodge:" + unit.id, "mods", Mods("dodgePhys", p),
                                "duration", 0.7, "refresh", "replace", "source", unit));
                        }
                    }, unit, null, true);
                })));
        }

        // =============================================================================================================
        // ver-ceylon.js — 锡兰 (char_348_ceylon)
        static Dictionary<string, object> VCeylon(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_ceylon_1", S2 = "skchr_ceylon_2";
            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1) return new SkillSpec
                {
                    kind = VersionKitShared.ChargeKind(rec),
                    attack = M(
                        "healScale", N(G(sbb, "heal_scale"), 1),
                        "heal", M("mode", "single", "farMul", 1.0)),
                };
                if (id == S2) return new SkillSpec
                {
                    kind = "duration", duration = KitShared.Get(rec, "duration"),
                    mods = Mods("atkPct", N(G(sbb, "atk"))),
                    targeting = new TargetingSpec { maxTargets = N(G(sbb, "attack@max_target"), 2) },
                    onTick = ctx =>
                    {
                        double r = VersionKitShared.ResistValue(G(sbb, "one_minus_status_resistance"));
                        if (!(r > 0)) return null;
                        var battle = (Battle)ctx.battle;
                        foreach (var a in KitShared.AlliesInGridOf(battle, ctx.unit))
                            battle.ApplyStatus(a, "resist", new StatusOpts { value = r, duration = 0.6, source = ctx.unit });
                        return null;
                    },
                };
                return new SkillSpec { kind = "instant" };
            });
            return M(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (G(tb, "taunt_level") != null)
                        KitShared.StatBuff(battle, unit, "ceylon:taunt", ("taunt", N(G(tb, "taunt_level"))));
                    double rv = VersionKitShared.ResistValue(G(tb, "one_minus_status_resistance"));
                    if (rv > 0)
                    {
                        void Apply()
                        {
                            if (KitShared.Up(unit))
                                battle.ApplyStatus(unit, "resist", new StatusOpts { value = rv, source = unit });
                        }
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Apply();
                        }, 0, unit);
                        Apply();
                    }
                    double common = N(G(t0, "ceylon_t_1[common].atk"));
                    double water = N(G(t0, "celyon_t_1[map].atk"));
                    if (common != 0 || water != 0)
                        battle.Every(0.5, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            bool wet = C2Water(b) || VersionKitShared.FieldHasDeepWater(b);
                            double pct = common + (wet ? water : 0);
                            if (pct != 0)
                                b.AddBuff(unit, M("key", "ceylon:water", "mods", Mods("atkPct", pct),
                                    "duration", 0.7, "refresh", "replace"));
                        }, unit, null, true);
                })));
        }
    }
}
