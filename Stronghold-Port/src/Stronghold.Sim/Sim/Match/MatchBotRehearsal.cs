// Stronghold.Sim / Match/MatchBotRehearsal.cs
//
// 逐行移植自原工程 server/match/bot.js 的布阵排练（第 622 批）：
//   * `distinctPlans`——去重后的候选布阵；
//   * `candidateOpts`——把候选布阵映成一份独立的预览战斗选项（`_normalOpts(..., { preview: true })`）；
//   * `createRehearsalJob` / `createDelegatedRehearsalJob` / `createRehearsal` / `rehearse`——
//     逐个候选跑真实战斗，按计入的漏怪数、击杀数选出最好的一份。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        /// <summary>排练要读的一局：布阵宿主 + 预览战斗的构造。</summary>
        public interface IMatchBotRehearsalHost : IMatchBotArrangeHost
        {
            /// <summary>`m._normalOpts(ps, { preview: true, board })`。</summary>
            Dictionary<string, object> PreviewNormalOpts(MatchPlayerState ps, object board);
            /// <summary>`m.newBattle(opts, { preview: true })`。</summary>
            Battle NewPreviewBattle(Dictionary<string, object> opts);
            /// <summary>
            /// `bossCandidateOpts(m, ps, byUid, plan)`：首领场的候选战斗选项（最终攻势用另一套种子 / 共享血池）。
            /// 没有首领场宿主面时返回 null（退回普通候选）。
            /// </summary>
            Dictionary<string, object> BossCandidateOpts(MatchPlayerState ps,
                Dictionary<double, Dictionary<string, object>> byUid, LayoutPlan plan) => null;
        }

        /// <summary>候选布阵去重（保留第一次出现的顺序；签名带上每块棋子的朝向）。</summary>
        public static List<LayoutPlan> DistinctPlans(List<LayoutPlan> plans)
        {
            var outp = new List<LayoutPlan>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var plan in plans)
            {
                string sig = string.Join(" ", plan.positions.OrderBy(kv => kv.Key)
                    .Select(kv => string.Format("{0}@{1}:{2}", kv.Key, kv.Value, PlanDir(plan, kv.Key))));
                if (seen.Add(sig)) outp.Add(plan);
            }
            return outp;
        }

        /// <summary>一个候选的战斗选项：首领场走 `bossCandidateOpts`，否则这一回合的敌人打在一块**脱离出去的**布阵副本上。</summary>
        public static Dictionary<string, object> RehearsalCandidateOpts(IMatchBotRehearsalHost m, MatchPlayerState ps,
            Dictionary<double, Dictionary<string, object>> byUid, LayoutPlan plan, bool boss)
            => boss
                ? (m.BossCandidateOpts(ps, byUid, plan) ?? CandidateOpts(m, ps, byUid, plan))
                : CandidateOpts(m, ps, byUid, plan);

        /// <summary>一个候选的战斗选项：这一回合的敌人打在一块**脱离出去的**布阵副本上。</summary>
        public static Dictionary<string, object> CandidateOpts(IMatchBotRehearsalHost m, MatchPlayerState ps,
            Dictionary<double, Dictionary<string, object>> byUid, LayoutPlan plan)
        {
            var board = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in plan.positions)
            {
                if (!byUid.TryGetValue(kv.Key, out var p) || p == null) continue;
                var copy = new Dictionary<string, object>(p, StringComparer.Ordinal);
                copy["dir"] = PlanDir(plan, kv.Key);
                board[kv.Value] = copy;
            }
            var opts = m.PreviewNormalOpts(ps, board);
            opts["fieldId"] = "r:" + ps.playerId;
            return opts;
        }

        /// <summary>一次排练的候选、最好的一份与服务端自己的那次运行。</summary>
        public sealed class RehearsalJob
        {
            public List<Dictionary<string, object>> chosen;
            public List<LayoutPlan> plans;
            public List<Dictionary<string, object>> inputs;
            public double cap;
            /// <summary>`limits.stage` / `limits.tickBudget`（0 = 不按预算停）。</summary>
            public int stage;
            public int tickBudget;
            public LayoutPlan best;
            public bool done;
            /// <summary>候选已交给宿主浏览器（`createDelegatedRehearsalJob`）。</summary>
            public bool pending;
            internal List<Func<Battle>> factories;
            internal Rehearsal.RehearsalRun run;
            /// <summary>§37.67：首领场排练记下的每块棋子首领伤害（与候选一一对应）。</summary>
            internal bool countLead;
            internal List<Dictionary<double, double>> leads;
            internal MatchPlayerState ps;
            internal int round;
            /// <summary>`job.stats`：上一次 `run` 的 tick 数 / 完成数 / 考虑数 / 停止原因 / 选中序号 / 候选数。</summary>
            public Dictionary<string, object> stats;
            /// <summary>`job.onSettled`（委托任务有结果 / 改由服务端跑完之后的通知）。</summary>
            public Action onSettled;

            /// <summary>跑到全部候选结束（`false` = 还没跑完）；`budgetMs == ∞` 时一次跑完。</summary>
            public bool Run(double budgetMs = double.PositiveInfinity)
            {
                if (done) return true;
                if (pending) TakeOver();
                if (run == null)
                    run = new Rehearsal.RehearsalRun(factories, _playerId, cap, null, stage, tickBudget);
                Func<bool> over = null;
                if (!double.IsPositiveInfinity(budgetMs))
                {
                    var watch = Stopwatch.StartNew();
                    over = () => watch.Elapsed.TotalMilliseconds >= budgetMs;
                }
                done = run.Run(over);
                if (run.score.index >= 0 && run.score.index < plans.Count)
                    best = plans[run.score.index] ?? best;
                if (done && countLead && ps != null && run.score.index >= 0 && run.score.index < leads.Count)
                    ps.BotFaLead = new BotFaLeadState { round = round, lead = leads[run.score.index] };
                stats = KitShared.M("totalTicks", run.totalTicks, "completed", (double)run.completed,
                    "considered", (double)run.index, "stopReason", run.stopReason,
                    "choice", (double)run.score.index, "candidates", (double)factories.Count);
                return done;
            }

            internal object _playerId;

            /// <summary>宿主浏览器给出的选择（索引在发出去的那份里）。</summary>
            public void Accept(int index)
            {
                if (!pending) return;
                pending = false;
                done = true;
                if (index >= 0 && index < plans.Count) best = plans[index];
            }

            /// <summary>服务端改跑同样的候选（超时 / 宿主走了 / 任务失败）。</summary>
            public void TakeOver() { pending = false; }
        }

        /// <summary>候选的预览选项；`prebuilt` 给出时用已经造好的战斗。</summary>
        public static RehearsalJob CreateRehearsalJob(IMatchBotRehearsalHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans,
            List<Dictionary<string, object>> inputs, List<Battle> prebuilt = null,
            int stage = 0, int tickBudget = 0)
        {
            bool boss = m.Wave == null && m.BossGroupOf(ps) != null;
            double cap = boss ? FaRehearsalTicks(m)
                : Rehearsal.Cap(m.Wave != null ? m.Wave.timeLimit : (double?)null);
            bool countLead = FaCountsLead(m, ps);
            var held = prebuilt != null ? prebuilt.ToList() : null;
            var factories = new List<Func<Battle>>();
            var leads = new List<Dictionary<double, double>>();
            Dictionary<double, double> Lead() => countLead ? new Dictionary<double, double>() : null;
            if (held != null)
            {
                for (int i = 0; i < held.Count; i++)
                {
                    int idx = i;
                    var lead = Lead();
                    leads.Add(lead);
                    factories.Add(() => { var b = held[idx]; held[idx] = null; return WrapLead(ps, lead, b); });
                }
            }
            else
            {
                foreach (var o in inputs)
                {
                    var lead = Lead();
                    leads.Add(lead);
                    factories.Add(() => WrapLead(ps, lead, m.NewPreviewBattle(o)));
                }
            }
            return new RehearsalJob
            {
                chosen = chosen, plans = plans, inputs = inputs, cap = cap, stage = stage, tickBudget = tickBudget,
                best = plans.Count > 0 ? plans[0] : null, factories = factories, _playerId = ps.playerId,
                countLead = countLead, leads = leads, ps = ps, round = m.Round,
            };
        }

        /// <summary>§37.67：给候选战斗挂上「每块棋子对首领的伤害」计数（没开计数时原样返回）。</summary>
        static Battle WrapLead(MatchPlayerState ps, Dictionary<double, double> lead, Battle battle)
        {
            if (battle == null || lead == null) return battle;
            try
            {
                battle.On("hpChanged", (object c, Battle _) =>
                {
                    if (!(c is HpChangedCtx h)) return;
                    var u = h.credit;
                    if (!(h.delta < 0) || h.target == null || h.target.bossPool == null
                        || h.target.side == "ally" || u == null || u.uid == null
                        || !Equals(u.ownerId, ps.playerId)) return;
                    double uid = Num(u.uid);
                    lead[uid] = (lead.TryGetValue(uid, out var v) ? v : 0) - h.delta;
                }, -2000, "bot-fa-items");
            }
            catch { /* 没有计数：faItemTarget 退回 DPS 模型 */ }
            return battle;
        }

        /// <summary>同样的候选交给当前宿主浏览器：`accept` 直接给结果，`takeOver` 改由服务端跑。</summary>
        public static RehearsalJob CreateDelegatedRehearsalJob(IMatchBotRehearsalHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans,
            List<Dictionary<string, object>> inputs, int stage = 0, int tickBudget = 0)
        {
            var job = CreateRehearsalJob(m, ps, chosen, plans, inputs, null, stage, tickBudget);
            job.pending = true;
            return job;
        }

        /// <summary>
        /// 一位棋手「试一下」候选布阵：每个不同的布阵（至多 `m.botRehearsal` 份）对同一波敌人各跑一次
        /// 真实战斗；计入的漏怪最少、其次击杀最多的赢。没有波次 / 少于两份不同布阵 / 关闭演练 → null。
        /// </summary>
        public static RehearsalJob CreateRehearsal(IMatchBotRehearsalHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans)
        {
            var wave = m.Wave;
            bool boss = wave == null && m.BossGroupOf(ps) != null;
            var distinct = DistinctPlans(plans);
            if ((wave == null && !boss) || distinct.Count < 2 || !(m.BotRehearsal > 0)) return null;
            var cands = distinct.Take(m.BotRehearsal).ToList();
            var byUid = new Dictionary<double, Dictionary<string, object>>();
            foreach (var p in chosen) byUid[Num(Get(p, "uid"))] = p;
            var inputs = new List<Dictionary<string, object>>();
            var battles = new List<Battle>();
            foreach (var plan in cands)
            {
                try
                {
                    var opts = RehearsalCandidateOpts(m, ps, byUid, plan, boss);
                    if (opts == null) break;
                    inputs.Add(opts);
                    battles.Add(m.NewPreviewBattle(opts));
                }
                catch
                {
                    // 估不出来的一份不影响对局错误日志，也不顶掉默认布阵
                    break;
                }
            }
            return CreateRehearsalJob(m, ps, chosen, cands, inputs, battles);
        }

        /// <summary>同步排练（工具 / 测试用）：返回选中的布阵。</summary>
        public static LayoutPlan Rehearse(IMatchBotRehearsalHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans)
        {
            var job = CreateRehearsal(m, ps, chosen, plans);
            if (job == null) return DistinctPlans(plans).FirstOrDefault() ?? plans[0];
            job.Run();
            return job.best;
        }
    }
}
