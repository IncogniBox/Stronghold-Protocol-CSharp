// Stronghold.Sim.Parity / MatchClientCombatStopParity.cs
//
// server/match/match/clientCombat.js 的 `_stopClientCombat` / `_armProgressTicker` / `_authorityLost` 对拍（第 580 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class CcStopTimer
    {
        public string id;
        public double delay;
        public Action action;
    }

    sealed class CcStopHost : IMatchClientCombatStopHost, IMatchClientCombatLostHost
    {
        public IMatchGameData Gd => null;
        public string BattlePrefix => "b";
        public int Round => 1;
        public int NextBattleSeq() => 0;
        public string BattleContent => "kits";
        public List<object> WorkshopKitModules => new List<object>();
        public List<object> WorkshopBattleModules => new List<object>();
        public Dictionary<string, object> Mods => new Dictionary<string, object>(StringComparer.Ordinal);
        public object Rules => null;
        public string MorphPairing => "official";
        public string Cs => "cs";
        public string Vs => "vs";
        public double Now() => 0;
        public double ClockNow() => 0;
        public double GameSpeed => 2;
        public Dictionary<string, MatchPlayerState> Players => new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public bool IsSpectator(string pid) => false;
        public Dictionary<string, object> SpectatorSpec(Dictionary<string, object> f) => null;

        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public string Phase { get; set; } = "";
        public bool Paused => false;
        public bool InstantScheduler { get; set; }

        public object ProgressTimer { get; set; }
        public object BossClock { get; set; }
        public bool BossClockOn { get; set; }
        public object BossPubTimer { get; set; }
        public object PoolTimer { get; set; }
        public bool NoPacer { get; set; }

        public readonly List<object> log = new List<object>();
        public readonly List<CcStopTimer> timers = new List<CcStopTimer>();
        int seq;

        public object Later(double delayMs, Action action)
        {
            var t = new CcStopTimer { id = "t" + (++seq), delay = delayMs, action = action };
            timers.Add(t);
            return t;
        }

        public void Cancel(object timer)
        {
            if (timer is CcStopTimer t) log.Add(new List<object> { "cancel", t.id });
            else if (timer != null) log.Add(new List<object> { "cancel", timer });
        }

        public void StopPacer() { if (!NoPacer) log.Add(new List<object> { "pacerStop" }); }
        public void SyncTeamLp() => log.Add(new List<object> { "syncTeamLp" });
        public void ClearPause() => log.Add(new List<object> { "clearPause" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void RunOnServer(Dictionary<string, object> f, string reason)
            => log.Add(new List<object> { "runOnServer", KitShared.Get(f, "fieldId"), reason });
        public void BossHandover(Dictionary<string, object> f, string why)
            => log.Add(new List<object> { "bossHandover", KitShared.Get(f, "fieldId"), why });
        public void FinishCombat(Func<Dictionary<string, object>, Dictionary<string, object>> resultOf) { }
        public void FinishUniteClient() { }
        public void FinishFinal(bool hidden, Func<Dictionary<string, object>, Dictionary<string, object>> resultOf) { }
    }

    static void CompareMatchClientCombatStop(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Field(string id, string kind = "normal", bool done = false,
            string mode = "client", string authority = "p0", bool verifyJob = false, bool cc = true,
            string deadline = null, string doneTimer = null, string wait = null, string slice = null,
            string verify = null, bool job = false, object timeline = null)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = cc, ["fieldId"] = id, ["kind"] = kind, ["players"] = new List<object> { "p0" },
                ["battleId"] = "b." + id, ["done"] = done, ["mode"] = mode, ["authority"] = authority,
                ["verifyJob"] = verifyJob ? new Dictionary<string, object>(StringComparer.Ordinal) : null,
                ["deadlineTimer"] = deadline, ["doneTimer"] = doneTimer, ["waitTimer"] = wait,
                ["sliceTimer"] = slice, ["verifyTimer"] = verify,
                ["job"] = job ? new Dictionary<string, object>(StringComparer.Ordinal) : null,
                ["timeline"] = timeline,
                ["progress"] = KitShared.M("gt", 0.0, "killed", 0.0, "total", 3.0, "leaks", 0.0, "resolved", null),
            };

        object FieldSum(Dictionary<string, object> f) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["deadline"] = KitShared.Get(f, "deadlineTimer"),
            ["done"] = KitShared.Get(f, "doneTimer"),
            ["wait"] = KitShared.Get(f, "waitTimer"),
            ["slice"] = KitShared.Get(f, "sliceTimer"),
            ["verify"] = KitShared.Get(f, "verifyTimer"),
            ["job"] = KitShared.Get(f, "job"),
            ["verifyJob"] = KitShared.Get(f, "verifyJob"),
        };

        object State(CcStopHost m)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["progress"] = m.ProgressTimer is CcStopTimer pt ? pt.id : null,
                ["bossClock"] = m.BossClock is CcStopTimer bt ? bt.id : null,
                ["bossClockOn"] = m.BossClockOn,
                ["bossPub"] = m.BossPubTimer is CcStopTimer bp ? bp.id : null,
                ["pool"] = m.PoolTimer is CcStopTimer pl ? pl.id : null,
                ["fields"] = m.Fields.Select(FieldSum).ToList(),
            };

        object TimerBriefs(CcStopHost m)
            => m.timers.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = t.id, ["delay"] = t.delay,
            }).ToList();

        // ---- _stopClientCombat -------------------------------------------------------------------------------------
        {
            var fields = new List<Dictionary<string, object>>
            {
                Field("n1", deadline: "d1", doneTimer: "d2"),
                Field("u1", wait: "w1", slice: "s1", verify: "v1", job: true, verifyJob: true),
            };
            var h = new CcStopHost
            {
                Fields = fields,
                ProgressTimer = new CcStopTimer { id = "p1" },
                BossClock = new CcStopTimer { id = "c1" },
                BossClockOn = true,
                BossPubTimer = new CcStopTimer { id = "b1" },
                PoolTimer = new CcStopTimer { id = "q1" },
            };
            MatchClientCombat.StopClientCombat(h);
            got["stop.log"] = h.log.ToList();
            got["stop.state"] = State(h);
        }
        {
            var fields = new List<Dictionary<string, object>> { Field("n2") };
            var h = new CcStopHost { Fields = fields, NoPacer = true };
            MatchClientCombat.StopClientCombat(h);
            got["stop.empty"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["state"] = State(h),
            };
        }

        // ---- _armProgressTicker ------------------------------------------------------------------------------------
        {
            var fields = new List<Dictionary<string, object>>
            {
                Field("n3", mode: "server", timeline: new List<object> { KitShared.M("gt", 1.0) }),
            };
            var h = new CcStopHost { Fields = fields };
            MatchClientCombat.ArmProgressTicker(h);
            got["ticker.arm"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["timers"] = TimerBriefs(h), ["state"] = State(h),
            };
            h.timers[0].action();
            got["ticker.tick"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["timers"] = TimerBriefs(h), ["state"] = State(h),
            };
        }
        {
            var fields = new List<Dictionary<string, object>> { Field("n4") };
            var h = new CcStopHost { Fields = fields };
            MatchClientCombat.ArmProgressTicker(h);
            h.timers[0].action();
            got["ticker.idle"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["timers"] = TimerBriefs(h), ["state"] = State(h),
            };
        }
        {
            var fields = new List<Dictionary<string, object>>
            {
                Field("n5", mode: "server", timeline: new List<object> { KitShared.M() }),
            };
            var h = new CcStopHost { Fields = fields, InstantScheduler = true };
            MatchClientCombat.ArmProgressTicker(h);
            got["ticker.instant"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["timers"] = (double)h.timers.Count, ["state"] = State(h),
            };
        }
        {
            var fields = new List<Dictionary<string, object>>
            {
                Field("n6", mode: "server", timeline: new List<object> { KitShared.M() }),
            };
            var h = new CcStopHost { Fields = fields, ProgressTimer = new CcStopTimer { id = "p9" } };
            MatchClientCombat.ArmProgressTicker(h);
            got["ticker.armed"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["timers"] = (double)h.timers.Count, ["state"] = State(h),
            };
        }

        // ---- _authorityLost ----------------------------------------------------------------------------------------
        {
            var fields = new List<Dictionary<string, object>>
            {
                Field("n7"),
                Field("b7", kind: "boss"),
                Field("h7", kind: "hidden"),
                Field("n8", done: true),
                Field("n9", authority: "p1"),
                Field("n10", mode: "server"),
                Field("n11", verifyJob: true),
                Field("x12", cc: false),
            };
            var h = new CcStopHost { Fields = fields };
            MatchClientCombat.AuthorityLost(h, new MatchPlayerState { playerId = "p0" }, "left");
            got["lost.log"] = h.log.ToList();
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchccstop." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchccstop." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchccstop 对拍 " + n + " 项");
    }
}


