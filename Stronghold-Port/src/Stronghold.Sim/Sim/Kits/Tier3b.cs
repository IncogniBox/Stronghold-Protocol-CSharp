// Stronghold.Sim / Kits/Tier3b.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_3_12 … 3_21（tier-3 后半，含 3_04 琳琅诗怀雅）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 3_12 瑕光
        const double BLEMSH_REGEN_IV = 0.25;

        static Dictionary<string, object> Blemsh(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0); var t1 = BB3(d, 1);
            var tb = TB3(d);
            double bonus = N(G(bb, "attack@blemsh_s_3_extra_dmg[magic].atk_scale"), 0);
            double heal = N(G(bb, "heal_scale"), 0);
            var healGrid = KitShared3.CopyGrid(G(G(d, "skill"), "rangeGrid")) ?? KitShared3.NINE;
            double mercy = N(G(t1, "atk_scale"), 1);

            List<Unit> SleepersInRange(Battle battle, Unit unit)
            {
                var set = unit.rangeKeySet;
                if (set == null) return new List<Unit>();
                return battle.enemies.Where(e => e.alive && !e.hidden
                    && (e.s.flags.TryGetValue("sleep", out var sl) && sl)
                    && !(e.s.flags.TryGetValue("untargetable", out var ut) && ut)
                    && !e.isFlying && KitShared3.OnTiles(e, set)).ToList();
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                trigger = "DEFAULT", // 0.4（§35.91）：技能开启=范围内有可攻击目标即可（满血也放），不再等受伤触发
                mods = Mods("atkPct", N(G(bb, "atk")), "defPct", N(G(bb, "def"))),
                heal = false,
                attack = M("onHit", (Func<SkillHitCtx, object>)(c =>
                {
                    if (bonus > 0 && c.target != null && c.target.alive)
                        ((Battle)c.battle).DealDamage(c.unit, c.target,
                            KitShared.Dmg(c.unit.s.atk * bonus, "arts", true, true, "skill", "blemshBonus"));
                    return null;
                })),
                onAttack = ctx =>
                {
                    if (!(heal > 0)) return null;
                    var b = (Battle)ctx.battle;
                    var keys = new HashSet<int>(KitShared3.GridKeys(healGrid, ctx.unit));
                    var ally = b.InjuredAlliesInKeys(keys, ctx.unit).FirstOrDefault(a => !ReferenceEquals(a, ctx.unit));
                    if (ally != null) b.Heal(ctx.unit, ally, ctx.unit.s.atk * heal);
                    return null;
                },
            };

            var alts = KitShared3.AltSkills(chess, d, bb,
                ("skchr_blemsh_1", s =>
                {
                    var grid = KitShared3.CopyGrid(G(s, "rangeGrid")) ?? KitShared3.NINE;
                    double hs = N(G(O(s, "bb"), "heal_scale"), 0);
                    return new SkillSpec
                    {
                        kind = KitShared3.InstantKindOf(s),
                        heal = false,
                        attack = M("atkScale", N(G(O(s, "bb"), "atk_scale"), 1),
                            "onHit", (Func<SkillHitCtx, object>)(c =>
                            {
                                var b = (Battle)c.battle;
                                var keys = new HashSet<int>(KitShared3.GridKeys(grid, c.unit));
                                var ally = hs > 0 ? b.InjuredAlliesInKeys(keys, c.unit).FirstOrDefault() : null;
                                if (ally != null) b.Heal(c.unit, ally, c.unit.s.atk * hs);
                                return null;
                            })),
                    };
                }),
                ("skchr_blemsh_2", (Func<Dictionary<string, object>, SkillSpec>)(s =>
                {
                    var grid = KitShared3.CopyGrid(G(s, "rangeGrid")) ?? KitShared3.NINE;
                    double ratio = N(G(O(s, "bb"), "attack@atk_to_hp_recovery_ratio"),
                        N(G(O(s, "bb"), "atk_to_hp_recovery_ratio"), 0));
                    string RegenKey(Unit u) => "blemsh:regen:" + u.id;

                    void Regen(Battle battle, Unit unit)
                    {
                        if (!(ratio > 0)) return;
                        var keys = new HashSet<int>(KitShared3.GridKeys(grid, unit));
                        double v = unit.s.atk * ratio;
                        foreach (var a in battle.allyUnits)
                        {
                            if (!a.alive || !a.deployed || a.hidden || a.kind == "device") continue;
                            if (!KitShared3.OnTiles(a, keys) || !battle.AllySelectable(a, unit)) continue;
                            battle.AddBuff(a, M("key", RegenKey(unit), "duration", BLEMSH_REGEN_IV * 2, "source", unit,
                                "mods", Mods("hpRegen", v)));
                        }
                    }

                    void SleepRange(Battle battle, Unit unit)
                    {
                        var area = new HashSet<int>(KitShared3.GridKeys(grid, unit));
                        var extra = new List<int>();
                        var seen = new HashSet<int>();
                        foreach (var e in battle.enemies)
                        {
                            if (!e.alive || e.hidden || e.isFlying
                                || !(e.s.flags.TryGetValue("sleep", out var sl) && sl)) continue;
                            if (e.s.flags.TryGetValue("untargetable", out var ut) && ut) continue;
                            foreach (var k in Body.BodyKeys((IBodyUnit)e))
                            {
                                if (!area.Contains(k) || seen.Contains(k)) continue;
                                seen.Add(k);
                                extra.Add(k);
                            }
                        }
                        extra.Sort();
                        string sig = string.Join(",", extra);
                        string prev = unit.mem.TryGetValue("blemshSleepSig", out var pv) ? pv as string : null;
                        if (sig == (prev ?? "")) return;
                        SetMem(unit, "blemshSleepSig", sig);
                        battle.SetExtraRange(unit, extra.Count > 0 ? extra : null);
                    }

                    return new SkillSpec
                    {
                        kind = "duration",
                        heal = false,
                        mods = Mods("atkPct", N(G(O(s, "bb"), "atk"))),
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            double dur = ctx.skill.timeLeft > 0 ? ctx.skill.timeLeft : Math.Max(0.1, N(G(s, "duration"), 10));
                            int n = 0;
                            foreach (var e in b.enemies)
                            {
                                if (!e.alive || e.hidden) continue;
                                if (!ReferenceEquals(e.blockedBy, unit)
                                    && (e.isFlying || !Body.BodyOnTile((IBodyUnit)e, unit.tileR, unit.tileC))) continue;
                                if (b.ApplyStatus(e, "sleep", new StatusOpts { duration = dur, source = unit })) n++;
                            }
                            KitShared3.FxAt(b, "aoe", unit, M("radius", 0.5, "skill", "blemsh_2", "status", "sleep", "n", (double)n));
                            SetMem(unit, "blemshRegen", 0.0);
                            SetMem(unit, "blemshSleepSig", null);
                            SleepRange(b, unit);
                            Regen(b, unit);
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            SleepRange(b, unit);
                            SetMem(unit, "blemshRegen", MemN(unit, "blemshRegen") + ctx.dt);
                            if (MemN(unit, "blemshRegen") < BLEMSH_REGEN_IV - 1e-9) return null;
                            SetMem(unit, "blemshRegen", 0.0);
                            Regen(b, unit);
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            SetMem(unit, "blemshSleepSig", "");
                            b.SetExtraRange(unit, null);
                            foreach (var a in b.allyUnits)
                                if (a.FindBuff(RegenKey(unit)) != null) b.RemoveBuff(a, RegenKey(unit));
                            return null;
                        },
                    };
                })));

            var kit = M(
                "trait", M("hitSleep", true),
                "skill", skill,
                "skills", alts,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        SetMem(unit, "blemshKnight", true);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var a = G(c, "attacker") as Unit;
                            if (a == null || a.kind != "op" || !Equals(a.ownerId, unit.ownerId)) return;
                            if (a.skill == null || a.skill.spType != "hurt") return;
                            if (!Alive3(unit) || !KitShared3.IsLeader(battle, unit, "blemshKnight")) return;
                            KitShared.GiveSp(a, N(G(t0, "sp"), 1), "talent");
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit)) return;
                            var s = SleepersInRange(battle, unit);
                            if (s.Count > 0)
                                c.targets = new[] { s[0] }.Concat(c.targets.Where(t => !ReferenceEquals(t, s[0])))
                                    .Take(Math.Max(1, c.targets.Count)).ToList();
                        }, 0, unit);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.target != null && c.target.side == "enemy"
                                && c.target.s.flags.TryGetValue("sleep", out var sl) && sl && c.dmg != null)
                                c.dmg.mul *= mercy;
                        }, 0, unit);
                    })));
            if (N(G(tb, "damage_resistance")) > 0)
                kit["install"] = (Action<Battle, Unit>)((battle, unit) => battle.AddBuff(unit,
                    M("key", "trait:blemsh_guard", "mods", Mods("dmgTakenMul", 1 - N(G(tb, "damage_resistance"))),
                        "persist", true, "allowDead", true)));
            else if (N(G(tb, "heal_scale")) > 0)
                kit["install"] = (Action<Battle, Unit>)((battle, unit) => battle.On("heal", (ctx, _) =>
                {
                    var c = (HealCtx)ctx;
                    if (ReferenceEquals(c.source, unit) && c.target != null
                        && c.target.hpRatio < N(G(tb, "hp_ratio"), 0.5))
                        c.amount *= N(G(tb, "heal_scale"), 1);
                }, 0, unit));
            return kit;
        }

        // =============================================================================================================
        // 3_13 至简
        static Dictionary<string, object> Malist(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            double charges = Math.Max(1, Math.Floor(N(G(G(d, "skill"), "maxCharges"), N(G(bb, "ct"), 1))));
            double hits = KitShared3.TextCount(G(G(d, "skill"), "description"), new Regex(@"连续攻击(\d+|[一二两三四五])次"), 2, "chain-attack");
            Func<IAiBattle, Unit, Unit, double> insight = (b, u, t) =>
                b.Rng() < N(G(t0, "prob")) ? N(G(t0, "atk_scale"), 1) : 1;
            return M(
                "trait", M(
                    "funnelMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => KitShared3.FunnelMap((Battle)b, u, t)),
                    "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => (b.Rng() < N(G(t0, "prob")) ? N(G(t0, "atk_scale"), 1) : 1))),
                "skill", new SkillSpec
                {
                    kind = charges > 1 ? "charges" : "instant",
                    attack = M("atkScale", N(G(bb, "atk_scale"), 1), "hits", hits, "funnelBodyHits", hits,
                        "dmgType", "arts", "dmgMul", insight),
                },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skcom_quickattack[3]", s => KitShared3.StatSkill(s))),
                "install", (Action<Battle, Unit>)((battle, unit) => KitShared3.InstallFunnelPrune(battle, unit)));
        }

        // =============================================================================================================
        // 3_14 初雪
        static Dictionary<string, object> Slbell(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0); var t1 = BB3(d, 1);
            double mr = N(G(bb, "magic_resistance"), 0);
            var shred = Mods("defPct", N(G(bb, "def")));
            if (mr != 0)
            {
                if (Math.Abs(mr) < 1) shred["resMul"] = Math.Max(0, 1 + mr);
                else shred["resFlat"] = mr;
            }
            int mt = (int)Math.Floor(N(G(t1, "attack@max_target"), 1));
            var kit = M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (!(unit.mem.TryGetValue("slbellAura", out var av) && av is AuraState))
                            SetMem(unit, "slbellAura", KitShared3.Aura(b, unit, new KitShared3.AuraOpts
                            {
                                key = "skill:slbell_shred", side = "enemy", interval = 0,
                                tiles = () => unit.rangeKeySet, mods = shred,
                            }));
                        if (unit.mem.TryGetValue("slbellAura", out var av2) && av2 is AuraState st) st.Update();
                        return null;
                    },
                    onTick = ctx =>
                    {
                        if (ctx.unit.mem.TryGetValue("slbellAura", out var av) && av is AuraState st) st.Update();
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        if (ctx.unit.mem.TryGetValue("slbellAura", out var av) && av is AuraState st) st.Clear();
                        return null;
                    },
                },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_slbell_1", s =>
                    {
                        var slow = Mods("aspd", N(G(O(s, "bb"), "attack_speed")));
                        return new SkillSpec
                        {
                            kind = "duration",
                            targeting = new TargetingSpec
                            {
                                maxTargets = Math.Max(1, Math.Floor(N(G(O(s, "bb"), "attack@max_target"), N(G(O(s, "bb"), "max_target"), 1)))),
                            },
                            onStart = ctx =>
                            {
                                var b = (Battle)ctx.battle;
                                var unit = ctx.unit;
                                if (!(unit.mem.TryGetValue("slbellSlow", out var av) && av is AuraState))
                                    SetMem(unit, "slbellSlow", KitShared3.Aura(b, unit, new KitShared3.AuraOpts
                                    {
                                        key = "skill:slbell_aspd", side = "enemy", interval = 0,
                                        tiles = () => unit.rangeKeySet, mods = slow,
                                    }));
                                if (unit.mem.TryGetValue("slbellSlow", out var av2) && av2 is AuraState st) st.Update();
                                return null;
                            },
                            onTick = ctx =>
                            {
                                if (ctx.unit.mem.TryGetValue("slbellSlow", out var av) && av is AuraState st) st.Update();
                                return null;
                            },
                            onEnd = ctx =>
                            {
                                if (ctx.unit.mem.TryGetValue("slbellSlow", out var av) && av is AuraState st) st.Clear();
                                return null;
                            },
                        };
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared3.Aura(battle, unit, new KitShared3.AuraOpts
                    {
                        key = "talent:weak_fragile", side = "enemy", tiles = () => unit.rangeKeySet,
                        filter = e => e.hpRatio < N(G(t0, "hp_ratio"), 0.4),
                        mods = Mods("dmgTakenMul", N(G(t0, "damage_scale"), 1)), interval = 0.1,
                    });
                })));
            if (mt > 1) kit["trait"] = M("maxTargets", (double)mt);
            return kit;
        }

        // =============================================================================================================
        // 3_15 巫恋
        static Dictionary<string, object> Vodfox(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            string tokenId = (G(G(chess, "skill"), "overrideTokenKey") as string);
            if (tokenId == null)
            {
                var toks = LA(d, "tokens");
                if (toks != null)
                    foreach (var x in toks)
                    {
                        var s = Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        if (Regex.IsMatch(s, "doll")) { tokenId = s; break; }
                    }
            }
            if (tokenId == null) tokenId = "token_10006_vodfox_doll";
            var tid = tokenId;
            return M(
                "skill", new SkillSpec
                {
                    kind = "instant",
                    onStart = ctx => { SkillSummons.ReleaseSkillSummon((Battle)ctx.battle, ctx.unit, tid); return null; },
                },
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared3.Aura(battle, unit, new KitShared3.AuraOpts
                    {
                        key = "talent:weak_fragile", side = "enemy", tiles = () => unit.rangeKeySet,
                        filter = e => e.hpRatio < N(G(t0, "hp_ratio"), 0.4),
                        mods = Mods("dmgTakenMul", N(G(t0, "damage_scale"), 1)), interval = 0.1,
                    });
                })));
        }

        // =============================================================================================================
        // 3_16 蛇屠箱
        static Dictionary<string, object> Snakek(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var tb = TB3(d);
            var kit = M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("defPct", N(G(bb, "def")), "blockCnt", N(G(bb, "block_cnt")),
                        "hpRegenRatio", N(G(bb, "hp_recovery_per_sec_by_max_hp_ratio"))),
                    attack = M("noAttack", true),
                },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skcom_def_up[2]", s => KitShared3.StatSkill(s))),
                "talents", KitShared.L(Talent((battle, unit) => battle.AddBuff(unit, M("key", "talent:snakek_def",
                    "mods", Mods("defPct", N(G(t0, "def"))), "persist", true, "allowDead", true)))));
            if (N(G(tb, "def")) > 0)
                kit["install"] = (Action<Battle, Unit>)((battle, unit) => KitShared3.WhileTrue(battle, unit,
                    "trait:snakek_block", () => unit.blocking.Count > 0, Mods("defPct", N(G(tb, "def")))));
            return kit;
        }

        // =============================================================================================================
        // 3_17 流星
        static Dictionary<string, object> Shotst(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            int n = (int)KitShared3.TextCount(G(G(d, "skill"), "description"), new Regex(@"至多(\d+)个"), 5, "at-most");
            double FlyMul(Unit unit, Unit t)
                => t.isFlying ? (unit.profile.flyScale ?? 1) * N(G(t0, "atk_scale"), 1) : 1;
            var kit = M(
                "trait", M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => FlyMul(u, t))),
                "skill", new SkillSpec
                {
                    kind = "instant",
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var list = KitShared3.EnemiesOn(b, unit, unit.rangeKeys, n, unit.profile);
                        foreach (var e in list)
                        {
                            b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N(G(bb, "atk_scale"), 1) * FlyMul(unit, e),
                                "phys", true, true, "skill", "burst"));
                            if (e.alive)
                                b.AddBuff(e, M("key", "skill:shotst_shred", "duration", N(G(bb, "duration"), 5),
                                    "refresh", "extend", "mods", Mods("defPct", N(G(bb, "def"))), "source", unit, "visible", true));
                        }
                        if (list.Count > 0)
                            KitShared3.FxAt(b, "volley", unit,
                                M("targets", list.Select(e => (object)(double)e.id).ToList(), "skill", "shotst_2"));
                        return null;
                    },
                },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_shotst_1", s => new SkillSpec
                    {
                        kind = KitShared3.InstantKindOf(s),
                        attack = M("atkScale", N(G(O(s, "bb"), "atk_scale"), 1),
                            "onHit", (Func<SkillHitCtx, object>)(c =>
                            {
                                if (c.target != null && c.target.alive && c.target.side == "enemy")
                                    ((Battle)c.battle).AddBuff(c.target, M("key", "skill:shotst_shred",
                                        "duration", N(G(O(s, "bb"), "duration"), 5), "refresh", "extend",
                                        "mods", Mods("defPct", N(G(O(s, "bb"), "def"))), "source", c.unit, "visible", true));
                                return null;
                            })),
                    })));
            return kit;
        }

        // =============================================================================================================
        // 3_18 忍冬
        const string VULPIS_CAMOU = "vulpis:camou";

        static Dictionary<string, object> Vulpis(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0); var t1 = BB3(d, 1);
            var tb = TB3(d);
            var skillGrid = KitShared3.CopyGrid(G(G(d, "skill"), "rangeGrid"));
            double aspd0 = N(G(bb, "attack_speed"), 0);
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                attack = M("hitAllBlocked", true,
                    "onHitStatus", new HitStatusSpec { key = "stun", duration = N(G(bb, "attack@stun"), 0.2) }),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    b.RemoveBuff(ctx.unit, VULPIS_CAMOU);
                    SetMem(ctx.unit, "vulpisKill", false);
                    double dp = N(G(bb, "cost"), 0);
                    if (dp > 0) { b.AddDp(ctx.unit.ownerId, dp); KitShared3.FxAt(b, "dp", ctx.unit, M("n", dp)); }
                    b.AddBuff(ctx.unit, M("key", "skill:vulpis_aspd", "mods", Mods("aspd", aspd0)));
                    SetMem(ctx.unit, "vulpisDur", ctx.skill.timeLeft);
                    return null;
                },
                onTick = ctx =>
                {
                    var unit = ctx.unit;
                    var buff = unit.FindBuff("skill:vulpis_aspd");
                    double dur = MemN(unit, "vulpisDur", 0);
                    if (dur == 0) dur = ctx.skill.duration;
                    if (dur == 0) dur = 1;
                    if (buff != null)
                    {
                        buff.mods = new Dictionary<string, double>(StringComparer.Ordinal)
                        {
                            ["aspd"] = aspd0 * Math.Max(0, ctx.skill.timeLeft) / dur,
                        };
                        unit.MarkDirty();
                    }
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    b.RemoveBuff(unit, "skill:vulpis_aspd");
                    if (ctx.reason != "death" && unit.alive && (unit.mem.TryGetValue("vulpisKill", out var kv) && Json.Truthy(kv)))
                    {
                        b.AddBuff(unit, M("key", VULPIS_CAMOU, "flags", M("camou", true), "status", "camou", "source", unit));
                        KitShared3.FxAt(b, "camouflage", unit);
                    }
                    return null;
                },
            };
            if (skillGrid != null) skill.targeting = new TargetingSpec { rangeGrid = skillGrid };

            var alts = KitShared3.AltSkills(chess, d, bb,
                ("skchr_vulpis_1", s => new SkillSpec
                {
                    kind = KitShared3.InstantKindOf(s),
                    attack = M("onHit", (Func<SkillHitCtx, object>)(c =>
                    {
                        var b = (Battle)c.battle;
                        if (c.target != null && c.target.alive)
                            b.DealDamage(c.unit, c.target,
                                KitShared.Dmg(c.unit.s.atk * N(G(O(s, "bb"), "extra_damage_ratio")), "arts", true, true, "skill", "vulpisPunish"));
                        double dp = N(G(O(s, "bb"), "cost"), 0);
                        if (dp > 0) { b.AddDp(c.unit.ownerId, dp); KitShared3.FxAt(b, "dp", c.unit, M("n", dp)); }
                        return null;
                    })),
                }),
                ("skchr_vulpis_2", s =>
                {
                    var grid = KitShared3.CopyGrid(G(s, "rangeGrid"));
                    int n = (int)Math.Max(1, Math.Floor(N(G(O(s, "bb"), "max_target"), 6)));
                    return new SkillSpec
                    {
                        kind = KitShared3.InstantKindOf(s),
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            double dp = N(G(O(s, "bb"), "cost"), 0);
                            if (dp > 0) { b.AddDp(unit.ownerId, dp); KitShared3.FxAt(b, "dp", unit, M("n", dp)); }
                            var list = KitShared3.EnemiesOn(b, unit, KitShared3.GridKeys(grid ?? unit.rangeGrid, unit), n);
                            foreach (var e in list)
                            {
                                bool was = e.FindBuff("sluggish") != null;
                                b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N(G(O(s, "bb"), "atk_scale"), 1),
                                    "arts", true, true, "skill", "vulpisTorture"));
                                if (!e.alive) continue;
                                b.ApplyStatus(e, "sluggish", new StatusOpts { duration = N(G(O(s, "bb"), "sluggish"), 0), source = unit });
                                if (was && e.alive) b.ApplyStatus(e, "stun", new StatusOpts { duration = N(G(O(s, "bb"), "stun"), 0), source = unit });
                            }
                            if (list.Count > 0)
                                KitShared3.FxAt(b, "aoe", unit, M("radius", 1.5, "dmgType", "arts", "skill", "vulpis_2", "n", (double)list.Count));
                            return null;
                        },
                    };
                }));

            var kit = M(
                "skill", skill,
                "skills", alts,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        var marks = new Dictionary<int, double>();
                        bool busy = false;
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var e = c.target;
                            if (busy || !ReferenceEquals(c.source, unit) || e == null || e.side != "enemy") return;
                            if (c.type == "element" || (c.dmg != null && c.dmg.tags != null && c.dmg.tags.Contains("vulpisHunt"))) return;
                            if (!marks.TryGetValue(e.id, out var t)) { t = battle.time; marks[e.id] = t; }
                            if (battle.time - t <= N(G(t0, "interval"), 10) + 1e-9 && e.alive)
                            {
                                busy = true;
                                try
                                {
                                    battle.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * N(G(t0, "atk_scale")),
                                        "arts", false, false, "talent", "vulpisHunt", "addition"));
                                }
                                finally { busy = false; }
                            }
                        }, 0, unit);
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "killer"), unit) && unit.skill != null && unit.skill.active)
                                SetMem(unit, "vulpisKill", true);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        SetMem(unit, "vulpisDp", true);
                        double bonus = N(G(t1, "delta_cost_increase_time"), 1) - 1;
                        double quiet = N(G(t1, "interval"), 4);
                        double regen = N(G(t1, "vulpis_t_2[heal][interval].hp_recovery_per_sec_by_max_hp_ratio"), 0);
                        battle.On("tick", (ctx, _) =>
                        {
                            if (!Alive3(unit)) return;
                            if (bonus > 0 && KitShared3.IsLeader(battle, unit, "vulpisDp"))
                                battle.AddDp(unit.ownerId, Json.Num(G(battle.flags, "dpPerSec"), 0) * battle.dt * bonus);
                            bool on = battle.time - unit.lastHitAt >= quiet && regen > 0;
                            bool has = unit.FindBuff("talent:vulpis_regen") != null;
                            if (on && !has) battle.AddBuff(unit, M("key", "talent:vulpis_regen", "mods", Mods("hpRegenRatio", regen)));
                            else if (!on && has) battle.RemoveBuff(unit, "talent:vulpis_regen");
                        }, 0, unit);
                    })));
            if (N(G(tb, "atk")) > 0 || N(G(tb, "def")) > 0)
                kit["install"] = (Action<Battle, Unit>)((battle, unit) => KitShared3.WhileTrue(battle, unit,
                    "trait:vulpis_block", () => unit.blocking.Count > 0,
                    Mods("atkPct", N(G(tb, "atk")), "defPct", N(G(tb, "def")))));
            return kit;
        }
    }
}
