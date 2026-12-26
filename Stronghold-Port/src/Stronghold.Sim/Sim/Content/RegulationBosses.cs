// Stronghold.Sim / Content/RegulationBosses.cs
//
// 逐行移植自原工程 server/sim/content/regulation-bosses.js —— 规程·序列Ⅰ 的领袖与部件。
// 这些键只存在于规程数据，不并入 BOSS_KITS；Bosses.OnSpawn 在 BOSS_KITS 未命中时回退到本表。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class RegulationBosses
    {
        const string MECH = "enemy_9029_acfnc", MECH_2 = "enemy_9029_acfnc_2";
        const string GEAR = "enemy_9028_acfncb", ARMOR = "enemy_9027_acfnca";
        const string SPIDER = "enemy_9035_acspider", SPIDER_2 = "enemy_9035_acspider_2", WEB = "enemy_9036_acweb";
        const string EEL = "enemy_9037_aceel", EEL_2 = "enemy_9037_aceel_2";
        const string BEAST = "enemy_2124_dyjsfg", TAIL = "enemy_2123_dyjsww";

        const double CHAIN_RANGE = 2.5;
        const double ARMOR_HIT = 0.7;
        const double SLAM_RADIUS = 0.9;
        const double BLINK_DIST = 2;
        const double PUNISH_RADIUS = 1.25;

        static double Num(object v, double d)
        {
            if (v is double x && !double.IsNaN(x) && !double.IsInfinity(x)) return x;
            if (v is string s && s.Trim().Length > 0 && double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) && !double.IsNaN(p) && !double.IsInfinity(p))
                return p;
            return d;
        }
        static double Tv(EnemyAbilities ab, string key, double d = 0) => EnemyContent.T(ab, key) ?? d;
        static string Sv(Dictionary<string, object> map, string key)
        {
            var v = KitShared.Get(map, key);
            return v is string s && s.Length > 0 ? s : "";
        }
        static double Bb(EnemySkillSlot sk, string key, double d = 0) => Num(KitShared.Get(sk?.bb, key), d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        // 与 enemies/regulation.js 相同的 spEvery / timed。
        static EnemyAbility SpEvery(EnemySkillSlot sk, EnemyFire fire, bool sil = false)
        {
            if (sk == null || !(sk.sp > 0)) return null;
            return new EnemyAbility
            {
                sk = sk,
                sil = sil,
                tick = (b, e, a, dt) =>
                {
                    if (!EnemyContent.CanCast(e, sil, b)) return null;
                    a.acc += dt;
                    if (a.acc + 1e-9 < sk.sp) return null;
                    a.acc = 0;
                    fire(b, e, a);
                    return null;
                },
            };
        }

        static EnemyAbility Timed(EnemySkillSlot sk, EnemyFire fire, bool sil = false, EnemyCond cond = null)
        {
            if (sk == null || fire == null) return null;
            if (sk.sp > 0 && !(sk.cd > 0)) return SpEvery(sk, fire, sil);
            if (sk.cd > 0) return EnemyArchetypes.Skill(sk, fire, cond: cond, sil: sil);
            return null;
        }

        static Unit HighestBlock(Battle b)
        {
            Unit best = null;
            foreach (var u in b.Allies())
            {
                if (!u.alive) continue;
                double blk = u.s.blockCnt;
                if (best == null || blk > best.s.blockCnt || (blk == best.s.blockCnt && u.id < best.id)) best = u;
            }
            return best;
        }

        static List<Unit> LivingOf(Battle b, string key, long? bossId)
        {
            var outp = new List<Unit>();
            foreach (var u in b.AliveEnemies())
                if (u.defId == key && (bossId == null || (u.mem.TryGetValue("regBossId", out var idv) && Convert.ToInt64(idv) == bossId.Value)))
                    outp.Add(u);
            return outp;
        }

        static Dictionary<string, object> WaitAt(double y, double x, string motion)
        {
            var p = KitShared.L(y, x);
            return KitShared.M("motion", motion, "start", p, "end", p,
                "steps", KitShared.L(KitShared.M("t", "wait", "s", 99999.0)));
        }

        static Dictionary<string, object> ToEnd(Battle b, double y, double x, string motion)
        {
            var ends = b.grid.SpecialTiles("end");
            var end = ends != null && ends.Count > 0 ? KitShared.L((double)ends[0].r, (double)ends[0].c) : KitShared.L(Math.Round(y), Math.Round(x));
            return KitShared.M("motion", motion, "start", KitShared.L(y, x), "end", end, "checkpoints", new List<object>());
        }

        static Dictionary<string, object> PartOpts(Unit parent, List<object> pos, Dictionary<string, object> route)
            => KitShared.M("pos", pos, "route", route, "tag", "part", "countInTotal", false,
                "mods", parent.mods, "ownerPlayerId", parent.ownerId, "sourcePlayerId", parent.sourcePlayerId);

        static Unit SpawnGear(Battle b, Unit boss, Unit at, string key)
        {
            if (string.IsNullOrEmpty(key) || at == null) return null;
            return b.SpawnEnemy(key, PartOpts(boss, KitShared.L(at.y, at.x), ToEnd(b, at.y, at.x, "WALK")));
        }

        static List<Unit> SpawnArmorPair(Battle b, Unit boss)
        {
            var outp = new List<Unit>();
            for (int i = 0; i < 2; i++)
            {
                int dir = i == 0 ? -1 : 1;
                double y = boss.y, x = boss.x + dir;
                var u = b.SpawnEnemy(ARMOR, PartOpts(boss, KitShared.L(y, x), WaitAt(y, x, "FLY")));
                if (u == null) continue;
                u.mem["regDir"] = (double)dir;
                u.mem["regPair"] = (double)i;
                u.mem["regBossId"] = boss.id;
                outp.Add(u);
            }
            return outp;
        }

        static void KillArmors(Battle b, long bossId)
        {
            foreach (var u in LivingOf(b, ARMOR, bossId)) b.Kill(u, null);
        }

        static Unit NearestAlly(Battle b, Unit src, Unit from, double range, HashSet<long> seen)
        {
            Unit best = null;
            double bd = range;
            foreach (var u in EnemyContent.AreaAllies(b, src, from.x, from.y, range))
            {
                if (u == null || seen.Contains(u.id)) continue;
                double d = DetMath.Hypot(u.x - from.x, u.y - from.y);
                if (d > range + 1e-9) continue;
                if (best == null || d < bd - 1e-9 || (Math.Abs(d - bd) <= 1e-9 && u.id < best.id)) { best = u; bd = d; }
            }
            return best;
        }

        // -----------------------------------------------------------------------------------------------------------
        // 假想敌：械

        static List<EnemyAbility> KitGear(EnemyAbilities ab)
        {
            double scale = Tv(ab, "FirstAtkDouble.damage_scale", 2);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (a.done || c.dmg == null || !c.dmg.isAttack) return null;
                        a.done = true;
                        c.dmg.mul *= scale;
                        return null;
                    },
                },
            };
        }

        static void ApplyBound(Battle b, Unit e, double aspd)
        {
            if (!e.mem.TryGetValue("regBossId", out var bv)) return;
            long bossId = Convert.ToInt64(bv);
            var launched = new List<Unit>();
            foreach (var u in b.AliveEnemies())
                if (u.defId == ARMOR && u.mem.TryGetValue("regBossId", out var iv) && Convert.ToInt64(iv) == bossId
                    && u.mem.TryGetValue("regLaunch", out var lv) && Json.Truthy(lv)) launched.Add(u);
            if (launched.Count < 2) return;
            var low = launched[0];
            double minX = launched[0].x, maxX = launched[0].x;
            for (int i = 1; i < launched.Count; i++)
            {
                var u = launched[i];
                if (u.id < low.id) low = u;
                if (u.x < minX) minX = u.x;
                if (u.x > maxX) maxX = u.x;
            }
            if (!ReferenceEquals(low, e)) return;
            foreach (var ally in b.Allies())
                if (ally.x > minX && ally.x < maxX)
                    b.AddBuff(ally, M("key", "reg:bound", "duration", 0.35, "refresh", "replace", "mods", M("aspd", aspd)));
        }

        static List<EnemyAbility> KitArmor(EnemyAbilities ab)
        {
            double speed = Tv(ab, "MoveSpeed.move_speed", 5);
            double thresh = Tv(ab, "Init.damage_threshold", 500);
            double step = Tv(ab, "Init.move_step", 0.05);
            double maxOff = Tv(ab, "Init.max_offset_per_second", 0.5);
            double stacks = Tv(ab, "Falldown.max_valid_stack_cnt", 5);
            ab.sk.TryGetValue("FalldownImpl", out var falldown);
            ab.sk.TryGetValue("Bound", out var bound);
            double slamScale = Bb(falldown, "atk_scale", 1);
            double boundAspd = Bb(bound, "attack_speed", -100);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        b.AddBuff(e, M("key", "reg:hold", "persist", true, "flags", M("untargetable", true, "noMove", true)));
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (e.mem.TryGetValue("regLaunch", out var lv) && Json.Truthy(lv) && !a.down)
                        {
                            a.down = true;
                            b.RemoveBuff(e, "reg:hold");
                            b.AddBuff(e, M("key", "reg:flyhold", "persist", true, "flags", M("noMove", true)));
                        }
                        if (!a.down || a.done)
                        {
                            ApplyBound(b, e, boundAspd);
                            return null;
                        }
                        double dir = e.mem.TryGetValue("regDir", out var dv) && Num(dv, 1) == -1 ? -1 : 1;
                        double drift = 0;
                        double pend = a.acc;
                        double cap = maxOff * dt;
                        double take = Math.Min(Math.Abs(pend), cap);
                        if (take > 0)
                        {
                            double sign = pend > 0 ? 1 : -1;
                            a.acc = pend - sign * take;
                            drift = sign * take;
                        }
                        e.x += dir * speed * dt + drift;
                        var seen = a.meta != null && a.meta.TryGetValue("seen", out var sv) ? sv as Dictionary<long, double> : null;
                        if (seen == null)
                        {
                            seen = new Dictionary<long, double>();
                            a.meta = M("seen", seen, "passed", new HashSet<long>());
                        }
                        var passed = (HashSet<long>)a.meta["passed"];
                        foreach (var u in b.Allies())
                        {
                            double s = Math.Sign(e.x - u.x);
                            if (!seen.TryGetValue(u.id, out var prev)) { seen[u.id] = s; continue; }
                            if (s != 0 && prev != 0 && s != prev && !passed.Contains(u.id))
                            {
                                passed.Add(u.id);
                                a.n += 1;
                            }
                            if (s != 0) seen[u.id] = s;
                        }
                        bool edge = e.x < 0.2 || e.x > 13.0 - 1.2;
                        if (!a.ran && (a.n >= stacks || edge))
                        {
                            a.ran = true;
                            a.done = true;
                            foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, SLAM_RADIUS))
                                EnemyContent.Hurt(b, e, u, e.s.atk * slamScale, "phys");
                        }
                        if (e.mem.TryGetValue("regBossId", out var bv))
                        {
                            long bossId = Convert.ToInt64(bv);
                            var boss = b.enemies.FirstOrDefault(o => o.alive && o.id == bossId && (o.defId == MECH || o.defId == MECH_2));
                            if (boss != null && DetMath.Hypot(e.x - boss.x, e.y - boss.y) < ARMOR_HIT) KillArmors(b, bossId);
                        }
                        ApplyBound(b, e, boundAspd);
                        return null;
                    },
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!a.down) return null;
                        double amt = Num(c.amount, 0);
                        if (!(amt > 0) || !(thresh > 0)) return null;
                        a.bleed += amt;
                        double room = stacks - a.tries;
                        double dir = e.mem.TryGetValue("regDir", out var dv) && Num(dv, 1) == -1 ? -1 : 1;
                        for (int n = 0; n < room && a.bleed + 1e-9 >= thresh; n++)
                        {
                            a.bleed -= thresh;
                            a.tries += 1;
                            a.acc += -dir * step;
                        }
                        return null;
                    },
                },
                SpEvery(ab.sk.TryGetValue("Launch", out var launch) ? launch : null,
                    (b, e, a) => { e.mem["regLaunch"] = true; }),
            };
        }

        static List<EnemyAbility> KitMech(EnemyAbilities ab)
        {
            double halfRatio = Tv(ab, "Armor.hp_ratio", 0) > 0 ? Tv(ab, "Armor.hp_ratio") : 0;
            double cut = Tv(ab, "Armor.damage_scale", 0.5);
            string gearKey = Sv(ab.tS, "Summon.enemy_key");
            if (string.IsNullOrEmpty(gearKey)) gearKey = GEAR;
            double jumps = Tv(ab, "Summon.attack@hit_times", 0);
            double chainScale = Tv(ab, "Summon.attack@chain.atk_scale", 0.8);
            ab.sk.TryGetValue("SommonSquad", out var squad);
            double squadN = squad != null ? Math.Min(Bb(squad, "cnt", 4), Bb(squad, "batch_max_target", 2)) : 0;
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    tick = (b, e, a, dt) =>
                    {
                        if (!(halfRatio > 0) || a.ran || !(e.hpRatio < halfRatio)) return null;
                        a.ran = true;
                        SpawnArmorPair(b, e);
                        return null;
                    },
                    hitIn = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!(cut > 0) || cut >= 1 || c.source == null) return null;
                        double side = Math.Sign(c.source.x - e.x);
                        if (side == 0) return null;
                        foreach (var arm in LivingOf(b, ARMOR, e.id))
                            if (Math.Sign(arm.x - e.x) == side) { c.dmg.mul *= cut; return null; }
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var t = c.target;
                        if (t != null) SpawnGear(b, e, t, gearKey);
                        if (!(jumps > 0) || t == null) return null;
                        var from = t;
                        var seen = new HashSet<long> { t.id };
                        double mul = chainScale;
                        for (int i = 0; i < jumps && i < 8; i++)
                        {
                            var n = NearestAlly(b, e, from, CHAIN_RANGE, seen);
                            if (n == null) break;
                            seen.Add(n.id);
                            EnemyContent.Hurt(b, e, n, e.s.atk * mul, c.dmg != null && c.dmg.type == "arts" ? "arts" : "phys");
                            mul *= chainScale;
                            from = n;
                        }
                        return null;
                    },
                },
                Timed(ab.sk.TryGetValue("LaunchArmor", out var launchArmor) ? launchArmor : null, (b, e, a) =>
                {
                    foreach (var arm in LivingOf(b, ARMOR, e.id)) arm.mem["regLaunch"] = true;
                }),
                SpEvery(ab.sk.TryGetValue("SkSummonArmor", out var skSummon) ? skSummon : null, (b, e, a) =>
                {
                    KillArmors(b, e.id);
                    SpawnArmorPair(b, e);
                }),
                Timed(squad, (b, e, a) =>
                {
                    var ally = HighestBlock(b);
                    if (ally == null || !(squadN > 0)) return;
                    string key = Sv(squad.bs, "enemy_key");
                    if (string.IsNullOrEmpty(key)) key = gearKey;
                    for (int i = 0; i < squadN; i++) SpawnGear(b, e, ally, key);
                }, cond: (b, e, a) => HighestBlock(b) != null),
            };
        }

        // -----------------------------------------------------------------------------------------------------------
        // 假想敌：茧

        static List<Unit> PickByHp(Battle b, Unit enemy, double maxTarget, double batch)
        {
            var by = new Dictionary<string, List<Unit>>(StringComparer.Ordinal);
            foreach (var u in EnemyContent.AllTargets(b, enemy))
            {
                string id = Convert.ToString(u.ownerId ?? "", System.Globalization.CultureInfo.InvariantCulture);
                if (!by.TryGetValue(id, out var list)) by[id] = list = new List<Unit>();
                list.Add(u);
            }
            var picked = new List<Unit>();
            foreach (var id in by.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var list = by[id].OrderByDescending(u => u.hp).ThenBy(u => u.id).ToList();
                int n = (int)Math.Min(list.Count, maxTarget);
                for (int k = 0; k < n; k++) picked.Add(list[k]);
            }
            if (picked.Count > batch)
                picked = picked.OrderByDescending(u => u.hp).ThenBy(u => u.id).Take((int)batch).ToList();
            return picked;
        }

        static void RefreshEvade(Battle b, Unit e, EnemyAbilities ab)
        {
            double ratio = Tv(ab, "Evade.hp_ratio", 0.25);
            double prob = Tv(ab, "Evade.prob", 0);
            double dur = Tv(ab, "Evade.duration", 15);
            if (!(ratio > 0) || !(prob > 0)) return;
            double steps = Math.Floor((1 - e.hpRatio) / ratio + 1e-9);
            if (steps <= 0) return;
            b.AddBuff(e, M("key", "reg:evade", "duration", dur, "refresh", "replace",
                "mods", M("dodgePhys", prob, "dodgeArts", prob)));
        }

        static List<EnemyAbility> KitSpider(EnemyAbilities ab)
        {
            double maxTarget = Tv(ab, "Passive.attack@max_target", 3);
            double batch = Tv(ab, "Passive.attack@batch_max_target", 6);
            double poison = Tv(ab, "Poison.attack@damage", 0);
            double poisonDur = Tv(ab, "Poison.attack@duration", 0);
            double acc = double.PositiveInfinity;
            ab.sk.TryGetValue("Net", out var net);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) => { if (e.profile != null) e.profile.noAttack = true; return null; },
                    tick = (b, e, a, dt) =>
                    {
                        RefreshEvade(b, e, ab);
                        if (!EnemyContent.CanCast(e, false, b)) return null;
                        acc += dt;
                        if (!(acc >= e.s.interval)) return null;
                        var targets = PickByHp(b, e, maxTarget, batch);
                        if (targets.Count == 0) return null;
                        acc = 0;
                        foreach (var u in targets)
                        {
                            b.DealDamage(e, u, b.MakeDamage(M("amount", e.s.atk, "type", "phys", "isAttack", true)));
                            if (poison > 0 && poisonDur > 0 && u.alive)
                            {
                                b.AddBuff(u, M("key", "reg:poison", "duration", poisonDur, "refresh", "replace",
                                    "interval", 1.0, "visible", true,
                                    "onTick", (BuffHook)((buff, bobj, unit) =>
                                    {
                                        var battle = (Battle)bobj;
                                        battle.DealDamage(e, unit, battle.MakeDamage(M("amount", poison, "type", "arts",
                                            "canDodge", false, "ignoreSelect", true,
                                            "tags", KitShared.Tags("enemyAbility", "poison"))));
                                    })));
                            }
                        }
                        e.lastAttackAt = b.time;
                        e.stats.attacks++;
                        return null;
                    },
                    taken = (ctx, b, e, a, ab2) => { RefreshEvade(b, e, ab); return null; },
                },
                Timed(net, (b, e, a) =>
                {
                    double n = Bb(net, "max_target", 2);
                    double cap = Bb(net, "batch_max_target", 4);
                    string key = Sv(net?.bs, "enemy_key");
                    if (string.IsNullOrEmpty(key)) key = WEB;
                    foreach (var u in PickByHp(b, e, n, cap))
                        b.SpawnEnemy(key, KitShared.M("pos", KitShared.L(u.y, u.x), "route", WaitAt(u.y, u.x, "WALK"),
                            "countInTotal", false, "ownerPlayerId", e.ownerId, "sourcePlayerId", e.sourcePlayerId, "mods", e.mods));
                }),
                Timed(ab.sk.TryGetValue("AcidRain", out var acid) ? acid : null, (b, e, a) => AcidRain(b, e, acid)),
            };
        }

        static void AcidRain(Battle b, Unit e, EnemySkillSlot sk)
        {
            var boards = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var u in b.Allies())
            {
                if (!u.alive || u.kind != "op") continue;
                string id = Convert.ToString(u.ownerId ?? "", System.Globalization.CultureInfo.InvariantCulture);
                boards[id] = boards.TryGetValue(id, out var n0) ? n0 + 1 : 1;
            }
            string best = null;
            int bn = 0;
            foreach (var kv in boards)
                if (best == null || kv.Value > bn || (kv.Value == bn && string.CompareOrdinal(kv.Key, best) < 0)) { best = kv.Key; bn = kv.Value; }
            if (best == null || !(bn > 0)) return;
            double dur = Bb(sk, "duration", 25);
            double iv = Math.Max(0.05, Bb(sk, "interval", 0.5));
            double dmg = Bb(sk, "damage", 75);
            double aspd = Bb(sk, "attack_speed", -50);
            Sched handle = null;
            handle = b.Every(iv, (bb, __) =>
            {
                if (!e.alive) { handle.Cancel(); return; }
                foreach (var u in b.Allies())
                {
                    if (!u.alive || Convert.ToString(u.ownerId ?? "", System.Globalization.CultureInfo.InvariantCulture) != best) continue;
                    b.AddBuff(u, M("key", "reg:acid", "duration", iv + 0.15, "refresh", "replace", "mods", M("aspd", aspd)));
                    EnemyContent.Hurt(bb, e, u, dmg, "true");
                }
            }, e);
            b.After(dur, (bb, __) => handle.Cancel(), e);
        }

        static List<EnemyAbility> KitWeb(EnemyAbilities ab)
        {
            double dur = Tv(ab, "Bundling.duration", 25);
            double ratio = Tv(ab, "Bundling.hp_ratio", 0.04);
            double taunt = Tv(ab, "Bundling.taunt_level", 1);
            string KeyOf(Unit e) => "reg:bind:" + e.id;
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) e.profile.noAttack = true;
                        b.AddBuff(e, M("key", "reg:web", "persist", true, "flags", M("noMove", true, "noDisplace", true),
                            "mods", M("taunt", taunt)));
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        a.acc += dt;
                        if (a.acc + 1e-9 >= 1)
                        {
                            a.acc -= 1;
                            b.LoseHp(e, e.s.maxHp * ratio);
                        }
                        if (!e.alive) return null;
                        string bind = KeyOf(e);
                        foreach (var u in b.Allies())
                            if (Math.Abs(u.x - e.x) < 0.5 && Math.Abs(u.y - e.y) < 0.5)
                                b.AddBuff(u, M("key", bind, "duration", dur, "refresh", "replace",
                                    "flags", M("disarm", true, "silence", true), "mods", M("blockCnt", -99.0)));
                        return null;
                    },
                    death = (ctx, b, e, a, ab2) =>
                    {
                        string bind = KeyOf(e);
                        foreach (var u in b.Allies()) b.RemoveBuff(u, bind);
                        return null;
                    },
                },
            };
        }

        // -----------------------------------------------------------------------------------------------------------
        // 假想敌：鳍

        static void StrikeCrowd(Battle b, Unit e, EnemyAbilities ab)
        {
            var tiles = new Dictionary<string, List<Unit>>(StringComparer.Ordinal);
            foreach (var u in b.Allies())
            {
                if (!u.alive) continue;
                string k = u.tileR + "," + u.tileC;
                if (!tiles.TryGetValue(k, out var list)) tiles[k] = list = new List<Unit>();
                list.Add(u);
            }
            List<Unit> best = null;
            foreach (var list in tiles.Values)
            {
                if (list.Count < 2) continue;
                if (best == null || list.Count > best.Count || (list.Count == best.Count && list[0].id < best[0].id)) best = list;
            }
            if (best == null) return;
            double scale = Tv(ab, "Weather.atk_scale", 1);
            double ep = Tv(ab, "Weather.ep_damage_ratio", 0.4);
            foreach (var u in best)
            {
                EnemyContent.Hurt(b, e, u, e.s.atk * scale, "arts");
                if (ep > 0) EnemyContent.Elem(b, e, u, "neural", e.s.atk * ep);
            }
        }

        static List<EnemyAbility> KitEel(EnemyAbilities ab)
        {
            double ratio = Tv(ab, "Passive.attack@ep_damage_ratio", 0.4);
            double chainScale = Tv(ab, "Charge.attack@chain.atk_scale", 0);
            bool hasChain = chainScale > 0;
            ab.sk.TryGetValue("ShieldGen", out var shield);
            double dr = Bb(shield, "damage_resistance", 0.4);
            double nextScale = Bb(shield, "damage_scale", 1.5);
            double weatherIv = Tv(ab, "Weather.interval", 0);
            var stacks = new Dictionary<long, double>();
            bool boost = false;
            long jumpId = -1;
            double jumpStacks = 0;
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) => { stacks.Clear(); return null; },
                    tick = (b, e, a, dt) =>
                    {
                        if (e.blockedBy != null)
                        {
                            if (e.FindBuff("reg:shield") != null) { b.RemoveBuff(e, "reg:shield"); boost = true; }
                        }
                        else if (e.FindBuff("reg:shield") == null)
                        {
                            b.AddBuff(e, M("key", "reg:shield", "persist", true,
                                "mods", M("physTakenMul", Math.Max(0, 1 - dr), "artsTakenMul", Math.Max(0, 1 - dr))));
                        }
                        if (!(weatherIv > 0)) return null;
                        a.acc += dt;
                        if (a.acc + 1e-9 < weatherIv) return null;
                        a.acc = 0;
                        StrikeCrowd(b, e, ab);
                        return null;
                    },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (c.dmg == null || !c.dmg.isAttack || c.target == null) return null;
                        if (boost) { c.dmg.mul *= nextScale; boost = false; }
                        if (!hasChain) return null;
                        double cap = Tv(ab, "Charge.max_stack_cnt", 5);
                        double bonus = Tv(ab, "Charge.atk", 0.2);
                        long id = c.target.id;
                        double n = stacks.TryGetValue(id, out var s0) ? s0 : 0;
                        n = Math.Min(cap, n + 1);
                        stacks[id] = n;
                        c.dmg.mul *= 1 + n * bonus;
                        jumpId = id;
                        jumpStacks = n;
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!hasChain || jumpId < 0 || c.target == null || c.target.id != jumpId) return null;
                        double n = jumpStacks;
                        jumpId = -1;
                        double maxT = Tv(ab, "Charge.attack@chain.max_target", 2);
                        double per = Math.Max(1, Tv(ab, "Charge.attack@selector.stack_per_extra", 1));
                        double extra = Tv(ab, "Charge.attack@selector.extra_per_stack", 1);
                        double jumps = (maxT - 1) + Math.Floor(n / per) * extra;
                        double range = Tv(ab, "Passive.attack@projectile_range", 1.5);
                        double charge = 1 + n * Tv(ab, "Charge.atk", 0.2);
                        var from = c.target;
                        var seen = new HashSet<long> { from.id };
                        for (int i = 0; i < jumps && i < 8; i++)
                        {
                            var nx = NearestAlly(b, e, from, range, seen);
                            if (nx == null) break;
                            seen.Add(nx.id);
                            EnemyContent.Hurt(b, e, nx, e.s.atk * chainScale * charge, "arts");
                            EnemyContent.Elem(b, e, nx, "neural", e.s.atk * ratio * chainScale);
                            from = nx;
                        }
                        return null;
                    },
                },
                ratio > 0 ? new EnemyAbility
                {
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        EnemyContent.Elem(b, e, c.target, "neural", e.s.atk * ratio);
                        return null;
                    },
                } : null,
                Timed(ab.sk.TryGetValue("Discharge", out var discharge) ? discharge : null, (b, e, a) =>
                {
                    double r = Bb(discharge, "range_radius", 1.5);
                    double scale = Bb(discharge, "atk_scale", 1.25);
                    double ep = Bb(discharge, "ep_damage_ratio", ratio);
                    foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, r))
                    {
                        EnemyContent.Hurt(b, e, u, e.s.atk * scale, "arts");
                        if (ep > 0) EnemyContent.Elem(b, e, u, "neural", e.s.atk * ep);
                    }
                }, sil: true),
            };
        }

        // -----------------------------------------------------------------------------------------------------------
        // 矩兽 / 后兽

        static List<EnemyAbility> KitBeast(EnemyAbilities ab)
        {
            double low = Tv(ab, "Huge.enemy_dyjsfg_low_damage_resistance.damage_resistance", 0.35);
            double high = Tv(ab, "Huge.enemy_dyjsfg_high_damage_resistance.damage_resistance", 0.9);
            double tramR = Tv(ab, "Trample.range_radius", 1.6);
            double tramS = Tv(ab, "Trample.atk_scale", 1);
            double tramIv = Tv(ab, "Trample.interval", 2.5);
            double love = Tv(ab, "OutOfControll.atk_scale", 2);
            ab.sk.TryGetValue("CombatAoe", out var combat);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) e.profile.noAttack = true;
                        double v = -(Tv(ab, "Huge.one_minus_status_resistance", -0.8));
                        b.ApplyStatus(e, "resist", new StatusOpts { source = e, value = v > 0 ? Math.Min(1, v) : 0.5 });
                        if (!b.AliveEnemies().Any(o => !ReferenceEquals(o, e) && o.defId == TAIL))
                        {
                            var route = EnemyContent.RemainingRoute(e);
                            route["start"] = KitShared.L(e.y, e.x + 1);
                            b.SpawnEnemy(TAIL, PartOpts(e, KitShared.L(e.y, e.x + 1), route));
                        }
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (!a.power && e.hpRatio < 0.5)
                        {
                            a.power = true;
                            b.AddBuff(e, M("key", "reg:overload", "persist", true, "visible", true,
                                "mods", M("moveMul", Tv(ab, "Overload.move_speed", 2), "atkPct", Tv(ab, "Overload.atk", 0.5))));
                            e.blockWeight = Tv(ab, "Overload.block_volume", 1);
                            b.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "overload"));
                        }
                        a.acc += dt;
                        if (a.acc + 1e-9 < tramIv) return null;
                        a.acc = 0;
                        foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, tramR))
                            EnemyContent.Hurt(b, e, u, e.s.atk * tramS, "phys");
                        return null;
                    },
                    hitIn = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        bool stopped = e.blockedBy != null || (e.s.flags.TryGetValue("noMove", out var nm) && nm)
                                       || (e.route != null && e.route.waitLeft.HasValue && e.route.waitLeft.Value > 0);
                        double dr = stopped ? low : high;
                        c.dmg.mul *= Math.Max(0, 1 - dr);
                        return null;
                    },
                    death = (ctx, b, e, a, ab2) =>
                    {
                        foreach (var u in b.Allies())
                            if (u.alive) EnemyContent.Hurt(b, e, u, e.s.atk * love, "phys", ignoreSelect: true);
                        foreach (var o in b.AliveEnemies())
                        {
                            if (!o.alive || ReferenceEquals(o, e) || o.defId == TAIL) continue;
                            o.counted = false;
                            o.inTotal = false;
                            b.Kill(o, null);
                        }
                        return null;
                    },
                },
                Timed(combat, (b, e, a) =>
                {
                    double r = Bb(combat, "range_radius", 1.6);
                    double scale = Bb(combat, "combat_atk_scale", 2);
                    foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, r))
                        EnemyContent.Hurt(b, e, u, e.s.atk * scale, "phys");
                }, cond: (b, e, a) => e.blockedBy != null),
            };
        }

        static void AimAt(Unit unit, double y, double x)
        {
            var R = unit.route;
            if (R == null || R.legs == null || R.legs.Count == 0) return;
            int i = Math.Max(0, Math.Min(R.legs.Count - 1, R.legIdx));
            int r = (int)Math.Round(y), c = (int)Math.Round(x);
            var L = R.legs[i];
            if (L != null && L.t == "move" && L.r == r && L.c == c) return;
            var legs = new List<Leg>(R.legs) { [i] = new Leg { t = "move", r = r, c = c, final = i == R.legs.Count - 1 } };
            R.legs = legs;
            R.pts = null;
        }

        static void EnterForm2(Battle b, Unit e)
        {
            if (e.mem.TryGetValue("regForm2", out var fv) && Json.Truthy(fv)) return;
            e.mem["regForm2"] = true;
            b.RemoveBuff(e, "reg:untarget");
            foreach (var o in b.AliveEnemies())
                if (!ReferenceEquals(o, e)) AimAt(o, e.y, e.x);
            b.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "form2", "form", "form2"));
        }

        static List<EnemyAbility> KitTail(EnemyAbilities ab)
        {
            double radius = Tv(ab, "ReturnToDust.range_radius", 1.5);
            double atkStep = Tv(ab, "ReturnToDust.atk", 0.2);
            double maxStack = Tv(ab, "ReturnToDust.max_stack_cnt", 20);
            double artsScale = Tv(ab, "ReturnToDust.atk_scale", 0.5);
            double life = Tv(ab, "ReturnToDust.life_value", 1);
            double levelIv = Tv(ab, "LevelUp.interval", 500);
            ab.sk.TryGetValue("Blink", out var blink);
            ab.sk.TryGetValue("Punishment", out var punish);
            ab.sk.TryGetValue("GlobalDoom", out var doom);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) e.profile.noAttack = true;
                        b.AddBuff(e, M("key", "reg:untarget", "persist", true, "flags", M("untargetable", true)));
                        EnemyContent.WatchDeaths(b, e);
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        a.t0 += dt;
                        if (!(e.mem.TryGetValue("regForm2", out var fv) && Json.Truthy(fv)) && a.t0 + 1e-9 >= levelIv)
                            EnterForm2(b, e);
                        if (a.meta == null) a.meta = M("touched", new HashSet<long>());
                        var touched = (HashSet<long>)a.meta["touched"];
                        foreach (var o in b.EnemiesInRadius(e.x, e.y, radius))
                        {
                            if (!o.alive || ReferenceEquals(o, e) || o.defId == BEAST || touched.Contains(o.id)) continue;
                            touched.Add(o.id);
                            o.counted = false;
                            o.inTotal = false;
                            o.lpr = 0;
                            b.Leak(o);
                            if (life > 0) EnemyContent.LpLoss(b, life, "returnToDust", e);
                            foreach (var ally in b.Allies())
                                if (ally.alive) EnemyContent.Hurt(b, e, ally, e.s.atk * artsScale, "arts", ignoreSelect: true);
                            a.n = Math.Min(maxStack, a.n + 1);
                            b.AddBuff(e, M("key", "reg:dust", "persist", true, "refresh", "replace",
                                "mods", M("atkPct", atkStep * a.n)));
                        }
                        return null;
                    },
                    otherDeath = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var u = c.TryGetValue("unit", out var uv) ? uv as Unit : null;
                        if (u != null && u.defId == BEAST) EnterForm2(b, e);
                        return null;
                    },
                },
                Timed(blink, (b, e, a) => TailBlink(b, e, blink)),
                Timed(punish, (b, e, a) => TailPunish(b, e, punish)),
                Timed(doom, (b, e, a) =>
                {
                    double loss = Math.Abs(Bb(doom, "value", -50));
                    if (loss > 0) EnemyContent.LpLoss(b, loss, "globalDoom", e);
                    e.counted = false;
                    e.inTotal = false;
                    b.Kill(e, null);
                }),
            };
        }

        static void TailBlink(Battle b, Unit e, EnemySkillSlot sk)
        {
            double fromX = e.x;
            var from = EnemyArchetypes.BlinkForward(b, e, BLINK_DIST);
            if (from == null) return;
            double dx = Math.Sign(e.x - fromX);
            double allyDur = Bb(sk, "enemy_dyjsww_blink_buff[ally].duration", 30);
            double enemyDur = Bb(sk, "enemy_dyjsww_blink_buff[enemy].duration", 30);
            double allyAspd = Bb(sk, "enemy_dyjsww_blink_buff[ally].attack_speed", -50);
            double enemyMove = Bb(sk, "enemy_dyjsww_blink_buff[enemy].move_speed", 2);
            if (dx == 0) return;
            foreach (var u in b.Allies())
            {
                double hv = 0;
                if (u.dir != null && Facing.DIR_VEC.TryGetValue(u.dir, out var vec)) hv = vec[1];
                if (hv != 0 && Math.Sign(hv) == -dx)
                    b.AddBuff(u, M("key", "enemy_dyjsww_blink_buff[ally]", "duration", allyDur, "mods", M("aspd", allyAspd)));
            }
            foreach (var o in b.AliveEnemies())
            {
                if (ReferenceEquals(o, e) || o.defId == BEAST) continue;
                var R = o.route;
                var L = R != null && R.legs != null && R.legIdx < R.legs.Count ? R.legs[R.legIdx] : null;
                double sign = L != null ? Math.Sign(L.c - o.x) : 0;
                if (sign == dx)
                    b.AddBuff(o, M("key", "enemy_dyjsww_blink_buff[enemy]", "duration", enemyDur, "mods", M("moveMul", enemyMove)));
            }
        }

        static void TailPunish(Battle b, Unit e, EnemySkillSlot sk)
        {
            Unit best = null;
            double bd = double.PositiveInfinity;
            foreach (var u in b.Allies())
            {
                if (!u.alive || Math.Abs(u.y - e.y) >= 0.5) continue;
                double d = Math.Abs(u.x - e.x);
                if (best == null || d < bd || (Math.Abs(d - bd) <= 1e-9 && u.id < best.id)) { best = u; bd = d; }
            }
            if (best == null) return;
            double scale = Bb(sk, "atk_scale", 1);
            double amount = e.s.atk * scale;
            var hit = EnemyContent.AreaAllies(b, e, best.x, best.y, PUNISH_RADIUS);
            var list = best.alive ? new List<Unit> { best }.Concat(hit.Where(u => !ReferenceEquals(u, best))).ToList() : hit;
            foreach (var u in list) EnemyContent.Hurt(b, e, u, amount, "arts");
        }

        public static readonly Dictionary<string, Bosses.BossKitBuilder> BOSS_KITS =
            new Dictionary<string, Bosses.BossKitBuilder>(StringComparer.Ordinal)
            {
                [MECH] = (ab, e, b, tpl) => KitMech(ab),
                [MECH_2] = (ab, e, b, tpl) => KitMech(ab),
                [GEAR] = (ab, e, b, tpl) => KitGear(ab),
                [ARMOR] = (ab, e, b, tpl) => KitArmor(ab),
                [SPIDER] = (ab, e, b, tpl) => KitSpider(ab),
                [SPIDER_2] = (ab, e, b, tpl) => KitSpider(ab),
                [WEB] = (ab, e, b, tpl) => KitWeb(ab),
                [EEL] = (ab, e, b, tpl) => KitEel(ab),
                [EEL_2] = (ab, e, b, tpl) => KitEel(ab),
                [BEAST] = (ab, e, b, tpl) => KitBeast(ab),
                [TAIL] = (ab, e, b, tpl) => KitTail(ab),
            };
    }
}
