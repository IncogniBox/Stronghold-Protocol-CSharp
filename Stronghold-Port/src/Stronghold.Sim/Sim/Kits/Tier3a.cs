// Stronghold.Sim / Kits/Tier3a.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_3_01 … 3_11（tier-3 前半）。
// helper 见 KitShared3.cs / TokenHolds.cs。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static bool Alive3(Unit u) => KitShared3.Alive(u);
        static Dictionary<string, object> D3(Dictionary<string, object> chess, Dictionary<string, object> def)
            => KitShared3.DefOf(chess, def);
        static Dictionary<string, object> BB3(Dictionary<string, object> d, int i) => KitShared3.TalentBb3(d, i);
        static Dictionary<string, object> TB3(Dictionary<string, object> d) => KitShared3.TraitBb3(d);
        static double Text3(object text, Regex re, double fb) => KitShared3.TextNum(text, re, fb);

        // =============================================================================================================
        // 3_01 能天使
        static Dictionary<string, object> Angel(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0); var t1 = BB3(d, 1);
            var tb = TB3(d);
            var bless = Mods("atkPct", N(G(t1, "atk")), "hpPct", N(G(t1, "max_hp")));
            double Shots(object v) => Math.Max(1, Math.Floor(N(v, 1)));
            var kit = M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("batPct", N(G(bb, "base_attack_time"))),
                    attack = M("atkScale", N(G(bb, "attack@atk_scale"), 1),
                        "hits", Math.Max(1, Math.Floor(N(G(bb, "attack@times"), 1)))),
                },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_angel_1", s => new SkillSpec
                    {
                        kind = KitShared3.InstantKindOf(s),
                        attack = M("atkScale", N(G(O(s, "bb"), "atk_scale"), 1), "hits", Shots(G(O(s, "bb"), "times"))),
                    }),
                    ("skchr_angel_2", s => new SkillSpec
                    {
                        kind = "duration",
                        attack = M("atkScale", N(G(O(s, "bb"), "attack@atk_scale"), 1), "hits", Shots(G(O(s, "bb"), "attack@times"))),
                    })),
                "talents", KitShared.L(
                    Talent((battle, unit) => battle.AddBuff(unit, M("key", "talent:angel_mag",
                        "mods", Mods("aspd", N(G(t0, "attack_speed"))), "persist", true, "allowDead", true))),
                    Talent((battle, unit) =>
                    {
                        battle.AddBuff(unit, M("key", "talent:angel_bless", "mods", bless, "persist", true, "allowDead", true));
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G(c, "unit"), unit)) return;
                            battle.After(0, (b, __) =>
                            {
                                if (!Alive3(unit)) return;
                                var cands = b.Allies(unit.ownerId)
                                    .Where(a => !ReferenceEquals(a, unit) && a.kind == "op" && a.FindBuff("talent:angel_bless_ally") == null)
                                    .ToList();
                                var pick = b.rng.Pick(cands);
                                if (pick == null) return;
                                b.AddBuff(pick, M("key", "talent:angel_bless_ally", "mods", bless, "persist", true,
                                    "source", unit, "visible", true));
                                KitShared3.FxAt(b, "buff", pick, M("src", (double)unit.id, "talent", "angel_bless"));
                            }, unit);
                        }, 0, unit);
                    })));
            if (N(G(tb, "attack_speed")) > 0)
                kit["install"] = KitShared3.GroundAspd("trait:angel_ground", N(G(tb, "attack_speed")), Math.Floor(N(G(tb, "cnt"), 1)));
            return kit;
        }

        // =============================================================================================================
        // 3_02 断崖
        static Dictionary<string, object> Ayer(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var tb = TB3(d);
            var tList = LA(d, "talents");
            var tGrid = (tList != null && tList.Count > 0 ? KitShared3.CopyGrid(G(tList[0], "rangeGrid")) : null) ?? KitShared3.NINE;
            double extra = N(G(bb, "atk_scale"), 1);
            double moduleArts = N(G(tb, "atk_scale_m"), 0);
            var skillGrid = KitShared3.CopyGrid(G(G(d, "skill"), "rangeGrid"));
            var skill = new SkillSpec
            {
                kind = "duration",
                attack = M("dmgType", "arts", "atkScale", N(G(bb, "attack@atk_scale"), 1)),
                onAttack = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var seen = new HashSet<Unit>();
                    // JS 侧是数组实时迭代（伤害可能改动 allyUnits / blocking），这里按索引走同一语义。
                    for (int ai = 0; ai < b.allyUnits.Count; ai++)
                    {
                        var a = b.allyUnits[ai];
                        if (!Alive3(a) || a.kind == "device" || a.blocking.Count == 0) continue;
                        if (Math.Abs(a.tileR - unit.tileR) > 1 || Math.Abs(a.tileC - unit.tileC) > 1) continue;
                        for (int ei = 0; ei < a.blocking.Count; ei++)
                        {
                            var e = a.blocking[ei];
                            if (!e.alive || seen.Contains(e)) continue;
                            seen.Add(e);
                            b.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * extra, "arts", true, true, "skill", "melee", "ayerBlade"));
                            KitShared3.FxAt(b, "strike", e, M("src", (double)unit.id, "skill", "ayer_2"));
                        }
                    }
                    return null;
                },
            };
            if (skillGrid != null) skill.targeting = new TargetingSpec { rangeGrid = skillGrid };
            var kit = M(
                "skill", skill,
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_ayer_1", s =>
                    {
                        double slug = N(G(O(s, "bb"), "sluggish"));
                        return new SkillSpec
                        {
                            kind = KitShared3.InstantKindOf(s),
                            targeting = new TargetingSpec { maxTargets = Math.Max(1, Math.Floor(N(G(O(s, "bb"), "max_target"), 1))) },
                            attack = M("dmgType", "arts", "atkScale", N(G(O(s, "bb"), "atk_scale"), 1),
                                "onEachHit", (Func<SkillHitCtx, object>)(c =>
                                {
                                    if (slug > 0 && c.target != null && c.target.alive && c.target.side == "enemy")
                                        ((Battle)c.battle).ApplyStatus(c.target, "sluggish", new StatusOpts { duration = slug, source = c.unit });
                                    return null;
                                })),
                        };
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared3.Aura(battle, unit, new KitShared3.AuraOpts
                    {
                        key = "talent:ayer_aspd", side = "ally", tiles = () => KitShared3.GridKeys(tGrid, unit),
                        filter = a => a.kind == "op", mods = Mods("aspd", N(G(t0, "attack_speed"))),
                    });
                })));
            // ayer_e_002_tr 排除 HitBlockee（本 kit 的 ayerBlade），再按当前技能的 atk_scale 缩放（0.4 lord.js）。
            if (moduleArts > 0)
                kit["install"] = (Action<Battle, Unit>)((battle, unit) =>
                    KitShared.LordArtsAddition(battle, unit, (Func<HitCtx, double>)(c =>
                    {
                        var dmg = c.dmg;
                        if (dmg != null && dmg.tags != null && dmg.tags.Contains("ayerBlade")) return 0;
                        // 待发的 S1 在弹丸射出时结束；弹丸保留技能攻击标记。
                        bool skillAttack = dmg != null && dmg.isAttack && dmg.isSkill;
                        return moduleArts * (unit.skill != null && (unit.skill.active || skillAttack)
                            ? N(G(unit.skill.bb, "atk_scale"), 1) : 1);
                    })));
            return kit;
        }

        // =============================================================================================================
        // 3_03 诗怀雅
        static Dictionary<string, object> Swire(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var tList = LA(d, "talents");
            var tGrid = (tList != null && tList.Count > 0 ? KitShared3.CopyGrid(G(tList[0], "rangeGrid")) : null) ?? KitShared3.NINE;
            double scale = N(G(bb, "talent_scale"), 1);
            var skillTGrid = N(G(bb, "talent_range_flag")) > 0 ? KitShared3.CopyGrid(G(G(d, "skill"), "rangeGrid")) : null;

            object Refresh(SkillCtx ctx)
            {
                if (ctx.unit.mem.TryGetValue("swireAura", out var v) && v is AuraState st) st.Update();
                return null;
            }

            return M(
                "skill", new SkillSpec
                {
                    kind = "duration", mods = Mods("atkPct", N(G(bb, "atk"))),
                    onStart = Refresh, onEnd = Refresh,
                },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_swire_1", s => new SkillSpec { kind = "duration", onStart = Refresh, onEnd = Refresh }),
                    ("skchr_swire_2", s => new SkillSpec
                    {
                        kind = "duration", mods = Mods("atkPct", N(G(KitShared.Obj(s, "bb"), "atk"))),
                        onStart = Refresh, onEnd = Refresh,
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    var st = KitShared3.Aura(battle, unit, new KitShared3.AuraOpts
                    {
                        key = "talent:swire_guide", side = "ally",
                        tiles = () => KitShared3.GridKeys(skillTGrid != null && unit.skill != null && unit.skill.active ? skillTGrid : tGrid, unit),
                        filter = a => (Convert.ToString(G(a.def, "position") ?? "MELEE", System.Globalization.CultureInfo.InvariantCulture) ?? "MELEE")
                            .ToUpperInvariant() == "MELEE",
                        mods = (Func<Unit, Dictionary<string, object>>)(_ => Mods("atkPct", N(G(t0, "atk")) * (unit.skill != null && unit.skill.active ? scale : 1))),
                    });
                    SetMem(unit, "swireAura", st);
                })));
        }

        // =============================================================================================================
        // 3_05 斯卡蒂
        static readonly HashSet<string> ABYSSAL = new HashSet<string>(StringComparer.Ordinal)
        {
            "char_263_skadi", "char_143_ghost", "char_218_cuttle", "char_474_glady", "char_1023_ghost2", "char_4145_ulpia",
        };

        static Dictionary<string, object> Skadi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0); var t1 = BB3(d, 1);
            var tb = TB3(d);
            var kit = M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(bb, "atk")), "defPct", N(G(bb, "def")), "hpPct", N(G(bb, "max_hp"))),
                },
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skcom_quickattack[3]", s => KitShared3.StatSkill(s)),
                    ("skchr_skadi_2", s => new SkillSpec
                    {
                        kind = "duration", activateOnDeploy = true,
                        duration = N(G(O(s, "bb"), "duration"), 20), spCost = 0.0, spType = "none", trigger = "NEVER",
                        mods = Mods("atkPct", N(G(O(s, "bb"), "atk"))),
                    }),
                    ("skchr_skadi_3", s => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mods("atkPct", N(G(O(s, "bb"), "atk")), "defPct", N(G(O(s, "bb"), "def")),
                            "hpPct", N(G(O(s, "bb"), "max_hp"))),
                    })),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        foreach (var a in battle.allyUnits)
                            if (a.kind == "op" && Equals(a.ownerId, unit.ownerId)
                                && ABYSSAL.Contains(G(a.def, "charId") as string ?? ""))
                                battle.AddBuff(a, M("key", "talent:skadi_predator", "mods", Mods("atkPct", N(G(t0, "atk"))),
                                    "persist", true, "allowDead", true, "source", unit));
                    }),
                    Talent((battle, unit) =>
                    {
                        if (unit.mem.TryGetValue("skadiSwift", out var sv) && Json.Truthy(sv)) return;
                        SetMem(unit, "skadiSwift", true);
                        unit.@base["respawnTime"] = Math.Max(0, unit.@base["respawnTime"] + N(G(t1, "respawn_time")));
                    })));
            if (G(tb, "value") != null || G(tb, "hp_ratio") != null)
                kit["install"] = (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G(c, "unit"), unit)) SetMem(unit, "tideUsed", false);
                    }, 0, unit);
                    battle.On("fatal", (ctx, _) =>
                    {
                        var f = (FatalCtx)ctx;
                        if (!ReferenceEquals(f.unit, unit) || f.prevented) return;
                        if (unit.mem.TryGetValue("tideUsed", out var tv) && Json.Truthy(tv)) return;
                        SetMem(unit, "tideUsed", true);
                        f.prevented = true;
                        double hpMul = G(tb, "value") != null ? 1 - N(G(tb, "value")) : N(G(tb, "max_hp"), 0.4);
                        battle.AddBuff(unit, M("key", "trait:skadi_tide",
                            "mods", Mods("hpMul", Math.Max(0.05, hpMul), "aspd", N(G(tb, "attack_speed"))), "visible", true));
                        unit.hp = Math.Max(1, unit.s.maxHp * N(G(tb, "hp_ratio"), 1));
                        KitShared3.FxAt(battle, "revive", unit, M("module", true));
                    }, -50, unit);
                });
            if (N(G(tb, "atk_scale")) > 0)
                kit["trait"] = M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                    target != null && target.blockedBy != null ? N(G(tb, "atk_scale"), 1) : 1));
            return kit;
        }

        // =============================================================================================================
        // 3_06 菲莱
        static Dictionary<string, object> Philae(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var tb = TB3(d);
            string sel = KitShared3.SelectedId(chess, d);
            const string S1 = "skchr_philae_1", S2 = "skchr_philae_2";
            bool isS2 = sel == S2 || sel == null;
            double scale = N(G(bb, "atk_scale"), 1);
            double ep = N(G(bb, "ep_damage_ratio"), 0);
            double cd = N(G(bb, "aoe_cd"), 2);
            double epScale = N(G(tb, "ep_damage_scale"), 1);
            double cut = Math.Max(0, Math.Min(1, N(G(t0, "damage_resistance"))));

            void InstallBarrier(Battle battle, Unit unit)
            {
                battle.On("elementHit", (ctx, _) =>
                {
                    var c = (ElementHitCtx)ctx;
                    var dmg = c.dmg;
                    if (!ReferenceEquals(c.target, unit)) return;
                    double barrier = MemN(unit, "philaeBarrier");
                    if (!(barrier > 0) || unit.skill == null || !unit.skill.active || dmg == null) return;
                    double eff = N(dmg.amount) * N(dmg.mul, 1);
                    if (!(eff > 0)) return;
                    double take = Math.Min(barrier, eff);
                    SetMem(unit, "philaeBarrier", barrier - take);
                    if (take >= eff - 1e-9) dmg.cancel = true;
                    else dmg.amount *= (eff - take) / eff;
                    if (!(MemN(unit, "philaeBarrier") > 0)) KitShared3.FxAt(battle, "shieldBreak", unit, M("element", true));
                }, 0, unit);
            }

            // 0.4：philae_s_2 的首次触发在 0.0334s 后（原生 [ASSUMED] 30Hz 离散化）。
            const double BlastDelay = 0.0334;

            // 0.4：canTargetEnemy(unit, e, { groundOnly: true }) —— 只排除不可选中/沉睡/隐匿/空中，不套用她自己的档案。
            bool GroundTargetable(Unit e)
            {
                if (e == null || !e.alive || e.hidden || !e.deployed) return false;
                var f = e.s.flags;
                if ((f.TryGetValue("untargetable", out var ut) && ut) || (f.TryGetValue("sleep", out var sl) && sl)) return false;
                if (f.TryGetValue("stealth", out var st) && st && Targeting.EnemyStealthed(e)) return false;
                return !e.isFlying;
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("hpPct", N(G(bb, "max_hp"))),
                attack = M("noAttack", true),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    SetMem(unit, "philaeCd", double.NegativeInfinity);
                    // 0.4：反击挂在技能作用域的 observeInjury（ON_TAKE_DAMAGE 无来源/攻击过滤）。
                    var counter = Buffs.MakeBuff(M("key", "philae:counter", "tags", KitShared.Tags("skill")));
                    counter.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        var b2 = (Battle)bo;
                        var sk = unit.skill;
                        var dmg = ev.dmg;
                        if (!isS2 || sk == null || !sk.active || dmg == null || Damage.IsHpLoss(dmg)) return;
                        if (b2.time < MemN(unit, "philaeCd", double.NegativeInfinity)) return;
                        SetMem(unit, "philaeCd", b2.time + cd);
                        foreach (var e in b2.UnitsInGrid(unit, KitShared3.NINE, "enemy"))
                        {
                            if (!GroundTargetable(e)) continue;
                            b2.After(BlastDelay, (_, __) =>
                            {
                                if (!e.alive) return;
                                b2.DealDamage(unit, e, KitShared.Dmg(unit.s.atk * scale, "arts", true, false, "skill", "counter"));
                                if (ep > 0 && e.alive)
                                    b2.DealDamage(unit, e, b2.MakeDamage(M("type", "element", "element", "apoptosis",
                                        "amount", unit.s.atk * ep, "tags", KitShared.Tags("skill"))));
                            }, e);
                        }
                        KitShared3.FxAt(b2, "aoe", unit, M("radius", 1.5, "tiles", "box", "dmgType", "arts", "skill", "philae_2"));
                    });
                    b.AddBuff(unit, counter);
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    b.RemoveBuff(ctx.unit, "skill:philae_rage");
                    b.RemoveBuff(ctx.unit, "philae:counter");
                    return null;
                },
            };
            return M(
                "skill", skill,
                "skills", KitShared3.AltSkills(chess, d, bb,
                    (S1, s => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mods("hpPct", N(G(O(s, "bb"), "max_hp"))),
                        onStart = ctx =>
                        {
                            var b = (Battle)ctx.battle;
                            b.ReduceElement(ctx.unit, 1e12);
                            double v = N(G(O(s, "bb"), "shield_value"));
                            SetMem(ctx.unit, "philaeBarrier", v);
                            KitShared3.FxAt(b, "shield", ctx.unit, M("element", true, "n", v));
                            return null;
                        },
                        onEnd = ctx => { SetMem(ctx.unit, "philaeBarrier", 0.0); return null; },
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("elementHit", (ctx, _) =>
                    {
                        var c = (ElementHitCtx)ctx;
                        var dmg = c.dmg;
                        if (!ReferenceEquals(c.target, unit) || dmg == null || dmg.type != "element") return;
                        if (dmg.element == "apoptosis" && (unit.skill == null || !unit.skill.active))
                            KitShared.GiveSp(unit, N(G(t0, "sp")), "talent");
                        if (cut > 0) dmg.mul *= 1 - cut;
                    }, 20, unit);
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sel == S1) InstallBarrier(battle, unit);
                    if (epScale > 1)
                        battle.On("elementHit", (ctx, _) =>
                        {
                            var c = (ElementHitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.type == "element"
                                && c.target != null && c.target.side == "enemy" && unit.blocking.Count > 0)
                                c.dmg.mul *= epScale;
                        }, 0, unit);
                    // 0.4：S2 期间每次受到元素损伤 → 一次 ATK 提升（elementHit 而非 damaged）。
                    battle.On("elementHit", (ctx, _) =>
                    {
                        var c = (ElementHitCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || !unit.alive) return;
                        var sk = unit.skill;
                        if (isS2 && sk != null && sk.active && unit.FindBuff("skill:philae_rage") == null)
                            battle.AddBuff(unit, M("key", "skill:philae_rage", "mods", Mods("atkPct", N(G(bb, "atk"))), "visible", true));
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 3_07 见行者
        static Dictionary<string, object> Forcer(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var tb = TB3(d);
            var skillGrid = KitShared3.CopyGrid(G(G(d, "skill"), "rangeGrid"));
            double force = N(G(bb, "force"), 1);
            double sDirect = N(G(bb, "forcer_s_2[hit_directly].stun"), N(G(bb, "stun"), 1));
            double sWall = N(G(bb, "stun"), sDirect);
            double sBrush = N(G(bb, "forcer_s_2[brush].stun"), sDirect);
            var skill = new SkillSpec
            {
                kind = "instant",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var keys = new HashSet<int>(KitShared3.GridKeys(skillGrid ?? unit.rangeGrid, unit));
                    var victims = b.enemies.Where(e => e.alive && !e.hidden
                        && !(e.s.flags.TryGetValue("untargetable", out var ut) && ut)
                        && KitShared3.OnTiles(e, keys)).ToList();
                    var pushed = new HashSet<Unit>(victims);
                    foreach (var e in victims)
                    {
                        bool near = DetMath.Hypot(e.x - unit.x, e.y - unit.y) < Constants.PUSH_DIRECTIONAL_MIN_DIST;
                        double expect = b.PushDistance(e, near ? force - 2 : force, M("effect", true));
                        double moved = b.Push(e, force, M("from", unit, "dir", M("x", unit.fwd.c, "y", unit.fwd.r),
                            "fixedAngle", true, "effect", true));
                        bool wall = expect > 0 && moved + 0.05 < expect;
                        b.ApplyStatus(e, "stun", new StatusOpts { duration = wall ? sWall : sDirect, source = unit });
                    }
                    foreach (var e in victims)
                        foreach (var o in b.EnemiesInRadius(e.x, e.y, 0.6))
                        {
                            if (pushed.Contains(o)) continue;
                            pushed.Add(o);
                            b.ApplyStatus(o, "stun", new StatusOpts { duration = sBrush, source = unit });
                        }
                    KitShared3.FxAt(b, "push", unit, M("skill", "forcer_2", "n", (double)victims.Count));
                    return null;
                },
            };
            var kit = M(
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (c.target.s.massLevel >= N(G(t0, "value"), 3))
                            c.dmg.defIgnoreFlat += N(G(t0, "def_penetrate_fixed"));
                    });
                })));
            if (N(G(tb, "value")) > 0)
                kit["install"] = (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        bool initial = Json.Truthy(G(c, "initial"));
                        if (!ReferenceEquals(G(c, "unit"), unit) || initial || unit.ground) return;
                        double n = unit.@base["cost"] * N(G(tb, "value"));
                        battle.AddDp(unit.ownerId, n);
                        KitShared3.FxAt(battle, "dp", unit, M("n", n));
                    }, 0, unit);
                });
            return kit;
        }

        // =============================================================================================================
        // 3_08 薄绿
        static Dictionary<string, object> Mint(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var tb = TB3(d);
            var tList = LA(d, "talents");
            var tGrid = (tList != null && tList.Count > 0 ? KitShared3.CopyGrid(G(tList[0], "rangeGrid")) : null)
                        ?? KitShared.L(KitShared.L(1.0, 0.0), KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0),
                            KitShared.L(0.0, 1.0), KitShared.L(-1.0, 0.0));
            double pullForce = N(G(bb, "attack@force"), N(G(bb, "force"), 0));
            double endScale = N(G(bb, "atk_scale"), 0);
            double keepDef = N(G(tb, "soil_e_002[buff].def"), 0), keepRes = N(G(tb, "soil_e_002[buff].magic_resistance"), 0);

            object GuardOn(SkillCtx ctx)
            {
                var b = (Battle)ctx.battle;
                var unit = ctx.unit;
                if (keepDef != 0 || keepRes != 0)
                    b.AddBuff(unit, M("key", "trait:mint_keep", "mods", Mods("defPct", keepDef, "resFlat", keepRes)));
                b.AddBuff(unit, M("key", "talent:mint_taunt", "mods", Mods("taunt", N(G(t0, "taunt_level"), -1))));
                if (unit.mem.TryGetValue("mintAura", out var av) && av is AuraState st) st.Update();
                return null;
            }

            object GuardOff(SkillCtx ctx)
            {
                var b = (Battle)ctx.battle;
                b.RemoveBuff(ctx.unit, "trait:mint_keep");
                b.RemoveBuff(ctx.unit, "talent:mint_taunt");
                if (ctx.unit.mem.TryGetValue("mintAura", out var av) && av is AuraState st) st.Update();
                return null;
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                attack = M("atkScale", N(G(bb, "attack@atk_scale"), 1),
                    "onHit", (Func<SkillHitCtx, object>)(c =>
                    {
                        if (c.target == null || !c.target.alive || c.target.side != "enemy") return null;
                        var b = (Battle)c.battle;
                        if (b.Push(c.target, pullForce, M("from", c.unit, "inward", true)) > 0)
                            KitShared3.FxAt(b, "pull", c.target, M("src", (double)c.unit.id));
                        return null;
                    })),
                onStart = GuardOn,
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    if (ctx.reason != "death" && ctx.unit.alive && endScale > 0)
                    {
                        foreach (var e in KitShared3.EnemiesOn(b, ctx.unit, ctx.unit.rangeKeys))
                            b.DealDamage(ctx.unit, e, KitShared.Dmg(ctx.unit.s.atk * endScale, "arts", true, true, "skill", "burst"));
                        KitShared3.FxAt(b, "aoe", ctx.unit, M("radius", 2.0, "dmgType", "arts", "skill", "mint_2"));
                    }
                    GuardOff(ctx);
                    return null;
                },
            };
            return M(
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_mint_1", s =>
                    {
                        var grid = KitShared3.CopyGrid(G(s, "rangeGrid"));
                        var spec = new SkillSpec
                        {
                            kind = "duration",
                            attack = M("atkScale", N(G(O(s, "bb"), "attack@atk_scale"), N(G(O(s, "bb"), "atk_scale"), 1))),
                            onStart = GuardOn, onEnd = GuardOff,
                        };
                        if (grid != null) spec.targeting = new TargetingSpec { rangeGrid = grid };
                        return spec;
                    })),
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    SetMem(unit, "mintAura", KitShared3.Aura(battle, unit, new KitShared3.AuraOpts
                    {
                        key = "talent:mint_geo", side = "ally", tiles = () => KitShared3.GridKeys(tGrid, unit),
                        active = () => !(unit.skill != null && unit.skill.active), mods = Mods("defPct", N(G(t0, "def"))),
                    }));
                })));
        }

        // =============================================================================================================
        // 3_09 海霓
        static bool IsNormalEnemy(Unit e)
            => !e.isBoss && (Convert.ToString(G(e.def, "rank") ?? "NORMAL", System.Globalization.CultureInfo.InvariantCulture) ?? "NORMAL")
                .ToUpperInvariant() == "NORMAL";

        static Dictionary<string, object> Haini(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            double slow = N(G(bb, "attack@move_speed"), 0);
            double up = N(G(bb, "attack@talent_up"), 0), upMax = N(G(bb, "attack@max_talent_up"), 1);
            int mt = (int)Math.Floor(N(G(bb, "attack@max_target"), 1));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    SetMem(unit, "hainiMul", 1.0);
                    if (!(unit.mem.TryGetValue("hainiSlow", out var sv) && sv is AuraState))
                    {
                        SetMem(unit, "hainiSlow", KitShared3.Aura(b, unit, new KitShared3.AuraOpts
                        {
                            key = "skill:haini_slow", side = "enemy", interval = 0,
                            tiles = () => unit.rangeKeySet, filter = IsNormalEnemy,
                            mods = Mods("moveMul", Math.Max(0, 1 + slow)),
                        }));
                    }
                    if (unit.mem.TryGetValue("hainiSlow", out var sv2) && sv2 is AuraState st) st.Update();
                    return null;
                },
                onTick = ctx =>
                {
                    if (ctx.unit.mem.TryGetValue("hainiSlow", out var sv) && sv is AuraState st) st.Update();
                    return null;
                },
                onEnd = ctx =>
                {
                    if (ctx.unit.mem.TryGetValue("hainiSlow", out var sv) && sv is AuraState st) st.Clear();
                    SetMem(ctx.unit, "hainiMul", 1.0);
                    return null;
                },
            };
            if (mt > 1) skill.targeting = new TargetingSpec { maxTargets = mt };
            return M(
                "skill", skill,
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_haini_1", s => new SkillSpec
                    {
                        kind = KitShared3.InstantKindOf(s),
                        targeting = new TargetingSpec { maxTargets = Math.Max(1, Math.Floor(N(G(O(s, "bb"), "max_target"), 1))) },
                        attack = M("atkScale", N(G(O(s, "bb"), "atk_scale"), 1)),
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    SetMem(unit, "hainiMul", 1.0);
                    KitShared3.Aura(battle, unit, new KitShared3.AuraOpts
                    {
                        key = "talent:haini_fragile", side = "enemy", tiles = () => unit.rangeKeySet, filter = IsNormalEnemy,
                        mods = (Func<Unit, Dictionary<string, object>>)(_ => Mods("dmgTakenMul", 1 + (N(G(t0, "damage_scale"), 1) - 1) * MemN(unit, "hainiMul", 1))),
                    });
                    battle.On("kill", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var v = G(c, "victim") as Unit;
                        if (unit.skill == null || !unit.skill.active || !Alive3(unit) || v == null || v.side != "enemy") return;
                        if (!IsNormalEnemy(v)) return;
                        if (unit.rangeKeySet == null || !KitShared3.OnTiles(v, unit.rangeKeySet)) return;
                        SetMem(unit, "hainiMul", Math.Min(upMax, MemN(unit, "hainiMul", 1) + up));
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 3_10 松果
        static Dictionary<string, object> Pinecn(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            string sel = KitShared3.SelectedId(chess, d);
            var rxStep = new Regex(@"\[[a-z]\]\.atk$", RegexOptions.Compiled);
            var steps = new List<double>();
            foreach (var k in bb.Keys.Where(k => rxStep.IsMatch(k)).OrderBy(k => k, StringComparer.Ordinal))
                steps.Add(N(G(bb, k)));
            if (steps.Count == 0) steps.Add(N(G(bb, "atk")));
            var skillGrid = KitShared3.CopyGrid(G(G(d, "skill"), "rangeGrid"));
            var skill = new SkillSpec
            {
                kind = "duration",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double uses = MemN(unit, "pinecnS2Uses");
                    SetMem(unit, "pinecnS2Uses", uses + 1);
                    double atk = steps[(int)Math.Min(steps.Count - 1, uses)];
                    b.AddBuff(unit, M("key", "skill:pinecn_atk", "mods", Mods("atkPct", atk)));
                    return null;
                },
                onEnd = ctx => { ((Battle)ctx.battle).RemoveBuff(ctx.unit, "skill:pinecn_atk"); return null; },
            };
            var kit = M(
                "skill", skill,
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_pinecn_1", s => new SkillSpec
                    {
                        kind = KitShared3.InstantKindOf(s),
                        attack = M("atkScale", N(G(O(s, "bb"), "atk_scale"), 1), "tags", KitShared.Tags("skill", "pinecnSpike")),
                        onStart = ctx => { ((Battle)ctx.battle).ForceAttack(ctx.unit); return null; },
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit)) return;
                        SetMem(unit, "pinecnS2Uses", 0.0);
                        battle.AddBuff(unit, M("key", "talent:pinecn_power", "duration", N(G(t0, "duration"), 60),
                            "mods", Mods("spRecoveryFlat", N(G(t0, "sp_recovery_per_sec")))));
                    }, 0, unit);
                })));
            if (sel == "skchr_pinecn_1")
            {
                double pen = N(G(bb, "def_penetrate_fixed"), 0);
                kit["install"] = (Action<Battle, Unit>)((battle, unit) => battle.On("hit", (ctx, _) =>
                {
                    var c = (HitCtx)ctx;
                    if (ReferenceEquals(c.source, unit) && pen > 0 && c.dmg != null
                        && c.dmg.tags != null && c.dmg.tags.Contains("pinecnSpike"))
                        c.dmg.defIgnoreFlat += pen;
                }, 0, unit));
            }
            if (skillGrid != null)
            {
                skill.targeting = new TargetingSpec { rangeGrid = skillGrid };
                skill.trigger = new TriggerSpec { rule = "CUSTOM_RANGE", grid = skillGrid };
            }
            return kit;
        }

        // =============================================================================================================
        // 3_11 雪猎
        static Dictionary<string, object> Snhunt(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var d = D3(chess, def);
            var t0 = BB3(d, 0);
            var tb = TB3(d);
            string sel = KitShared3.SelectedId(chess, d);
            const string S2 = "skchr_snhunt_2";
            double s1 = N(G(bb, "atk_scale_1"), 1), s2 = N(G(bb, "atk_scale_2"), s1);
            double charges = Math.Max(1, Math.Floor(N(G(G(d, "skill"), "maxCharges"), N(G(bb, "ct"), 1))));
            double shots = KitShared3.TextCount(G(G(d, "skill"), "description"), new Regex(@"(\d+|[一二两三四五])连击"), 2, "combo");
            bool Still(Unit e) => e.blockedBy != null
                || (e.s.flags.TryGetValue("stun", out var st) && st)
                || (e.s.flags.TryGetValue("noMove", out var nm) && nm)
                || !e.moving;
            double extra = N(G(tb, "extra_add"), 0);
            var skill = new SkillSpec
            {
                kind = charges > 1 ? "charges" : "instant",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var t = KitShared3.EnemiesOn(b, unit, unit.rangeKeys, 1, unit.profile).FirstOrDefault();
                    SetMem(unit, "snTarget", t);
                    if (t == null) return null;
                    b.AddProjectile(new Projectile
                    {
                        fromUnit = unit, target = t, speed = 16, visual = "arrow", source = unit,
                        onHit = c =>
                        {
                            if (c.target == null || !c.target.alive) return;
                            double sc = Still(c.target) ? s2 : s1;
                            for (int i = 0; i < shots && c.target.alive; i++) // loop-cap: textCount combo
                                b.DealDamage(unit, c.target, KitShared.Dmg(unit.s.atk * sc, "phys", true, true, "skill", "snhunt"));
                        },
                    });
                    KitShared3.FxAt(b, "volley", unit, M("target", (double)t.id, "skill", "snhunt_2"));
                    return null;
                },
            };
            return M(
                "skill", skill,
                "skills", KitShared3.AltSkills(chess, d, bb,
                    ("skchr_snhunt_1", s => new SkillSpec
                    {
                        kind = KitShared3.InstantKindOf(s),
                        attack = M("atkScale", N(G(O(s, "bb"), "atk_scale"), 1)),
                    })),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("skillStart", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit)) return;
                        Unit t;
                        if (sel == S2 || sel == null) t = unit.mem.TryGetValue("snTarget", out var sv) ? sv as Unit : null;
                        else t = KitShared3.EnemiesOn(battle, unit, unit.rangeKeys, 1, unit.profile).FirstOrDefault();
                        if (t == null || !t.alive) return;
                        battle.DealDamage(unit, t, KitShared.Dmg(unit.s.atk * N(G(t0, "atk_scale"), 1), "phys", true, true, "talent", "cloudbeast"));
                        if (t.alive) battle.ApplyStatus(t, "cold", new StatusOpts { duration = N(G(t0, "cold"), 3), source = unit });
                        KitShared3.FxAt(battle, "strike", t, M("src", (double)unit.id, "talent", "snhunt_beast"));
                    }, 0, unit);
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sel == S2 || sel == null)
                        battle.On("tick", (_, __) =>
                        {
                            var sk = unit.skill;
                            double ammo = unit.trait.TryGetValue("ammo", out var av) ? N(av, 1) : 1;
                            if (!Alive3(unit) || !unit.canAct || sk == null || !sk.ready || sk.opCooling) return;
                            if (unit.s.flags.TryGetValue("silence", out var sil) && sil) return;
                            if (ammo > 0) return;
                            var keys = unit.baseRangeKeys ?? unit.rangeKeys;
                            if (battle.EnemiesInKeys(keys, unit, unit.profile).Count > 0) sk.Activate("DEFAULT");
                        }, 0, unit);
                    if (extra > 0)
                        battle.On("tick", (_, __) =>
                        {
                            double a = unit.trait.TryGetValue("ammo", out var av) ? N(av) : 0;
                            if (MemN(unit, "prevAmmo") == 0 && a == 1)
                                unit.trait["ammo"] = Math.Min(Math.Max(1, unit.profile.ammoMax ?? 8), a + extra);
                            SetMem(unit, "prevAmmo", unit.trait.TryGetValue("ammo", out var nv) ? N(nv) : 0);
                        }, 0, unit);
                }));
        }
    }
}
