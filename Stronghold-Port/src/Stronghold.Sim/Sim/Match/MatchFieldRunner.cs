// Stronghold.Sim / Match/MatchFieldRunner.cs
//
// 逐行移植自原工程 server/match/fields.js 的**实时节拍**部分（第 583 批）：
//   * `FieldRunner`——同一条节拍里把所有活着的场地一起推进（累积真实时间 × 倍速 → floor(acc/TICK) 步，单拍夹在
//     `maxTicksPerInterval`）、暂停时场地时钟停住、每 `SNAP_EVERY` 步排一次事件 / 快照给观战者、单场地抛错只强停该场地
//     （连强停都抛就换 DeadBattle）、硬上限强停、全部结束回调 `onDone`；
//   * `HeadlessPacer`——没有观战的实时节拍（Boss 场地共享血池）：`add` / `skipTo`（接管时的静默快进，可按拍预算铺开）/
//     `remove` / `stop`。
// `runHeadless` / `HeadlessJob` 已在第 582 批。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`FieldRunner` / `HeadlessPacer` 要读的一局（调度器 / 暂停 / 广播）。</summary>
    public interface IMatchFieldRunnerHost
    {
        double Now();
        /// <summary>`this.sched.setInterval(fn, ms)`。</summary>
        object SetInterval(Action action, double ms);
        /// <summary>`this.sched.clearInterval(handle)`。</summary>
        void ClearInterval(object handle);
        bool InstantScheduler { get; }
        bool Paused { get; }
        double GameSpeed { get; }
        /// <summary>`this.m.guard(fn)`（异常进错误槽，不掀掉节拍）。</summary>
        void Guard(Action action);
        void ReportError(string label, Exception e);
        void MarkPublic();
        /// <summary>`this.m.later(0, fn)`（瞬时调度的单次回调）。</summary>
        object Later0(Action action);
        /// <summary>`this.m.watchersOf(fieldId)`。</summary>
        List<string> WatchersOf(string fieldId);
        void SendTo(string playerId, Dictionary<string, object> payload);
    }

    /// <summary>一块由节拍推进的场地（JS `fields[i]`）。</summary>
    public sealed class RunnerField
    {
        public string fieldId;
        public string kind = "normal";
        public List<string> players = new List<string>();
        public IMatchSimBattle battle;
        public bool live = true;
    }

    /// <summary>`FieldRunner`：同一拍里把所有活着的场地一起推进，结束回调 `onDone`。</summary>
    public sealed class MatchFieldRunner : IMatchBossTickRunner, IMatchUniteTickRunner
    {
        public const double INTERVAL_MS = 1000 / 30.0;
        public const double GAME_SPEED = 2;
        public const int MAX_TICKS_PER_INTERVAL = 8;

        /// <summary>一拍最多推进几步：正常 2 倍速 8 步，提速时按比例放宽。</summary>
        public static int MaxTicksPerInterval(double speed)
            => Math.Max(MAX_TICKS_PER_INTERVAL, (int)Math.Ceiling((double.IsNaN(speed) ? GAME_SPEED : speed) * 4));

        readonly IMatchFieldRunnerHost m;
        public readonly List<RunnerField> fields;
        public readonly bool emit;
        readonly Action<MatchFieldRunner> onTick;
        readonly Action<MatchFieldRunner> onDone;
        public int ticks;
        public double acc;
        public double last;
        public object interval;
        public bool done;
        public bool stopped;
        public int crashes;
        bool warnedNoWatch;

        public MatchFieldRunner(IMatchFieldRunnerHost m, List<RunnerField> fields,
            Action<MatchFieldRunner> onTick = null, Action<MatchFieldRunner> onDone = null, bool emit = true)
        {
            this.m = m;
            this.fields = fields;
            this.emit = emit;
            foreach (var f in fields) f.live = !f.battle.Finished;
            this.onTick = onTick;
            this.onDone = onDone;
        }

        /// <summary>主时钟上已经过的游戏秒。</summary>
        public double Time => ticks * Constants.TICK;
        /// <summary>`runner.ticks`（`_bossTick` 的节流用）。</summary>
        int IMatchBossTickRunner.Ticks => ticks;
        /// <summary>`runner.fields` / `runner.ticks`（`_uniteTick` 的读法）。</summary>
        IReadOnlyList<RunnerField> IMatchUniteTickRunner.Fields => fields;
        int IMatchUniteTickRunner.Ticks => ticks;

        public void Start()
        {
            if (fields.All(f => !f.live)) { Finish(); return; }
            if (m.InstantScheduler)
            {
                m.Later0(RunInstant);
                return;
            }
            last = m.Now();
            interval = m.SetInterval(() => m.Guard(Pump), INTERVAL_MS);
        }

        public void Stop()
        {
            stopped = true;
            if (interval != null) { m.ClearInterval(interval); interval = null; }
        }

        void RunInstant()
        {
            double cap = Math.Ceiling(MatchFields.HARD_CAP_SECONDS / Constants.TICK);
            while (!stopped && !done && ticks < cap)
            {
                Tick();
                if (fields.All(f => !f.live)) break;
            }
            if (!done && !stopped) ForceAll("timeout");
            CheckDone();
        }

        void Pump()
        {
            if (stopped || done) return;
            double now = m.Now();
            double dt = Math.Max(0, now - last);
            last = now;
            if (m.Paused) return;   // 单人暂停：场地时钟停住
            double speed = !double.IsNaN(m.GameSpeed) && !double.IsInfinity(m.GameSpeed) && m.GameSpeed > 0
                ? m.GameSpeed : GAME_SPEED;
            acc += (dt / 1000) * speed;
            int cap = MaxTicksPerInterval(speed);
            double nRaw = Math.Floor(acc / Constants.TICK + 1e-9);
            int n = (int)nRaw;
            if (n > cap) { n = cap; acc = 0; } else acc -= n * Constants.TICK;
            for (int i = 0; i < n && !done && !stopped; i++)
            {
                Tick();
                if (fields.All(f => !f.live)) break;
            }
            if (Time >= MatchFields.HARD_CAP_SECONDS) ForceAll("timeout");
            CheckDone();
        }

        void Tick()
        {
            ticks++;
            foreach (var f in fields)
            {
                if (!f.live) continue;
                var b = f.battle;
                try
                {
                    b.Step();
                }
                catch (Exception e)
                {
                    crashes++;
                    m.ReportError("field " + f.fieldId + " step", e);
                    ForceField(f, "timeout");
                }
                if (b.Finished) { f.live = false; m.MarkPublic(); }
                if (ticks % Constants.SNAPSHOT_EVERY == 0 || !f.live) Emit(f);
            }
            if (onTick != null)
            {
                try { onTick(this); } catch (Exception e) { m.ReportError("field onTick", e); }
            }
            foreach (var f in fields)
                if (f.live && f.battle.Finished) { f.live = false; m.MarkPublic(); Emit(f); }
        }

        void ForceField(RunnerField f, string reason)
        {
            try { f.battle.ForceEnd(reason); }
            catch (Exception e) { m.ReportError("field " + f.fieldId + " forceEnd", e); }
            if (!f.battle.Finished)
            {
                // 战斗对象不可用：换成结束态的替身（玩家拿到干净的战果）
                f.battle = new MatchDeadBattle(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = f.fieldId, ["kind"] = f.kind,
                    ["players"] = f.players.Select(pid => (object)KitShared.M("playerId", pid)).ToList(),
                }, "forced");
            }
            f.live = false;
            m.MarkPublic();
        }

        /// <summary>把所有活着的场地强停（队伍 LP 见底 / 硬上限）。</summary>
        void ForceAll(string reason)
        {
            foreach (var f in fields)
                if (f.live || !f.battle.Finished) ForceField(f, reason);
        }

        /// <summary>`forceAll(reason)`（Boss 时钟用）。</summary>
        public void ForceAllPublic(string reason = "forced")
        {
            ForceAll(reason);
            CheckDone();
        }

        void Emit(RunnerField f)
        {
            var ev = new List<object>();
            try { ev = f.battle.DrainEvents() ?? new List<object>(); }
            catch (Exception e) { m.ReportError("field " + f.fieldId + " drainEvents", e); }
            if (!emit) return;
            var watchers = m.WatchersOf(f.fieldId);
            if (watchers == null || watchers.Count == 0)
            {
                if (!warnedNoWatch) { warnedNoWatch = true; Console.WriteLine($"[dbg-nowatch] {f.fieldId}"); }
                return;
            }
            Dictionary<string, object> snapMsg = null;
            try { snapMsg = MatchFields.SnapFrame(f.fieldId, f.battle.Snapshot()); }
            catch (Exception e) { m.ReportError("field " + f.fieldId + " snapshot", e); }
            double time = f.battle.Time;
            double gt = snapMsg != null && KitShared.Get(snapMsg, "gt") is double g ? g
                : !double.IsNaN(time) && !double.IsInfinity(time) ? time : 0;
            var evMsg = ev.Count > 0
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "b.ev", ["fieldId"] = f.fieldId, ["gt"] = gt, ["ev"] = ev,
                }
                : null;
            foreach (var pid in watchers)
            {
                if (evMsg != null) m.SendTo(pid, evMsg);
                if (snapMsg != null) m.SendTo(pid, snapMsg);
            }
        }

        void CheckDone()
        {
            if (done || stopped) return;
            if (fields.Any(f => f.live && !f.battle.Finished)) return;
            Finish();
        }

        void Finish()
        {
            if (done) return;
            done = true;
            if (interval != null) { m.ClearInterval(interval); interval = null; }
            onDone?.Invoke(this);
        }

        /// <summary>一块场地的战果（绝不抛错；拿不到就合成一份）。</summary>
        public Dictionary<string, object> ResultOf(RunnerField f)
        {
            try
            {
                var r = f.battle.Result();
                if (r != null && KitShared.Get(r, "perPlayer") != null) return r;
            }
            catch (Exception e) { m.ReportError("field " + f.fieldId + " result", e); }
            var perPlayer = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pid in f.players) perPlayer[pid] = MatchFields.EmptyPerPlayer();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["time"] = 0.0, ["reason"] = "forced", ["perPlayer"] = perPlayer,
                ["killed"] = 0.0, ["total"] = 0.0, ["resolved"] = 0.0, ["errors"] = 1.0, ["synthetic"] = true,
            };
        }
    }

    /// <summary>一台由 pacer 推进的场地（JS `pacer.entries` 的条目）。</summary>
    public sealed class PacerEntry
    {
        public IMatchSimBattle battle;
        public Action<PacerEntry> onDone;
        public Action<PacerEntry> onTick;
        public bool done;
        public double? skipTicks;
        public double skipBudget;
        public double skipped;
    }

    /// <summary>
    /// `HeadlessPacer`：没有快照的实时节拍（Boss 场地共享血池）。`Add` / `SkipTo`（接管时的静默快进）/
    /// `Remove` / `Stop`；累积与上限规则与 `FieldRunner` 相同。
    /// </summary>
    public class MatchHeadlessPacer
    {
        readonly IMatchFieldRunnerHost m;
        public readonly List<PacerEntry> entries = new List<PacerEntry>();
        public object interval;
        public double acc;
        public double last;
        public bool stopped;

        public MatchHeadlessPacer(IMatchFieldRunnerHost m) { this.m = m; }

        public virtual PacerEntry Add(PacerEntry entry)
        {
            if (stopped || entry == null || entry.battle == null) return entry;
            entries.Add(entry);
            if (interval == null)
            {
                last = m.Now();
                acc = 0;
                interval = m.SetInterval(() => m.Guard(Pump), MatchFieldRunner.INTERVAL_MS);
            }
            return entry;
        }

        /// <summary>
        /// 静默快进到 `gt` 游戏秒（有上限）。`budgetTicks`（默认无穷）把它铺到后续每一拍上：每拍最多这么多额外步，
        /// 接管来得太晚也不会卡住宿主的事件循环。
        /// </summary>
        public virtual void SkipTo(PacerEntry entry, double gt, double budgetTicks = double.PositiveInfinity)
        {
            double cap = Math.Ceiling(Math.Min(gt, MatchFields.HARD_CAP_SECONDS) / Constants.TICK);
            if (!double.IsNaN(budgetTicks) && !double.IsInfinity(budgetTicks) && budgetTicks > 0)
            {
                entry.skipTicks = cap;
                entry.skipBudget = Math.Max(1, Math.Floor(budgetTicks));
                entry.skipped = 0;
                return;
            }
            Skip(entry, cap, double.PositiveInfinity);
        }

        /// <summary>静默推进到 `cap` 拍（最多 `max` 步），返回实际步数。</summary>
        double Skip(PacerEntry entry, double cap, double max)
        {
            var b = entry.battle;
            double k = 0;
            try
            {
                while (!b.Finished && b.TickCount < cap && k < max) { b.Step(); k++; }
            }
            catch (Exception e)
            {
                m.ReportError("pacer skip", e);
                try { b.ForceEnd("timeout"); } catch { /* ignore */ }
            }
            try { b.DrainEvents(); } catch { /* ignore */ }
            if (b.Finished) Finish(entry);
            return k;
        }

        public void Remove(PacerEntry entry)
        {
            entries.Remove(entry);
            if (entries.Count == 0) Clear();
        }

        public void Stop()
        {
            stopped = true;
            Clear();
            entries.Clear();
        }

        void Clear()
        {
            if (interval != null) { m.ClearInterval(interval); interval = null; }
        }

        void Pump()
        {
            if (stopped) return;
            double now = m.Now();
            double dt = Math.Max(0, now - last);
            last = now;
            if (m.Paused) return;   // 单人暂停：场地时钟停住
            double speed = !double.IsNaN(m.GameSpeed) && !double.IsInfinity(m.GameSpeed) && m.GameSpeed > 0
                ? m.GameSpeed : MatchFieldRunner.GAME_SPEED;
            acc += (dt / 1000) * speed;
            int cap = MatchFieldRunner.MaxTicksPerInterval(speed);
            double nRaw = Math.Floor(acc / Constants.TICK + 1e-9);
            int n = (int)nRaw;
            if (n > cap) { n = cap; acc = 0; } else acc -= n * Constants.TICK;
            foreach (var e in entries.ToList())
            {
                if (stopped) break;
                if (e.done) continue;
                var b = e.battle;
                if (e.skipTicks != null)
                {
                    // 分片快进（接管）：场地时钟照走，目标跟着节拍前移
                    e.skipTicks += n;
                    e.skipped += Skip(e, e.skipTicks.Value, e.skipBudget + n);
                    if (e.done) continue;
                    if (b.TickCount >= e.skipTicks.Value) e.skipTicks = null;
                    if (e.onTick != null)
                    {
                        try { e.onTick(e); } catch (Exception err) { m.ReportError("pacer onTick", err); }
                    }
                    continue;
                }
                for (int i = 0; i < n && !b.Finished; i++)
                {
                    try { b.Step(); }
                    catch (Exception err)
                    {
                        m.ReportError("pacer step", err);
                        try { b.ForceEnd("timeout"); } catch { /* ignore */ }
                        break;
                    }
                    if (b.Time >= MatchFields.HARD_CAP_SECONDS)
                    {
                        try { b.ForceEnd("timeout"); } catch { /* ignore */ }
                    }
                }
                if (e.onTick != null)
                {
                    try { e.onTick(e); } catch (Exception err) { m.ReportError("pacer onTick", err); }
                }
                if (b.Finished) Finish(e);
            }
        }

        void Finish(PacerEntry e)
        {
            if (e.done) return;
            e.done = true;
            entries.Remove(e);
            if (entries.Count == 0) Clear();
            try { e.onDone?.Invoke(e); } catch (Exception err) { m.ReportError("pacer onDone", err); }
        }
    }
}


