// Stronghold.Sim.Parity / MatchRehearsalParity.cs
//
// server/match/match/rehearsal.js 的委托排练对拍（第 625 批）：
// delegateRehearsal / onRehearsalResult / 超时接管 / 换宿主 / 取消。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class DumpTimer
    {
        public double ms;
        public Action fn;
        public bool cancelled;
    }

    sealed class RehearsalDelegateHost : IMatchRehearsalHost, IMatchHost
    {
        public IMatchGameData Gd => null;
        public int Round => 7;
        public string Phase => "PREP";
        public int NextUid() => 1;

        public bool BotRehearsalDelegate { get; set; } = true;
        public bool Disposed { get; set; }
        public bool Ended { get; set; }
        public bool RequireCs { get; set; }
        public string HostId { get; set; } = "host1";
        public string BattlePrefix => "M1";
        public string BattleContent => "generic";
        public object Rules => null;
        public double BotRehearsalDelegateMs => 3000;
        public bool SendResult { get; set; } = true;

        public readonly Dictionary<string, MatchPlayerState> PlayerMap =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public Dictionary<string, MatchPlayerState> Players => PlayerMap;
        public MatchRehearsalState State { get; } = new MatchRehearsalState();
        MatchRehearsalState IMatchRehearsalHost.RehearsalState => State;

        public readonly List<Dictionary<string, object>> Frames = new List<Dictionary<string, object>>();
        public readonly List<DumpTimer> Timers = new List<DumpTimer>();

        public double Scaled(double ms) => ms;
        public object Later(double delayMs, Action action)
        {
            var t = new DumpTimer { ms = delayMs, fn = action };
            Timers.Add(t);
            return t;
        }
        public void CancelTimer(object timer) { if (timer is DumpTimer t) t.cancelled = true; }
        public bool SendTo(string playerId, Dictionary<string, object> payload)
        {
            if (!SendResult) return false;
            var copy = new Dictionary<string, object>(payload, StringComparer.Ordinal) { ["_pid"] = playerId };
            Frames.Add(copy);
            return true;
        }
        public void LogInfo(string message) { }

        // —— 布阵排练宿主（本批不会被调用） ——
        public MatchWaves.WaveBuild Wave { get; set; } = new MatchWaves.WaveBuild { timeLimit = 45 };
        public Dictionary<string, object> Stage => null;
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
        public int BotRehearsal => 0;
        public LayoutPlan Rehearse(MatchPlayerState ps, List<Dictionary<string, object>> chosen, List<LayoutPlan> plans)
            => plans.Count > 0 ? plans[0] : null;
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);
        public List<MatchPlayerState> AlivePlayers() => Players.Values.ToList();
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps)
            => Enumerable.Empty<KeyValuePair<string, int>>();
        public bool PoolHas(MatchPlayerState ps, string baseId) => false;
        public double RngBots() => 0.5;
        public Dictionary<string, object> PreviewNormalOpts(MatchPlayerState ps, object board) => null;
        public Battle NewPreviewBattle(Dictionary<string, object> opts)
            => throw new InvalidOperationException("not run in this dump");

        public void Reset()
        {
            Frames.Clear();
            Timers.Clear();
            State.tasks.Clear();
            State.seq = 0;
            State.stats.delegated = 0;
            State.stats.answered = 0;
            State.stats.takeovers = 0;
        }
    }

    static void CompareMatchRehearsalDelegate(string path, string root)
    {
        // 只用到 stageId（BuildBattleSpec 的形状校验）
        var stages = (Dictionary<string, object>)Json.Parse(File.ReadAllText(
            Path.Combine(root, "reference", "app", "data", "stages.json")));
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();

        List<Dictionary<string, object>> Inputs()
        {
            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < 3; i++)
                list.Add(KitShared.M(
                    "v", 1.0, "kind", "normal", "seed", 42.0 + i, "stageId", stageId, "timeLimit", 45.0,
                    "players", new List<object>(), "spawns", new List<object>(), "routes", new List<object>(),
                    "flags", new Dictionary<string, object>(StringComparer.Ordinal),
                    "enemyOverrides", new Dictionary<string, object>(StringComparer.Ordinal),
                    "content", "generic"));
            return list;
        }
        static List<Dictionary<string, object>> Chosen()
            => new List<Dictionary<string, object>>
            {
                KitShared.M("kind", "chess", "id", "chess_char_1_01_a", "uid", 1.0, "items", new List<object>()),
            };
        static LayoutPlan Plan(int i)
        {
            var p = new LayoutPlan();
            p.Set(1, new[] { "10,4", "10,8", "12,8" }[i]);
            return p;
        }
        static List<LayoutPlan> Plans() => new List<LayoutPlan> { Plan(0), Plan(1), Plan(2) };

        static Dictionary<string, object> JobState(MatchBot.RehearsalJob job)
            => KitShared.M(
                "pending", job.pending, "done", job.done,
                "best", (double)job.plans.IndexOf(job.best),
                "inputs", (double)(job.inputs?.Count ?? 0),
                "plans", (double)job.plans.Count, "cap", job.cap);

        static List<object> Tasks(RehearsalDelegateHost h)
        {
            var outp = new List<object>();
            foreach (var t in h.State.tasks.Values)
            {
                var s = JobState(t.job);
                s["id"] = t.id;
                s["executor"] = t.executor;
                s["timer"] = t.timer is DumpTimer d && !d.cancelled;
                outp.Add(s);
            }
            return outp;
        }
        static Dictionary<string, object> Stats(RehearsalDelegateHost h)
            => KitShared.M("delegated", h.State.stats.delegated, "answered", h.State.stats.answered,
                "takeovers", h.State.stats.takeovers);
        static List<object> Frames(RehearsalDelegateHost h)
            => h.Frames.Select(f => (object)KitShared.M(
                "pid", KitShared.Get(f, "_pid"), "t", KitShared.Get(f, "t"), "taskId", KitShared.Get(f, "taskId"),
                "playerId", KitShared.Get(f, "playerId"), "cap", KitShared.Get(f, "cap"),
                "specs", KitShared.Get(f, "specs") is List<object> sp ? (double)sp.Count : (double?)null)).ToList();

        RehearsalDelegateHost MkHost()
        {
            var h = new RehearsalDelegateHost();
            h.Players["bot1"] = new MatchPlayerState { playerId = "bot1", seat = 0, isBot = true, connected = true };
            h.Players["host1"] = new MatchPlayerState { playerId = "host1", seat = 1, isBot = false, connected = true };
            h.Players["other"] = new MatchPlayerState { playerId = "other", seat = 2, isBot = false, connected = true };
            return h;
        }
        static MatchPlayerState Ps(RehearsalDelegateHost h, string id) => h.Players[id];

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- gates --------------------------------------------------------------------------------------------------
        {
            var outd = new Dictionary<string, object>(StringComparer.Ordinal);
            void Variant(string name, Action<RehearsalDelegateHost> setup)
            {
                var h = MkHost();
                setup(h);
                var job = MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "bot1"), Chosen(), Plans(), Inputs());
                outd[name] = KitShared.M("job", job != null, "tasks", (double)h.State.tasks.Count,
                    "sent", (double)h.Frames.Count, "delegated", h.State.stats.delegated);
            }
            Variant("off", h => h.BotRehearsalDelegate = false);
            Variant("disposed", h => h.Disposed = true);
            Variant("ended", h => h.Ended = true);
            Variant("cs", h => h.RequireCs = true);
            Variant("noHost", h => h.HostId = null);
            Variant("botHost", h => h.HostId = "bot1");
            Variant("hostLeft", h => h.Players["host1"].left = true);
            Variant("hostOffline", h => h.Players["host1"].connected = false);
            Variant("sendFail", h => h.SendResult = false);
            {
                var h = MkHost();
                outd["inputsOne"] = MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "bot1"),
                    Chosen(), Plans(), Inputs().Take(1).ToList()) != null;
                outd["notBot"] = MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "host1"),
                    Chosen(), Plans(), Inputs()) != null;
                outd["tasks"] = (double)h.State.tasks.Count;
            }
            got["gates"] = outd;
        }
        // ---- success ------------------------------------------------------------------------------------------------
        {
            var h = MkHost();
            var job = MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "bot1"), Chosen(), Plans(), Inputs());
            got["success"] = KitShared.M(
                "job", JobState(job), "tasks", Tasks(h), "stats", Stats(h), "frames", Frames(h),
                "timers", h.Timers.Select(t => (object)KitShared.M("ms", t.ms, "cancelled", t.cancelled)).ToList(),
                "seq", (double)h.State.seq);
        }
        // ---- accept -------------------------------------------------------------------------------------------------
        {
            var h = MkHost();
            var job = MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "bot1"), Chosen(), Plans(), Inputs());
            int settled = 0;
            job.onSettled = () => settled++;
            string taskId = h.State.tasks.Keys.First();
            MatchRehearsal.OnRehearsalResult(h, h.State, Ps(h, "host1"),
                KitShared.M("taskId", taskId, "choice", 1.0));
            got["accept"] = KitShared.M("job", JobState(job), "tasks", Tasks(h), "stats", Stats(h),
                "settled", (double)settled, "frames", h.Frames.Select(f => (object)KitShared.Get(f, "t")).ToList());
        }
        // ---- invalid ------------------------------------------------------------------------------------------------
        {
            var outd = new Dictionary<string, object>(StringComparer.Ordinal);
            var cases = new (string name, object taskId, object choice, object error, bool byOther)[]
            {
                ("outOfRange", null, 5.0, null, false),
                ("negative", null, -1.0, null, false),
                ("fraction", null, 1.5, null, false),
                ("error", null, null, "cannot run", false),
                ("wrongExecutor", null, 1.0, null, true),
                ("unknown", "nope", 1.0, null, false),
            };
            foreach (var c in cases)
            {
                var h = MkHost();
                var job = MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "bot1"), Chosen(), Plans(), Inputs());
                int settled = 0;
                job.onSettled = () => settled++;
                string realId = h.State.tasks.Keys.First();
                var msg = KitShared.M("taskId", c.taskId ?? realId);
                if (c.choice != null) msg["choice"] = c.choice;
                if (c.error != null) msg["error"] = c.error;
                MatchRehearsal.OnRehearsalResult(h, h.State, Ps(h, c.byOther ? "other" : "host1"), msg);
                outd[c.name] = KitShared.M("job", JobState(job), "tasks", Tasks(h), "stats", Stats(h),
                    "settled", (double)settled,
                    "frames", h.Frames.Select(f => (object)KitShared.Get(f, "t")).ToList());
            }
            got["invalid"] = outd;
        }
        // ---- timeout ------------------------------------------------------------------------------------------------
        {
            var h = MkHost();
            var job = MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "bot1"), Chosen(), Plans(), Inputs());
            int settled = 0;
            job.onSettled = () => settled++;
            h.Timers[0].fn();
            got["timeout"] = KitShared.M("job", JobState(job), "tasks", Tasks(h), "stats", Stats(h),
                "settled", (double)settled,
                "frames", h.Frames.Select(f => (object)KitShared.Get(f, "t")).ToList());
        }
        // ---- hostChanged / cancel -----------------------------------------------------------------------------------
        {
            var h = MkHost();
            MatchRehearsal.DelegateRehearsal(h, h.State, Ps(h, "bot1"), Chosen(), Plans(), Inputs());
            MatchRehearsal.SetHost(h, h.State, "host1");
            var same = KitShared.M("tasks", Tasks(h), "stats", Stats(h));
            MatchRehearsal.SetHost(h, h.State, "other");
            var changed = KitShared.M("tasks", Tasks(h), "stats", Stats(h), "hostId", h.HostId);
            got["hostChanged"] = KitShared.M("same", same, "changed", changed);

            var live = MkHost();
            MatchRehearsal.DelegateRehearsal(live, live.State, Ps(live, "bot1"), Chosen(), Plans(), Inputs());
            MatchRehearsal.CancelRehearsal(live, live.State);
            var liveState = KitShared.M("tasks", Tasks(live), "frames",
                live.Frames.Select(f => (object)KitShared.Get(f, "t")).ToList());

            var dead = MkHost();
            dead.Disposed = true;
            dead.State.tasks["t"] = new MatchRehearsalTask
            {
                id = "t", executor = "host1", timer = null,
                job = new MatchBot.RehearsalJob
                {
                    plans = Plans(), inputs = Inputs(), best = Plan(0),
                },
            };
            MatchRehearsal.CancelRehearsal(dead, dead.State);
            var deadState = KitShared.M("tasks", (double)dead.State.tasks.Count, "frames",
                dead.Frames.Select(f => (object)KitShared.Get(f, "t")).ToList());
            got["cancel"] = KitShared.M("live", liveState, "dead", deadState);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchrehearsal." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchrehearsal." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchrehearsal 对拍 " + count + " 项");
    }
}
