// Stronghold.Sim / Match/MatchFieldRun.cs
//
// 逐行移植自原工程 server/match/fields.js 的**无头作业与时间线**部分（第 582 批）：
//   * `DeadBattle`——战斗完全跑不起来时的替身（finished、合成战果、空快照 / 事件）；
//   * `timelineSample(b)` / `timelineAt(timeline, gt)`——进度时间线的采样与二分查找（联防第 5 项是 `uniteLeft`）；
//   * `HeadlessJob` / `runHeadless(battle)`——把一场战斗跑到结束（可按墙钟预算分片），记录时间线与最终战果；
//     抛错的战斗先强制结束，再换成 DeadBattle；总步数夹在 `HARD_CAP_SECONDS`。
// `FieldRunner` / `HeadlessPacer`（实时节拍）属于下一批。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`fields.js` 里那些作业要读的一场战斗（Battle 与 DeadBattle 都满足）。</summary>
    public interface IMatchSimBattle
    {
        bool Finished { get; }
        void Step();
        void ForceEnd(string reason);
        Dictionary<string, object> Result();
        Dictionary<string, object> Snapshot();
        List<object> DrainEvents();
        double Time { get; }
        /// <summary>`tickCount`（快进的目标是拍数）。</summary>
        double TickCount { get; }
        double Total { get; }
        double Killed { get; }
        double? Resolved { get; }
        string Kind { get; }
        string FieldId { get; }
        /// <summary>`uniteLeft(battle)`（联防场地的存活漏怪；非联防 / 不可读时 null）。</summary>
        Dictionary<string, object> UniteLeft();
    }

    /// <summary>`DeadBattle`：跑不起来的战斗的替身（干净的战果，绝不惩罚玩家）。</summary>
    public sealed class MatchDeadBattle : IMatchSimBattle
    {
        public string fieldId;
        public string kind = "normal";
        public object rect;
        public string stageId;
        /// <summary>`this.tickCount` / `this.errorCount`（替身恒 0 / 1）。</summary>
        public double tickCount;
        public double errorCount = 1;
        public bool Finished => true;
        public double Time => 0;
        public double TickCount => 0;
        public double Total => 0;
        public double Killed => 0;
        public double? Resolved => 0;
        public string Kind => kind;
        public string FieldId => fieldId;
        readonly List<string> players = new List<string>();
        readonly Dictionary<string, object> result;

        public MatchDeadBattle(Dictionary<string, object> opts, string reason = "forced")
        {
            fieldId = KitShared.Get(opts, "fieldId") as string;
            kind = KitShared.Get(opts, "kind") as string ?? "normal";
            rect = KitShared.Get(opts, "rect");
            stageId = KitShared.Get(opts, "stageId") as string;
            foreach (var po in KitShared.Get(opts, "players") as List<object> ?? new List<object>())
                if (KitShared.Get(po, "playerId") is string pid) players.Add(pid);
            var perPlayer = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pid in players) perPlayer[pid] = MatchFields.EmptyPerPlayer();
            result = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["time"] = 0.0, ["reason"] = reason, ["perPlayer"] = perPlayer,
                ["killed"] = 0.0, ["total"] = 0.0, ["resolved"] = 0.0, ["errors"] = 1.0, ["synthetic"] = true,
            };
        }

        public void Step() { }
        public void ForceEnd(string reason) { }
        public Dictionary<string, object> Result() => result;
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => null;
        public Dictionary<string, object> Snapshot() => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["fieldId"] = fieldId, ["t"] = 0.0, ["units"] = new List<object>(),
            ["dp"] = 0.0, ["killed"] = 0.0, ["total"] = 0.0, ["resolved"] = 0.0,
        };
        public Dictionary<string, object> FieldMeta() => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["fieldId"] = fieldId, ["kind"] = kind, ["rect"] = rect, ["stageId"] = stageId, ["units"] = new List<object>(),
        };
    }

    public static class MatchFieldRun
    {
        /// <summary>`timelineSample(b)`：`[gt, killed, total, resolved]`，联防再补第 5 项存活漏怪。</summary>
        public static List<object> TimelineSample(IMatchSimBattle b)
        {
            double total = b != null ? b.Total : 0;
            double? resolvedIn = b?.Resolved;
            object resolved = resolvedIn.HasValue && !double.IsNaN(resolvedIn.Value) && !double.IsInfinity(resolvedIn.Value)
                ? (object)Math.Max(0, Math.Min(total, resolvedIn.Value)) : null;
            var s = new List<object>
            {
                b != null ? b.Time : 0, b != null ? b.Killed : 0, total, resolved,
            };
            if (b != null && b.Kind == "unite")
            {
                Dictionary<string, object> left = null;
                try { left = b.UniteLeft(); } catch { left = null; }
                if (left != null) s.Add(left);
            }
            return s;
        }

        /// <summary>游戏时间 `gt` 处的时间线样本（最后一个 ≤ gt 的样本；空时间线给零样本）。</summary>
        public static List<object> TimelineAt(List<object> timeline, double gt)
        {
            if (timeline == null || timeline.Count == 0) return new List<object> { 0.0, 0.0, 0.0, null };
            int hi = timeline.Count - 1;
            double At(int i) => timeline[i] is List<object> row && row.Count > 0 && row[0] is double d ? d : 0;
            if (gt >= At(hi)) return timeline[hi] as List<object>;
            int lo = 0;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (At(mid) <= gt) lo = mid; else hi = mid - 1;
            }
            return timeline[lo] as List<object>;
        }

        /// <summary>`runHeadless(battle)`：一口气跑到结束，返回 `{ battle, result, timeline, crashed }`。</summary>
        public static Dictionary<string, object> RunHeadless(IMatchSimBattle battle,
            Action<Exception> onError = null, List<string> players = null)
        {
            var job = new MatchHeadlessJob(battle, onError, players);
            job.Run(double.PositiveInfinity);
            return job.Output();
        }
    }

    /// <summary>
    /// `HeadlessJob`：把一场战斗跑到结束（`budgetMs` 内跑不完就返回 false，每 16 步检查一次）；时间线按
    /// `TIMELINE_EVERY` 游戏秒增长；`Output()` 在完成后给 `{ battle, result, timeline, crashed }`。
    /// </summary>
    public sealed class MatchHeadlessJob
    {
        public const double TIMELINE_EVERY = 1;
        public IMatchSimBattle battle;
        readonly Action<Exception> onError;
        readonly List<string> players;
        public readonly List<object> timeline;
        readonly int every;
        readonly double cap;
        public int n;
        public bool crashed;
        public bool done;
        Dictionary<string, object> _out;

        public MatchHeadlessJob(IMatchSimBattle battle, Action<Exception> onError = null, List<string> players = null)
        {
            this.battle = battle;
            this.onError = onError;
            this.players = players ?? new List<string>();
            timeline = new List<object> { MatchFieldRun.TimelineSample(battle) };
            every = Math.Max(1, (int)Math.Floor(TIMELINE_EVERY / Constants.TICK + 0.5));
            cap = Math.Ceiling(MatchFields.HARD_CAP_SECONDS / Constants.TICK);
        }

        /// <summary>`run(budgetMs, now, control)`；`control` 是测试录像 / 重放的切片预算。</summary>
        public bool Run(double budgetMs = double.PositiveInfinity, Func<double> now = null,
            MatchTestTrace.Slice control = null)
        {
            if (done) return true;
            bool replaying = control != null && control.Replaying;
            bool timed = !replaying && !double.IsInfinity(budgetMs) && !double.IsNaN(budgetMs);
            double t0 = timed ? (now != null ? now() : 0) : 0;
            var b = battle;
            try
            {
                int k = 0;
                while (!b.Finished && n < cap)
                {
                    b.Step();
                    n++;
                    k++;
                    control?.Note(1);
                    if (n % every == 0) timeline.Add(MatchFieldRun.TimelineSample(b));
                    if ((k & 15) == 0 && !b.Finished
                        && (replaying ? control.Stop() : timed && (now != null ? now() : 0) - t0 >= budgetMs))
                        return false;
                }
                if (!b.Finished) b.ForceEnd("timeout");
            }
            catch (Exception e)
            {
                crashed = true;
                onError?.Invoke(e);
                try { b.ForceEnd("timeout"); } catch { /* 下面换成替身 */ }
                if (!b.Finished)
                    b = battle = new MatchDeadBattle(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["fieldId"] = b.FieldId, ["kind"] = b.Kind,
                        ["players"] = players.Select(pid => (object)KitShared.M("playerId", pid)).ToList(),
                    }, "forced");
            }
            Finish();
            return true;
        }

        void Finish()
        {
            var b = battle;
            Dictionary<string, object> result = null;
            try { result = b.Result(); } catch (Exception e) { onError?.Invoke(e); }
            if (result == null || !(KitShared.Get(result, "perPlayer") is Dictionary<string, object>))
            {
                var perPlayer = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var pid in players) perPlayer[pid] = MatchFields.EmptyPerPlayer();
                result = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = MatchBoard.JsNumber(b.Time) is double t && !double.IsNaN(t) && !double.IsInfinity(t) ? t : 0,
                    ["reason"] = "forced", ["perPlayer"] = perPlayer,
                    ["killed"] = 0.0, ["total"] = 0.0, ["errors"] = 1.0, ["synthetic"] = true,
                };
            }
            timeline.Add(MatchFieldRun.TimelineSample(b));
            done = true;
            _out = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["battle"] = b, ["result"] = result, ["timeline"] = timeline, ["crashed"] = crashed,
            };
        }

        public Dictionary<string, object> Output() => _out;
    }
}

