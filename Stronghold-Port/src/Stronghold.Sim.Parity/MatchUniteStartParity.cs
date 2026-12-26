// Stronghold.Sim.Parity / MatchUniteStartParity.cs
//
// server/match/match/unitePhase.js 的 `startUnite`（单人计划 / 服务端跑）对拍（第 594 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class UniteStartBattle : IMatchSimBattle
    {
        public int steps;
        public double time;
        public bool finished;
        public bool Finished => finished;
        public double Time => time;
        public double TickCount => steps;
        public double Total => 0;
        public double Killed => steps;
        public double? Resolved => 0;
        public string Kind => "unite";
        public string FieldId => "u";
        public void Step()
        {
            steps++;
            time = steps / 30.0;
            if (steps >= 3) finished = true;
        }
        public void ForceEnd(string reason) => finished = true;
        public Dictionary<string, object> Result() => KitShared.M(
            "time", 0.1,
            "perPlayer", KitShared.M("p0", KitShared.M("killed", 3.0, "leaked", new List<object>(), "perfect", true)));
        public Dictionary<string, object> Snapshot() => KitShared.M(
            "fieldId", "u", "t", time, "units", new List<object>(), "dp", 0.0,
            "killed", (double)steps, "total", 0.0, "resolved", 0.0);
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => null;
    }

    sealed class UniteStartHost : IMatchUniteStartHost, IMatchFieldRunnerHost
    {
        public IMatchGameData Gd { get; set; }
        public string StageId => null;
        public string ModeId => "mode_multi_hard";
        public int Round => 1;
        public double Seed => 4242;
        public MatchWaves.WaveBuild Wave { get; set; } = new MatchWaves.WaveBuild
        { timeLimit = 45, overrides = KitShared.M("a", 1.0) };
        public Dictionary<string, Dictionary<string, object>> LastResults { get; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset,
            Dictionary<double, object> carry, bool reached)
            => KitShared.M("side", side, "colOffset", colOffset, "reached", reached);
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object> { "dispatch", ps.playerId, hook, KitShared.Get(ev, "side") });

        public List<MatchPlayerState> Alive { get; set; } = new List<MatchPlayerState>();
        public List<MatchPlayerState> AlivePlayers() => Alive;
        public string UniteLeftKey { get; set; }
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });

        public string Phase { get; set; } = "COMBAT";
        public bool ClientCombat { get; set; }
        public MatchUnite.UnitePlan UnitePlan { get; set; }
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public double Deadline { get; set; }
        public bool SchedulerInstant => true;
        public double nowVal = 1000;
        public double Now() => nowVal;
        public double GameSpeed => 2;
        public object Runner { get; set; }
        public void DefaultWatch() => log.Add(new List<object> { "defaultWatch" });
        public void TickerText(object message, int priority) => log.Add(new List<object> { "ticker", message, (double)priority });
        public void OnStartUnite(MatchUnite.UnitePlan plan) { }
        public void StartUniteClient(MatchUnite.UnitePlan plan) => MatchUnitePhase.StartUniteClient(this, plan);
        public string RoomCode => "R1";
        public List<MatchPlayerState> viewers = new List<MatchPlayerState>();
        public List<MatchPlayerState> Viewers() => viewers;
        public readonly HashSet<string> watchers = new HashSet<string>(StringComparer.Ordinal);
        public void ClearWatchers() => watchers.Clear();
        public void SetWatcher(string playerId, string fieldId) => watchers.Add(playerId);
        public bool HasWatcher(string playerId) => watchers.Contains(playerId);
        public void SendStart(string playerId, Dictionary<string, object> f, bool watch)
            => log.Add(new List<object> { "sendStart", playerId, KitShared.Get(f, "fieldId"), watch });
        public void Launch(List<Dictionary<string, object>> fields)
        {
            log.Add(new List<object> { "launch", (double)fields.Count });
            Fields = fields;   // 真实 _launch 会把它记成 this.fields
        }
        public void StopClientCombat() => log.Add(new List<object> { "stopClientCombat" });
        public IMatchSimBattle SpecBattle(Dictionary<string, object> spec) => null;
        public void LogWarn(string message) => log.Add(new List<object> { "warn", message });
        public MatchTestTrace.Slice TestSlice() => null;

        public Dictionary<string, object> CcField(string fieldId, string kind, List<string> players,
            Dictionary<string, object> opts)
        {
            log.Add(new List<object> { "ccField", fieldId, kind });
            return KitShared.M(
                "cc", true, "fieldId", fieldId, "kind", kind, "players", players.Select(p => (object)p).ToList(),
                "spec", KitShared.M("fieldId", fieldId), "battle", null, "live", true, "done", false,
                "result", null, "resultSource", null, "progress", KitShared.M("left", null));
        }
        public UniteStartBattle battle;
        public IMatchSimBattle NewUniteBattle(Dictionary<string, object> opts)
        {
            log.Add(new List<object> { "newBattle", OptSum(opts) });
            battle = new UniteStartBattle();
            return battle;
        }
        public object MakeRunner(List<RunnerField> fields, Action<MatchFieldRunner> onTick, Action<MatchFieldRunner> onDone)
            => new MatchFieldRunner(this, fields, onTick, onDone);
        public void StartRunner(object runner) => ((MatchFieldRunner)runner).Start();
        public void CollectSimErrors(Dictionary<string, object> f, Dictionary<string, object> res)
        {
            var pp = KitShared.Get(KitShared.Get(res, "perPlayer") as Dictionary<string, object>, "p0");
            log.Add(new List<object> { "collect", KitShared.Get(f, "fieldId"), KitShared.Get(pp, "killed") });
        }
        public readonly List<(string id, double ms, Action fn)> timers = new List<(string, double, Action)>();
        public object Later(double ms, Action action)
        {
            var id = "t" + (timers.Count + 1);
            timers.Add((id, ms, action));
            return id;
        }
        public double Scaled(double ms) => Math.Floor(ms / 2 + 0.5);
        public void Settle(MatchUnite.UnitePlan plan, Dictionary<string, object> result)
        {
            var pp = KitShared.Get(KitShared.Get(result, "perPlayer") as Dictionary<string, object>, "p0");
            log.Add(new List<object>
            {
                "settle", plan == null ? null : plan.helpers.Select(p => (object)p.playerId).ToList(),
                KitShared.Get(pp, "killed"),
            });
        }

        public readonly List<object> log = new List<object>();

        // IMatchFieldRunnerHost
        public object SetInterval(Action action, double ms) => "i1";
        public void ClearInterval(object handle) { }
        public bool InstantScheduler => true;
        public bool Paused => false;
        public void Guard(Action action) => action();
        public object Later0(Action action) => Later(0, action);
        public List<string> WatchersOf(string fieldId) => new List<string>();
        public void SendTo(string playerId, Dictionary<string, object> payload) { }
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });

        public static Dictionary<string, object> OptSum(Dictionary<string, object> o)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seed"] = KitShared.Get(o, "seed"), ["kind"] = KitShared.Get(o, "kind"),
                ["modeId"] = KitShared.Get(o, "modeId"), ["round"] = KitShared.Get(o, "round"),
                ["stageId"] = KitShared.Get(o, "stageId"), ["rect"] = KitShared.Get(o, "rect"),
                ["timeLimit"] = KitShared.Get(o, "timeLimit"), ["players"] = KitShared.Get(o, "players"),
                ["spawns"] = KitShared.Get(o, "spawns"), ["routes"] = KitShared.Get(o, "routes"),
                ["flags"] = KitShared.Get(o, "flags"), ["enemyOverrides"] = KitShared.Get(o, "enemyOverrides"),
                ["waveId"] = KitShared.Get(o, "waveId"), ["fieldId"] = KitShared.Get(o, "fieldId"),
                ["bossHitLimit"] = o.ContainsKey("bossHitLimit") ? o["bossHitLimit"] : null,
            };
    }

    static void CompareMatchUniteStart(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        MatchPlayerState Ps(string id)
            => new MatchPlayerState { m = new BossHostPlayer(), playerId = id, name = "N" + id };

        MatchUnite.UnitePlan Plan(List<MatchPlayerState> helpers)
            => new MatchUnite.UnitePlan
            {
                helpers = helpers,
                leaked = new List<Dictionary<string, object>>
                {
                    KitShared.M("enemyKey", "enemy_1000_gopro_2", "sourcePlayerId", "p0"),
                },
            };

        Dictionary<string, object> State(UniteStartHost h) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["log"] = h.log,   // 与 JS 一样按引用放进快照：canon 在 put 时才求值
            ["timers"] = h.timers.Select(t => (object)new List<object> { t.id, t.ms }).ToList(),
            ["phase"] = h.Phase,
            ["plan"] = h.UnitePlan == null ? null : h.UnitePlan.helpers.Select(p => (object)p.playerId).ToList(),
            ["leftKey"] = h.UniteLeftKey,
            ["deadline"] = h.Deadline,
            ["fields"] = h.Fields.Select(f => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = KitShared.Get(f, "fieldId"), ["kind"] = KitShared.Get(f, "kind"),
                ["players"] = KitShared.Get(f, "players"), ["live"] = Json.Truthy(KitShared.Get(f, "live")),
                ["battle"] = KitShared.Get(f, "battle") != null,
                ["steps"] = KitShared.Get(f, "battle") is UniteStartBattle b ? (object)(double)b.steps : null,
            }).ToList(),
            ["runner"] = h.Runner == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ticks"] = (double)((MatchFieldRunner)h.Runner).ticks,
                ["done"] = ((MatchFieldRunner)h.Runner).done,
            },
        };

        UniteStartHost MkHost(List<MatchPlayerState> order, bool clientCombat = false)
        {
            var h = new UniteStartHost { Gd = gd, ClientCombat = clientCombat };
            return h;
        }

        // ---- 两名帮手 ----------------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var p1 = Ps("p1");
            var h = MkHost(new List<MatchPlayerState> { p0, p1 });
            MatchUnitePhase.StartUnite(h, Plan(new List<MatchPlayerState> { p0, p1 }));
            var started = State(h);
            h.timers[0].fn();
            var afterRun = State(h);
            h.timers[1].fn();
            got["start.duo"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["started"] = started, ["afterRun"] = afterRun, ["afterSettle"] = State(h) };
        }
        // ---- 单人 --------------------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var h = MkHost(new List<MatchPlayerState> { p0 });
            MatchUnitePhase.StartUnite(h, Plan(new List<MatchPlayerState> { p0 }));
            var started = State(h);
            h.timers[0].fn();
            h.timers[1].fn();
            got["start.solo"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["started"] = started, ["afterSettle"] = State(h) };
        }
        // ---- 客户端战斗分支 ----------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var h = MkHost(new List<MatchPlayerState> { p0 }, clientCombat: true);
            h.viewers = new List<MatchPlayerState> { p0 };
            MatchUnitePhase.StartUnite(h, Plan(new List<MatchPlayerState> { p0 }));
            got["start.client"] = State(h);
        }
        // ---- _finishUniteClient ------------------------------------------------------------------------------------
        {
            var p0 = Ps("p0");
            var h = MkHost(new List<MatchPlayerState> { p0 }, clientCombat: true);
            h.viewers = new List<MatchPlayerState> { p0 };
            MatchUnitePhase.StartUnite(h, Plan(new List<MatchPlayerState> { p0 }));
            h.Fields = new List<Dictionary<string, object>>
            {
                KitShared.M(
                    "cc", true, "fieldId", "u", "players", new List<object> { "p0" },
                    "spec", KitShared.M("fieldId", "u"), "battle", null, "live", true, "done", true,
                    "result", KitShared.M("time", 1.0, "perPlayer", KitShared.M("p0",
                        KitShared.M("leaked", new List<object> { KitShared.M("counted", true, "sourcePlayerId", "p0") }))),
                    "resultSource", "client", "progress", KitShared.M("left", KitShared.M("p0", 1.0))),
            };
            MatchUnitePhase.FinishUniteClient(h);
            var after = State(h);
            h.timers[0].fn();
            got["finish.client"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["after"] = after, ["afterSettle"] = State(h) };
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchunitestart." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want)
            {
                int d = 0;
                while (d < have.Length && d < want.Length && have[d] == want[d]) d++;
                int from = Math.Max(0, d - 120);
                Fail("matchunitestart." + name + " @" + d + "\n  got=" + have.Substring(from, Math.Min(360, have.Length - from))
                    + "\n want=" + want.Substring(from, Math.Min(360, want.Length - from)));
            }
            count++;
        }
        Console.WriteLine("matchunitestart 对拍 " + count + " 项");
    }
}
