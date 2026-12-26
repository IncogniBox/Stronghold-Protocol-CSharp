// Stronghold.Sim / Kits/Tier1.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_1_*.js —— tier-1 的 18 个棋子（1_15 pithst 属于 tier-6 组）。
// helper 见 KitShared.cs（对应 kits/shared/tier1.js）。
//
// 约定：Kit = Dictionary<string,object>
//   ["skill"]   SkillSpec（默认技能的 spec）
//   ["skills"]  { skillId: SkillSpec }（其它可选技能）
//   ["talents"] List<object>，每项 { install: Action<Battle,Unit> }
//   ["trait"]   Dictionary（覆盖 profile：canAttack / afterHit / onHitStatus / install …）
//   ["install"] Action<Battle,Unit>
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> Mods(params object[] kv) => KitShared.M(kv);
        static double N(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> Talent(Action<Battle, Unit> install)
            => KitShared.M("install", (object)install);

        static string Desc(Dictionary<string, object> def, Dictionary<string, object> chess)
            => (G(G(def, "skill"), "description") as string) ?? (G(G(chess, "skill"), "desc") as string) ?? "";

        static double MemN(Unit u, string key, double d = 0)
            => u.mem.TryGetValue(key, out var v) ? KitShared.Num(v, d) : d;

        static void SetMem(Unit u, string key, object v) => u.mem[key] = v;

        static List<Unit> SortedByHp(Battle battle, Unit unit)
            => KitShared.AlliesInGridOf(battle, unit)
                .OrderByDescending(a => a.s.maxHp).ThenBy(a => a.deploySeq).ToList();

        // =============================================================================================================
        // 1_01 隐现 “解决麻烦”
        static Dictionary<string, object> Inside(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            double dur = N(G(t, "duration")), selfAmmo = N(G(t, "self_ammo")), allyAmmo = N(G(t, "ally_ammo"));
            var s1 = KitShared.SkillBbOf(chess, "skchr_inside_1");
            var skill = new SkillSpec
            {
                kind = "ammo",
                ammo = N(G(bb, "attack@trigger_time"), 1),
                mods = Mods("atkPct", N(G(bb, "atk")), "batPct", KitShared.BatMod(G(bb, "base_attack_time"), chess, Desc(def, chess)), "taunt", -1.0),
                targeting = new TargetingSpec { priority = "ranged" },
            };
            var skills = M("skchr_inside_1", new SkillSpec
            {
                kind = "ammo",
                ammo = Math.Max(1, Math.Floor(N(G(s1, "attack@trigger_time"), 4))),
                attack = M("atkScale", N(G(s1, "attack@atk_scale"), 1)),
            });
            void Install(Battle battle, Unit unit)
            {
                bool OnField() => KitShared.Up(unit) && battle.time - unit.deployedAt + 1e-9 >= dur;
                battle.On("skillStart", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var u = G(c, "unit") as Unit;
                    var sk = G(c, "skill") as SkillRuntime;
                    if (ReferenceEquals(u, unit) && sk != null && sk.kind == "ammo" && OnField() && selfAmmo > 0)
                        sk.AddAmmo(selfAmmo);
                }, 0, unit);
                if (!(allyAmmo > 0)) return;
                battle.On("deploy", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var u = G(c, "unit") as Unit;
                    if (!ReferenceEquals(u, unit)) return;
                    int seq = unit.deploySeq;
                    battle.After(dur, (b, __) =>
                    {
                        if (!KitShared.Up(unit) || unit.deploySeq != seq) return;
                        var pool = battle.allyUnits.Where(a => !ReferenceEquals(a, unit) && a.kind == "op"
                            && Equals(a.ownerId, unit.ownerId) && a.alive
                            && KitShared.Bonds(a.def).Contains("lateranoShip") && a.skill != null && a.skill.kind == "ammo").ToList();
                        var pick = battle.rng.Pick(pool);
                        if (pick == null) return;
                        if (!(pick.mem.TryGetValue("insiderAmmo", out var mm) && mm is Dictionary<int, Dictionary<string, object>>))
                        {
                            var d = new Dictionary<int, Dictionary<string, object>>();
                            pick.mem["insiderAmmo"] = d;
                            mm = d;
                        }
                        ((Dictionary<int, Dictionary<string, object>>)mm)[unit.id] =
                            M("src", unit, "seq", (double)seq, "n", allyAmmo);
                        battle.Fx("buff", M("x", pick.x, "y", pick.y, "id", (double)pick.id, "kind", "ammo"));
                    }, unit);
                }, 0, unit);
                KitShared.Once(battle, "insider:bonusAmmo", () => battle.On("skillStart", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var u = G(c, "unit") as Unit;
                    var sk = G(c, "skill") as SkillRuntime;
                    if (u == null || sk == null || sk.kind != "ammo") return;
                    if (!(u.mem.TryGetValue("insiderAmmo", out var mm) && mm is Dictionary<int, Dictionary<string, object>> m)) return;
                    double n = 0;
                    foreach (var k in new List<int>(m.Keys))
                    {
                        var g = m[k];
                        var src = G(g, "src") as Unit;
                        if (KitShared.Up(src) && src.deploySeq == (int)N(G(g, "seq"))) n += N(G(g, "n"));
                        else m.Remove(k);
                    }
                    if (n > 0) sk.AddAmmo(n);
                }));
            }
            return M("skill", skill, "skills", skills, "talents", KitShared.L(Talent(Install)));
        }

        // =============================================================================================================
        // 1_02 角峰
        static Dictionary<string, object> Yak(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var s1 = KitShared.SkillBbOf(chess, "skchr_yak_1");
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("hpPct", N(G(bb, "max_hp")), "defPct", N(G(bb, "def")), "resMul", 1 + N(G(bb, "magic_resistance"))),
                },
                "skills", M("skchr_yak_1", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("hpPct", N(G(s1, "max_hp")), "hpRegen", N(G(s1, "hp_recovery_per_sec"))),
                }),
                "talents", KitShared.L(Talent((battle, unit) => KitShared.StatBuff(battle, unit, "talent:yak",
                    new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["resFlat"] = N(G(KitShared.TalentBb(chess, 0), "magic_resistance")),
                    }))));
        }

        // =============================================================================================================
        // 1_03 惊蛰
        static Dictionary<string, object> Leizi(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            double scale = N(G(KitShared.TalentBb(chess, 0), "atk_scale"), 1);
            var tb = KitShared.TraitBb(chess);
            void Install(Battle battle, Unit unit)
            {
                if (unit.skill != null && unit.skill.spec != null && unit.skill.spec.attack != null)
                {
                    var ch = unit.profile != null ? unit.profile.chain : null;
                    unit.skill.spec.attack["chain"] = new ChainSpec
                    {
                        count = ch != null ? ch.count : N(G(tb, "attack@max_target"), 3),
                        radius = ch != null ? ch.radius : Constants.CHAIN_RADIUS,
                        sluggish = ch != null ? ch.sluggish : N(G(tb, "attack@sluggish"), 0.5),
                        falloff = 0,
                    };
                }
            }
            return M(
                "skill", new SkillSpec { kind = "duration", mods = Mods("atkPct", N(G(bb, "atk"))), attack = M() },
                "skills", M("skcom_atk_up[3]", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(KitShared.SkillBbOf(chess, "skcom_atk_up[3]"), "atk"))),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (scale != 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.dmg.isAttack && c.target.blockedBy == null) c.dmg.amount *= scale;
                        });
                })),
                "install", (Action<Battle, Unit>)Install);
        }

        // =============================================================================================================
        // 1_04 深巡
        static Dictionary<string, object> Udflow(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            var s1 = KitShared.SkillBbOf(chess, "skchr_udflow_1");
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk")), "aspd", N(G(bb, "attack_speed"))),
                targeting = new TargetingSpec
                {
                    rangeGrid = G(G(def, "skill"), "rangeGrid"),
                    maxTargets = N(G(bb, "attack@max_target"), 1),
                },
                attack = M("onHitStatus", new HitStatusSpec { key = "sluggish", duration = N(G(bb, "attack@sluggish"), 1) }),
            };
            void InstallTalent(Battle battle, Unit unit)
            {
                double dur = N(G(t, "duration")), iv = N(G(t, "interval"), 1);
                if (!(dur > 0) || !(N(G(t, "damage")) > 0)) return;
                battle.On("damaged", (ctx, _) =>
                {
                    var c = (DamagedCtx)ctx;
                    if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack
                        || c.target == null || c.target.side != "enemy" || !c.target.alive) return;
                    bool sea = (LA(c.target.def, "tags") ?? new List<object>()).Contains("seamonster");
                    double amount = sea ? N(G(t, "damage_seamonster"), N(G(t, "damage")) * 2) : N(G(t, "damage"));
                    battle.AddBuff(c.target, M(
                        "key", "udflow:dot:" + unit.id, "duration", dur, "interval", iv, "refresh", "extend",
                        "source", unit, "visible", false,
                        "onTick", (BuffHook)((buff, bobj, e) =>
                        {
                            var b = (Battle)bobj;
                            b.DealDamage(unit, e, KitShared.Dmg(amount, "arts", false, false, "dot"));
                        })));
                }, 0, unit);
            }
            return M(
                "skill", skill,
                "skills", M("skchr_udflow_1", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(s1, "atk")), "defPct", N(G(s1, "def"))),
                }),
                "talents", KitShared.L(Talent(InstallTalent)),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (KitShared.ModuleOn(chess) && Json.Truthy(G(chess, "isGolden"))) KitShared.InstallReveal(battle, unit);
                }));
        }

        // =============================================================================================================
        // 1_05 红豆
        static Dictionary<string, object> Vigna(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(bb, "atk")), "batPct", KitShared.BatMod(G(bb, "base_attack_time"), chess)),
                },
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    const string key = "vigna:proc";
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit)) return;
                        double p = unit.skill != null && unit.skill.active ? N(G(t, "prob2")) : N(G(t, "prob1"));
                        if (p > 0 && battle.rng.Chance(p))
                        {
                            battle.AddBuff(unit, M("key", key, "duration", 0.1, "mods", Mods("atkPct", N(G(t, "atk")))));
                            battle.Fx("crit", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                        }
                    }, 0, unit);
                    battle.On("attack", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G(c, "attacker"), unit) && unit.FindBuff(key) != null) battle.RemoveBuff(unit, key);
                    }, 0, unit);
                    if (G(tb, "hp_ratio") != null && N(G(tb, "atk_scale"), 1) != 1)
                        KitShared.OnHitBy(battle, unit, c =>
                        {
                            if (c.dmg.isAttack && c.target.hpRatio < N(G(tb, "hp_ratio")))
                                c.dmg.amount *= N(G(tb, "atk_scale"), 1);
                        });
                })));
        }

        // =============================================================================================================
        // 1_06 刺玫
        static Dictionary<string, object> Vendla(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            double hs = N(G(KitShared.TalentBb(chess, 0), "heal_scale"), 1);
            const string tauntKey = "vendla:taunt";
            string CounterKey(Unit u) => "vendla:counter:" + u.id;
            Unit Protege(Unit u) => u.skill != null && u.skill.active && u.mem.TryGetValue("protege", out var p) && KitShared.Up(p as Unit) ? p as Unit : null;
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var cands = SortedByHp(b, ctx.unit);
                    var p = cands.Count > 0 ? cands[0] : null;
                    SetMem(ctx.unit, "protege", p);
                    if (p == null) return null;
                    b.AddBuff(p, M("key", tauntKey, "duration", ctx.skill.duration + 0.1,
                        "mods", Mods("taunt", N(G(bb, "taunt_level"), 1)), "visible", true, "source", ctx.unit));
                    // 0.4：反击挂在受保护者的 observeInjury 上（只认敌方来源，不看伤害标签 / 刺玫能否行动）
                    var counter = Buffs.MakeBuff(M("key", CounterKey(ctx.unit), "source", ctx.unit,
                        "duration", ctx.skill.duration + 0.1, "tags", KitShared.Tags("skill")));
                    counter.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        var b2 = (Battle)bo;
                        if (!ReferenceEquals(Protege(ctx.unit), p)) return;
                        if (ev.source == null || ev.source.side != "enemy" || !ev.source.alive) return;
                        var dmg = Damage.MakeDamageInfo(M("amount", ctx.unit.s.atk * N(G(bb, "atk_scale")), "type", "arts",
                            "isSkill", true, "attackType", "NORMAL", "applyWay", "RANGED", "calculation", "precomputed",
                            "ignoreSelect", true, "tags", KitShared.Tags("counter"), "traitAlly", p));
                        b2.DealDamage(ctx.unit, ev.source, dmg);
                        b2.Fx("counter", M("x", ev.source.x, "y", ev.source.y, "id", (double)ctx.unit.id));
                    });
                    b.AddBuff(p, counter);
                    b.Fx("taunt", M("x", p.x, "y", p.y, "id", (double)p.id));
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    if (ctx.unit.mem.TryGetValue("protege", out var pv) && pv is Unit p)
                    {
                        var taunt = p.FindBuff(tauntKey);
                        if (taunt != null && ReferenceEquals(taunt.source, ctx.unit)) b.RemoveBuff(p, taunt);
                        b.RemoveBuff(p, CounterKey(ctx.unit));
                    }
                    SetMem(ctx.unit, "protege", null);
                    return null;
                },
            };
            return M(
                "skills", M("skcom_magic_rage[3]", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("aspd", N(G(KitShared.SkillBbOf(chess, "skcom_magic_rage[3]"), "attack_speed"))),
                }),
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (hs != 1)
                    {
                        double cacheT = -1;
                        Unit top = null;
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (!KitShared.Up(unit) || (c.opts != null && c.opts.regen)) return;
                            if (cacheT != battle.time)
                            {
                                cacheT = battle.time;
                                top = SortedByHp(battle, unit).FirstOrDefault();
                            }
                            if (ReferenceEquals(c.target, top)) c.amount *= hs;
                        }, 0, unit);
                    }
                })));
        }

        // =============================================================================================================
        // 1_07 普罗旺斯
        const double PROVE_S2_MAX_HP = 0.8;

        static Dictionary<string, object> Prove(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            double drop = N(G(bb, "hp_ratio_drop")), upPer = N(G(bb, "atk_scale_up"));
            const string S2 = "skchr_prove_2";
            bool Huntable(Unit e) => e.hpRatio <= PROVE_S2_MAX_HP + 1e-9;
            bool S2On(Unit u) => u.skill != null && u.skill.active && u.skill.id == S2;
            var trait = M(
                "canAttack", (Func<IAiBattle, Unit, bool>)((battle, u) =>
                    !S2On(u) || battle.EnemiesInKeys(u.rangeKeys, u, u.profile).Any(Huntable)));
            return M(
                "skill", new SkillSpec { kind = "passive" },
                "skills", M(S2, new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(KitShared.SkillBbOf(chess, S2), "atk"))),
                    allyTargets = false,
                }),
                "trait", trait,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (unit.skill == null || unit.skill.id != S2) return;
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit) || !S2On(unit) || c.targets.All(Huntable)) return;
                        var prof = c.profile ?? unit.profile;
                        var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, prof).Where(Huntable).ToList();
                        Targeting.SortEnemyTargets(battle, unit, cands, prof != null ? prof.priority : null);
                        c.targets = cands.Take(Math.Max(1, c.targets.Count)).ToList();
                    }, 0, unit);
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (!c.dmg.isAttack) return;
                        if (drop > 0 && upPer > 0)
                        {
                            double lost = Math.Max(0, Math.Min(1, 1 - c.target.hpRatio));
                            if (lost > 0) c.dmg.amount *= 1 + (lost / drop) * upPer;
                        }
                        if (!KitShared.IsMainHit(c.dmg)) return;
                        var fr = Dir.FrontOf(unit.tileR, unit.tileC, unit.dir);
                        bool front = Body.BodyInRangeTile((IBodyUnit)c.target, fr.r, fr.c);
                        double p = front ? N(G(t, "prob2")) : N(G(t, "prob"));
                        if (p > 0 && battle.rng.Chance(p))
                        {
                            c.dmg.amount *= N(G(t, "atk_scale"), 1);
                            battle.Fx("crit", M("x", c.target.x, "y", c.target.y, "id", (double)unit.id));
                        }
                    });
                })));
        }

        // =============================================================================================================
        // 1_08 德克萨斯
        static Dictionary<string, object> Texas(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var skills = M("skcom_charge_cost[3]", new SkillSpec
            {
                kind = "instant",
                trigger = "SP_FULL",
                onStart = ctx =>
                {
                    var b = KitShared.CB(ctx.battle);
                    double n = N(G(KitShared.SkillBbOf(chess, "skcom_charge_cost[3]"), "cost"));
                    b.AddDp(ctx.unit.ownerId, n);
                    b.Fx("dp", M("x", ctx.unit.x, "y", ctx.unit.y, "n", n, "id", (double)ctx.unit.id));
                    return null;
                },
            });
            var skill = new SkillSpec
            {
                kind = "instant",
                onStart = ctx =>
                {
                    var b = KitShared.CB(ctx.battle);
                    double n = N(G(bb, "cost"));
                    b.AddDp(ctx.unit.ownerId, n);
                    b.Fx("dp", M("x", ctx.unit.x, "y", ctx.unit.y, "n", n, "id", (double)ctx.unit.id));
                    var grid = G(G(def, "skill"), "rangeGrid");
                    List<Unit> foes = grid != null
                        ? KitShared.EnemiesInGrid((Battle)b, ctx.unit, grid)
                        : b.FoesInRadius(ctx.unit.x, ctx.unit.y, KitShared.RING1)
                            .Where(e => !e.s.flags.TryGetValue("untargetable", out var ut) || !ut).ToList();
                    b.Fx("aoe", M("x", ctx.unit.x, "y", ctx.unit.y, "radius", 2.0, "id", (double)ctx.unit.id, "skill", "swordRain"));
                    double scale = N(G(bb, "atk_scale"));
                    foreach (var e in foes)
                    {
                        for (int i = 0; i < 2 && e.alive; i++)
                            b.DealDamage(ctx.unit, e, KitShared.Dmg(ctx.unit.s.atk * scale, "arts", true, true, "skill"));
                        if (e.alive) b.ApplyStatus(e, "stun", new StatusOpts { duration = N(G(bb, "stun")), source = ctx.unit });
                    }
                    return null;
                },
            };
            return M(
                "skills", skills,
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double n = N(G(KitShared.TalentBb(chess, 0), "cost"));
                    if (n > 0) battle.On("battleStart", (_, __) => { battle.AddDp(unit.ownerId, n); }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 1_09 跃跃
        static Dictionary<string, object> Caper(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            double near = N(G(KitShared.TraitBb(chess), "atk_scale"), 1);
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(bb, "atk"))),
                    attack = M("hits", Math.Max(1, Math.Floor(N(G(bb, "cnt"), 1)))),
                },
                "skills", M("skchr_caper_1", new SkillSpec
                {
                    kind = "instant",
                    attack = M("atkScale", N(G(KitShared.SkillBbOf(chess, "skchr_caper_1"), "atk_scale"), 1)),
                }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (!c.dmg.isAttack) return;
                        if (near != 1 && KitShared.Cheb(unit, c.target) <= 1) c.dmg.amount *= near;
                        if (!c.dmg.isSplash && N(G(t, "prob")) > 0 && battle.rng.Chance(N(G(t, "prob"))))
                        {
                            c.dmg.amount *= N(G(t, "atk_scale"), 1);
                            battle.Fx("crit", M("x", c.target.x, "y", c.target.y, "id", (double)unit.id));
                        }
                    });
                })));
        }

        // =============================================================================================================
        // 1_10 古米
        static Dictionary<string, object> Sunbr(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            var tb = KitShared.TraitBb(chess);
            const string S2 = "skchr_sunbr_2";
            var r2 = KitShared.SkillRec(chess, S2);
            var b2 = O(r2, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double cook = Math.Max(0, N(G(b2, "disarm"), 10));
            const string cookKey = "sunbr:cook", serveKey = "sunbr:serve";
            var healGrid = G(G(def, "skill"), "rangeGrid");
            var skills = M(S2, new SkillSpec
            {
                kind = "duration",
                duration = cook + Math.Max(0, N(G(r2, "duration"), 30)),
                mods = Mods("batPct", Math.Max(0, N(G(b2, "base_attack_time")))),
                targeting = new TargetingSpec { rangeGrid = G(r2, "rangeGrid") ?? healGrid },
                attack = M("dmgType", "heal", "heal", M("mode", "single")),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    b.AddBuff(ctx.unit, M("key", cookKey, "duration", cook,
                        "mods", Mods("defPct", N(G(b2, "def"))), "flags", M("disarm", true),
                        "tags", KitShared.Tags("skill"), "visible", true));
                    return null;
                },
                onTick = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    if (ctx.unit.FindBuff(cookKey) == null && ctx.unit.FindBuff(serveKey) == null)
                    {
                        b.AddBuff(ctx.unit, M("key", serveKey, "mods", Mods("atkPct", N(G(b2, "atk"))), "tags", KitShared.Tags("skill")));
                        b.Fx("buff", M("x", ctx.unit.x, "y", ctx.unit.y, "id", (double)ctx.unit.id, "kind", "heal"));
                    }
                    return null;
                },
                onEnd = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    b.RemoveBuff(ctx.unit, cookKey);
                    b.RemoveBuff(ctx.unit, serveKey);
                    return null;
                },
            });
            var skill = new SkillSpec
            {
                kind = KitShared.InstantKind(def),
                heal = true,
                attack = M("dmgType", "heal", "heal", M("mode", "single"),
                    "healScale", N(G(bb, "heal_scale"), 1), "projectile", "none"),
                onHit = ctx =>
                {
                    if (ctx.target != null)
                        ((Battle)ctx.battle).Fx("heal", M("x", ctx.target.x, "y", ctx.target.y, "id", (double)ctx.target.id));
                    return null;
                },
            };
            if (healGrid != null)
            {
                skill.trigger = new TriggerSpec { rule = "SKILL_RANGE", grid = healGrid, allies = true };
                skill.targeting = new TargetingSpec { rangeGrid = healGrid };
            }
            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (G(tb, "hp_ratio") == null || N(G(tb, "heal_scale"), 1) == 1) return;
                    battle.On("heal", (ctx, _) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active) return;
                        if ((c.opts != null && c.opts.regen) || (c.opts != null && c.opts.self)) return;
                        if (c.target.hpRatio < N(G(tb, "hp_ratio"))) c.amount *= N(G(tb, "heal_scale"), 1);
                    }, 0, unit);
                }),
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    var procs = new HashSet<DamageInfo>();
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (!KitShared.IsMainHit(c.dmg) || !(N(G(t, "prob")) > 0) || !battle.rng.Chance(N(G(t, "prob")))) return;
                        c.dmg.amount *= N(G(t, "atk_scale"), 1);
                        procs.Add(c.dmg);
                        battle.Fx("crit", M("x", c.target.x, "y", c.target.y, "id", (double)unit.id));
                    });
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.dmg == null || !procs.Contains(c.dmg) || c.target == null || !c.target.alive) return;
                        procs.Remove(c.dmg);
                        battle.ApplyStatus(c.target, "stun", new StatusOpts { duration = N(G(t, "stun")), source = unit });
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 1_11 地灵
        static Dictionary<string, object> Skgoat(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            double add = N(G(KitShared.TalentBb(chess, 0), "sluggish"));
            // 0.4.2：流沙化把范围内可选敌人持续施加停顿；持续时间为模组/技能基础值 + 天赋加成
            var s2 = KitShared.SkillBbOf(chess, "skchr_skgoat_2");
            double baseSlow = N(KitShared.ModuleOn(chess) ? G(KitShared.TraitBb(chess), "sluggish") : G(s2, "sluggish"), 0.8);
            double duration = baseSlow + add;
            double interval = N(G(s2, "interval"));
            var pulseProfile = new UnitProfile { canHitFly = true };

            object Pulse(SkillCtx ctx)
            {
                var battle = (Battle)ctx.battle;
                var unit = ctx.unit;
                var prev = unit.mem.TryGetValue("quicksandDue", out var pv) ? pv as Dictionary<Unit, double> : null;
                var current = new Dictionary<Unit, double>();
                foreach (var enemy in ctx.battle.EnemiesInKeys(unit.rangeKeys, unit, pulseProfile))
                {
                    double due = prev != null && prev.TryGetValue(enemy, out var pd) ? pd : ctx.battle.time;
                    if (ctx.battle.time + 1e-9 >= due)
                    {
                        battle.ApplyStatus(enemy, "sluggish", new StatusOpts { duration = duration, source = unit });
                        due += interval;
                    }
                    current[enemy] = due;
                }
                unit.mem["quicksandDue"] = current;
                return null;
            }

            var quicksand = new SkillSpec
            {
                kind = "duration",
                flags = M("disarm", true),
                attack = M("noAttack", true),
                onStart = ctx =>
                {
                    ctx.unit.mem["quicksandDue"] = new Dictionary<Unit, double>();
                    return Pulse(ctx);
                },
                onTick = ctx => ctx.skill.timeLeft > ctx.dt + 1e-9 ? Pulse(ctx) : null,
                onEnd = ctx => { ctx.unit.mem["quicksandDue"] = null; return null; },
            };

            var kit = M(
                "skill", new SkillSpec { kind = "duration", mods = Mods("atkPct", N(G(bb, "atk"))) },
                "skills", M("skchr_skgoat_2", quicksand));
            if (add > 0)
                kit["trait"] = M("onHitStatus", M("key", "sluggish",
                    "duration", N(G(KitShared.TraitBb(chess), "sluggish"), 0.8) + add));
            return kit;
        }

        // =============================================================================================================
        // 1_12 艾丝黛尔
        static Dictionary<string, object> Estell(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var grid = KitShared.TalentGrid(chess, 0);
            var tb = KitShared.TraitBb(chess);
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                flags = M("noHeal", true),
            };
            return M(
                "skill", skill,
                "skills", M(
                    "skchr_estell_2", skill,
                    "skcom_atk_up[2]", new SkillSpec
                    {
                        kind = "duration",
                        mods = Mods("atkPct", N(G(KitShared.SkillBbOf(chess, "skcom_atk_up[2]"), "atk"))),
                    }),
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var e = G(c, "unit") as Unit;
                        if (e == null || e.side != "enemy" || (G(c, "reason") as string) != "killed" || !KitShared.Up(unit)) return;
                        bool near = grid != null
                            ? Body.BodyInRange((IBodyUnit)e, Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0))
                            : KitShared.Cheb(unit, e) <= 1;
                        if (near) battle.Heal(unit, unit, unit.s.maxHp * N(G(t, "hp_ratio")), new HealOpts { self = true });
                    }, 0, unit);
                    if (G(tb, "damage_resistance") != null)
                        KitShared.OnHitOn(battle, unit, c =>
                        {
                            if (c.dmg.type == "phys" && unit.hpRatio > N(G(tb, "hp_ratio")))
                                c.dmg.mul *= 1 - N(G(tb, "damage_resistance"));
                        });
                })));
        }

        // =============================================================================================================
        // 1_13 波登可
        const double SPORE_RADIUS = 0.9;

        static Dictionary<string, object> Podego(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            double spBonus = N(G(KitShared.ModuleBb(chess), "sp_recovery_per_sec"));
            double dur = N(G(bb, "projectile_delay_time"), 5);
            const string S1 = "skchr_podego_1";
            var skills = M(S1, new SkillSpec
            {
                kind = "duration",
                heal = true,
                mods = Mods("atkPct", N(G(KitShared.SkillBbOf(chess, S1), "atk"))),
                attack = M("dmgType", "heal", "heal", M("mode", "single")),
            });
            var skill = new SkillSpec
            {
                kind = "instant",
                onStart = ctx =>
                {
                    var b = KitShared.CB(ctx.battle);
                    var tgt = KitShared.EnemiesInGrid((Battle)b, ctx.unit, null, 1).FirstOrDefault();
                    double x = tgt != null ? tgt.x : ctx.unit.x + ctx.unit.fwd.c;
                    double y = tgt != null ? tgt.y : ctx.unit.y + ctx.unit.fwd.r;
                    double atk = ctx.unit.s.atk;
                    KitShared.MakeZone((Battle)b, ctx.unit, x, y, SPORE_RADIUS, dur, "spores", bb2 =>
                    {
                        foreach (var e in b.FoesInRadius(x, y, SPORE_RADIUS))
                        {
                            if (e.s.flags.TryGetValue("untargetable", out var ut) && ut) continue;
                            b.ApplyStatus(e, "sluggish", new StatusOpts { duration = 1.05, source = ctx.unit });
                            b.ApplyStatus(e, "silence", new StatusOpts { duration = 1.05, source = ctx.unit });
                            b.DealDamage(ctx.unit, e, KitShared.Dmg(atk * N(G(bb, "atk_scale")), "arts", true, false, "dot", "zone"));
                        }
                    });
                    return null;
                },
            };
            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (unit.skill == null || unit.skill.id != S1) return;
                    battle.On("tick", (_, __) =>
                    {
                        var sk = unit.skill;
                        if (!KitShared.Up(unit) || !unit.canAct || !sk.ready || sk.active || sk.opCooling) return;
                        if (unit.s.flags.TryGetValue("silence", out var sil) && sil) return;
                        if (battle.InjuredAlliesInKeys(unit.baseRangeKeys ?? unit.rangeKeys, unit).Count > 0)
                            sk.Activate("DEFAULT");
                    }, 0, unit);
                }),
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double v = N(G(t, "atk"));
                    if (v != 0)
                        KitShared.InstallAura(battle, unit, "talent:podego",
                            a => a.kind == "op" && (G(a.def, "profession") as string) == "SUPPORT",
                            _ => Mods("atkPct", v), v);
                    KitShared.SpTimeBonus(battle, unit, spBonus, () => KitShared.EnemyInRange(battle, unit));
                })));
        }

        // =============================================================================================================
        // 1_14 格雷伊
        static Dictionary<string, object> Greyy(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            double sl = N(G(KitShared.TalentBb(chess, 0), "sluggish"));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("aspd", N(G(bb, "attack_speed"))),
                attack = sl > 0
                    ? M("onHitStatus", new HitStatusSpec { key = "sluggish", duration = sl * N(G(bb, "talent_scale"), 1) })
                    : M(),
            };
            var kit = M(
                "skills", M("skcom_magic_rage[2]", new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("aspd", N(G(KitShared.SkillBbOf(chess, "skcom_magic_rage[2]"), "attack_speed"))),
                }),
                "skill", skill);
            if (sl > 0) kit["trait"] = M("onHitStatus", M("key", "sluggish", "duration", sl));
            return kit;
        }

        // =============================================================================================================
        // 1_16 / 2_19 锡人（两个棋 id 共用一个构建器）
        public static Dictionary<string, object> TinmanKit(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            double dur = N(G(bb, "projectile_delay_time"), 10);
            double radius = N(G(bb, "projectile_range"), 1.5);
            double dmgScale = N(G(bb, "atk_scale"));
            double healRatio = N(G(bb, "hp_recovery_per_sec_ratio"));
            double wither = N(G(KitShared.TalentBb(chess, 1), "skill@damage_scale"), 1);
            double spBonus = N(G(KitShared.ModuleBb(chess), "sp_recovery_per_sec"));
            const string witherKey = "tinman:wither";
            var skill = new SkillSpec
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
                    SetMem(unit, "tinZones", MemN(unit, "tinZones") + 1);
                    double seq = MemN(unit, "tinZoneSeq") + 1;
                    SetMem(unit, "tinZoneSeq", seq);
                    string regenKey = "tinman:zone:" + unit.id + ":" + (long)seq;
                    KitShared.MakeZone(b, unit, x, y, radius, dur, "tinman", bb2 =>
                    {
                        foreach (var e in b.FoesInRadius(x, y, radius))
                        {
                            if (e.isFlying || (e.s.flags.TryGetValue("untargetable", out var ut) && ut)) continue;
                            if (wither > 1)
                                b.AddBuff(e, M("key", witherKey, "duration", 1.05, "data", M("mul", wither), "source", unit));
                            b.DealDamage(unit, e, KitShared.Dmg(atk * dmgScale, "arts", true, false, "dot", "zone"));
                        }
                        if (healRatio > 0)
                        {
                            foreach (var a in b.AlliesInRadius(x, y, radius))
                                if (b.AllySelectable(a, unit))
                                    b.AddBuff(a, M("key", regenKey, "duration", 1 + 2 * b.dt, "source", unit,
                                        "mods", Mods("hpRegen", atk * healRatio)));
                        }
                    }, bb3 => SetMem(unit, "tinZones", Math.Max(0, MemN(unit, "tinZones", 1) - 1)));
                    return null;
                },
            };
            return M(
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (wither > 1)
                        KitShared.Once(battle, witherKey, () => battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (c.target == null || c.target.side != "enemy" || c.dmg == null) return;
                            var tags = c.dmg.tags ?? new List<string>();
                            if (!(tags.Contains("dot") || tags.Contains("necrosis") || tags.Contains("apoptosis"))) return;
                            var w = c.target.FindBuff(witherKey);
                            if (w != null) c.dmg.amount *= Json.Num(G(w.data, "mul"), 1);
                        }));
                    KitShared.SpTimeBonus(battle, unit, spBonus, () => MemN(unit, "tinZones") > 0);
                })));
        }

        // =============================================================================================================
        // 1_17 深靛
        static Dictionary<string, object> Indigo(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            double dScale = N(G(bb, "indigo_s_2[damage].atk_scale"));
            double dIv = KitShared.StepOf("indigo_s_2[damage].interval", G(bb, "indigo_s_2[damage].interval"), 0.5);
            bool Bound(Unit e) => e.s.flags.TryGetValue("bind", out var b) && b;
            var r1 = KitShared.SkillRec(chess, "skchr_indigo_1");
            var b1 = O(r1, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var skills = M("skchr_indigo_1", new SkillSpec
            {
                kind = "duration",
                mods = Mods("batPct", Math.Max(-0.95, Math.Min(0, N(G(b1, "base_attack_time"))))),
                targeting = new TargetingSpec { rangeGrid = G(r1, "rangeGrid") },
                attack = M("atkScale", N(G(b1, "attack@atk_scale"), 1)),
            });
            var trait = M(
                "canAttack", (Func<IAiBattle, Unit, bool>)((battle, u) =>
                    battle.EnemiesInKeys(u.rangeKeys, u, u.profile).Any(e => !Bound(e))
                    || battle.BlockedTargets(u, u.profile).Any(e => !Bound(e))),
                "afterHit", (Func<IAiBattle, Unit, Unit, AfterHitCtx, object>)((battle, u, target, _) =>
                {
                    if (target == null || !target.alive || target.side != "enemy") return null;
                    double p = N(G(t, "prob")) * (u.skill != null && u.skill.active ? N(G(bb, "talent_scale"), 1) : 1);
                    if (p > 0 && battle.Rng() < Math.Min(1, p))
                        battle.ApplyStatus(target, "bind", new StatusOpts { duration = N(G(t, "duration")), source = u });
                    return null;
                }));
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("batPct", KitShared.BatMod(G(bb, "base_attack_time"), chess, Desc(def, chess))),
                onStart = ctx => { SetMem(ctx.unit, "indigoAcc", 0.0); return null; },
                onTick = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    if (!(dScale > 0) || !(dIv > 0)) return null;
                    SetMem(ctx.unit, "indigoAcc", MemN(ctx.unit, "indigoAcc") + ctx.dt);
                    double guard = 0;
                    while (MemN(ctx.unit, "indigoAcc") >= dIv - 1e-9 && guard++ < KitShared.STEP_PER_TICK)
                    {
                        SetMem(ctx.unit, "indigoAcc", MemN(ctx.unit, "indigoAcc") - dIv);
                        foreach (var e in b.EnemiesInKeys(ctx.unit.rangeKeys, ctx.unit, new UnitProfile { canHitFly = true }))
                            if (Bound(e))
                                b.DealDamage(ctx.unit, e, KitShared.Dmg(ctx.unit.s.atk * dScale, "arts", true, false, "dot"));
                    }
                    return null;
                },
            };
            return M(
                "skills", skills,
                "trait", trait,
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit) || !c.targets.Any(Bound)) return;
                        var prof = c.profile ?? unit.profile;
                        var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, prof);
                        foreach (var e in battle.BlockedTargets(unit, prof)) if (!cands.Contains(e)) cands.Add(e);
                        cands.RemoveAll(Bound);
                        Targeting.SortEnemyTargets(battle, unit, cands, prof != null ? prof.priority : null);
                        c.targets = cands.Take(Math.Max(1, c.targets.Count)).ToList();
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 1_18 宴
        static Dictionary<string, object> Utage(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var s1 = KitShared.SkillBbOf(chess, "skchr_utage_1");
            var skills = M("skchr_utage_1", new SkillSpec
            {
                kind = "duration",
                mods = Mods("defPct", N(G(s1, "def")), "hpRegenRatio", N(G(s1, "hp_recovery_per_sec_by_max_hp_ratio")), "blockCnt", -99.0),
                attack = M("noAttack", true),
                onStart = ctx => { ((Battle)ctx.battle).ReleaseBlocked(ctx.unit); return null; },
            });
            var skill = new SkillSpec
            {
                kind = "duration",
                activateOnDeploy = true,
                duration = N(G(bb, "duration")),
                spCost = 0.0,
                spType = "none",
                trigger = "NEVER",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    double loss = ctx.unit.hp * N(G(bb, "hp_ratio"));
                    if (loss > 0 && ctx.unit.hp - loss >= 1) b.LoseHp(ctx.unit, loss, new LoseHpOpts { source = ctx.unit });
                    b.Fx("aoe", M("x", ctx.unit.x, "y", ctx.unit.y, "radius", 1.0, "id", (double)ctx.unit.id, "skill", "breach"));
                    return null;
                },
            };
            return M(
                "skills", skills,
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    KitShared.OnHitBy(battle, unit, c =>
                    {
                        if (c.dmg.isAttack && c.dmg.type == "phys" && unit.skill != null
                            && unit.skill.id == "skchr_utage_2" && unit.skill.active) c.dmg.type = "arts";
                    });
                    double maxAs = N(G(t, "min_attack_speed")), minHp = N(G(t, "min_hp_ratio"));
                    if (maxAs > 0 && minHp < 1)
                    {
                        battle.On("tick", (_, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            double v = maxAs * Math.Max(0, Math.Min(1, (1 - unit.hpRatio) / (1 - minHp)));
                            var cur = unit.FindBuff("utage:serious");
                            if (cur != null && Math.Abs(Json.Num(G(cur.data, "v"), 0) - v) < 0.5) return;
                            if (v < 0.5) { if (cur != null) battle.RemoveBuff(unit, "utage:serious"); return; }
                            battle.AddBuff(unit, M("key", "utage:serious", "mods", Mods("aspd", v), "data", M("v", v),
                                "tags", KitShared.Tags("talent")));
                        }, 0, unit);
                    }
                    if (G(t, "damage_resistance") != null && G(t, "hp_ratio") != null)
                    {
                        double dr = N(G(t, "damage_resistance")), below = N(G(t, "hp_ratio"));
                        void Keep()
                        {
                            if (KitShared.Up(unit) && unit.hpRatio < below)
                                KitShared.HoldProtect(battle, unit, dr, KitShared.PROTECT_TICK_HOLD, unit);
                        }
                        battle.On("tick", (_, __) => Keep(), 0, unit);
                        KitShared.OnHitOn(battle, unit, _ => Keep());
                    }
                })));
        }

        // =============================================================================================================
        // 1_19 野鬃
        static Dictionary<string, object> Wildmn(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t = KitShared.TalentBb(chess, 0);
            double force = N(G(bb, "attack@force"), 1);
            var r1 = KitShared.SkillRec(chess, "skchr_wildmn_1");
            var skills = M("skchr_wildmn_1", new SkillSpec
            {
                kind = "duration",
                activateOnDeploy = true,
                duration = N(G(r1, "duration")),
                spCost = 0.0,
                spType = "none",
                trigger = "NEVER",
                mods = Mods("aspd", N(G(O(r1, "bb"), "attack_speed"))),
            });
            var skill = new SkillSpec
            {
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk"))),
                targeting = new TargetingSpec { rangeGrid = G(G(def, "skill"), "rangeGrid") },
                attack = M("onHit", (Func<SkillHitCtx, object>)(c =>
                {
                    if (c.target == null || !c.target.alive || c.target.side != "enemy") return null;
                    // 0.4：脚下朝向不参与，绝不保留旧方向；背后的命中改用 特效 列
                    double dirX = c.unit.fwd.c, dirY = c.unit.fwd.r;
                    bool behind = (c.target.x - c.unit.x) * dirX + (c.target.y - c.unit.y) * dirY < 0;
                    ((Battle)c.battle).Push(c.target, force, M(
                        "from", c.unit, "dir", M("x", dirX, "y", dirY), "effect", behind));
                    return null;
                })),
            };
            return M(
                "skills", skills,
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double cut = Math.Abs(N(G(t, "value"), -1));
                    double cap = N(G(t, "max_stack_cnt"), 1);
                    bool every = N(G(t, "flag")) == 1;
                    int deploys = 0;
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var u = G(c, "unit") as Unit;
                        if (u == null) return;
                        if (ReferenceEquals(u, unit))
                        {
                            deploys++;
                            if (!every && deploys > 1) return;
                            foreach (var a in battle.allyUnits)
                            {
                                if (ReferenceEquals(a, unit) || a.kind != "op" || !Equals(a.ownerId, unit.ownerId)) continue;
                                if (a.alive || a.removed || (G(a.def, "profession") as string) != "WARRIOR") continue;
                                double done = MemN(a, "wildmnCut");
                                double d = Math.Min(cut, Math.Min(cap - done, a.@base["cost"]));
                                if (d > 0) { a.@base["cost"] -= d; SetMem(a, "wildmnCut", done + d); }
                            }
                        }
                        else if (MemN(u, "wildmnCut") > 0)
                        {
                            u.@base["cost"] += MemN(u, "wildmnCut");
                            SetMem(u, "wildmnCut", 0.0);
                        }
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 1_20 雷蛇
        static Dictionary<string, object> Liskam(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            var t = KitShared.TalentBb(chess, 0);
            var grid = KitShared.TalentGrid(chess, 0);
            const string S1 = "skchr_liskam_1";
            var b1 = KitShared.SkillBbOf(chess, S1);
            const string blockKey = "liskam:block";
            var skills = M(S1, new SkillSpec
            {
                kind = "duration",
                duration = N(G(b1, "duration"), 8),
                mods = Mods("defPct", N(G(b1, "def"))),
                trigger = "SP_FULL",
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    b.AddBuff(ctx.unit, M("key", blockKey, "duration", ctx.skill.duration + 0.05,
                        "tags", KitShared.Tags("skill"), "visible", true));
                    b.Fx("shield", M("x", ctx.unit.x, "y", ctx.unit.y, "id", (double)ctx.unit.id));
                    return null;
                },
                onEnd = ctx =>
                {
                    ((Battle)ctx.battle).RemoveBuff(ctx.unit, blockKey);
                    return null;
                },
            });
            var skill = new SkillSpec
            {
                trigger = "DEFAULT",
                kind = "duration",
                mods = Mods("atkPct", N(G(bb, "atk")), "batPct", Math.Max(0, N(G(bb, "base_attack_time")))),
                targeting = new TargetingSpec { maxTargets = Math.Max(1, Math.Floor(N(G(bb, "attack@max_target"), 1))) },
                attack = M(
                    "dmgType", "arts",
                    "onHit", (Func<SkillHitCtx, object>)(c =>
                    {
                        if (c.target != null && c.target.alive)
                        {
                            var b = (Battle)c.battle;
                            if (b.rng.Chance(N(G(bb, "attack@buff_prob"))))
                                b.ApplyStatus(c.target, "stun", new StatusOpts { duration = N(G(bb, "attack@stun")), source = c.unit });
                        }
                        return null;
                    })),
                onEnd = ctx =>
                {
                    if (ctx.reason != "death" && ctx.unit.alive && N(G(bb, "stun")) > 0)
                        ((Battle)ctx.battle).ApplyStatus(ctx.unit, "stun", new StatusOpts { duration = N(G(bb, "stun")), source = ctx.unit });
                    return null;
                },
            };
            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (KitShared.ModuleOn(chess) && Json.Truthy(G(chess, "isGolden"))) KitShared.InstallReveal(battle, unit);
                    if (unit.skill == null || unit.skill.id != S1) return;
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || c.dmg == null || c.dmg.cancel || !(c.dmg.amount > 0)) return;
                        if (unit.FindBuff(blockKey) == null) return;
                        c.dmg.cancel = true;
                        battle.RemoveBuff(unit, blockKey);
                        battle.Fx("shield", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                    }, 50, unit);
                }),
                "skill", skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    double sp = N(G(t, "sp"));
                    if (sp > 0)
                    {
                        KitShared.OnDamagedOn(battle, unit, c =>
                        {
                            if (!KitShared.HurtSpDamage(c) || !KitShared.Up(unit)) return;
                            KitShared.GiveSp(unit, sp);
                            var mates = KitShared.AlliesInGridOf(battle, unit, grid ?? KitShared.L(
                                KitShared.L(1.0, 0.0), KitShared.L(0.0, -1.0), KitShared.L(0.0, 1.0), KitShared.L(-1.0, 0.0)))
                                .Where(a => !ReferenceEquals(a, unit) && a.skill != null && !a.skill.noSkill).ToList();
                            var m = battle.rng.Pick(mates);
                            if (m != null) KitShared.GiveSp(m, sp);
                        });
                    }
                    KitShared.StatBuff(battle, unit, "talent:liskam",
                        new Dictionary<string, double>(StringComparer.Ordinal)
                        {
                            ["resFlat"] = N(G(KitShared.TalentBb(chess, 1), "magic_resistance")),
                        });
                })));
        }
    }
}
