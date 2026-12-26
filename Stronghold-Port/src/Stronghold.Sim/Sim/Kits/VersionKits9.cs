// Stronghold.Sim / Kits/VersionKits9.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/op-dminon.js —— 国度 (char_4246_dminon)，6★ 伏击客自选 operator kit。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // ---- 国度的共享场地 ----
        sealed class DminonDom { public Unit unit; public double aspd; }

        static readonly ConditionalWeakTable<Battle, List<DminonDom>> DMINON_DOMS
            = new ConditionalWeakTable<Battle, List<DminonDom>>();

        static List<DminonDom> DminonDoms(Battle battle)
            => DMINON_DOMS.GetValue(battle, _ => new List<DminonDom>());

        const double DMINON_KO_DELAY = 0.7;
        const double DMINON_COLLAPSE_IV = 1;
        const double DMINON_S3_AURA_IV = 0.15;
        static readonly double DMINON_S3_AURA_DUR = DMINON_S3_AURA_IV + 2 * Constants.TICK;
        static readonly double DMINON_HOLD = 1.5 * Constants.TICK;
        const double DMINON_DOMAIN_FX_IV = 0.5;
        const double DMINON_AURA_IV = 0.25, DMINON_AURA_DUR = 0.4;
        const double DMINON_DEATH_PRIORITY = 20;
        const double DMINON_NO_DODGE_PRIORITY = 400;
        const string DMINON_COLLAPSE = "dminon:collapse";
        const string DMINON_BOUNDARY_TAG = "dminon:boundary";
        const string DMINON_SPREAD_TAG = "dminon:spread";
        const string DMINON_S2_ASPD = "dminon:s2:aspd";

        static readonly List<object> DMINON_X5 = new List<object>
        {
            KitShared.L(0.0, 0.0), KitShared.L(1.0, 0.0), KitShared.L(-1.0, 0.0),
            KitShared.L(0.0, 1.0), KitShared.L(0.0, -1.0),
        };

        static string DminonHaltKey(Unit u) => "dminon:halt#" + u.id;
        static string DminonGuardKey(Unit u) => "dminon:s3#" + u.id;
        static string DminonAmbxKey(Unit u) => "dminon:ambx#" + u.id;

        static bool DminonSkillOn(Unit u, string id)
            => u != null && u.skill != null && u.skill.active && u.skill.id == id;

        static List<int> DminonFieldKeys(Battle battle)
        {
            List<int> one = null;
            HashSet<int> many = null;
            foreach (var d in DminonDoms(battle))
            {
                var unit = d.unit;
                if (!KitShared.Up(unit) || unit.rangeKeys == null) continue;
                if (one == null) { one = unit.rangeKeys; continue; }
                if (many == null) many = new HashSet<int>(one);
                foreach (var k in unit.rangeKeys) many.Add(k);
            }
            return many != null ? many.ToList() : (one ?? new List<int>());
        }

        static bool DminonOnField(Battle battle, Unit x)
        {
            foreach (var d in DminonDoms(battle))
                if (KitShared.Up(d.unit) && d.unit.rangeKeySet != null && Body.BodyInKeys((IBodyUnit)x, d.unit.rangeKeySet))
                    return true;
            return false;
        }

        static List<Unit> DminonFoesNow(Battle battle, Unit unit, IEnumerable<int> tiles, UnitProfile profile)
        {
            var set = new HashSet<int>(tiles);
            return battle.enemies.Where(e => e.alive && e.deployed && !e.hidden
                && Body.BodyInKeys((IBodyUnit)e, set) && Targeting.CanTargetEnemy(unit, e, profile)).ToList();
        }

        static void DminonCacheLeave(Unit unit)
        {
            if (!(unit.mem.TryGetValue("dminonLeave", out var cv) && cv is Dictionary<string, object>))
            {
                cv = M("seq", 0.0, "atk", 0.0, "keys", null);
                unit.mem["dminonLeave"] = cv;
            }
            var c = (Dictionary<string, object>)cv;
            c["seq"] = (double)unit.deploySeq;
            c["atk"] = unit.s.atk;
            c["keys"] = unit.rangeKeys != null ? new List<int>(unit.rangeKeys) : new List<int>();
        }

        static void DminonBoundary(Battle battle, Unit unit, double atk, List<int> tiles, Dictionary<string, object> tb)
        {
            double scale = N(G(tb, "atk_scale")), stun = N(G(tb, "stun"));
            battle.Fx("aoe", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "skill", DMINON_BOUNDARY_TAG));
            foreach (var e in DminonFoesNow(battle, unit, tiles, new UnitProfile { canHitFly = false }))
            {
                if (scale > 0)
                    battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                        "amount", atk * scale, "type", "arts",
                        "tags", KitShared.Tags("talent", DMINON_BOUNDARY_TAG))));
                if (stun > 0 && e.alive)
                    battle.ApplyStatus(e, "stun", new StatusOpts { duration = stun, source = unit });
            }
        }

        static void DminonHalt(Battle battle, Unit unit, double dur)
        {
            string key = DminonHaltKey(unit);
            foreach (var e in battle.EnemiesOnTiles(DminonFieldKeys(battle), unit, new UnitProfile { canHitFly = true }))
            {
                if (e.FindBuff(key) != null) continue;
                battle.AddBuff(e, M("key", key, "source", unit, "tags", KitShared.Tags("skill")));
                if (dur > 0)
                    battle.ApplyStatus(e, "sluggish", new StatusOpts { duration = dur, source = unit });
            }
        }

        static void DminonSpread(Battle battle, Unit unit, Unit src, double cd, double scale, string S3)
        {
            if (!KitShared.Up(unit) || !DminonSkillOn(unit, S3)) return;
            if (battle.time < MemN(unit, "dminonSpreadAt", double.NegativeInfinity) - 1e-9) return;
            unit.mem["dminonSpreadAt"] = battle.time + cd;
            var tiles = Targeting.AbsoluteRangeKeys(DMINON_X5, (int)Math.Round(src.y), (int)Math.Round(src.x), "RIGHT", 0);
            if (!(unit.mem.TryGetValue("dminonSpread", out var ov) && ov is List<int> own))
            {
                own = new List<int>();
                unit.mem["dminonSpread"] = own;
            }
            int before = own.Count;
            foreach (var k in tiles) if (!own.Contains(k)) own.Add(k);
            if (own.Count > before) battle.SetExtraRange(unit, own);
            battle.Fx("aoe", M("x", src.x, "y", src.y, "radius", 1.0, "id", (double)unit.id, "skill", DMINON_SPREAD_TAG));
            if (!(scale > 0)) return;
            foreach (var e in DminonFoesNow(battle, unit, tiles, new UnitProfile { canHitFly = true }))
                battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                    "amount", unit.s.atk * scale, "type", "phys", "isSkill", true,
                    "tags", KitShared.Tags("skill", DMINON_SPREAD_TAG))));
        }

        /// <summary>op-dminon 的 kit 入口（S1/S2/S3 + 两个天赋）。</summary>
        static Dictionary<string, object> VDminon(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_dminon_1", S2 = "skchr_dminon_2", S3 = "skchr_dminon_3";
            var b1 = KitShared.SkillBbOf(chess, S1);
            var b2 = KitShared.SkillBbOf(chess, S2);
            var b3 = KitShared.SkillBbOf(chess, S3);
            var s2 = KitShared.SkillRec(chess, S2);
            var s3 = KitShared.SkillRec(chess, S3);
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var hidden = KitShared.ModuleBb(chess);
            double dodge = N(G(KitShared.TraitBb(chess), "prob"), 0.5);
            string picked = KitShared.Get(KitShared.Obj(chess, "skill"), "skillId") as string;
            double cd = N(G(b3, "attack@cd"), 0.5), aoe = N(G(b3, "attack@aoe_atk_scale"));

            void Guard(Battle battle, Unit unit)
            {
                if (!KitShared.Up(unit) || !DminonSkillOn(unit, S3)) return;
                if (!(unit.mem.TryGetValue("dminonObserve", out var ob) && ob is BuffInjuryHook))
                {
                    ob = (BuffInjuryHook)((bf, bo, ev) =>
                    {
                        var b = (Battle)bo;
                        var src = ev.source;
                        if (!DminonByEnemyDamage(ev) || src == null || !src.alive || src.hidden || src.isFlying) return;
                        DminonSpread(b, unit, src, cd, aoe, S3);
                    });
                    unit.mem["dminonObserve"] = ob;
                }
                var hook = (BuffInjuryHook)unit.mem["dminonObserve"];
                string key = DminonGuardKey(unit);
                foreach (var a in battle.allyUnits)
                {
                    if (!a.alive || !a.deployed || a.hidden || a.kind == "device"
                        || !battle.AllySelectable(a, unit) || !DminonOnField(battle, a)) continue;
                    battle.AddBuff(a, M("key", key, "duration", DMINON_S3_AURA_DUR,
                        "refresh", "extend", "source", unit, "tags", KitShared.Tags("skill"),
                        "observeInjury", hook));
                }
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("aspd", N(G(b1, "attack_speed"))),
                    onStart = ctx => { DminonHalt((Battle)ctx.battle, ctx.unit, N(G(b1, "sluggish"))); return null; },
                    onTick = ctx => { DminonHalt((Battle)ctx.battle, ctx.unit, N(G(b1, "sluggish"))); return null; },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (ctx.reason == "death") DminonCacheLeave(unit);
                        string key = DminonHaltKey(unit);
                        foreach (var e in battle.enemies)
                            if (e.FindBuff(key) != null) battle.RemoveBuff(e, key);
                        return null;
                    },
                },
                [S2] = new SkillSpec
                {
                    kind = "toggle",
                    mods = Mods("atkPct", N(G(b2, "atk"))),
                    targeting = s2 != null && KitShared.Get(s2, "rangeGrid") != null
                        ? new TargetingSpec { rangeGrid = KitShared.Get(s2, "rangeGrid") } : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        double uses = MemN(unit, "dminonS2Uses") + 1;
                        unit.mem["dminonS2Uses"] = uses;
                        bool later = uses > 1;
                        skill.timeLeft = later ? double.PositiveInfinity : Math.Max(0.01, skill.duration);
                        if (later && N(G(b2, "attack_speed")) != 0)
                            battle.AddBuff(unit, M("key", DMINON_S2_ASPD,
                                "mods", Mods("aspd", N(G(b2, "attack_speed"))), "tags", KitShared.Tags("skill")));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var skill = ctx.skill;
                        if (double.IsInfinity(skill.timeLeft)) return null;
                        skill.timeLeft -= ctx.dt;
                        if (skill.timeLeft <= 1e-9) skill.End("duration");
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (ctx.reason == "death") DminonCacheLeave(unit);
                        battle.RemoveBuff(unit, DMINON_S2_ASPD);
                        return null;
                    },
                },
                [S3] = new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(b3, "atk")), "aspd", N(G(b3, "attack_speed"))),
                    targeting = s3 != null && KitShared.Get(s3, "rangeGrid") != null
                        ? new TargetingSpec { rangeGrid = KitShared.Get(s3, "rangeGrid") } : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["dminonSpread"] = new List<int>();
                        unit.mem["dminonSpreadAt"] = double.NegativeInfinity;
                        if (unit.mem.TryGetValue("dminonGuard", out var gv) && gv is Sched old) old.Cancel();
                        unit.mem["dminonGuard"] = battle.Every(DMINON_S3_AURA_IV,
                            (b, __) => Guard(b, unit), unit, null, true);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (ctx.reason == "death") DminonCacheLeave(unit);
                        if (unit.mem.TryGetValue("dminonGuard", out var gv) && gv is Sched sc) sc.Cancel();
                        unit.mem["dminonGuard"] = null;
                        string key = DminonGuardKey(unit);
                        foreach (var a in battle.allyUnits)
                            if (a.FindBuff(key) != null) battle.RemoveBuff(a, key);
                        unit.mem["dminonSpread"] = null;
                        battle.SetExtraRange(unit, null);
                        return null;
                    },
                },
            };

            var talents = KitShared.L(
                Talent((battle, unit) =>
                {
                    // 实质坍缩：国度的攻速削减与每秒伤害
                    double scale = N(G(t0, "atk_scale"));
                    var list = DminonDoms(battle);
                    if (!list.Any(d => ReferenceEquals(d.unit, unit)))
                        list.Add(new DminonDom { unit = unit, aspd = Math.Abs(N(G(t0, "attack_speed"))) });
                    battle.Every(DMINON_DOMAIN_FX_IV, (b, __) =>
                    {
                        if (!KitShared.Up(unit) || unit.rangeKeys == null || unit.rangeKeys.Count == 0) return;
                        var tiles = unit.rangeKeys
                            .Select(k => (object)KitShared.L((double)(k / Constants.COLS), (double)(k % Constants.COLS)))
                            .ToList();
                        b.Fx("domain", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                            "key", "domain:" + unit.id, "tiles", tiles, "dur", 1.5 * DMINON_DOMAIN_FX_IV));
                    }, unit, null, true);
                    battle.On("tick", (_, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        DminonCacheLeave(unit);
                        Unit first = null;
                        double v = 0;
                        foreach (var d in DminonDoms(battle))
                            if (KitShared.Up(d.unit))
                            {
                                if (first == null) first = d.unit;
                                if (d.aspd > v) v = d.aspd;
                            }
                        if (!ReferenceEquals(first, unit) || !(v > 0)) return;
                        foreach (var e in battle.EnemiesOnTiles(DminonFieldKeys(battle), unit,
                                     new UnitProfile { canHitFly = false }))
                            battle.ApplyStrongest(e, DMINON_COLLAPSE, DMINON_HOLD, v,
                                val => new Dictionary<string, double>(StringComparer.Ordinal) { ["aspd"] = -(val ?? 0) },
                                unit);
                    }, 0, unit);
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        if (unit.mem.TryGetValue("dminonClock", out var cv) && cv is Sched old) old.Cancel();
                        unit.mem["dminonClock"] = !(scale > 0) ? null : battle.Every(DMINON_COLLAPSE_IV, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            double amount = unit.s.atk * scale;
                            foreach (var e in b.EnemiesOnTiles(DminonFieldKeys(b), unit,
                                         new UnitProfile { canHitFly = false }))
                                b.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                    "amount", amount, "type", "arts",
                                    "tags", KitShared.Tags("talent", DMINON_COLLAPSE))));
                        }, unit);
                    }, 0, unit);
                }),
                Talent((battle, unit) =>
                {
                    // 此身为界：每次离场，按缓存攻击力结算国度上的伤害与晕眩
                    battle.On("kill", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "victim"), unit) && unit.alive) DminonCacheLeave(unit);
                    }, 0, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        var m = unit.mem.TryGetValue("dminonLeave", out var cv) ? cv as Dictionary<string, object> : null;
                        bool fresh = m != null && N(G(m, "seq"), -1) == unit.deploySeq;
                        double atk = fresh ? N(G(m, "atk")) : unit.s.atk;
                        var tiles = new HashSet<int>(
                            fresh && G(m, "keys") is List<int> ck ? ck : (unit.rangeKeys ?? new List<int>()));
                        foreach (var d in DminonDoms(battle))
                            if (!ReferenceEquals(d.unit, unit) && KitShared.Up(d.unit) && d.unit.rangeKeys != null)
                                foreach (var k in d.unit.rangeKeys) tiles.Add(k);
                        var keys = tiles.ToList();
                        if ((KitShared.Get(c, "reason") as string) == "killed")
                            battle.After(DMINON_KO_DELAY, (b, __) => DminonBoundary(b, unit, atk, keys, t1), unit);
                        else DminonBoundary(battle, unit, atk, keys, t1);
                    }, DMINON_DEATH_PRIORITY, unit);
                }));

            // 0.4 的 kit 把特性挂在 `trait` 子对象里（`trait.install`），不再有顶层 `install`。
            return M(
                "skills", skills,
                "talents", talents,
                "trait", M("install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    // 伏击客：闪避（嘲讽等级 −1 已在 stats 里，不重复）—— 0.4 把这一行放在 `trait.install`，
                    // 其余（S2 次数重置 / AMB-X 减速 / 技能钩子）留在 kit 的顶层 `install`。
                    if (dodge > 0)
                        battle.AddBuff(unit, M("key", "trait:stalker",
                            "mods", Mods("dodgePhys", dodge, "dodgeArts", dodge),
                            "persist", true, "allowDead", true));
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) unit.mem["dminonS2Uses"] = 0.0;
                    }, 0, unit);
                    double mx = N(G(hidden, "move_speed"));
                    if (mx < 0)
                    {
                        string key = DminonAmbxKey(unit);
                        battle.Every(DMINON_AURA_IV, (b, __) =>
                        {
                            if (!KitShared.Up(unit)) return;
                            foreach (var e in b.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }))
                                b.AddBuff(e, M("key", key, "duration", DMINON_AURA_DUR,
                                    "mods", Mods("moveMul", Math.Max(0, 1 + mx)), "source", unit,
                                    "tags", KitShared.Tags("module")));
                        }, unit, null, true);
                    }
                    if (picked == S2)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var d = c.dmg;
                            var e = c.target;
                            if (d == null || e == null || e.side != "enemy"
                                || (d.type != "phys" && d.type != "arts") || !KitShared.Up(unit) || !DminonSkillOn(unit, S2)) return;
                            if (d.ignoreCancelReasons != null && d.ignoreCancelReasons.Contains("dodge")) return;
                            if (!DminonOnField(battle, e)) return;
                            d.ignoreCancelReasons = new List<string>(d.ignoreCancelReasons ?? new List<string>()) { "dodge" };
                        }, DMINON_NO_DODGE_PRIORITY, unit);
                    if (picked == S3)
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || !KitShared.Up(unit) || !DminonSkillOn(unit, S3)) return;
                            var keys = DminonFieldKeys(battle);
                            if (ReferenceEquals(keys, unit.rangeKeys)) return;
                            var have = new HashSet<Unit>(c.targets ?? new List<Unit>());
                            var add = battle.EnemiesOnTiles(keys, unit, c.profile ?? unit.profile)
                                .Where(e => !have.Contains(e)).ToList();
                            if (add.Count > 0)
                                c.targets = (c.targets ?? new List<Unit>()).Concat(add).ToList();
                        }, 0, unit);
                }));
        }

        /// <summary>byEnemyDamage：敌方来源、非无来源、非元素、非流失。</summary>
        static bool DminonByEnemyDamage(InjuryEvent ev)
            => ev.source != null && ev.source.side == "enemy" && ev.dmg != null && !ev.dmg.sourceless
               && ev.type != "element" && !Damage.IsHpLoss(ev.dmg);
    }
}
