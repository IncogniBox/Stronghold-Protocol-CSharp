// Stronghold.Sim.Parity / MatchSchedulerParity.cs
//
// server/match/scheduler.js（VirtualScheduler）与 server/match/match/common.js 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchScheduler(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> Strings(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();
        static Dictionary<string, object> Snap(VirtualScheduler s) => KitShared.M(
            "now", s.Now(), "executed", (double)s.executed, "pending", (double)s.Pending(),
            "nextAt", s.NextAt() == null ? (object)null : s.NextAt().Value,
            "errors", Strings(s.errors.Select(e => e.Message)));

        // ---- common.js ----
        Put("flow.OK", MatchCommon.Ok());
        Put("flow.fail", MatchCommon.Fail("E_CODE"));
        Put("flow.failDetail", MatchCommon.Fail("E_CODE", "why"));
        Put("flow.DELAYS", new Dictionary<string, object>(MatchCommon.DELAYS, StringComparer.Ordinal));
        Put("flow.consts", KitShared.M(
            "FLOW_TICKER_PRIORITY", (double)MatchCommon.FLOW_TICKER_PRIORITY,
            "BOSS_CLOCK_MS", MatchCommon.BOSS_CLOCK_MS,
            "BAND_TURN_SECONDS", MatchCommon.BAND_TURN_SECONDS));

        // ---- VirtualScheduler ----
        var log = new List<object>();
        var s = new VirtualScheduler(1000, false);
        Put("vsock.flags", KitShared.M("virtual", s.Virtual, "instant", s.instant));
        Put("vsock.init", Snap(s));
        s.SetTimeout(() => log.Add(KitShared.L("a", s.Now())), 100);
        var iv = s.SetInterval(() => log.Add(KitShared.L("iv", s.Now())), 50);
        s.SetTimeout(() => log.Add(KitShared.L("b", s.Now())), 0);
        s.SetTimeout(() => throw new Exception("boom"), 10);
        Put("vsock.queued", Snap(s));
        s.Advance(49);
        Put("vsock.advance49", Merge(log, Snap(s)));
        s.Advance(60);
        Put("vsock.advance109", Merge(log, Snap(s)));
        s.ClearInterval(iv);
        Put("vsock.clearInterval", Snap(s));
        s.Advance(200);
        Put("vsock.advance309", Merge(log, Snap(s)));

        var s2 = new VirtualScheduler(0);
        var h2 = s2.SetTimeout(() => log.Add(KitShared.L("never")), 50);
        s2.SetTimeout(() => log.Add(KitShared.L("after")), 80);
        s2.ClearTimeout(h2);
        Put("vsock.clearTimeout.before", Snap(s2));
        s2.RunNext();
        Put("vsock.clearTimeout.after", Merge(new List<object> { log[log.Count - 1] }, Snap(s2)));

        var s3 = new VirtualScheduler(0);
        var hits = new List<object>();
        object h3 = null;
        h3 = s3.SetInterval(() =>
        {
            hits.Add(s3.Now());
            if (hits.Count == 3) s3.ClearInterval(h3);
        }, 10);
        s3.RunAll();
        Put("vsock.intervalSelf", KitShared.M("hits", hits, "now", s3.Now(), "executed", (double)s3.executed,
            "pending", (double)s3.Pending(), "nextAt", s3.NextAt() == null ? (object)null : s3.NextAt().Value,
            "errors", Strings(s3.errors.Select(e => e.Message))));

        var s4 = new VirtualScheduler(10);
        foreach (var (k, ms) in new (string, double)[] { ("neg", -5), ("zero", 0), ("nan", double.NaN), ("huge", 5e9), ("str", 20) })
        {
            s4.SetTimeout(() => { }, ms);
            Put("vsock.clamp." + k, s4.NextAt() == null ? (object)null : s4.NextAt().Value);
            s4.RunNext();
        }

        var s5 = new VirtualScheduler(0);
        int n5 = 0;
        s5.SetTimeout(() => n5++, 5);
        s5.SetTimeout(() => n5++, 15);
        s5.SetTimeout(() => n5++, 25);
        bool okUntil = s5.RunUntil(() => n5 >= 2);
        Put("vsock.runUntil", KitShared.M("ok", okUntil, "n5", (double)n5, "now", s5.Now(),
            "executed", (double)s5.executed, "pending", (double)s5.Pending(),
            "nextAt", s5.NextAt() == null ? (object)null : s5.NextAt().Value,
            "errors", Strings(s5.errors.Select(e => e.Message))));
        int ran = s5.RunAll();
        Put("vsock.runAll", KitShared.M("n", (double)ran, "n5", (double)n5, "now", s5.Now(),
            "executed", (double)s5.executed, "pending", (double)s5.Pending(),
            "nextAt", s5.NextAt() == null ? (object)null : s5.NextAt().Value,
            "errors", Strings(s5.errors.Select(e => e.Message))));

        var s6 = new VirtualScheduler(0);
        s6.SetTimeout(() => log.Add(KitShared.L("disposed")), 1);
        s6.Dispose();
        Put("vsock.dispose", Snap(s6));
        Put("vsock.afterDispose", s6.SetTimeout(() => { }, 1));

        var s7 = new VirtualScheduler();
        Put("vsock.empty", Snap(s7));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchscheduler." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchscheduler." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchscheduler 对拍 " + n + " 项");
    }

    static Dictionary<string, object> Merge(List<object> log, Dictionary<string, object> snap)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["log"] = new List<object>(log) };
        foreach (var kv in snap) d[kv.Key] = kv.Value;
        return d;
    }
}
