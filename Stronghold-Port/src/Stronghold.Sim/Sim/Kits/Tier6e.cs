// Stronghold.Sim / Kits/Tier6e.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_6_11-mlyss.js … 6_13-angel2.js。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static readonly HashSet<string> RHINE = new HashSet<string>(StringComparer.Ordinal)
        {
            "char_108_silent", "char_128_plosis", "char_202_demkni", "char_249_mlyss", "char_1047_halo2",
        };

        static readonly Regex RX_RESPAWN = new Regex(@"(\d+(?:\.\d+)?)秒后自动刷新",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        static bool Fin6(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        // =============================================================================================================
        // 缪尔赛思 6_11（战术家）
        static Dictionary<string, object> Mlyss(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t1 = KitShared6.Tbb(def, 1);
            var mod = KitShared6.ModuleBb(chess);
            bool isDef = KitShared6.OnDefaultSkill(chess);
            string sid = KitShared6.SelectedSkill(chess, def);
            double reinfCut = KitShared3.TextNum(KitShared.Get(KitShared.Get(chess, "trait"), "moduleDesc"),
                new Regex(@"伤害降低(\d+(?:\.\d+)?)%", RegexOptions.Compiled | RegexOptions.CultureInvariant), 0) / 100;
            string tokId = (KitShared.Get(LA5(def, "talents")?.FirstOrDefault(), "tokenKey") as string)
                           ?? (LA5(chess, "tokens")?.OfType<string>().FirstOrDefault())
                           ?? "token_10030_mlyss_wtrman";
            double pulseIv = Math.Max(0.2, KitShared6.Bv(bb, "interval", 2));
            double bindDur = isDef ? KitShared6.Bv(bb, "duration", 1.5) : 0;

            var manifoldMods = M("atkPct", KitShared6.Num(G5(bb, "atk")));
            double manifoldAspd = KitShared6.Num(G5(bb, "attack_speed"));
            if (manifoldAspd != 0) manifoldMods["aspd"] = manifoldAspd;
            void BuffManifold(Battle battle, Unit t, double dur)
                => battle.AddBuff(t, M("key", "mlyss:s3", "mods", manifoldMods, "duration", dur));

            double rhineSp = KitShared6.Num(G5(mod, "sp"));
            double rhineSpOther = KitShared6.Num(G5(mod, "sp_other"));

            Dictionary<string, object> TokTal(Unit t, string key)
            {
                var list = LA5(t.def, "talents");
                if (list != null)
                    foreach (var x in list)
                    {
                        var tb = O5(x, "bb");
                        if (tb != null && tb.TryGetValue(key, out var v) && v is double)
                            return tb;
                    }
                return new Dictionary<string, object>(StringComparer.Ordinal);
            }

            double RespawnOf(Unit t) => KitShared6.Num(G5(TokTal(t, "scale"), "interval"),
                KitShared3.TextNum(KitShared6.Tdesc(def, 0), RX_RESPAWN, 25));

            bool IsRanged(Unit src)
            {
                var pos = KitShared.Get(src.def, "position") as string;
                return pos != null ? pos == "RANGED" : src.profile != null && src.profile.attack == "ranged";
            }

            Unit PickCopyTarget(Battle battle, Unit owner, Unit t)
            {
                Unit best = null;
                double[] bs = null;
                foreach (var a in battle.allyUnits)
                {
                    if (a.kind != "op" || !KitShared6.Live(a) || ReferenceEquals(a, owner)
                        || !Equals(a.ownerId, owner.ownerId)) continue;
                    var s = new double[]
                    {
                        Math.Max(Math.Abs(a.tileR - t.tileR), Math.Abs(a.tileC - t.tileC)),
                        -(a.@base.TryGetValue("atk", out var av) ? av : 0),
                        a.id,
                    };
                    bool less = bs == null;
                    if (!less)
                        for (int i = 0; i < 3; i++)
                        {
                            if (s[i] < bs[i]) { less = true; break; }
                            if (s[i] > bs[i]) break;
                        }
                    if (less) { best = a; bs = s; }
                }
                return best;
            }

            void CopyInto(Battle battle, Unit t, Unit src, double scale, bool ranged)
            {
                var sb = src.@base;
                var b = t.@base;
                b["maxHp"] = Math.Max(1, (sb.TryGetValue("maxHp", out var mh) && Fin6(mh) ? mh : b["maxHp"]) * scale);
                foreach (var key in new[] { "atk", "def", "res" })
                    if (sb.TryGetValue(key, out var v) && Fin6(v)) b[key] = v * scale;
                foreach (var key in new[] { "blockCnt", "bat", "aspd" })
                    if (sb.TryGetValue(key, out var v) && Fin6(v)) b[key] = v;
                if (src.rangeGrid is List<object> rg && rg.Count > 0) t.rangeGrid = src.rangeGrid;
                var sp = src.profile ?? new UnitProfile();
                var p = t.profile;
                if (p != null)
                {
                    p.attack = ranged ? "ranged" : "melee";
                    p.projectile = ranged
                        ? (sp.projectile != null && sp.projectile != "none" && sp.projectile != "orb" && sp.projectile != "beam"
                            ? sp.projectile : "bolt")
                        : "none";
                    p.canHitFly = ranged || sp.canHitFly;
                    if (!(sp.dmgType == "heal" || sp.dmgType == "none" || sp.noAttack || sp.noAttackUnlessSkill))
                        p.dmgType = sp.dmgType;
                    p.heal = null;
                    p.noAttack = false;
                    p.noAttackUnlessSkill = false;
                }
                battle.RemoveBuff(t, "mlyss:stolen");
                t.mem["mlyss"] = M("ranged", ranged, "from", (double)src.id, "stolenAtk", 0.0,
                    "stolenDef", 0.0, "attacks", 0.0);
                t.MarkDirty();
                t.hp = t.s.maxHp;
                battle.RefreshRange(t);
            }

            void CopyNearest(Battle battle, Unit unit, Unit t)
            {
                var src = PickCopyTarget(battle, unit, t);
                if (src == null)
                {
                    if (t.skill != null && t.skill.active)
                    {
                        t.skill.End("noTarget");
                        t.skill.GainSp(t.skill.spCost, "refund");
                    }
                    return;
                }
                CopyInto(battle, t, src, KitShared6.Num(G5(TokTal(t, "scale"), "scale"), 1), IsRanged(src));
                battle.Fx("copy", M("x", t.x, "y", t.y, "id", (double)t.id, "src", (double)src.id));
                if (rhineSp > 0 && src.def != null && RHINE.Contains(KitShared.Get(src.def, "charId") as string)
                    && unit.skill != null)
                    unit.skill.GainSp(rhineSp, "talent");
            }

            List<Unit> MineLive(Battle battle, Unit unit)
                => battle.allyUnits.Where(x => KitShared6.IsTok(x, tokId, unit) && KitShared6.Live(x)).ToList();

            Func<SkillCtx, object> s1Start = ctx =>
            {
                var battle = (Battle)ctx.battle;
                ctx.unit.mem["mlyDp"] = M("acc", 0.0, "got", 0.0);
                foreach (var t in MineLive(battle, ctx.unit)) BuffManifold(battle, t, ctx.skill.timeLeft);
                return null;
            };
            Func<SkillCtx, object> s1Tick = ctx =>
            {
                var battle = (Battle)ctx.battle;
                var unit = ctx.unit;
                if (!(unit.mem.TryGetValue("mlyDp", out var mv) && mv is Dictionary<string, object> m)) return null;
                double iv = Math.Max(0.1, KitShared6.Bv(bb, "interval", 1.364));
                double total = Math.Floor(KitShared6.Num(G5(bb, "fake_cost"), 11));
                double per = KitShared6.Bv(bb, "cost", 1);
                m["acc"] = KitShared6.Num(m["acc"]) + ctx.dt;
                while (KitShared6.Num(m["acc"]) + 1e-9 >= iv && KitShared6.Num(m["got"]) < total)
                {
                    m["acc"] = KitShared6.Num(m["acc"]) - iv;
                    m["got"] = KitShared6.Num(m["got"]) + 1;
                    battle.AddDp(unit.ownerId, per);
                }
                return null;
            };
            Func<SkillCtx, object> s1End = ctx =>
            {
                var battle = (Battle)ctx.battle;
                var unit = ctx.unit;
                var m = unit.mem.TryGetValue("mlyDp", out var mv) ? mv as Dictionary<string, object> : null;
                unit.mem["mlyDp"] = null;
                double total = Math.Floor(KitShared6.Num(G5(bb, "fake_cost"), 11));
                if (m != null && ctx.reason == "duration" && KitShared6.Num(m["got"]) < total)
                    battle.AddDp(unit.ownerId, (total - KitShared6.Num(m["got"])) * KitShared6.Bv(bb, "cost", 1));
                return null;
            };
            Func<SkillCtx, object> s2Start = ctx =>
            {
                var battle = (Battle)ctx.battle;
                var unit = ctx.unit;
                battle.AddDp(unit.ownerId, KitShared6.Num(G5(bb, "cost")));
                battle.Fx("dp", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", KitShared6.Num(G5(bb, "cost"))));
                foreach (var t in MineLive(battle, unit)) BuffManifold(battle, t, ctx.skill.timeLeft);
                return null;
            };

            var skills = KitShared5.Skills(
                ("skchr_mlyss_1", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk")), "aspd", KitShared6.Num(G5(bb, "attack_speed"))),
                    onStart = s1Start,
                    onTick = s1Tick,
                    onEnd = s1End,
                }),
                ("skchr_mlyss_2", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    onStart = s2Start,
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_mlyss_2")
                    {
                        double regen = KitShared6.Num(G5(bb, "hp_recovery_per_sec_by_max_hp_ratio"));
                        double dr = KitShared6.Num(G5(bb, "damage_resistance"));
                        battle.Every(0.25, (b, __) =>
                        {
                            bool on = unit.skill != null && unit.skill.active && KitShared6.Live(unit);
                            foreach (var t in battle.allyUnits)
                            {
                                if (!KitShared6.IsTok(t, tokId, unit) || t.profile == null) continue;
                                var m = t.mem.TryGetValue("mlyss", out var mv) ? mv as Dictionary<string, object> : null;
                                if (!(t.mem.TryGetValue("mlyssHits", out var hv) && hv is double))
                                    t.mem["mlyssHits"] = Math.Max(1, Math.Floor(KitShared6.Num(t.profile.hits, 1)));
                                double hits = KitShared6.Num(t.mem["mlyssHits"]);
                                bool ranged = m != null && Json.Truthy(G5(m, "ranged"));
                                t.profile.hits = on && ranged && KitShared6.Live(t) ? hits * 2 : hits; // 二连击
                                if (on && m != null && !ranged && KitShared6.Live(t))
                                {
                                    battle.AddBuff(t, M("key", "mlyss:eco", "duration", 0.4, "refresh", "replace",
                                        "visible", true, "mods", M("hpRegenRatio", regen)));
                                    KitShared.HoldProtect(battle, t, dr, 0.4, unit);
                                }
                            }
                        }, unit);
                        battle.On("beforeAttack", (ctx, _) => // 远程流形：随机攻击范围内的目标
                        {
                            var c = (BeforeAttackCtx)ctx;
                            var t = c.attacker;
                            if (!KitShared6.IsTok(t, tokId, unit)) return;
                            bool ranged = t.mem.TryGetValue("mlyss", out var mv) && mv is Dictionary<string, object> md
                                && Json.Truthy(G5(md, "ranged"));
                            if (!ranged || unit.skill == null || !unit.skill.active) return;
                            var cands = battle.EnemiesInKeys(t.rangeKeys, t, c.profile ?? KitShared6.Any());
                            if (cands.Count > 0) c.targets = new List<Unit> { battle.rng.Pick(cands) };
                        }, 0, unit);
                    }
                    if (rhineSpOther > 0)
                        battle.On("deploy", (ctx, _) => // 复制的莱茵生命干员再部署
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G5(c, "unit") as Unit;
                            if (Json.Truthy(G5(c, "initial")) || u == null || u.kind != "op"
                                || !Equals(u.ownerId, unit.ownerId)) return;
                            if (u.def == null || !RHINE.Contains(KitShared.Get(u.def, "charId") as string)
                                || u.skill == null) return;
                            if (battle.allyUnits.Any(t => KitShared6.IsTok(t, tokId, unit) && KitShared6.Live(t)
                                && t.mem.TryGetValue("mlyss", out var mv) && mv is Dictionary<string, object> md
                                && KitShared6.Num(G5(md, "from")) == u.id))
                                u.skill.GainSp(rhineSpOther, "talent");
                        }, 0, unit);
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        battle.AddDp(unit.ownerId, KitShared6.Num(G5(bb, "cost")));
                        battle.Fx("dp", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                            "n", KitShared6.Num(G5(bb, "cost"))));
                        bool ranged = false;
                        foreach (var t in MineLive(battle, unit))
                        {
                            BuffManifold(battle, t, ctx.skill.timeLeft);
                            if (t.mem.TryGetValue("mlyss", out var mv) && mv is Dictionary<string, object> md
                                && Json.Truthy(G5(md, "ranged"))) ranged = true;
                        }
                        if (ranged) // 刷新所有流形：活着的回满，被摧毁的立即刷新
                        {
                            foreach (var t in MineLive(battle, unit)) t.hp = t.s.maxHp;
                            var pending = unit.mem.TryGetValue("mlyssPending", out var pv) ? pv as List<object> : null;
                            if (pending != null)
                            {
                                var copy = pending.ToList();
                                pending.Clear();
                                foreach (var po in copy)
                                {
                                    if (!(po is Dictionary<string, object> pe)) continue;
                                    if (pe.TryGetValue("timer", out var tv) && tv is Sched sc) sc.Cancel();
                                    if (pe.TryGetValue("spawn", out var sv) && sv is Action act) act();
                                }
                            }
                        }
                        unit.mem["mlyssPulse"] = battle.Every(pulseIv, (b, __) =>
                        {
                            if (unit.skill == null || !unit.skill.active) return;
                            foreach (var t in battle.allyUnits)
                            {
                                if (!KitShared6.IsTok(t, tokId, unit) || !KitShared6.Live(t)) continue;
                                if (!t.mem.TryGetValue("mlyss", out var mv) || !(mv is Dictionary<string, object> md)) continue;
                                if (Json.Truthy(G5(md, "ranged"))) continue;
                                foreach (var e in battle.UnitsInGrid(t, KitShared6.AROUND8, "enemy"))
                                    KitShared6.PullToward(battle, t, e,
                                        KitShared.Get(KitShared.Get(KitShared.Get(t.def, "skill"), "bb"), "force"));
                                foreach (var e in t.blocking)
                                    if (e.alive)
                                        battle.ApplyStatus(e, "stun", new StatusOpts { duration = pulseIv + 0.1, source = unit });
                                battle.Fx("pulse", M("x", t.x, "y", t.y, "id", (double)t.id));
                            }
                        }, unit, null, true);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var unit = ctx.unit;
                        if (unit.mem.TryGetValue("mlyssPulse", out var pv) && pv is Sched sc) sc.Cancel();
                        unit.mem["mlyssPulse"] = null;
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // 净水即生命：流形 copy / respawn / 近战偷取 / 远程分裂
                    {
                        unit.mem["mlyssPending"] = new List<object>();
                        var S = KitShared6.Bstate(battle);
                        if (!S.TryGetValue("robbed", out var rv0) || !(rv0 is Dictionary<Unit, Dictionary<string, object>>))
                        {
                            S["robbed"] = new Dictionary<Unit, Dictionary<string, object>>();
                        }
                        var robbed = (Dictionary<Unit, Dictionary<string, object>>)S["robbed"];
                        bool Mine(Unit t) => KitShared6.IsTok(t, tokId, unit);
                        bool Clone(Unit t) => t != null && t.mem.TryGetValue("mlyssClone", out var c) && Json.Truthy(c);
                        bool Standing() => battle.allyUnits.Any(t => Mine(t) && KitShared6.Live(t) && !Clone(t));
                        void CancelPending()
                        {
                            var list = unit.mem.TryGetValue("mlyssPending", out var pv) ? pv as List<object> : null;
                            if (list == null) return;
                            foreach (var po in list)
                                if (po is Dictionary<string, object> pe && pe.TryGetValue("timer", out var tv) && tv is Sched sc)
                                    sc.Cancel();
                            list.Clear();
                        }
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var t = G5(c, "unit") as Unit;
                            if (!Mine(t)) return;
                            var clone = unit.mem.TryGetValue("mlyssCloneOf", out var co) ? co as Unit : null;
                            if (clone != null) // 分裂体：与本体同属性，不再 copy / split / respawn
                            {
                                unit.mem["mlyssCloneOf"] = null;
                                t.mem["mlyssClone"] = true;
                                t.mem["isClone"] = true;
                                CopyInto(battle, t, clone, 1, true);
                                return;
                            }
                            CancelPending();
                            t.mem["mlyssHome"] = new[] { t.tileR, t.tileC };
                            double sp = KitShared6.Num(G5(TokTal(t, "sp"), "sp"));
                            if (sp > 0 && !(unit.mem.TryGetValue("mlyssFirst", out var mf) && Json.Truthy(mf))
                                && t.skill != null)
                                t.skill.GainSp(sp, "talent"); // 精锐：首次部署 +5 SP
                            unit.mem["mlyssFirst"] = true;
                            if (unit.skill != null && unit.skill.active && unit.skill.isTimed)
                                BuffManifold(battle, t, unit.skill.timeLeft);
                        }, 0, unit);
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var t = G5(c, "unit") as Unit;
                            if (Mine(t) && !Clone(t)) CopyNearest(battle, unit, t);
                        }, 0, unit);
                        // 触发规则 MLYSS_WTRMAN：DEFAULT + 任意已复制流形范围里的敌人
                        if (unit.skill != null)
                            unit.skill.AddTriggerRange((b, u) => battle.allyUnits
                                .Where(t => Mine(t) && KitShared6.Live(t)
                                    && t.mem.TryGetValue("mlyss", out var mv) && mv != null)
                                .Cast<object>());
                        battle.On("tick", (ctx, _) => // 没有专属召唤物 kit 时，流形一就绪就复制
                        {
                            foreach (var t in battle.allyUnits.ToList())
                            {
                                if (!Mine(t) || !KitShared6.Live(t) || Clone(t)) continue;
                                if (!(t.kit is Dictionary<string, object> tk && Json.Truthy(KitShared.Get(tk, "generic")))) continue;
                                var sk = t.skill;
                                if (sk == null || sk.active || !sk.ready || sk.opCooling) continue;
                                if (PickCopyTarget(battle, unit, t) != null) sk.Activate("MLYSS_WTRMAN");
                            }
                        }, 0, unit);
                        battle.On("death", (ctx, _) => // 被击败后自动刷新
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var t = G5(c, "unit") as Unit;
                            var reason = G5(c, "reason") as string;
                            if (ReferenceEquals(t, unit)) { CancelPending(); return; }
                            if (!Mine(t) || Clone(t) || reason != "killed") return;
                            if (!t.mem.TryGetValue("mlyssHome", out var hv) || !(hv is int[] home)) return;
                            if (Standing()) return;
                            CancelPending();
                            int r = home[0], col = home[1];
                            var entry = new Dictionary<string, object>(StringComparer.Ordinal);
                            int tries = 0;
                            Action spawn = null;
                            spawn = () =>
                            {
                                var pending = unit.mem.TryGetValue("mlyssPending", out var pv) ? pv as List<object> : null;
                                if (pending == null) return;
                                int i = pending.IndexOf(entry);
                                if (i >= 0) pending.RemoveAt(i);
                                if (battle.finished || !KitShared6.Live(unit) || Standing()) return;
                                if (tries++ > 120) return;
                                if (battle.IsReservedTile(r, col) || battle.SpawnToken(unit, tokId, r, col) == null)
                                {
                                    entry["timer"] = battle.After(1, (b, s) => spawn(), unit);
                                    pending.Add(entry);
                                }
                            };
                            entry["spawn"] = spawn;
                            entry["timer"] = battle.After(RespawnOf(t), (b, s) => spawn(), unit);
                            ((List<object>)unit.mem["mlyssPending"]).Add(entry);
                        }, 0, unit);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var t = G5(c, "attacker") as Unit;
                            if (!Mine(t) || !KitShared6.Live(t)) return;
                            if (!t.mem.TryGetValue("mlyss", out var mv) || !(mv is Dictionary<string, object> m)) return;
                            var tal = TokTal(t, "steal_atk");
                            var targets = G5(c, "targets") as List<Unit> ?? new List<Unit>();
                            if (!Json.Truthy(G5(m, "ranged")))
                            { // 近战：每次攻击偷取攻击力 / 防御力（有上限）
                                double sa = KitShared6.Num(G5(tal, "steal_atk"));
                                double sd = KitShared6.Num(G5(tal, "steal_def"), sa);
                                double capA = KitShared6.Num(G5(tal, "steal_atk_max"), double.PositiveInfinity);
                                double capD = KitShared6.Num(G5(tal, "steal_def_max"), capA);
                                bool changed = false;
                                foreach (var e in targets)
                                {
                                    if (e == null || !e.alive || e.side != "enemy") continue;
                                    double ga = Math.Max(0, Math.Min(sa, capA - KitShared6.Num(m["stolenAtk"])));
                                    double gd = Math.Max(0, Math.Min(sd, capD - KitShared6.Num(m["stolenDef"])));
                                    if (!(ga > 0 || gd > 0)) break;
                                    m["stolenAtk"] = KitShared6.Num(m["stolenAtk"]) + ga;
                                    m["stolenDef"] = KitShared6.Num(m["stolenDef"]) + gd;
                                    if (!robbed.TryGetValue(e, out var rb))
                                        rb = M("atk", 0.0, "def", 0.0);
                                    rb["atk"] = KitShared6.Num(rb["atk"]) + ga;
                                    rb["def"] = KitShared6.Num(rb["def"]) + gd;
                                    robbed[e] = rb;
                                    battle.AddBuff(e, M("key", "mlyss:robbed",
                                        "mods", M("atkFlat", -KitShared6.Num(rb["atk"]), "defFlat", -KitShared6.Num(rb["def"])),
                                        "source", t));
                                    changed = true;
                                }
                                if (changed)
                                    battle.AddBuff(t, M("key", "mlyss:stolen",
                                        "mods", M("atkFlat", KitShared6.Num(m["stolenAtk"]),
                                            "defFlat", KitShared6.Num(m["stolenDef"]))));
                            }
                            else if (!Clone(t))
                            { // 远程：每 N 次攻击分裂一次
                                double every = Math.Max(1, Math.Floor(KitShared6.Bv(tal, "max_stack_cnt", 10)));
                                m["attacks"] = KitShared6.Num(m["attacks"]) + 1;
                                if (KitShared6.Num(m["attacks"]) % every != 0) return;
                                var tiles = new List<int[]>();
                                foreach (var pair in KitShared6.N4.Skip(1))
                                {
                                    var pr = pair as List<object>;
                                    int rr = t.tileR + (int)KitShared6.Num(pr[0]);
                                    int cc = t.tileC + (int)KitShared6.Num(pr[1]);
                                    if (battle.grid.InRect(rr, cc) && !battle.IsReservedTile(rr, cc)
                                        && battle.grid.CanStand(rr, cc, true))
                                        tiles.Add(new[] { rr, cc });
                                }
                                var tile = KitShared6.BestTile(battle, tiles);
                                if (tile == null) return;
                                unit.mem["mlyssCloneOf"] = t;
                                Unit cl = null;
                                try
                                {
                                    cl = battle.SpawnToken(unit, tokId, tile[0], tile[1],
                                        M("duration", KitShared6.Num(G5(tal, "interval"), 25), "kit", M("skill", null)));
                                }
                                finally { unit.mem["mlyssCloneOf"] = null; }
                                if (cl != null)
                                    battle.Fx("split", M("x", cl.x, "y", cl.y, "id", (double)cl.id, "src", (double)t.id));
                            }
                        }, 0, unit);
                        battle.On("damaged", (ctx, _) => // S3 远程流形：攻击附带束缚
                        {
                            var c = (DamagedCtx)ctx;
                            var t = c.source;
                            if (!Mine(t) || unit.skill == null || !unit.skill.active) return;
                            if (!(t.mem.TryGetValue("mlyss", out var mv) && mv is Dictionary<string, object> md)
                                || !Json.Truthy(G5(md, "ranged"))) return;
                            if (!(c.dmg != null && c.dmg.isAttack) || c.target == null || !c.target.alive || !(bindDur > 0)) return;
                            battle.ApplyStatus(c.target, "bind", new StatusOpts { duration = bindDur, source = unit });
                        }, 0, unit);
                        battle.On("hit", (ctx, _) => // 模组：援军 / 流形 受其阻挡的敌人伤害降低
                        {
                            var c = (HitCtx)ctx;
                            var t = c.target;
                            var s = c.source;
                            if (t == null || s == null || s.side != "enemy" || !ReferenceEquals(s.blockedBy, t)) return;
                            if (Mine(t))
                            {
                                var kit = t.kit as Dictionary<string, object>;
                                if (!(kit != null && Json.Truthy(KitShared.Get(kit, "fromTokens"))))
                                {
                                    double ds = KitShared6.Num(G5(TokTal(t, "damage_scale"), "damage_scale"), 1);
                                    if (ds > 0 && ds < 1 && c.dmg != null) c.dmg.mul *= ds;
                                }
                            }
                            else if (reinfCut > 0 && unit.trait.TryGetValue("reinforcement", out var ri) && ReferenceEquals(t, ri))
                            {
                                if (c.dmg != null) c.dmg.mul *= 1 - reinfCut;
                            }
                        }, 0, unit);
                        battle.Every(0.25, (b, __) => // 模组：被流形阻挡的敌人嘲讽 +N
                        {
                            foreach (var t in battle.allyUnits)
                            {
                                if (!Mine(t) || !KitShared6.Live(t) || t.blocking.Count == 0) continue;
                                double lv = KitShared6.Num(G5(TokTal(t, "taunt_level"), "taunt_level"));
                                if (!(lv > 0)) continue;
                                foreach (var e in t.blocking)
                                    if (e.alive)
                                        battle.AddBuff(e, M("key", "mlyss:exposed", "mods", M("taunt", lv),
                                            "duration", 0.4, "refresh", "replace", "source", t));
                            }
                        }, unit);
                    }),
                    Talent((battle, unit) => // 开源节流：莱茵生命干员再部署费用降低
                    {
                        var S = KitShared6.Bstate(battle);
                        if (!S.TryGetValue("rhine", out var rv) || !(rv is HashSet<object> rh))
                        {
                            rh = new HashSet<object>();
                            S["rhine"] = rh;
                        }
                        if (rh.Contains(unit.ownerId)) return;
                        rh.Add(unit.ownerId);
                        double cut = KitShared6.Num(G5(t1, "cost"));
                        double first = KitShared6.Num(G5(t1, "runtime_cost"));
                        battle.On("battleStart", (ctx, _) =>
                        {
                            var rh2 = battle.allyUnits
                                .Where(a => a.kind == "op" && Equals(a.ownerId, unit.ownerId) && a.def != null
                                    && RHINE.Contains(KitShared.Get(a.def, "charId") as string))
                                .OrderBy(a => a.deploySeq).ToList();
                            for (int i = 0; i < rh2.Count; i++)
                            {
                                var a = rh2[i];
                                a.@base["cost"] = Math.Max(0, a.@base["cost"] + cut + (i == 0 ? first : 0));
                            }
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 迷迭香 6_12（投掷手）
        static Dictionary<string, object> Rosmon(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            string sid = KitShared6.SelectedSkill(chess, def);
            double prob = KitShared6.Num(G5(bb, "attack@prob"));
            double stun = KitShared6.Num(G5(bb, "attack@stun"));
            string gearId = LA5(chess, "tokens")?.OfType<string>()
                                .FirstOrDefault(t => Regex.IsMatch(t, "rosmon_shield"))
                            ?? "token_10012_rosmon_shield";
            const double ROSMON_S2_SPLASH = 1.5;

            var skills = KitShared5.Skills(
                ("skchr_rosmon_1", () => new SkillSpec
                {
                    kind = "instant",
                    attack = M("onEachHit", (Func<SkillHitCtx, object>)(hc =>
                    {
                        var battle = hc.battle as Battle;
                        var target = hc.target;
                        if (battle == null || target == null || !target.alive) return null;
                        if (hc.kind != "main" && hc.kind != "splash") return null;
                        battle.DealDamage(hc.unit, target, battle.MakeDamage(M(
                            "amount", hc.unit.s.atk * KitShared6.Num(G5(bb, "extra_atk_scale"), 1),
                            "type", "arts", "isSkill", true, "tags", KitShared.Tags("skill"))));
                        return null;
                    })),
                }),
                ("skchr_rosmon_3", () => new SkillSpec
                {
                    kind = "duration",
                    allyTargets = false,
                    mods = M("batPct", KitShared6.BatOf(G5(bb, "base_attack_time"), def, true),
                        "atkPct", KitShared6.Num(G5(bb, "atk"))),
                    targeting = new TargetingSpec
                    {
                        maxTargets = Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "attack@max_target"), 2))),
                    },
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        int n = 0;
                        for (int i = 0; i < 2; i++)
                            if (KitShared6.SummonToken(battle, unit, gearId, "melee") != null) n++;
                        battle.Fx("summon", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)n));
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid != "skchr_rosmon_3") return;
                    battle.On("beforeAttack", (ctx, _) => // 仅选择被阻挡的敌人作为目标
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                        var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, c.profile ?? KitShared6.Any());
                        foreach (var e in battle.BlockedTargets(unit, c.profile ?? KitShared6.Any()))
                            if (!cands.Contains(e)) cands.Add(e);
                        cands.RemoveAll(e => e.blockedBy == null);
                        Targeting.SortEnemyTargets(battle, unit, cands, c.profile != null ? c.profile.priority : null);
                        double maxT = Math.Max(1, Math.Floor(KitShared6.Num(c.profile != null ? c.profile.maxTargets : null, 2)));
                        c.targets = cands.Take((int)maxT).ToList();
                    }, 0, unit);
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("batPct", KitShared6.BatOf(G5(bb, "base_attack_time"), def),
                        "atkPct", KitShared6.Num(G5(bb, "atk"))),
                    onStart = ctx =>
                    {
                        var unit = ctx.unit;
                        var p = unit.profile;
                        if (p == null) return null;
                        unit.mem["rosSaved"] = M("r", p.splashRadius, "n", (object)p.shockTimes);
                        p.splashRadius = Math.Max(KitShared6.Num(p.splashRadius, 0.9), ROSMON_S2_SPLASH);
                        p.shockTimes = KitShared6.Num(p.shockTimes, 2) + Math.Floor(KitShared6.Num(G5(bb, "add_times")));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var unit = ctx.unit;
                        var s = unit.mem.TryGetValue("rosSaved", out var sv) ? sv as Dictionary<string, object> : null;
                        if (s != null)
                        {
                            unit.profile.splashRadius = KitShared6.Num(G5(s, "r"));
                            unit.profile.shockTimes = G5(s, "n") is double nv ? nv : (double?)null;
                        }
                        unit.mem["rosSaved"] = null;
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // S2：攻击 / 余震的晕眩概率
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active) return;
                            if (!(stun > 0) || c.target == null || !c.target.alive || c.target.side != "enemy") return;
                            bool ok = c.dmg != null
                                && (c.dmg.isAttack || (c.dmg.tags != null && c.dmg.tags.Contains("aftershock")));
                            if (!ok) return;
                            if (battle.Rng() < prob)
                                battle.ApplyStatus(c.target, "stun", new StatusOpts { duration = stun, source = unit });
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 歼灭战装备
                    {
                        double v = KitShared6.Num(G5(t0, "def_penetrate_fixed"));
                        if (v != 0)
                            battle.AddBuff(unit, M("key", "rosmon:pierce", "mods", M("defIgnoreFlat", v),
                                "persist", true, "allowDead", true));
                    }),
                    Talent((battle, unit) => // 感知稳定
                    {
                        double atk = KitShared6.Num(G5(t1, "atk"));
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G5(c, "unit") as Unit;
                            if (!ReferenceEquals(u, unit) || atk == 0) return;
                            battle.After(0, (b, s) =>
                            {
                                if (!KitShared6.Live(unit)) return;
                                var casters = KitShared6.OpsOf(battle, unit.ownerId)
                                    .Where(a => (KitShared.Get(a.def, "profession") as string) == "CASTER").ToList();
                                var pick = battle.rng.Pick(casters);
                                if (pick == null) return;
                                battle.AddBuff(unit, M("key", "rosmon:stable", "mods", M("atkPct", atk)));
                                battle.AddBuff(pick, M("key", "rosmon:stable", "mods", M("atkPct", atk)));
                                battle.Fx("link", M("x", pick.x, "y", pick.y, "id", (double)pick.id,
                                    "src", (double)unit.id));
                            }, unit);
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 新约能天使 6_13（怪杰）
        static Dictionary<string, object> Angel2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string sid = KitShared6.SelectedSkill(chess, def);
            double steal = KitShared6.Num(G5(bb, "steal"));
            double extra = Math.Floor(KitShared6.Num(G5(bb, "addtional_ammo_each")));
            double shieldRatio = KitShared6.Num(G5(bb, "shield_max_hp_ratio"));
            double shieldDur = KitShared6.Num(G5(bb, "shield_max_duration"));
            string coordId = LA5(chess, "tokens")?.OfType<string>()
                                 .FirstOrDefault(t => Regex.IsMatch(t, "angel2_target"))
                             ?? "token_10056_angel2_target";
            const double AIRSTRIKE_RADIUS = 1;
            const int perAttack = 5;

            Buff DecayingShield(Battle battle, Unit u, string key, double total, double dur)
            {
                if (!(total > 0)) return null;
                bool decays = dur > 0;
                var desc = M("key", key, "shield", total,
                    "duration", decays ? (object)dur : double.PositiveInfinity,
                    "visible", true, "interval", decays ? 0.5 : 0.0);
                if (decays)
                    desc["onTick"] = (BuffHook)((buff, b, e) =>
                    {
                        buff.shield = Math.Max(0, buff.shield - (total * 0.5) / dur);
                        e.MarkDirty();
                    });
                return battle.AddBuff(u, desc);
            }

            Unit Coord(Battle battle, Unit unit)
                => battle.allyUnits.FirstOrDefault(t => KitShared6.IsTok(t, coordId, unit) && t.alive);

            void PlaceCoord(Battle battle, Unit unit)
            {
                unit.mem["angelCoord"] = false;
                if (Coord(battle, unit) != null) return;
                var t = KitShared6.SummonToken(battle, unit, coordId, "melee");
                if (t != null) battle.Fx("anchor", M("x", t.x, "y", t.y, "id", (double)t.id, "src", (double)unit.id));
            }

            var skills = KitShared5.Skills(
                ("skchr_angel2_1", () => new SkillSpec
                {
                    kind = "ammo",
                    ammo = (object)Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "attack@trigger_time"), 8))),
                    attack = M("atkScale", KitShared6.Num(G5(bb, "attack@atk_scale"), 1)),
                    targeting = new TargetingSpec { priority = "fly" },
                    onAttack = ctx =>
                    {
                        ctx.unit.mem["angelLeft"] = ctx.skill.ammoLeft - 1;
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double left = Math.Max(0, Math.Floor(KitShared6.Num(
                            unit.mem.TryGetValue("angelLeft", out var lv) ? lv : null)));
                        unit.mem["angelLeft"] = 0.0;
                        if (ctx.reason != "stopped" || !unit.alive || !(left > 0)) return null;
                        for (int i = 0; i < (int)left; i++)
                        {
                            var c = battle.EnemiesInKeys(unit.rangeKeys, unit, KitShared6.Any());
                            var e = battle.rng.Pick(c);
                            if (e == null) break;
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared6.Num(G5(bb, "attack@atk_scale"), 1),
                                "type", "phys", "isAttack", true, "isSkill", true,
                                "tags", KitShared.Tags("skill", "volley"))));
                            battle.Emit("ammoUsed", M("unit", unit, "left", left - i - 1, "skill", ctx.skill));
                        }
                        return null;
                    },
                }),
                ("skchr_angel2_3", () => new SkillSpec
                {
                    kind = "ammo",
                    ammo = (object)Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "attack@trigger_time"), 50))),
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    attack = M("atkScale", KitShared6.Num(G5(bb, "attack@atk_scale"), 1), "hits", (double)perAttack),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (Json.Truthy(unit.mem.TryGetValue("angelCoord", out var ac) ? ac : null))
                            PlaceCoord(battle, unit);
                        var c = Coord(battle, unit);
                        if (c == null) return null;
                        int r = c.tileR, col = c.tileC;
                        battle.Fx("airstrike", M("x", (double)col, "y", (double)r, "id", (double)unit.id,
                            "r", AIRSTRIKE_RADIUS));
                        foreach (var e in battle.FoesInRadius(col, r, AIRSTRIKE_RADIUS))
                        {
                            if (!e.alive || (e.s.flags.TryGetValue("untargetable", out var ut) && ut)) continue;
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared6.Num(G5(bb, "attack@cannon_atk_scale"), 1),
                                "type", "phys", "isSkill", true, "isSplash", true,
                                "tags", KitShared.Tags("skill", "delivery"))));
                        }
                        var waiting = battle.allyUnits.Where(a => a.kind == "op" && Equals(a.ownerId, unit.ownerId)
                            && !a.alive && !a.removed && !ReferenceEquals(a, unit)
                            && (KitShared.Get(a.def, "position") as string) != "RANGED"
                            && battle.grid.CanStand(r, col, false)).ToList();
                        if (waiting.Count == 0) return null;
                        waiting.Sort((a, b) =>
                        {
                            double d1 = b.respawnAt - a.respawnAt;
                            if (d1 < 0) return -1;
                            if (d1 > 0) return 1;
                            double d2 = (b.@base.TryGetValue("respawnTime", out var rb) ? rb : 0)
                                        - (a.@base.TryGetValue("respawnTime", out var ra) ? ra : 0);
                            if (d2 < 0) return -1;
                            if (d2 > 0) return 1;
                            return a.id - b.id;
                        });
                        var a2 = waiting[0];
                        battle.Retreat(c, "expired", true);
                        if (battle.Redeploy(a2, true, KitShared.L((double)r, (double)col)))
                        {
                            if (a2.skill != null) a2.skill.GainSp(KitShared6.Num(G5(bb, "attack@sp")), "skill");
                            battle.Fx("appear", M("x", (double)col, "y", (double)r, "id", (double)a2.id,
                                "src", (double)unit.id));
                        }
                        return null;
                    },
                    onAttack = ctx => // 5 连击的第 2..5 发（引擎消耗第 1 发）
                    {
                        var battle = (Battle)ctx.battle;
                        var skill = ctx.skill;
                        for (int i = 1; i < perAttack && skill.ammoLeft > 1; i++)
                        {
                            skill.ammoLeft--;
                            battle.Emit("ammoUsed", M("unit", ctx.unit, "left", skill.ammoLeft, "skill", skill));
                        }
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_angel2_1")
                        battle.On("skillStart", (ctx, _) => // 开局装填（在 skillStart 弹药加成之后）
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G5(c, "unit") as Unit;
                            var sk = G5(c, "skill") as SkillRuntime;
                            if (ReferenceEquals(u, unit) && sk != null) unit.mem["angelLeft"] = sk.ammoLeft;
                        }, -500, unit);
                    if (sid != "skchr_angel2_3") return;
                    battle.On("deploy", (ctx, _) => // 部署后获得投递坐标
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var u = G5(c, "unit") as Unit;
                        if (ReferenceEquals(u, unit)) unit.mem["angelCoord"] = Coord(battle, unit) == null;
                    }, 0, unit);
                    battle.On("tick", (ctx, _) =>
                    {
                        if (!(unit.mem.TryGetValue("angelCoord", out var ac) && Json.Truthy(ac))) return;
                        if (!KitShared6.Live(unit)) return;
                        if (battle.EnemiesInKeys(unit.rangeKeys, unit, KitShared6.Any()).Count == 0) return;
                        PlaceCoord(battle, unit);
                    }, 0, unit);
                }),
                "skill", new SkillSpec
                {
                    kind = "ammo",
                    ammo = (object)Math.Max(1, Math.Floor(KitShared6.Num(G5(bb, "attack@trigger_time"), 10))),
                    mods = M("batPct", KitShared6.BatOf(G5(bb, "base_attack_time"), def)),
                    attack = M("atkScale", KitShared6.Num(G5(bb, "attack@atk_scale"), 1)),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var cands = battle.AlliesInGrid(unit)
                            .Where(a => !ReferenceEquals(a, unit) && a.kind == "op" && KitShared6.Live(a)).ToList();
                        cands.Sort((a, b) => Targeting.AggroCmp(a, b).CompareTo(0));
                        var victim = steal > 0 && cands.Count > 0 ? cands[0] : null;
                        unit.mem["angelVictim"] = victim;
                        DecayingShield(battle, unit, "angel2:barrier", unit.s.maxHp * shieldRatio, shieldDur);
                        if (victim != null)
                        {
                            battle.AddBuff(victim, M("key", "angel2:stolen", "mods", M("aspd", -steal),
                                "source", unit, "visible", true));
                            battle.AddBuff(unit, M("key", "angel2:steal", "mods", M("aspd", steal)));
                            DecayingShield(battle, victim, "angel2:barrier", victim.s.maxHp * shieldRatio, shieldDur);
                            if (extra > 0) ctx.skill.AddAmmo(extra);
                            battle.Fx("steal", M("x", victim.x, "y", victim.y, "id", (double)victim.id,
                                "src", (double)unit.id));
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var v = unit.mem.TryGetValue("angelVictim", out var vv) ? vv as Unit : null;
                        unit.mem["angelVictim"] = null;
                        if (v != null) battle.RemoveBuff(v, "angel2:stolen");
                        battle.RemoveBuff(unit, "angel2:steal");
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // 火力电台
                    {
                        double hr = KitShared6.Num(G5(t0, "hp_ratio"));
                        double prob = KitShared6.Num(G5(t0, "prob"));
                        double sc = KitShared6.Num(G5(t0, "aoe_atk_scale"), KitShared6.Num(G5(t0, "damage_scale")));
                        battle.On("ammoUsed", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G5(c, "unit") as Unit;
                            if (!KitShared6.Live(unit) || u == null || u.side != "ally") return;
                            if (hr > 0) battle.Heal(unit, unit, unit.s.maxHp * hr, new HealOpts { self = true, silent = true });
                            if (!(prob > 0) || !(sc > 0) || battle.Rng() >= prob) return;
                            var cands = battle.EnemiesInKeys(u.rangeKeys ?? new List<int>(), u, KitShared6.Any());
                            if (cands.Count == 0) return;
                            Targeting.SortEnemyTargets(battle, u, cands, null);
                            var ct = cands[0];
                            battle.Fx("airstrike", M("x", ct.x, "y", ct.y, "id", (double)unit.id,
                                "r", AIRSTRIKE_RADIUS));
                            foreach (var e in battle.FoesInRadius(ct.x, ct.y, AIRSTRIKE_RADIUS, true))
                            {
                                if (!e.alive || (e.s.flags.TryGetValue("untargetable", out var ut) && ut)) continue;
                                battle.DealDamage(unit, e, battle.MakeDamage(M(
                                    "amount", unit.s.atk * sc, "type", "phys", "isSkill", true, "isSplash", true,
                                    "tags", KitShared.Tags("talent", "airstrike"))));
                            }
                        }, 0, unit);
                    }),
                    Talent((battle, unit) => // 铳弹协约
                    {
                        double atk = KitShared6.Num(G5(t1, "atk"));
                        double mult = KitShared6.Num(G5(t1, "mult"), 1);
                        if (atk == 0) return;
                        KitShared6.Aura(battle, unit, 0.5, () =>
                        {
                            foreach (var a in battle.allyUnits)
                            {
                                if (!KitShared6.Live(a) || a.kind != "op" || a.skill == null || a.skill.kind != "ammo") continue;
                                battle.AddBuff(a, M("key", "angel2:covenant",
                                    "mods", M("atkPct", atk * (KitShared6.HasBond(a, "lateranoShip") ? mult : 1)),
                                    "duration", 0.75, "refresh", "replace"));
                            }
                        });
                    }),
                    Talent((battle, unit) => // 精锐模组：HP > 80% ⇒ SP +0.25/s
                    {
                        double thr = KitShared6.Bv(tb, "hp_ratio", 0);
                        double spr = KitShared6.Bv(tb, "sp_recovery_per_sec", 0);
                        if (!(spr > 0) || !tb.ContainsKey("angel2_tr[e].hp_ratio")) return;
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            if (unit.hpRatio > KitShared6.Num(tb["angel2_tr[e].hp_ratio"], thr))
                                battle.AddBuff(unit, M("key", "angel2:calm", "mods", M("spRecoveryFlat", spr),
                                    "duration", 0.4, "refresh", "replace"));
                        });
                    })));
        }
    }
}
