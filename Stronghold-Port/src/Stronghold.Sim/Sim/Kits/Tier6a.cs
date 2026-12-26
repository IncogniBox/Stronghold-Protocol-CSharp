// Stronghold.Sim / Kits/Tier6a.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_1_15-pithst.js 与 chess_char_6_01-lemuen.js（tier-6 起手）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 盟约·辅助干员 1_15（隐藏，巫役）—— 迭代元素
        static readonly string[] PITHST_ELEMENTS = { "neural", "burn", "apoptosis" };

        static Dictionary<string, object> Pithst(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            double ratio = KitShared5.Num(G5(t0, "ep_damage_ratio"));
            double ratioBoss = KitShared5.Num(G5(t0, "ep_damage_ratio_boss"), ratio);
            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "attack@max_target"), 1))),
                    },
                },
                "trait", M("priority", "notBurst"),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (!(ratio > 0)) return;
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var t = c.target;
                        var d = c.dmg;
                        if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy" || !Damage.HasHp(t)) return;
                        if (!(c.amount > 0)) return;
                        if (c.type == "element" || c.type == "elemental"
                            || (d != null && d.tags != null && d.tags.Contains("burst"))) return;
                        double amount = unit.s.atk * (KitShared6.IsElite(t) ? ratioBoss : ratio);
                        foreach (var el in PITHST_ELEMENTS)
                            KitShared6.ElementDmg(battle, unit, t, el, amount, "talent", "pithst");
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 蕾缪安 6_01（神射手）
        sealed class LemuenWanted
        {
            public readonly HashSet<Unit> lemuens = new HashSet<Unit>();
            public readonly Dictionary<Unit, LemuenSource> sources = new Dictionary<Unit, LemuenSource>();
            public readonly List<Action> refreshRanges = new List<Action>();
        }

        sealed class LemuenSource
        {
            public readonly Dictionary<Unit, double> time = new Dictionary<Unit, double>();
            public readonly HashSet<Unit> marks = new HashSet<Unit>();
        }

        static LemuenWanted LemuenWantedOf(Battle battle)
        {
            var S = KitShared6.Bstate(battle);
            if (S.TryGetValue("lemuenWanted", out var ex) && ex is LemuenWanted ew) return ew;
            var W = new LemuenWanted();
            S["lemuenWanted"] = W;
            List<Unit> ActiveLem() => W.lemuens.Where(KitShared6.Live).ToList();
            // 0.4.2：DEA-X 天赋按「拉特兰阵营」判定；无该盟约时用 nationId 兜底（且仅对拥有者本人加算 selfAdd）
            bool WantedAlly(Unit lem, Unit ally) => KitShared6.HasBond(ally, "lateranoShip")
                || (KitShared5.Num(lem.mem.TryGetValue("wantedSelfAdd", out var sa) ? sa : null) > 0
                    && KitShared5.NationOf(ally) == "laterano");
            void Reconcile()
            {
                foreach (var e in battle.enemies)
                {
                    bool marked = W.sources.Values.Any(s => s.marks.Contains(e));
                    if (marked && e.alive && e.FindBuff("lemuen:wanted") == null)
                    {
                        battle.AddBuff(e, M("key", "lemuen:wanted", "visible", true));
                        battle.Fx("wanted", M("x", e.x, "y", e.y, "id", (double)e.id));
                    }
                    else if (!marked && e.FindBuff("lemuen:wanted") != null) battle.RemoveBuff(e, "lemuen:wanted");
                }
                foreach (var refresh in W.refreshRanges) refresh();
            }
            battle.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var u = G5(c, "unit") as Unit;
                if (u == null || !W.lemuens.Contains(u)) return;
                W.sources.Remove(u);
                Reconcile();
            });
            battle.Every(0.25, (b, __) =>
            {
                var lems = ActiveLem();
                foreach (var u in W.sources.Keys.ToList()) if (!lems.Contains(u)) W.sources.Remove(u);
                foreach (var u in lems)
                {
                    var lat = b.allyUnits.Where(a => KitShared6.Live(a) && a.kind == "op" && WantedAlly(u, a)).ToList();
                    if (!W.sources.TryGetValue(u, out var state))
                    {
                        state = new LemuenSource();
                        W.sources[u] = state;
                    }
                    foreach (var e in state.marks.ToList()) if (!e.alive) state.marks.Remove(e);
                    foreach (var e in b.enemies)
                    {
                        if (!e.alive || state.marks.Contains(e) || !KitShared6.IsElite(e)) continue;
                        if (e.hidden || !lat.Any(a => a.rangeKeySet != null
                            && Body.BodyInRange((IBodyUnit)e, a.rangeKeySet)))
                        {
                            state.time.Remove(e);
                            continue;
                        }
                        if (!state.time.ContainsKey(e) && !Targeting.CanTargetEnemy(u, e, KitShared6.Any())) continue;
                        double t = (state.time.TryGetValue(e, out var tv) ? tv : 0) + 0.25;
                        state.time[e] = t;
                        double interval = KitShared5.Num(u.mem.TryGetValue("wantedInterval", out var wi) ? wi : null);
                        if (t >= interval - 1e-9) state.marks.Add(e);
                    }
                }
                Reconcile();
            });
            battle.On("hit", (ctx, _) =>
            {
                var c = (HitCtx)ctx;
                var s = c.source;
                var t = c.target;
                if (s == null || t == null || s.side != "ally" || t.side != "enemy") return;
                if (c.dmg == null || (!c.dmg.isAttack && !c.dmg.isSkill)) return;
                if (t.FindBuff("lemuen:wanted") == null) return;
                // 0.4.2：不再要求攻击者属于拉特兰盟约；取所有适用蕾缪安天赋中最强的倍率，本人额外加算 selfAdd
                double scale = 1;
                foreach (var u in ActiveLem())
                    if (WantedAlly(u, s))
                        scale = Math.Max(scale, KitShared5.Num(u.mem.TryGetValue("wantedScale", out var ws) ? ws : null)
                            + (ReferenceEquals(s, u)
                                ? KitShared5.Num(u.mem.TryGetValue("wantedSelfAdd", out var sa) ? sa : null) : 0));
                c.dmg.mul *= scale;
            });
            return W;
        }

        static Dictionary<string, object> Lemuen(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double SHELL_INTERVAL = 0.3;
            const double SHELL_WINDOW = 10;
            const double SHELL_FLIGHT = 0.3;
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = KitShared6.Tbb(def, -1);
            var traitBb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

            double aim = Math.Max(0.05, KitShared5.Num(G5(bb, "attack@aim_interval"), 0.5));
            double d1 = KitShared5.Num(G5(bb, "attack@dist_1"), 0.8);
            double d2 = KitShared5.Num(G5(bb, "attack@dist_2"), KitShared5.Num(G5(bb, "attack@projectile_range"), 1.5));
            double s1 = KitShared5.Num(G5(bb, "attack@proj_atk_scale_1"), 1);
            double s2 = KitShared5.Num(G5(bb, "attack@proj_atk_scale_2"), 1);
            double spread = Math.Max(0, KitShared5.Num(G5(bb, "attack@emit_offset"), 0.2));

            Unit PickLock(Battle battle, Unit unit, List<Dictionary<string, object>> locks)
            {
                var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, unit.profile);
                if (cands.Count == 0) cands = battle.AllyTargetsInKeys(unit.rangeKeys, unit);
                if (cands.Count == 0) return null;
                Targeting.SortEnemyTargets(battle, unit, cands, "lowDef");
                int Cnt(Unit e) => locks.Count(L => ReferenceEquals(G5(L, "e"), e));
                Unit best = null;
                foreach (var e in cands)
                    if (best == null || Cnt(e) < Cnt(best)) best = e;
                return best;
            }

            void MarkOf(Dictionary<string, object> L)
            {
                var e = G5(L, "e") as Unit;
                bool gone = L.TryGetValue("gone", out var gv) && Json.Truthy(gv);
                if (!gone && e != null && (!e.alive || !e.hidden))
                {
                    L["x"] = e.x;
                    L["y"] = e.y;
                    if (!e.alive) L["gone"] = true;
                }
            }

            void Blast(Battle battle, Unit unit, double atk, double x, double y)
            {
                battle.Fx("bombard", M("x", x, "y", y, "id", (double)unit.id, "r", d2));
                foreach (var e in battle.FoesInColliderRadius(x, y, d2))
                {
                    if (e.s.flags.TryGetValue("untargetable", out var ut) && ut) continue;
                    double d = Body.BodyDist((IBodyUnit)e, x, y);
                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                        "amount", atk * (d <= d1 + 1e-9 ? s1 : s2), "type", "phys", "isSkill", true,
                        "isSplash", true, "tags", KitShared.Tags("skill", "bombard"))));
                }
                foreach (var a in battle.AllyTargetsInRadius(x, y, d2, unit))
                    battle.DealDamage(unit, a, battle.MakeDamage(M(
                        "amount", atk * s2, "type", "phys", "isSkill", true,
                        "isSplash", true, "tags", KitShared.Tags("skill", "bombard"))));
            }

            void Bombard(Battle battle, Unit unit, List<Dictionary<string, object>> locks)
            {
                double atk = unit.s.atk;
                int seq = unit.deploySeq;
                int n = (int)Math.Min(locks.Count, Math.Floor(SHELL_WINDOW / SHELL_INTERVAL + 1e-9));
                void Fire(int i)
                {
                    if (!(unit.alive && unit.deployed && unit.deploySeq == seq)) return;
                    var L = locks[i];
                    MarkOf(L);
                    double oy0 = battle.rng.Range(-spread, spread), ox0 = battle.rng.Range(-spread, spread);
                    double oy, ox;
                    switch (Dir.Norm(unit.dir))
                    {
                        case "UP": oy = ox0; ox = -oy0; break;
                        case "LEFT": oy = -oy0; ox = -ox0; break;
                        case "DOWN": oy = -ox0; ox = oy0; break;
                        default: oy = oy0; ox = ox0; break;
                    }
                    double x = KitShared5.Num(G5(L, "x")) + ox;
                    double y = KitShared5.Num(G5(L, "y")) + oy;
                    battle.Fx("bombardShell", M("x", x, "y", y, "id", (double)unit.id, "r", d2,
                        "t", SHELL_FLIGHT, "i", (double)i));
                    battle.After(SHELL_FLIGHT, (b, __) => Blast(b, unit, atk, x, y), unit);
                    if (i + 1 < n) battle.After(SHELL_INTERVAL, (b, __) => Fire(i + 1), unit);
                }
                if (n > 0) Fire(0);
            }

            double mainScale = KitShared5.Num(G5(bb, "attack@main_atk_scale"), 1);
            double exScale = KitShared5.Num(G5(bb, "attack@ex_atk_scale"));
            double finScale = KitShared5.Num(G5(bb, "attack@fin_atk_scale"), 1);
            double aimIv = Math.Max(0.05, KitShared5.Num(G5(bb, "attack@interval"), 0.25));
            double aimSteps = Math.Floor(KitShared5.Num(G5(bb, "attack@trig_cnt"), 10));
            double aimDur = KitShared5.Num(G5(bb, "attack@aim_duration"), 2.5);

            void EndAim(Battle battle, Unit unit)
            {
                unit.mem["lemAim"] = null;
                battle.RemoveBuff(unit, "lemuen:aim");
            }

            var skills = KitShared5.Skills(
                ("skchr_lemuen_1", () => new SkillSpec
                {
                    kind = "ammo",
                    ammo = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "attack@trigger_time"), 5))),
                    attack = M("atkScale", KitShared5.Num(G5(bb, "attack@atk_scale"), 1)),
                    targeting = new TargetingSpec { maxTargets = 2.0 },
                }),
                ("skchr_lemuen_2", () => new SkillSpec
                {
                    kind = "ammo",
                    ammo = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "attack@trigger_time"), 6))),
                    mods = M("aspd", KitShared5.Num(G5(bb, "attack_speed")),
                        "atkPct", KitShared5.Num(G5(bb, "atk"))),
                    onStart = ctx =>
                    {
                        EndAim((Battle)ctx.battle, ctx.unit);
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        var A = unit.mem.TryGetValue("lemAim", out var av) ? av as Dictionary<string, object> : null;
                        if (A != null)
                        {
                            var ae = G5(A, "e") as Unit;
                            if (ae == null || !ae.alive || ae.hidden || ae.FindBuff("lemuen:wanted") == null)
                            {
                                EndAim(battle, unit);
                                A = null;
                            }
                        }
                        if (!unit.canAct) return null;
                        if (A == null)
                        {
                            var cands = battle.enemies.Where(e => e.alive && !e.hidden
                                && e.FindBuff("lemuen:wanted") != null
                                && Targeting.CanTargetEnemy(unit, e, KitShared6.Any())).ToList();
                            if (cands.Count == 0 || skill.ammoLeft <= 0) return null;
                            Targeting.SortEnemyTargets(battle, unit, cands, "lowDef");
                            A = M("e", cands[0], "t", 0.0);
                            unit.mem["lemAim"] = A;
                            battle.AddBuff(unit, M("key", "lemuen:aim", "flags", M("disarm", true)));
                            skill.ammoLeft--;
                            battle.Emit("ammoUsed", M("unit", unit, "left", skill.ammoLeft, "skill", skill));
                            battle.Fx("lock", M("x", cands[0].x, "y", cands[0].y,
                                "id", (double)cands[0].id, "src", (double)unit.id));
                        }
                        A["t"] = KitShared5.Num(G5(A, "t")) + ctx.dt;
                        double scale = Math.Min(finScale,
                            mainScale + exScale * Math.Min(aimSteps, Math.Floor((KitShared5.Num(G5(A, "t")) + 1e-9) / aimIv)));
                        var e2 = G5(A, "e") as Unit;
                        if (KitShared5.Num(G5(A, "t")) + 1e-9 < aimDur
                            && !(unit.s.atk * scale > e2.hp + e2.s.def)) return null;
                        EndAim(battle, unit);
                        battle.Fx("crit", M("x", e2.x, "y", e2.y, "id", (double)e2.id, "src", (double)unit.id));
                        battle.DealDamage(unit, e2, battle.MakeDamage(M(
                            "amount", unit.s.atk * scale, "type", "phys", "canDodge", false,
                            "isSkill", true, "tags", KitShared.Tags("skill", "snipe"))));
                        if (skill.active && skill.ammoLeft <= 0) skill.End("ammo");
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        EndAim((Battle)ctx.battle, ctx.unit);
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "skill", new SkillSpec
                {
                    kind = "ammo",
                    ammo = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "attack@trigger_time"), 5))),
                    attack = M("noAttack", true),
                    allyTargets = true,
                    onStart = ctx =>
                    {
                        ctx.unit.mem["lemLocks"] = new List<Dictionary<string, object>>();
                        ctx.unit.mem["lemAcc"] = aim;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        var locks = unit.mem.TryGetValue("lemLocks", out var lv) ? lv as List<Dictionary<string, object>> : null;
                        if (locks == null) return null;
                        foreach (var L in locks) MarkOf(L);
                        if (!unit.canAct) return null;
                        unit.mem["lemAcc"] = KitShared5.Num(unit.mem["lemAcc"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["lemAcc"]) + 1e-9 < aim) return null;
                        var e = PickLock(battle, unit, locks);
                        if (e == null) { unit.mem["lemAcc"] = aim; return null; }
                        unit.mem["lemAcc"] = KitShared5.Num(unit.mem["lemAcc"]) - aim;
                        locks.Add(M("e", e, "x", e.x, "y", e.y));
                        battle.Fx("lock", M("x", e.x, "y", e.y, "id", (double)e.id,
                            "src", (double)unit.id, "hold", 1.0));
                        skill.ammoLeft--;
                        battle.Emit("ammoUsed", M("unit", unit, "left", skill.ammoLeft, "skill", skill));
                        if (skill.active && skill.ammoLeft <= 0) skill.End("ammo");
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var locks = unit.mem.TryGetValue("lemLocks", out var lv)
                            ? lv as List<Dictionary<string, object>> : new List<Dictionary<string, object>>();
                        unit.mem["lemLocks"] = null;
                        if (ctx.reason != "death" && unit.alive) Bombard(battle, unit, locks);
                        return null;
                    },
                },
                "trait", KitShared5.Num(G5(traitBb, "sp")) > 0
                    ? M("afterHit", (Func<IAiBattle, Unit, Unit, AfterHitCtx, object>)((b, unit, target, hc) =>
                    {
                        if (target != null && target.alive && unit.skill != null && !unit.skill.active)
                            unit.skill.GainSp(KitShared5.Num(G5(traitBb, "sp")), "trait");
                        return null;
                    }))
                    : null,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    // DEA-X：按命中时与敌人的距离提高伤害（含 S2 狙击与 S3 每发炮弹）
                    double bonus = KitShared5.Num(G5(tb, "damage_scale"));
                    double minD = KitShared5.Num(G5(tb, "min_dist"));
                    double maxD = KitShared5.Num(G5(tb, "max_dist"));
                    if (bonus == 0 || maxD <= minD) return;
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.target == null || c.target.side != "enemy") return;
                        if (c.dmg == null || (!c.dmg.isAttack && !c.dmg.isSkill)) return;
                        double distance = Math.Sqrt((c.target.x - unit.x) * (c.target.x - unit.x) + (c.target.y - unit.y) * (c.target.y - unit.y));
                        double k = Math.Max(0, Math.Min(1, (distance - minD) / (maxD - minD)));
                        c.dmg.mul *= 1 + bonus * k;
                    }, 0, unit);
                }),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        unit.mem["wantedInterval"] = KitShared5.Num(G5(t0, "interval"), 8);
                        unit.mem["wantedScale"] = KitShared5.Num(G5(t0, "damage_scale"), 1);
                        unit.mem["wantedSelfAdd"] = KitShared5.Num(G5(t0, "damage_scale_add"));
                        var wanted = LemuenWantedOf(battle);
                        wanted.lemuens.Add(unit);
                        List<int> WantedKeys()
                        {
                            var keys = new List<int>();
                            foreach (var e in battle.enemies)
                                if (e.alive && !e.hidden && e.FindBuff("lemuen:wanted") != null)
                                    keys.AddRange(Body.BodyKeys((IBodyUnit)e));
                            return keys;
                        }
                        if (unit.skill != null)
                            unit.skill.AddTriggerRange((b, u) => new List<object>
                            {
                                new TriggerRangeEntry { keys = WantedKeys(), profile = unit.profile },
                            }, true);
                        string sig = null;
                        void Refresh()
                        {
                            var keys = KitShared6.Live(unit) ? WantedKeys() : new List<int>();
                            string s = string.Join(",", keys);
                            if (s == sig) return;
                            sig = s;
                            battle.SetExtraRange(unit, keys);
                        }
                        wanted.refreshRanges.Add(Refresh);
                        battle.On("tick", (ctx, _) => Refresh(), 0, unit);
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            sig = null;
                            Refresh();
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double iv = KitShared5.Num(G5(t1, "interval"), 20);
                        double atk = KitShared5.Num(G5(t1, "atk"));
                        double add = Math.Floor(KitShared5.Num(G5(t1, "add_count")));
                        double exAdd = Math.Floor(KitShared5.Num(G5(t1, "ex_add_count")));
                        bool Ready() => KitShared6.Live(unit) && battle.time - unit.deployedAt >= iv - 1e-6;
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            int seq = unit.deploySeq;
                            battle.After(iv, (b, __) =>
                            {
                                if (!KitShared6.Live(unit) || unit.deploySeq != seq) return;
                                if (atk != 0)
                                    b.AddBuff(unit, M("key", "lemuen:extradition", "mods", M("atkPct", atk)));
                                b.Fx("talent", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                                    "name", "extradition"));
                            }, unit);
                        }, 0, unit);
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G5(c, "unit") as Unit;
                            var skill = G5(c, "skill") as SkillRuntime;
                            if (!Ready() || skill == null || skill.kind != "ammo") return;
                            if (ReferenceEquals(u, unit))
                            {
                                if (add > 0) skill.AddAmmo(add);
                            }
                            else if (exAdd > 0 && u != null && u.side == "ally" && u.kind == "op"
                                && KitShared6.HasBond(u, "lateranoShip")) skill.AddAmmo(exAdd);
                        }, 0, unit);
                    })));
        }
    }
}
