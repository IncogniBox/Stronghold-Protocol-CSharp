// Stronghold.Sim / Battle.Lifecycle.cs
//
// 逐行移植自原工程 server/sim/battle/lifecycle.js：start（开战部署：按列、干员后召唤物、联防强制退场、battleStart）、
// step（tick 顺序）、结束判定、超时 / 强制 / 通关与 BattleResult；同时把 Battle 接到 `IAiBattle`（ai.js 的 Battle 面）。
//
// `_spawnStageDevices`（battle/summons.js 的关卡装置）在 Battle.Summons.cs，Start 里按 `stageDevices` 标签包一层 Safe。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class Battle : IAiBattle
    {
        public bool started;
        /// <summary>一 tick 的步长（Battle.js 构造器 opts.dt ?? TICK）。</summary>
        public double dt = Constants.TICK;
        public int tickCount;
        public double timeLimit = Constants.MAX_BATTLE_TIME;
        public bool autoFinish = true;
        public List<Dictionary<string, object>> unspawned;
        public Dictionary<string, object> _result;
        public string reason;
        public double resolved;

        // ---- IAiBattle（Battle.js 暴露给 ai.js 的那一组能力）----
        double IAiBattle.time => time;
        Grid IAiBattle.grid => grid;
        List<Unit> IAiBattle.allyUnits => allyUnits;
        List<Unit> IAiBattle.enemies => enemies;
        public double Rng() => rng.Next();
        object IAiBattle.Safe(Func<object> fn, string label, Unit unit) => Safe(fn, label, unit);
        void IAiBattle.Ev(List<object> parts) => Ev(parts);
        void IAiBattle.Fx(string name, Dictionary<string, object> payload) => Fx(name, payload);
        double IAiBattle.DealDamage(Unit source, Unit target, DamageInfo dmg) => DealDamage(source, target, dmg);
        double IAiBattle.Heal(Unit source, Unit target, double amount) => Heal(source, target, amount);
        void IAiBattle.ApplyStatus(Unit target, string key, StatusOpts opts) => ApplyStatus(target, key, opts);
        void IAiBattle.RemoveBuff(Unit target, Buff buff) => RemoveBuff(target, (object)buff);
        void IAiBattle.RefreshRange(Unit u) => RefreshRange(u);
        List<Unit> IAiBattle.EnemiesInRadius(double x, double y, double r) => EnemiesInRadius(x, y, r);
        List<Unit> IAiBattle.AlliesInRadius(double x, double y, double r) => AlliesInRadius(x, y, r);
        Sched IAiBattle.After(double seconds, Action fn) => After(seconds, (b, s) => fn(), null);
        double IAiBattle.NextAttackSeq() => ++_attackSeq;
        Dictionary<int, List<Unit>> IAiBattle.attackCommit { get => _attackCommit; set => _attackCommit = value; }
        double IAiBattle.fearSeq { get => _fearSeq; set => _fearSeq = value; }
        public int _attackSeq;
        int _buffSeq;
        Dictionary<int, List<Unit>> _attackCommit = new Dictionary<int, List<Unit>>();
        double _fearSeq;

        // =============================================================================================================
        // start

        public void Start()
        {
            if (started) return;
            started = true;
            Safe(() => { SpawnStageDevices(); return null; }, "stageDevices");
            // 按列扫描：每列自上而下，列从左到右；干员先、召唤物后（镜像的右半场从它自己的左边，即最右列）
            int seq0 = _deploySeq;
            var lists = players.Select(ps => ps.units
                .Where(u => u.kind == "op" || u.kind == "token")
                .OrderBy(u => ps.mirror ? -u.homeC : u.homeC)
                .ThenByDescending(u => u.homeR)
                .ThenBy(u => u.id).ToList()).ToList();
            _startDeploying = true;
            foreach (var kind in new[] { "op", "token" })
            {
                var per = lists.Select(l => l.Where(u => u.kind == kind && !u.deferDeploy).ToList()).ToList();
                int n = per.Count > 0 ? per.Max(l => l.Count) : 0;
                for (int i = 0; i < n; i++)
                    foreach (var l in per)
                        if (i < l.Count)
                        {
                            var u = l[i];
                            Safe(() => { Deploy(u, new DeployOpts { initial = true }); return null; }, "initialDeploy", u);
                        }
            }
            _startDeploying = false;
            // 仇恨：开战期间进场的召唤物排在所有干员之后（按进场顺序）
            var summons = allyUnits.Where(u => u.kind == "token" && u.alive && u.deployed && u.deploySeq > seq0)
                .OrderBy(u => u.deploySeq).ToList();
            foreach (var t in summons) t.aggroSeq = ++_deploySeq;
            // 联防：上一阶段已退场的干员在部署完成后强制退场（原地倒下，再部署计时从现在开始）
            foreach (var u in allyUnits)
            {
                var carry = u.carry as Dictionary<string, object>;
                if (u.kind == "op" && u.alive && carry != null && carry.TryGetValue("down", out var dn) && dn is bool db && db)
                    Safe(() => { u.hp = 0; Retreat(u, Constants.FORCED_EXIT); return null; }, "forcedExit", u);
            }
            Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
            // 联防：所有开场效果立好新数值之后，再恢复上一阶段的状态（保留小数 HP）
            if (kind == "unite")
                foreach (var u in allyUnits)
                {
                    var cs = u.carry as Dictionary<string, object>;
                    if (cs == null || (cs.TryGetValue("down", out var dn) && Json.Truthy(dn))
                        || !u.alive || !u.deployed || u.deploySeq <= seq0) continue;
                    if (u.kind == "op" && cs.TryGetValue("hpPct", out var hp) && hp is double hpd
                        && !double.IsNaN(hpd) && !double.IsInfinity(hpd) && hpd > 0)
                        u.hp = u.s.maxHp * Math.Min(1, hpd);
                    if (cs.TryGetValue("sp", out var sp) && sp is double spd && !double.IsNaN(spd) && !double.IsInfinity(spd)
                        && u.skill != null) u.skill.SetSpTotal(spd);
                }
            // 开战起效的再部署时间效果也覆盖上面强制退场的人：重读他们的计时
            foreach (var u in allyUnits)
            {
                if (u.kind != "op" || u.alive || u.removed || u.removeReason != Constants.FORCED_EXIT) continue;
                u.respawnAt = u.deathAt + Math.Max(0, u.@base["respawnTime"] * u.persist.redeployMul * u.s.redeployMul);
            }
        }

        // =============================================================================================================
        // step

        public void Step()
        {
            if (finished || _stepping) return;
            _stepping = true;
            try
            {
                if (!started) Phase("start", () => Start());
                double stepDt = dt;
                Phase("scheduled", () => RunScheduled());
                Phase("spawns", () => ProcessSpawns());
                Phase("dp", () =>
                {
                    foreach (var ps in players)
                        ps.dp = Math.Min(BattleUtil.Fin(Get(flags, "dpMax"), 0),
                            ps.dp + BattleUtil.Fin(Get(flags, "dpPerSec"), 0) * stepDt);
                });
                Phase("buffs", () => TickBuffs(stepDt));
                // 本 tick 攻击冷却转好的己方单位先锁定现在的目标，再让敌人移动
                Phase("attackCommit", () => Ai.NoteAttackCommit(this, stepDt));
                Phase("enemies", () =>
                {
                    var list = enemies;
                    int n = list.Count;
                    for (int i = 0; i < n && string.IsNullOrEmpty(_endReq); i++)
                    {
                        var e = list[i];
                        if (!e.alive) continue;
                        try { Ai.UpdateEnemy(this, e, stepDt); }
                        catch (Exception err) { InternalError("updateEnemy", err); }
                        ClampPos(e);
                    }
                });
                CompactEnemies();
                Phase("enemyIndex", () => BuildEnemyIndex());
                Phase("allies", () =>
                {
                    var list = allyUnits;
                    for (int i = 0; i < list.Count && string.IsNullOrEmpty(_endReq); i++)
                    {
                        var u = list[i];
                        if (!u.alive || !u.deployed) continue;
                        try
                        {
                            if (u.skill != null) u.skill.Tick(stepDt);
                            if (u.alive && u.kind != "device") Ai.UpdateAlly(this, u, stepDt);
                        }
                        catch (Exception err) { InternalError("updateAlly", err); }
                    }
                });
                // 技能与普攻之后：本 tick 刚开/关技能、攻速变化都已反映到 `s.interval`（lifecycle.js `rate` 阶段）
                Phase("rate", () => EmitRateChanges());
                Phase("projectiles", () => projectiles.Update(stepDt));
                Phase("redeploy", () => CheckRedeploys());
                Phase("boss", () => BossSync());
                if (HasHook("tick")) Phase("tickHook", () => Emit("tick", new Dictionary<string, object>(StringComparer.Ordinal) { ["dt"] = stepDt }));
                CompactEnemies();
                if (_toRelease.Count > 0) ReleaseRemoved();
                if (string.IsNullOrEmpty(_endReq) && !finished)
                {
                    tickCount++;
                    time = tickCount * stepDt; // 长时间战斗不累积浮点漂移
                    Phase("endCheck", () => CheckEnd());
                }
            }
            finally { _stepping = false; }
            if (!string.IsNullOrEmpty(_endReq) && !finished)
            {
                try { ForceEnd(_endReq); }
                catch (Exception e) { HandlerError("internal:forceEnd", null, e); HardFinish(_endReq); }
            }
        }

        /// <summary>构造正常结果时抛错后的保底收尾（自身不抛）。</summary>
        public void HardFinish(string why)
        {
            if (finished) return;
            finished = true;
            reason = why == "timeout" ? "timeout" : "forced";
            _endReq = null;
            try { _result = BuildResult(); }
            catch
            {
                _result = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = time, ["reason"] = reason, ["perPlayer"] = new Dictionary<string, object>(),
                    ["killed"] = killed, ["total"] = total, ["resolved"] = Resolved, ["errors"] = errorCount,
                };
            }
            projectiles.Clear();
        }

        /// <summary>跑到结束或 `maxSeconds` 游戏时间；结束时返回结果。</summary>
        public Dictionary<string, object> RunToEnd(double maxSeconds = Constants.MAX_BATTLE_TIME)
        {
            double limit = time + maxSeconds;
            while (!finished && time < limit) Step(); // loop-cap: battle time limit
            return finished ? Result() : null;
        }

        void Phase(string name, Action fn)
        {
            if (finished || !string.IsNullOrEmpty(_endReq)) return;
            try { fn(); }
            catch (Exception e) { InternalError(name, e); }
        }

        public void CheckEnd()
        {
            if (finished) return;
            if (sharedBoss != null && sharedBoss.hp <= 0) { Finish("cleared"); return; }
            // 有共享血池的 boss / hidden 场地只在血池空或对局强制结束时结束
            bool poolHolds = sharedBoss != null && (kind == "boss" || kind == "hidden");
            if (autoFinish && !poolHolds && _pending.Count == 0 && !enemies.Any(e => e.alive) && started)
            {
                if (!HasPendingEnemySchedules()) { Finish("cleared"); return; }
            }
            if (time >= timeLimit - 1e-9) { Timeout(); return; }
            if (time >= Constants.MAX_BATTLE_TIME) { Timeout(); return; }
        }

        bool HasPendingEnemySchedules()
        {
            foreach (var s in _sched) if (!s.cancelled && s.holdsBattle) return true;
            return false;
        }

        public void Timeout()
        {
            // 超时：场上剩下的非首领敌人算漏怪；没出场的排队 spawn 从 total 里去掉（记进 unspawned）
            foreach (var e in enemies)
            {
                bool noLeak = e.mem.TryGetValue("noLeak", out var nl) && Json.Truthy(nl);
                if (!e.alive || e.isBoss || noLeak) continue;
                RecordLeak(e, true);
            }
            unspawned = new List<Dictionary<string, object>>();
            foreach (var p in _pending)
            {
                if (Json.Truthy(Get(p, "precounted")))
                {
                    total--;
                    object owner = Get(p, "ownerPlayerId") ?? OwnerForTile(Get(p, "pos") as List<object>
                        ?? RouteStart(RouteFor((int)BattleUtil.Fin(Get(p, "routeIndex"), 0), Get(p, "route") as Dictionary<string, object>)));
                    var pp = PP(owner);
                    if (pp != null) pp.total--;
                }
                unspawned.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemyKey"] = Get(p, "enemyKey"), ["time"] = Get(p, "time"),
                    ["tag"] = Get(p, "tag"), ["sourcePlayerId"] = Get(p, "sourcePlayerId"),
                });
            }
            _pending = new List<Dictionary<string, object>>();
            Finish("timeout");
        }

        public void ForceEnd(string why = "forced")
        {
            if (finished) return;
            if (_stepping) { if (string.IsNullOrEmpty(_endReq)) _endReq = why; return; }
            _endReq = null;
            if (!started) Start();
            if (finished) return;
            if (why == "timeout") Timeout();
            else Finish("forced");
        }

        public void Finish(string why)
        {
            if (finished) return;
            finished = true;
            reason = why;
            _endReq = null;
            var res = BuildResult();
            _result = res;
            Emit("battleEnd", new Dictionary<string, object>(StringComparer.Ordinal) { ["result"] = res });
            // battleEnd 的回调可能改过 layer gains / coins：重算 perfect
            if (res.TryGetValue("perPlayer", out var pv) && pv is Dictionary<string, object> per)
                foreach (var kv in per)
                    if (kv.Value is PlayerBattleStats pp)
                        pp.perfect = !pp.leaked.Any(l => !(l is Dictionary<string, object> ld)
                            || !ld.TryGetValue("counted", out var c) || Json.Truthy(c));
            projectiles.Clear();
        }

        /// <summary>一位棋手战绩的线上形状（JS 的 `_perPlayer[pid]` 本身就是普通对象）。</summary>
        public static Dictionary<string, object> StatsView(PlayerBattleStats pp)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killed"] = pp.killed, ["total"] = pp.total, ["leaked"] = pp.leaked, ["perfect"] = pp.perfect,
                ["killedInTotal"] = pp.killedInTotal, ["leakedInTotal"] = pp.leakedInTotal,
                ["layerGains"] = pp.layerGains, ["coins"] = pp.coins,
                ["damageDealt"] = pp.damageDealt, ["bossDamage"] = pp.bossDamage, ["healingDone"] = pp.healingDone,
                ["deaths"] = pp.deaths, ["unitsEnd"] = pp.unitsEnd, ["unitStats"] = pp.unitStats,
                ["resolved"] = pp.resolved, ["creditedKills"] = pp.creditedKills,
            };
            if (pp.marks != null) d["marks"] = pp.marks;
            if (pp.tempLayerGains != null && pp.tempLayerGains.Count > 0) d["tempLayerGains"] = pp.tempLayerGains;
            return d;
        }

        public Dictionary<string, object> BuildResult()
        {
            var perPlayer = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var ps in players)
            {
                var pp = PP(ps.playerId);
                if (pp == null) continue;
                pp.perfect = !pp.leaked.Any(l => !(l is Dictionary<string, object> ld)
                    || !ld.TryGetValue("counted", out var c) || Json.Truthy(c));
                pp.resolved = Math.Min(pp.total, pp.killedInTotal + pp.leakedInTotal);
                pp.creditedKills = ps.units.Sum(u => u.stats.kills);
                pp.unitsEnd = ps.units
                    .Where(u => u.kind == "op" || (u.kind == "token" && u.uid != null))
                    .Select(u => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uid"] = u.uid, ["id"] = (double)u.id, ["defId"] = u.defId,
                        ["hpPct"] = u.alive ? Math.Max(0, Math.Min(1, u.hp / u.s.maxHp)) : 0,
                        ["sp"] = u.skill != null && !u.skill.noSkill ? Math.Floor(u.skill.spTotal * 100 + 0.5) / 100 : 0,
                        ["skillActive"] = u.skill != null && u.skill.active && u.skill.kind != "passive",
                        ["alive"] = u.alive,
                    }).ToList();
                pp.unitStats = ps.units.Select(u => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = (double)u.id, ["uid"] = u.uid, ["defId"] = u.defId, ["name"] = u.name, ["kind"] = u.kind,
                    ["dmg"] = Math.Floor(u.stats.dmg + 0.5), ["kills"] = u.stats.kills,
                    ["heal"] = Math.Floor(u.stats.heal + 0.5), ["taken"] = Math.Floor(u.stats.taken + 0.5),
                    ["attacks"] = u.stats.attacks,
                }).ToList();
                perPlayer[Convert.ToString(ps.playerId, System.Globalization.CultureInfo.InvariantCulture)] = StatsView(pp);
            }
            var res = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["time"] = Math.Floor(time * 1000 + 0.5) / 1000, ["reason"] = reason,
                ["perPlayer"] = perPlayer, ["killed"] = killed, ["total"] = total,
                ["resolved"] = Resolved, ["errors"] = errorCount,
            };
            if (unspawned != null && unspawned.Count > 0) res["unspawned"] = unspawned;
            if (sharedBoss != null) res["bossHpLeft"] = Math.Max(0, sharedBoss.hp);
            return res;
        }

        /// <summary>BattleResult（结束后有效；未结束时是临时结果）。</summary>
        public Dictionary<string, object> Result() => _result ?? BuildResult();
    }
}
