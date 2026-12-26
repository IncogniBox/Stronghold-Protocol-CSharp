// Stronghold.Sim / Match/MatchRehearsal.cs
//
// 逐行移植自原工程 server/match/match/rehearsal.js（第 625 批）：把 AI 队友的布阵排练交给当前宿主的浏览器。
// 只发候选的 BattleSpec（同一份预览输入）、seed 与 tick 上限；宿主只回一个候选序号。超时 / 换宿主 / 断线 /
// 无效回答都让服务端改跑同一批候选（`takeOver`），迟到的回答一律忽略。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>宿主回答排练的时限（毫秒）。</summary>
    public static class MatchRehearsalLimits
    {
        public const double ANSWER_MS = 3000;
    }

    /// <summary>`this.rehearsalStats`。</summary>
    public sealed class MatchRehearsalStats
    {
        public double delegated;
        public double answered;
        public double takeovers;
    }

    /// <summary>一个在飞的委托任务（`_rehearsalTasks` 的一项）。</summary>
    public sealed class MatchRehearsalTask
    {
        public string id;
        public MatchBot.RehearsalJob job;
        public string executor;
        /// <summary>派出这个任务的座位（`cancelSeatRehearsal` 只取消该座位的任务）。</summary>
        public string playerId;
        public object timer;
    }

    /// <summary>`this._rehearsalTasks` / `_rehearsalSeq` / `rehearsalStats`。</summary>
    public sealed class MatchRehearsalState
    {
        public readonly Dictionary<string, MatchRehearsalTask> tasks =
            new Dictionary<string, MatchRehearsalTask>(StringComparer.Ordinal);
        public long seq;
        public readonly MatchRehearsalStats stats = new MatchRehearsalStats();
    }

    /// <summary>委托排练要读的一局。</summary>
    public interface IMatchRehearsalHost : MatchBot.IMatchBotRehearsalHost
    {
        /// <summary>`this.botRehearsalDelegate`。</summary>
        bool BotRehearsalDelegate { get; }
        bool Disposed { get; }
        bool Ended { get; }
        /// <summary>`this.requireCs`（玩法插件房：服务端自己排练）。</summary>
        bool RequireCs { get; }
        /// <summary>`this.hostId`（`setHost` 会改它）。</summary>
        string HostId { get; set; }
        string BattlePrefix { get; }
        /// <summary>`this.battleContent`。</summary>
        string BattleContent { get; }
        /// <summary>`this.rules`（`morphBattleOpt` 读它）。</summary>
        object Rules { get; }
        /// <summary>`this.botRehearsalDelegateMs`。</summary>
        double BotRehearsalDelegateMs { get; }
        Dictionary<string, MatchPlayerState> Players { get; }
        MatchRehearsalState RehearsalState { get; }
        double Scaled(double ms);
        object Later(double delayMs, Action action);
        void CancelTimer(object timer);
        /// <summary>`this.sendTo(playerId, payload)`：真的发出去返回 true。</summary>
        bool SendTo(string playerId, Dictionary<string, object> payload);
        void LogInfo(string message);
    }

    public static class MatchRehearsal
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double dflt = 0) => KitShared.Num(v, dflt);

        /// <summary>`battlePrefix.round.seat.seq`（协议 id ≤ 64 字符）。</summary>
        static string TaskId(IMatchRehearsalHost m, MatchRehearsalState st, MatchPlayerState ps)
            => m.BattlePrefix + "." + m.Round.ToString(CultureInfo.InvariantCulture) + "."
                + ps.seat.ToString(CultureInfo.InvariantCulture) + "."
                + (++st.seq).ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// 把一位 AI 队友的候选布阵交给当前宿主：返回要驱动的 job（由 Match 分步跑 / 等回答），
        /// 或者 null（委托关闭 / 没有可用宿主 / 帧没发出去 ⇒ 服务端自己排练）。
        /// </summary>
        public static MatchBot.RehearsalJob DelegateRehearsal(IMatchRehearsalHost m, MatchRehearsalState st,
            MatchPlayerState ps, List<Dictionary<string, object>> chosen, List<LayoutPlan> plans,
            List<Dictionary<string, object>> inputs, int stage = 0, int tickBudget = 0)
        {
            if (!m.BotRehearsalDelegate || m.Disposed || m.Ended) return null;
            // 玩法插件房在子进程的数据集上由服务端排练（宿主只有官方数据包）
            if (m.RequireCs) return null;
            if (inputs == null || inputs.Count < 2) return null;
            if (!ps.isBot) return null;
            MatchPlayerState host = null;
            if (!string.IsNullOrEmpty(m.HostId)) m.Players.TryGetValue(m.HostId, out host);
            if (host == null || host.isBot || host.left || !host.connected) return null;

            var job = MatchBot.CreateDelegatedRehearsalJob(m, ps, chosen, plans, inputs, stage, tickBudget);
            var task = new MatchRehearsalTask
            {
                id = TaskId(m, st, ps), job = job, executor = host.playerId, playerId = ps.playerId, timer = null,
            };
            // 候选按浏览器要模拟的 JSON 发出去（同一份预览输入；插件房到不了这里）
            // 0.4：非默认版本的对局把载入数据的 `config.version.id` 一并递进 spec。
            var dataConfig = Get(ps.gd?.Raw, "config");
            var dataVersion = Get(Get(dataConfig, "version"), "id");
            var specs = new List<object>();
            foreach (var o in inputs)
            {
                var merged = new Dictionary<string, object>(o, StringComparer.Ordinal);
                merged["content"] = m.BattleContent;
                var morph = Rules.MorphBattleOpt(m.Rules);
                if (morph != null) foreach (var kv in morph) merged[kv.Key] = kv.Value;
                if (dataVersion != null) merged["version"] = dataVersion;
                specs.Add(Spec.BuildBattleSpec(merged));
            }
            // 发帧之前先登记并计时：回答只能命名服务端已经持有的任务
            st.tasks[task.id] = task;
            task.timer = m.Later(m.Scaled(m.BotRehearsalDelegateMs), () => RehearsalTimeout(m, st, task));
            var payload = KitShared.M("t", "b.rehearsal", "taskId", task.id,
                "playerId", ps.playerId, "cap", job.cap, "specs", specs);
            // `...(limits ? { limits } : {})`
            if (stage != 0 || tickBudget != 0)
                payload["limits"] = KitShared.M("stage", (double)stage, "tickBudget", (double)tickBudget);
            if (!m.SendTo(task.executor, payload))
            {
                DropRehearsalTask(m, st, task);
                return null;
            }
            st.stats.delegated++;
            m.LogInfo("[match] bot " + ps.playerId + " rehearsal → " + task.executor
                + " (" + specs.Count.ToString(CultureInfo.InvariantCulture) + " candidates)");
            return job;
        }

        /// <summary>宿主回答（C2S `b.rehearsalResult`）：它的选择、它跑不了、或者忽略。</summary>
        public static void OnRehearsalResult(IMatchRehearsalHost m, MatchRehearsalState st,
            MatchPlayerState ps, Dictionary<string, object> msg)
        {
            string taskId = Get(msg, "taskId") as string;
            if (taskId == null || !st.tasks.TryGetValue(taskId, out var task)) return;
            if (task.executor != ps.playerId) return; // 只有当前被授权的执行者
            if (Truthy(Get(msg, "error"))) { TakeOverRehearsal(m, st, task, "host cannot run the task"); return; }
            // 只认真的发出去过的序号（候选可以留一段没变成 spec 的后缀）
            int sent = task.job.inputs != null ? task.job.inputs.Count : 0;
            double raw = Num(Get(msg, "choice"), double.NaN);
            bool integer = !double.IsNaN(raw) && !double.IsInfinity(raw) && Math.Floor(raw) == raw;
            int choice = integer ? (int)raw : -1;
            if (!integer || choice < 0 || choice >= sent)
            {
                TakeOverRehearsal(m, st, task, "invalid choice " + (Get(msg, "choice") ?? "null"));
                return;
            }
            DropRehearsalTask(m, st, task);
            task.job.Accept(choice);
            st.stats.answered++;
            task.job.onSettled?.Invoke();
        }

        /// <summary>宿主超时：服务端跑同一批候选。</summary>
        public static void RehearsalTimeout(IMatchRehearsalHost m, MatchRehearsalState st, MatchRehearsalTask task)
        {
            task.timer = null;
            if (st.tasks.TryGetValue(task.id, out var cur) && ReferenceEquals(cur, task))
                TakeOverRehearsal(m, st, task, "timeout");
        }

        /// <summary>宿主换了（宿主迁移）或没了（断线 / 离开）：在飞的任务改由服务端跑。</summary>
        public static void RehearsalHostChanged(IMatchRehearsalHost m, MatchRehearsalState st)
        {
            foreach (var task in st.tasks.Values.ToList())
            {
                m.Players.TryGetValue(task.executor, out var host);
                if (task.executor == m.HostId && host != null && !host.left && host.connected) continue;
                TakeOverRehearsal(m, st, task, task.executor == m.HostId ? "host gone" : "host changed");
            }
        }

        /// <summary>`cancelSeatRehearsal(playerId)`：只取消该座位派出的任务（继承座位的前机器人不得套用迟到的布阵）。</summary>
        public static void CancelSeatRehearsal(IMatchRehearsalHost m, MatchRehearsalState st, string playerId)
        {
            foreach (var task in st.tasks.Values.ToList())
                if (task.playerId == playerId) DropRehearsalTask(m, st, task, true);
        }

        /// <summary>所有在飞任务都丢掉：拥有它们的备战结束了，或者对局正在 dispose（不再发帧）。</summary>
        public static void CancelRehearsal(IMatchRehearsalHost m, MatchRehearsalState st)
        {
            foreach (var task in st.tasks.Values.ToList())
                DropRehearsalTask(m, st, task, !m.Disposed);
        }

        /// <summary>改由服务端跑：任务作废（迟到的回答无效）。</summary>
        public static void TakeOverRehearsal(IMatchRehearsalHost m, MatchRehearsalState st,
            MatchRehearsalTask task, string reason)
        {
            DropRehearsalTask(m, st, task, true);
            task.job.TakeOver();
            st.stats.takeovers++;
            m.LogInfo("[match] bot rehearsal ← server (" + reason + ")");
            task.job.onSettled?.Invoke();
        }

        /// <summary>丢一个任务：服务端不再等它，迟到的回答什么也不改；cancel 时通知执行者停手。</summary>
        public static void DropRehearsalTask(IMatchRehearsalHost m, MatchRehearsalState st,
            MatchRehearsalTask task, bool cancel = false)
        {
            if (!st.tasks.TryGetValue(task.id, out var cur) || !ReferenceEquals(cur, task)) return;
            st.tasks.Remove(task.id);
            if (task.timer != null) { m.CancelTimer(task.timer); task.timer = null; }
            if (cancel) m.SendTo(task.executor, KitShared.M("t", "b.rehearsalCancel", "taskId", task.id));
        }

        /// <summary>宿主迁移：新任务问新宿主，执行者已经不是宿主的任务改由服务端跑。</summary>
        public static void SetHost(IMatchRehearsalHost m, MatchRehearsalState st, string playerId)
        {
            string next = playerId;
            if (next == m.HostId) return;
            m.HostId = next;
            RehearsalHostChanged(m, st);
        }
    }
}
