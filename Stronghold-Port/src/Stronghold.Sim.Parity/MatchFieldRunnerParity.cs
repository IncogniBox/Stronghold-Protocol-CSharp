// Stronghold.Sim.Parity / MatchFieldRunnerParity.cs
//
// server/match/fields.js 的实时节拍（FieldRunner / HeadlessPacer）对拍（第 583 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class RunnerFakeBattle : IMatchSimBattle
    {
        public string fieldId = "f";
        public string kind = "normal";
        public int finishAt = 5;
        public int? crashAt;
        public int steps;
        public int drained;
        public double time;
        public bool finished;
        public bool Finished => finished;
        public double Time => time;
        public double TickCount => steps;
        public double Total => 10;
        public double Killed => steps;
        public double? Resolved => steps;
        public string Kind => kind;
        public string FieldId => fieldId;
        public void Step()
        {
            steps++;
            if (crashAt != null && steps >= crashAt.Value) throw new Exception("boom");
            time = steps / 30.0;
            if (steps >= finishAt) finished = true;
        }
        public void ForceEnd(string reason) => finished = true;
        public Dictionary<string, object> Result()
            => KitShared.M("time", time, "perPlayer", KitShared.M("p0", KitShared.M("killed", (double)steps, "total", 10.0)));
        public Dictionary<string, object> Snapshot()
            => KitShared.M("fieldId", fieldId, "t", time, "units", KitShared.L(), "dp", 0.0,
                "killed", (double)steps, "total", 10.0, "resolved", (double)steps);
        public List<object> DrainEvents() { drained++; return new List<object>(); }
        public Dictionary<string, object> UniteLeft() => null;
    }

    sealed class RunnerHost : IMatchFieldRunnerHost
    {
        public double clk;
        public bool paused;
        public bool Paused => paused;
        public bool InstantScheduler { get; set; }
        public double GameSpeed { get; set; } = 2;
        public double Now() => clk;
        public readonly List<(string id, double ms, Action action, bool interval)> timers =
            new List<(string, double, Action, bool)>();
        public readonly List<object> log = new List<object>();
        public Dictionary<string, List<string>> watchers = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        int seq;

        public object SetInterval(Action action, double ms)
        {
            var id = "i" + (++seq);
            timers.Add((id, ms, action, true));
            return id;
        }
        public void ClearInterval(object handle) => log.Add(new List<object> { "clearInterval", handle });
        public void Guard(Action action) => action();
        public void ReportError(string label, Exception e)
            => log.Add(new List<object> { "reportError", label, e.Message });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public object Later0(Action action)
        {
            var id = "t" + (++seq);
            timers.Add((id, 0, action, false));
            return id;
        }
        public List<string> WatchersOf(string fieldId)
            => watchers.TryGetValue(fieldId, out var v) ? v : new List<string>();
        public void SendTo(string playerId, Dictionary<string, object> payload)
            => log.Add(new List<object> { "send", playerId, KitShared.Get(payload, "t"), KitShared.Get(payload, "fieldId") });
    }

    static void CompareMatchFieldRunner(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        object RunnerSum(MatchFieldRunner r) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ticks"] = (double)r.ticks,
            ["done"] = r.done,
            ["stopped"] = r.stopped,
            ["crashes"] = (double)r.crashes,
            ["time"] = r.Time,
            ["live"] = r.fields.Select(f => (object)f.live).ToList(),
        };
        RunnerField Field(string id, string kind, List<string> players, IMatchSimBattle battle)
            => new RunnerField { fieldId = id, kind = kind, players = players, battle = battle };

        // ---- FieldRunner 瞬时 -------------------------------------------------------------------------------------
        {
            var h = new RunnerHost { InstantScheduler = true };
            var f1 = Field("f1", "normal", new List<string> { "p0" }, new RunnerFakeBattle { finishAt = 5 });
            object doneLog = null;
            var r = new MatchFieldRunner(h, new List<RunnerField> { f1 }, null, rr => doneLog = RunnerSum(rr));
            r.Start();
            h.timers[0].action();
            got["runner.instant"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sum"] = RunnerSum(r), ["doneLog"] = doneLog, ["log"] = h.log.ToList(),
                ["drained"] = (double)((RunnerFakeBattle)f1.battle).drained,
            };
        }

        // ---- FieldRunner 实时节拍 / 暂停 --------------------------------------------------------------------------
        {
            var h = new RunnerHost();
            var f1 = Field("f1", "normal", new List<string> { "p0" }, new RunnerFakeBattle { finishAt = 500 });
            var f2 = Field("f2", "normal", new List<string> { "p1" }, new RunnerFakeBattle { finishAt = 500 });
            var r = new MatchFieldRunner(h, new List<RunnerField> { f1, f2 }, null,
                _ => h.log.Add(new List<object> { "onDone" }));
            r.Start();
            h.clk = 50; h.timers[0].action();
            var afterFirst = RunnerSum(r);
            h.paused = true;
            h.clk = 100; h.timers[0].action();
            var afterPause = RunnerSum(r);
            h.paused = false;
            h.clk = 150; h.timers[0].action();
            var afterResume = RunnerSum(r);
            got["runner.pump"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["afterFirst"] = afterFirst, ["afterPause"] = afterPause, ["afterResume"] = afterResume,
                ["log"] = h.log.ToList(),
            };
        }

        // ---- FieldRunner 崩溃 -------------------------------------------------------------------------------------
        {
            var h = new RunnerHost();
            var fb = new RunnerFakeBattle { finishAt = 500, crashAt = 2 };
            var f1 = Field("f1", "normal", new List<string> { "p0" }, fb);
            var r = new MatchFieldRunner(h, new List<RunnerField> { f1 }, null,
                _ => h.log.Add(new List<object> { "onDone" }));
            r.Start();
            h.clk = 100; h.timers[0].action();
            got["runner.crash"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sum"] = RunnerSum(r), ["log"] = h.log.ToList(),
                ["dead"] = f1.battle is MatchDeadBattle, ["result"] = r.ResultOf(f1),
            };
        }

        // ---- FieldRunner 广播 -------------------------------------------------------------------------------------
        {
            var h = new RunnerHost();
            h.watchers["f1"] = new List<string> { "p0" };
            var fb = new RunnerFakeBattle { finishAt = 4 };
            var f1 = Field("f1", "normal", new List<string> { "p0" }, fb);
            var r = new MatchFieldRunner(h, new List<RunnerField> { f1 }, null, _ => { });
            r.Start();
            h.clk = 50; h.timers[0].action();
            got["runner.emit"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sum"] = RunnerSum(r), ["log"] = h.log.ToList(), ["drained"] = (double)fb.drained,
            };
        }

        // ---- FieldRunner 开跑即全死 --------------------------------------------------------------------------------
        {
            var h = new RunnerHost();
            var dead = new RunnerFakeBattle { finishAt = 0 };
            dead.finished = true;
            int done = 0;
            var r = new MatchFieldRunner(h, new List<RunnerField> { Field("f1", "normal", new List<string>(), dead) },
                null, _ => done++);
            r.Start();
            got["runner.dead"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["done"] = (double)done, ["log"] = h.log.ToList() };
        }

        // ---- HeadlessPacer -----------------------------------------------------------------------------------------
        {
            var h = new RunnerHost();
            var p = new MatchHeadlessPacer(h);
            var fb = new RunnerFakeBattle { fieldId = "b1", finishAt = 100 };
            var e1 = p.Add(new PacerEntry { battle = fb, onDone = e => h.log.Add(new List<object> { "done", e.battle.FieldId }) });
            h.clk = 50; h.timers[0].action();
            got["pacer.pump"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["steps"] = (double)fb.steps, ["ticks"] = (double)fb.steps, ["done"] = e1.done, ["log"] = h.log.ToList(),
            };
        }
        {
            var h = new RunnerHost();
            var p = new MatchHeadlessPacer(h);
            var fb = new RunnerFakeBattle { fieldId = "b1", finishAt = 20 };
            var doneLog = new List<object>();
            var e1 = p.Add(new PacerEntry { battle = fb, onDone = e => doneLog.Add(new List<object> { "done", e.battle.FieldId }) });
            p.SkipTo(e1, 1);
            got["pacer.skip"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["steps"] = (double)fb.steps, ["ticks"] = (double)fb.steps, ["done"] = e1.done,
                ["doneLog"] = doneLog, ["log"] = h.log.ToList(), ["entries"] = (double)p.entries.Count,
            };
        }
        {
            var h = new RunnerHost();
            var p = new MatchHeadlessPacer(h);
            var fb = new RunnerFakeBattle { fieldId = "b1", finishAt = 5000 };
            var e1 = p.Add(new PacerEntry { battle = fb, onTick = _ => h.log.Add(new List<object> { "onTick" }) });
            p.SkipTo(e1, 1, 2);
            var armed = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["skipTicks"] = e1.skipTicks, ["budget"] = e1.skipBudget, ["skipped"] = e1.skipped,
            };
            h.clk = 50; h.timers[0].action();
            got["pacer.budget"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["armed"] = armed,
                ["after"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skipTicks"] = e1.skipTicks, ["skipped"] = e1.skipped, ["steps"] = (double)fb.steps,
                },
                ["log"] = h.log.ToList(),
            };
        }
        {
            var h = new RunnerHost();
            var p = new MatchHeadlessPacer(h);
            var e1 = p.Add(new PacerEntry { battle = new RunnerFakeBattle { finishAt = 5000 } });
            p.Remove(e1);
            got["pacer.remove"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["entries"] = (double)p.entries.Count, ["log"] = h.log.ToList() };
            var p2 = new MatchHeadlessPacer(h);
            p2.Add(new PacerEntry { battle = new RunnerFakeBattle { finishAt = 5000 } });
            p2.Stop();
            got["pacer.stop"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["entries"] = (double)p2.entries.Count, ["stopped"] = p2.stopped, ["log"] = h.log.ToList() };
        }
        {
            var h = new RunnerHost();
            var p = new MatchHeadlessPacer(h);
            var fb = new RunnerFakeBattle { fieldId = "b1", finishAt = 5000, crashAt = 3 };
            var e1 = p.Add(new PacerEntry { battle = fb, onDone = _ => h.log.Add(new List<object> { "done", "b1" }) });
            p.SkipTo(e1, 1);
            got["pacer.crash"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["steps"] = (double)fb.steps, ["finished"] = fb.finished, ["done"] = e1.done, ["log"] = h.log.ToList(),
            };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchfieldrunner." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchfieldrunner." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchfieldrunner 对拍 " + n + " 项");
    }
}

