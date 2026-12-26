// Stronghold.Sim / Kits/Tier6b.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_6_02-sbell2.js 与 chess_char_6_03-yu.js。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 圣聆初雪 6_02（阵法术师）
        static Dictionary<string, object> Sbell2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var mod = KitShared6.ModuleBb(chess);
            object skillGrid = KitShared6.SkillGridOf(def);
            double maxL = Math.Max(1, Math.Floor(KitShared5.Num(G5(t0, "max_cast_cnt"), 5)));
            string iceId = (LA5(chess, "tokens")?.OfType<string>().FirstOrDefault(t => t.Contains("icetgt")))
                           ?? "token_10058_sbell2_icetgt";

            Dictionary<int, int> Snow(Unit unit)
                => unit.mem.TryGetValue("snow", out var sv) ? sv as Dictionary<int, int> : null;

            bool IceAt(Battle battle, Unit unit, int r, int c)
                => battle.allyUnits.Any(t => KitShared6.IsTok(t, iceId, unit) && t.alive && t.tileR == r && t.tileC == c);

            bool FreezeTile(Battle battle, Unit unit, int k)
            {
                int r = k / Constants.COLS, c = k % Constants.COLS;
                if (battle.grid.Tile(r, c).special != "end") return false;
                if (battle.allyUnits.Any(t => KitShared6.IsTok(t, iceId, unit) && t.alive)) return false;
                if (battle.IsReservedTile(r, c)) return false;
                var ice = battle.SpawnToken(unit, iceId, r, c);
                if (ice == null) return false;
                Snow(unit)?.Remove(k);
                battle.Fx("summon", M("x", (double)c, "y", (double)r, "id", (double)ice.id, "src", (double)unit.id));
                return true;
            }

            bool AddSnow(Battle battle, Unit unit, int k)
            {
                var snow = Snow(unit);
                if (snow == null) return false;
                int r = k / Constants.COLS, c = k % Constants.COLS;
                if (!battle.grid.InRect(r, c) || !battle.grid.GroundPassable(r, c, true)) return false;
                if (IceAt(battle, unit, r, c)) return false;
                var s2 = unit.mem.TryGetValue("sbellS2", out var sv) ? sv as Dictionary<string, object> : null;
                snow.TryGetValue(k, out int cur);
                if (s2 != null && cur >= maxL && FreezeTile(battle, unit, k)) return true;
                if (cur >= maxL)
                {
                    if (s2 == null || KitShared5.Num(G5(s2, "spreadLeft")) <= 0) return false;
                    int? best = null;
                    double bl = double.PositiveInfinity;
                    foreach (var (dr, dc) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
                    {
                        int nr = r + dr, nc = c + dc;
                        if (!battle.grid.InRect(nr, nc) || !battle.grid.GroundPassable(nr, nc, true)) continue;
                        int kk = nr * Constants.COLS + nc;
                        snow.TryGetValue(kk, out int l);
                        if (l < maxL && l < bl) { bl = l; best = kk; }
                    }
                    if (best == null) return false;
                    s2["spreadLeft"] = KitShared5.Num(G5(s2, "spreadLeft")) - 1;
                    return AddSnow(battle, unit, best.Value);
                }
                snow[k] = cur + 1;
                if (s2 != null && cur + 1 >= maxL) FreezeTile(battle, unit, k);
                return true;
            }

            var talents = new List<object>
            {
                Talent((battle, unit) =>
                {
                    double ivN = KitShared5.Num(G5(t0, "interval"), 5.5);
                    double ivS = KitShared5.Num(G5(bb, "interval"), ivN);
                    double slow = KitShared5.Num(G5(t0, "move_speed"));
                    double scale = KitShared5.Num(G5(t0, "talent_magic_scale"));
                    var snow = new Dictionary<int, int>();
                    unit.mem["snow"] = snow;
                    var last = new Dictionary<Unit, int>();
                    double acc = 0, dotAcc = 0;
                    void Lay()
                    {
                        int n = 0;
                        foreach (var k in unit.rangeKeys ?? new List<int>()) if (AddSnow(battle, unit, k)) n++;
                        if (n > 0) battle.Fx("snow", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "tiles", (double)n));
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                        snow.Clear();
                        acc = 0;
                        if (KitShared5.Num(G5(t0, "first_snow")) > 0) Lay();
                    }, 0, unit);
                    battle.On("tick", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!KitShared6.Live(unit)) return;
                        double dt = KitShared5.Num(G5(c, "dt"));
                        acc += dt;
                        if (acc + 1e-9 >= (unit.skill != null && unit.skill.active ? ivS : ivN)) { acc = 0; Lay(); }
                        if (snow.Count == 0) return;
                        var s2 = unit.mem.TryGetValue("sbellS2", out var sv) ? sv as Dictionary<string, object> : null;
                        foreach (var e in battle.enemies)
                        {
                            if (!e.alive || e.hidden) continue;
                            int k = KitShared6.KeyOf(e);
                            int? prev = last.TryGetValue(e, out var pv) ? pv : (int?)null;
                            if (prev != k)
                            {
                                last[e] = k;
                                bool hadSnow = prev != null && !e.isFlying && snow.ContainsKey(prev.Value);
                                if (hadSnow) snow.Remove(prev.Value);
                                if (!e.isFlying && snow.ContainsKey(k) && scale > 0)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                                        "amount", unit.s.atk * scale, "type", "arts",
                                        "tags", KitShared.Tags("talent", "snow"))));
                                if (s2 != null && hadSnow && !snow.ContainsKey(k) && e.alive
                                    && KitShared5.Num(G5(s2, "cold")) > 0)
                                    battle.ApplyStatus(e, "cold", new StatusOpts
                                    {
                                        duration = KitShared5.Num(G5(s2, "cold")), source = unit,
                                    });
                            }
                            if (snow.TryGetValue(k, out int L) && L > 0 && e.alive && slow != 0)
                                battle.AddBuff(e, M("key", "sbell2:snow", "duration", 0.2, "refresh", "replace",
                                    "mods", M("moveMul", Math.Max(0, 1 + slow * L)), "source", unit));
                        }
                        if (s2 == null || !(KitShared5.Num(G5(s2, "dot")) > 0)) { dotAcc = 0; return; }
                        dotAcc += dt;
                        if (dotAcc + 1e-9 < 1) return;
                        dotAcc -= 1;
                        var set = new HashSet<int>(snow.Keys);
                        foreach (var e in battle.enemies)
                            if (e.alive && !e.hidden && !e.isFlying && Body.BodyInKeys((IBodyUnit)e, set))
                                battle.DealDamage(unit, e, battle.MakeDamage(M(
                                    "amount", unit.s.atk * KitShared5.Num(G5(s2, "dot")), "type", "arts",
                                    "isSkill", true, "tags", KitShared.Tags("skill", "snow"))));
                    }, 0, unit);
                }),
                Talent((battle, unit) =>
                {
                    double cold = KitShared5.Num(G5(t1, "cold"));
                    double selfFreeze = KitShared5.Num(G5(t1, "freeze"));
                    double eFreeze = KitShared5.Num(G5(t1, "c2e_freeze"));
                    double hr = KitShared5.Num(G5(t1, "hp_ratio"), 1);
                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["blessUsed"] = false;
                    }, 0, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!ReferenceEquals(c.target, unit) || !(cold > 0) || c.type == "element") return;
                        var s = c.source;
                        if (s != null && s.side == "enemy" && s.alive)
                            battle.ApplyStatus(s, "cold", new StatusOpts { duration = cold, source = unit });
                    }, 0, unit);
                    battle.On("fatal", (ctx, _) =>
                    {
                        var c = (FatalCtx)ctx;
                        if (!ReferenceEquals(c.unit, unit) || c.prevented
                            || (unit.mem.TryGetValue("blessUsed", out var bu) && Json.Truthy(bu))) return;
                        c.prevented = true;
                        unit.mem["blessUsed"] = true;
                        unit.hp = Math.Max(1, unit.s.maxHp * hr);
                        if (selfFreeze > 0)
                            battle.ApplyStatus(unit, "freeze", new StatusOpts
                            {
                                duration = selfFreeze, source = unit, force = true,
                            });
                        if (eFreeze > 0)
                            foreach (var e in KitShared6.EnemiesIn(battle, unit, null))
                                battle.ApplyStatus(e, "freeze", new StatusOpts { duration = eFreeze, source = unit });
                        KitShared3.FxAt(battle, "blessing", unit);
                    }, -50, unit);
                }),
            };

            if (KitShared5.Num(G5(mod, "damage_scale")) > 0)
                talents.Add(Talent((battle, unit) =>
                {
                    double per = KitShared5.Num(G5(mod, "damage_scale"));
                    double cap = Math.Max(1, Math.Floor(KitShared5.Num(G5(mod, "max_valid_stack_cnt"), 5)));
                    KitShared6.Aura(battle, unit, 0.25, () =>
                    {
                        double n = Math.Min(cap, KitShared6.EnemiesIn(battle, unit, null).Count);
                        if (n > 0)
                            battle.AddBuff(unit, M("key", "sbell2:heart",
                                "mods", M("dmgDealtMul", 1 + per * n), "duration", 0.4, "refresh", "replace"));
                    });
                }));

            var skills = KitShared5.Skills(
                ("skchr_sbell2_1", () => new SkillSpec
                {
                    kind = KitShared6.InstantKind(def),
                    trigger = "DEFAULT",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var fwd = unit.fwd;
                        double force = KitShared5.Num(G5(bb, "force"));
                        foreach (var e in KitShared6.EnemiesIn(battle, unit, null))
                        {
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale"), 1), "type", "arts",
                                "isSkill", true, "tags", KitShared.Tags("skill"))));
                            if (!e.alive) continue;
                            if (KitShared5.Num(G5(bb, "cold")) > 0)
                                battle.ApplyStatus(e, "cold", new StatusOpts
                                {
                                    duration = KitShared5.Num(G5(bb, "cold")), source = unit,
                                });
                            if (!e.isFlying)
                                battle.Push(e, force, M("from", unit, "dir", M("x", (double)fwd.c, "y", (double)fwd.r), "fixed", true));
                        }
                        int n = (int)Math.Max(0, Math.Floor(KitShared5.Num(G5(bb, "trig_cnt"), 5)));
                        int laid = 0;
                        for (int d = 1; d <= n; d++)
                        {
                            int r = unit.tileR + fwd.r * d, c = unit.tileC + fwd.c * d;
                            if (!battle.grid.InRect(r, c)) break;
                            if (AddSnow(battle, unit, r * Constants.COLS + c)) laid++;
                        }
                        battle.Fx("frostNova", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "tiles", (double)laid));
                        return null;
                    },
                }),
                ("skchr_sbell2_2", () => new SkillSpec
                {
                    kind = "toggle",
                    attack = M("atkScale", KitShared5.Num(G5(bb, "attack@atk_scale_s2"), 1)),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["sbellS2"] = M(
                            "spreadLeft", Math.Floor(KitShared5.Num(G5(bb, "talent@max_cast_tile_count"), 20)),
                            "dot", KitShared5.Num(G5(bb, "talent@s2_magic_scale")),
                            "cold", KitShared5.Num(G5(bb, "talent@cold")));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["sbellS2"] = null;
                        foreach (var t in battle.allyUnits)
                            if (KitShared6.IsTok(t, iceId, unit) && t.alive) battle.Retreat(t, "expired", true);
                        return null;
                    },
                }));

            var defaultSkill = new SkillSpec
            {
                kind = "duration",
                mods = M("atkPct", KitShared5.Num(G5(bb, "atk")),
                    "aspd", KitShared5.Num(G5(bb, "attack_speed")),
                    "resIgnoreFlat", KitShared5.Num(G5(bb, "magic_resist_penetrate_fixed"))),
                targeting = skillGrid != null ? new TargetingSpec { rangeGrid = skillGrid } : null,
                attack = M("atkScale", KitShared5.Num(G5(bb, "attack@atk_scale_s3"), 1)),
                onStart = ctx =>
                {
                    var battle = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double dur = KitShared5.Num(G5(bb, "attract_time"));
                    if (!(dur > 0)) return null;
                    int n = 0;
                    foreach (var e in KitShared6.EnemiesIn(battle, unit, null))
                    {
                        if (e.isFlying || e.isBoss || !e.alive) continue;
                        var goal = LureGoal(battle, unit, e);
                        if (goal != null && battle.ApplyStatus(e, "attract", new StatusOpts
                        {
                            duration = dur, source = unit, point = goal,
                        })) n++;
                    }
                    battle.Fx("lure", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)n));
                    return null;
                },
            };

            return M(
                "skills", skills,
                "skill", defaultSkill,
                "talents", talents);
        }

        /// <summary>「自身周围的可达地面」里离 `e` 最近的一格。</summary>
        static List<object> LureGoal(Battle battle, Unit unit, Unit e)
        {
            List<object> goal = null;
            double bd = double.PositiveInfinity;
            foreach (var p in KitShared6.AROUND8)
            {
                if (!(p is List<object> pair)) continue;
                int dr = (int)KitShared5.Num(pair[0]), dc = (int)KitShared5.Num(pair[1]);
                int r = unit.tileR + dr, c = unit.tileC + dc;
                if (!battle.grid.GroundPassable(r, c)) continue;
                double d = DetMath.Hypot(e.x - c, e.y - r);
                if (d < bd - 1e-9) { bd = d; goal = KitShared.L((double)r, (double)c); }
            }
            return goal;
        }

        // =============================================================================================================
        // 余 6_03（本源铁卫）
        static bool YuTeleportEnemy(Battle battle, Unit unit, Unit e)
        {
            if (e == null || !e.alive || e.isFlying) return false;
            if (e.s.flags.TryGetValue("selfBound", out var sb) && sb) return false;
            int r = unit.tileR, c = unit.tileC;
            if (!battle.grid.GroundPassable(r, c)) return false;
            int er = (int)Math.Floor(e.y + 0.5), ec = (int)Math.Floor(e.x + 0.5);
            if ((er != r || ec != c) && battle.grid.FindPath(er, ec, r, c) == null) return false;
            e.x = c;
            e.y = r;
            battle.Unblock(e);
            if (e.route != null) e.route.pts = null;
            battle.Fx("teleport", M("x", (double)c, "y", (double)r, "id", (double)e.id, "src", (double)unit.id));
            return true;
        }

        static Dictionary<string, object> Yu(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var mod = KitShared6.ModuleBb(chess);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool isDef = KitShared6.OnDefaultSkill(chess);
            string sid = KitShared6.SelectedSkill(chess, def);
            double wallProb = isDef ? KitShared5.Num(G5(bb, "prob")) : 0;
            double wallBurn = isDef ? KitShared5.Num(G5(bb, "ep_damage_ratio")) : 0;
            bool S3On(Unit unit) => isDef && unit.skill != null && unit.skill.active;

            var skills = KitShared5.Skills(
                ("skchr_yu_1", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("hpPct", KitShared5.Num(G5(bb, "max_hp")), "defPct", KitShared5.Num(G5(bb, "def"))),
                    // 0.4：受伤反击挂在技能作用域的 observeInjury 上（byEnemyDamage；不计流失 / 元素损伤）。
                    onStart = ctx =>
                    {
                        var b = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var counter = Buffs.MakeBuff(M("key", "yu:hostCounter", "tags", KitShared.Tags("skill")));
                        counter.observeInjury = (BuffInjuryHook)((bf, bo, ev) =>
                        {
                            var b2 = (Battle)bo;
                            var src = ev.source;
                            if (!unit.alive || !KitShared.ByEnemyDamage(ev) || src == null || !src.alive) return;
                            b2.DealDamage(unit, src, b2.MakeDamage(M(
                                "type", "element", "element", "burn",
                                "amount", unit.s.atk * KitShared5.Num(G5(bb, "ep_damage_ratio")),
                                "ignoreSelect", true, "tags", KitShared.Tags("skill", "counter"))));
                        });
                        b.AddBuff(unit, counter);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ((Battle)ctx.battle).RemoveBuff(ctx.unit, "yu:hostCounter");
                        return null;
                    },
                }),
                ("skchr_yu_2", () => new SkillSpec
                {
                    kind = "duration",
                    allyTargets = false,
                    mods = M("hpPct", KitShared5.Num(G5(bb, "max_hp")),
                        "atkPct", KitShared5.Num(G5(bb, "atk")),
                        "blockCnt", KitShared5.Num(G5(bb, "block_cnt"))),
                    attack = M("dmgType", "arts"),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        object grid = KitShared6.SkillGridOf(def) ?? KitShared6.AROUND8;
                        var foes = battle.UnitsInGrid(unit, grid, "enemy")
                            .Where(e => Targeting.CanTargetEnemy(unit, e, KitShared6.Any())).ToList();
                        foreach (var e in foes)
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale"), 1), "type", "arts",
                                "isSkill", true, "tags", KitShared.Tags("skill"))));
                        int n = 0;
                        foreach (var e in foes) if (YuTeleportEnemy(battle, unit, e)) n++;
                        if (n > 0) battle.Fx("pull", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", (double)n));
                        return null;
                    },
                }));

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid != "skchr_yu_1") return;
                    battle.AddBuff(unit, M("key", "yu:host", "mods", M("taunt", KitShared5.Num(G5(bb, "taunt_level"), 1)),
                        "persist", true, "allowDead", true));
                }),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = M("hpPct", KitShared5.Num(G5(bb, "max_hp")),
                        "atkPct", KitShared5.Num(G5(bb, "atk")),
                        "defPct", KitShared5.Num(G5(bb, "def"))),
                    allyTargets = false,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        bool vertical = unit.fwd.r == 0;
                        // 0.4：墙在面朝方向前方半格，贯穿场地（PRTS）。
                        double wx = unit.tileC + 0.5 * unit.fwd.c;
                        double wy = unit.tileR + 0.5 * unit.fwd.r;
                        unit.mem["yuWall"] = vertical
                            ? M("axis", "x", "v", wx)
                            : M("axis", "y", "v", wy);
                        battle.Fx("firewall", M("x", wx, "y", wy,
                            "id", (double)unit.id, "dir", unit.dir, "axis", vertical ? "col" : "row"));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["yuWall"] = null;
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double dr = KitShared5.Num(G5(t0, "damage_resistance"));
                        double sc = KitShared6.Bv(t0, "atk_scale");
                        double er = KitShared6.Bv(t0, "ep_damage_ratio");
                        double iv = Math.Max(0.1, KitShared6.Bv(t0, "interval", 1));
                        KitShared6.Aura(battle, unit, 0.1, () =>
                        {
                            if (dr > 0 && unit.blocking.Count > 0)
                                KitShared.HoldProtect(battle, unit, dr, 0.2, unit);
                        });
                        KitShared6.Aura(battle, unit, iv, () =>
                        {
                            foreach (var e in unit.blocking.ToList())
                            {
                                if (!e.alive) continue;
                                // 0.4 PRTS 礼尚往来：先元素损伤，再三格近战路线的法术持续伤害。
                                if (er > 0)
                                    KitShared6.ElementDmg(battle, unit, e, "burn", unit.s.atk * er, "talent");
                                if (sc > 0 && e.alive)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                                        "amount", unit.s.atk * sc, "type", "arts", "attackType", "BUFF", "applyWay", "MELEE",
                                        "calculation", "precomputed", "tags", KitShared.Tags("talent", "dot"))));
                            }
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double cnt = KitShared5.Num(G5(t1, "cnt"), 4);
                        double hr = KitShared5.Num(G5(t1, "hp_recovery_per_sec_by_max_hp_ratio"));
                        double er = KitShared5.Num(G5(t1, "ep_heal_ratio"));
                        double iv = Math.Max(0.1, KitShared5.Num(G5(t1, "interval"), 1));
                        KitShared6.Aura(battle, unit, iv, () =>
                        {
                            var ops = KitShared6.OpsOf(battle, unit.ownerId);
                            if (ops.Count < cnt) return;
                            foreach (var a in S3On(unit) ? ops : new List<Unit> { unit })
                            {
                                if (hr > 0)
                                    battle.Heal(unit, a, a.s.maxHp * hr * iv,
                                        new HealOpts { self = true, silent = true });
                                if (er > 0) battle.ReduceElement(a, a.s.maxHp * er * iv);
                            }
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        bool Crosses(Unit a, Unit b)
                        {
                            var w = unit.mem.TryGetValue("yuWall", out var wv) ? wv as Dictionary<string, object> : null;
                            if (w == null) return false;
                            double v = KitShared5.Num(G5(w, "v"));
                            return (G5(w, "axis") as string) == "y"
                                ? (a.y - v) * (b.y - v) < 0
                                : (a.x - v) * (b.x - v) < 0;
                        }
                        // 0.4：火墙的「穿过」读 damageApplied（伤害值 > 0、法术伤害），不再读 damaged。
                        battle.On("damageApplied", (ctx, _) =>
                        {
                            var c = (DamageAppliedCtx)ctx;
                            var s = c.source;
                            var t = c.target;
                            if (!(wallBurn > 0) || !unit.mem.TryGetValue("yuWall", out var wv) || wv == null) return;
                            if (!KitShared6.Live(unit) || c.dmg == null || c.dmg.type != "arts" || !(c.amount > 0)) return;
                            if (s == null || ReferenceEquals(s, unit) || s.side != "ally") return;
                            if (t == null || t.side != "enemy" || !t.alive || !Crosses(s, t)) return;
                            KitShared6.ElementDmg(battle, unit, t, "burn", unit.s.atk * wallBurn, "skill", "firewall");
                        }, 0, unit);
                        // 0.4：拦截改在 projectileStep（投射物飞到墙上，宽 0.3；每次穿墙只掷一次）。
                        var touching = new Dictionary<Projectile, Dictionary<string, object>>();
                        battle.On("projectileStep", (ctx, _) =>
                        {
                            var c = ctx as Dictionary<string, object>;
                            if (c == null) return;
                            var p = c.TryGetValue("projectile", out var pv) ? pv as Projectile : null;
                            var w = unit.mem.TryGetValue("yuWall", out var wv) ? wv as Dictionary<string, object> : null;
                            if (Json.Truthy(c.TryGetValue("cancel", out var cv) ? cv : null)
                                || !(wallProb > 0) || w == null || !KitShared6.Live(unit)) return;
                            if (p == null || p.source == null || p.source.side != "enemy" || p.removable != true || !(p.speed > 0)) return;
                            bool vertical = (G5(w, "axis") as string) == "x";
                            bool insideField = vertical
                                ? p.y >= battle.rect.r0 - 0.5 && p.y <= battle.rect.r1 + 0.5
                                : p.x >= battle.rect.c0 - 0.5 && p.x <= battle.rect.c1 + 0.5;
                            double pos = vertical ? p.x : p.y;
                            if (!insideField || Math.Abs(pos - KitShared5.Num(G5(w, "v"))) > 0.15 + 1e-9)
                            {
                                touching.Remove(p);
                                return;
                            }
                            if (touching.TryGetValue(p, out var tw) && ReferenceEquals(tw, w)) return;
                            touching[p] = w;
                            if (battle.Rng() >= wallProb) return;
                            c["cancel"] = true;
                            battle.Fx("firewallBlock", M("x", p.x, "y", p.y, "id", (double)unit.id));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double epScale = KitShared5.Num(G5(tb, "ep_damage_scale"), 1);
                        double cnt = KitShared5.Num(G5(mod, "cnt"), double.PositiveInfinity);
                        double ds = KitShared5.Num(G5(mod, "damage_scale"), 1);
                        if (epScale > 1)
                            KitShared6.OnElementHit(battle, unit, c =>
                                ReferenceEquals(c.source, unit) && KitShared6.Live(unit) && unit.blocking.Count > 0
                                    ? epScale : 1);
                        if (ds > 1)
                            battle.On("hit", (ctx, _) =>
                            {
                                var c = (HitCtx)ctx;
                                var s = c.source;
                                if (s == null || c.dmg == null || c.dmg.type != "arts" || c.target == null
                                    || c.target.side != "enemy" || c.target.FindBuff("burnBurst") == null) return;
                                if (!ReferenceEquals(s, unit)
                                    && !(s.kind == "op" && Equals(s.ownerId, unit.ownerId)
                                         && KitShared6.Live(unit) && S3On(unit))) return;
                                if (KitShared6.OpsOf(battle, unit.ownerId).Count >= cnt) c.dmg.mul *= ds;
                            }, 0, unit);
                    })));
        }
    }
}
