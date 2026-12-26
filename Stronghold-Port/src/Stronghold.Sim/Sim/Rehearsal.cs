// Stronghold.Sim / Rehearsal.cs
//
// 逐行移植自上游 0.4 `server/sim/rehearsal.js`（机器人布阵排练的比较规则）：
//   * 计漏怪、首领伤害、战斗加的层数、旧分数（击杀 − 位置）依次比较；
//   * 首领场（最终攻势 / 隐秘核心）先比「首领伤害 ×（1 − 漏怪 / 150 秒）」且不提前停；
//   * `stage` / `tickBudget` 的预算停止与 `zeroComplete` 的零漏怪完成标记。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Rehearsal
    {
        /// <summary>§37.61：首领场一次漏怪约等于真实战斗的 150 秒。</summary>
        public const double FA_LEAK_SECONDS = 150;

        /// <summary>一个候选可走的 tick 数：时限 + 5 秒余量（无时限按 60 秒）。</summary>
        public static double Cap(double? timeLimit)
        {
            double t = timeLimit ?? 0;
            if (double.IsNaN(t) || t == 0) t = 60;
            return Math.Ceiling((t + 5) * 30);
        }

        /// <summary>playerId 在这场战斗里被计入的漏怪数（含已结束）。</summary>
        public static double Leaks(Battle battle, object playerId)
        {
            var pp = battle?.PP(playerId);
            if (pp == null) return 0;
            return pp.leaked.Count(l => l is Dictionary<string, object> ld
                                        && !(ld.TryGetValue("counted", out var cv) && cv is bool b && !b));
        }

        /// <summary>首领场（最终攻势 / 隐秘核心）：排练先比首领伤害。</summary>
        static bool BossField(Battle battle)
            => battle != null && (battle.kind == "boss" || battle.kind == "hidden");

        static double Num(object v) => KitShared.Num(v, 0);
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>目前最好的候选：候选序号 / 漏怪 / 首领伤害 / 层数 / 旧分数。</summary>
        public sealed class RehearsalScore
        {
            public object playerId;
            public int index;
            public double leaks = double.PositiveInfinity;
            public double boss = double.NegativeInfinity;
            public double gain = double.NegativeInfinity;
            public double score = double.NegativeInfinity;

            public RehearsalScore(object playerId) { this.playerId = playerId; }

            /// <summary>进行中的候选是否还有机会赢（首领场不提前停）。</summary>
            public bool Alive(Battle battle)
            {
                if (BossField(battle)) return true;
                return !(leaks < double.PositiveInfinity && Leaks(battle, playerId) > leaks);
            }

            /// <summary>给结束的候选打分；返回是否成为新的最好。</summary>
            public bool Note(Battle battle, int candidateIndex)
            {
                var r = battle?.Result();
                if (r == null || Truthy(Get(r, "synthetic"))) return false;
                var pp = battle.PP(playerId);
                if (pp == null) return false;
                var leaked = pp.leaked ?? new List<object>();
                double leaks = leaked.Count(l => l is Dictionary<string, object> ld
                                                 && !(ld.TryGetValue("counted", out var cv) && cv is bool b && !b));
                double boss = Math.Max(0, pp.bossDamage);
                double score = -leaks * 1000 + pp.killed - candidateIndex * 0.01;
                // §37.37：战斗加的层数（特质 / 盟约的 layerGains）破漏怪与首领伤害的平局
                double gain = 0;
                foreach (var kv in pp.layerGains ?? new Dictionary<string, object>(StringComparer.Ordinal))
                    gain += Num(kv.Value);
                if (BossField(battle) && leaks < double.PositiveInfinity && (boss > 0 || this.boss > 0))
                {
                    double value = boss * Math.Max(0, 1 - leaks / FA_LEAK_SECONDS);
                    double best = this.boss * Math.Max(0, 1 - this.leaks / FA_LEAK_SECONDS);
                    if (Math.Abs(value - best) > 1e-6)
                    {
                        if (value < best) return false;
                        this.score = score;
                        this.leaks = leaks;
                        this.boss = boss;
                        this.gain = gain;
                        this.index = candidateIndex;
                        return true;
                    }
                }
                bool better = leaks < this.leaks
                    || (leaks == this.leaks && boss > this.boss)
                    || (leaks == this.leaks && boss == this.boss && gain > this.gain)
                    || (leaks == this.leaks && boss == this.boss && gain == this.gain && score > this.score);
                if (!better) return false;
                this.score = score;
                this.leaks = leaks;
                this.boss = boss;
                this.gain = gain;
                this.index = candidateIndex;
                return true;
            }
        }

        /// <summary>一次排练：按顺序构建 / 步进 / 评分候选。</summary>
        public sealed class RehearsalRun
        {
            public List<Func<Battle>> candidates;
            public double cap;
            public RehearsalScore score;
            public Action<Exception, int> onError;
            public int index;
            public double ticks;
            public double spent;
            /// <summary>正在步进的候选战斗（工厂只调一次；同一候选可跨多个切片）。</summary>
            public Battle current;
            /// <summary>0.4：`stage` / `tickBudget` 的预算停止与 `zeroComplete`。</summary>
            public int stage, tickBudget, completed;
            public bool zeroComplete;
            public string stopReason;
            public double totalTicks;

            public RehearsalRun(List<Func<Battle>> candidates, object playerId, double cap,
                Action<Exception, int> onError = null, int stage = 0, int tickBudget = 0)
            {
                this.candidates = candidates;
                this.cap = cap;
                this.score = new RehearsalScore(playerId);
                this.onError = onError;
                this.stage = stage;
                this.tickBudget = tickBudget;
            }

            /// <summary>构建并步进候选，直到全部完成或 outOfBudget() 返回 true。返回是否全部完成。</summary>
            public bool Run(Func<bool> outOfBudget = null, Action<int> control = null)
            {
                double n = 0;
                bool worked = false;
                void Note(int x) { n += x; totalTicks += x; control?.Invoke(x); spent = n; }
                while (index < candidates.Count)
                {
                    if (outOfBudget != null && worked && outOfBudget()) { spent = n; return false; }
                    if (current == null && ((stage != 0 && index >= stage && zeroComplete)
                        || (tickBudget != 0 && totalTicks >= tickBudget)))
                    {
                        stopReason = zeroComplete && index >= stage ? "zero" : "budget";
                        for (int i = index; i < candidates.Count; i++) candidates[i] = null;
                        spent = n;
                        return true;
                    }
                    try
                    {
                        if (current == null)
                        {
                            var candidate = candidates[index];
                            candidates[index] = null;
                            current = candidate?.Invoke();
                        }
                        var battle = current;
                        if (battle != null)
                        {
                            bool beaten = false;
                            while (ticks < cap && !battle.finished && (tickBudget == 0 || totalTicks < tickBudget))
                            {
                                battle.Step();
                                ticks++;
                                Note(1);
                                if (((long)ticks & 63) == 0 && !score.Alive(battle)) { beaten = true; break; }
                                if (outOfBudget != null && ((long)n & 3) == 0 && outOfBudget()) { spent = n; return false; }
                            }
                            if (!beaten)
                            {
                                bool complete = battle.finished;
                                if (!complete) battle.ForceEnd("timeout");
                                var result = complete ? battle.Result() : null;
                                if (stage == 0 || (complete && result != null
                                    && !(Get(result, "errors") is List<object> errs && errs.Count > 0)))
                                    score.Note(battle, index);
                                if (complete)
                                {
                                    completed++;
                                    var per = Get(result, "perPlayer") as Dictionary<string, object>;
                                    if (result != null && Get(result, "reason") as string == "cleared"
                                        && !Truthy(Get(result, "synthetic"))
                                        && !(Get(result, "errors") is List<object> e2 && e2.Count > 0)
                                        && score.playerId is string pid && per != null && per.ContainsKey(pid)
                                        && Leaks(battle, score.playerId) == 0)
                                        zeroComplete = true;
                                }
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        onError?.Invoke(e, index);
                    }
                    worked = true;
                    current = null;
                    index++;
                    ticks = 0;
                }
                if (stopReason == null) stopReason = "exhausted";
                spent = n;
                return true;
            }
        }
    }
}
