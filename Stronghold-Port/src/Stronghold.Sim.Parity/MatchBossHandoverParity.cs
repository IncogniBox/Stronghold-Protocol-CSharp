// Stronghold.Sim.Parity / MatchBossHandoverParity.cs
//
// server/match/match/bossRounds.js 的 `_bossServerRun` / `_bossHandover` 对拍（第 587 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BossRunBattle : IMatchSimBattle
    {
        public int finishAt = 3;
        public int steps;
        public double time;
        public bool finished;
        public bool withResult = true;
        public readonly List<string> hooks = new List<string>();
        public bool Finished => finished;
        public double Time => time;
        public double TickCount => steps;
        public double Total => 0;
        public double Killed => steps;
        public double? Resolved => steps;
        public string Kind => "boss";
        public string FieldId => null;
        public void Step()
        {
            steps++;
            time = steps / 30.0;
            if (steps >= finishAt) finished = true;
        }
        public void ForceEnd(string reason) => finished = true;
        public Dictionary<string, object> Result()
            => withResult
                ? KitShared.M("time", time, "perPlayer", KitShared.M("p0", KitShared.M("killed", (double)steps)))
                : new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> Snapshot() => KitShared.M();
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => null;
    }

    sealed class BossFakePacer : MatchHeadlessPacer
    {
        public readonly List<object> log = new List<object>();
        public readonly List<PacerEntry> added = new List<PacerEntry>();
        public BossFakePacer(IMatchFieldRunnerHost h) : base(h) { }
        public override PacerEntry Add(PacerEntry entry)
        {
            log.Add(new List<object> { "add", null });
            added.Add(entry);
            return entry;
        }
        public override void SkipTo(PacerEntry entry, double gt, double budgetTicks = double.PositiveInfinity)
        {
            log.Add(new List<object>
            {
                "skipTo", gt,
                double.IsInfinity(budgetTicks) ? (object)"inf" : budgetTicks,
            });
        }
    }

    sealed class BossRunHost : IMatchBossRunHost, IMatchFieldRunnerHost
    {
        public IMatchGameData Gd => null;
        public double elapsed;
        public double FieldElapsed(Dictionary<string, object> f) => elapsed;
        public MatchFinalAssault.SharedBossPool pool;
        public IMatchBossPool BossPool { get => pool; set => pool = value as MatchFinalAssault.SharedBossPool; }
        public string FinalEnding { get; set; }
        public double? TeamLp { get; set; } = 100;
        public bool ClientCombat => true;
        public string Phase { get; set; } = "FINAL_ASSAULT";
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public bool Disposed => false;
        public bool Ended => false;
        public object BossPubTimer { get; set; }
        public double BossPubAt { get; set; }
        public double OvertimeApplied { get; set; }
        public double OvertimeStartReal { get; set; } = 150;
        public double Now() => 1000;
        public object Later(double delayMs, Action action) => "t" + delayMs;
        public void BossPublic() { }
        public void SyncTeamLp() { }
        public readonly List<object> log = new List<object>();
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public List<MatchPlayerState> AlivePlayers() => new List<MatchPlayerState>();

        public IMatchFieldRunnerHost RunnerHost => this;
        public string RoomCode => "R1";
        public bool VirtualScheduler { get; set; }
        public MatchHeadlessPacer Pacer { get; set; }
        public BossRunBattle battle;
        public string next;
        public string AuthorityFor(Dictionary<string, object> f, string exclude) => next;
        public void SendTo(string playerId, Dictionary<string, object> payload)
            => log.Add(new List<object> { "send", playerId, KitShared.Get(payload, "t"), KitShared.Get(payload, "fieldId"), KitShared.Get(payload, "reason") });
        public void SendStart(string playerId, Dictionary<string, object> f)
            => log.Add(new List<object> { "start", playerId, KitShared.Get(f, "fieldId") });
        public void RunOnServer(Dictionary<string, object> f, string why)
            => log.Add(new List<object> { "runOnServer", KitShared.Get(f, "fieldId"), why });
        public bool withResult = true;
        public IMatchSimBattle SpecBattle(Dictionary<string, object> spec, object sharedBoss)
            => battle = new BossRunBattle { finishAt = finishAt, withResult = withResult };
        public int finishAt = 3;
        public void HookBossLeaks(Dictionary<string, object> f, IMatchSimBattle b)
        {
            if (b is BossRunBattle bb) { bb.hooks.Add("enemyLeak"); bb.hooks.Add("lpLoss"); }
        }
        public void FieldDone(Dictionary<string, object> f)
        {
            f["done"] = true;
            log.Add(new List<object> { "fieldDone", KitShared.Get(f, "fieldId") });
        }
        public void CheckFinalEnd() => log.Add(new List<object> { "checkFinalEnd" });
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });

        // IMatchFieldRunnerHost
        public object SetInterval(Action action, double ms) => "i1";
        public void ClearInterval(object handle) { }
        public bool InstantScheduler => true;
        public bool Paused => false;
        public double GameSpeed => 2;
        public void Guard(Action action) => action();
        public object Later0(Action action) => "t0";
        public List<string> WatchersOf(string fieldId) => new List<string>();
        public void SendTo(string playerId, object payload) { }
    }

    static void CompareMatchBossHandover(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Field(Dictionary<string, object> over = null)
        {
            var f = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true, ["fieldId"] = "b1", ["kind"] = "boss", ["players"] = new List<object> { "p0" },
                ["battleId"] = "b.b1", ["done"] = false, ["mode"] = "client", ["authority"] = "p0",
                ["demoted"] = new HashSet<string>(StringComparer.Ordinal),
                ["bossAcked"] = 0.0, ["bossBy"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["bossReported"] = null, ["lpAcked"] = 0.0, ["lpCum"] = 0.0, ["lpReported"] = 0.0,
                ["leaksBy"] = null, ["heldResult"] = null, ["result"] = null, ["resultSource"] = null,
                ["battle"] = null, ["credit"] = null,
                ["spec"] = KitShared.M("fieldId", "b1", "kind", "boss"),
                ["startAt"] = 0.0, ["endGt"] = null, ["lastProgressAt"] = 0.0,
            };
            if (over != null) foreach (var kv in over) f[kv.Key] = kv.Value;
            return f;
        }

        BossRunHost MkHost(MatchFinalAssault.SharedBossPool pool, bool virtualTime = false)
        {
            var h = new BossRunHost { BossPool = pool, VirtualScheduler = virtualTime };
            h.Pacer = new BossFakePacer(h);
            return h;
        }

        // ---- _bossServerRun ----------------------------------------------------------------------------------------
        {
            var h = MkHost(new MatchFinalAssault.SharedBossPool(1000));
            var f = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["bossAcked"] = 5.0, ["bossBy"] = KitShared.M("p0", 5.0) });
            MatchBossRounds.BossServerRun(h, f);
            var entry = ((BossFakePacer)h.Pacer).added[0];
            entry.onDone(entry);
            got["server.run"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(),
                ["pacer"] = ((BossFakePacer)h.Pacer).log.ToList(),
                ["hooks"] = h.battle.hooks.Cast<object>().ToList(),
                ["f"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["result"] = f["result"], ["resultSource"] = f["resultSource"],
                    ["credit"] = f["credit"] != null, ["lpCum"] = f["lpCum"],
                    ["done"] = Json.Truthy(f["done"]),
                },
            };
        }
        {
            var h = MkHost(new MatchFinalAssault.SharedBossPool(1000));
            h.elapsed = 10;
            MatchBossRounds.BossServerRun(h, Field());
            got["server.catchup"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pacer"] = ((BossFakePacer)h.Pacer).log.ToList(),
                ["entries"] = (double)((BossFakePacer)h.Pacer).added.Count,
            };
            var v = MkHost(new MatchFinalAssault.SharedBossPool(1000), true);
            v.elapsed = 10;
            MatchBossRounds.BossServerRun(v, Field());
            got["server.catchupVirtual"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["pacer"] = ((BossFakePacer)v.Pacer).log.ToList() };
        }
        {
            var h = MkHost(new MatchFinalAssault.SharedBossPool(1000));
            h.withResult = false;
            var f = Field();
            MatchBossRounds.BossServerRun(h, f);
            var entry = ((BossFakePacer)h.Pacer).added[0];
            entry.onDone(entry);
            got["server.synthetic"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["result"] = f["result"] };
        }

        // ---- _bossHandover -----------------------------------------------------------------------------------------
        {
            var h = MkHost(new MatchFinalAssault.SharedBossPool(1000));
            h.next = "p1";
            var f = Field();
            MatchBossRounds.BossHandover(h, f, "left", true);
            got["handover.partner"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["authority"] = f["authority"],
                ["demoted"] = ((HashSet<string>)f["demoted"]).OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                ["lastProgressAt"] = f["lastProgressAt"],
            };
        }
        {
            var h = MkHost(new MatchFinalAssault.SharedBossPool(1000));
            h.next = null;
            var f = Field();
            MatchBossRounds.BossHandover(h, f, "silent", false);
            got["handover.server"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["authority"] = f["authority"] };
        }
        {
            var h = MkHost(new MatchFinalAssault.SharedBossPool(1000));
            h.next = "p1";
            var guards = new List<Dictionary<string, object>>
            {
                Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["done"] = true }),
                Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["heldResult"] = KitShared.M("time", 1.0) }),
                Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["mode"] = "server" }),
            };
            foreach (var f in guards) MatchBossRounds.BossHandover(h, f, "left", true);
            got["handover.guards"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(),
                ["authorities"] = guards.Select(f => f["authority"]).ToList(),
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
                Fail("matchbosshandover." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbosshandover." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchbosshandover 对拍 " + n + " 项");
    }
}
