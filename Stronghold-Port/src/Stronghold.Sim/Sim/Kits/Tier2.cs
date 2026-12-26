// Stronghold.Sim / Kits/Tier2.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_2_*.js —— tier-2 的 19 个棋子（2_19 复用 1_16 的 TinmanKit）。
// helper 见 KitShared.cs（shared/tier1.js）与本文件末尾的 onDefaultSkill（shared/tier2.js）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static double JsRound(double v) => Math.Floor(v + 0.5);

        /// <summary>shared/tier2.js onDefaultSkill：记录没有技能选择时算默认。</summary>
        public static bool OnDefaultSkill(Dictionary<string, object> chess)
        {
            Dictionary<string, object> d = null;
            var list = KitShared.ListOf(chess, "skills");
            if (list != null)
                foreach (var s in list)
                    if (s is Dictionary<string, object> sd && Json.Truthy(G(sd, "isDefault"))) { d = sd; break; }
            var cur = O(chess, "skill");
            return d == null || cur == null || Equals(G(d, "skillId"), G(cur, "skillId"));
        }

        /// <summary>元素槽最满的一条（含侵蚀）。</summary>
        static double ElemLoad(Unit a)
            => Math.Max(Math.Max(a.elem["burn"], a.elem["neural"]),
                Math.Max(Math.Max(a.elem["necrosis"], a.elem["apoptosis"]), a.elem["erosion"]));

        // =============================================================================================================
        // 2_01 送葬人
        static Dictionary<string, object> Excu(Dictionary<string, object> bb, Dictionary<string, object> chess)
            => M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("batPct", KitShared.BatMod(G(bb, "base_attack_time"), chess)),
                    attack = M("hits", 2.0),
                },
                "skills", M("skchr_excu_1", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(bb, "atk"))),
                    attack = M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) =>
                        N(u.profile != null ? u.profile.frontScale : null, 1.5))),
                }),
                "talents", KitShared.L(Talent((battle, unit) => KitShared.StatBuff(battle, unit, "talent:excu",
                    new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["defIgnoreFlat"] = N(G(KitShared.TalentBb(chess, 0), "def_penetrate_fixed")),
                    }))));

        // =============================================================================================================
        // 2_02 赫默
        static Dictionary<string, object> Silent(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            string tokId = (G(G(chess, "skill"), "overrideTokenKey") as string);
            if (tokId == null)
            {
                var toks = LA(chess, "tokens");
                if (toks != null && toks.Count > 0 && toks[0] is string t0) tokId = t0;
            }
            if (tokId == null) tokId = "token_10000_silent_healrb";
            double cnt = Math.Max(1, Math.Floor(N(G(bb, "cnt"), 1)));
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            var skill = new SkillSpec
            {
                kind = "instant",
                heal = true,
                trigger = new TriggerSpec { rule = "SP_FULL" },
                onStart = ctx => { SkillSummons.ReleaseSkillSummon((Battle)ctx.battle, ctx.unit, tokId, cnt); return null; },
            };
            return M(
                "skill", skill,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    string skId = G(G(unit.def, "skill"), "id") as string;
                    if (skId != "skchr_silent_2") return;
                    battle.On("tick", (_, __) =>
                    {
                        if (!unit.alive || !unit.deployed) return;
                        var stock = unit.mem.TryGetValue("summonStock", out var sv) ? sv as Dictionary<string, double> : null;
                        double have = stock != null && stock.TryGetValue(tokId, out var hv) ? hv : 0;
                        if (!(have >= cnt)) return;
                        battle.AddBuff(unit, M("key", "silent:stockFull", "duration", 2 * battle.dt,
                            "refresh", "extend", "flags", M("noSp", true)));
                    }, 0, unit);
                }),
                "skills", M("skcom_heal_up[3]", new SkillSpec
                {
                    kind = "duration", heal = true, mods = Mods("atkPct", N(G(bb, "atk"))),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double v = N(G(t, "attack_speed"));
                    if (v != 0)
                        KitShared.InstallAura(battle, unit, "talent:silent",
                            a => a.kind == "op" && (G(a.def, "profession") as string) == "MEDIC",
                            _ => Mods("aspd", v), v);
                    if (N(G(tb, "heal_scale"), 1) != 1)
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.target != null && c.target.ground)
                                c.amount *= N(G(tb, "heal_scale"), 1);
                        }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 2_03 崖心
        static Dictionary<string, object> Slchan(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            double force = N(G(bb, "force"), 1);
            var skill = new SkillSpec
            {
                kind = "instant",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var foes = KitShared.EnemiesInGrid(b, ctx.unit, G(G(def, "skill"), "rangeGrid"),
                        (int)Math.Max(1, Math.Floor(N(G(bb, "max_target"), 1))));
                    foreach (var e in foes)
                    {
                        double sx = e.x, sy = e.y;
                        double moved = b.PullToFront(e, ctx.unit, force);
                        b.Fx("pull", M("x", e.x, "y", e.y, "id", (double)e.id, "fromX", sx, "fromY", sy));
                        if (moved > 0 && N(G(tb, "value")) > 0)
                        {
                            var dmg = KitShared.Dmg(N(G(tb, "value")) * moved / Math.Max(0.01, N(G(tb, "dist"), 1)),
                                "arts", true, false, "drag");
                            b.DealDamage(ctx.unit, e, dmg);
                        }
                        if (!e.alive) continue;
                        b.DealDamage(ctx.unit, e, KitShared.Dmg(ctx.unit.s.atk * N(G(bb, "atk_scale")), "true", true, false, "skill"));
                        if (e.alive) b.ApplyStatus(e, "stun", new StatusOpts { duration = N(G(bb, "stun")), source = ctx.unit });
                    }
                    return null;
                },
            };
            return M(
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (N(G(t, "atk")) != 0 || N(G(t, "def")) != 0)
                        KitShared.ToggleBuff(battle, unit, "slchan:hunter", () => unit.blocking.Count == 0,
                            () => Mods("atkPct", N(G(t, "atk")), "defPct", N(G(t, "def"))));
                })));
        }

        // =============================================================================================================
        // 2_04 小满
        static Dictionary<string, object> Grabds(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            int n = (int)Math.Max(1, Math.Floor(N(G(bb, "max_target"), 1)));
            double sleep = N(G(bb, "sleep"));
            var trait = M(
                "onHitStatus", null,
                "canAttack", (Func<IAiBattle, Unit, bool>)((battle, u) =>
                    !(u.skill != null && u.skill.active && battle.time < MemN(u, "grainQuietUntil", -1))),
                "afterHit", (Func<IAiBattle, Unit, Unit, AfterHitCtx, object>)((battle, u, target, _) =>
                {
                    if (target == null || !target.alive || target.side != "enemy") return null;
                    bool beast = (LA(target.def, "tags") ?? new List<object>()).Contains("infection");
                    battle.ApplyStatus(target, "sluggish", new StatusOpts
                    {
                        duration = N(G(tb, "sluggish"), 0.8) + (beast ? N(G(t, "sluggish_addition")) : 0),
                        source = u,
                    });
                    return null;
                }));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("aspd", N(G(bb, "attack_speed"))),
                targeting = new TargetingSpec { maxTargets = n, rangeGrid = G(G(def, "skill"), "rangeGrid") },
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    SetMem(ctx.unit, "grainQuietUntil", b.time + sleep);
                    foreach (var e in KitShared.EnemiesInGrid(b, ctx.unit, G(G(def, "skill"), "rangeGrid"), n))
                        if (b.ApplyStatus(e, "sleep", new StatusOpts { duration = sleep, source = ctx.unit }))
                            b.Fx("sleep", M("x", e.x, "y", e.y, "id", (double)e.id));
                    return null;
                },
            };
            return M(
                "trait", trait,
                "skill", skill,
                "skills", M("skchr_grabds_1", new SkillSpec
                {
                    kind = KitShared.InstantKind(def),
                    attack = M("atkScale", N(G(bb, "atk_scale"), 1), "dmgType", "arts"),
                    mods = Mods("maxTargets", 1.0),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.StatBuff(battle, unit, "talent:grabds", new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["aspd"] = N(G(t, "attack_speed")),
                    });
                    KitShared.SpTimeBonus(battle, unit, N(G(KitShared.ModuleBb(chess), "sp_recovery_per_sec")),
                        () => KitShared.EnemyInRange(battle, unit));
                })));
        }

        // =============================================================================================================
        // 2_05 哈洛德
        static Dictionary<string, object> Harold(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            bool s2 = OnDefaultSkill(chess);
            double half = Constants.ELEMENT_GAUGE_MAX / 2;
            double ts = N(G(bb, "trait_scale"), 1);
            var skill = new SkillSpec
            {
                kind = "duration",
                heal = true,
                mods = Mods("aspd", N(G(bb, "attack_speed"))),
                onHit = ctx =>
                {
                    var u = ctx.unit;
                    var set = u.mem.TryGetValue("haroldHalf", out var hv) ? hv as HashSet<int> : null;
                    if (ctx.target == null || set == null || !set.Contains(ctx.target.id) || !(ts > 1)) return null;
                    double ratio = u.profile != null && u.profile.heal != null ? u.profile.heal.elementHealRatio : 0;
                    ((Battle)ctx.battle).ReduceElement(ctx.target, u.s.atk * ratio * (ts - 1));
                    return null;
                },
            };
            return M(
                "skill", skill,
                "skills", M("skcom_heal_up[3]", new SkillSpec
                {
                    kind = "duration", heal = true, mods = Mods("atkPct", N(G(bb, "atk"))),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (s2)
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            var cands = battle.InjuredAlliesInKeys(unit.rangeKeys, unit, true);
                            cands = cands.OrderByDescending(ElemLoad)
                                .ThenBy(a => a.hpRatio).ThenBy(a => a.deploySeq).ToList();
                            if (cands.Count > 0) c.targets = cands.Take(Math.Max(1, c.targets.Count)).ToList();
                            SetMem(unit, "haroldHalf", new HashSet<int>(c.targets.Where(a => ElemLoad(a) > half).Select(a => a.id)));
                        }, 0, unit);
                    double r = Math.Max(0, Math.Min(1, N(G(t, "ep_damage_resistance"))));
                    if (r > 0)
                        battle.On("elementHit", (ctx, _) =>
                        {
                            var c = (ElementHitCtx)ctx;
                            var a = c.target; var d = c.dmg;
                            if (!KitShared.Up(unit) || a == null || a.side != "ally" || d == null || d.type != "element") return;
                            if (!(ElemLoad(a) > half)) return;
                            var keys = unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>());
                            if (!keys.Contains(a.tileR * Constants.COLS + a.tileC)) return;
                            double prev = KitShared.ExtraNum(d, "haroldCut");
                            if (r <= prev) return;
                            d.mul *= (1 - r) / (1 - prev);
                            KitShared.SetExtra(d, "haroldCut", r);
                        }, 20, unit);
                })));
        }

        // =============================================================================================================
        // 2_06 莎草
        static Dictionary<string, object> Papyrs(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            double sc = N(G(t, "attack@scale")), sd = N(G(t, "attack@shield_duration"), 8), boost = N(G(bb, "shield_scale_skill"), 1);
            int extra = (int)Math.Max(0, Math.Floor(N(G(bb, "attack@chain.extra_value"))));

            Unit LockOf(Battle battle, Unit unit) => KitShared.AlliesInGridOf(battle, unit)
                .Where(a => !ReferenceEquals(a, unit) && !(a.s.flags.TryGetValue("noHeal", out var nh) && nh)
                            && !(a.profile != null && a.profile.noHeal))
                .OrderByDescending(a => a.s.maxHp).ThenBy(a => a.deploySeq).FirstOrDefault();

            void Release(Battle battle, Unit unit)
            {
                if (unit.mem.TryGetValue("papyrsHeal", out var h) && h is HealInfo hi)
                {
                    unit.profile.heal = hi;
                    unit.mem["papyrsHeal"] = null;
                }
                if (unit.mem.TryGetValue("papyrsHook", out var hk) && hk is Hook hook) battle.Off(hook);
                unit.mem["papyrsHook"] = null;
                unit.mem["papyrsLock"] = null;
                unit.mem["papyrsAbort"] = false;
            }

            var skill = new SkillSpec
            {
                kind = KitShared.InstantKind(def),
                heal = true,
                attack = M("healScale", N(G(bb, "heal_scale"), 1)),
            };
            var s2 = new SkillSpec
            {
                kind = "duration",
                heal = true,
                mods = Mods("atkPct", N(G(bb, "atk")), "batPct", KitShared.BatMod(G(bb, "base_attack_time"), chess)),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var skillRt = ctx.skill;
                    Release(b, unit);
                    var lockUnit = LockOf(b, unit);
                    if (lockUnit == null) { SetMem(unit, "papyrsAbort", true); return null; }
                    SetMem(unit, "papyrsLock", lockUnit);
                    var h = unit.profile.heal;
                    if (h != null && extra > 0)
                    {
                        SetMem(unit, "papyrsHeal", h);
                        unit.profile.heal = new HealInfo
                        {
                            mode = h.mode,
                            count = Math.Max(1, h.count.HasValue && h.count.Value != 0 ? h.count.Value : 3) + extra,
                            falloff = h.falloff, hpAtMost = h.hpAtMost, elementHealRatio = h.elementHealRatio,
                            farMul = h.farMul, nearDist = h.nearDist,
                        };
                    }
                    SetMem(unit, "papyrsHook", b.On("beforeAttack", (hctx, _) =>
                    {
                        var c = (BeforeAttackCtx)hctx;
                        if (!ReferenceEquals(c.attacker, unit) || !skillRt.active) return;
                        if (unit.mem.TryGetValue("papyrsLock", out var lv) && lv is Unit L
                            && KitShared.Up(L) && unit.rangeKeySet != null
                            && Body.BodyInRange((IBodyUnit)L, unit.rangeKeySet))
                            c.targets = new List<Unit> { L };
                    }, 10, unit));
                    b.Fx("buff", M("x", lockUnit.x, "y", lockUnit.y, "id", (double)lockUnit.id, "kind", "lock"));
                    return null;
                },
                onTick = ctx =>
                {
                    var unit = ctx.unit;
                    if (unit.mem.TryGetValue("papyrsAbort", out var av) && Json.Truthy(av))
                    {
                        SetMem(unit, "papyrsAbort", false);
                        ctx.skill.End("noTarget");
                        ctx.skill.AddCharge(1);
                        return null;
                    }
                    var L = unit.mem.TryGetValue("papyrsLock", out var lv) ? lv as Unit : null;
                    if (L == null || !KitShared.Up(L)) ctx.skill.End("target");
                    return null;
                },
                onEnd = ctx => { Release((Battle)ctx.battle, ctx.unit); return null; },
            };
            return M(
                "skill", skill,
                "skills", M("skchr_papyrs_2", s2),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    var sk = unit.skill;
                    if (sk != null && sk.id == "skchr_papyrs_2" && sk.activateGuard == null)
                        sk.activateGuard = () => LockOf(battle, unit) != null;
                    if (!(sc > 0)) return;
                    battle.On("heal", (ctx, _) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!ReferenceEquals(c.source, unit)) return;
                        if (ReferenceEquals(c.target, unit) && c.opts != null && c.opts.regen) return;
                        if (!(c.amount > 0)) return;
                        bool bySkill = unit.skill != null && unit.skill.active && unit.skill.pending;
                        battle.AddBuff(c.target, M("key", "papyrs:shield", "shield", unit.s.atk * sc * (bySkill ? boost : 1),
                            "duration", sd, "source", unit, "visible", true, "tags", KitShared.Tags("talent")));
                    }, -10, unit);
                })));
        }

        // =============================================================================================================
        // 2_07 幽灵鲨
        static Dictionary<string, object> Ghost(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var u = ctx.unit;
                    if (u.mem.TryGetValue("undying", out var hv) && hv is Hook old) b.Off(old);
                    SetMem(u, "undying", b.On("fatal", (fctx, _) =>
                    {
                        var f = (FatalCtx)fctx;
                        if (ReferenceEquals(f.unit, u) && u.skill != null && u.skill.active) f.prevented = true;
                    }, 10, u));
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var u = ctx.unit;
                    if (u.mem.TryGetValue("undying", out var hv) && hv is Hook old) b.Off(old);
                    u.mem["undying"] = null;
                    if (ctx.reason != "death" && u.alive && N(G(bb, "stun")) > 0)
                        b.ApplyStatus(u, "stun", new StatusOpts { duration = N(G(bb, "stun")), source = u });
                    return null;
                },
            };
            return M(
                "skill", skill,
                "skills", M(
                    "skchr_ghost_2", skill,
                    "skcom_atk_up[3]", new SkillSpec
                    {
                        kind = "duration", mods = Mods("atkPct", N(G(bb, "atk"))),
                    }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.StatBuff(battle, unit, "talent:ghost", new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["hpPct"] = N(G(t, "max_hp")),
                        ["hpRegenRatio"] = N(G(t, "hp_recovery_per_sec_by_max_hp_ratio")),
                    });
                    if (N(G(tb, "atk_scale"), 1) != 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.dmg.isAttack && c.target.blockedBy != null) c.dmg.amount *= N(G(tb, "atk_scale"), 1);
                        });
                })));
        }

        // =============================================================================================================
        // 2_08 泡泡
        static Dictionary<string, object> Bubble(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            bool s2 = OnDefaultSkill(chess);
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("defPct", N(G(bb, "def")), "taunt", N(G(bb, "taunt_level"))),
                attack = M("noAttack", true),
                // 0.4：挨打反击挂在技能作用域的 observeInjury（byEnemyDamage），不再依赖 damaged 的“攻击”判定。
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var cb = Buffs.MakeBuff(M("key", "bubble:counter", "tags", KitShared.Tags("skill")));
                    cb.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        var src = ev.source;
                        if (!s2 || !unit.alive || !KitShared.ByEnemyDamage(ev) || src == null || !src.alive) return;
                        var b2 = (Battle)bo;
                        b2.DealDamage(unit, src, Damage.MakeDamageInfo(M(
                            "amount", unit.s.def * N(G(bb, "atk_scale")), "type", "phys", "isSkill", true,
                            "canDodge", false, "ignoreSelect", true, "tags", KitShared.Tags("counter"))));
                        b2.Fx("counter", M("x", src.x, "y", src.y, "id", (double)unit.id, "target", (double)src.id));
                    });
                    b.AddBuff(unit, cb);
                    return null;
                },
                onEnd = ctx =>
                {
                    ((Battle)ctx.battle).RemoveBuff(ctx.unit, "bubble:counter");
                    return null;
                },
            };
            return M(
                "skill", skill,
                "skills", M("skcom_def_up[2]", new SkillSpec
                {
                    kind = "duration", mods = Mods("defPct", N(G(bb, "def"))),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    // 0.4：尖刺（ATK 降低）挂在常驻 observeInjury；原生 bubble_t_1 还会校验目标可选。
                    var sb = Buffs.MakeBuff(M("key", "bubble:spikeObserver", "persist", true, "allowDead", true));
                    sb.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        if (!KitShared.ByEnemyDamage(ev) || !unit.alive) return;
                        var src = ev.source;
                        if (N(G(t, "atk")) < 0 && src != null && src.alive
                            && Targeting.CanTargetEnemy(unit, src, unit.profile))
                            battle.AddBuff(src, M("key", "bubble:spike", "duration", N(G(t, "duration"), 5),
                                "mods", Mods("atkPct", N(G(t, "atk"))), "refresh", "extend", "source", unit));
                    });
                    battle.AddBuff(unit, sb);
                    if (N(G(tb, "def")) != 0)
                        KitShared.ToggleBuff(battle, unit, "bubble:guard", () => unit.blocking.Count > 0,
                            () => Mods("defPct", N(G(tb, "def"))));
                })));
        }

        // =============================================================================================================
        // 2_09 休谟斯
        sealed class HumusPeak { public string id; public double atk; public double hp = 1; }

        static Dictionary<string, object> Humus(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var peaks = new List<HumusPeak>();
            var rx = new Regex(@"\[(peak_\d+)\]\.peak_performance\.(atk|hp_ratio)$", RegexOptions.Compiled);
            foreach (var kv in bb)
            {
                var m = rx.Match(kv.Key);
                if (!m.Success) continue;
                var id = m.Groups[1].Value;
                var p = peaks.Find(x => x.id == id);
                if (p == null) { p = new HumusPeak { id = id }; peaks.Add(p); }
                if (m.Groups[2].Value == "atk") p.atk = N(kv.Value);
                else p.hp = N(kv.Value, 1);
            }
            peaks = peaks.OrderByDescending(p => p.hp).ToList();
            const string key = "humus:peak";
            object Peak(SkillCtx ctx)
            {
                var unit = ctx.unit;
                double lvl = 0;
                foreach (var p in peaks) if (unit.hpRatio > p.hp) { lvl = p.atk; break; }
                var cur = unit.FindBuff(key);
                if (Json.Num(G(cur != null ? cur.data : null, "v"), 0) == lvl) return null;
                if (lvl > 0)
                    ((Battle)ctx.battle).AddBuff(unit, M("key", key, "mods", Mods("atkPct", lvl),
                        "data", M("v", lvl), "visible", true, "tags", KitShared.Tags("skill")));
                else ((Battle)ctx.battle).RemoveBuff(unit, key);
                return null;
            }
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration", mods = Mods("blockCnt", N(G(bb, "block_cnt"))),
                    onStart = Peak, onTick = Peak,
                    onEnd = ctx => { ((Battle)ctx.battle).RemoveBuff(ctx.unit, key); return null; },
                },
                "skills", M("skchr_humus_1", new SkillSpec
                {
                    kind = "instant",
                    attack = M("atkScale", N(G(bb, "atk_scale"), 1)),
                    onAttack = ctx =>
                    {
                        if (N(G(bb, "value")) > 0 && ctx.unit.alive)
                            ((Battle)ctx.battle).Heal(ctx.unit, ctx.unit, N(G(bb, "value")), new HealOpts { self = true });
                        return null;
                    },
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double ratio = N(G(KitShared.TalentBb(chess, 0), "max_hp_ratio"));
                    if (!(ratio > 0)) return;
                    battle.On("heal", (ctx, _) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || !(c.amount > 0)) return;
                        double over = c.amount - (unit.s.maxHp - unit.hp);
                        if (!(over > 0)) return;
                        var cur = unit.FindBuff("humus:recycle");
                        double have = cur != null ? cur.shield : 0;
                        double val = Math.Min(unit.s.maxHp * ratio, have + over);
                        if (val > have + 1e-6)
                            battle.AddBuff(unit, M("key", "humus:recycle", "shield", val, "source", unit,
                                "visible", true, "tags", KitShared.Tags("talent")));
                    }, -50, unit);
                })));
        }

        // =============================================================================================================
        // 2_10 洛洛
        public const string DRONE_TAG = "rockr:drone";

        sealed class RockDrone
        {
            public Unit lockTarget;
            public double cd;
            public string key;
            public object mul;
            public double? target;
            public double? scale;
        }

        static Unit RockFirstTarget(Battle battle, Unit unit)
        {
            var prof = unit.profile;
            var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, prof);
            foreach (var e in battle.BlockedTargets(unit, prof)) if (!cands.Contains(e)) cands.Add(e);
            Targeting.SortEnemyTargets(battle, unit, cands, prof != null ? prof.priority : null);
            return cands.Count > 0 ? cands[0] : null;
        }

        static Dictionary<string, object> Rockr(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);

            void EndOverload(Battle battle, Unit unit)
            {
                if (unit.mem.TryGetValue("rockFunnel", out var fv) && fv is FunnelSpec f)
                {
                    unit.profile.funnel = f;
                    unit.mem["rockFunnel"] = null;
                }
                battle.RemoveBuff(unit, "rockr:overload");
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("aspd", N(G(bb, "attack_speed"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    SetMem(unit, "rockOverAt", b.time + ctx.skill.duration / 2);
                    SetMem(unit, "rockOver", false);
                    string key = unit.profile.funnelMul != null ? "funnelMul" : "dmgMul";
                    object mul = key == "funnelMul" ? (object)unit.profile.funnelMul : unit.profile.dmgMul;
                    if (key == "funnelMul") unit.profile.funnelMul = null;
                    else unit.profile.dmgMul = null;
                    var lockUnit = RockFirstTarget(b, unit);
                    SetMem(unit, "rockDrone", new RockDrone
                    {
                        lockTarget = lockUnit, cd = 0, key = key, mul = mul,
                        target = KitShared.NumOrNull(unit.trait.TryGetValue("funnelTarget", out var ft) ? ft : null),
                        scale = KitShared.NumOrNull(unit.trait.TryGetValue("funnelScale", out var fs) ? fs : null),
                    });
                    SetMem(unit, "rockLock", lockUnit);
                    return null;
                },
                onTick = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    bool over = unit.mem.TryGetValue("rockOver", out var ov) && Json.Truthy(ov);
                    if (!over && b.time + 1e-9 >= MemN(unit, "rockOverAt", 0))
                    {
                        SetMem(unit, "rockOver", true);
                        var f = unit.profile.funnel;
                        if (f != null)
                        {
                            SetMem(unit, "rockFunnel", f);
                            unit.profile.funnel = new FunnelSpec { init = f.init, delta = f.delta, max = f.max * N(G(bb, "scale"), 1) };
                        }
                        b.AddBuff(unit, M("key", "rockr:overload", "mods", Mods("atkPct", N(G(bb, "atk"))),
                            "visible", true, "tags", KitShared.Tags("skill")));
                        b.Fx("overload", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                    }
                    var d = unit.mem.TryGetValue("rockDrone", out var dv) ? dv as RockDrone : null;
                    if (d == null || !unit.alive || unit.skill == null || !unit.skill.active) return null;
                    d.cd = Math.Max(0, d.cd - ctx.dt);
                    if (d.lockTarget != null && !Targeting.CanTargetEnemy(unit, d.lockTarget, unit.profile)) d.lockTarget = null;
                    if (d.lockTarget == null) d.lockTarget = RockFirstTarget(b, unit);
                    SetMem(unit, "rockLock", d.lockTarget);
                    if (d.lockTarget == null || d.cd > 1e-9) return null;
                    d.cd = unit.s.interval;
                    var f2 = unit.profile.funnel;
                    if (f2 != null)
                    {
                        bool same = d.target.HasValue && d.target.Value == d.lockTarget.id;
                        d.scale = same ? Math.Min(f2.max, (d.scale ?? f2.init) + f2.delta) : f2.init;
                    }
                    d.target = d.lockTarget.id;
                    b.Fx("drone", M("x", d.lockTarget.x, "y", d.lockTarget.y, "id", (double)unit.id));
                    var dmg = KitShared.Dmg(unit.s.atk * unit.s.atkScaleMul * (d.scale ?? 0), "arts", true, true, "skill", "drone", DRONE_TAG);
                    dmg.isAttack = false;
                    b.DealDamage(unit, d.lockTarget, dmg);
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double overDur = unit.mem.TryGetValue("rockOver", out var ov) && Json.Truthy(ov)
                        ? b.time - MemN(unit, "rockOverAt", 0) : 0;
                    var d = unit.mem.TryGetValue("rockDrone", out var dv) ? dv as RockDrone : null;
                    unit.mem["rockDrone"] = null;
                    EndOverload(b, unit);
                    if (d != null)
                    {
                        unit.trait["funnelTarget"] = d.target.HasValue ? (object)d.target.Value : null;
                        unit.trait["funnelScale"] = d.scale.HasValue ? (object)d.scale.Value : null;
                        if (d.key == "funnelMul") unit.profile.funnelMul = d.mul as Func<IAiBattle, Unit, Unit, double>;
                        else unit.profile.dmgMul = d.mul;
                    }
                    SetMem(unit, "rockOver", false);
                    SetMem(unit, "rockLock", null);
                    if (overDur > 0 && ctx.reason != "death" && unit.alive)
                        b.ApplyStatus(unit, "stun", new StatusOpts { duration = overDur, source = unit });
                    return null;
                },
            };
            return M(
                "skill", skill,
                "skills", M("skcom_magic_rage[3]", new SkillSpec
                {
                    kind = "duration", mods = Mods("aspd", N(G(bb, "attack_speed"))),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double iv = N(G(t, "interval")), max = Math.Floor(N(G(t, "max_stack_cnt"))), v = N(G(t, "atk"));
                    if (!(iv > 0) || !(max > 0) || v == 0) return;
                    battle.On("tick", (_, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        double n = Math.Min(max, Math.Floor((battle.time - unit.deployedAt + 1e-9) / iv));
                        var cur = unit.FindBuff("rockr:rock");
                        if ((cur != null ? cur.stacks : 0) == n) return;
                        if (n > 0)
                            battle.AddBuff(unit, M("key", "rockr:rock", "mods", Mods("atkPct", v), "stacks", n,
                                "maxStacks", max, "tags", KitShared.Tags("talent")));
                        else battle.RemoveBuff(unit, "rockr:rock");
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 2_11 风丸
        static Dictionary<string, object> Kazema(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            string tokId = (G(G(chess, "skill"), "overrideTokenKey") as string);
            if (tokId == null)
            {
                var toks = LA(chess, "tokens");
                if (toks != null)
                    foreach (var x in toks)
                    {
                        var s = Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        if (Regex.IsMatch(s, "shadow|doll")) { tokId = s; break; }
                    }
            }
            if (tokId == null) tokId = "token_10022_kazema_shadow";
            double ds = N(G(t, "damage_scale"));

            void Origami(Battle battle, Unit src, double atk)
            {
                battle.Fx("aoe", M("x", src.x, "y", src.y, "radius", 1.5, "id", (double)src.id, "skill", "origami"));
                if (!(ds > 0)) return;
                foreach (var e in battle.enemies)
                {
                    if (!e.alive || e.hidden || (e.s.flags.TryGetValue("untargetable", out var ut) && ut)) continue;
                    if (KitShared.Cheb(src, e) > 1) continue;
                    battle.DealDamage(src, e, KitShared.Dmg(atk * ds, "arts", true, false, "talent"));
                }
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double loss = unit.hp * N(G(bb, "hp_ratio"));
                    if (loss > 0 && unit.hp - loss >= 1) b.LoseHp(unit, loss, new LoseHpOpts { source = unit });
                    var tile = KitShared.FreeTileAround(b, unit, (r, c) => b.grid.CanStand(r, c));
                    if (tile == null) return null;
                    var doll = b.SpawnToken(unit, tokId, tile[0], tile[1], new Dictionary<string, object>(StringComparer.Ordinal));
                    if (doll == null) return null;
                    SetMem(unit, "doll", doll);
                    b.Fx("summon", M("x", doll.x, "y", doll.y, "id", (double)doll.id, "token", tokId));
                    Origami(b, doll, doll.s.atk);
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var d = unit.mem.TryGetValue("doll", out var dv) ? dv as Unit : null;
                    if (d != null && d.alive) b.Retreat(d, "expired", true);
                    unit.mem["doll"] = null;
                    return null;
                },
            };
            return M(
                "trait", M("dollHitsFly", true),
                "skill", skill,
                "skills", M("skchr_kazema_1", new SkillSpec
                {
                    kind = "instant",
                    attack = M("atkScale", N(G(bb, "atk_scale"), 1)),
                    onAttack = ctx =>
                    {
                        double loss = ctx.unit.s.maxHp * N(G(bb, "hp_ratio"));
                        if (loss > 0 && ctx.unit.alive)
                            ((Battle)ctx.battle).LoseHp(ctx.unit, loss, new LoseHpOpts { source = ctx.unit });
                        return null;
                    },
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double bonus = N(G(tb, "atk"));
                    battle.On("tick", (_, __) =>
                    {
                        bool sub = KitShared.Up(unit) && unit.FindBuff("trait:substitute") != null;
                        bool was = unit.mem.TryGetValue("kzSub", out var kv) && Json.Truthy(kv);
                        if (sub && !was)
                        {
                            SetMem(unit, "kzSub", true);
                            var stats = O(battle.TokenDef(tokId, unit), "stats");
                            var mods = new Dictionary<string, object>(StringComparer.Ordinal);
                            if (N(G(stats, "atk")) > 0) mods["atkFlat"] = N(G(stats, "atk")) - unit.@base["atk"];
                            if (stats != null && KitShared.NumOrNull(G(stats, "def")).HasValue)
                                mods["defFlat"] = KitShared.NumOrNull(G(stats, "def")).Value - unit.@base["def"];
                            if (bonus > 0) mods["atkPct"] = bonus;
                            battle.AddBuff(unit, M("key", "kazema:doll", "mods", mods, "tags", KitShared.Tags("trait")));
                            Origami(battle, unit, unit.s.atk);
                        }
                        else if (!sub && was)
                        {
                            SetMem(unit, "kzSub", false);
                            battle.RemoveBuff(unit, "kazema:doll");
                        }
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 2_12 砾
        const double GRAVEL_HITS = 2;
        const double GRAVEL_HIT_DMG_MUL = 0.5;

        static Dictionary<string, object> Gravel(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var skill = new SkillSpec
            {
                kind = "duration",
                activateOnDeploy = true,
                duration = N(G(bb, "duration"), 10),
                spCost = 0.0,
                spType = "none",
                trigger = "NEVER",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double total = unit.s.maxHp * N(G(bb, "hp_ratio"));
                    double dur = N(G(bb, "duration"), 10);
                    if (!(total > 0) || !(dur > 0)) return null;
                    int k = 0;
                    b.AddBuff(unit, M(
                        "key", "gravel:rats", "shield", total, "duration", dur, "interval", 1, "visible", true,
                        "tags", KitShared.Tags("skill"),
                        "onTick", (BuffHook)((buff, bobj, u) =>
                        {
                            double prev = Math.Max(0, dur - k) / dur;
                            k++;
                            double next = Math.Max(0, dur - k) / dur;
                            if (prev > 0 && buff.shield > 0) { buff.shield *= next / prev; u.MarkDirty(); }
                        })));
                    b.Fx("shield", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                    return null;
                },
                onEnd = ctx => { ((Battle)ctx.battle).RemoveBuff(ctx.unit, "gravel:rats"); return null; },
            };
            return M(
                "trait", M("hits", GRAVEL_HITS, "hitDmgMul", GRAVEL_HIT_DMG_MUL),
                "skill", skill,
                "skills", M(
                    "skchr_gravel_2", skill,
                    "skchr_gravel_1", new SkillSpec
                {
                    kind = "duration",
                    activateOnDeploy = true,
                    duration = N(G(bb, "duration")),
                    spCost = 0.0,
                    spType = "none",
                    trigger = "NEVER",
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double v = N(G(bb, "def")), dur = N(G(bb, "duration"));
                        if (!(v > 0) || !(dur > 0)) return null;
                        int k = 0;
                        b.AddBuff(unit, M(
                            "key", "gravel:shadow", "duration", dur, "mods", Mods("defPct", v), "interval", 1,
                            "visible", true, "tags", KitShared.Tags("skill"),
                            "onTick", (BuffHook)((buff, bobj, u) =>
                            {
                                k++;
                                buff.mods = new Dictionary<string, double>(StringComparer.Ordinal)
                                {
                                    ["defPct"] = v * Math.Max(0, dur - k) / dur,
                                };
                                u.MarkDirty();
                            })));
                        b.Fx("buff", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "kind", "def"));
                        return null;
                    },
                    onEnd = ctx => { ((Battle)ctx.battle).RemoveBuff(ctx.unit, "gravel:shadow"); return null; },
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double c = N(G(t, "cost"));
                    if (c != 0) unit.@base["cost"] = Math.Max(0, unit.@base["cost"] + c);
                    double d = N(G(t, "def"));
                    var lim = G(t, "cond.cost");
                    if (d != 0 && lim != null)
                        KitShared.InstallAura(battle, unit, "talent:gravel",
                            a => N(G(G(a.def, "stats"), "cost"), double.PositiveInfinity) <= N(lim),
                            _ => Mods("defPct", d), d);
                })));
        }

        // =============================================================================================================
        // 2_13 蒂比
        static Dictionary<string, object> Tippi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            bool s2 = OnDefaultSkill(chess);
            var flags = M("blockFly", true, "liftoff", true);

            object TakeOff(SkillCtx ctx)
            {
                ((Battle)ctx.battle).ReleaseBlocked(ctx.unit);
                ((Battle)ctx.battle).Fx("takeoff", M("x", ctx.unit.x, "y", ctx.unit.y, "id", (double)ctx.unit.id));
                return null;
            }

            object Land(SkillCtx ctx)
            {
                ((Battle)ctx.battle).ReleaseBlocked(ctx.unit);
                return null;
            }

            var skill = new SkillSpec
            {
                kind = "duration",
                trigger = new TriggerSpec { rule = "CUSTOM_RANGE", grid = new List<object>() },
                mods = Mods("atkPct", N(G(bb, "atk"))),
                flags = flags,
                targeting = new TargetingSpec { rangeGrid = G(G(def, "skill"), "rangeGrid") },
                attack = M("hits", 3.0),
                onStart = TakeOff,
                onEnd = Land,
            };
            return M(
                "trait", M("blockFly", false),
                "skill", skill,
                "skills", M("skchr_tippi_1", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(bb, "atk"))),
                    flags = flags,
                    targeting = new TargetingSpec { rangeGrid = G(G(def, "skill"), "rangeGrid") },
                    onStart = TakeOff,
                    onEnd = Land,
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.RemoveBuff(unit, "trait:skywalker");
                    double st = N(G(t, "stack_time")), p = N(G(t, "prob"), 1);
                    double last = double.NegativeInfinity;
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G(c, "unit"), unit)) last = battle.time - st;
                    }, 0, unit);
                    KitShared.OnHitOn(battle, unit, c =>
                    {
                        var dmg = c.dmg;
                        if (dmg == null || dmg.cancel || !KitShared.Up(unit)) return;
                        bool dodgeable = dmg.type == "phys" || dmg.type == "arts";
                        var sk = unit.skill;
                        bool dodged = false;
                        if (s2 && sk != null && sk.ready && !sk.active && unit.canAct
                            && !(unit.s.flags.TryGetValue("silence", out var sil) && sil) && sk.Activate("TAKE_DAMAGE"))
                            dodged = dodgeable;
                        else if (dodgeable && st > 0 && battle.time - last + 1e-9 >= st && battle.rng.Chance(p)) dodged = true;
                        last = battle.time;
                        if (dodged)
                        {
                            dmg.cancel = true;
                            battle.Fx("dodge", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                        }
                    }, 5);
                })));
        }

        // =============================================================================================================
        // 2_14 调香师
        static Dictionary<string, object> Flower(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            int cnt = (int)Math.Floor(N(G(KitShared.ModuleBb(chess), "attack@max_target")));
            var kit = M(
                "skill", new SkillSpec
                {
                    kind = "duration", heal = true,
                    mods = Mods("atkPct", N(G(bb, "atk")), "aspd", N(G(bb, "attack_speed"))),
                },
                "skills", M("skcom_heal_up[2]", new SkillSpec
                {
                    kind = "duration", heal = true, mods = Mods("atkPct", N(G(bb, "atk"))),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double r = N(G(t, "atk_to_hp_recovery_ratio"));
                    if (!(r > 0)) return;
                    string key = "flower:lavender:" + unit.id;
                    battle.Every(0.25, (b, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        double v = unit.s.atk * r;
                        foreach (var a in battle.AlliesFor(unit))
                            battle.AddBuff(a, M("key", key, "duration", 0.5, "source", unit,
                                "mods", Mods("hpRegen", v), "tags", KitShared.Tags("talent")));
                    }, unit);
                })));
            kit["trait"] = cnt > 0 ? M("heal", M("mode", "multi", "count", (double)cnt)) : null;
            return kit;
        }

        // =============================================================================================================
        // 2_15 协律
        static Dictionary<string, object> Akkord(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            double rad = N(G(bb, "attack@range_radius"), 0.9), sc = N(G(bb, "attack@aoe_atk_scale"));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                onAttack = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    if (!(sc > 0)) return null;
                    foreach (var a in KitShared.AlliesInGridOf(b, ctx.unit))
                    {
                        if (ReferenceEquals(a, ctx.unit) || a.kind != "op") continue;
                        b.Fx("sonic", M("x", a.x, "y", a.y, "radius", rad, "id", (double)ctx.unit.id));
                        foreach (var e in b.FoesInRadius(a.x, a.y, rad))
                        {
                            if (e.s.flags.TryGetValue("untargetable", out var ut) && ut) continue;
                            var dmg = KitShared.Dmg(ctx.unit.s.atk * sc, "arts", true, true, "sonic");
                            dmg.isSplash = true;
                            b.DealDamage(ctx.unit, e, dmg);
                        }
                    }
                    return null;
                },
            };
            return M(
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double v = N(G(t, "atk"));
                    if (v != 0)
                        KitShared.ToggleBuff(battle, unit, "akkord:sync",
                            () => KitShared.AlliesInGridOf(battle, unit).Any(a => !ReferenceEquals(a, unit) && a.kind == "op"),
                            () => Mods("atkPct", v));
                    if (G(tb, "damage_scale") != null)
                    {
                        double mn = N(G(tb, "min_dist")), mx = N(G(tb, "max_dist"), 4), ds = N(G(tb, "damage_scale"));
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (!c.dmg.isAttack) return;
                            double d = DetMath.Hypot(c.target.x - unit.x, c.target.y - unit.y);
                            c.dmg.amount *= 1 + ds * (mx > mn ? Math.Max(0, Math.Min(1, (d - mn) / (mx - mn))) : 1);
                        });
                    }
                })));
        }

        // =============================================================================================================
        // 2_16 拉普兰德
        static Dictionary<string, object> Whitew(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            var trait = new Dictionary<string, object>(StringComparer.Ordinal);
            if (N(G(t, "duration")) > 0)
                trait["onHitStatus"] = M("key", "silence", "duration", N(G(t, "duration")));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                targeting = new TargetingSpec { maxTargets = 2 },
                attack = M("dmgType", "arts", "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, tgt) => 1)),
            };
            var kit = M(
                "trait", trait,
                "skill", skill,
                "skills", M("skchr_whitew_1", new SkillSpec
                {
                    kind = "toggle",
                    // 0.4 PRTS：日晷的「抵挡」改为物理闪避（技能 buff 自带 dodgePhys）。
                    mods = Mods("atkPct", N(G(bb, "atk")), "dodgePhys", N(G(bb, "prob"))),
                }));
            // 0.4：kit 上始终有 install（LOR-X 附加伤害）；倍率为 0 时 helper 自己跳过。
            double modArts = N(G(tb, "atk_scale_m"));
            kit["install"] = (Action<Battle, Unit>)((b, u) => KitShared.LordArtsAddition(b, u, modArts));
            return kit;
        }

        // =============================================================================================================
        // 2_17 折桠
        static Dictionary<string, object> Branch(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk")), "defPct", N(G(bb, "def"))),
                attack = M("hitAllBlocked", true),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var grid = G(G(def, "skill"), "rangeGrid");
                    var foes = grid != null
                        ? KitShared.EnemiesInGrid(b, ctx.unit, grid, 0, null, false, true)
                        : b.FoesInRadius(ctx.unit.x, ctx.unit.y, 1.5).Where(e => !e.isFlying).ToList();
                    b.Fx("aoe", M("x", ctx.unit.x, "y", ctx.unit.y, "radius", 1.5, "id", (double)ctx.unit.id, "skill", "resolve"));
                    foreach (var e in foes)
                        b.ApplyStatus(e, "tremble", new StatusOpts { duration = N(G(bb, "not_combat")), source = ctx.unit });
                    return null;
                },
            };
            return M(
                "skill", skill,
                "skills", M("skchr_branch_1", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("defPct", N(G(bb, "def"))),
                    onStart = ctx =>
                    {
                        double v = Math.Min(0.95, Math.Max(0, -N(G(bb, "one_minus_status_resistance"))));
                        if (v > 0)
                            ((Battle)ctx.battle).ApplyStatus(ctx.unit, "resist", new StatusOpts
                            {
                                duration = ctx.skill.timeLeft, value = v, source = ctx.unit,
                            });
                        return null;
                    },
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double hr = N(G(t, "hp_ratio"));
                    if (hr > 0)
                        battle.On("skillEnd", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G(c, "unit"), unit) && (G(c, "reason") as string) != "death" && unit.alive)
                                battle.Heal(unit, unit, unit.s.maxHp * hr, new HealOpts { self = true });
                        }, 0, unit);
                    if (G(tb, "damage_scale") != null)
                        KitShared.OnHitOn(battle, unit, c =>
                        {
                            if (c.source != null && ReferenceEquals(c.source.blockedBy, unit))
                                c.dmg.mul *= N(G(tb, "damage_scale"), 1);
                        });
                })));
        }

        // =============================================================================================================
        // 2_18 灰毫
        static Dictionary<string, object> Ashlok(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            return M(
                "skill", new SkillSpec { kind = "duration", mods = Mods("atkPct", N(G(bb, "atk"))) },
                "skills", M("skchr_ashlok_2", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(bb, "atk")), "batPct", KitShared.BatMod(G(bb, "base_attack_time"), chess)),
                    flags = M("noBlock", true),
                    attack = M("fortress", false, "_fortressMelee", false),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G(c, "unit"), unit)) return;
                        int r = unit.tileR, cc = unit.tileC;
                        var offs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
                        int low = offs.Count(o => battle.grid.IsLow(r + o.Item1, cc + o.Item2));
                        bool ground = low >= N(G(t, "cnt"), 4);
                        double v = ground ? N(G(t, "ashlok_t_1.atk"), N(G(t, "atk"))) : N(G(t, "atk"));
                        if (v != 0)
                            battle.AddBuff(unit, M("key", "talent:ashlok", "mods", Mods("atkPct", v),
                                "data", M("ground", ground), "tags", KitShared.Tags("talent")));
                    }, 0, unit);
                    if (N(G(tb, "atk_scale"), 1) != 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.dmg.isAttack && c.target.blockedBy != null) c.dmg.amount *= N(G(tb, "atk_scale"), 1);
                        });
                })));
        }

        // =============================================================================================================
        // 2_19 锡人（1_16 的 kit + S1 “老科利”）
        static Dictionary<string, object> Tinman2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var k = TinmanKit(bb, chess, def);
            double dur = N(G(bb, "projectile_delay_time"), 8), radius = N(G(bb, "projectile_range"), 1);
            double dmgScale = N(G(bb, "atk_scale"));
            double weak = Math.Min(1, Math.Max(0, -N(G(bb, "atk"))));
            double wither = N(G(KitShared.TalentBb(chess, 1), "skill@damage_scale"), 1);
            const double STEP = 0.25;
            k["skills"] = M(
                "skchr_tinman_1", new SkillSpec
                {
                    kind = KitShared.InstantKind(def),
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var tgt = KitShared.EnemiesInGrid(b, unit, null, 1, null, true, true).FirstOrDefault()
                                  ?? KitShared.EnemiesInGrid(b, unit, null, 1).FirstOrDefault();
                        double x = tgt != null ? tgt.x : unit.x + unit.fwd.c;
                        double y = tgt != null ? tgt.y : unit.y + unit.fwd.r;
                        double atk = unit.s.atk;
                        int n = (int)Math.Max(1, JsRound(dur / STEP)), per = (int)Math.Max(1, JsRound(1 / STEP));
                        int i = 0;
                        SetMem(unit, "tinZones", MemN(unit, "tinZones") + 1);
                        b.Fx("zone", M("x", x, "y", y, "radius", radius, "dur", dur, "id", (double)unit.id, "skill", "tinman1"));
                        b.Every(STEP, (bb2, sc) =>
                        {
                            bool pulse = i % per == 0;
                            foreach (var e in b.FoesInRadius(x, y, radius))
                            {
                                if (e.isFlying || (e.s.flags.TryGetValue("untargetable", out var ut) && ut)) continue;
                                if (weak > 0)
                                    b.ApplyStatus(e, "weaken", new StatusOpts { duration = STEP + 0.05, value = weak, source = unit });
                                if (wither > 1)
                                    b.AddBuff(e, M("key", "tinman:wither", "duration", STEP + 0.05,
                                        "data", M("mul", wither), "source", unit));
                                if (pulse && dmgScale > 0)
                                    b.DealDamage(unit, e, KitShared.Dmg(atk * dmgScale, "arts", true, false, "dot", "zone"));
                            }
                            i++;
                            if (i >= n)
                            {
                                sc.Cancel();
                                SetMem(unit, "tinZones", Math.Max(0, MemN(unit, "tinZones", 1) - 1));
                            }
                        }, unit, null, true);
                        return null;
                    },
                });
            return k;
        }
    }
}
