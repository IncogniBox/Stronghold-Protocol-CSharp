// Stronghold.Sim / Kits/Tier5b.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_5_05 … 5_12（tier-5 中段）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        // =============================================================================================================
        // 5_05 乌尔比安
        static Dictionary<string, object> Ulpia(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            string sid = SID5(chess, def);
            double t0Scale = sid == "skchr_ulpia_2" ? KitShared5.Num(G5(bb, "talent_scale"), 1) : 1;
            string tokenId = (G5(G5(chess, "skill"), "overrideTokenKey") as string) ?? "token_10039_ulpia_block";
            var trig = G5(G5(G5(def, "skill"), "trigger"), "grid") as List<object>
                       ?? G5(G5(G5(chess, "skill"), "trigger"), "customRangeGrid") as List<object>
                       ?? new List<object>
                       {
                           KitShared.L(0.0, 1.0), KitShared.L(0.0, 2.0), KitShared.L(0.0, 3.0),
                           KitShared.L(0.0, 4.0), KitShared.L(0.0, 5.0), KitShared.L(0.0, 6.0),
                       };
            double reach = 1;
            foreach (var p in trig)
                if (p is List<object> pair && pair.Count >= 2 && KitShared5.Num(pair[0], 99) == 0)
                    reach = Math.Max(reach, KitShared5.Num(pair[1]));
            double radius = KitShared5.Num(G5(bb, "projectile_range"), 1.5);

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_ulpia_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var list = KitShared5.EnemiesInGrid(battle, unit, KitShared5.SkillGrid(chess, def) ?? unit.rangeGrid);
                            bool Reach(Unit e) => KitShared5.InRange(unit, e);
                            var main = list.FirstOrDefault(e => !Reach(e) && e.blockedBy == null && !e.isFlying)
                                       ?? list.FirstOrDefault(e => e.blockedBy == null && !e.isFlying)
                                       ?? list.FirstOrDefault(e => !e.isFlying);
                            if (main == null) return null;
                            var near = battle.FoesInRadius(main.x, main.y, KitShared5.RING1)
                                .Where(e => !e.isFlying
                                    && !(e.s.flags.TryGetValue("untargetable", out var ut) && ut)
                                    && !(e.s.flags.TryGetValue("sleep", out var sl) && sl))
                                .OrderBy(e => ReferenceEquals(e, main) ? 0 : 1)
                                .ThenBy(e => KitShared5.Dist(e, main))
                                .ThenBy(e => e.spawnSeq)
                                .Take((int)Math.Max(1, KitShared5.Num(G5(bb, "max_target"), 2)))
                                .ToList();
                            double force = KitShared5.Num(G5(bb, "force"), 1);
                            battle.Fx("anchor", M("x", main.x, "y", main.y, "id", (double)unit.id,
                                "fromX", unit.x, "fromY", unit.y, "r", KitShared5.RING1));
                            foreach (var e in near)
                            {
                                battle.PullToFront(e, unit, force);
                                if (e.alive)
                                    battle.DealDamage(unit, e, battle.MakeDamage(M(
                                        "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")), "type", "phys",
                                        "isSkill", true, "tags", KitShared.Tags("skill", "anchorPull"))));
                            }
                            return null;
                        },
                    }),
                    ("skchr_ulpia_2", () => new SkillSpec
                    {
                        kind = "toggle",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                            "hpPct", KitShared5.Num(G5(bb, "max_hp")),
                            "blockCnt", KitShared5.Num(G5(bb, "block_cnt"))),
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod5("hpPct", KitShared5.Num(G5(bb, "max_hp")), "atkPct", KitShared5.Num(G5(bb, "atk"))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        int stop = 0;
                        if (!unit.blocking.Any(e => e.alive && ReferenceEquals(e.blockedBy, unit)))
                        {
                            for (int d = 1; d <= reach; d++)
                            {
                                var cell = Dir.FrontOf(unit.tileR, unit.tileC, unit.dir, d);
                                if (!battle.grid.InRect(cell.r, cell.c) || battle.grid.IsObstacle(cell.r, cell.c)) break;
                                stop = d;
                                if (battle.EnemiesOnTiles(new[] { cell.r * Constants.COLS + cell.c }, unit,
                                        new UnitProfile { canHitFly = true }).Count > 0) break;
                            }
                        }
                        var land = Dir.FrontOf(unit.tileR, unit.tileC, unit.dir, stop);
                        double fromX = unit.x, fromY = unit.y;
                        battle.Fx("anchor", M("x", (double)land.c, "y", (double)land.r, "id", (double)unit.id,
                            "fromX", fromX, "fromY", fromY, "r", radius));
                        foreach (var e in battle.FoesInRadius(land.c, land.r, radius))
                        {
                            battle.DealDamage(unit, e, battle.MakeDamage(M(
                                "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")), "type", "phys",
                                "isSkill", true, "tags", KitShared.Tags("skill", "anchor"))));
                            if (e.alive)
                                battle.ApplyStatus(e, "stun", new StatusOpts
                                {
                                    duration = KitShared5.Num(G5(bb, "stun")), source = unit,
                                });
                        }
                        if (!unit.alive) return null;
                        // 0.4：③【移动】必定执行（#903）；落点是自己脚下 / 没有合法地块时，就地 moveRedeploy（原地重新部署：
                        // 元素量表重置、部署效果再次触发、阻挡释放后重新阻挡），不插标记、也就没有【返回】。
                        if (stop == 0) { battle.MoveRedeploy(unit, unit.tileR, unit.tileC); return null; }
                        var ownBoard = unit.player as PlayerState;
                        bool Ok(int r, int c) => (r != unit.tileR || c != unit.tileC)
                            && battle.grid.InRect(r, c) && battle.OnOwnBoard(ownBoard, r, c)
                            && battle.grid.CanStand(r, c) && !battle.grid.IsObstacle(r, c) && !battle.IsReservedTile(r, c);
                        Cell? dest = null;
                        var d0 = land;
                        var d1 = Dir.FrontOf(unit.tileR, unit.tileC, unit.dir, stop + 1);
                        if (Ok(d0.r, d0.c)) dest = d0;
                        else if (Ok(d1.r, d1.c)) dest = d1;
                        if (dest == null) { battle.MoveRedeploy(unit, unit.tileR, unit.tileC); return null; }
                        int homeR = unit.tileR, homeC = unit.tileC;
                        if (!battle.MoveRedeploy(unit, dest.Value.r, dest.Value.c) || !unit.alive
                            || unit.skill == null || !unit.skill.active) return null;
                        unit.downAtHome = true;
                        var marker = battle.SpawnToken(unit, tokenId, homeR, homeC, M(
                            "untargetable", true,
                            "kit", M("skill", null, "trait", M("noAttack", true))));
                        unit.mem["anchorHome"] = M("r", (double)homeR, "c", (double)homeC, "marker", marker);
                        battle.Fx("teleport", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                            "fromX", fromX, "fromY", fromY));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var h = unit.mem.TryGetValue("anchorHome", out var hv) ? hv as Dictionary<string, object> : null;
                        unit.mem["anchorHome"] = null;
                        if (unit.alive) unit.downAtHome = false;
                        if (h == null) return null;
                        var marker = G5(h, "marker") as Unit;
                        if (marker != null && marker.alive) battle.Retreat(marker, "expired", true);
                        if (unit.alive && unit.deployed)
                        {
                            double fromX = unit.x, fromY = unit.y;
                            int r = (int)KitShared5.Num(G5(h, "r")), c = (int)KitShared5.Num(G5(h, "c"));
                            if (battle.MoveRedeploy(unit, r, c, true))
                                battle.Fx("teleport", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                                    "fromX", fromX, "fromY", fromY));
                        }
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.target, unit) || !KitShared5.On(unit) || unit.hp <= 0) return;
                            if (!(c.amount > 0) || c.type == "element" || Damage.IsHpLoss(c.dmg)) return;
                            double v = (unit.hpRatio < KitShared5.Num(G5(t0, "hp_ratio"), 0.5)
                                    ? KitShared5.Num(G5(t0, "value2"))
                                    : KitShared5.Num(G5(t0, "value1")))
                                * (unit.skill != null && unit.skill.active ? t0Scale : 1);
                            if (v > 0) battle.Heal(unit, unit, v, new HealOpts { self = true });
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var killer = G5(c, "killer") as Unit;
                            var victim = G5(c, "victim") as Unit;
                            bool hunterKill = KitShared5.Num(G5(t1, "add_block_cnt_stack_cnt")) > 0
                                && KitShared5.IsOp(killer) && KitShared5.IsAbyssal(killer);
                            if ((!ReferenceEquals(killer, unit) && !hunterKill) || victim == null
                                || victim.side != "enemy" || !KitShared5.On(unit)) return;
                            battle.AddBuff(unit, M("key", "ulpia:blood", "refresh", "stack",
                                "maxStacks", Math.Max(1, KitShared5.Num(G5(t1, "max_stack_cnt"), 9)),
                                "mods", Mod5("hpFlat", KitShared5.Num(G5(t1, "max_hp")),
                                    "atkFlat", KitShared5.Num(G5(t1, "atk")))));
                            double threshold = KitShared5.Num(G5(t1, "add_block_cnt_stack_cnt"));
                            var blood = unit.FindBuff("ulpia:blood");
                            if (threshold > 0 && blood != null && blood.stacks >= threshold)
                                battle.AddBuff(unit, M("key", "ulpia:bloodBlock",
                                    "mods", M("blockCnt", KitShared5.Num(G5(t1, "block_cnt"))),
                                    "tags", KitShared.Tags("talent")));
                            var share = Mod5("hpFlat", KitShared5.Num(G5(t1, "ulpia_t_1[abyssal].max_hp")),
                                "atkFlat", KitShared5.Num(G5(t1, "ulpia_t_1[abyssal].atk")));
                            if (share.Count == 0) return;
                            foreach (var a in battle.Allies())
                                if (!ReferenceEquals(a, unit) && KitShared5.IsOp(a) && KitShared5.IsAbyssal(a))
                                    battle.AddBuff(a, M("key", "ulpia:bloodShare", "refresh", "stack",
                                        "maxStacks", Math.Max(1, KitShared5.Num(G5(t1, "ulpia_t_1[abyssal].max_stack_cnt"), 9)),
                                        "mods", share));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double blockedScale = KitShared5.Num(G5(tb, "damage_scale"), 1);
                    if (blockedScale != 1)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.target != null && c.target.side == "enemy"
                                && c.target.blockedBy != null && c.dmg != null)
                                c.dmg.mul *= blockedScale;
                        }, 0, unit);
                    if (KitShared5.Num(G5(tb, "heal_scale")) > 0)
                        KitShared5.PermBuff(battle, unit, "ulpia:module",
                            M("healingTakenMul", KitShared5.Num(G5(tb, "heal_scale"))));
                }));
        }

        // =============================================================================================================
        // 5_06 隐德来希
        static Dictionary<string, object> Etlchi(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double CANDLE_MIN_ATK = 0.35;
            const string CANDLE_KEY = "enemy_5601_entlec";
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            double hpScale = KitShared5.Num(G5(bb, "attack@max_hp_scale"), 0.6);
            double defScale = KitShared5.Num(G5(bb, "attack@def_scale"), 1);
            double resScale = KitShared5.Num(G5(bb, "attack@magic_resistance_scale"), 1);
            double nCandles = Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 3));
            string candleKey = (G5(O5(KitShared5.TalentRec(chess, 2), "bbStr"), "take_extra_enemy_key") as string)
                               ?? CANDLE_KEY;
            int AroundN(Battle battle, Unit a) => battle.FoesInRadius(a.x, a.y, KitShared5.RING1).Count;

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_etlchi_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        attack = M("atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1), "hits", 2.0),
                    }),
                    ("skchr_etlchi_2", () => new SkillSpec
                    {
                        kind = "duration",
                        attack = M("noAttack", true),
                        onStart = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            var other = battle.AlliesFor(unit)
                                .Where(a => !ReferenceEquals(a, unit) && a.ground && a.hp > 0)
                                .OrderByDescending(a => AroundN(battle, a))
                                .ThenBy(a => KitShared5.Dist(a, unit))
                                .ThenBy(a => a.id)
                                .FirstOrDefault();
                            unit.mem["sickles"] = other != null ? new List<Unit> { unit, other } : new List<Unit> { unit };
                            unit.mem["sickleAcc"] = 0.0;
                            foreach (var a in (List<Unit>)unit.mem["sickles"])
                                battle.Fx("aoe", M("x", a.x, "y", a.y, "id", (double)unit.id,
                                    "r", KitShared5.RING1, "skill", "etlchiSickle"));
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            double iv = Math.Max(0.1, KitShared5.Num(G5(bb, "interval"), 0.5));
                            double acc = KitShared5.Num(unit.mem.TryGetValue("sickleAcc", out var av) ? av : null) + ctx.dt;
                            unit.mem["sickleAcc"] = acc;
                            int guard = 0;
                            while (KitShared5.Num(unit.mem["sickleAcc"]) >= iv - 1e-9 && guard++ < KitShared.STEP_PER_TICK)
                            {
                                unit.mem["sickleAcc"] = KitShared5.Num(unit.mem["sickleAcc"]) - iv;
                                var sickles = unit.mem.TryGetValue("sickles", out var sv) ? sv as List<Unit> : null;
                                if (sickles == null) continue;
                                foreach (var a in sickles)
                                {
                                    if (!a.alive || !a.deployed) continue;
                                    bool air = a.s.flags.TryGetValue("liftoff", out var lf) && lf;
                                    foreach (var e in battle.FoesInRadius(a.x, a.y, KitShared5.RING1))
                                    {
                                        if (e.isFlying && !air) continue;
                                        battle.DealDamage(unit, e, battle.MakeDamage(M(
                                            "amount", unit.s.atk * KitShared5.Num(G5(bb, "atk_scale")), "type", "phys",
                                            "isSkill", true, "tags", KitShared.Tags("skill", "bloodSickle"))));
                                    }
                                }
                            }
                            return null;
                        },
                        onEnd = ctx =>
                        {
                            ctx.unit.mem["sickles"] = null;
                            return null;
                        },
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var candles = new List<Unit>();
                        unit.mem["candles"] = candles;
                        var picks = battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = false })
                            .Where(e => !e.isFlying
                                && !(e.mem.TryGetValue("candleOwner", out var co) && co != null)
                                && !e.isBoss)
                            .OrderByDescending(e => e.hp).ThenBy(e => e.spawnSeq)
                            .Take((int)nCandles).ToList();
                        foreach (var e in picks)
                        {
                            int r = (int)Math.Floor(e.y + 0.5), c = (int)Math.Floor(e.x + 0.5);
                            var cdef = M(
                                "name", "心烛", "rank", "NORMAL", "applyWay", "NONE", "motion", "WALK",
                                "notCountInTotal", true, "lifePointReduce", 0.0,
                                "stats", M("maxHp", Math.Max(1, e.hp * hpScale), "atk", 0.0,
                                    "def", e.s.def * defScale, "magicResistance", e.s.res * resScale,
                                    "moveSpeed", 0.0,
                                    "massLevel", KitShared5.Num(e.@base.TryGetValue("massLevel", out var ml) ? ml : null, 1)));
                            var cd = battle.SpawnEnemy(candleKey, M(
                                "def", cdef,
                                "pos", KitShared.L(e.y, e.x),
                                "route", M("motion", "WALK", "start", KitShared.L((double)r, (double)c),
                                    "end", KitShared.L((double)r, (double)c), "checkpoints", new List<object>()),
                                "countInTotal", false, "ownerPlayerId", e.ownerId));
                            if (cd == null) continue;
                            cd.name = "心烛";
                            cd.@base["maxHp"] = Math.Max(1, e.hp * hpScale);
                            cd.@base["atk"] = 0;
                            cd.@base["def"] = e.s.def * defScale;
                            cd.@base["res"] = e.s.res * resScale;
                            cd.@base["moveSpeed"] = 0;
                            cd.profile = cd.profile != null ? cd.profile.Clone() : new UnitProfile();
                            cd.profile.noAttack = true;
                            cd.MarkDirty();
                            cd.hp = cd.s.maxHp;
                            cd.mem["candleOwner"] = unit;
                            cd.mem["candleOf"] = e;
                            cd.mem["noLeak"] = true;
                            battle.AddBuff(cd, M("key", "etlchi:candle",
                                "flags", M("unblockable", true, "noMove", true)));
                            candles.Add(cd);
                            battle.Fx("candle", M("x", cd.x, "y", cd.y, "id", (double)cd.id, "of", (double)e.id));
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var candles = unit.mem.TryGetValue("candles", out var cv) ? cv as List<Unit> : null;
                        if (candles != null)
                            foreach (var cd in candles)
                                if (cd.alive) battle.Kill(cd, null);
                        unit.mem["candles"] = new List<Unit>();
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double steal = KitShared5.Num(G5(t0, "attack@steal_hp"));
                        double cap = KitShared5.Num(G5(t0, "attack@steal_hp_max"));
                        double dot = KitShared5.Num(G5(t0, "magic_value"));
                        double dotDur = KitShared5.Num(G5(t0, "dot_duration"), 5);
                        double iv = KitShared5.Num(G5(t0, "interval"), 1);
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["stolen"] = 0.0;
                        }, 0, unit);
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || c.dmg == null || !c.dmg.isAttack || c.type == "element") return;
                            var e = c.target;
                            if (e == null || e.side != "enemy" || !e.alive
                                || (e.mem.TryGetValue("candleOwner", out var co) && co != null)
                                || !KitShared5.On(unit)) return;
                            if (dot > 0)
                                battle.AddBuff(e, M("key", "etlchi:dot:" + unit.id, "duration", dotDur,
                                    "interval", iv, "refresh", "extend",
                                    "onTick", (BuffHook)((buff, b, x) =>
                                    {
                                        var bb2 = (Battle)b;
                                        bb2.DealDamage(unit, x, bb2.MakeDamage(M(
                                            "amount", dot, "type", "arts", "tags", KitShared.Tags("talent", "dot"))));
                                    })));
                            double stolen = KitShared5.Num(unit.mem.TryGetValue("stolen", out var sv) ? sv : null);
                            double n = Math.Min(steal, Math.Min(cap - stolen, Math.Floor(e.s.maxHp - 1)));
                            if (n > 0 && e.bossPool == null)
                            {
                                unit.mem["stolen"] = stolen + n;
                                string key = "etlchi:steal:" + unit.id;
                                var stolenBuff = e.FindBuff(key);
                                double lost = KitShared5.Num(G5(stolenBuff != null ? stolenBuff.data : null, "total")) + n;
                                double hp0 = e.hp;
                                battle.AddBuff(e, M("key", key, "mods", M("hpFlat", -lost), "data", M("total", lost)));
                                if (e.alive) e.hp = Math.Min(hp0, e.s.maxHp);
                                battle.AddBuff(unit, M("key", "etlchi:gain",
                                    "mods", M("hpFlat", KitShared5.Num(unit.mem["stolen"]))));
                            }
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["reborn"] = false;
                        }, 0, unit);
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.target, unit) || (unit.mem.TryGetValue("reborn", out var rb) && Json.Truthy(rb)))
                                return;
                            if (!KitShared5.On(unit) || unit.hp <= 0) return;
                            if (!(unit.hpRatio < KitShared5.Num(G5(t1, "hp_ratio")))) return;
                            unit.mem["reborn"] = true;
                            battle.Heal(unit, unit, unit.s.maxHp * KitShared5.Num(G5(t1, "etlchi_t_2[heal].hp_ratio")),
                                new HealOpts { self = true });
                            double dr = KitShared5.Num(G5(t1, "damage_resistance"));
                            if (dr > 0)
                                battle.AddBuff(unit, M("key", "etlchi:reborn",
                                    "mods", M("physTakenMul", 1 - dr)));
                            KitShared3.FxAt(battle, "reborn", unit);
                        }, 0, unit);
                    })),
                "trait", M("selfHealFilter", (Func<DamageInfo, bool>)(d => Damage.DamageAttackType(d) != "BUFF")),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    bool Mine(Unit e) => e != null && e.mem.TryGetValue("candleOwner", out var co) && ReferenceEquals(co, unit);
                    battle.On("elementHit", (ctx, _) =>
                    {
                        var c = (ElementHitCtx)ctx;
                        if (Mine(c.target) && !ReferenceEquals(c.source, unit) && c.dmg != null) c.dmg.cancel = true;
                    }, 0, unit);
                    battle.On("beforeStatus", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (Mine(G5(c, "target") as Unit) && !ReferenceEquals(G5(c, "source"), unit))
                            c["cancel"] = true;
                    }, 0, unit);
                    battle.On("hit", (ctx, _) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!Mine(c.target)) return;
                        if (!ReferenceEquals(c.source, unit)) { c.dmg.cancel = true; return; }
                        if (c.dmg.type != "phys" && c.dmg.type != "arts") return;
                        var ss = unit.s;
                        double mit = Damage.MitigateIgn(c.dmg.amount, c.dmg.type, c.target.s,
                            c.dmg.defIgnorePct + ss.defIgnorePct, c.dmg.defIgnoreFlat + ss.defIgnoreFlat,
                            c.dmg.resIgnorePct + ss.resIgnorePct, c.dmg.resIgnoreFlat + ss.resIgnoreFlat, 0);
                        double floor = ss.atk * CANDLE_MIN_ATK;
                        if (mit < floor)
                        {
                            c.dmg.type = "true";
                            c.dmg.amount = floor;
                            c.dmg.canDodge = false;
                        }
                    }, -20, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!Mine(c.target) || !(c.amount > 0) || c.type == "element") return;
                        var o = c.target.mem.TryGetValue("candleOf", out var of) ? of as Unit : null;
                        if (o != null && o.alive) battle.LoseHp(o, c.amount, new LoseHpOpts { source = unit });
                    }, 0, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var dead = G5(c, "unit") as Unit;
                        if (dead == null || dead.side != "enemy"
                            || (dead.mem.TryGetValue("candleOwner", out var co) && co != null)) return;
                        var candles = unit.mem.TryGetValue("candles", out var cv) ? cv as List<Unit> : null;
                        if (candles == null) return;
                        foreach (var cd in candles)
                            if (cd.alive && ReferenceEquals(G5(cd.mem, "candleOf"), dead)) battle.Kill(cd, null);
                    }, 0, unit);
                    battle.On("beforeAttack", (ctx, _) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (ReferenceEquals(c.attacker, unit) || c.attacker == null || c.attacker.side != "ally") return;
                        var candles = unit.mem.TryGetValue("candles", out var cv) ? cv as List<Unit> : null;
                        if (candles == null || candles.Count == 0) return;
                        if (!c.targets.Any(Mine)) return;
                        var outp = new List<Unit>();
                        foreach (var t in c.targets)
                        {
                            if (!Mine(t))
                            {
                                if (!outp.Contains(t)) outp.Add(t);
                                continue;
                            }
                            var o = t.mem.TryGetValue("candleOf", out var of) ? of as Unit : null;
                            if (o != null && o.alive && !outp.Contains(o) && !c.targets.Contains(o)) outp.Add(o);
                        }
                        c.targets = outp;
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 5_07 史尔特尔
        static Dictionary<string, object> Surtr(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            string sid = SID5(chess, def);
            double iv = Math.Max(0.05, KitShared5.Num(G5(bb, "interval"), 0.2));
            double peak = KitShared5.Num(G5(bb, "hp_ratio"));
            double ramp = Math.Max(0.1, KitShared5.Num(G5(bb, "duration"), 60));
            double maxHp = KitShared5.Num(G5(bb, "max_hp"));
            var modsHp = Math.Abs(maxHp) > 5
                ? Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "hpFlat", maxHp)
                : Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "hpPct", maxHp);
            var rangeExtend = (double)(int)Math.Floor(KitShared5.Num(G5(bb, "ability_range_forward_extend")) + 0.5);
            object maxTarget = KitShared5.Num(G5(bb, "attack@max_target"));
            return M(
                "skills", KitShared5.Skills(
                    ("skchr_surtr_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        attack = M(
                            "atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1),
                            "onHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                var target = hc.target;
                                var unit = hc.unit;
                                if (target != null && target.side == "enemy" && !target.alive && unit.skill != null)
                                    unit.skill.GainSp(unit.skill.spCost, "skill");
                                return null;
                            })),
                    }),
                    ("skchr_surtr_2", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                        targeting = new TargetingSpec { rangeExtend = rangeExtend, maxTargets = maxTarget },
                    })),
                "skill", new SkillSpec
                {
                    kind = "toggle",
                    mods = modsHp,
                    targeting = new TargetingSpec { rangeExtend = rangeExtend, maxTargets = maxTarget },
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["twilightT"] = 0.0;
                        unit.mem["twilightAcc"] = 0.0;
                        battle.Heal(unit, unit, unit.s.maxHp, new HealOpts { self = true, ignoreHealFree = true });
                        battle.Fx("aoe", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "r", 1.0, "skill", "surtr"));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        if (!(peak > 0)) return null;
                        var unit = ctx.unit;
                        unit.mem["twilightT"] = KitShared5.Num(unit.mem["twilightT"]) + ctx.dt;
                        unit.mem["twilightAcc"] = KitShared5.Num(unit.mem["twilightAcc"]) + ctx.dt;
                        int guard = 0;
                        while (KitShared5.Num(unit.mem["twilightAcc"]) >= iv && unit.alive && guard++ < KitShared.STEP_PER_TICK)
                        {
                            unit.mem["twilightAcc"] = KitShared5.Num(unit.mem["twilightAcc"]) - iv;
                            double rate = peak * Math.Min(1, KitShared5.Num(unit.mem["twilightT"]) / ramp);
                            if (rate > 0)
                                ((Battle)ctx.battle).LoseHp(unit, unit.s.maxHp * rate * iv,
                                    new LoseHpOpts { source = unit, silent = true });
                        }
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                        KitShared5.PermBuff(battle, unit, "surtr:magma",
                            M("resIgnoreFlat", KitShared5.Num(G5(t0, "magic_resist_penetrate_fixed"))))),
                    Talent((battle, unit) =>
                    {
                        double wait = KitShared5.Num(G5(t1, "surtr_t_2[withdraw].interval"), 8);
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["ember"] = false;
                        }, 0, unit);
                        battle.On("fatal", (ctx, _) =>
                        {
                            var c = (FatalCtx)ctx;
                            if (!ReferenceEquals(c.unit, unit) || c.prevented) return;
                            c.prevented = true;
                            if (unit.mem.TryGetValue("ember", out var em) && Json.Truthy(em)) return;
                            unit.mem["ember"] = true;
                            int dep = unit.deploySeq;
                            battle.AddBuff(unit, M("key", "surtr:ember", "status", "healFree",
                                "flags", M("noHeal", true, "healFree", true)));
                            KitShared3.FxAt(battle, "ember", unit);
                            battle.After(wait, (b, __) =>
                            {
                                if (unit.alive && unit.deploySeq == dep) b.Retreat(unit, "retreat", false, true);
                            }, unit);
                        }, -60, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double aspd = KitShared5.Num(G5(tb, "attack_speed"));
                    if (aspd != 0)
                        KitShared5.WhileOn(battle, unit, 0.2, () =>
                        {
                            if (unit.blocking.Count == 0)
                                battle.AddBuff(unit, M("key", "surtr:module", "duration", 0.3, "mods", M("aspd", aspd)));
                            else battle.RemoveBuff(unit, "surtr:module");
                        });
                    double fragile = KitShared5.Num(G5(tb, "damage_scale"), 1) - 1;
                    if (fragile > 0)
                        KitShared5.WhileOn(battle, unit, 0.2, () =>
                        {
                            foreach (var e in unit.blocking)
                                if (e.alive)
                                    battle.ApplyStatus(e, "artsFragile", new StatusOpts
                                    {
                                        duration = 0.3, value = fragile, source = unit,
                                    });
                        });
                    if (sid == "skchr_surtr_2")
                    {
                        double solo = KitShared5.Num(G5(bb, "attack@surtr_s_2[critical].atk_scale"), 1);
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit)) return;
                            unit.mem["surtrSolo"] = unit.skill != null && unit.skill.active
                                && c.targets.Count(t => t != null && t.alive) == 1;
                        }, -100, unit);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit)
                                && unit.mem.TryGetValue("surtrSolo", out var ss) && Json.Truthy(ss)
                                && unit.skill != null && unit.skill.active
                                && c.dmg != null && c.dmg.isAttack && !c.dmg.isSplash)
                                c.dmg.amount *= solo;
                        }, 0, unit);
                    }
                }));
        }

        // =============================================================================================================
        // 5_08 号角
        static Dictionary<string, object> Horn(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double HORN_S2_OVERLOAD_AT = 0.5;
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            var tm = TBB5(chess, -1);
            string sid = SID5(chess, def);
            double s2Ammo = Math.Max(1, KitShared5.Num(G5(bb, "attack@s2.trigger_time"), 10));
            double total = Math.Max(0.1, KitShared5.Num(G5(G5(def, "skill"), "duration"),
                KitShared5.Num(G5(G5(chess, "skill"), "duration"), 24)));
            double ovAtk = KitShared5.Num(G5(bb, "horn_s_3[overload_start].atk"), KitShared5.Num(G5(bb, "atk")));
            double ovIv = Math.Max(0.05, KitShared5.Num(G5(bb, "horn_s_3[overload_start].interval"), 0.2));
            double ovPeak = KitShared5.Num(G5(bb, "horn_s_3[overload_start].hp_ratio"));
            double ovRamp = Math.Max(0.1, Math.Min(total,
                KitShared5.Num(G5(bb, "horn_s_3[overload_start].damage_duration"), total / 2)));
            double mainDur = total - ovRamp;
            double blockedMul = KitShared5.Num(G5(tb, "atk_scale"));
            object flat = blockedMul > 1
                ? M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => t != null && t.blockedBy != null ? blockedMul : 1))
                : null;
            return M(
                "skills", KitShared5.Skills(
                    ("skchr_horn_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        attack = M(
                            "atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1),
                            "onHit", (Func<SkillHitCtx, object>)(hc =>
                            {
                                var b = hc.battle as Battle;
                                var unit = hc.unit;
                                if (b == null || !(unit.mem.TryGetValue("hornFlare", out var hf) && Json.Truthy(hf))) return null;
                                unit.mem["hornFlare"] = false;
                                var flares = unit.mem.TryGetValue("flares", out var fv) ? fv as List<object> : null;
                                if (flares == null) { flares = new List<object>(); unit.mem["flares"] = flares; }
                                flares.Add(M("x", hc.x, "y", hc.y,
                                    "until", b.time + KitShared5.Num(G5(bb, "projectile_delay_time"), 6)));
                                b.Fx("zone", M("x", hc.x, "y", hc.y, "id", (double)unit.id,
                                    "r", KitShared5.Num(G5(bb, "projectile_range"), 1.7),
                                    "duration", KitShared5.Num(G5(bb, "projectile_delay_time"), 6)));
                                return null;
                            })),
                    }),
                    ("skchr_horn_2", () => new SkillSpec
                    {
                        kind = "ammo",
                        ammo = s2Ammo,
                        attack = M("atkScale", KitShared5.Num(G5(bb, "attack@s2.atk_scale"), 1),
                            "fortressMeleeSplash", true),
                        onStart = ctx => { ctx.unit.mem["hornS2Over"] = false; return null; },
                        onEnd = ctx => { ctx.unit.mem["hornS2Over"] = false; return null; },
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    duration = total,
                    mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                        "batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["hornT"] = 0.0;
                        ctx.unit.mem["hornAcc"] = 0.0;
                        ctx.unit.mem["overload"] = false;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["hornT"] = KitShared5.Num(unit.mem["hornT"]) + ctx.dt;
                        bool over = unit.mem.TryGetValue("overload", out var ov) && Json.Truthy(ov);
                        if (!over && KitShared5.Num(unit.mem["hornT"]) >= mainDur - 1e-9)
                        {
                            over = true;
                            unit.mem["overload"] = true;
                            double delta = ovAtk - KitShared5.Num(G5(bb, "atk"));
                            battle.AddBuff(unit, M("key", "horn:overload", "visible", true,
                                "mods", Mod5("atkPct", delta)));
                            KitShared3.FxAt(battle, "overload", unit);
                        }
                        if (!over || !(ovPeak > 0)) return null;
                        unit.mem["hornAcc"] = KitShared5.Num(unit.mem["hornAcc"]) + ctx.dt;
                        int guard = 0;
                        while (KitShared5.Num(unit.mem["hornAcc"]) >= ovIv && unit.alive && guard++ < KitShared.STEP_PER_TICK)
                        {
                            unit.mem["hornAcc"] = KitShared5.Num(unit.mem["hornAcc"]) - ovIv;
                            double rate = ovPeak * Math.Min(1,
                                (KitShared5.Num(unit.mem["hornT"]) - mainDur) / ovRamp);
                            if (rate > 0)
                                battle.LoseHp(unit, unit.s.maxHp * rate * ovIv,
                                    new LoseHpOpts { source = unit, silent = true });
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        ctx.unit.mem["overload"] = false;
                        ((Battle)ctx.battle).RemoveBuff(ctx.unit, "horn:overload");
                        return null;
                    },
                },
                "trait", flat,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double atk = KitShared5.Num(G5(t0, "atk"));
                        if (atk == 0) return;
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            foreach (var a in battle.Allies())
                                if (KitShared5.IsOp(a) && (G5(a.def, "profession") as string) == "TANK")
                                    battle.AddBuff(a, M("key", "horn:fortress", "duration", KitShared5.AURA_DUR,
                                        "mods", M("atkPct", atk)));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["bloodBattle"] = false;
                        }, 0, unit);
                        battle.On("fatal", (ctx, _) =>
                        {
                            var c = (FatalCtx)ctx;
                            if (!ReferenceEquals(c.unit, unit) || c.prevented
                                || (unit.mem.TryGetValue("bloodBattle", out var bbv) && Json.Truthy(bbv))) return;
                            c.prevented = true;
                            unit.mem["bloodBattle"] = true;
                            battle.AddBuff(unit, M("key", "horn:bloodBattle", "visible", true,
                                "mods", Mod5("hpMul", 1 - KitShared5.Num(G5(t1, "max_hp")),
                                    "aspd", KitShared5.Num(G5(t1, "attack_speed")),
                                    "defPct", KitShared5.Num(G5(t1, "def")))));
                            unit.hp = Math.Max(1, unit.hp);
                            battle.Heal(unit, unit, unit.s.maxHp * KitShared5.Num(G5(t1, "hp_ratio"), 1),
                                new HealOpts { self = true });
                            KitShared3.FxAt(battle, "bloodBattle", unit);
                        }, -40, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double aspd = KitShared5.Num(G5(tm, "attack_speed"));
                    if (aspd != 0)
                        KitShared5.WhileOn(battle, unit, 0.2, () =>
                        {
                            if (unit.blocking.Count == 0)
                                battle.AddBuff(unit, M("key", "horn:moduleY", "duration", 0.3, "mods", M("aspd", aspd)));
                        });
                    if (sid == "skchr_horn_1")
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.pending || c.profile == null) return;
                            bool flare = !c.profile._fortressMelee;
                            unit.mem["hornFlare"] = flare;
                            if (flare)
                                c.profile.splashRadius = Math.Max(KitShared5.Num(c.profile.splashRadius, 0),
                                    KitShared5.Num(G5(bb, "projectile_range"), 1.7));
                        }, -100, unit);
                        battle.Every(KitShared5.AURA_IV, (b, __) =>
                        {
                            var fl = unit.mem.TryGetValue("flares", out var fv) ? fv as List<object> : null;
                            if (fl == null || fl.Count == 0) return;
                            fl.RemoveAll(f => !(KitShared5.Num(G5(f, "until")) > b.time + 1e-9));
                            double r = KitShared5.Num(G5(bb, "projectile_range"), 1.7);
                            foreach (var f in fl)
                                foreach (var e in b.enemies)
                                    if (e.alive && !e.hidden
                                        && Body.BodyInRadius((IBodyUnit)e, KitShared5.Num(G5(f, "x")), KitShared5.Num(G5(f, "y")), r))
                                        b.ApplyStatus(e, "reveal", new StatusOpts { duration = KitShared5.AURA_DUR, source = unit });
                        }, unit);
                    }
                    if (sid == "skchr_horn_2")
                    {
                        double magic = KitShared5.Num(G5(bb, "attack@s2.magic_atk_scale"));
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active || c.profile == null) return;
                            double shot = s2Ammo - KitShared5.Num(unit.skill.ammoLeft) + 1;
                            bool over = shot > s2Ammo * HORN_S2_OVERLOAD_AT + 1e-9;
                            if (over && !(unit.mem.TryGetValue("hornS2Over", out var ho) && Json.Truthy(ho)))
                                KitShared3.FxAt(battle, "overload", unit);
                            unit.mem["hornS2Over"] = over;
                            if (!over || !(magic > 0)) return;
                            var prev = c.profile.onEachHit;
                            c.profile.onEachHit = (b, u, victim, hc) =>
                            {
                                prev?.Invoke(b, u, victim, hc);
                                if (victim != null && victim.alive && victim.side == "enemy")
                                    b.DealDamage(unit, victim, Damage.MakeDamageInfo(M(
                                        "amount", unit.s.atk * magic, "type", "arts", "isSkill", true,
                                        "isSplash", true, "tags", KitShared.Tags("skill", "hornOverload"))));
                                return null;
                            };
                        }, -100, unit);
                    }
                }));
        }

        // =============================================================================================================
        // 5_09 魔王（隐藏）
        static Dictionary<string, object> Cetsyr5(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double MOTE_HIT_RADIUS = 0.4;
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            var tm = TBB5(chess, -1);
            double baseRatio = KitShared5.Num(G5(tb, "attack@atk_to_hp_recovery_ratio"), 0.1);
            double skillRatio = KitShared5.Num(G5(bb, "attack@atk_to_hp_recovery_ratio"), baseRatio);
            double inspire = KitShared5.Num(G5(bb, "max_hp"));
            double shareIv = Math.Max(0.1, KitShared5.Num(G5(bb, "attack@cetsyr_s_3[cal_hp_ratio].interval"), 2));

            void InspireAll(Battle battle, Unit unit)
            {
                if (!(inspire > 0)) return;
                double hp = unit.s.maxHp * inspire;
                foreach (var a in battle.AlliesInGrid(unit))
                    if (!ReferenceEquals(a, unit))
                        battle.AddBuff(a, M("key", "cetsyr:inspire", "duration", KitShared5.AURA_DUR,
                            "visible", true, "status", "inspire", "mods", M("hpFlat", hp), "data", M("src", unit)));
            }

            return M(
                "skill", new SkillSpec
                {
                    kind = "duration",
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (unit.profile != null) unit.profile.auraRatio = skillRatio;
                        unit.mem["shareAcc"] = 0.0;
                        unit.mem["inspireAcc"] = 0.0;
                        InspireAll(battle, unit);
                        battle.Fx("healAoe", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "r", 2.5));
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["inspireAcc"] = KitShared5.Num(unit.mem["inspireAcc"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["inspireAcc"]) >= KitShared5.AURA_IV)
                        {
                            unit.mem["inspireAcc"] = 0.0;
                            InspireAll(battle, unit);
                        }
                        unit.mem["shareAcc"] = KitShared5.Num(unit.mem["shareAcc"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["shareAcc"]) < shareIv - 1e-9) return null;
                        unit.mem["shareAcc"] = KitShared5.Num(unit.mem["shareAcc"]) - shareIv;
                        var group = battle.AlliesInGrid(unit).Where(a => a.alive && a.kind != "device").ToList();
                        double hp = 0, max = 0;
                        foreach (var a in group) { hp += a.hp; max += a.s.maxHp; }
                        if (!(max > 0) || group.Count < 2) return null;
                        double ratio = hp / max;
                        foreach (var a in group) a.hp = Math.Max(1, Math.Min(a.s.maxHp, a.s.maxHp * ratio));
                        battle.Fx("hpShare", M("x", unit.x, "y", unit.y, "id", (double)unit.id,
                            "ratio", Math.Round(ratio * 1000) / 1000));
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (unit.profile != null) unit.profile.auraRatio = baseRatio;
                        foreach (var a in battle.allyUnits)
                        {
                            var b = a.FindBuff("cetsyr:inspire");
                            if (b != null && ReferenceEquals(G5(b.data, "src"), unit)) battle.RemoveBuff(a, b);
                        }
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        int cnt = (int)Math.Max(0, Math.Floor(KitShared5.Num(G5(t0, "cnt"), 3)));
                        double orbit = KitShared5.Num(G5(t0, "range_radius"), 1.15);
                        double spd = KitShared5.Num(G5(t0, "dynamic_spd"), 30) * Math.PI / 180;
                        double cd = KitShared5.Num(G5(t0, "cooldown"), 6);
                        double dur = KitShared5.Num(G5(t0, "talent_duration"), 6);
                        double mul = KitShared5.Num(G5(t0, "attack@trait_mul"), 1.5);
                        var motes = new double[cnt];
                        double reach = orbit + MOTE_HIT_RADIUS + 0.01;
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) Array.Clear(motes, 0, motes.Length);
                        }, 0, unit);
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            if (cnt == 0) return;
                            bool keep = unit.skill != null && unit.skill.active;
                            var cands = battle.AlliesInRadius(unit.x, unit.y, reach, null)
                                .Where(a => !ReferenceEquals(a, unit) && KitShared5.IsOp(a) && a.FindBuff("cetsyr:mote") == null)
                                .ToList();
                            if (cands.Count == 0) return;
                            double t = battle.time - KitShared5.Num(unit.deployedAt);
                            var fwd = unit.fwd;
                            var lat = Dir.RotateOffset(1, 0, unit.dir);
                            for (int k = 0; k < cnt; k++)
                            {
                                if (motes[k] > battle.time + 1e-9) continue;
                                double ang = spd * t + 2 * Math.PI * k / cnt;
                                double mx = unit.x + orbit * (fwd.c * DetMath.Cos(ang) + lat.c * DetMath.Sin(ang));
                                double my = unit.y + orbit * (fwd.r * DetMath.Cos(ang) + lat.r * DetMath.Sin(ang));
                                Unit hit = null;
                                double hd = double.PositiveInfinity;
                                foreach (var a in cands)
                                {
                                    if (a.FindBuff("cetsyr:mote") != null) continue;
                                    double d = DetMath.Hypot(a.x - mx, a.y - my);
                                    if (d <= MOTE_HIT_RADIUS + 1e-9 && d < hd) { hd = d; hit = a; }
                                }
                                if (hit == null) continue;
                                battle.AddBuff(hit, M("key", "cetsyr:mote", "duration", dur, "visible", true,
                                    "data", M("src", unit, "mul", mul)));
                                if (!keep) motes[k] = battle.time + cd;
                                battle.Fx("mote", M("x", hit.x, "y", hit.y, "id", (double)hit.id));
                            }
                        });
                        battle.On("bardRegen", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "unit"), unit)) return;
                            var target = G5(c, "target") as Unit;
                            var b = target != null ? target.FindBuff("cetsyr:mote") : null;
                            if (b != null) c["value"] = KitShared5.Num(G5(c, "value")) * KitShared5.Num(G5(b.data, "mul"), 1);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double dr = KitShared5.Num(G5(t1, "damage_resistance"));
                        if (!(dr > 0)) return;
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (c.target == null || c.target.side != "ally" || c.source == null || c.source.side != "enemy") return;
                            var tags = LA5(c.source.def, "tags");
                            if (tags == null || !tags.Contains("sarkaz")) return;
                            if (!ReferenceEquals(KitShared5.LeaderOf(battle, unit), unit)) return;
                            if (c.dmg != null) c.dmg.mul *= 1 - dr;
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double atk = KitShared5.Num(G5(tm, "atk"));
                    double need = KitShared5.Num(G5(tm, "cnt"), 2);
                    if (!Json.Truthy(G5(chess, "isGolden")) || atk == 0) return;
                    KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                    {
                        var keys = new HashSet<int>(unit.baseRangeKeys ?? unit.rangeKeys ?? new List<int>());
                        int n = 0;
                        foreach (var a in battle.Allies())
                            if (!ReferenceEquals(a, unit) && KitShared5.IsOp(a)
                                && keys.Contains(a.tileR * Constants.COLS + a.tileC)) n++;
                        if (n >= need)
                            battle.AddBuff(unit, M("key", "cetsyr:module", "duration", KitShared5.AURA_DUR,
                                "mods", M("atkPct", atk)));
                    });
                }));
        }

        // =============================================================================================================
        // 5_10 铃兰
        static Dictionary<string, object> Lisa5(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tm = TBB5(chess, -1);
            double boost = KitShared5.Num(G5(bb, "scale_delta_to_one"), 1);
            double healRatio = KitShared5.Num(G5(bb, "attack@atk_to_hp_recovery_ratio"));
            double fragile = KitShared5.Num(G5(t1, "damage_scale"), 1) - 1;
            string FoxKey(Unit u) => "lisa:fox:" + u.id;
            return M(
                "skills", KitShared5.Skills(
                    ("skchr_lisa_1", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                    }),
                    ("skchr_lisa_2", () => new SkillSpec
                    {
                        kind = "toggle",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk"))),
                        targeting = new TargetingSpec { maxTargets = Math.Max(1, KitShared5.Num(G5(bb, "attack@max_target"), 2)) },
                    })),
                "skill", new SkillSpec
                {
                    kind = "duration",
                    targeting = KitShared5.SkillGrid(chess, def) != null
                        ? new TargetingSpec { rangeGrid = KitShared5.SkillGrid(chess, def) } : null,
                    attack = M("noAttack", true),
                    onStart = ctx =>
                    {
                        ctx.unit.mem["foxSlow"] = KitShared5.AURA_IV;
                        ctx.unit.mem["foxHeal"] = 0.0;
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["foxSlow"] = KitShared5.Num(unit.mem["foxSlow"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["foxSlow"]) >= KitShared5.AURA_IV)
                        {
                            unit.mem["foxSlow"] = 0.0;
                            foreach (var e in battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }))
                                battle.ApplyStatus(e, "sluggish", new StatusOpts
                                {
                                    duration = KitShared5.AURA_DUR, source = unit,
                                });
                        }
                        unit.mem["foxHeal"] = KitShared5.Num(unit.mem["foxHeal"]) + ctx.dt;
                        if (KitShared5.Num(unit.mem["foxHeal"]) >= 1)
                        {
                            unit.mem["foxHeal"] = KitShared5.Num(unit.mem["foxHeal"]) - 1;
                            if (!(healRatio > 0)) return null;
                            double v = unit.s.atk * healRatio;
                            foreach (var a in battle.AlliesInGrid(unit))
                                battle.AddBuff(a, M("key", FoxKey(unit), "duration", 1.25, "source", unit,
                                    "mods", M("hpRegen", v)));
                        }
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        foreach (var a in battle.allyUnits)
                            if (a.FindBuff(FoxKey(unit)) != null) battle.RemoveBuff(a, FoxKey(unit));
                        return null;
                    },
                },
                "talents", KitShared.L(
                    Talent((battle, unit) => KitShared5.SpAura(battle, unit,
                        KitShared5.Num(G5(t0, "sp_recovery_per_sec")),
                        a => KitShared5.IsOp(a) && (G5(a.def, "profession") as string) == "SUPPORT")),
                    Talent((battle, unit) =>
                    {
                        if (!(fragile > 0)) return;
                        KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                        {
                            double v = fragile * (unit.skill != null && unit.skill.active ? boost : 1);
                            foreach (var e in battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }))
                                if (e.alive && e.FindBuff("sluggish") != null)
                                    battle.ApplyStatus(e, "fragile", new StatusOpts
                                    {
                                        duration = KitShared5.AURA_DUR, value = v, source = unit,
                                    });
                        });
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    double sp = KitShared5.Num(G5(tm, "sp_recovery_per_sec"));
                    if (!Json.Truthy(G5(chess, "isGolden")) || !(sp > 0)) return;
                    KitShared5.WhileOn(battle, unit, KitShared5.AURA_IV, () =>
                    {
                        if (battle.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }).Count > 0)
                            battle.AddBuff(unit, M("key", "lisa:module", "duration", KitShared5.AURA_DUR,
                                "mods", M("spRecoveryFlat", sp)));
                    });
                }));
        }

        // =============================================================================================================
        // 5_11 塞雷娅
        static Dictionary<string, object> Demkni(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            var tb = TR5(chess);
            string sid = SID5(chess, def);
            var grid = KitShared5.SkillGrid(chess, def) ?? KitShared.L(KitShared.L(0.0, 0.0));

            List<Unit> Zone(Battle battle, Unit unit)
            {
                int at = unit.tileR * Constants.COLS + unit.tileC;
                if (!(unit.mem.TryGetValue("sariaAt", out var sa) && KitShared5.Num(sa, -1) == at))
                {
                    unit.mem["sariaAt"] = (double)at;
                    unit.mem["sariaKeys"] = new HashSet<int>(Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0));
                }
                var keys = (HashSet<int>)unit.mem["sariaKeys"];
                return battle.Allies()
                    .Where(a => keys.Contains(a.tileR * Constants.COLS + a.tileC)
                        && (ReferenceEquals(a, unit)
                            || !((a.s.flags.TryGetValue("noHeal", out var nh) && nh)
                                 || (a.profile != null && a.profile.noHeal))))
                    .ToList();
            }
            bool Healable(Unit a, Unit unit) => a.kind != "device"
                && (ReferenceEquals(a, unit)
                    || !((a.s.flags.TryGetValue("noHeal", out var nh) && nh)
                         || (a.profile != null && a.profile.noHeal)));

            void AutoCast(Battle battle, Unit unit, Func<bool> cond)
            {
                battle.On("tick", (ctx, _) =>
                {
                    var sk = unit.skill;
                    if (sk == null || sk.noSkill || !KitShared5.On(unit) || !unit.canAct || !sk.ready) return;
                    if (unit.s.flags.TryGetValue("silence", out var si) && si) return;
                    if (sk.active && sk.isTimed) return;
                    if (battle.time - sk.lastStart < unit.s.interval - 1e-9) return;
                    if (cond()) sk.Activate("DEFAULT");
                }, 0, unit);
            }

            var skill = new SkillSpec
            {
                kind = "instant",
                heal = true,
                trigger = new TriggerSpec { rule = "CUSTOM_RANGE", grid = new List<object>() },
                onStart = ctx =>
                {
                    var battle = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double amt = unit.s.atk * KitShared5.Num(G5(bb, "heal_scale"), 1);
                    foreach (var a in Zone(battle, unit))
                        if (a.hp < a.s.maxHp - 1e-6) battle.Heal(unit, a, amt);
                    battle.Fx("healAoe", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "r", 2.5));
                    return null;
                },
            };

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_demkni_2", () => skill),
                    ("skchr_demkni_1", () => new SkillSpec
                    {
                        kind = KitShared5.InstantKind(chess, def),
                        trigger = new TriggerSpec
                        {
                            rule = "DEFAULT", grid = grid, allies = true, hpAtMost = KitShared5.HALF_HP,
                        },
                        targeting = new TargetingSpec { rangeGrid = grid },
                        attack = M(
                            "dmgType", "heal",
                            "heal", M("mode", "single", "hpAtMost", KitShared5.HALF_HP),
                            "healScale", KitShared5.Num(G5(bb, "heal_scale"), 1),
                            "projectile", "none"),
                        onHit = hc =>
                        {
                            var battle = hc.battle as Battle;
                            if (battle != null && hc.target != null)
                                battle.Fx("healAoe", M("x", hc.target.x, "y", hc.target.y,
                                    "id", (double)hc.target.id, "r", 0.5));
                            return null;
                        },
                    }),
                    ("skchr_demkni_3", () => new SkillSpec
                    {
                        kind = "duration",
                        onStart = ctx =>
                        {
                            ctx.unit.mem["calcAcc"] = 0.0;
                            ctx.unit.mem["calcAura"] = KitShared5.AURA_IV;
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var battle = (Battle)ctx.battle;
                            var unit = ctx.unit;
                            unit.mem["calcAura"] = KitShared5.Num(unit.mem["calcAura"]) + ctx.dt;
                            if (KitShared5.Num(unit.mem["calcAura"]) >= KitShared5.AURA_IV - 1e-9)
                            {
                                unit.mem["calcAura"] = 0.0;
                                var m = M("artsTakenMul", KitShared5.Num(G5(bb, "demkni_s_3.damage_scale"), 1),
                                    "moveMul", Math.Max(0, 1 + KitShared5.Num(G5(bb, "demkni_s_3.move_speed"))));
                                foreach (var e in battle.UnitsInGrid(unit, grid, "enemy"))
                                    battle.AddBuff(e, M("key", "saria:calcify", "duration", KitShared5.AURA_DUR,
                                        "visible", true, "mods", m));
                            }
                            unit.mem["calcAcc"] = KitShared5.Num(unit.mem["calcAcc"]) + ctx.dt;
                            if (KitShared5.Num(unit.mem["calcAcc"]) < 1 - 1e-9) return null;
                            unit.mem["calcAcc"] = KitShared5.Num(unit.mem["calcAcc"]) - 1;
                            double amt = unit.s.atk * KitShared5.Num(G5(bb, "attack@heal_scale"));
                            if (amt > 0)
                                foreach (var a in battle.UnitsInGrid(unit, grid, "ally"))
                                    if (Healable(a, unit) && a.hp < a.s.maxHp - 1e-6) battle.Heal(unit, a, amt);
                            return null;
                        },
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double iv = Math.Max(1, KitShared5.Num(G5(t0, "interval"), 20));
                        double max = Math.Max(1, KitShared5.Num(G5(t0, "max_stack_cnt"), 5));
                        KitShared5.WhileOn(battle, unit, 1, () =>
                        {
                            double n = Math.Min(max, Math.Floor((battle.time - unit.deployedAt + 1e-6) / iv));
                            var cur = unit.FindBuff("saria:suit");
                            if (n > 0 && (cur == null || cur.stacks != (int)n))
                                battle.AddBuff(unit, M("key", "saria:suit", "stacks", n, "maxStacks", max,
                                    "mods", Mod5("atkPct", KitShared5.Num(G5(t0, "atk")),
                                        "defPct", KitShared5.Num(G5(t0, "def")))));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double sp = KitShared5.Num(G5(t1, "sp"));
                        if (!(sp > 0)) return;
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || (c.opts != null && c.opts.regen)) return;
                            if (!(c.amount > 0) || c.target == null || c.target.skill == null) return;
                            c.target.skill.GainSp(sp, "talent");
                        }, -10, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == null || sid == "skchr_demkni_2")
                        AutoCast(battle, unit, () => Zone(battle, unit).Any(a => a.hp < a.s.maxHp - 1e-6));
                    KitShared5.LowHpHealUp(battle, unit, tb);
                    double dr = KitShared5.Num(G5(tb, "damage_resistance"));
                    if (dr > 0)
                        KitShared5.PermBuff(battle, unit, "saria:moduleY", M("dmgTakenMul", 1 - dr));
                }));
        }

        // =============================================================================================================
        // 5_12 夕
        static Dictionary<string, object> Dusk(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double DUSK_SPLASH_RADIUS = 1.7;
            const double DUSK_S3_SPLASH = DUSK_SPLASH_RADIUS;
            var t0 = TBB5(chess, 0);
            var t1 = TBB5(chess, 1);
            string sid = SID5(chess, def);
            string tokenId = (G5(KitShared5.TalentRec(chess, 1), "tokenKey") as string)
                             ?? (LA5(chess, "tokens")?.OfType<string>().FirstOrDefault())
                             ?? "token_10015_dusk_drgn";
            double tokenDur = KitShared5.Num(G5(t1, "attack@tokenduration"), 25);

            bool FreeGround(Battle battle, int r, int c)
                => battle.grid.InRect(r, c) && battle.grid.CanStand(r, c)
                   && !battle.grid.IsObstacle(r, c) && !battle.IsReservedTile(r, c);

            void Expire(Battle battle, Unit tk)
            {
                if (!tk.alive) return;
                double left = KitShared5.Num(tk.mem.TryGetValue("duskUntil", out var du) ? du : null) - battle.time;
                if (left > 1e-6) battle.After(left, (b, __) => Expire(b, tk), tk);
                else battle.Retreat(tk, "expired", true);
            }

            Unit Summon(Battle battle, Unit unit, int r, int c)
            {
                var mine = battle.allyUnits.FirstOrDefault(x => x.kind == "token"
                    && ReferenceEquals(x.ownerUnit, unit) && x.defId == tokenId && x.alive && x.deployed);
                if (mine != null)
                {
                    if (mine.tileR != r || mine.tileC != c)
                    {
                        double fromX = mine.x, fromY = mine.y;
                        if (!FreeGround(battle, r, c) || !battle.Relocate(mine, r, c)) return null;
                        battle.Fx("teleport", M("x", mine.x, "y", mine.y, "id", (double)mine.id,
                            "fromX", fromX, "fromY", fromY));
                    }
                    mine.mem["duskUntil"] = battle.time + tokenDur;
                    return mine;
                }
                if (!FreeGround(battle, r, c)) return null;
                var tk = battle.SpawnToken(unit, tokenId, r, c);
                if (tk == null) return null;
                tk.mem["duskUntil"] = battle.time + tokenDur;
                battle.After(tokenDur, (b, __) => Expire(b, tk), tk);
                battle.Fx("summon", M("x", tk.x, "y", tk.y, "id", (double)tk.id, "token", tokenId));
                return tk;
            }

            var skill = new SkillSpec
            {
                kind = "charges",
                attack = M("atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1), "splashRadius", DUSK_SPLASH_RADIUS),
            };

            return M(
                "skills", KitShared5.Skills(
                    ("skchr_dusk_1", () => skill),
                    ("skchr_dusk_2", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                        targeting = KitShared5.SkillRange(chess, def, t => t.allInRange = true),
                        attack = M("splashRadius", 0.0),
                    }),
                    ("skchr_dusk_3", () => new SkillSpec
                    {
                        kind = "duration",
                        mods = Mod5("atkPct", KitShared5.Num(G5(bb, "atk")),
                            "batPct", KitShared5.BatPct(G5(bb, "base_attack_time"), chess)),
                        targeting = KitShared5.SkillRange(chess, def),
                        attack = M("splashRadius", DUSK_S3_SPLASH),
                    })),
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var k = G5(c, "killer") as Unit;
                            var victim = G5(c, "victim") as Unit;
                            if (k == null || victim == null || victim.side != "enemy") return;
                            if (!(ReferenceEquals(k, unit) || (k.kind == "token" && ReferenceEquals(k.ownerUnit, unit)))) return;
                            if (!KitShared5.On(unit)) return;
                            battle.AddBuff(unit, M("key", "dusk:realm", "refresh", "stack",
                                "maxStacks", Math.Max(1, KitShared5.Num(G5(t0, "max_stack_cnt"), 15)),
                                "mods", M("atkPct", KitShared5.Num(G5(t0, "atk")))));
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "unit"), unit)) unit.mem["duskSummoned"] = false;
                        }, 0, unit);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "attacker"), unit)) return;
                            if (unit.mem.TryGetValue("duskSummoned", out var ds) && Json.Truthy(ds)) return;
                            var targets = G5(c, "targets") as List<Unit>;
                            var t = targets?.FirstOrDefault(x => x.side == "enemy");
                            if (t == null) return;
                            unit.mem["duskSummoned"] = true;
                            Summon(battle, unit, (int)Math.Floor(t.y + 0.5), (int)Math.Floor(t.x + 0.5));
                        }, 0, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    KitShared5.ModuleRangeUp(battle, unit, chess);
                    if (sid == "skchr_dusk_2")
                    {
                        double cut = KitShared5.Num(G5(bb, "hp_ratio"), KitShared5.HALF_HP);
                        double mul = KitShared5.Num(G5(bb, "damage_scale"), 1);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.dmg == null || c.dmg.type != "arts" || c.target == null || c.target.side != "enemy") return;
                            if (c.target.hpRatio < cut) c.dmg.mul *= mul;
                        }, 0, unit);
                    }
                    if (sid == "skchr_dusk_3")
                    {
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.targets.Count == 0 || c.targets[0].blockedBy == null) return;
                            var list = battle.EnemiesInKeys(unit.rangeKeys, unit, unit.profile);
                            Targeting.SortEnemyTargets(battle, unit, list, null);
                            var alt = list.FirstOrDefault(e => e.blockedBy == null);
                            if (alt != null)
                                c.targets = new List<Unit> { alt }.Concat(c.targets.Skip(1).Where(x => !ReferenceEquals(x, alt))).ToList();
                        }, 10, unit);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (!ReferenceEquals(G5(c, "attacker"), unit) || unit.skill == null || !unit.skill.active) return;
                            var targets = G5(c, "targets") as List<Unit>;
                            var t = targets?.FirstOrDefault(x => x.side == "enemy");
                            if (t != null) Summon(battle, unit, (int)Math.Floor(t.y + 0.5), (int)Math.Floor(t.x + 0.5));
                        }, 0, unit);
                    }
                }));
        }
    }
}
