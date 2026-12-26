// Stronghold.Sim / Kits/Tier6g.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_6_18-whitw2.js。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 荒芜拉普兰德 6_18（驭械术师）
        static Dictionary<string, object> Whitw2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            string sid = KitShared6.SelectedSkill(chess, def);
            double spreadTime = Math.Max(0, KitShared6.Num(G5(bb, "attack@times"), 1.3));
            double R = KitShared6.Num(G5(bb, "attack@range_radius"), 0.9);
            double dmgScale = KitShared6.Num(G5(bb, "attack@magic_atk_scale"), 1);
            double fear = KitShared6.Num(G5(bb, "attack@fear"));
            double slow = KitShared6.Num(G5(bb, "attack@move_speed"));
            object skillGridW = KitShared6.SkillGridOf(def);

            const double SPR_V0 = 0.1, SPR_ACC = 1.9, SPR_MAX = 2;
            const double CHS_V0 = 2, CHS_ACC = 1, CHS_MAX = 4;
            const double REAPPEAR_SIDE = 1.5;
            const double ORBIT_R = 0.9, ORBIT_V = 1;

            bool Still(Unit e)
                => e.blockedBy != null || !e.moving || !(e.s.moveSpeed > 0)
                   || (e.s.flags.TryGetValue("stun", out var v1) && v1)
                   || (e.s.flags.TryGetValue("freeze", out var v2) && v2)
                   || (e.s.flags.TryGetValue("bind", out var v3) && v3)
                   || (e.s.flags.TryGetValue("sleep", out var v4) && v4)
                   || (e.s.flags.TryGetValue("noMove", out var v5) && v5);

            int DroneCount(Unit unit)
                => 1 + (int)Math.Floor(KitShared6.Num(G5(bb, "attack@cnt")))
                   + (KitShared6.Num(unit.mem.TryGetValue("wolfStage", out var ws) ? ws : null) >= 3 ? 1 : 0);

            void ReleaseDrones(Unit unit, int k)
            {
                if (!(unit.mem.TryGetValue("drones", out var dv) && dv is List<object> list)) return;
                double a0 = DetMath.Atan2(unit.fwd.r, unit.fwd.c);
                for (int i = 0; i < k; i++)
                {
                    double a = a0 + (2 * Math.PI * i) / k;
                    list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x"] = unit.x, ["y"] = unit.y,
                        ["hx"] = DetMath.Cos(a), ["hy"] = DetMath.Sin(a),
                        ["v"] = SPR_V0, ["age"] = 0.0, ["phase"] = "spread", ["t"] = null, ["cd"] = 0.0,
                        ["rampId"] = null, ["ramp"] = 0.0, ["orbit"] = null,
                    });
                }
            }

            // 速度 v → v + acc·dt（封顶）；位移取前后速度的平均（等加速度下精确）
            double Accel(Dictionary<string, object> d, double maxV, double acc, double dt)
            {
                double v0 = KitShared6.Num(G5(d, "v"));
                double v1 = Math.Min(maxV, v0 + acc * dt);
                double s = ((v0 + v1) / 2) * dt;
                d["v"] = v1;
                return s;
            }

            Unit PickTarget(Battle battle, Unit unit, Dictionary<string, object> d, Func<Unit, bool> ok)
            {
                Unit best = null;
                double bd = double.PositiveInfinity, bh = double.PositiveInfinity;
                double dx0 = KitShared6.Num(G5(d, "x")), dy0 = KitShared6.Num(G5(d, "y"));
                foreach (var e in battle.enemies)
                {
                    if (!ok(e)) continue;
                    double de = DetMath.Hypot(e.x - dx0, e.y - dy0), dh = DetMath.Hypot(e.x - unit.x, e.y - unit.y);
                    if (de < bd - 1e-9 || (de <= bd + 1e-9 && dh < bh - 1e-9)) { best = e; bd = de; bh = dh; }
                }
                return best;
            }

            void Circle(Dictionary<string, object> d, double dt)
            {
                double x = KitShared6.Num(G5(d, "x")), y = KitShared6.Num(G5(d, "y"));
                double hx = KitShared6.Num(G5(d, "hx")), hy = KitShared6.Num(G5(d, "hy"));
                if (!(G5(d, "orbit") is Dictionary<string, object> orbit))
                {
                    orbit = M("cx", x - hy * ORBIT_R, "cy", y + hx * ORBIT_R);
                    d["orbit"] = orbit;
                }
                double cx = KitShared6.Num(G5(orbit, "cx")), cy = KitShared6.Num(G5(orbit, "cy"));
                double a = DetMath.Atan2(y - cy, x - cx) + (ORBIT_V / ORBIT_R) * dt;
                d["x"] = cx + ORBIT_R * DetMath.Cos(a);
                d["y"] = cy + ORBIT_R * DetMath.Sin(a);
                d["hx"] = -DetMath.Sin(a);
                d["hy"] = DetMath.Cos(a);
            }

            void FlyDrone(Battle battle, Unit unit, Dictionary<string, object> d, double dt, Func<Unit, bool> ok)
            {
                d["cd"] = Math.Max(0, KitShared6.Num(G5(d, "cd")) - dt);
                string phase = G5(d, "phase") as string;
                if (phase == "spread")
                {
                    double s = Accel(d, SPR_MAX, SPR_ACC, dt);
                    d["x"] = KitShared6.Num(G5(d, "x")) + KitShared6.Num(G5(d, "hx")) * s;
                    d["y"] = KitShared6.Num(G5(d, "y")) + KitShared6.Num(G5(d, "hy")) * s;
                    d["age"] = KitShared6.Num(G5(d, "age")) + dt;
                    if (KitShared6.Num(G5(d, "age")) + 1e-9 < spreadTime) return;
                    d["phase"] = phase = "seek";
                }
                var tNow = G5(d, "t") as Unit;
                if (phase == "lock" && !ok(tNow))
                {
                    // 目标离场 / 不可选：在那个点上 1.5 边长的正方形内随机重现（以她的朝右坐标系抽取）
                    double h = REAPPEAR_SIDE / 2;
                    double dr0 = battle.rng.Range(-h, h), dc0 = battle.rng.Range(-h, h);
                    double ar0, ac0;
                    switch (Dir.Norm(unit.dir))
                    {
                        case "UP": ar0 = dc0; ac0 = 0 - dr0; break;
                        case "LEFT": ar0 = 0 - dr0; ac0 = 0 - dc0; break;
                        case "DOWN": ar0 = 0 - dc0; ac0 = dr0; break;
                        default: ar0 = dr0; ac0 = dc0; break;
                    }
                    d["x"] = (tNow != null ? tNow.x : 0) + ac0;
                    d["y"] = (tNow != null ? tNow.y : 0) + ar0;
                    d["t"] = null;
                    d["phase"] = phase = "seek";
                }
                else if (phase == "chase" && !ok(tNow))
                {
                    d["t"] = null;
                    d["phase"] = phase = "seek";
                }
                if (phase == "seek")
                {
                    var pick = PickTarget(battle, unit, d, ok);
                    if (pick == null) { Circle(d, dt); return; }
                    d["t"] = pick;
                    d["phase"] = phase = "chase";
                    d["v"] = CHS_V0;
                    d["orbit"] = null;
                    battle.Fx("droneLock", M("x", pick.x, "y", pick.y, "id", (double)pick.id, "src", (double)unit.id));
                }
                var t = G5(d, "t") as Unit;
                if (phase == "chase")
                {
                    double s = Accel(d, CHS_MAX, CHS_ACC, dt);
                    if (Body.BodyDist((IBodyUnit)t, KitShared6.Num(G5(d, "x")), KitShared6.Num(G5(d, "y"))) > s + 1e-9)
                    {
                        double dx = t.x - KitShared6.Num(G5(d, "x")), dy = t.y - KitShared6.Num(G5(d, "y"));
                        double L = DetMath.Hypot(dx, dy);
                        if (L > 1e-9) { d["hx"] = dx / L; d["hy"] = dy / L; }
                        d["x"] = KitShared6.Num(G5(d, "x")) + KitShared6.Num(G5(d, "hx")) * s;
                        d["y"] = KitShared6.Num(G5(d, "y")) + KitShared6.Num(G5(d, "hy")) * s;
                        return;
                    }
                    d["phase"] = "lock"; // 追上：使目标恐惧并锁定其攻击
                    if (fear > 0) battle.ApplyStatus(t, "fear", new StatusOpts { duration = fear, source = unit });
                }
                d["x"] = t.x;
                d["y"] = t.y;
                if (KitShared6.Num(G5(d, "cd")) > 1e-9 || !ok(t) || !unit.alive) return;
                d["cd"] = unit.s.interval;
                var f = unit.profile != null && unit.profile.funnel != null
                    ? unit.profile.funnel : new FunnelSpec();
                double ramp = G5(d, "rampId") is double ri && (int)ri == t.id
                    ? Math.Min(f.max, KitShared6.Num(G5(d, "ramp")) + f.delta)
                    : f.init;
                d["ramp"] = ramp;
                d["rampId"] = (double)t.id;
                battle.Fx("drone", M("x", KitShared6.Num(G5(d, "x")), "y", KitShared6.Num(G5(d, "y")),
                    "id", (double)unit.id));
                battle.DealDamage(unit, t, battle.MakeDamage(M(
                    "amount", unit.s.atk * unit.s.atkScaleMul * ramp, "type", "arts",
                    "tags", KitShared.Tags("droneAttack"))));
            }

            var skills = KitShared5.Skills(
                ("skchr_whitw2_1", () => new SkillSpec
                {
                    kind = "toggle",
                    allyTargets = false,
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    targeting = new TargetingSpec { rangeGrid = KitShared6.WholeField(), showOwnRange = true },
                    onStart = ctx =>
                    {
                        ctx.unit.mem["lazyLock"] = null;
                        return null;
                    },
                }),
                ("skchr_whitw2_2", () => new SkillSpec
                {
                    kind = "duration",
                    allyTargets = false,
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    targeting = skillGridW != null ? new TargetingSpec { rangeGrid = skillGridW } : null,
                    attack = M(
                        "hits", 1.0,
                        "funnelBodyHits", 0.0,
                        "funnelMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                        {
                            var f = unit.profile != null && unit.profile.funnel != null
                                ? unit.profile.funnel : new FunnelSpec();
                            if (!(unit.mem.TryGetValue("hunt", out var hv) && hv is Dictionary<string, object> m)) return f.init;
                            var ramp = G5(m, "ramp") as Dictionary<int, double>;
                            if (ramp == null) return f.init;
                            double v = ramp.TryGetValue(target.id, out var cur) ? Math.Min(f.max, cur + f.delta) : f.init;
                            ramp[target.id] = v;
                            return v;
                        }),
                        "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            if (hc.kind != "main" || hc.target == null || !hc.target.alive
                                || !(KitShared6.Num(G5(bb, "attack@fear")) > 0)) return null;
                            var battle = hc.battle as Battle;
                            if (battle == null) return null;
                            if (battle.Rng() < KitShared6.Num(G5(bb, "attack@prob")))
                                battle.ApplyStatus(hc.target, "fear", new StatusOpts
                                {
                                    duration = KitShared6.Num(G5(bb, "attack@fear")), source = hc.unit,
                                });
                            return null;
                        })),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["hunt"] = M("locks", new List<Unit>(), "ramp", new Dictionary<int, double>());
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["hunt"] = null;
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "trait", sid == "skchr_whitw2_1" ? M("hits", 2.0) : null,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_whitw2_1")
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            bool Ok(Unit e) => e != null && e.alive && !e.hidden
                                && Targeting.CanTargetEnemy(unit, e, KitShared6.Any());
                            var L = unit.mem.TryGetValue("lazyLock", out var lv) ? lv as Unit : null;
                            if (!Ok(L) || !Still(L))
                            {
                                var cands = battle.enemies.Where(e => Ok(e) && Still(e)).ToList();
                                L = cands.Count > 0 ? battle.rng.Pick(cands) : null;
                                unit.mem["lazyLock"] = L;
                            }
                            if (L != null) { c.targets = new List<Unit> { L }; return; }
                            // 没有站桩目标：打她自己的（初始）范围
                            var own = battle.EnemiesInKeys(unit.baseRangeKeys ?? new List<int>(), unit,
                                c.profile ?? KitShared6.Any());
                            Targeting.SortEnemyTargets(battle, unit, own, c.profile != null ? c.profile.priority : null);
                            c.targets = own.Take(1).ToList();
                        }, 0, unit);
                    }
                    if (sid == "skchr_whitw2_2")
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            var m = unit.mem.TryGetValue("hunt", out var hv) ? hv as Dictionary<string, object> : null;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active || m == null) return;
                            var cands = battle.EnemiesInKeys(unit.rangeKeys, unit, c.profile ?? KitShared6.Any());
                            foreach (var e in battle.BlockedTargets(unit, c.profile ?? KitShared6.Any()))
                                if (!cands.Contains(e)) cands.Add(e);
                            if (cands.Count == 0) { c.targets = new List<Unit>(); return; }
                            int n = 1 + (int)Math.Floor(Limits.BoundedCount(KitShared6.Num(G5(bb, "attack@cnt")),
                                        Limits.BbCap("attack@cnt"), 0))
                                    + (KitShared6.Num(unit.mem.TryGetValue("wolfStage", out var ws) ? ws : null) >= 3 ? 1 : 0);
                            var locks = (m["locks"] as List<Unit> ?? new List<Unit>())
                                .Where(e => e.alive && cands.Contains(e)).Take(n).ToList();
                            while (locks.Count < n)
                            {
                                var free = cands.Where(e => !locks.Contains(e)).ToList();
                                locks.Add(battle.rng.Pick(free.Count > 0 ? free : cands));
                            }
                            m["locks"] = locks;
                            c.targets = locks.ToList();
                        }, 0, unit);
                    }
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared6.Num(G5(bb, "atk"))),
                    attack = M("noAttack", true),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["drones"] = new List<object>();
                        unit.mem["droneAcc"] = 0.0;
                        ReleaseDrones(unit, DroneCount(unit));
                        battle.Fx("drones", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                            "n", (double)((List<object>)unit.mem["drones"]).Count));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double dt = ctx.dt;
                        var D = unit.mem.TryGetValue("drones", out var dv) ? dv as List<object> : null;
                        if (D == null) return null;
                        bool Gone() => !unit.alive || !ReferenceEquals(unit.mem.TryGetValue("drones", out var cur) ? cur : null, D);
                        int add = DroneCount(unit) - D.Count;
                        if (add > 0)
                        {
                            ReleaseDrones(unit, add);
                            battle.Fx("drones", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)add));
                        }
                        bool Ok(Unit e) => e != null && e.alive && !e.hidden
                            && Targeting.CanTargetEnemy(unit, e, KitShared6.Any());
                        foreach (var dd in D.ToList())
                        {
                            if (Gone()) return null;
                            FlyDrone(battle, unit, (Dictionary<string, object>)dd, dt, Ok);
                        }
                        if (Gone()) return null;
                        var near = new HashSet<Unit>();
                        foreach (var dd in D)
                        {
                            var dm = (Dictionary<string, object>)dd;
                            foreach (var e in battle.FoesInRadius(KitShared6.Num(G5(dm, "x")), KitShared6.Num(G5(dm, "y")), R))
                                if (Ok(e)) near.Add(e);
                        }
                        if (slow != 0)
                            foreach (var e in near)
                                battle.AddBuff(e, M("key", "whitw2:slow", "duration", 0.2, "refresh", "replace",
                                    "mods", M("moveMul", Math.Max(0, 1 + slow)), "source", unit));
                        unit.mem["droneAcc"] = KitShared6.Num(unit.mem["droneAcc"]) + dt;
                        if (KitShared6.Num(unit.mem["droneAcc"]) + 1e-9 >= 1)
                        {
                            unit.mem["droneAcc"] = KitShared6.Num(unit.mem["droneAcc"]) - 1;
                            foreach (var e in near.ToList())
                            {
                                if (Gone()) return null;
                                if (e.alive)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                                        "amount", unit.s.atk * dmgScale, "type", "arts", "isSkill", true,
                                        "tags", KitShared.Tags("skill", "drone", "dot"))));
                            }
                            // （已锁定目标的浮游单元随其每次攻击自行脉冲）
                            foreach (var dd in D)
                            {
                                var dm = (Dictionary<string, object>)dd;
                                if ((G5(dm, "phase") as string) != "lock")
                                    battle.Fx("drone", M("x", KitShared6.Num(G5(dm, "x")),
                                        "y", KitShared6.Num(G5(dm, "y")), "id", (double)unit.id));
                            }
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["drones"] = null;
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => // 头狼
                    {
                        double iv = Math.Max(1, KitShared6.Num(G5(t0, "interval"), 20));
                        double cap = KitShared6.Num(G5(t0, "scale"), 1);
                        double sil = KitShared6.Num(G5(t0, "attack@silence_duration"));
                        var baseFunnel = unit.profile != null && unit.profile.funnel != null
                            ? new FunnelSpec
                            {
                                init = unit.profile.funnel.init,
                                delta = unit.profile.funnel.delta,
                                max = unit.profile.funnel.max,
                            }
                            : null;
                        int baseHits = (int)Math.Max(1, Math.Floor(KitShared6.Num(unit.profile != null ? (object)unit.profile.hits : null, 1)));
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            unit.mem["wolfStage"] = 0.0;
                            if (unit.profile != null)
                            {
                                unit.profile.hits = baseHits;
                                if (baseFunnel != null)
                                    unit.profile.funnel = new FunnelSpec
                                    {
                                        init = baseFunnel.init, delta = baseFunnel.delta, max = baseFunnel.max,
                                    };
                            }
                        }, 0, unit);
                        KitShared6.Aura(battle, unit, 1, () =>
                        {
                            int st = (int)Math.Min(3, Math.Floor((battle.time - unit.deployedAt + 1e-6) / iv));
                            if (st <= (int)KitShared6.Num(unit.mem.TryGetValue("wolfStage", out var ws) ? ws : null)) return;
                            unit.mem["wolfStage"] = (double)st;
                            // 1 阶段：伤害上限提高（浮游单元上限 × scale）
                            if (st >= 1 && baseFunnel != null && unit.profile != null)
                                unit.profile.funnel = new FunnelSpec
                                {
                                    init = baseFunnel.init, delta = baseFunnel.delta, max = baseFunnel.max * cap,
                                };
                            // 3 阶段：数量 +1（每次普通攻击多一个浮游单元命中，S3 多释放一个）
                            if (st >= 3 && unit.profile != null) unit.profile.hits = baseHits + 1;
                            battle.Fx("talent", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                                "name", "alpha", "stage", (double)st));
                        });
                        // 2 阶段：造成伤害时使目标特殊能力失效 2 秒（沉默）
                        if (sil > 0)
                            battle.On("damaged", (ctx, _) =>
                            {
                                var c = (DamagedCtx)ctx;
                                if (!ReferenceEquals(c.source, unit)) return;
                                if (KitShared6.Num(unit.mem.TryGetValue("wolfStage", out var ws) ? ws : null) < 2) return;
                                if (c.target == null || !c.target.alive || c.target.side != "enemy" || c.type == "element") return;
                                battle.ApplyStatus(c.target, "silence", new StatusOpts { duration = sil, source = unit });
                            }, 0, unit);
                    }),
                    Talent((battle, unit) => // 叙拉古的荣幸：每个玩家一份团队效果，取最强数值
                    {
                        var S = KitShared6.Bstate(battle);
                        if (!S.TryGetValue("siracusa", out var sv) || !(sv is Dictionary<object, object>))
                        {
                            S["siracusa"] = new Dictionary<object, object>();
                        }
                        var siraMap = (Dictionary<object, object>)S["siracusa"];
                        object oid = unit.ownerId ?? KitShared6.NULL_KEY;
                        double sp = KitShared6.Num(G5(t1, "sp"));
                        double as_ = KitShared6.Num(G5(t1, "attack_speed"));
                        if (siraMap.TryGetValue(oid, out var cv) && cv is Dictionary<string, object> cur)
                        {
                            cur["sp"] = Math.Max(KitShared6.Num(G5(cur, "sp")), sp);
                            cur["as"] = Math.Max(KitShared6.Num(G5(cur, "as")), as_);
                            return;
                        }
                        var cfg = M("sp", sp, "as", as_);
                        siraMap[oid] = cfg;
                        bool Sira(Unit u) => u != null && u.kind == "op" && Equals(u.ownerId, unit.ownerId)
                            && KitShared6.HasBond(u, "siracusaShip");
                        // 初始技力 +sp：每次（再）部署都从 +sp 开始（联防携带的技力不叠加）
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G5(c, "unit") as Unit;
                            if (!(KitShared6.Num(G5(cfg, "sp")) > 0) || !Sira(u) || u.skill == null) return;
                            if (Json.Truthy(G5(c, "initial")) && u.carry != null
                                && KitShared.Get(u.carry, "sp") is double csp && !double.IsNaN(csp) && !double.IsInfinity(csp)) return;
                            u.skill.GainSp(KitShared6.Num(G5(cfg, "sp")), "talent");
                        }, 0, unit);
                        // 精锐：首次触发技能后攻击速度 +as
                        battle.On("skillStart", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var u = G5(c, "unit") as Unit;
                            if (KitShared6.Num(G5(cfg, "as")) == 0 || !Sira(u)) return;
                            if (u.mem.TryGetValue("siracusaHonor", out var hv) && KitShared6.Num(hv) == u.deploySeq) return;
                            u.mem["siracusaHonor"] = (double)u.deploySeq;
                            battle.AddBuff(u, M("key", "whitw2:honor", "mods", M("aspd", KitShared6.Num(G5(cfg, "as")))));
                        }, 0, unit);
                    })));
        }
    }
}
