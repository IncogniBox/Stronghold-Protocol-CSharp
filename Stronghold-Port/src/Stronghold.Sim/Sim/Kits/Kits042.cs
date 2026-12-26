// 逐行移植自原工程 v0.4.2 server/sim/content/kits/ops 的三个新增 kit：
//   op-morphs.js   → Morphs   （自选 operator kit，注册键 = char_4152_morphs）
//   ver-caledo.js  → Caledo   （版本 kit，注册键 = char_4169_caledo）
//   ver-bdhkgt.js  → Bdhkgt   （版本 kit，注册键 = char_4078_bdhkgt）
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        sealed class MorphsJob
        {
            public string kind;
            public int[] hint;
            public int? avoid;
        }

        sealed class MorphsState
        {
            public readonly List<MorphsJob> queue = new List<MorphsJob>();
            public readonly List<Unit> ghosts = new List<Unit>();
            public double s1;
            public Sched timer;
        }

        // -------------------------------------------------------------------------------------------------------------
        // op-morphs.js

        static Dictionary<string, object> Morphs(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string CHAR = "char_4152_morphs";
            const string S1 = "skchr_morphs_1", S2 = "skchr_morphs_2", S3 = "skchr_morphs_3";
            const string GHOST = "token_10073_morphs_ghost";
            const double QUEUE_EVERY = 0.1;
            const string STACK_KEY = "morphs:stack", CRASH_KEY = "morphs:crash";

            var t0 = KitShared.TalentBb(chess, 0);
            var t2 = KitShared.TalentBb(chess, 1);
            double traitScale = KitShared.Num(KitShared.Get(KitShared.TraitBb(chess), "atk_scale"), 1);
            var b1 = KitShared.SkillBbOf(chess, S1);
            var b2 = KitShared.SkillBbOf(chess, S2);
            var b3 = KitShared.SkillBbOf(chess, S3);
            var s3 = KitShared.SkillRec(chess, S3);
            double baseCap = KitShared.Num(KitShared.Get(t0, "max_token_cnt"), 4);
            double blockPer = KitShared.Num(KitShared.Get(t0, "block_cnt"), 1);
            double crashRadius = KitShared.Num(KitShared.Get(t2, "range_radius"), 1.5);

            MorphsState StateOf(Unit u)
            {
                if (u.mem.TryGetValue("morphs", out var v) && v is MorphsState st) return st;
                st = new MorphsState();
                u.mem["morphs"] = st;
                return st;
            }

            List<Unit> GhostsUp(Unit u) => StateOf(u).ghosts.Where(KitShared.Up).ToList();
            int TileKey(int r, int c) => r * Constants.COLS + c;
            int R(double v) => (int)Math.Floor(v + 0.5);
            string NightKey(Unit u) => "morphs:nightmare:" + u.id;
            bool IsNight(Unit e) => e != null && e.buffs.Any(b => b.key != null
                && b.key.StartsWith("morphs:nightmare", StringComparison.Ordinal));
            bool S2On(Unit u) => u.skill != null && u.skill.id == S2 && u.skill.active && KitShared.Up(u);
            bool S3On(Unit u) => u.skill != null && u.skill.id == S3 && u.skill.active && KitShared.Up(u);
            bool MineGhost(Unit u, object src) => src is Unit x && StateOf(u).ghosts.Contains(x);

            HashSet<int> OwnRange(Unit u) => new HashSet<int>(Targeting.AbsoluteRangeKeys(
                u.liveRangeGrid ?? u.rangeGrid ?? KitShared.L(KitShared.L(0.0, 0.0)), u.tileR, u.tileC, u.dir, 0));

            double CapOf(Unit u)
            {
                double n = baseCap;
                var sk = u.skill;
                if (sk != null && sk.active && sk.id == S2) n += KitShared.Num(KitShared.Get(b2, "talent@skill_token_cnt_add"));
                if (sk != null && sk.active && sk.id == S3) n += KitShared.Num(KitShared.Get(b3, "talent@skill_token_cnt_add"));
                return n;
            }

            bool TileOk(Battle battle, Unit unit, int r, int c)
                => battle.grid.InRect(r, c) && OwnRange(unit).Contains(TileKey(r, c))
                   && !battle.IsReservedTile(r, c) && battle.grid.CanStand(r, c, false);

            List<int[]> SpawnTiles(Battle battle, Unit unit, int? avoid)
            {
                var free = new List<int[]>();
                var withEnemy = new List<int[]>();
                foreach (var k in OwnRange(unit))
                {
                    if (avoid.HasValue && k == avoid.Value) continue;
                    int r = k / Constants.COLS, c = k % Constants.COLS;
                    if (!battle.grid.InRect(r, c) || battle.IsReservedTile(r, c) || !battle.grid.CanStand(r, c, false)) continue;
                    free.Add(new[] { r, c });
                    if (battle.enemies.Any(e => e.alive && !e.hidden && R(e.y) == r && R(e.x) == c))
                        withEnemy.Add(new[] { r, c });
                }
                return withEnemy.Count > 0 ? withEnemy : free;
            }

            Unit MakeGhost(Battle battle, Unit unit, int r, int c)
            {
                var g = battle.SpawnToken(unit, GHOST, r, c, M("dir", unit.dir, "anySource", true));
                if (g == null) return null;
                StateOf(unit).ghosts.Add(g);
                battle.Fx("summon", M("x", g.x, "y", g.y, "id", (double)g.id, "src", (double)unit.id));
                return g;
            }

            bool StackOne(Battle battle, Unit unit)
            {
                var list = GhostsUp(unit);
                if (list.Count == 0 || !(blockPer > 0)) return false;
                var g = list.OrderBy(x => MemN(x, "morphsStacks")).ThenBy(x => x.hp).ThenBy(x => x.deploySeq).First();
                double n = MemN(g, "morphsStacks") + 1;
                g.mem["morphsStacks"] = n;
                battle.AddBuff(g, M("key", STACK_KEY, "mods", M("blockCnt", n * blockPer), "persist", true,
                    "allowDead", true, "refresh", "replace", "tags", KitShared.Tags("talent")));
                return true;
            }

            void Step(Battle battle, Unit unit)
            {
                var st = StateOf(unit);
                if (!KitShared.Up(unit)) { st.queue.Clear(); return; }
                if (st.queue.Count == 0) return;
                var job = st.queue[0];
                st.queue.RemoveAt(0);
                var live = GhostsUp(unit);
                if (live.Count < CapOf(unit))
                {
                    int[] hinted = null;
                    if (job.hint != null
                        && (!job.avoid.HasValue || job.avoid.Value != TileKey(job.hint[0], job.hint[1]))
                        && TileOk(battle, unit, job.hint[0], job.hint[1])) hinted = job.hint;
                    var tile = hinted;
                    if (tile == null)
                    {
                        var opts = SpawnTiles(battle, unit, job.avoid);
                        tile = opts.Count > 0 ? battle.rng.Pick(opts) : null;
                    }
                    if (tile != null && MakeGhost(battle, unit, tile[0], tile[1]) != null) return;
                    if (job.kind != "summon") return;
                }
                if (job.kind == "rebirth") return;
                StackOne(battle, unit);
            }

            void QueueJob(Battle battle, Unit unit, MorphsJob job)
            {
                var st = StateOf(unit);
                st.queue.Add(job);
                if (st.timer != null) return;
                st.timer = battle.Every(QUEUE_EVERY, (b, sc) =>
                {
                    if (!KitShared.Up(unit) || st.queue.Count == 0)
                    {
                        st.queue.Clear();
                        sc.Cancel();
                        st.timer = null;
                        return;
                    }
                    Step(b, unit);
                }, unit);
            }

            void SummonNow(Battle battle, Unit unit, int n)
            {
                for (int i = 0; i < n; i++)
                {
                    if (GhostsUp(unit).Count >= CapOf(unit)) { StackOne(battle, unit); continue; }
                    var opts = SpawnTiles(battle, unit, null);
                    var tile = opts.Count > 0 ? battle.rng.Pick(opts) : null;
                    if (!(tile != null && MakeGhost(battle, unit, tile[0], tile[1]) != null)) StackOne(battle, unit);
                }
            }

            void Crash(Battle battle, Unit unit, Unit ghost)
            {
                double scale = KitShared.Num(KitShared.Get(t2, "damage_scale"));
                double every = KitShared.Num(KitShared.Get(t2, "interval"), 0.1);
                double dur = KitShared.Num(KitShared.Get(t2, "damage_duration"), 0.5);
                if (!(scale > 0) || !(dur > 0) || !(crashRadius > 0)) return;
                var foes = battle.FoesInRadius(ghost.x, ghost.y, crashRadius, true);
                if (foes.Count == 0) return;
                var e = battle.rng.Pick(foes);
                if (e == null || e.FindBuff(CRASH_KEY) != null) return;
                battle.AddBuff(e, M("key", CRASH_KEY, "source", unit, "duration", dur, "interval", every,
                    "refresh", "keep", "tags", KitShared.Tags("talent"),
                    "onTick", (BuffHook)((bf, bo, tgt) =>
                    {
                        if (!tgt.alive || !KitShared.Up(unit)) return;
                        var b = (Battle)bo;
                        b.DealDamage(unit, tgt, b.MakeDamage(M("amount", unit.s.atk * scale, "type", "arts",
                            "tags", KitShared.Tags("talent", "morphs:crash"))));
                    })));
            }

            void WakeSplash(Battle battle, Unit unit, Unit enemy)
            {
                double scale = KitShared.Num(KitShared.Get(b2, "attack@wake_atk_scale"));
                if (!(scale > 0) || !(crashRadius > 0)) return;
                double amount = unit.s.atk * scale;
                foreach (var e in battle.FoesInRadius(enemy.x, enemy.y, crashRadius, true))
                    if (e.alive)
                        battle.DealDamage(unit, e, battle.MakeDamage(M("amount", amount, "type", "arts",
                            "isSkill", true, "ignoreSleep", true, "tags", KitShared.Tags("skill", "morphs:wake"))));
                battle.Fx("aoe", M("x", enemy.x, "y", enemy.y, "radius", crashRadius,
                    "id", (double)unit.id, "skill", "morphs:wake"));
            }

            void SyncNight(Battle battle, Unit unit, Unit enemy, double duration, bool entered)
            {
                if (enemy == null || !enemy.alive || !(duration > 0)) return;
                string key = NightKey(unit);
                var prev = enemy.buffs.FirstOrDefault(x => x.key == key && ReferenceEquals(x.source, unit));
                if (prev != null)
                {
                    prev.timeLeft = Math.Max(prev.timeLeft, duration);
                    prev.duration = Math.Max(prev.duration, duration);
                    return;
                }
                battle.AddBuff(enemy, M("key", key, "source", unit, "duration", duration, "refresh", "keep",
                    "flags", M("sleep", true, "noBlock", true), "tags", KitShared.Tags("skill"),
                    "onExpire", (BuffHook)((bf, bo, tgt) =>
                    {
                        if (tgt == null || !tgt.alive || !KitShared.Up(unit)) return;
                        WakeSplash((Battle)bo, unit, tgt);
                    })));
                if (entered)
                    QueueJob(battle, unit, new MorphsJob { kind = "summon", hint = new[] { R(enemy.y), R(enemy.x) } });
            }

            var skills = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [S1] = new SkillSpec
                {
                    id = S1, kind = "charges",
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var st = StateOf(unit);
                        double stacks = st.s1;
                        st.s1 = 0;
                        double scale = KitShared.Num(KitShared.Get(b1, "base_atk_scale"))
                                       + KitShared.Num(KitShared.Get(b1, "extra_atk_scale")) * stacks;
                        if (!(scale > 0)) return null;
                        double amount = unit.s.atk * scale;
                        var keys = new HashSet<int>(unit.rangeKeys ?? new List<int>());
                        var prof = unit.profile != null ? unit.profile.Clone() : new UnitProfile();
                        prof.hitSleep = true;
                        foreach (var e in battle.EnemiesInKeys(keys, unit, prof))
                            battle.DealDamage(unit, e, battle.MakeDamage(M("amount", amount, "type", "arts",
                                "isSkill", true, "ignoreSleep", true, "tags", KitShared.Tags("skill", "morphs:s1"))));
                        foreach (var g in GhostsUp(unit))
                            if (keys.Contains(TileKey(g.tileR, g.tileC)))
                                battle.DealDamage(unit, g, battle.MakeDamage(M("amount", amount, "type", "arts",
                                    "isSkill", true, "tags", KitShared.Tags("skill", "morphs:s1"))));
                        return null;
                    },
                },
                [S2] = new SkillSpec
                {
                    id = S2, kind = "duration",
                    mods = M("atkPct", KitShared.Num(KitShared.Get(b2, "atk")),
                             "aspd", KitShared.Num(KitShared.Get(b2, "attack_speed"))),
                    targeting = new TargetingSpec { maxTargets = 99.0 },
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (unit.profile != null) unit.profile.hitSleep = true;
                        foreach (var e in battle.enemies)
                        {
                            if (!e.alive) continue;
                            var sl = e.FindBuff("sleep");
                            if (sl != null) SyncNight(battle, unit, e, sl.timeLeft, true);
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (unit.profile != null) unit.profile.hitSleep = false;
                        string key = NightKey(unit);
                        foreach (var e in battle.enemies)
                        {
                            var marker = e.buffs.FirstOrDefault(x => x.key == key && ReferenceEquals(x.source, unit));
                            if (marker != null) battle.RemoveBuff(e, marker);
                        }
                        return null;
                    },
                },
                [S3] = new SkillSpec
                {
                    id = S3, kind = "duration",
                    mods = M("atkPct", KitShared.Num(KitShared.Get(b3, "atk"))),
                    targeting = new TargetingSpec
                    {
                        rangeGrid = KitShared.Get(s3, "rangeGrid"),
                        maxTargets = Math.Max(1, Math.Floor(KitShared.Num(KitShared.Get(b3, "attack@max_target"), 2))),
                    },
                    attack = M(
                        "atkScale", KitShared.Num(KitShared.Get(b3, "attack@atk_scale"), 1),
                        "maxTargets", Math.Max(1, Math.Floor(KitShared.Num(KitShared.Get(b3, "attack@max_target"), 2))),
                        "dmgType", "arts",
                        "onHit", (Func<SkillHitCtx, object>)(hc =>
                        {
                            var b = hc.battle as Battle;
                            var unit = hc.unit;
                            var target = hc.target;
                            double scale = KitShared.Num(KitShared.Get(b3, "attack@splash_atk_scale"));
                            if (!(scale > 0) || target == null || b == null) return null;
                            double amount = unit.s.atk * scale;
                            double r2 = crashRadius * crashRadius + 1e-9;
                            foreach (var e in b.FoesInRadius(target.x, target.y, crashRadius, true))
                                if (!ReferenceEquals(e, target) && e.alive)
                                    b.DealDamage(unit, e, b.MakeDamage(M("amount", amount, "type", "arts",
                                        "isSkill", true, "ignoreSleep", true,
                                        "tags", KitShared.Tags("skill", "morphs:s3splash"))));
                            foreach (var g in GhostsUp(unit))
                            {
                                double dx = g.x - target.x, dy = g.y - target.y;
                                if (dx * dx + dy * dy <= r2)
                                    b.DealDamage(unit, g, b.MakeDamage(M("amount", amount, "type", "arts",
                                        "isSkill", true, "tags", KitShared.Tags("skill", "morphs:s3splash"))));
                            }
                            return null;
                        })),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double n = Math.Max(0, Math.Floor(KitShared.Num(KitShared.Get(b3, "spawn_cnt_start"))));
                        if (n > 0) SummonNow(battle, unit, (int)n);
                        return null;
                    },
                },
            };

            var talents = KitShared.L(Talent((battle, unit) =>
            {
                battle.On("death", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var e = KitShared.Get(c, "unit") as Unit;
                    if (e == null || e.side != "enemy" || (KitShared.Get(c, "reason") as string) != "killed"
                        || !KitShared.Up(unit)) return;
                    if (!Body.BodyInRange(e, OwnRange(unit))) return;
                    QueueJob(battle, unit, new MorphsJob { kind = "summon", hint = new[] { R(e.y), R(e.x) } });
                }, 0, unit);

                battle.On("death", (ctx, _) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    var g = KitShared.Get(c, "unit") as Unit;
                    if (g == null || !MineGhost(unit, g) || (KitShared.Get(c, "reason") as string) != "killed"
                        || !KitShared.Up(unit)) return;
                    if (unit.skill != null && unit.skill.id == S1)
                    {
                        double max = KitShared.Num(KitShared.Get(b1, "max_stack_cnt"), 5);
                        var st = StateOf(unit);
                        st.s1 = Math.Min(max, st.s1 + 1);
                    }
                    var killer = KitShared.Get(c, "killer") as Unit;
                    bool byHer = ReferenceEquals(killer, unit)
                                 || (killer != null && (KitShared.Get(killer.def, "charId") as string) == CHAR);
                    double p = byHer ? KitShared.Num(KitShared.Get(t0, "spawn_prob_morphs"), 1)
                                     : KitShared.Num(KitShared.Get(t0, "spawn_prob"));
                    if (p >= 1 || (p > 0 && battle.rng.Chance(p)))
                        QueueJob(battle, unit, new MorphsJob { kind = "rebirth", hint = new[] { g.tileR, g.tileC } });
                    Crash(battle, unit, g);
                    if (S3On(unit))
                    {
                        double extra = KitShared.Num(KitShared.Get(b3, "talent@skill_spawn_prob"));
                        if (extra >= 1 || (extra > 0 && battle.rng.Chance(extra)))
                            QueueJob(battle, unit, new MorphsJob { kind = "extra", avoid = TileKey(g.tileR, g.tileC) });
                    }
                }, 0, unit);

                battle.On("death", (ctx, _) =>
                {
                    if (!ReferenceEquals(KitShared.Get((Dictionary<string, object>)ctx, "unit"), unit)) return;
                    var st = StateOf(unit);
                    st.queue.Clear();
                    foreach (var g in GhostsUp(unit)) battle.Retreat(g, "expired", true);
                }, 0, unit);
            }));

            return M(
                "skills", skills,
                "talents", talents,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (unit.skill != null && (unit.skill.id == S1 || unit.skill.id == S3))
                    {
                        if (unit.profile != null) unit.profile.hitSleep = true;
                    }

                    List<int> BlockedKeys()
                    {
                        if (!KitShared.Up(unit)) return new List<int>();
                        var keys = new List<int>();
                        foreach (var g in GhostsUp(unit))
                            foreach (var e in g.blocking)
                                if (e.alive && ReferenceEquals(e.blockedBy, g)) keys.Add(TileKey(R(e.y), R(e.x)));
                        return keys.Distinct().OrderBy(x => x).ToList();
                    }

                    if (unit.skill != null && (unit.skill.id == S1 || unit.skill.id == S2))
                        unit.skill.AddTriggerRange((b, u) => new List<object>
                        {
                            new TriggerRangeEntry { keys = BlockedKeys(), profile = unit.profile },
                        }, true);

                    battle.On("tick", (ctx, _) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        var uniq = BlockedKeys();
                        var cur = unit.extraRangeKeys ?? new List<int>();
                        if (uniq.Count == cur.Count && uniq.Zip(cur, (x, y) => x == y).All(v => v)) return;
                        battle.SetExtraRange(unit, uniq.Count > 0 ? uniq : null);
                    }, 0, unit);

                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || c.target == null || c.target.side != "enemy"
                            || c.dmg == null) return;
                        if (traitScale != 1 && c.target.blockedBy != null && MineGhost(unit, c.target.blockedBy))
                            c.dmg.amount *= traitScale;
                        double stacks = MorphsPenOf(c.target, unit.id);
                        double per = KitShared.Num(KitShared.Get(t2, "pen_per_stack"));
                        if (stacks > 0 && per > 0) c.dmg.resIgnoreFlat = c.dmg.resIgnoreFlat + stacks * per;
                    }, 0, unit);

                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var src = c.source;
                        if (src == null || c.target == null || c.target.side != "enemy"
                            || !(c.amount > 0) || c.dmg == null) return;
                        if (c.type == "element" || Damage.IsHpLoss(c.dmg)) return;
                        if (MineGhost(unit, src))
                        {
                            double max = KitShared.Num(KitShared.Get(t2, "morphs_t_2[penetrate].max_stack_cnt"), 18);
                            if (max > 0)
                            {
                                var mem = c.target.mem.TryGetValue("morphsPen", out var pv)
                                          && pv is Dictionary<int, double> d ? d : null;
                                if (mem == null)
                                {
                                    mem = new Dictionary<int, double>();
                                    c.target.mem["morphsPen"] = mem;
                                }
                                double cur = mem.TryGetValue(unit.id, out var v) ? v : 0;
                                mem[unit.id] = Math.Min(max, cur + 1);
                            }
                        }
                        if (!S2On(unit)) return;
                        if (!ReferenceEquals(src, unit) && !MineGhost(unit, src)) return;
                        if (c.type != "phys" && c.type != "arts") return;
                        double p = KitShared.Num(KitShared.Get(b2, "attack@sleep_prob"));
                        double dur = KitShared.Num(KitShared.Get(b2, "attack@sleep"));
                        if (!(p > 0) || !(dur > 0) || !c.target.alive) return;
                        if (p < 1 && !battle.rng.Chance(p)) return;
                        battle.ApplyStatus(c.target, "sleep", new StatusOpts { duration = dur, source = unit });
                    }, 0, unit);

                    battle.On("statusApplied", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var target = KitShared.Get(c, "target") as Unit;
                        if (!S2On(unit) || (KitShared.Get(c, "status") as string) != "sleep"
                            || target == null || target.side != "enemy") return;
                        var sl = target.FindBuff("sleep");
                        SyncNight(battle, unit, target,
                            sl != null ? sl.timeLeft : KitShared.Num(KitShared.Get(c, "duration")),
                            Json.Truthy(KitShared.Get(c, "entered")));
                    }, 0, unit);

                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (!ReferenceEquals(c.attacker, unit) || !S2On(unit)) return;
                        double max = Math.Max(1, Math.Floor(KitShared.Num(KitShared.Get(b2, "attack@max_target"), 4)));
                        var night = new List<Unit>();
                        var rest = new List<Unit>();
                        foreach (var t in c.targets ?? new List<Unit>())
                            (IsNight(t) ? night : rest).Add(t);
                        c.targets = night.Concat(rest).Take((int)max).ToList();
                    }, -100, unit);

                    double share = KitShared.Num(KitShared.Get(b3, "damage_morphs_resistance"));
                    double ghostScale = KitShared.Num(KitShared.Get(b3, "damage_ghost_scale"));
                    if (share > 0)
                    {
                        battle.On("hpDamage", (ctx, _) =>
                        {
                            var c = (HpDamageCtx)ctx;
                            if (!ReferenceEquals(c.target, unit) || !S3On(unit) || !(c.amount > 0)) return;
                            string type = c.dmg != null ? c.dmg.type : null;
                            if (type != "phys" && type != "arts") return;
                            if (c.dmg != null && c.dmg.tags != null && c.dmg.tags.Contains("morphs:transfer")) return;
                            var list = GhostsUp(unit);
                            if (list.Count == 0) return;
                            var g = list.OrderBy(x => x.hp).ThenBy(x => x.deploySeq).First();
                            Damage.ReserveTransfer(c, share, "morphs:transfer", (amount, tags) =>
                            {
                                double dealt = ghostScale > 0 ? amount * (ghostScale / share) : amount;
                                battle.LoseHp(g, dealt, new LoseHpOpts
                                {
                                    source = c.source,
                                    credit = c.credit,
                                    from = c.dmg,
                                    tags = tags.Concat(new[] { "morphs:transfer" }).ToList(),
                                });
                            });
                        }, -2000, unit);
                    }
                }));
        }

        static double MorphsPenOf(Unit e, int uid)
        {
            if (e.mem.TryGetValue("morphsPen", out var pv) && pv is Dictionary<int, double> d
                && d.TryGetValue(uid, out var v)) return v;
            return 0;
        }

        // -------------------------------------------------------------------------------------------------------------
        // ver-caledo.js

        static Dictionary<string, object> Caledo(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_caledo_1", S2 = "skchr_caledo_2";
            const string MIRROR = "caledo:mirror", CRAFT = "caledo:craft";

            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);
            double epScale = KitShared.Num(KitShared.Get(tb, "ep_damage_scale"), 1);
            double ratio1 = KitShared.Num(KitShared.Get(t0, "hp_ratio_1"));
            double ratio2 = KitShared.Num(KitShared.Get(t0, "hp_ratio_2"));

            void NecrosisOnMain(Battle battle, Unit unit, Unit target, string kind, double ratio)
            {
                if (kind != "main" || target == null || !target.alive || !(ratio > 0)) return;
                battle.DealDamage(unit, target, battle.MakeDamage(M("amount", unit.s.atk * ratio,
                    "type", "element", "element", "necrosis", "tags", KitShared.Tags("skill"))));
            }

            BuffInjuryHook MirrorCut(Unit unit, double resist, double ep) => (bf, bo, ev) =>
            {
                if (ev.type != "phys" && ev.type != "arts") return;
                double before = ev.amount;
                ev.amount = before * (1 - resist);
                var src = ev.source;
                if (!(ep > 0) || !(before > 0) || src == null || ReferenceEquals(src, unit) || !src.alive) return;
                var battle = (Battle)bo;
                ev.defer?.Invoke(() =>
                {
                    if (!src.alive) return;
                    battle.DealDamage(unit, src, battle.MakeDamage(M("amount", before * ep,
                        "type", "element", "element", "necrosis", "tags", KitShared.Tags("skill"))));
                });
            };

            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S2)
                {
                    double resist = Math.Max(0, Math.Min(1, KitShared.Num(KitShared.Get(sbb, "damage_resistance"))));
                    double ep = KitShared.Num(KitShared.Get(sbb, "ep_damage_ratio"));
                    double atkEp = KitShared.Num(KitShared.Get(sbb, "attack@ep_damage_ratio"));
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = M("atkPct", KitShared.Num(KitShared.Get(sbb, "atk")),
                                 "hpPct", KitShared.Num(KitShared.Get(sbb, "max_hp"))),
                        attack = M(
                            "hitAllBlocked", true,
                            "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                NecrosisOnMain((Battle)hc.battle, hc.unit, hc.target, hc.kind, atkEp);
                                return null;
                            })),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var buff = battle.AddBuff(unit, M("key", MIRROR, "tags", KitShared.Tags("skill")));
                            if (buff != null) buff.injury = MirrorCut(unit, resist, ep);
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            ((Battle)ctx.battle).RemoveBuff(ctx.unit, MIRROR);
                            return null;
                        },
                    };
                }
                if (id == S1)
                {
                    double ep = KitShared.Num(KitShared.Get(sbb, "ep_damage_ratio"));
                    return new SkillSpec
                    {
                        id = id, kind = "instant",
                        attack = M(
                            "atkScale", KitShared.Num(KitShared.Get(sbb, "atk_scale"), 1),
                            "hitAllBlocked", true,
                            "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                NecrosisOnMain((Battle)hc.battle, hc.unit, hc.target, hc.kind, ep);
                                return null;
                            })),
                    };
                }
                return new SkillSpec { id = id, kind = "instant" };
            });

            return M(
                "skills", ks.skills,
                "skill", ks.skill,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (epScale > 1)
                        battle.On("elementHit", (ctx, _) =>
                        {
                            var c = (ElementHitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.type == "element"
                                && c.target != null && c.target.side == "enemy" && unit.blocking.Count > 0)
                                c.dmg.mul *= epScale;
                        }, 0, unit);

                    if (!(ratio1 > 0) && !(ratio2 > 0)) return;

                    void DropCraft()
                    {
                        if (unit.FindBuff(CRAFT) != null) battle.RemoveBuff(unit, CRAFT);
                    }

                    void SetCraft(string el)
                    {
                        if (!KitShared.Up(unit) || el == null) { DropCraft(); return; }
                        double ratio = el == "necrosis" ? ratio2 : ratio1;
                        if (!(ratio > 0)) { DropCraft(); return; }
                        var cur = unit.FindBuff(CRAFT);
                        if (cur != null && cur.mods != null && cur.mods.TryGetValue("hpRegenRatio", out var r)
                            && r == ratio) return;
                        battle.AddBuff(unit, M("key", CRAFT, "mods", M("hpRegenRatio", ratio),
                            "refresh", "replace", "tags", KitShared.Tags("talent")));
                    }

                    string BurstElement()
                    {
                        Buff best = null;
                        double left = -1;
                        foreach (var b in unit.buffs)
                        {
                            if (b.flags == null || !(b.flags.TryGetValue("burstLock", out var bl) && bl)) continue;
                            if (!(b.timeLeft > left)) continue;
                            left = b.timeLeft;
                            best = b;
                        }
                        if (best == null || best.key == null
                            || !best.key.EndsWith("Burst", StringComparison.Ordinal)) return null;
                        return best.key.Substring(0, best.key.Length - "Burst".Length);
                    }

                    battle.On("elementBurst", (ctx, _) =>
                    {
                        var ev = (ElementBurstCtx)ctx;
                        if (ReferenceEquals(ev.target, unit)) SetCraft(ev.element);
                    }, 0, unit);

                    battle.On("tick", (ctx, _) => SetCraft(BurstElement()), 0, unit);
                }));
        }

        // -------------------------------------------------------------------------------------------------------------
        // ver-bdhkgt.js

        static Dictionary<string, object> Bdhkgt(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_bdhkgt_1", S2 = "skchr_bdhkgt_2";

            var tb = KitShared.TraitBb(chess);
            var t0 = KitShared.TalentBb(chess, 0);

            int[] WheelTile(Unit unit)
            {
                int fr = unit.fwd.r, fc = unit.fwd.c;
                int[] best = null;
                int bestAlong = 0;
                foreach (var k in unit.rangeKeys ?? new List<int>())
                {
                    int r = k / Constants.COLS, c = k % Constants.COLS;
                    int along = (r - unit.tileR) * fr + (c - unit.tileC) * fc;
                    if (along > bestAlong) { bestAlong = along; best = new[] { r, c }; }
                }
                if (best != null) return best;
                return new[] { unit.tileR + fr, unit.tileC + fc };
            }

            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1)
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                        mods = M("atkPct", KitShared.Num(KitShared.Get(sbb, "atk")),
                                 "aspd", KitShared.Num(KitShared.Get(sbb, "attack_speed"))),
                    };
                if (id == S2)
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec),
                        attack = M("noAttack", true),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            double life = KitShared.Num(KitShared.Get(sbb, "projectile_delay_time"),
                                KitShared.Num(KitShared.Get(rec, "duration")));
                            double radius = KitShared.Num(KitShared.Get(sbb, "projectile_range"), 1.3);
                            double iv = Math.Max(0.05, KitShared.Num(KitShared.Get(sbb, "interval"), 1));
                            double scale = KitShared.Num(KitShared.Get(sbb, "atk_scale"), 1);
                            double slow = Math.Abs(KitShared.Num(KitShared.Get(sbb, "move_speed")));
                            double slowDur = KitShared.Num(KitShared.Get(sbb, "slow_down_duration"), 1);
                            var tile = WheelTile(unit);
                            double x = tile[1], y = tile[0];
                            double born = battle.time;
                            battle.Fx("zone", M("x", x, "y", y, "radius", radius, "dur", life,
                                "id", (double)unit.id, "skill", "bdhkgt:wheel"));
                            battle.Every(iv, (b, sc) =>
                            {
                                if (!KitShared.Up(unit) || unit.skill == null || !unit.skill.active
                                    || unit.skill.id != S2 || b.time > born + life + 1e-9)
                                {
                                    sc.Cancel();
                                    return;
                                }
                                double amount = unit.s.atk * scale;
                                foreach (var e in b.FoesInRadius(x, y, radius, true))
                                {
                                    if (!e.alive) continue;
                                    b.DealDamage(unit, e, b.MakeDamage(M("amount", amount, "type", "phys",
                                        "isSkill", true, "tags", KitShared.Tags("skill"))));
                                    if (slow > 0 && e.alive)
                                        b.ApplyStatus(e, "slow", new StatusOpts
                                        {
                                            value = slow, duration = slowDur, source = unit,
                                        });
                                }
                            }, unit, null, true);
                            return null;
                        },
                    };
                return new SkillSpec { id = id, kind = "instant" };
            });

            return M(
                "skills", ks.skills,
                "skill", ks.skill,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (KitShared.Get(tb, "def_penetrate_fixed") != null)
                        KitShared.StatBuff(battle, unit, "bdhkgt:pierce",
                            ("defIgnoreFlat", KitShared.Num(KitShared.Get(tb, "def_penetrate_fixed"))));

                    double atk = KitShared.Num(KitShared.Get(t0, "atk"));
                    if (!(atk > 0)) return;

                    battle.On("deploy", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit) || Json.Truthy(KitShared.Get(c, "move"))
                            || Json.Truthy(unit.mem.TryGetValue("bdhkgtFirst", out var f) ? f : null)) return;
                        unit.mem["bdhkgtFirst"] = true;
                        battle.AddBuff(unit, M("key", "bdhkgt:first", "mods", M("atkPct", atk),
                            "tags", KitShared.Tags("talent")));
                    }, 0, unit);
                }));
        }
    }
}
