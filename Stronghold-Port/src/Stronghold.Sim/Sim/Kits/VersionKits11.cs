// Stronghold.Sim / Kits/VersionKits11.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/op-oxi.js —— 塔露拉 (char_4247_oxi)，6★ 本源近卫自选 operator kit。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        const string OX_S1 = "skchr_oxi_1", OX_S2 = "skchr_oxi_2", OX_S3 = "skchr_oxi_3";
        const double OX_RETALIATE_RADIUS = 0.9;
        const double OX_GUARD_PRIORITY = 1000;
        const double OX_TRAIL_DURATION = 5;
        const double OX_FIELD_LIFETIME_RATIO = 2;
        const double OX_WAVE_MAX_BACK = 11;
        const double OX_SHOT_LIFETIME = 25;
        const string OX_GUARD_KEY = "skill:oxi:guard";
        const string OX_WINDOW_KEY = "skill:oxi:guardWindow";
        const string OX_STACK_KEY = "skill:oxi:stack";

        sealed class OxiShot
        {
            public double x, y, dx, dy, left, age, wait;
            public bool done;
            public OxiWave wave;
        }

        sealed class OxiWave { public double atk; public HashSet<Unit> hit = new HashSet<Unit>(); }

        sealed class OxiTrail { public double until, next; public int tile; }
        sealed class OxiBurn { public double next, until; }

        sealed class OxiField
        {
            public Dictionary<int, double> tiles = new Dictionary<int, double>();
            public Dictionary<Unit, OxiTrail> trails = new Dictionary<Unit, OxiTrail>();
            public Dictionary<Unit, OxiBurn> burning = new Dictionary<Unit, OxiBurn>();
        }

        sealed class OxiRainSlot { public Unit unit; }

        static readonly ConditionalWeakTable<Battle, OxiRainSlot> OX_RAIN
            = new ConditionalWeakTable<Battle, OxiRainSlot>();

        static int OxiTileKey(Unit e) => e.tileR * Constants.COLS + e.tileC;

        static bool OxiRetaliable(Unit e)
            => e != null && e.alive && e.deployed && !e.hidden && e.side == "enemy"
               && !e.hasFlag("untargetable") && !e.hasFlag("sleep");

        static bool OxiRaining(Unit u)
            => u != null && u.alive && u.skill != null && u.skill.active && u.skill.id == OX_S3
               && Json.Truthy(u.mem.TryGetValue("oxiRain", out var rv) ? rv : null);

        static string OxiDodgeMode(DamageInfo d)
            => d.dodgeMode ?? (d.canDodge ? "normal" : "ignore");

        static Dictionary<string, object> VOxi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared.TalentBb(chess, 0);
            var t1 = KitShared.TalentBb(chess, 1);
            var b1 = KitShared.SkillBbOf(chess, OX_S1);
            var b2 = KitShared.SkillBbOf(chess, OX_S2);
            var b3 = KitShared.SkillBbOf(chess, OX_S3);
            object ownGrid = KitShared.Get(def, "rangeGrid") ?? KitShared.Get(chess, "rangeGrid")
                             ?? KitShared.L(KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0));
            var GROUND = new UnitProfile { canHitFly = false, groundOnly = true };
            var AIR = new UnitProfile { canHitFly = true };

            void SetStack(Battle battle, Unit unit, double n)
            {
                double dur = N(G(b2, "stack_duration"));
                if (!(n > 0) || !(dur > 0)) { battle.RemoveBuff(unit, OX_STACK_KEY); return; }
                battle.AddBuff(unit, M(
                    "key", OX_STACK_KEY, "duration", dur, "stacks", n, "maxStacks", n,
                    "mods", Mods("atkPct", N(G(b2, "atk")), "defPct", N(G(b2, "def"))),
                    "tags", KitShared.Tags("skill"),
                    "onExpire", (BuffHook)((bf, bo, u) =>
                    {
                        if (u.alive && bf.stacks > 1) SetStack((Battle)bo, u, bf.stacks - 1);
                    })));
            }

            void Shelter(Battle battle, Unit unit)
            {
                double v0 = N(G(b2, "damage_resistance")), dt = battle.dt;
                double total = Math.Round(N(G(b2, "skill_duration")) / dt);
                double hold = Math.Min(total, Math.Round(N(G(b2, "shelter_hold_duration")) / dt));
                if (!(v0 > 0) || !(total > 0)) return;
                KitShared.HoldProtect(battle, unit, v0, (hold + 0.5) * dt, unit);
                for (double m = hold + 1; m < total; m++)
                    KitShared.HoldProtect(battle, unit, v0 * (total - m) / (total - hold), (m + 0.5) * dt, unit);
            }

            Unit CentreOf(Battle battle, Unit unit, Unit src)
            {
                if (OxiRetaliable(src)) return src;
                var blocked = unit.blocking.Where(e => OxiRetaliable(e) && !e.isFlying).ToList();
                if (blocked.Count > 0)
                {
                    Targeting.SortEnemyTargets(battle, unit, blocked, null);
                    return blocked[0];
                }
                var keys = new HashSet<int>(Targeting.AbsoluteRangeKeys(ownGrid, unit.tileR, unit.tileC, unit.dir, 0));
                var near = battle.enemies.Where(e => OxiRetaliable(e) && !e.isFlying
                    && Body.BodyInRange((IBodyUnit)e, keys)).ToList();
                if (near.Count == 0) return null;
                Targeting.SortEnemyTargets(battle, unit, near, null);
                return near[0];
            }

            void Retaliate(Battle battle, Unit unit, Unit src)
            {
                if (!KitShared.Up(unit)) return;
                var centre = CentreOf(battle, unit, src);
                if (centre == null) return;
                double amount = unit.s.atk * N(G(b2, "retaliate_atk_scale"), 1), ratio = N(G(b2, "heal_ratio"));
                var foes = new List<Unit> { centre };
                foes.AddRange(battle.EnemiesInRadius(centre.x, centre.y, OX_RETALIATE_RADIUS)
                    .Where(e => !ReferenceEquals(e, centre) && OxiRetaliable(e)));
                battle.Fx("blast", M("x", centre.x, "y", centre.y, "r", OX_RETALIATE_RADIUS,
                    "id", (double)unit.id, "element", "burn", "skill", "oxi:retaliate"));
                foreach (var e in foes)
                {
                    if (!e.alive) continue;
                    double removed = battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                        "amount", amount, "type", "arts", "isSkill", true,
                        "tags", KitShared.Tags("skill", "oxi:retaliate"))));
                    if (removed > 0 && ratio > 0 && KitShared.Up(unit))
                        battle.Heal(unit, unit, removed * ratio, new HealOpts { self = true });
                }
            }

            void Volley(Battle battle, Unit unit, int half)
            {
                var slot = OX_RAIN.GetValue(battle, _ => new OxiRainSlot());
                if (slot.unit != null && !ReferenceEquals(slot.unit, unit) && OxiRaining(slot.unit)) return;
                slot.unit = unit;
                if (!unit.canAct) return;
                var fwd = Dir.Vec(unit.dir);
                int fr = fwd.r, fc = fwd.c;
                var R = battle.rect;
                bool across = fr == 0;
                int lo = across ? R.r0 : R.c0, hi = across ? R.r1 : R.c1;
                int mine = across ? unit.tileR : unit.tileC;
                int a = mine - half, b = mine + half;
                if (hi - lo < b - a) { a = lo; b = hi; }
                else if (a < lo) { b += lo - a; a = lo; }
                else if (b > hi) { a -= b - hi; b = hi; }
                int sign = across ? fc : fr;
                int at = across ? unit.tileC : unit.tileR;
                int back = sign > 0 ? (across ? R.c0 : R.r0) : (across ? R.c1 : R.r1);
                int edge = sign > 0 ? (across ? R.c1 : R.r1) : (across ? R.c0 : R.r0);
                int from = sign > 0 ? (int)Math.Max(back, at - OX_WAVE_MAX_BACK) : (int)Math.Min(back, at + OX_WAVE_MAX_BACK);
                double to = edge + sign * N(G(b3, "wave_exit_distance"));
                var wave = new OxiWave { atk = unit.s.atk };
                double delay = N(G(b3, "random_birth_delay"));
                if (!(unit.mem.TryGetValue("oxiShots", out var sv) && sv is List<OxiShot> shots))
                {
                    shots = new List<OxiShot>();
                    unit.mem["oxiShots"] = shots;
                }
                for (int lane = a; lane <= b; lane++)
                    shots.Add(new OxiShot
                    {
                        x = across ? from : lane,
                        y = across ? lane : from,
                        dx = across ? sign : 0,
                        dy = across ? 0 : sign,
                        left = Math.Abs(to - from),
                        age = 0,
                        wait = delay > 0 ? battle.rng.Range(0, delay) : 0,
                        wave = wave,
                    });
                battle.Fx("heatwave", M("x", unit.x, "y", unit.y, "dir", unit.dir,
                    "n", (double)(b - a + 1), "id", (double)unit.id, "skill", "oxi:heatwave"));
            }

            void Explode(Battle battle, Unit unit, OxiShot s, Unit target)
            {
                double r = N(G(b3, "range_radius")), baseScale = N(G(b3, "heatwave_atk_scale")),
                    again = N(G(b3, "same_wave_repeat_damage_scale"), 1);
                var foes = new List<Unit> { target };
                foes.AddRange(battle.FoesInRadius(target.x, target.y, r)
                    .Where(e => !ReferenceEquals(e, target) && Targeting.CanTargetEnemy(unit, e, AIR)));
                battle.Fx("blast", M("x", target.x, "y", target.y, "r", r,
                    "id", (double)unit.id, "element", "burn", "skill", "oxi:heatwave"));
                foreach (var e in foes)
                {
                    if (!e.alive) continue;
                    bool burst = e.FindBuff("burnBurst") != null;
                    double amount = s.wave.atk * baseScale * (s.wave.hit.Contains(e) ? again : 1);
                    var d = M("amount", amount, "type", burst ? "elemental" : "arts", "isSkill", true,
                        "calculation", "precomputed", "tags", KitShared.Tags("skill", "oxi:heatwave"));
                    if (burst) { d["element"] = "burn"; }
                    battle.DealDamage(unit, e, Damage.MakeDamageInfo(d));
                    s.wave.hit.Add(e);
                }
            }

            void FlyShots(Battle battle, Unit unit, double dt)
            {
                if (!(unit.mem.TryGetValue("oxiShots", out var sv) && sv is List<OxiShot> shots)) return;
                if (shots.Count == 0) return;
                double speed = N(G(b3, "wave_speed")), reach = N(G(b3, "projectile_range"));
                foreach (var s in shots)
                {
                    if (s.done) continue;
                    if (s.wait > 0) { s.wait -= dt; continue; }
                    double step = Math.Min(speed * dt, s.left);
                    s.x += s.dx * step; s.y += s.dy * step; s.left -= step; s.age += dt;
                    Unit hit = null;
                    double best = double.PositiveInfinity;
                    foreach (var e in battle.FoesInColliderRadius(s.x, s.y, reach))
                    {
                        if (!Targeting.CanTargetEnemy(unit, e, AIR)) continue;
                        double d = Body.BodyDist((IBodyUnit)e, s.x, s.y);
                        if (d < best - 1e-9 || (Math.Abs(d - best) <= 1e-9 && hit != null && e.spawnSeq < hit.spawnSeq))
                        { best = d; hit = e; }
                    }
                    if (hit != null) { s.done = true; Explode(battle, unit, s, hit); }
                    else if (s.left <= 1e-9 || s.age >= OX_SHOT_LIFETIME - 1e-9) s.done = true;
                }
                shots.RemoveAll(s => s.done);
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [OX_S1] = new SkillSpec
                {
                    kind = "instant",
                    attack = M(
                        "atkScale", N(G(b1, "atk_scale"), 1), "dmgType", "arts",
                        "onEachHit", (Func<IAiBattle, Unit, Unit, AttackHitCtx, object>)((b, u, target, hc) =>
                        {
                            if (target != null && target.alive && target.side == "enemy")
                                ((Battle)b).ApplyStatus(target, "fear",
                                    new StatusOpts { duration = N(G(b1, "fear")), source = u });
                            return null;
                        })),
                },
                [OX_S2] = new SkillSpec
                {
                    kind = "charges", trigger = "NEVER",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var cast = unit.mem.TryGetValue("oxiS2Cast", out var cv) ? cv as Dictionary<string, object> : null;
                        battle.AddBuff(unit, M("key", OX_WINDOW_KEY,
                            "duration", N(G(b2, "skill_duration")), "tags", KitShared.Tags("skill")));
                        Shelter(battle, unit);
                        double stackNow = unit.FindBuff(OX_STACK_KEY)?.stacks ?? 0;
                        SetStack(battle, unit, Math.Min(Math.Max(1, Math.Floor(N(G(b2, "max_stack_cnt"), 1))), stackNow + 1));
                        battle.Fx("shield", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                        var src = cast != null ? KitShared.Get(cast, "source") as Unit : null;
                        var defer = cast != null ? KitShared.Get(cast, "defer") as Action<Action> : null;
                        if (defer != null) defer(() => Retaliate(battle, unit, src));
                        else Retaliate(battle, unit, src);
                        return null;
                    },
                },
                [OX_S3] = new SkillSpec
                {
                    kind = "duration",
                    mods = Mods("atkPct", N(G(b3, "atk"))),
                    attack = M("noAttack", true),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var skill = ctx.skill;
                        double dt = battle.dt;
                        var r = M(
                            "n", 0.0, "next", 0.0, "over", false,
                            "total", (double)Math.Round(skill.duration / dt),
                            "half", (double)Math.Round(skill.duration / 2 / dt),
                            "normal", (double)Math.Max(1, Math.Round(N(G(b3, "normal_interval")) / dt)),
                            "overload", (double)Math.Max(1, Math.Round(N(G(b3, "overload_interval")) / dt)));
                        unit.mem["oxiRain"] = r;
                        Volley(battle, unit, Math.Max(0, (int)Math.Floor(N(G(b3, "normal_half_width")))));
                        r["next"] = N(G(r, "normal"));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (!(unit.mem.TryGetValue("oxiRain", out var rv) && rv is Dictionary<string, object> r)) return null;
                        r["n"] = N(G(r, "n")) + 1;
                        if (!Json.Truthy(G(r, "over")) && N(G(r, "n")) >= N(G(r, "half")))
                        {
                            r["over"] = true;
                            r["next"] = N(G(r, "n"));
                            battle.Fx("overload", M("x", unit.x, "y", unit.y, "id", (double)unit.id));
                        }
                        if (N(G(r, "n")) < N(G(r, "next")) || N(G(r, "n")) >= N(G(r, "total"))) return null;
                        double half = Json.Truthy(G(r, "over"))
                            ? N(G(b3, "overload_half_width")) : N(G(b3, "normal_half_width"));
                        Volley(battle, unit, Math.Max(0, (int)Math.Floor(half)));
                        r["next"] = N(G(r, "n")) + (Json.Truthy(G(r, "over")) ? N(G(r, "overload")) : N(G(r, "normal")));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["oxiRain"] = null;
                        var slot = OX_RAIN.GetValue((Battle)ctx.battle, _ => new OxiRainSlot());
                        if (ReferenceEquals(slot.unit, ctx.unit)) slot.unit = null;
                        return null;
                    },
                },
            };

            var talents = KitShared.L(
                Talent((battle, unit) =>
                {
                    // 绝不妥协：灼燃损伤 + 【怒火】
                    double ep = N(G(t0, "ep_damage_ratio")), step = N(G(t0, "arcane_step"));
                    double max = step > 0 ? Math.Round(Math.Abs(N(G(t0, "arcane_max")) / step)) : 0;
                    double every = N(G(t0, "arcane_step_interval")), idle = N(G(t0, "arcane_idle_delay"));
                    Dictionary<string, object> Rage()
                    {
                        if (unit.mem.TryGetValue("oxiRage", out var rv) && rv is Dictionary<string, object> r) return r;
                        r = M("n", 0.0, "quietTo", 0.0, "next", double.PositiveInfinity);
                        unit.mem["oxiRage"] = r;
                        return r;
                    }
                    void Deployed()
                    {
                        var r = Rage();
                        r["n"] = 0.0;
                        r["quietTo"] = battle.time + idle;
                        r["next"] = every > 0 ? battle.time + every : double.PositiveInfinity;
                    }
                    if (KitShared.Up(unit)) Deployed();
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Deployed();
                    }, 0, unit);
                    battle.On("tick", (_, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        var r = Rage();
                        int guard = 0;
                        while (battle.time >= N(G(r, "next")) - 1e-9 && guard++ < 8)
                        {
                            r["next"] = N(G(r, "next")) + every;
                            if (battle.time >= N(G(r, "quietTo")) - 1e-9 && N(G(r, "n")) < max)
                                r["n"] = N(G(r, "n")) + 1;
                        }
                    }, 0, unit);
                    battle.On("attack", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "attacker"), unit) || Json.Truthy(KitShared.Get(c, "isSkill"))) return;
                        var r = Rage();
                        r["n"] = Math.Max(0, N(G(r, "n")) - 1);
                        r["quietTo"] = battle.time + idle;
                    }, 0, unit);
                    battle.On("damageOutput", (ctx, _) =>
                    {
                        var c = (HpDamageCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || !KitShared.Up(unit) || c.dmg == null) return;
                        if (c.dmg.type != "arts" && c.dmg.type != "elemental") return;
                        double n = unit.mem.TryGetValue("oxiRage", out var rv) && rv is Dictionary<string, object> r ? N(G(r, "n")) : 0;
                        if (n > 0 && step > 0) c.amount *= 1 + step * n;
                    }, 0, unit);
                    if (!(ep > 0)) return;
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var t = c.target;
                        if (!ReferenceEquals(c.source, unit) || !KitShared.Up(unit) || c.type != "arts"
                            || !(c.amount > 0) || Damage.IsHpLoss(c.dmg) || t == null || t.side != "enemy" || !t.alive) return;
                        battle.DealDamage(unit, t, Damage.MakeDamageInfo(M(
                            "amount", c.amount * ep, "type", "element", "element", "burn", "isSkill", true,
                            "tags", KitShared.Tags("talent", "oxi:burn"))));
                    }, 0, unit);
                }),
                Talent((battle, unit) =>
                {
                    // 我即火焰：灼燃爆发后的“足迹”
                    double dur = N(G(t1, "field_duration")), every = N(G(t1, "field_interval")),
                        scale = N(G(t1, "field_atk_scale"));
                    double cap = Math.Max(0, Math.Floor(N(G(t1, "max_count"))));
                    double life = every * OX_FIELD_LIFETIME_RATIO;
                    if (!(dur > 0) || !(every > 0)) return;
                    OxiField Field()
                    {
                        if (unit.mem.TryGetValue("oxiField", out var fv) && fv is OxiField f) return f;
                        f = new OxiField();
                        unit.mem["oxiField"] = f;
                        return f;
                    }
                    void Lease(OxiField f, Unit e)
                    {
                        int key = OxiTileKey(e);
                        int r = key / Constants.COLS, c = key % Constants.COLS;
                        if (!battle.grid.GroundPassable(r, c, true) || !battle.grid.IsLow(r, c)) return;
                        bool fresh = !f.tiles.ContainsKey(key);
                        if (fresh && f.tiles.Count >= cap) return;
                        f.tiles[key] = battle.time + dur;
                        if (fresh)
                            battle.Fx("zone", M("x", (double)c, "y", (double)r, "radius", 0.5,
                                "dur", dur, "id", (double)unit.id, "skill", "oxi:footprint"));
                    }
                    void Clear()
                    {
                        if (unit.mem.TryGetValue("oxiField", out var fv) && fv is OxiField f)
                        { f.tiles.Clear(); f.trails.Clear(); f.burning.Clear(); }
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) Clear();
                    }, 0, unit);
                    battle.On("elementBurst", (ctx, _) =>
                    {
                        var c = (ElementBurstCtx)ctx;
                        var e = c.target;
                        if (c.element != "burn" || e == null || e.side != "enemy" || !KitShared.Up(unit)) return;
                        var f = Field();
                        f.trails[e] = new OxiTrail
                        { until = battle.time + OX_TRAIL_DURATION, tile = OxiTileKey(e), next = battle.time + every };
                        Lease(f, e);
                    }, 0, unit);
                    battle.On("tick", (_, __) =>
                    {
                        if (!(unit.mem.TryGetValue("oxiField", out var fv) && fv is OxiField f)) return;
                        if (!KitShared.Up(unit)) { Clear(); return; }
                        double now = battle.time;
                        foreach (var key in f.tiles.Where(kv => now >= kv.Value - 1e-9).Select(kv => kv.Key).ToList())
                            f.tiles.Remove(key);
                        foreach (var e in f.trails.Keys.ToList())
                        {
                            var tr = f.trails[e];
                            if (!e.alive || now >= tr.until - 1e-9) { f.trails.Remove(e); continue; }
                            if (e.hidden) continue;
                            int key = OxiTileKey(e);
                            if (key != tr.tile) { tr.tile = key; Lease(f, e); }
                            int guard = 0;
                            while (now >= tr.next - 1e-9 && guard++ < 8) { tr.next += every; Lease(f, e); }
                        }
                        foreach (var e in f.burning.Keys.ToList())
                        {
                            var st = f.burning[e];
                            if (!e.alive || now >= st.until - 1e-9) f.burning.Remove(e);
                        }
                        if (f.tiles.Count == 0 && f.burning.Count == 0) return;
                        foreach (var e in battle.enemies)
                        {
                            if (!e.alive || !e.deployed || e.hidden || e.isFlying) continue;
                            bool on = f.tiles.Count > 0 && Body.BodyInKeys((IBodyUnit)e, f.tiles.Keys);
                            if (!f.burning.TryGetValue(e, out var st))
                            {
                                if (on) f.burning[e] = new OxiBurn { next = now + every, until = now + life };
                                continue;
                            }
                            if (now < st.next - 1e-9) continue;
                            st.next += every;
                            if (!on) continue;
                            st.until = now + life;
                            if (e.hasFlag("untargetable") || e.hasFlag("invulnerable")
                                || (e.hasFlag("stealth") && Targeting.EnemyStealthed(e))) continue;
                            battle.DealDamage(unit, e, Damage.MakeDamageInfo(M(
                                "amount", unit.s.atk * scale, "type", "arts", "calculation", "precomputed",
                                "tags", KitShared.Tags("talent", "dot", "oxi:footprint"))));
                        }
                    }, 0, unit);
                }));

            return M(
                "trait", M("dmgType", "arts"),
                "skills", skills,
                "talents", talents,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    string sid = unit.skill != null ? unit.skill.id : null;
                    if (sid == OX_S1)
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            var sk = unit.skill;
                            if (!ReferenceEquals(c.attacker, unit) || !c.isSkill || sk == null || sk.id != OX_S1 || !sk.pending) return;
                            var main = (c.targets ?? new List<Unit>()).FirstOrDefault(t => t != null && t.alive && t.side == "enemy");
                            if (main == null) return;
                            int key = OxiTileKey(main);
                            var outp = new List<Unit> { main };
                            foreach (var e in battle.EnemiesOnTiles(new[] { key }, unit, GROUND))
                                if (!ReferenceEquals(e, main)) outp.Add(e);
                            c.targets = outp;
                        }, 0, unit);
                    if (sid == OX_S2)
                    {
                        var guard = battle.AddBuff(unit, M("key", OX_GUARD_KEY,
                            "persist", true, "allowDead", true, "tags", KitShared.Tags("skill")));
                        guard.injuryPriority = OX_GUARD_PRIORITY;
                        guard.injury = (BuffInjuryHook)((own, bo, ev) =>
                        {
                            var b = (Battle)bo;
                            var sk = unit.skill;
                            var d = ev.dmg;
                            var src = ev.source;
                            string t = ev.type;
                            if (sk == null || sk.id != OX_S2 || !KitShared.Up(unit) || d == null
                                || !(t == "phys" || t == "arts" || t == "true")) return;
                            bool dot = d.tags != null && d.tags.Contains("dot");
                            bool terrain = d.tags != null && d.tags.Contains("terrain");
                            if (dot || terrain || src == null || d.sourceless || src.side == unit.side) return;
                            if (unit.FindBuff(OX_WINDOW_KEY) != null || !sk.ready || !unit.canAct || unit.hasFlag("silence")) return;
                            string dodgeKey = t == "phys" ? "dodgePhys" : t == "arts" ? "dodgeArts" : null;
                            bool Later(Buff b2v)
                                => b2v.injuryPriority < own.injuryPriority
                                   || (b2v.injuryPriority == own.injuryPriority && b2v.seq > own.seq);
                            var held = dodgeKey != null
                                ? unit.buffs.Where(b2v => !ReferenceEquals(b2v, own) && b2v.mods != null
                                        && b2v.mods.TryGetValue(dodgeKey, out var dv) && dv > 0 && Later(b2v))
                                    .OrderByDescending(b2v => b2v.injuryPriority).ThenBy(b2v => b2v.seq).ToList()
                                : new List<Buff>();
                            bool cancels = OxiDodgeMode(d) != "uncancellable";
                            foreach (var b2v in held)
                            {
                                double prob = b2v.mods[dodgeKey];
                                for (int i = 0; i < b2v.stacks; i++)
                                {
                                    if (ev.dodge == null || !ev.dodge(prob)) continue;
                                    if (cancels) return;
                                    break;
                                }
                            }
                            foreach (var b2v in held)
                            {
                                var mods = b2v.mods;
                                var once = new Dictionary<string, double>(mods, StringComparer.Ordinal) { [dodgeKey] = 0 };
                                b2v.mods = once;
                                ev.defer?.Invoke(() =>
                                {
                                    if (ReferenceEquals(b2v.mods, once)) b2v.mods = mods;
                                    unit.MarkDirty();
                                });
                            }
                            unit.mem["oxiS2Cast"] = M(
                                "source", src,
                                "defer", (Action<Action>)(cb => ev.defer?.Invoke(cb)));
                            bool activated = sk.Activate("TAKE_DAMAGE");
                            unit.mem["oxiS2Cast"] = null;
                            if (activated && (t == "phys" || t == "arts"))
                                ev.amount *= N(G(b2, "damage_remaining_scale"), 1);
                        });
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || c.isSkill || c.profile == null || unit.FindBuff(OX_STACK_KEY) == null) return;
                            var prof = c.profile.Clone();
                            prof.hitAllBlocked = true;
                            var all = Ai.AcquireTargets(battle, unit, prof);
                            if (all.Count > 0) c.targets = all;
                        }, 0, unit);
                        double buffed = N(G(b2, "attack@buffed_attack_atk_scale"), 1);
                        if (buffed != 1)
                            battle.On("hit", (ctx, _) =>
                            {
                                var c = (HitCtx)ctx;
                                if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack
                                    && !c.dmg.isSkill && unit.FindBuff(OX_STACK_KEY) != null)
                                    c.dmg.amount *= buffed;
                            }, 0, unit);
                    }
                    if (sid == OX_S3)
                        battle.On("tick", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            FlyShots(battle, unit, N(KitShared.Get(c, "dt")));
                        }, 0, unit);
                }));
        }
    }
}
