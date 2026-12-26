// Stronghold.Sim.Parity / MatchFieldRunParity.cs
//
// server/match/fields.js 的无头作业（DeadBattle / timelineSample / timelineAt / HeadlessJob / runHeadless）对拍（第 582 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeSimBattle : IMatchSimBattle
    {
        public string kind = "normal";
        public string fieldId = "f";
        public double time;
        public double total = 10;
        public double killed;
        public double resolved;
        public bool finished;
        public int finishAt = 3;
        public int? crashAt;
        public bool noResult;
        public int steps;
        public Action beforeStep;
        public bool Finished => finished;
        public double Time => time;
        public double TickCount => steps;
        public double Total => total;
        public double Killed => killed;
        public double? Resolved => resolved;
        public string Kind => kind;
        public string FieldId => fieldId;
        public void Step()
        {
            beforeStep?.Invoke();
            steps++;
            if (crashAt != null && steps >= crashAt.Value) throw new Exception("boom");
            time = steps / 30.0;
            killed = Math.Min(total, steps);
            resolved = killed;
            if (steps >= finishAt) finished = true;
        }
        public void ForceEnd(string reason) => finished = true;
        public Dictionary<string, object> Result()
        {
            if (noResult) return new Dictionary<string, object>(StringComparer.Ordinal);
            return KitShared.M("time", time, "perPlayer", KitShared.M("p0", KitShared.M("killed", killed, "total", total)));
        }
        public Dictionary<string, object> Snapshot() => KitShared.M("fieldId", fieldId, "t", time, "units", KitShared.L(),
            "dp", 0.0, "killed", killed, "total", total, "resolved", resolved);
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => null;
    }

    sealed class SliceHost : MatchTestTrace.ITestSliceHost
    {
        public bool Test => true;
        public int? SliceBudget => 0;
        public int SliceCount { get; set; }
    }

    static void CompareMatchFieldRun(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        object JobSum(MatchHeadlessJob job)
        {
            var output = job.Output();
            var tl = output != null ? output["timeline"] as List<object> : job.timeline;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["done"] = job.done,
                ["crashed"] = job.crashed,
                ["n"] = (double)job.n,
                ["timelineLen"] = (double)tl.Count,
                ["last"] = tl[tl.Count - 1],
                ["result"] = output != null ? output["result"] : null,
                ["outKeys"] = output != null ? output.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList() : null,
            };
        }
        Dictionary<string, object> WithRet(bool ret, MatchHeadlessJob job)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["ret"] = ret };
            foreach (var kv in (Dictionary<string, object>)JobSum(job)) d[kv.Key] = kv.Value;
            return d;
        }

        // ---- DeadBattle --------------------------------------------------------------------------------------------
        {
            var dead = new MatchDeadBattle(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = "d1", ["kind"] = "unite",
                ["rect"] = KitShared.M("r0", 1.0, "r1", 2.0, "c0", 3.0, "c1", 4.0),
                ["stageId"] = "s1",
                ["players"] = KitShared.L(KitShared.M("playerId", "p0"), KitShared.M("playerId", "p1")),
            }, "timeout");
            got["dead.result"] = dead.Result();
            got["dead.meta"] = new List<object>
            {
                dead.Snapshot(), dead.FieldMeta(), dead.Finished, dead.Time, dead.tickCount, dead.errorCount,
            };
        }

        // ---- timelineSample / timelineAt ---------------------------------------------------------------------------
        {
            var b = new FakeSimBattle { total = 10, finishAt = 100, time = 5, killed = 4, resolved = 6 };
            got["sample.0"] = MatchFieldRun.TimelineSample(b);
            b.resolved = double.NaN;
            got["sample.1"] = MatchFieldRun.TimelineSample(b);
            b.resolved = 99;
            got["sample.2"] = MatchFieldRun.TimelineSample(b);
            var tl = new List<object>
            {
                new List<object> { 0.0, 0.0, 0.0, null },
                new List<object> { 1.0, 2.0, 3.0, 2.0 },
                new List<object> { 3.0, 4.0, 5.0, 4.0 },
            };
            got["at.0"] = MatchFieldRun.TimelineAt(tl, 2.5);
            got["at.1"] = MatchFieldRun.TimelineAt(tl, 99);
            got["at.2"] = MatchFieldRun.TimelineAt(new List<object>(), 5);
            got["at.3"] = MatchFieldRun.TimelineAt(tl, 1);
        }

        // ---- HeadlessJob -------------------------------------------------------------------------------------------
        {
            var job = new MatchHeadlessJob(new FakeSimBattle { finishAt = 3 });
            bool ret = job.Run(double.PositiveInfinity);
            got["job.run"] = WithRet(ret, job);
        }
        {
            var fb = new FakeSimBattle { finishAt = 40 };
            int clk = 0;
            fb.beforeStep = () => clk++;
            var job = new MatchHeadlessJob(fb);
            bool first = job.Run(8, () => clk);
            bool second = job.Run(8, () => clk);
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["first"] = first, ["second"] = second };
            foreach (var kv in (Dictionary<string, object>)JobSum(job)) d[kv.Key] = kv.Value;
            got["job.slice"] = d;
        }
        {
            var errs = new List<object>();
            var job = new MatchHeadlessJob(new FakeSimBattle { crashAt = 2, finishAt = 99 },
                e => errs.Add(e.Message));
            job.Run(double.PositiveInfinity);
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["errs"] = errs };
            foreach (var kv in (Dictionary<string, object>)JobSum(job)) d[kv.Key] = kv.Value;
            got["job.crash"] = d;
        }
        {
            var job = new MatchHeadlessJob(new FakeSimBattle { finishAt = 2, noResult = true }, null,
                new List<string> { "p0", "p1" });
            job.Run(double.PositiveInfinity);
            got["job.noResult"] = JobSum(job);
        }
        {
            var job = new MatchHeadlessJob(new FakeSimBattle { finishAt = 100 });
            var control = MatchTestTrace.TestSlice(new SliceHost());
            bool ret = job.Run(double.PositiveInfinity, null, control);
            got["job.replay"] = WithRet(ret, job);
        }
        {
            var outd = MatchFieldRun.RunHeadless(new FakeSimBattle { finishAt = 5 }, null, new List<string> { "p0" });
            var tl = outd["timeline"] as List<object>;
            got["job.headless"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["keys"] = outd.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                ["crashed"] = outd["crashed"],
                ["timelineLen"] = (double)tl.Count,
                ["last"] = tl[tl.Count - 1],
                ["result"] = outd["result"],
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
                Fail("matchfieldrun." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchfieldrun." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchfieldrun 对拍 " + n + " 项");
    }
}

