// Stronghold.Sim.Parity / MatchPauseParity.cs
//
// server/match/match/pause.js（MatchPause）的对拍：假时钟 + 假定时器 + 可控场地表，重放 dump 里的场景。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakePauseTimer
    {
        public int Id;
        public double Due;
        public Action Fn;
    }

    sealed class FakePauseField : IMatchPauseField
    {
        public int Index;
        public bool Cc { get; set; }
        public bool Live { get; set; }
        public bool Done { get; set; }
        public string Mode { get; set; }
        public object DeadlineTimer { get; set; }
        public object DoneTimer { get; set; }
        public bool RearmDeadline { get; set; }
        public bool RearmRelease { get; set; }
        public double StartAt { get; set; }
        public double LastProgressAt { get; set; }
    }

    sealed class FakePauseHost : IMatchPauseHost
    {
        public List<object> Log = new List<object>();
        public List<FakePauseField> FieldList = new List<FakePauseField>();
        public List<FakePauseTimer> Timers = new List<FakePauseTimer>();
        public double T;
        int seq;
        public bool IsSolo { get; set; }
        public string Phase { get; set; }
        public bool Paused { get; set; }
        public double PausedAt { get; set; }
        public double PausedMs { get; set; }
        public bool FinalEnding { get; set; }
        public List<IMatchPauseField> Fields => FieldList.Cast<IMatchPauseField>().ToList();
        public double Now => T;
        public double Deadline { get; set; }
        public double OvertimeAt { get; set; }
        public double? BossStartAt { get; set; }
        public object BossClock { get; set; }
        public bool BossClockOn { get; set; }
        public void Cancel(object handle)
        {
            if (handle == null) return;
            var t = (FakePauseTimer)handle;
            Log.Add(new List<object> { "cancel", (double)t.Id });
            Timers.Remove(t);
        }
        public object Later(double ms, Action fn)
        {
            var t = new FakePauseTimer { Id = ++seq, Due = T + ms, Fn = fn };
            Timers.Add(t);
            Log.Add(new List<object> { "later", (double)t.Id, ms });
            return t;
        }
        public void MarkPublic() => Log.Add(new List<object> { "public" });
        public void ArmDeadline(IMatchPauseField f)
        {
            var ff = (FakePauseField)f;
            Log.Add(new List<object> { "armDeadline", (double)ff.Index });
            ff.DeadlineTimer = Later(50, () => { ff.DeadlineTimer = null; Log.Add(new List<object> { "deadlineFire" }); });
        }
        public void ArmRelease(IMatchPauseField f)
        {
            var ff = (FakePauseField)f;
            Log.Add(new List<object> { "armRelease", (double)ff.Index });
            ff.DoneTimer = Later(60, () => { ff.DoneTimer = null; Log.Add(new List<object> { "releaseFire" }); });
        }
        public void BossClockTick() => Log.Add(new List<object> { "bossTick" });
    }

    static void CompareMatchPause(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var scenarios = ((List<object>)P["scenarios"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var sc in scenarios)
        {
            string name = sc["name"] as string;
            var host = new FakePauseHost
            {
                IsSolo = sc["isSolo"] is bool solo && solo,
                Phase = sc["phase"] as string,
                FinalEnding = sc["finalEnding"] is bool fe && fe,
                Deadline = Json.Num(sc["deadline"]),
                OvertimeAt = Json.Num(sc["overtimeAt"]),
                BossStartAt = sc["bossStartAt"] == null ? (double?)null : Json.Num(sc["bossStartAt"]),
                BossClockOn = sc["bossClockOn"] is bool bco && bco,
            };
            int idx = 0;
            foreach (var fs in ((List<object>)sc["fields"]).Cast<Dictionary<string, object>>())
            {
                host.FieldList.Add(new FakePauseField
                {
                    Index = idx++,
                    Cc = !(fs.TryGetValue("cc", out var cc) && cc is bool ccb && !ccb),
                    Live = fs.TryGetValue("live", out var lv) && lv is bool lvb && lvb,
                    Done = fs.TryGetValue("done", out var dn) && dn is bool dnb && dnb,
                    Mode = fs.TryGetValue("mode", out var md) ? md as string : "client",
                    StartAt = fs.TryGetValue("startAt", out var sa) ? Json.Num(sa) : 0,
                    LastProgressAt = fs.TryGetValue("lastProgressAt", out var lp) ? Json.Num(lp) : 0,
                });
            }

            foreach (var op in ((List<object>)sc["ops"]).Cast<Dictionary<string, object>>())
            {
                string kind = op["op"] as string;
                switch (kind)
                {
                    case "tick":
                        host.T += Json.Num(op["ms"]);
                        break;
                    case "pause":
                        host.Log.Add(new List<object> { "pause", op["on"], MatchPause.SetPause(host, null, op["on"] is bool on && on) });
                        break;
                    case "clear":
                        MatchPause.ClearPause(host);
                        host.Log.Add(new List<object> { "clear" });
                        break;
                    case "now":
                        host.Log.Add(new List<object> { "now", MatchPause.ClockNow(host) });
                        break;
                    case "bossClock":
                        host.BossClock = host.Later(Json.Num(op["ms"]), () => { host.BossClock = null; host.Log.Add(new List<object> { "bossFire" }); });
                        break;
                    case "fieldTimer":
                    {
                        var f = host.FieldList[(int)Json.Num(op["idx"])];
                        double ms = Json.Num(op["ms"]);
                        if (op["which"] as string == "deadline")
                            f.DeadlineTimer = host.Later(ms, () => { f.DeadlineTimer = null; host.Log.Add(new List<object> { "deadlineFire", (double)f.Index }); });
                        else
                            f.DoneTimer = host.Later(ms, () => { f.DoneTimer = null; host.Log.Add(new List<object> { "releaseFire", (double)f.Index }); });
                        break;
                    }
                    case "field":
                    {
                        var f = host.FieldList[(int)Json.Num(op["idx"])];
                        switch (op["key"] as string)
                        {
                            case "rearmDeadline": f.RearmDeadline = op["value"] is bool a && a; break;
                            case "rearmRelease": f.RearmRelease = op["value"] is bool b && b; break;
                            case "done": f.Done = op["value"] is bool c && c; break;
                            case "live": f.Live = op["value"] is bool d && d; break;
                            default: throw new Exception("field key " + op["key"]);
                        }
                        break;
                    }
                    case "fire":
                    {
                        int guard = 0;
                        for (;;)
                        {
                            int i = host.Timers.FindIndex(x => x.Due <= host.T);
                            if (i < 0 || guard++ > 500) break;
                            var t = host.Timers[i];
                            host.Timers.RemoveAt(i);
                            host.Log.Add(new List<object> { "fire", (double)t.Id });
                            t.Fn();
                        }
                        break;
                    }
                    case "state":
                        host.Log.Add(new List<object> { "state", PauseSnapshot(host) });
                        break;
                    default:
                        throw new Exception("unknown op " + kind);
                }
            }

            got["scenario." + name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.Log,
                ["final"] = PauseSnapshot(host),
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchpause." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchpause." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchpause 对拍 " + n + " 项");
    }

    static Dictionary<string, object> PauseSnapshot(FakePauseHost host)
    {
        var fields = host.FieldList.Select(f => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["cc"] = f.Cc,
            ["live"] = f.Live,
            ["done"] = f.Done,
            ["mode"] = f.Mode,
            ["startAt"] = f.StartAt,
            ["lastProgressAt"] = f.LastProgressAt,
            ["deadlineTimer"] = f.DeadlineTimer is FakePauseTimer dt ? (object)(double)dt.Id : null,
            ["doneTimer"] = f.DoneTimer is FakePauseTimer dn ? (object)(double)dn.Id : null,
            ["rearmDeadline"] = f.RearmDeadline,
            ["rearmRelease"] = f.RearmRelease,
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["paused"] = host.Paused,
            ["pausedAt"] = host.PausedAt,
            ["pausedMs"] = host.PausedMs,
            ["deadline"] = host.Deadline,
            ["overtimeAt"] = host.OvertimeAt,
            ["bossStartAt"] = host.BossStartAt.HasValue ? (object)host.BossStartAt.Value : null,
            ["bossClock"] = host.BossClock is FakePauseTimer bc ? (object)(double)bc.Id : null,
            ["timers"] = host.Timers.Select(t => (object)(double)t.Id).ToList(),
            ["fields"] = fields,
        };
    }
}
