// Stronghold.Sim / Match/ReconChannel.cs
//
// 逐行移植自原工程 server/match/match/reconChannel.js —— 重构模拟的跨战斗共享状态通道
// （池 = 共享血量、事件广播 = 每块战场的收件箱、areas = 棋手 → 区域），以及把池当共享血池用的适配器。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class ReconChannel
    {
        public readonly Dictionary<string, int> areas = new Dictionary<string, int>(StringComparer.Ordinal);
        public sealed class Pool
        {
            public double hp, maxHp;
        }
        public readonly Dictionary<string, Pool> pools = new Dictionary<string, Pool>(StringComparer.Ordinal);
        public readonly Dictionary<int, List<Dictionary<string, object>>> queues = new Dictionary<int, List<Dictionary<string, object>>>();
        /// <summary>事件流水（诊断 / 测试用，最多 200 条）。</summary>
        public readonly List<Dictionary<string, object>> log = new List<Dictionary<string, object>>();
        readonly Dictionary<string, double> _lastOps = new Dictionary<string, double>(StringComparer.Ordinal);

        public ReconChannel(Dictionary<string, object> areasInit = null, Dictionary<string, object> poolsInit = null)
        {
            if (areasInit != null)
                foreach (var kv in areasInit)
                {
                    if (!MatchBoard.IsInteger(MatchBoard.JsNumber(kv.Value))) continue;
                    areas[kv.Key] = (int)MatchBoard.JsNumber(kv.Value);
                }
            if (poolsInit != null)
                foreach (var kv in poolsInit)
                {
                    var v = kv.Value as Dictionary<string, object>;
                    double rawMax = MatchBoard.JsNumber(KitShared.Get(v, "maxHp"));
                    double maxHp = Math.Max(1, double.IsNaN(rawMax) || double.IsInfinity(rawMax) ? 0 : rawMax);
                    var rawHp = KitShared.Get(v, "hp");
                    double hpNum = MatchBoard.JsNumber(rawHp);
                    double hpVal = !double.IsNaN(hpNum) && !double.IsInfinity(hpNum)
                        ? Math.Max(0, Math.Min(maxHp, hpNum)) : maxHp;
                    pools[kv.Key] = new Pool { hp = hpVal, maxHp = maxHp };
                }
        }

        /// <summary>这名棋手在第几块 boss 场地（缺省第 1 块）。</summary>
        public int AreaOf(string playerId)
            => playerId != null && areas.TryGetValue(playerId, out var a) ? a : 0;

        /// <summary>池的当前值（没有 ⇒ null）。</summary>
        public Pool PoolOf(string key) => key != null && pools.TryGetValue(key, out var p) ? p : null;

        /// <summary>从池里扣血，返回实际扣掉的量；见底会广播 `{kind: '<key>Down'}`。</summary>
        public double Damage(string key, double amount)
        {
            var p = PoolOf(key);
            if (p == null || !(amount > 0)) return 0;
            double applied = Math.Min(p.hp, amount);
            p.hp -= applied;
            if (p.hp <= 0)
            {
                p.hp = 0;
                Broadcast(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = key + "Down", ["key"] = key,
                });
            }
            return applied;
        }

        /// <summary>直接设定池的值（夹在 0..maxHp）；返回设定后的值。非有限值原样返回旧值。</summary>
        public double SetHp(string key, double hp)
        {
            var p = PoolOf(key);
            if (p == null) return 0;
            if (double.IsNaN(hp) || double.IsInfinity(hp)) return p.hp;
            p.hp = Math.Max(0, Math.Min(p.maxHp, hp));
            return p.hp;
        }

        /// <summary>给池回血，返回实际回复量。</summary>
        public double Heal(string key, double amount)
        {
            var p = PoolOf(key);
            if (p == null || !(amount > 0)) return 0;
            double applied = Math.Min(p.maxHp - p.hp, amount);
            p.hp += applied;
            return applied;
        }

        /// <summary>「全局只回一次」的回复：`window` 游戏秒内只认第一个调用者。</summary>
        public double HealOnce(string key, double amount, double time, double window = 0.5)
        {
            if (double.IsNaN(time) || double.IsInfinity(time)) return 0;
            if (_lastOps.TryGetValue(key, out var prev) && time >= prev && time - prev < window) return 0;
            _lastOps[key] = time;
            return Heal(key, amount);
        }

        /// <summary>投递一条事件（缺省广播给所有区域）。</summary>
        public void Emit(string kind, object data = null, object area = null)
            => Broadcast(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = kind == null ? "undefined" : kind, ["data"] = data, ["area"] = area,
            });

        public void Broadcast(Dictionary<string, object> ev)
        {
            var kind = KitShared.Get(ev, "kind");
            var data = KitShared.Get(ev, "data");
            var areaRaw = KitShared.Get(ev, "area");
            double areaNum = MatchBoard.JsNumber(areaRaw);
            // `ev.area ?? null`：只有数字才当成区域（其它一律 null）
            object area = areaRaw is string ? null : (MatchBoard.IsInteger(areaNum) ? (object)areaNum : null);
            var entry = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = kind, ["data"] = data, ["area"] = area, ["seq"] = (double)(log.Count + 1),
            };
            log.Add(entry);
            if (log.Count > 200) log.RemoveAt(0);
            var targets = new SortedSet<int> { 0 };
            foreach (var v in areas.Values) targets.Add(v);
            foreach (var k in queues.Keys) targets.Add(k);
            foreach (var a in targets)
            {
                if (area != null && (int)(double)area != a) continue;
                if (!queues.TryGetValue(a, out var q)) queues[a] = q = new List<Dictionary<string, object>>();
                q.Add(entry);
            }
        }

        /// <summary>取走这块战场的事件（没有就空列表）。</summary>
        public List<Dictionary<string, object>> Drain(object area)
        {
            double n = MatchBoard.JsNumber(area);
            int a = MatchBoard.IsInteger(n) ? (int)n : 0;
            if (!queues.TryGetValue(a, out var q) || q.Count == 0)
            {
                if (!queues.ContainsKey(a)) queues[a] = new List<Dictionary<string, object>>();
                return new List<Dictionary<string, object>>();
            }
            queues[a] = new List<Dictionary<string, object>>();
            return new List<Dictionary<string, object>>(q);
        }
    }

    /// <summary>把通道里的一条池当战场的共享血池用（`battle.opts.sharedBoss` 的形状）。</summary>
    public sealed class ChannelBossPool : IMatchBossPool
    {
        public readonly ReconChannel channel;
        public readonly string key;
        /// <summary>playerId → 对这条池造成的伤害（本场）。</summary>
        public readonly Dictionary<string, double> byPlayer = new Dictionary<string, double>(StringComparer.Ordinal);
        /// <summary>接口读面（`SharedBossPool` 也实现同一条）。</summary>
        public Dictionary<string, double> ByPlayer => byPlayer;
        public Action<string, double> onHit;

        public ChannelBossPool(ReconChannel channel, string key, Action<string, double> onHit = null)
        {
            this.channel = channel;
            this.key = key == null ? "undefined" : key;
            this.onHit = onHit;
        }

        public double MaxHp
        {
            get { var p = channel.PoolOf(key); return p != null ? p.maxHp : 1; }
        }

        public double Hp
        {
            get { var p = channel.PoolOf(key); return p != null ? p.hp : 0; }
        }

        /// <summary>扣血（转给通道；返回实际扣掉的量）。</summary>
        public double Damage(string playerId, double amount)
        {
            double before = Hp;
            if (!(amount > 0) || before <= 0) return 0;
            channel.Damage(key, amount);
            double dealt = Math.Max(0, before - Hp);
            if (playerId != null)
            {
                byPlayer.TryGetValue(playerId, out var cur);
                byPlayer[playerId] = cur + dealt;
            }
            onHit?.Invoke(playerId, dealt);
            return dealt;
        }
    }
}
