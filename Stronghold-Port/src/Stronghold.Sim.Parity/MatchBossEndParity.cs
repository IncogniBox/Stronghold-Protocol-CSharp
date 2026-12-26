// Stronghold.Sim.Parity / MatchBossEndParity.cs
//
// server/match/match/bossRounds.js 的 `_bossClockTick` / `_checkFinalEnd` / `_endFinal` / `_broadcastPool`
// 对拍（第 588 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BossEndGd : IMatchGameData
    {
        public List<object> log;
        public int Difficulty => 3;
        public void Bans(out int core, out int addon) { core = 0; addon = 0; }
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string>();
        public Dictionary<string, object> Bond(string id) => null;
        public List<string> VisibleChess => new List<string>();
        public Dictionary<string, object> Chess(string id) => null;
        public int PoolCopies(string id) => 1;
        public int TierOf(string id) => 1;
        public List<string> ShopItemsByTier(int tier) => new List<string>();
        public Dictionary<string, object> Item(string id) => null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => false;
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> StandIn(string chessId) => null;
        public Dictionary<string, object> Boss(string id) => null;
        public Dictionary<string, object> Config => null;
        public string DifficultyName => "HARD";
        public bool IsSolo => false;
        public int? HiddenRound => null;
        public double BossPoolShare(double aliveCount) => 1;
        public double BossOvertimeDue(double gt, double? afterReal = null)
        {
            log?.Add(new List<object> { "overtime", gt, afterReal });
            return 0;
        }
    }

    sealed class BossEndBattle : IMatchSimBattle
    {
        public int forced;
        public bool Finished => false;
        public double Time => 0;
        public double TickCount => 0;
        public double Total => 0;
        public double Killed => 0;
        public double? Resolved => null;
        public string Kind => "boss";
        public string FieldId => null;
        public void Step() { }
        public void ForceEnd(string reason) => forced++;
        public Dictionary<string, object> Result()
            => KitShared.M("time", 0.1, "perPlayer", KitShared.M("p0", KitShared.M("killed", 1.0)));
        public Dictionary<string, object> Snapshot() => KitShared.M();
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => null;
    }

    sealed class BossEndHost : IMatchBossFinalEndHost, IMatchFieldRunnerHost
    {
        public IMatchGameData Gd { get; set; }
        public double elapsed;
        public double FieldElapsed(Dictionary<string, object> f) => elapsed;
        public MatchFinalAssault.SharedBossPool pool;
        public IMatchBossPool BossPool { get => pool; set => pool = value as MatchFinalAssault.SharedBossPool; }
        public string FinalEnding { get; set; }
        public double? TeamLp { get; set; } = 100;
        public bool ClientCombat => false;
        public string Phase { get; set; } = "FINAL_ASSAULT";
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public bool Disposed { get; set; }
        public bool Ended => false;
        public object BossPubTimer { get; set; }
        public double BossPubAt { get; set; }
        public double OvertimeApplied { get; set; }
        public double OvertimeStartReal { get; set; } = 150;
        public double nowVal = 1000;
        public double Now() => nowVal;
        public readonly List<object> log = new List<object>();
        public readonly List<(string h, double ms, Action fn)> timers = new List<(string, double, Action)>();
        public double Speed = 2;
        public double GameSpeed => Speed;
        public double BossStartAt { get; set; }
        public void ClearWatchers() { }
        public object BossClock { get; set; }
        public bool BossClockOn { get; set; } = true;
        public bool PausedFlag;
        public bool Paused => PausedFlag;
        public double LastPoolAt { get; set; }
        public object PoolTimer { get; set; }
        public string LastPoolKey { get; set; }

        public object Later(double delayMs, Action action)
        {
            var h = "t" + delayMs;
            timers.Add((h, delayMs, action));
            return h;
        }
        public void BossPublic() => MatchBossRounds.BossPublic(this);
        public void SyncTeamLp() => MatchBossRounds.SyncTeamLp(this);
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public List<MatchPlayerState> AlivePlayers() => new List<MatchPlayerState>();
        public void Broadcast(Dictionary<string, object> msg) => log.Add(new List<object> { "broadcast", msg });
        public double Scaled(double ms) => Math.Floor(ms / 2 + 0.5);
        public List<string> HumansShowing(Dictionary<string, object> f) => new List<string> { "p0" };
        public void LogInfo(string message) => log.Add(new List<object> { "info", message });

        // IMatchBossRunHost
        public IMatchFieldRunnerHost RunnerHost => this;
        public string RoomCode => "R1";
        public bool VirtualScheduler => false;
        public MatchHeadlessPacer Pacer { get; set; }
        public string AuthorityFor(Dictionary<string, object> f, string exclude) => null;
        public void SendTo(string playerId, Dictionary<string, object> payload)
            => log.Add(new List<object> { "send", playerId, payload });
        public void SendStart(string playerId, Dictionary<string, object> f) { }
        public void RunOnServer(Dictionary<string, object> f, string why)
            => log.Add(new List<object> { "handover", KitShared.Get(f, "fieldId"), why });
        public IMatchSimBattle SpecBattle(Dictionary<string, object> spec, object sharedBoss) => null;
        public void HookBossLeaks(Dictionary<string, object> f, IMatchSimBattle battle) { }
        public void FieldDone(Dictionary<string, object> f)
        {
            f["done"] = true;
            log.Add(new List<object> { "fieldDone", KitShared.Get(f, "fieldId") });
        }
        public void CheckFinalEnd() => MatchBossRounds.CheckFinalEnd(this);
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });

        // IMatchFieldRunnerHost
        public object SetInterval(Action action, double ms) => "i1";
        public void ClearInterval(object handle) { }
        public bool InstantScheduler => true;
        public void Guard(Action action) => action();
        public object Later0(Action action) => "t0";
        public List<string> WatchersOf(string fieldId) => new List<string>();
        public void SendTo(string playerId, object payload) { }
    }

    static void CompareMatchBossEnd(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Field(Dictionary<string, object> over = null)
        {
            var f = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true, ["fieldId"] = "c2", ["kind"] = "boss", ["players"] = new List<object> { "p0" },
                ["battleId"] = "b.c2", ["done"] = false, ["mode"] = "client", ["authority"] = "p0",
                ["demoted"] = new HashSet<string>(StringComparer.Ordinal),
                ["bossAcked"] = 0.0, ["bossBy"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["bossReported"] = null, ["lpAcked"] = 0.0, ["lpCum"] = 0.0, ["lpReported"] = 0.0,
                ["leaksBy"] = null, ["heldResult"] = null, ["result"] = null, ["resultSource"] = null,
                ["battle"] = null, ["credit"] = null,
                ["spec"] = KitShared.M("fieldId", "c2", "kind", "boss"),
                ["startAt"] = 0.0, ["endGt"] = null, ["lastProgressAt"] = 0.0,
            };
            if (over != null) foreach (var kv in over) f[kv.Key] = kv.Value;
            return f;
        }

        BossEndHost MkHost(double? poolMax = 1000)
        {
            var h = new BossEndHost();
            h.log.Clear();
            h.Gd = new BossEndGd { log = h.log };
            h.BossPool = poolMax == null ? null : new MatchFinalAssault.SharedBossPool(poolMax.Value);
            return h;
        }

        // ---- _bossClockTick ----------------------------------------------------------------------------------------
        {
            var f1 = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = "b1", ["bossReported"] = KitShared.M("cum", 500.0, "by", KitShared.M("p0", 500.0)),
                ["bossAcked"] = 100.0, ["lpReported"] = 20.0, ["lpAcked"] = 5.0, ["lastProgressAt"] = 0.0,
            });
            var f2 = Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "b2", ["done"] = true });
            var f3 = Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "b3", ["mode"] = "server" });
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { f1, f2, f3 };
            h.nowVal = 1000;
            h.BossStartAt = 500;
            h.elapsed = 10;
            MatchBossRounds.BossClockTick(h);
            got["clock.full"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(),
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.h, t.ms }).ToList(),
                ["clock"] = h.BossClock, ["clockOn"] = h.BossClockOn,
                ["f1"] = KitShared.M(
                    "bossAcked", f1["bossAcked"], "bossBy", f1["bossBy"],
                    "lpAcked", f1["lpAcked"], "lpReported", f1["lpReported"]),
                ["poolHp"] = h.pool.hp, ["max"] = h.pool.maxHp, ["teamLp"] = h.TeamLp,
                ["pubTimer"] = h.BossPubTimer,
            };
        }
        {
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "b1" }) };
            h.Phase = "PREP";
            MatchBossRounds.BossClockTick(h);
            got["clock.wrongPhase"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["clock"] = h.BossClock, ["clockOn"] = h.BossClockOn };
        }
        {
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "b1" }) };
            h.BossClock = "old";
            h.PausedFlag = true;   // paused 由 _bossClockTick 提前返回
            MatchBossRounds.BossClockTick(h);
            got["clock.paused"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["clock"] = h.BossClock, ["clockOn"] = h.BossClockOn };
        }
        {
            var silent = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "b1", ["lastProgressAt"] = 1000.0 - 12001 });
            var held = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "b2", ["lastProgressAt"] = -99999.0, ["heldResult"] = KitShared.M("time", 1.0) });
            var done = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "b3", ["done"] = true, ["lastProgressAt"] = -99999.0 });
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { silent, held, done };
            h.nowVal = 1000;
            MatchBossRounds.BossClockTick(h);
            got["clock.silence"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(),
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.h, t.ms }).ToList(),
                ["clock"] = h.BossClock, ["clockOn"] = h.BossClockOn,
            };
        }
        {
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "b1", ["done"] = true }) };
            h.BossClockOn = true;
            MatchBossRounds.BossClockTick(h);
            got["clock.noRearm"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["clock"] = h.BossClock, ["clockOn"] = h.BossClockOn };
        }

        // ---- _checkFinalEnd ----------------------------------------------------------------------------------------
        Dictionary<string, object> End(bool? cc = null, double? teamLp = null, string phase = null,
            string ending = null, double? poolHp = null, bool noPool = false)
        {
            var h = MkHost(noPool ? (double?)null : 1000);
            var f = Field();
            if (cc.HasValue) f["cc"] = cc.Value;
            h.Fields = new List<Dictionary<string, object>> { f };
            if (phase != null) h.Phase = phase;
            if (teamLp.HasValue) h.TeamLp = teamLp;
            if (ending != null) h.FinalEnding = ending;
            if (poolHp.HasValue && h.BossPool != null) h.pool.hp = poolHp.Value;
            MatchBossRounds.CheckFinalEnd(h);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["finalEnding"] = h.FinalEnding };
        }
        got["endCheck.cleared"] = End(poolHp: 0);
        got["endCheck.forced"] = End(teamLp: 0);
        got["endCheck.guards"] = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ending"] = End(ending: "cleared", poolHp: 0),
            ["noPool"] = End(noPool: true),
            ["noCc"] = End(cc: false),
            ["wrongPhase"] = End(phase: "PREP", poolHp: 0),
        };

        // ---- _endFinal ---------------------------------------------------------------------------------------------
        {
            var serverBattle = new BossEndBattle();
            var server = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "s1", ["mode"] = "server", ["battle"] = serverBattle, ["bossBy"] = KitShared.M("p0", 3.0) });
            var held = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "h1", ["heldResult"] = KitShared.M("time", 2.0, "perPlayer", KitShared.M("p0", KitShared.M("leaked", new List<object>()))) });
            var client = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "c1", ["bossBy"] = KitShared.M("p0", 5.0) });
            var done = Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "d1", ["done"] = true });
            var noCc = Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "n1", ["cc"] = false });
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { server, held, client, done, noCc };
            h.Pacer = new MatchHeadlessPacer(h);
            var fields = h.Fields;
            MatchBossRounds.EndFinal(h, "cleared");
            got["end.main"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(),
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.h, t.ms }).ToList(),
                ["finalEnding"] = h.FinalEnding,
                ["pacer"] = h.Pacer == null ? "null" : "running",
                ["fields"] = fields.Select(f => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = f["fieldId"], ["done"] = Json.Truthy(f["done"]),
                    ["result"] = Json.Truthy(f["result"]) ? f["result"] : null,
                    ["resultSource"] = f["resultSource"] ?? null,
                    ["wait"] = f.ContainsKey("waitTimer") ? f["waitTimer"] : null,
                    ["battle"] = f["battle"] is BossEndBattle bb ? (object)(double)bb.forced : null,
                }).ToList(),
            };
            MatchBossRounds.EndFinal(h, "forced");   // 守卫：已经在收尾
            got["end.guard"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["finalEnding"] = h.FinalEnding };
        }
        {
            var client = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "c1", ["bossBy"] = KitShared.M("p0", 5.0) });
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { client };
            MatchBossRounds.EndFinal(h, "forced");
            h.timers[0].fn();
            got["end.waitTimer"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["done"] = Json.Truthy(client["done"]),
                ["result"] = client["result"], ["wait"] = client.ContainsKey("waitTimer") ? client["waitTimer"] : null,
                ["delay"] = h.timers[0].ms,
            };
        }

        // ---- _broadcastPool ----------------------------------------------------------------------------------------
        {
            var credit = new MatchFinalAssault.CreditPool(new MatchFinalAssault.SharedBossPool(9999)) { cum = 30 };
            var server = Field(new Dictionary<string, object>(StringComparer.Ordinal)
            { ["fieldId"] = "s1", ["mode"] = "server", ["bossAcked"] = 10.0, ["credit"] = credit });
            var clientF = Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "c1", ["bossAcked"] = 7.0 });
            var noCc = Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "n1", ["cc"] = false });
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { server, clientF, noCc };
            h.TeamLp = 42.6;
            h.nowVal = 1000;
            h.pool.hp = 123.5;
            MatchBossRounds.BroadcastPool(h, false);
            var first = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log, ["at"] = h.LastPoolAt, ["key"] = h.LastPoolKey,
                ["timer"] = h.PoolTimer,
            };
            h.nowVal = 1250;
            MatchBossRounds.BroadcastPool(h, false);
            var dedupe = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log, ["at"] = h.LastPoolAt };
            MatchBossRounds.BroadcastPool(h, true);
            got["pool.basic"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["first"] = first, ["dedupe"] = dedupe,
                ["force"] = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["log"] = h.log.ToList(), ["at"] = h.LastPoolAt },
            };
        }
        {
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "c1", ["bossAcked"] = 1.0 }) };
            h.nowVal = 1000;
            h.LastPoolAt = 900;
            h.pool.hp = 800;
            MatchBossRounds.BroadcastPool(h, false);
            var scheduled = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log, ["timer"] = h.PoolTimer, ["at"] = h.LastPoolAt };
            h.nowVal = 1150;
            h.PoolTimer = null;
            MatchBossRounds.BroadcastPool(h, false);
            got["pool.rateLimit"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["scheduled"] = scheduled,
                ["late"] = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["log"] = h.log.ToList(), ["at"] = h.LastPoolAt },
            };
        }
        {
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "c1", ["bossAcked"] = 2.0 }) };
            h.TeamLp = null;
            h.nowVal = 1000;
            h.pool.hp = 0;
            MatchBossRounds.BroadcastPool(h, false);
            var nullLp = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["key"] = h.LastPoolKey };
            var n = MkHost();
            n.Fields = new List<Dictionary<string, object>> { Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "c1", ["bossAcked"] = 2.0 }) };
            n.TeamLp = 99;
            n.nowVal = 1000;
            n.LastPoolKey = "x";
            n.pool.hp = 0;
            MatchBossRounds.BroadcastPool(n, true);
            got["pool.nullLp"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["nullLp"] = nullLp,
                ["forced"] = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["log"] = n.log.ToList(), ["key"] = n.LastPoolKey },
            };
        }
        {
            var h = MkHost();
            h.Fields = new List<Dictionary<string, object>> { Field(new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "c1", ["bossAcked"] = 4.0 }) };
            h.Disposed = true;
            h.pool.hp = 500;
            MatchBossRounds.BroadcastPool(h, true);
            got["pool.disposed"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["at"] = h.LastPoolAt };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbossend." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbossend." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbossend 对拍 " + count + " 项");
    }
}

