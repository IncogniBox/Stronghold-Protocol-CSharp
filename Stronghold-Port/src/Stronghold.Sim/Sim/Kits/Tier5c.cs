// Stronghold.Sim / Kits/Tier5c.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_5_13 … 5_23（tier-5 后半）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 5_13 归溟幽灵鲨
        static Dictionary<string, object> Ghost2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            string sid = SID5(chess, def);
            var aroundGrid = G5(G5(chess, "trait"), "rangeGrid") ?? KitShared.L(
                KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
                KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
                KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0));
            return M(
                "skills", KitShared5.Skills(
                    ("skchr_ghost2_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var t = battle.UnitsInGrid(unit, KitShared5.SkillGrid(chess, def) ?? aroundGrid, "ally")
                                .Where(a => !ReferenceEquals(a, unit) && KitShared5.IsOp(a) && a.hp > 0)
                                .OrderBy(a => a.hpRatio).ThenBy(a => a.id).FirstOrDefault();
                            if (t == null) return null;
                            double mine = unit.hpRatio, theirs = t.hpRatio;
                            unit.hp = Math.Max(1, Math.Min(unit.s.maxHp, unit.s.maxHp * theirs));
                            t.hp = Math.Max(1, Math.Min(t.s.maxHp, t.s.maxHp * mine));
                            battle.Fx("hpShare", M("x", t.x, "y", t.y, "id", (double)unit.id, "to", (double)t.id));
                            return null;
                        },
                    }),
                    ("skchr_ghost2_3", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                            "hpPct", KitShared5.Num(G5(bb, "max_hp")),
                            "batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                        attack = M(
                            "hitAllBlocked", true,
                            "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                var unit = hc.unit;
                                var target = hc.target;
                                if (hc.kind != "main" || target == null || target.side != "enemy") return null;
                                var heavy = unit.mem.TryGetValue("ghostHeavy", out var hv) ? hv as Dictionary<Unit, bool> : null;
                                if (heavy != null && heavy.TryGetValue(target, out var isHeavy) && isHeavy)
                                {
                                    if (target.alive)
                                        hc.battle.DealDamage(unit, target, Damage.MakeDamageInfo(M(
                                            "amount", unit.s.atk * KitShared5.Num(G5(bb, "attack@atk_scale_ex")),
                                            "type", "phys", "isSkill", true,
                                            "tags", KitShared.Tags("skill", "ghost2Weight"))));
                                }
                                else if (unit.alive)
                                {
                                    (hc.battle as Battle)?.LoseHp(unit, unit.s.maxHp * KitShared5.Num(G5(bb, "attack@hp_ratio")),
                                        new LoseHpOpts { source = unit });
                                }
                                return null;
                            })),
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                    onEnd = ctx =>
                    {
                        var unit = ctx.unit;
                        if (ctx.reason == "death" || ctx.reason == "substitute" || !unit.alive || !unit.deployed) return null;
                        if (unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv)) return null;
                        ((Battle)ctx.battle).Emit("dollSwitch", M("unit", unit, "reason", "skill", "done", false));
                        return null;
                    },
                },
                "trait", M("dollNoAttack", true),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double slow = KitShared5.Num(G5(t0, "move_speed"));
                        double scale = KitShared5.Num(G5(t0, "atk_scale"));
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            if (!(unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv))
                                || (unit.trait.TryGetValue("dollSwitching", out var ds) && Json.Truthy(ds)) || slow == 0) return;
                            foreach (var e in battle.UnitsInGrid(unit, aroundGrid, "enemy"))
                                if (!e.isFlying)
                                    battle.AddBuff(e, M("key", "ghost2:embrace", "duration", KitShared5.AURA_DUR,
                                        "mods", M("moveMul", Math.Max(0, 1 + slow))));
                        });
                        KitShared5.WhileOn(battle, unit, 1, () =>
                        {
                            if (!(unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv))
                                || (unit.trait.TryGetValue("dollSwitching", out var ds) && Json.Truthy(ds)) || !(scale > 0)) return;
                            foreach (var e in battle.UnitsInGrid(unit, aroundGrid, "enemy"))
                                if (!e.isFlying)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                                        "amount", unit.s.atk * scale, "type", "arts",
                                        "tags", KitShared.Tags("talent", "embrace"))));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double hp = KitShared5.Num(G5(t1, "max_hp"));
                        if (hp == 0) return;
                        battle.On("battleStart", (ctx, _) =>
                        {
                            var ps = battle.GetPlayer(unit.ownerId);
                            if (ps == null) return;
                            foreach (var a in ps.units)
                                if (KitShared5.IsOp(a) && KitShared5.IsAbyssal(a))
                                    battle.AddBuff(a, M("key", "ghost2:abyss", "mods", M("hpPct", hp),
                                        "persist", true, "allowDead", true));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == null || sid == "skchr_ghost2_2")
                        battle.On("fatal", (ctx, _) =>
                        {
                            var c = (FatalCtx)ctx;
                            if (ReferenceEquals(c.unit, unit) && unit.skill != null && unit.skill.active) c.prevented = true;
                        }, 10, unit);
                    if (sid == "skchr_ghost2_3")
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            var map = new Dictionary<Unit, bool>();
                            foreach (var t in c.targets)
                                if (t != null) map[t] = t.hpRatio >= unit.hpRatio - 1e-9;
                            unit.mem["ghostHeavy"] = map;
                        }, -100, unit);
                    double hpUp = KitShared5.Num(G5(tb, "max_hp"));
                    if (hpUp != 0)
                        KitShared5.WhileOn(battle, unit, 0.2, () =>
                        {
                            if (unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv))
                                battle.AddBuff(unit, M("key", "ghost2:moduleY", "duration", 0.3, "mods", M("hpPct", hpUp)));
                        });
                    double atk = KitShared5.Num(G5(tb, "atk"));
                    if (atk != 0)
                        KitShared5.WhileOn(battle, unit, 0.2, () =>
                        {
                            if (unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv))
                                battle.AddBuff(unit, M("key", "ghost2:module", "duration", 0.3, "mods", M("atkPct", atk)));
                        });
                }));
        }

        // =============================================================================================================
        // 5_14 凛御银灰
        static Dictionary<string, object> Svash2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var grid = KitShared5.SkillGrid(chess, def) ?? KitShared.L(KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0));
            string eyeId = (G5(G5(chess, "skill"), "overrideTokenKey") as string)
                           ?? (G5(KitShared5.TalentRec(chess, 0), "tokenKey") as string)
                           ?? "token_10057_svash2_eagle2";
            double n = Math.Max(1, KitShared5.Num(G5(bb, "max_target"), 6));
            double maxStacks = Math.Max(1, KitShared5.Num(G5(bb, "max_stack_cnt"), 2));
            var PREF = new[] { "WARRIOR", "CASTER", "SNIPER" };
            bool IsKjerag(Unit u) => KitShared5.InFaction(u, "kjeragShip", "kjerag");

            (List<Unit> waiting, List<Unit> right, List<Unit> left, Unit pick) WaitingArea(Battle battle, Unit unit)
            {
                double eye = KitShared5.Num(unit.mem.TryGetValue("eyeCost", out var ev) ? ev : null);
                var waiting = battle.allyUnits
                    .Where(a => KitShared5.IsOp(a) && !ReferenceEquals(a, unit)
                        && Equals(a.ownerId, unit.ownerId) && !a.alive && !a.removed)
                    .ToList();
                double CostOf(Unit a) => a.@base.TryGetValue("cost", out var c) ? c : 0;
                var right = waiting.Where(a => CostOf(a) >= eye)
                    .OrderBy(CostOf).ThenBy(a => a.id).ToList();
                var left = waiting.Where(a => CostOf(a) < eye)
                    .OrderByDescending(CostOf).ThenByDescending(a => a.id).ToList();
                var pick = right.FirstOrDefault(a => a.def != null && PREF.Contains(G5(a.def, "profession") as string))
                           ?? right.FirstOrDefault() ?? left.FirstOrDefault();
                return (waiting, right, left, pick);
            }

            void CutCost(Unit a, double v)
            {
                if (a == null || !(v > 0)) return;
                if (!(a.mem.TryGetValue("svashCostBase", out var cb) && cb != null))
                {
                    cb = a.@base["cost"];
                    a.mem["svashCostBase"] = cb;
                }
                a.@base["cost"] = Math.Max(0, a.@base["cost"] - v);
            }

            void Slash(Battle battle, Unit caster, double atk)
            {
                foreach (var e in KitShared5.EnemiesInGrid(battle, caster, grid, (int)n, true))
                {
                    battle.DealDamage(caster, e, battle.MakeDamage(M(
                        "amount", atk * KitShared5.Num(G5(bb, "atk_scale"), 1), "type", "phys", "isSkill", true,
                        "tags", KitShared.Tags("skill", "svash2"))));
                    if (!e.alive) continue;
                    battle.ApplyStatus(e, "cold", new StatusOpts { duration = KitShared5.Num(G5(bb, "cold")), source = caster });
                    battle.ApplyStatus(e, "reveal", new StatusOpts { duration = KitShared5.Num(G5(bb, "cold")), source = caster });
                }
                var fwd = caster.fwd;
                battle.Fx("aoe", M("x", caster.x + fwd.c * 1.5, "y", caster.y + fwd.r * 1.5,
                    "id", (double)caster.id, "r", 2.0, "skill", "svash2"));
            }

            var skill = new SkillSpec
            {
                kind = "charges",
                onStart = ctx =>
                {
                    var battle = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    Slash(battle, unit, unit.s.atk);
                    var wa = WaitingArea(battle, unit);
                    CutCost(wa.pick, KitShared5.Num(G5(bb, "cost")));
                    foreach (var a in wa.left)
                        a.mem["svashCasts"] = Math.Min(maxStacks,
                            KitShared5.Num(a.mem.TryGetValue("svashCasts", out var cv) ? cv : null) + 1);
                    return null;
                },
            };

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_svash2_2", () => skill),
                    ("skchr_svash2_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        trigger = "SP_FULL",
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            battle.AddDp(unit.ownerId, KitShared5.Num(G5(bb, "cost")));
                            var wa = WaitingArea(battle, unit);
                            CutCost(wa.pick, KitShared5.Num(G5(bb, "svash2_s_1[deck].cost")));
                            if (wa.pick != null)
                                wa.pick.mem["svashShield"] = unit.s.maxHp * KitShared5.Num(G5(bb, "svash2_s_1[deck].shield"));
                            battle.Fx("aoe", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "r", 1.0, "skill", "svash2Plan"));
                            return null;
                        },
                    }),
                    ("skchr_svash2_3", () => new SkillSpec
                    {
                        kind = "duration",
                        targeting = KitShared5.SkillRange(chess, def, t => t.canHitFly = true),
                        attack = M(
                            "atkScale", KitShared5.Num(G5(bb, "bird_atk_scale"), 1),
                            "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                var target = hc.target;
                                if (target == null || !target.alive || target.side != "enemy") return null;
                                double v = KitShared5.Num(G5(bb, "damage_scale"), 1) - 1;
                                if (v > 0)
                                    hc.battle.ApplyStatus(target, "fragile", new StatusOpts
                                    {
                                        duration = KitShared5.Num(G5(bb, "weak[limit]"), 2), value = v, source = hc.unit,
                                    });
                                return null;
                            })),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            battle.AddDp(unit.ownerId, KitShared5.Num(G5(bb, "svash2_s_3[start_cost].cost")));
                            unit.mem["svashDpAcc"] = 0.0;
                            unit.mem["svashReveal"] = KitShared5.AURA_IV;
                            if (!(unit.mem.TryGetValue("svashSwapped", out var sw) && Json.Truthy(sw)))
                            {
                                unit.mem["svashSwapped"] = true;
                                var wa = WaitingArea(battle, unit);
                                double BaseCost(Unit a) => KitShared5.Num(a.mem.TryGetValue("svashCostBase", out var cb) ? cb : null, a.@base["cost"]);
                                var byCost = wa.waiting.OrderByDescending(BaseCost).ThenBy(a => a.id).ToList();
                                var hi = byCost.FirstOrDefault(a => a.def != null && PREF.Contains(G5(a.def, "profession") as string))
                                         ?? byCost.FirstOrDefault();
                                var lo = byCost.Where(a => !ReferenceEquals(a, hi)).LastOrDefault();
                                if (hi != null && lo != null && BaseCost(hi) != BaseCost(lo))
                                {
                                    double ch = BaseCost(hi), cl = BaseCost(lo);
                                    if (hi.mem.TryGetValue("svashCostBase", out var hb) && hb != null)
                                    {
                                        hi.@base["cost"] = Math.Max(0, cl - (KitShared5.Num(hb) - hi.@base["cost"]));
                                        hi.mem["svashCostBase"] = cl;
                                    }
                                    else hi.@base["cost"] = cl;
                                    if (lo.mem.TryGetValue("svashCostBase", out var lb) && lb != null)
                                    {
                                        lo.@base["cost"] = Math.Max(0, ch - (KitShared5.Num(lb) - lo.@base["cost"]));
                                        lo.mem["svashCostBase"] = ch;
                                    }
                                    else lo.@base["cost"] = ch;
                                }
                            }
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            double iv = Math.Max(0.1, KitShared5.Num(G5(bb, "svash2_s_3[cost].interval"), 2));
                            unit.mem["svashDpAcc"] = KitShared5.Num(unit.mem["svashDpAcc"]) + ctx.dt;
                            int guard = 0;
                            while (KitShared5.Num(unit.mem["svashDpAcc"]) >= iv - 1e-9 && guard++ < KitShared.STEP_PER_TICK)
                            {
                                unit.mem["svashDpAcc"] = KitShared5.Num(unit.mem["svashDpAcc"]) - iv;
                                battle.AddDp(unit.ownerId, KitShared5.Num(G5(bb, "svash2_s_3[cost].cost"), 1));
                            }
                            unit.mem["svashReveal"] = KitShared5.Num(unit.mem["svashReveal"]) + ctx.dt;
                            if (KitShared5.Num(unit.mem["svashReveal"]) < KitShared5.AURA_IV - 1e-9) return null;
                            unit.mem["svashReveal"] = 0.0;
                            foreach (var e in KitShared5.EnemiesInGrid(battle, unit, grid, 0, true))
                                battle.ApplyStatus(e, "reveal", new StatusOpts
                                {
                                    duration = KitShared5.AURA_DUR, source = unit,
                                });
                            return null;
                        },
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double sp = KitShared5.Num(G5(t0, "sp"));
                        double mul = KitShared5.Num(G5(t0, "respawn_time"), 1);
                        bool Left(Unit a) => KitShared5.IsOp(a) && Equals(a.ownerId, unit.ownerId)
                            && (ReferenceEquals(a, unit) || a.@base["cost"] < KitShared5.Num(unit.mem.TryGetValue("eyeCost", out var ev) ? ev : null));
                        battle.On("battleStart", (ctx, _) =>
                        {
                            if (!KitShared5.On(unit) || !(sp > 0)) return;
                            foreach (var a in battle.Allies(unit.ownerId))
                                if (Left(a) && a.skill != null) a.skill.GainSp(sp, "talent");
                        }, 0, unit);
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var a = G5(c, "unit") as Unit;
                            if (a == null || Json.Truthy(G5(c, "initial")) || !Left(a)) return;
                            if (!(ReferenceEquals(a, unit) || KitShared5.On(unit))) return;
                            if (sp > 0 && a.skill != null) a.skill.GainSp(sp, "talent");
                        }, 0, unit);
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var a = G5(c, "unit") as Unit;
                            if (a == null || !Left(a) || a.removed) return;
                            if (!(ReferenceEquals(a, unit) || KitShared5.On(unit))) return;
                            if (double.IsNaN(a.respawnAt) || double.IsInfinity(a.respawnAt)) return;
                            if (!(mul > 0 && mul < 1)) return;
                            a.respawnAt = a.deathAt + (a.respawnAt - a.deathAt) * mul;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double defv = KitShared5.Num(G5(t1, "def"));
                        double regen = KitShared5.Num(G5(t1, "hp_recovery_per_sec_by_max_hp_ratio"));
                        double after = KitShared5.Num(G5(t1, "interval"), 15);
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            double m = battle.time - unit.deployedAt >= after - 1e-9 ? 2 : 1;
                            foreach (var a in battle.Allies())
                                if (KitShared5.IsOp(a) && IsKjerag(a))
                                    battle.AddBuff(a, M("key", "svash2:snow", "duration", KitShared5.AURA_DUR,
                                        "mods", Mod5("defFlat", defv * m, "hpRegenRatio", regen * m)));
                        });
                        battle.On("beforeStatus", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var target = G5(c, "target") as Unit;
                            if ((G5(c, "status") as string) == "freeze" && target != null && target.side == "ally"
                                && target.FindBuff("svash2:snow") != null)
                                c["cancel"] = true;
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    var tok = battle.TokenDef(eyeId, unit);
                    unit.mem["eyeCost"] = KitShared5.Num(G5(G5(tok, "stats"), "cost"), 14);
                    if (SID5(chess, def) == "skchr_svash2_3")
                    {
                        // 0.4：PRTS 备注「可对空」——数据的 ACTIVE_RANGE 用单位自身（近战 PIONEER canHitFly=false）判定，
                        // 纯空军波次会让技能永远不开；用内容触发范围（对空 profile）补上，与赤刃明霄陈 S3 同法。
                        unit.skill.AddTriggerRange((b, u) => new object[]
                        {
                            new TriggerRangeEntry
                            {
                                keys = Targeting.AbsoluteRangeKeys(grid, u.tileR, u.tileC, u.dir, u.s.baseRangeExtend),
                                profile = new UnitProfile { canHitFly = true },
                            },
                        });
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.targets.Count == 0) return;
                            var main = c.targets[0];
                            int Lat(double r, double cc) => Dir.ToLocal((int)Math.Floor(r + 0.5) - unit.tileR,
                                (int)Math.Floor(cc + 0.5) - unit.tileC, unit.dir).r;
                            int l0 = Lat(main.y, main.x);
                            bool OnLine(Unit e) => Body.BodyKeys((IBodyUnit)e).Any(k =>
                                Dir.ToLocal((int)Math.Floor((double)(k / Constants.COLS)) - unit.tileR,
                                    (k % Constants.COLS) - unit.tileC, unit.dir).r == l0);
                            var line = battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true })
                                .Where(e => !ReferenceEquals(e, main) && OnLine(e)).ToList();
                            if (line.Count > 0) c.targets = new List<Unit> { main }.Concat(line).ToList();
                        }, 10, unit);
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var a = G5(c, "unit") as Unit;
                        if (a == null || !KitShared5.IsOp(a) || !Equals(a.ownerId, unit.ownerId)) return;
                        if (a.mem.TryGetValue("svashCostBase", out var cb) && cb != null)
                        {
                            a.@base["cost"] = KitShared5.Num(cb);
                            a.mem["svashCostBase"] = null;
                        }
                        double shield = KitShared5.Num(a.mem.TryGetValue("svashShield", out var sv) ? sv : null);
                        if (shield > 0 && !Json.Truthy(G5(c, "initial")))
                        {
                            battle.AddBuff(a, M("key", "svash2:barrier", "shield", shield, "visible", true));
                            a.mem["svashShield"] = 0.0;
                        }
                        double casts = KitShared5.Num(a.mem.TryGetValue("svashCasts", out var cvs) ? cvs : null);
                        if (casts > 0 && !Json.Truthy(G5(c, "initial")))
                        {
                            a.mem["svashCasts"] = 0.0;
                            for (int i = 0; i < (int)casts; i++) Slash(battle, a, a.s.atk);
                        }
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 5_15 引星棘刺
        static readonly ConditionalWeakTable<Battle, Dictionary<int, double>> ROAD_CACHE
            = new ConditionalWeakTable<Battle, Dictionary<int, double>>();

        static double StraightRun(Battle battle, int r, int c)
        {
            var m = ROAD_CACHE.GetValue(battle, b =>
            {
                var map = new Dictionary<int, double>();
                var g = b.grid;
                var R = b.rect ?? Geo.NORMAL_RECT;
                bool Pass(int rr, int cc) => g.GroundPassable(rr, cc, true);
                for (int rr = R.r0; rr <= R.r1; rr++)
                    for (int cc = R.c0; cc <= R.c1; cc++)
                    {
                        if (!Pass(rr, cc)) continue;
                        int h = 1, v = 1;
                        for (int k = cc - 1; k >= R.c0 && Pass(rr, k); k--) h++;
                        for (int k = cc + 1; k <= R.c1 && Pass(rr, k); k++) h++;
                        for (int k = rr - 1; k >= R.r0 && Pass(k, cc); k--) v++;
                        for (int k = rr + 1; k <= R.r1 && Pass(k, cc); k++) v++;
                        map[rr * Constants.COLS + cc] = Math.Max(h, v);
                    }
                return map;
            });
            return m.TryGetValue(r * Constants.COLS + c, out var d) ? d : 0;
        }

        static Dictionary<string, object> Thorn2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tm = TBB5(chess, -1);
            string sid = SID5(chess, def);
            double baseDur = KitShared5.Num(G5(bb, "projectile_delay_time"), KitShared5.Num(G5(bb, "remaining_time"), 12));
            double r0 = KitShared5.Num(G5(bb, "projectile_range"), 1.1);
            double grow = KitShared5.Num(G5(bb, "value"));
            double speed = KitShared5.Num(G5(bb, "projectile_move_speed"));
            double healMul = Math.Max(0, KitShared5.Num(G5(bb, "heal_scale"), 1));

            double Ramp(object b, object per, object max, double steps)
            {
                double v = KitShared5.Num(b) + KitShared5.Num(per) * steps;
                double mx = KitShared5.Num(max, v);
                return mx < KitShared5.Num(b) ? Math.Max(mx, v) : Math.Min(mx, v);
            }

            double Extend(Battle battle, Unit unit)
                => battle.AlliesInGrid(unit).Any(a => !ReferenceEquals(a, unit) && KitShared5.IsOp(a))
                    ? Math.Min(KitShared5.Num(G5(t0, "projectile_extend")),
                        KitShared5.Num(G5(t0, "projectile_extend_max"), double.PositiveInfinity))
                    : 0;

            void TickSpecial(Battle battle, Unit unit, Dictionary<string, object> z, Dictionary<Unit, double> seaHits)
            {
                if ((G5(z, "type") as string) == "guard")
                {
                    double zr = KitShared5.Num(G5(z, "r")), zc = KitShared5.Num(G5(z, "c"));
                    bool InZone(Unit a) => Math.Abs(a.tileR - zr) <= 1 && Math.Abs(a.tileC - zc) <= 1;
                    var allies = battle.AlliesFor(unit).Where(InZone).ToList();
                    if (!(z.TryGetValue("defKey", out var dk) && dk != null))
                    {
                        double seq = KitShared5.Num(unit.mem.TryGetValue("bastionSeq", out var bs) ? bs : null) + 1;
                        unit.mem["bastionSeq"] = seq;
                        dk = "thorn2:bastion:" + unit.id + ":" + (int)seq;
                        z["defKey"] = dk;
                    }
                    foreach (var a in allies)
                        battle.AddBuff(a, M("key", (string)dk, "duration", KitShared5.AURA_DUR,
                            "mods", Mod5("defFlat", KitShared5.Num(G5(bb, "def")))));
                    if (KitShared5.Num(G5(z, "acc")) >= 1 - 1e-9)
                    {
                        z["acc"] = KitShared5.Num(G5(z, "acc")) - 1;
                        double regen = unit.s.atk * KitShared5.Num(G5(bb, "hp_recovery_per_sec_ratio"));
                        if (regen > 0)
                            foreach (var a in allies)
                                battle.AddBuff(a, M("key", G5(z, "key"), "duration", 1 + 2 * battle.dt, "source", unit,
                                    "mods", M("hpRegen", regen)));
                    }
                    return;
                }
                var anchor = G5(z, "anchor") as Unit;
                if (anchor != null && anchor.alive && anchor.deployed) { z["x"] = anchor.x; z["y"] = anchor.y; }
                double iv = Math.Max(0.1, KitShared5.Num(G5(bb, "interval"), 1));
                double steps = Math.Min(Math.Max(0, KitShared5.Num(G5(bb, "max_stack_cnt"), 15)),
                    Math.Floor((KitShared5.Num(G5(z, "t")) - KitShared5.AURA_IV + 1e-9) / iv));
                var foes = battle.FoesInRadius(KitShared5.Num(G5(z, "x")), KitShared5.Num(G5(z, "y")), KitShared5.RING1);
                foreach (var e in foes)
                    seaHits[e] = Math.Max(seaHits.TryGetValue(e, out var prev) ? prev : -1, steps);
                if (KitShared5.Num(G5(z, "acc")) >= iv - 1e-9)
                {
                    z["acc"] = KitShared5.Num(G5(z, "acc")) - iv;
                    double scale = Ramp(G5(bb, "atk_scale"), G5(bb, "atk_scale_per_interval"), G5(bb, "max_atk_scale"), steps);
                    z["burn"] = M("foes", foes, "scale", scale);
                }
            }

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_thorn2_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        trigger = new TriggerSpec { rule = "SP_FULL" },
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var t = battle.AlliesInGrid(unit).Where(a => a.hp > 0)
                                .OrderBy(a => a.hpRatio).ThenByDescending(a => a.deploySeq).ThenBy(a => a.id)
                                .FirstOrDefault();
                            if (t == null) return null;
                            double seq = KitShared5.Num(unit.mem.TryGetValue("zoneSeq", out var zs) ? zs : null) + 1;
                            unit.mem["zoneSeq"] = seq;
                            string key = "thorn2:guard:" + unit.id + ":" + (int)seq;
                            var z = M("type", "guard", "r", (double)t.tileR, "c", (double)t.tileC,
                                "x", t.x, "y", t.y, "t", 0.0, "acc", 0.0,
                                "dur", KitShared5.Num(G5(bb, "projectile_delay_time"), 6) + Extend(battle, unit), "key", key);
                            var zones = unit.mem.TryGetValue("zones", out var zv) ? zv as List<object> : null;
                            if (zones == null) { zones = new List<object>(); unit.mem["zones"] = zones; }
                            zones.Add(z);
                            battle.Fx("zone", M("x", t.x, "y", t.y, "id", (double)unit.id, "r", KitShared5.RING1,
                                "duration", KitShared5.Num(G5(z, "dur"))));
                            return null;
                        },
                    }),
                    ("skchr_thorn2_3", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var ops = battle.Allies(unit.ownerId).Where(a => KitShared5.IsOp(a) && a.hp > 0)
                                .OrderBy(a => a.s.blockCnt).ThenBy(a => KitShared5.Dist(a, unit)).ThenBy(a => a.id)
                                .Take((int)Math.Max(1, KitShared5.Num(G5(bb, "max_target_token"), 3)))
                                .ToList();
                            double dur = KitShared5.Num(G5(bb, "projectile_delay_time"), 19) + Extend(battle, unit);
                            foreach (var a in ops)
                            {
                                var zones = unit.mem.TryGetValue("zones", out var zv) ? zv as List<object> : null;
                                if (zones == null) { zones = new List<object>(); unit.mem["zones"] = zones; }
                                zones.Add(M("type", "sea", "anchor", a, "x", a.x, "y", a.y, "t", 0.0,
                                    "acc", Math.Max(0.1, KitShared5.Num(G5(bb, "interval"), 1)) - KitShared5.AURA_IV,
                                    "dur", dur));
                                battle.Fx("zone", M("x", a.x, "y", a.y, "id", (double)unit.id, "r", KitShared5.RING1,
                                    "duration", dur));
                            }
                            return null;
                        },
                    })),
                "skill", new SkillSpec
                {
                    kind = KitShared5.MaxCharges(chess, def) > 1 ? "charges" : "instant",
                    allyTargets = true,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var list = battle.EnemiesInKeys(unit.rangeKeys, unit, unit.profile);
                        Targeting.SortEnemyTargets(battle, unit, list, null);
                        Unit t = list.FirstOrDefault(e => !e.isFlying) ?? list.FirstOrDefault()
                                 ?? battle.AllyTargetsInKeys(unit.rangeKeys, unit).FirstOrDefault();
                        double tx, ty;
                        if (t != null) { tx = t.x; ty = t.y; }
                        else
                        {
                            int bestD = int.MinValue, bx = 0, by = 0;
                            bool found = false;
                            foreach (var k in unit.rangeKeys ?? new List<int>())
                            {
                                int rr = k / Constants.COLS, cc = k % Constants.COLS;
                                if (!battle.grid.InRect(rr, cc)) continue;
                                var loc = Dir.ToLocal(rr - unit.tileR, cc - unit.tileC, unit.dir);
                                if (loc.r != 0) continue;
                                if (loc.c > 0 && (!found || loc.c > bestD)) { bestD = loc.c; bx = cc; by = rr; found = true; }
                            }
                            if (!found) return null;
                            tx = bx; ty = by;
                        }
                        double extra = battle.AlliesInGrid(unit).Any(a => !ReferenceEquals(a, unit) && KitShared5.IsOp(a))
                            ? Math.Min(KitShared5.Num(G5(t0, "projectile_extend")),
                                KitShared5.Num(G5(t0, "projectile_extend_max"), double.PositiveInfinity))
                            : 0;
                        double dx = tx - unit.x, dy = ty - unit.y;
                        double len = DetMath.Hypot(dx, dy);
                        if (len == 0) len = 1;
                        double seq = KitShared5.Num(unit.mem.TryGetValue("zoneSeq", out var zs) ? zs : null) + 1;
                        unit.mem["zoneSeq"] = seq;
                        string key = "thorn2:" + unit.id + ":" + (int)seq;
                        var z = M("x", tx, "y", ty, "vx", dx / len * speed, "vy", dy / len * speed,
                            "t", 0.0, "acc", 0.0, "dur", baseDur + extra, "key", key);
                        var zones = unit.mem.TryGetValue("zones", out var zv) ? zv as List<object> : null;
                        if (zones == null) { zones = new List<object>(); unit.mem["zones"] = zones; }
                        zones.Add(z);
                        battle.Fx("zone", M("x", z["x"], "y", z["y"], "id", (double)unit.id, "r", r0,
                            "duration", KitShared5.Num(G5(z, "dur")), "key", key));
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                        KitShared5.PermBuff(battle, unit, "thorn2:mind",
                            M("atkPct", KitShared5.Num(G5(t0, "atk"))))),
                    Talent((battle, unit) =>
                    {
                        double cnt = KitShared5.Num(G5(t1, "cnt"), 6);
                        double ally = KitShared5.Num(G5(t1, "attack_speed_ally"));
                        double allyX = KitShared5.Num(G5(t1, "attack_speed_ally_extra"));
                        double foe = KitShared5.Num(G5(t1, "attack_speed_enemy"));
                        double foeX = KitShared5.Num(G5(t1, "attack_speed_enemy_extra"));
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            foreach (var a in battle.AlliesFor(unit))
                            {
                                double v = ally + (StraightRun(battle, a.tileR, a.tileC) >= cnt ? allyX : 0);
                                if (v != 0)
                                    battle.AddBuff(a, M("key", "thorn2:vision", "duration", KitShared5.AURA_DUR,
                                        "mods", M("aspd", v)));
                            }
                            foreach (var e in battle.enemies)
                            {
                                if (!e.alive || e.hidden) continue;
                                double v = foe + (StraightRun(battle, (int)Math.Floor(e.y + 0.5), (int)Math.Floor(e.x + 0.5)) >= cnt ? foeX : 0);
                                if (v != 0)
                                    battle.AddBuff(e, M("key", "thorn2:vision", "duration", KitShared5.AURA_DUR,
                                        "mods", M("aspd", v)));
                            }
                        });
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double sp = KitShared5.Num(G5(tm, "sp_recovery_per_sec"));
                    if (sid == "skchr_thorn2_3")
                    {
                        var g = KitShared5.SkillGrid(chess, def);
                        if (g != null) { unit.rangeGrid = g; battle.RefreshRange(unit); }
                    }
                    battle.Every(KitShared5.AURA_IV, (b, __) =>
                    {
                        var zones = unit.mem.TryGetValue("zones", out var zv) ? zv as List<object> : null;
                        if (zones == null || zones.Count == 0) return;
                        var R = b.rect ?? Geo.NORMAL_RECT;
                        var seaHits = new Dictionary<Unit, double>();
                        foreach (var zo in zones)
                        {
                            if (!(zo is Dictionary<string, object> z)) continue;
                            z["t"] = KitShared5.Num(G5(z, "t")) + KitShared5.AURA_IV;
                            z["acc"] = KitShared5.Num(G5(z, "acc")) + KitShared5.AURA_IV;
                            if (G5(z, "type") != null) { TickSpecial(b, unit, z, seaHits); continue; }
                            z["x"] = Math.Max(R.c0, Math.Min(R.c1, KitShared5.Num(G5(z, "x")) + KitShared5.Num(G5(z, "vx")) * KitShared5.AURA_IV));
                            z["y"] = Math.Max(R.r0, Math.Min(R.r1, KitShared5.Num(G5(z, "y")) + KitShared5.Num(G5(z, "vy")) * KitShared5.AURA_IV));
                            double rr = r0 + grow * KitShared5.Num(G5(z, "t"));
                            var foes = b.FoesInRadius(KitShared5.Num(G5(z, "x")), KitShared5.Num(G5(z, "y")), rr)
                                .Where(e => !e.isFlying).ToList();
                            foreach (var e in foes)
                                b.AddBuff(e, M("key", "thorn2:rot", "duration", KitShared5.AURA_DUR,
                                    "mods", M("healingTakenMul", healMul)));
                            if (KitShared5.Num(G5(z, "acc")) >= 1 - 1e-9)
                            {
                                z["acc"] = KitShared5.Num(G5(z, "acc")) - 1;
                                foreach (var e in foes)
                                    b.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                        "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")), "type", "arts",
                                        "isSkill", true, "tags", KitShared.Tags("skill", "alchemy"))));
                                foreach (var a in b.AllyTargetsInRadius(KitShared5.Num(G5(z, "x")), KitShared5.Num(G5(z, "y")), rr, unit))
                                    b.DealDamage(unit, a, Damage.MakeDamageInfo(M(
                                        "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")), "type", "arts",
                                        "isSkill", true, "tags", KitShared.Tags("skill", "alchemy"))));
                                double regen = unit.s.atk * KitShared5.Num(G5(bb, "hp_recovery_per_sec_ratio_chr"));
                                if (regen > 0)
                                    foreach (var a in b.AlliesInRadius(KitShared5.Num(G5(z, "x")), KitShared5.Num(G5(z, "y")), rr, null))
                                        if (b.AllySelectable(a, unit))
                                            b.AddBuff(a, M("key", G5(z, "key") + ":regen",
                                                "duration", 1 + 2 * b.dt, "source", unit,
                                                "mods", M("hpRegen", regen)));
                                b.Fx("zone", M("x", z["x"], "y", z["y"], "id", (double)unit.id, "r", rr,
                                    "duration", Math.Max(0, KitShared5.Num(G5(z, "dur")) - KitShared5.Num(G5(z, "t"))),
                                    "key", G5(z, "key")));
                            }
                        }
                        foreach (var kv in seaHits)
                        {
                            var e = kv.Key;
                            if (!e.alive) continue;
                            b.AddBuff(e, M("key", "thorn2:sea", "duration", KitShared5.AURA_DUR, "visible", true,
                                "mods", Mod5(
                                    "atkPct", Ramp(G5(bb, "atk"), G5(bb, "atk_per_interval"), G5(bb, "max_atk"), kv.Value),
                                    "defPct", Ramp(G5(bb, "def"), G5(bb, "def_per_interval"), G5(bb, "max_def"), kv.Value),
                                    "resMul", 1 + Ramp(G5(bb, "magic_resistance"), G5(bb, "magic_resistance_per_interval"),
                                        G5(bb, "max_magic_resistance"), kv.Value))));
                        }
                        foreach (var zo in zones)
                        {
                            if (!(zo is Dictionary<string, object> z)) continue;
                            var burn = G5(z, "burn") as Dictionary<string, object>;
                            if (burn == null) continue;
                            var hitFoes = G5(burn, "foes") as List<Unit>;
                            if (hitFoes != null)
                                foreach (var e in hitFoes)
                                    if (e.alive)
                                        b.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                            "amount", unit.s.atk * KitShared5.Num(G5(burn, "scale")), "type", "arts",
                                            "isSkill", true, "tags", KitShared.Tags("skill", "mySea"))));
                            z["burn"] = null;
                        }
                        var keep = zones.Where(zo => zo is Dictionary<string, object> z
                            && KitShared5.Num(G5(z, "t")) < KitShared5.Num(G5(z, "dur")) - 1e-9).ToList();
                        unit.mem["zones"] = keep;
                        if (Json.Truthy(G5(chess, "isGolden")) && sp > 0 && KitShared5.On(unit) && keep.Count > 0)
                            b.AddBuff(unit, M("key", "thorn2:module", "duration", KitShared5.AURA_DUR,
                                "mods", M("spRecoveryFlat", sp)));
                    }, unit);
                }));
        }

        // =============================================================================================================
        // 5_16 白面鸮（隐藏）
        static Dictionary<string, object> Plosis5(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    heal = true,
                    mods = Mod5("batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => KitShared5.SpAura(battle, unit,
                        KitShared5.Num(G5(t0, "sp_recovery_per_sec")), _ => true))),
                "install", (Action<Battle, Unit>)((battle, unit) => KitShared5.ModuleRangeUp(battle, unit, chess)));
        }

        // =============================================================================================================
        // 5_17 山
        static Dictionary<string, object> F12yin(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            string sid = SID5(chess, def);
            double critScale = KitShared5.Num(G5(t0, "atk_scale"), 1);
            double CritProb(Unit u) => sid == "skchr_f12yin_3" && u.skill != null && u.skill.active
                ? KitShared5.Num(G5(bb, "talent@prob"), KitShared5.Num(G5(t0, "prob")))
                : KitShared5.Num(G5(t0, "prob"));
            var skill = new SkillSpec
            {
                kind = "toggle",
                allyTargets = false,
                mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                    "defPct", KitShared5.Num(G5(bb, "def")),
                    "blockCnt", KitShared5.Num(G5(bb, "block_cnt")),
                    "hpRegenRatio", KitShared5.Num(G5(bb, "hp_recovery_per_sec_by_max_hp_ratio"))),
                targeting = KitShared5.SkillGrid(chess, def) != null
                    ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                attack = M("hitAllBlocked", true),
            };
            return M(
                "skills", KitShared5.Skills(
                    ("skchr_f12yin_2", () => skill),
                    ("skchr_f12yin_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        attack = M("atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1),
                            "maxTargets", Math.Max(1, KitShared5.Num(G5(bb, "max_target"), 2))),
                    }),
                    ("skchr_f12yin_3", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                            "batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                        targeting = KitShared5.SkillRange(chess, def, t =>
                            t.maxTargets = Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 3))),
                        attack = M(
                            "hits", 2.0,
                            "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                var target = hc.target;
                                if (hc.kind != "main" || target == null || !target.alive || target.side != "enemy") return null;
                                (hc.battle as Battle)?.Push(target, KitShared5.Num(G5(bb, "attack@force"), 1), M("from", hc.unit));
                                return null;
                            })),
                    })),
                "skill", skill,
                "trait", M(
                    "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) =>
                        u.mem.TryGetValue("crit", out var cv) && Json.Truthy(cv) ? critScale : 1),
                    "afterHit", (Func<IAiBattle, Unit, Unit, AfterHitCtx, object>)((b, u, t, hc) =>
                    {
                        if (!(u.mem.TryGetValue("crit", out var cv) && Json.Truthy(cv))) return null;
                        if (t == null || !t.alive || KitShared5.Num(G5(t0, "atk")) == 0) return null;
                        (b as Battle)?.AddBuff(t, M("key", "f12yin:punch", "duration", KitShared5.Num(G5(t0, "duration"), 3),
                            "mods", M("atkPct", KitShared5.Num(G5(t0, "atk"))), "visible", true, "status", "weaken"));
                        return null;
                    })),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit)) return;
                            double p = CritProb(unit);
                            bool crit = p > 0 && battle.rng.Chance(p);
                            unit.mem["crit"] = crit;
                            if (crit) KitShared3.FxAt(battle, "crit", unit);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => KitShared5.PermBuff(battle, unit, "f12yin:body",
                        M("defPct", KitShared5.Num(G5(t1, "def")), "dodgePhys", KitShared5.Num(G5(t1, "prob")))))),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (KitShared5.Num(G5(tb, "prob")) > 0)
                        KitShared5.PermBuff(battle, unit, "f12yin:moduleX", M("dodgePhys", KitShared5.Num(G5(tb, "prob"))));
                    double aspd = KitShared5.Num(G5(tb, "attack_speed"));
                    if (aspd == 0) return;
                    KitShared5.WhileOn(battle, unit, 0.2, () =>
                    {
                        if (unit.hpRatio > KitShared5.HALF_HP)
                            battle.AddBuff(unit, M("key", "f12yin:module", "duration", 0.3, "mods", M("aspd", aspd)));
                    });
                }));
        }

        // =============================================================================================================
        // 5_18 百炼嘉维尔（隐藏）
        static Dictionary<string, object> Gvial2b(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            double force = KitShared5.Num(G5(bb, "attack@force"), 1);
            double blockedMul = KitShared5.Num(G5(tb, "atk_scale"));
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                        "defPct", KitShared5.Num(G5(bb, "def")),
                        "blockCnt", KitShared5.Num(G5(bb, "block_cnt"))),
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                    attack = M("onHit", (Func<SkillHitCtx, object>)(hc =>
                    {
                        var b = hc.battle as Battle;
                        var target = hc.target;
                        if (b == null || target == null || !target.alive || target.side != "enemy" || target.blockedBy != null)
                            return null;
                        b.PullToFront(target, hc.unit, force);
                        return null;
                    })),
                },
                "trait", blockedMul > 1
                    ? M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) =>
                        t != null && t.blockedBy != null ? blockedMul : 1))
                    : null,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        void Apply()
                        {
                            double extra = Math.Max(0, unit.blocking.Count - 1);
                            if (KitShared5.Num(unit.mem.TryGetValue("axeN", out var an) ? an : null) == extra
                                && unit.FindBuff("gvial2:axe") != null) return;
                            unit.mem["axeN"] = extra;
                            battle.AddBuff(unit, M("key", "gvial2:axe",
                                "mods", Mod5("atkPct", KitShared5.Num(G5(t0, "atk")) + KitShared5.Num(G5(t0, "atk_add")) * extra,
                                    "defPct", KitShared5.Num(G5(t0, "def")) + KitShared5.Num(G5(t0, "def_add")) * extra)));
                        }
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) { unit.mem["axeN"] = -1.0; Apply(); }
                        }, 0, unit);
                        KitShared5.WhileOn(battle, unit, 0.2, Apply);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (!ReferenceEquals(c.target, unit)) return;
                            c.amount *= unit.hpRatio < KitShared5.Num(G5(t1, "hp_ratio"), 0.5)
                                ? KitShared5.Num(G5(t1, "heal_scale_2"), 1)
                                : KitShared5.Num(G5(t1, "heal_scale_1"), 1);
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 5_19 玛恩纳
        static Dictionary<string, object> Mlynar(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double AROUND_RADIUS = 1.5;
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            string sid = SID5(chess, def);
            double up = KitShared5.Num(G5(bb, "trait_up"), 1);
            double perKill = KitShared5.Num(G5(bb, "per_kill_reduce"));
            bool IsKazimierz(Unit u) => KitShared5.InFaction(u, "kazimierzShip", "kazimierz");

            void ApplyUp(Battle battle, Unit unit)
            {
                double ramp = KitShared5.Num(unit.trait.TryGetValue("ramp", out var rv) ? rv : null);
                double extra = unit.mem.TryGetValue("mlyUp", out var uv) && Json.Truthy(uv)
                    ? Math.Max(0, ramp * up + perKill * KitShared5.Num(unit.mem.TryGetValue("mlyKills", out var mk) ? mk : null)) - ramp
                    : 0;
                if (extra != 0) battle.AddBuff(unit, M("key", "mlynar:traitUp", "mods", M("atkPct", extra)));
                else battle.RemoveBuff(unit, "mlynar:traitUp");
            }

            void OwnKills(Battle battle, Unit unit, Action<Unit> onKill, Action onAttack = null)
            {
                var hit = new HashSet<Unit>();
                battle.On("damaged", (ctx, _) =>
                {
                    var c = (DamagedCtx)ctx;
                    if (!ReferenceEquals(c.source, unit) || c.target == null) return;
                    if (c.dmg != null && (c.dmg.isAttack || (c.dmg.tags != null && c.dmg.tags.Contains("mlynarOwn"))))
                        hit.Add(c.target);
                }, 1000, unit);
                battle.On("kill", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var killer = G5(c, "killer") as Unit;
                    var victim = G5(c, "victim") as Unit;
                    if (!ReferenceEquals(killer, unit) || victim == null || !hit.Contains(victim)) return;
                    if (victim.side != "enemy" || unit.skill == null || !unit.skill.active) return;
                    onKill(victim);
                }, 0, unit);
                battle.On("attack", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if (!ReferenceEquals(G5(c, "attacker"), unit)) return;
                    hit.Clear();
                    onAttack?.Invoke();
                }, 0, unit);
            }

            var skillGrid5 = KitShared5.SkillGrid(chess, def);
            var traitDmgMul = (Func<IAiBattle, Unit, Unit, double>)((b, u, t) =>
                KitShared5.Num(u.mem.TryGetValue("mlyNear", out var mn) ? mn : null) >= KitShared5.Num(G5(t0, "cnt"), 3)
                    ? KitShared5.Num(G5(t0, "atk_scale_up"), 1)
                    : KitShared5.Num(G5(t0, "atk_scale_base"), 1));

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_mlynar_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("defPct", KitShared5.Num(G5(bb, "def"))),
                        attack = M("atkScale", KitShared5.Num(G5(bb, "attack@atk_scale"), 1)),
                    }),
                    ("skchr_mlynar_2", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                        targeting = KitShared5.SkillRange(chess, def),
                        attack = M("atkScale", KitShared5.Num(G5(bb, "attack@atk_scale"), 1), "hits", 2.0),
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    targeting = new TargetingSpec
                    {
                        rangeGrid = skillGrid5,
                        canHitFly = true,
                    },
                    attack = M("atkScale", KitShared5.Num(G5(bb, "attack@atk_scale"), 1),
                        "maxTargets", Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 1))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["mlyUp"] = true;
                        unit.mem["mlyKills"] = 0.0;
                        unit.mem["mlyPending"] = 0.0;
                        ApplyUp(battle, unit);
                        battle.Fx("aoe", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "r", 2.0, "skill", "mlynar"));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["mlyUp"] = false;
                        unit.mem["mlyPending"] = 0.0;
                        battle.RemoveBuff(unit, "mlynar:traitUp");
                        return null;
                    },
                },
                "trait", M("dmgMul", traitDmgMul),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double dr = KitShared5.Num(G5(t0, "damage_resistance"));
                        KitShared5.WhileOn(battle, unit, 0.2, () =>
                        {
                            unit.mem["mlyNear"] = (double)battle.FoesInRadius(unit.x, unit.y, AROUND_RADIUS).Count;
                            if (dr > 0 && KitShared5.Num(unit.mem["mlyNear"]) >= KitShared5.Num(G5(t0, "cnt"), 3))
                                battle.AddBuff(unit, M("key", "mlynar:ranger", "duration", 0.3,
                                    "mods", M("dmgTakenMul", 1 - dr)));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        KitShared5.PermBuff(battle, unit, "mlynar:unmoved",
                            M("taunt", KitShared5.Num(G5(t1, "taunt_level"))));
                        double scale = KitShared5.Num(G5(t1, "atk_scale"));
                        if (!(scale > 0)) return;
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var a = c.target;
                            var src = c.source;
                            if (a == null || a.side != "ally" || !KitShared5.IsOp(a) || !IsKazimierz(a)
                                || !KitShared.ByEnemyAttack(c) || src == null || !src.alive) return;
                            if (!KitShared5.On(unit) || !ReferenceEquals(KitShared5.LeaderOf(battle, unit), unit)) return;
                            battle.DealDamage(unit, src, battle.MakeDamage(M(
                                "amount", unit.s.atk * scale, "type", "true", "canDodge", false,
                                "tags", KitShared.Tags("talent", "reflect"))));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_mlynar_2")
                    {
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["mlyKeep"] = false;
                        }, 0, unit);
                        OwnKills(battle, unit, v => unit.mem["mlyKeep"] = true);
                        battle.On("skillEnd", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            bool keep = unit.mem.TryGetValue("mlyKeep", out var kv) && Json.Truthy(kv);
                            unit.mem["mlyRamp"] = keep && (G5(c, "reason") as string) != "death"
                                ? (object)KitShared5.Num(unit.trait.TryGetValue("ramp", out var rv) ? rv : null)
                                : null;
                        }, 100, unit);
                        battle.On("skillEnd", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            if (!(unit.mem.TryGetValue("mlyRamp", out var rv) && rv != null)) return;
                            unit.trait["ramp"] = rv;
                            unit.mem["mlyRamp"] = null;
                            double ramp = KitShared5.Num(rv);
                            if (ramp > 0 && unit.alive)
                                battle.AddBuff(unit, M("key", "trait:libratorRamp", "mods", M("atkPct", ramp)));
                        }, -100, unit);
                    }
                    if (sid != null && sid != "skchr_mlynar_3") return;
                    OwnKills(battle, unit,
                        v => unit.mem["mlyPending"] = KitShared5.Num(unit.mem.TryGetValue("mlyPending", out var pv) ? pv : null) + 1,
                        () =>
                        {
                            double pending = KitShared5.Num(unit.mem.TryGetValue("mlyPending", out var pv) ? pv : null);
                            if (pending == 0 || !(unit.mem.TryGetValue("mlyUp", out var uv) && Json.Truthy(uv))) return;
                            unit.mem["mlyKills"] = KitShared5.Num(unit.mem.TryGetValue("mlyKills", out var kv) ? kv : null) + pending;
                            unit.mem["mlyPending"] = 0.0;
                            ApplyUp(battle, unit);
                        });
                    double extra = KitShared5.Num(G5(bb, "atk_scale"));
                    if (!(extra > 0)) return;
                    // 0.4：installInjuryAura —— 标记挂在每个敌人的 observeInjury 上（先于主伤害结算，
                    // 因此真实伤害可以先击杀目标、让本次普通攻击落空）。
                    string markKey = "mlynar:mark:" + unit.id;
                    void SyncMark(Unit e)
                    {
                        if (e == null || e.side != "enemy") return;
                        var held = e.FindBuff(markKey);
                        bool covers = KitShared5.On(unit) && unit.skill != null && unit.skill.active
                            && KitShared5.On(e) && KitShared5.InRange(unit, e);
                        if (covers)
                        {
                            if (held != null) return;
                            var mb = Buffs.MakeBuff(M("key", markKey, "source", unit));
                            mb.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                            {
                                var b2 = (Battle)bo;
                                var src = ev.source;
                                var tgt = ev.target;
                                var dmg = ev.dmg;
                                if (!KitShared5.On(unit) || unit.skill == null || !unit.skill.active
                                    || tgt == null || tgt.side != "enemy" || !tgt.alive || !KitShared5.InRange(unit, tgt)) return;
                                if (src == null || src.side != "ally" || !KitShared5.IsOp(src) || !IsKazimierz(src)) return;
                                if (dmg == null) return;
                                string at = Damage.DamageAttackType(dmg);
                                if (at != "NORMAL" && at != "SPLASH") return;
                                var tags = ReferenceEquals(src, unit) && dmg.isAttack
                                    ? KitShared.Tags("skill", "mlynarMark", "mlynarOwn")
                                    : KitShared.Tags("skill", "mlynarMark");
                                b2.DealDamage(unit, tgt, b2.MakeDamage(M(
                                    "amount", unit.s.atk * extra, "type", "true", "attackType", "ADDITION",
                                    "applyWay", "NONE", "calculation", "precomputed", "isSkill", true,
                                    "origin", dmg, "tags", tags)));
                            });
                            battle.AddBuff(e, mb);
                        }
                        else if (held != null) battle.RemoveBuff(e, held);
                    }
                    void SyncAllMarks() { foreach (var e in battle.enemies) SyncMark(e); }
                    battle.On("deploy", (_, __) => { SyncAllMarks(); }, 0, unit);
                    battle.On("death", (_, __) => { SyncAllMarks(); }, 0, unit);
                    battle.On("tick", (_, __) => { SyncAllMarks(); }, 0, unit);
                    battle.On("skillStart", (ctx, _) =>
                    {
                        if (ReferenceEquals((G5((Dictionary<string, object>)ctx, "unit") as Unit), unit)) SyncAllMarks();
                    }, 0, unit);
                    battle.On("skillEnd", (ctx, _) =>
                    {
                        if (ReferenceEquals((G5((Dictionary<string, object>)ctx, "unit") as Unit), unit)) SyncAllMarks();
                    }, 0, unit);
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (c.target != null) SyncMark(c.target);
                    }, 0, unit);
                    SyncAllMarks();
                }));
        }

        // =============================================================================================================
        // 5_20 安洁莉娜
        static Dictionary<string, object> Aglina(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double WEIGHTLESS_MASS = 1;
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tm = TBB5(chess, -1);
            string sid = SID5(chess, def);
            double RatioBat(object v) => KitShared5.Num(v) > 0 && KitShared5.Num(v) < 1
                ? KitShared5.Num(v) - 1
                : KitShared5.BatPct(v, chess);

            void Weightless(Battle battle, Unit unit)
            {
                double left = Math.Max(0.1, KitShared5.Num(unit.skill != null ? (object)unit.skill.timeLeft : null, 1));
                foreach (var e in battle.enemies)
                {
                    if (!e.alive || e.FindBuff("aglina:weightless") != null) continue;
                    battle.AddBuff(e, M("key", "aglina:weightless", "status", "weightless", "visible", true,
                        "duration", left, "data", M("src", unit),
                        "mods", M("massFlat", -WEIGHTLESS_MASS)));
                }
            }

            void EnemySpUp(Battle battle, Unit unit, string key, double sp)
            {
                if (!(sp > 0)) return;
                KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                {
                    if (battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }).Count > 0)
                        battle.AddBuff(unit, M("key", key, "duration", KitShared5.AURA_DUR,
                            "mods", M("spRecoveryFlat", sp)));
                });
            }

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_aglina_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                    }),
                    ("skchr_aglina_2", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("batPct", RatioBat(G5(bb, "base_attack_time"))),
                        attack = M("atkScale", KitShared5.Num(G5(bb, "damage_scale"), 1)),
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                    attack = M("maxTargets", Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 1))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        ctx.unit.mem["aglAcc"] = 0.0;
                        Weightless(battle, ctx.unit);
                        KitShared3.FxAt(battle, "weightless", ctx.unit);
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var unit = ctx.unit;
                        unit.mem["aglAcc"] = KitShared5.Num(unit.mem["aglAcc"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["aglAcc"]) >= KitShared5.AURA_IV)
                        {
                            unit.mem["aglAcc"] = 0.0;
                            Weightless((Battle)ctx.battle, unit);
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        foreach (var e in battle.enemies)
                        {
                            var b = e.FindBuff("aglina:weightless");
                            if (b != null && ReferenceEquals(G5(b.data, "src"), unit)) battle.RemoveBuff(e, b);
                        }
                        return null;
                    },
                },
                "trait", sid == "skchr_aglina_1" ? null : M("noAttackUnlessSkill", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                    EnemySpUp(battle, unit, "aglina:module", KitShared5.Num(G5(tm, "sp_recovery_per_sec")))),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double aspd = KitShared5.Num(G5(t0, "attack_speed"));
                        if (aspd == 0) return;
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            foreach (var a in battle.AlliesFor(unit))
                                battle.AddBuff(a, M("key", "aglina:field", "duration", KitShared5.AURA_DUR,
                                    "mods", M("aspd", aspd)));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double hp = KitShared5.Num(G5(t1, "hp_recovery_per_sec"));
                        if (!(hp > 0)) return;
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            if (unit.skill != null && unit.skill.active) return;
                            foreach (var a in battle.AlliesFor(unit))
                                battle.AddBuff(a, M("key", "aglina:parttime", "duration", KitShared5.AURA_DUR,
                                    "mods", M("hpRegen", hp)));
                        });
                    })));
        }

        // =============================================================================================================
        // 5_21 寒檀
        static Dictionary<string, object> Sntlla(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double ICICLE_RADIUS = 1.5;
            const double ICICLE_DELAY = 0.3;
            var ICICLE_ROWS = new[] { 1, -1, 0 };
            var t0 = TBB5(chess, 0);
            double scale = KitShared5.Num(G5(bb, "attack@atk_scale"), 1);
            double cold = KitShared5.Num(G5(bb, "attack@cold"));
            double resist = Math.Min(1, Math.Max(0, -KitShared5.Num(G5(t0, "one_minus_status_resistance"))));
            return M(
                "skills", KitShared5.Skills(
                    ("skcom_quickattack[3]", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod5("batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                    attack = M("noAttack", true),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["iceCd"] = 0.0;
                        ctx.unit.mem["iceRow"] = 0.0;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["iceCd"] = Ai.AttackCountdown(
                            KitShared5.Num(unit.mem.TryGetValue("iceCd", out var ic) ? ic : null), ctx.dt);
                        if (KitShared5.Num(unit.mem["iceCd"]) > 0 || !unit.canAct
                            || (unit.s.flags.TryGetValue("disarm", out var di) && di)) return null;
                        if (battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }).Count == 0) return null;
                        unit.mem["iceCd"] = unit.s.interval;
                        int? k = null;
                        for (int i = 0; i < ICICLE_ROWS.Length && k == null; i++)
                        {
                            int idx = ((int)KitShared5.Num(unit.mem["iceRow"]) + i) % ICICLE_ROWS.Length;
                            int lat = ICICLE_ROWS[idx];
                            var keys = (unit.rangeKeys ?? new List<int>())
                                .Where(x => Dir.ToLocal((int)Math.Floor((double)(x / Constants.COLS)) - unit.tileR,
                                    x % Constants.COLS - unit.tileC, unit.dir).r == lat).ToList();
                            if (keys.Count == 0) continue;
                            k = battle.rng.Pick(keys);
                            unit.mem["iceRow"] = (double)((idx + 1) % ICICLE_ROWS.Length);
                        }
                        if (k == null) return null;
                        int r = (int)Math.Floor((double)(k.Value / Constants.COLS)), c = k.Value % Constants.COLS;
                        unit.lastAttackAt = battle.time;
                        unit.stats.attacks++;
                        battle.Fx("iceSpike", M("x", (double)c, "y", (double)r, "id", (double)unit.id, "r", ICICLE_RADIUS));
                        battle.After(ICICLE_DELAY, (b, __) =>
                        {
                            var hit = new List<Unit>();
                            foreach (var e in b.FoesInRadius(c, r, ICICLE_RADIUS))
                            {
                                b.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                    "amount", unit.s.atk * scale, "type", "arts", "isAttack", true,
                                    "isSkill", true, "isSplash", true, "tags", KitShared.Tags("skill", "iceSpike"))));
                                if (e.alive && cold > 0)
                                    b.ApplyStatus(e, "cold", new StatusOpts { duration = cold, source = unit });
                                if (e.alive) hit.Add(e);
                            }
                            if (hit.Count > 0 && b.HasHook("attack"))
                                b.Emit("attack", M("attacker", unit, "targets", hit, "isSkill", true));
                        }, unit);
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double after = KitShared5.Num(G5(t0, "interval"), 20);
                        KitShared5.WhileOn(battle, unit, 0.5, () =>
                        {
                            if (battle.time - unit.deployedAt < after - 1e-9 || unit.FindBuff("sntlla:born") != null) return;
                            battle.AddBuff(unit, M("key", "sntlla:born", "visible", true,
                                "mods", Mod5("atkPct", KitShared5.Num(G5(t0, "atk")))));
                            if (resist > 0)
                                battle.ApplyStatus(unit, "resist", new StatusOpts { value = resist, source = unit });
                        });
                    })));
        }

        // =============================================================================================================
        // 5_22 妮芙
        static Dictionary<string, object> Nymph(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            var tm = TBB5(chess, -1);
            string sid = SID5(chess, def);
            double ep = KitShared5.Num(G5(bb, "ep_damage_ratio"), KitShared5.Num(G5(bb, "attack@ep_damage_ratio")));
            double skillSoul = KitShared5.Num(G5(bb, "element_atk_scale"));
            double soulBase = KitShared5.Num(G5(t0, "element_atk_scale"));

            void Soul(Battle battle, Unit unit, Unit e, double scale)
            {
                var burst = e.FindBuff("apoptosisBurst");
                if (burst == null || !(scale > 0)) return;
                string key = "nymph:soul:" + unit.id;
                var cur = e.FindBuff(key);
                if (cur != null)
                {
                    cur.data["scale"] = Math.Max(KitShared5.Num(G5(cur.data, "scale")), scale);
                    return;
                }
                battle.AddBuff(e, M("key", key, "duration", Math.Max(0.1, burst.timeLeft), "interval", 1.0,
                    "data", M("scale", scale),
                    "onTick", (BuffHook)((buff, b, x) =>
                    {
                        if (x.FindBuff("apoptosisBurst") == null) { ((Battle)b).RemoveBuff(x, buff); return; }
                        KitShared5.ElementHit((Battle)b, unit, x,
                            unit.s.atk * KitShared5.Num(G5(buff.data, "scale")), "nymphSoul", "apoptosis");
                    })));
                battle.Fx("soul", M("x", e.x, "y", e.y, "id", (double)e.id));
            }

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_nymph_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                    }),
                    ("skchr_nymph_3", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                        targeting = KitShared5.SkillRange(chess, def, t =>
                            t.maxTargets = Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 2))),
                        attack = M("atkScale", KitShared5.Num(G5(bb, "attack@split_atk_scale"), 1)),
                    })),
                "skill", new SkillSpec
                {
                    kind = KitShared5.MaxCharges(chess, def) > 1 ? "charges" : "instant",
                    attack = M(
                        "atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1),
                        "splashRadius", KitShared5.Num(G5(bb, "projectile_range"), 1.5),
                        "onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var battle = hc.battle as Battle;
                            if (battle == null) return null;
                            if (hc.target != null && hc.target.alive)
                                battle.ApplyStatus(hc.target, "fear", new StatusOpts
                                {
                                    duration = KitShared5.Num(G5(bb, "fear")), source = hc.unit,
                                });
                            battle.Fx("aoe", M("x", hc.x, "y", hc.y, "id", (double)hc.unit.id,
                                "r", KitShared5.Num(G5(bb, "projectile_range"), 1.5), "skill", "nymph"));
                            return null;
                        })),
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.type == "element") return;
                            if (c.target == null || c.target.side != "enemy" || !c.target.alive || c.dmg == null) return;
                            bool skillAtk = c.dmg.isSkill || (sid == "skchr_nymph_1" && unit.skill != null && unit.skill.active);
                            if (skillAtk && c.dmg.isAttack && ep > 0 && c.amount > 0 && Damage.HasHp(c.target))
                                battle.DealDamage(unit, c.target, battle.MakeDamage(M(
                                    "type", "element", "element", "apoptosis", "amount", c.amount * ep,
                                    "tags", KitShared.Tags("skill", "nymph"))));
                            if (c.dmg.isAttack && c.target.alive)
                                Soul(battle, unit, c.target,
                                    c.dmg.isSkill ? Math.Max(skillSoul, soulBase) : soulBase);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("elementBurst", (ctx, _) =>
                        {
                            var c = (ElementBurstCtx)ctx;
                            if (c.element != "apoptosis" || c.target == null || c.target.side != "enemy") return;
                            if (!KitShared5.On(unit) || !KitShared5.InRange(unit, c.target)) return;
                            battle.AddBuff(unit, M("key", "nymph:key", "refresh", "stack",
                                "maxStacks", Math.Max(1, KitShared5.Num(G5(t1, "max_stack_cnt"), 10)),
                                "mods", M("atkPct", KitShared5.Num(G5(t1, "atk")))));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    KitShared5.BurstDamageUp(battle, unit, KitShared5.Num(G5(tb, "damage_scale")));
                    KitShared5.BurstSpUp(battle, unit, "nymph:module", KitShared5.Num(G5(tm, "sp_recovery_per_sec")));
                    if (sid == "skchr_nymph_1")
                    {
                        double extra = KitShared5.Num(G5(bb, "attack@extra_ep_damage_scale"));
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.dmg == null || !c.dmg.isAttack || c.type == "element" || c.type == "elemental") return;
                            var e = c.target;
                            if (e == null || e.side != "enemy" || !e.alive || e.FindBuff("apoptosisBurst") == null || !(extra > 0)) return;
                            KitShared5.ElementHit(battle, unit, e, unit.s.atk * extra, "nymphLash", "apoptosis");
                        }, 0, unit);
                    }
                    if (sid == "skchr_nymph_3")
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.dmg == null || !c.dmg.isAttack || c.target == null) return;
                            if (c.target.FindBuff("apoptosisBurst") == null) return;
                            if (c.dmg.type != "arts" && c.dmg.type != "phys") return;
                            c.dmg.type = "elemental";
                            c.dmg.element = "apoptosis";
                            c.dmg.canDodge = false;
                            c.dmg.tags.Add("nymphBreak");
                        }, -10, unit);
                }));
        }

        // =============================================================================================================
        // 5_23 录武官
        static Dictionary<string, object> Reckpr5(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var tb = TR5(chess);
            double dur = KitShared5.Num(G5(bb, "attack@buff_duration"), 10);
            double value = KitShared5.Num(G5(bb, "attack@fixed_heal_value"));
            return M(
                "skills", KitShared5.Skills(
                    ("skchr_reckpr_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        heal = true,
                        attack = M("healScale", KitShared5.Num(G5(bb, "heal_scale"), 1),
                            "maxTargets", Math.Max(1, KitShared5.Num(G5(bb, "max_target"), 2))),
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    heal = true,
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                    onHit = hc =>
                    {
                        var battle = hc.battle as Battle;
                        var target = hc.target;
                        if (battle == null || target == null || !target.alive || !KitShared5.IsOp(target) || !(value > 0))
                            return null;
                        battle.AddBuff(target, M("key", "reckpr:guard", "duration", dur, "visible", true,
                            "data", M("src", hc.unit, "value", value)));
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var a = G5(c, "unit") as Unit;
                            if (a == null || ReferenceEquals(a, unit) || !KitShared5.IsOp(a)) return;
                            if (!KitShared5.On(unit) || !KitShared5.InRange(unit, a)) return;
                            double prob = KitShared5.Num(G5(t0, "prob"), 1);
                            if (prob < 1 && !battle.rng.Chance(prob)) return;
                            if (unit.skill != null) unit.skill.GainSp(KitShared5.Num(G5(t0, "sp")), "talent");
                            if (KitShared5.Num(G5(t0, "attack_speed")) != 0)
                                battle.AddBuff(unit, M("key", "reckpr:learn",
                                    "duration", KitShared5.Num(G5(t0, "duration"), 8),
                                    "mods", M("aspd", KitShared5.Num(G5(t0, "attack_speed")))));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var a = c.target;
                        if (a == null || a.side != "ally" || !(c.amount > 0) || a.hp <= 0) return;
                        if (c.type == "element" || Damage.IsHpLoss(c.dmg)) return;
                        var b = a.FindBuff("reckpr:guard");
                        if (b != null && ReferenceEquals(G5(b.data, "src"), unit))
                            battle.Heal(unit, a, KitShared5.Num(G5(b.data, "value")));
                    }, 0, unit);
                    KitShared5.LowHpHealUp(battle, unit, tb);
                }));
        }
    }
}
