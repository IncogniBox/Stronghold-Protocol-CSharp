// Stronghold.Sim.Parity / MatchClientCombatRunParity.cs
//
// server/match/match/clientCombat.js 的 `_specBattle` / `_sendStart` / `_runOnServer` 对拍（第 585 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class CcRunBattle : IMatchSimBattle
    {
        public string fieldId = "f";
        public string kind = "normal";
        public int finishAt = 3;
        public int steps;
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
            time = steps / 30.0;
            if (steps >= finishAt) finished = true;
        }
        public void ForceEnd(string reason) => finished = true;
        public Dictionary<string, object> Result()
            => KitShared.M("time", time, "perPlayer", KitShared.M("p0", KitShared.M("killed", (double)steps, "total", 10.0)));
        public Dictionary<string, object> Snapshot() => KitShared.M("fieldId", fieldId, "t", time);
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => null;
    }

    sealed class CcRunHost : IMatchClientCombatRunHost, MatchTestTrace.ITestSliceHost
    {
        public IMatchGameData Gd => null;
        public string BattlePrefix => "b";
        public int Round => 3;
        public int NextBattleSeq() => 0;
        public string BattleContent => "kits";
        public List<object> WorkshopKitModules => null;
        public List<object> WorkshopBattleModules => null;
        public Dictionary<string, object> Mods => null;
        public object Rules => null;
        public string MorphPairing => "official";
        public string Cs => "cs";
        public string Vs => "vs";
        public double Now() => 1000;
        public double ClockNow() => 1000;
        public double GameSpeed => 2;
        public Dictionary<string, MatchPlayerState> Players { get; set; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public bool IsSpectator(string pid) => Spectators.ContainsKey(pid ?? "");
        public Dictionary<string, object> SpectatorSpec(Dictionary<string, object> f) => f?["spec"] as Dictionary<string, object>;

        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public string Phase { get; set; } = "COMBAT";
        public bool Paused => false;
        public bool InstantScheduler => false;
        public object ProgressTimer { get; set; }
        public readonly List<(string id, double delay, Action action)> timers = new List<(string, double, Action)>();
        int seq;
        public object Later(double delayMs, Action action)
        {
            var id = "t" + (++seq);
            timers.Add((id, delayMs, action));
            return id;
        }
        public void Cancel(object timer) { }
        public void RunOnServer(Dictionary<string, object> f, string reason) { }
        public readonly List<object> log = new List<object>();
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void FinishCombat(Func<Dictionary<string, object>, Dictionary<string, object>> resultOf) { }
        public void FinishUniteClient() { }
        public void FinishFinal(bool hidden, Func<Dictionary<string, object>, Dictionary<string, object>> resultOf) { }

        public Dictionary<string, object> BattleOptsOwner { get; set; } = KitShared.M("ds", "DS", "battleContent", "kits");
        public Dictionary<string, MatchPlayerState> Spectators { get; set; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public string RoomCode => "R1";
        public double HeadlessSliceMs { get; set; } = double.PositiveInfinity;
        public bool Test { get; set; }
        public int? SliceBudget => Test ? 16 : (int?)null;
        public int SliceCount { get; set; }
        public MatchTestTrace.Slice TestSliceControl => MatchTestTrace.TestSlice(this);
        public int takeovers;
        public void CountTakeover() => takeovers++;
        public void LogInfo(string message) => log.Add(new List<object> { "info", message });
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });
        public bool SendMessage(string playerId, Dictionary<string, object> payload)
        {
            log.Add(new List<object>
            {
                "send", playerId, KitShared.Get(payload, "t"), KitShared.Get(payload, "fieldId"),
                KitShared.Get(payload, "reason"),
            });
            return true;
        }
        public void BossServerRun(Dictionary<string, object> f)
            => log.Add(new List<object> { "bossServerRun", KitShared.Get(f, "fieldId") });
    }

    static void CompareMatchClientCombatRun(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Field(string id, string kind = "normal")
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true, ["fieldId"] = id, ["kind"] = kind, ["players"] = new List<object> { "p0" },
                ["battleId"] = "b." + id, ["done"] = false, ["mode"] = "client", ["authority"] = "p0",
                ["spec"] = KitShared.M("fieldId", id, "kind", kind, "timeLimit", 60.0),
                ["startAt"] = 0.0, ["endGt"] = null, ["result"] = null, ["resultSource"] = null, ["timeline"] = null,
                ["job"] = null, ["sliceTimer"] = null, ["deadlineTimer"] = null, ["doneTimer"] = null,
                ["waitTimer"] = null, ["verifyJob"] = null,
                ["progress"] = KitShared.M("gt", 0.0, "killed", 0.0, "total", 3.0, "leaks", 0.0, "resolved", null),
            };

        object FieldSum(Dictionary<string, object> f)
        {
            var tl = KitShared.Get(f, "timeline") as List<object>;
            var res = KitShared.Get(f, "result") as Dictionary<string, object>;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["mode"] = KitShared.Get(f, "mode"),
                ["authority"] = KitShared.Get(f, "authority"),
                ["resultSource"] = KitShared.Get(f, "resultSource"),
                ["endGt"] = KitShared.Get(f, "endGt"),
                ["timelineLen"] = tl != null ? (object)(double)tl.Count : null,
                ["result"] = res != null
                    ? KitShared.M("time", KitShared.Get(res, "time"),
                        "perPlayer", (KitShared.Get(res, "perPlayer") as Dictionary<string, object>).Keys
                            .OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList())
                    : null,
                ["hasJob"] = KitShared.Get(f, "job") != null,
                ["doneTimer"] = f["doneTimer"] is string dt ? dt : null,
                ["sliceTimer"] = f["sliceTimer"] is string st ? st : null,
            };
        }

        MatchPlayerState Ps(string id, bool bot = false, bool left = false, bool connected = true)
            => new MatchPlayerState { playerId = id, seat = 0, isBot = bot, left = left, connected = connected };

        // ---- _specBattle 构造失败 ----------------------------------------------------------------------------------
        {
            var h = new CcRunHost();
            var b = MatchClientCombat.SpecBattle(h, null, null,
                _ => throw new Exception("createBattleFromSpec: spec required"));
            got["spec.err"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["isDead"] = b is MatchDeadBattle && b.Finished && ((MatchDeadBattle)b).errorCount == 1,
                ["reason"] = KitShared.Get(b.Result(), "reason"),
                ["fieldId"] = b.FieldId, ["kind"] = b.Kind, ["log"] = h.log.ToList(),
            };
        }

        // ---- _sendStart --------------------------------------------------------------------------------------------
        {
            var h = new CcRunHost();
            h.Players["p0"] = Ps("p0");
            h.Players["p1"] = Ps("p1", bot: true);
            h.Players["p2"] = Ps("p2", left: true);
            h.Players["p3"] = Ps("p3", connected: false);
            h.Spectators["p4"] = Ps("p4");
            var f = Field("n:p0");
            got["send"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["p0"] = MatchClientCombat.SendStart(h, "p0", f),
                ["p1"] = MatchClientCombat.SendStart(h, "p1", f),
                ["p2"] = MatchClientCombat.SendStart(h, "p2", f),
                ["p3"] = MatchClientCombat.SendStart(h, "p3", f),
                ["p4watch"] = MatchClientCombat.SendStart(h, "p4", f, true),
                ["p9"] = MatchClientCombat.SendStart(h, "p9", f),
                ["log"] = h.log.ToList(),
            };
        }

        // ---- _runOnServer（一口气） --------------------------------------------------------------------------------
        {
            var h = new CcRunHost();
            var f = Field("n:p0");
            h.Fields = new List<Dictionary<string, object>> { f };
            MatchClientCombat.RunOnServer(h, f, "timeout",
                _ => new CcRunBattle { fieldId = "n:p0", finishAt = 3 });
            got["run"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["f"] = FieldSum(f), ["takeovers"] = (double)h.takeovers, ["log"] = h.log.ToList(),
                ["timers"] = h.timers.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                { ["id"] = t.id, ["delay"] = t.delay }).ToList(),
                ["progressTimer"] = h.ProgressTimer,
            };
        }

        // ---- _runOnServer（Boss 分支） -----------------------------------------------------------------------------
        {
            var h = new CcRunHost();
            var f = Field("b1", "boss");
            MatchClientCombat.RunOnServer(h, f, "left", _ => throw new Exception("unused"));
            got["run.boss"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["f"] = FieldSum(f) };
        }

        // ---- _runOnServer（分片） ----------------------------------------------------------------------------------
        {
            var h = new CcRunHost { HeadlessSliceMs = 8, Test = true };
            var f = Field("n:p0");
            h.Fields = new List<Dictionary<string, object>> { f };
            MatchClientCombat.RunOnServer(h, f, "no-human",
                _ => new CcRunBattle { fieldId = "n:p0", finishAt = 40 });
            var fires = new List<object>();
            for (int i = 0; i < 8; i++)
            {
                int idx = h.timers.FindIndex(t => t.delay == 0);
                if (idx < 0) break;
                var t = h.timers[idx];
                h.timers.RemoveAt(idx);
                t.action();
                var tl = KitShared.Get(f, "timeline") as List<object>;
                fires.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = t.id, ["delay"] = t.delay,
                    ["timelineLen"] = tl != null ? (object)(double)tl.Count : null,
                    ["hasJob"] = KitShared.Get(f, "job") != null,
                });
            }
            got["run.slice"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["f"] = FieldSum(f), ["fires"] = fires, ["takeovers"] = (double)h.takeovers,
                ["log"] = h.log.Where(x => !(x is List<object> l && l.Count > 0 && Equals(l[0], "markPublic"))).ToList(),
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
                Fail("matchccrun." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchccrun." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchccrun 对拍 " + n + " 项");
    }
}

