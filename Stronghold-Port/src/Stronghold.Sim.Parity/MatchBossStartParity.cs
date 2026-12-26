// Stronghold.Sim.Parity / MatchBossStartParity.cs
//
// server/match/match/bossRounds.js 的 `startFinalAssault` 对拍（第 591 批；客户端战斗分支）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BossStartHost : IMatchBossStartHost
    {
        public IMatchGameData Gd { get; set; }
        public double FieldElapsed(Dictionary<string, object> f) => 0;
        public IMatchBossPool BossPool { get; set; }
        public string FinalEnding { get; set; }
        public double? TeamLp { get; set; }
        public bool ClientCombat => true;
        public string Phase { get; set; } = "PREP";
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public bool Disposed => false;
        public bool Ended => false;
        public object BossPubTimer { get; set; }
        public double BossPubAt { get; set; }
        public double OvertimeApplied { get; set; } = 7;
        public double OvertimeStartReal { get; set; }
        public double nowVal = 1000;
        public double Now() => nowVal;
        public readonly List<object> log = new List<object>();
        public readonly List<(string id, double ms, Action fn)> timers = new List<(string, double, Action)>();
        public double LastPoolAt { get; set; }
        public object PoolTimer { get; set; }
        public string LastPoolKey { get; set; }
        public object BossClock { get; set; }
        public bool BossClockOn { get; set; }
        public bool Paused => false;
        public double GameSpeed => 2;
        public double BossStartAt { get; set; } = double.NaN;
        public void ClearWatchers() { }
        public double Scaled(double ms) => Math.Floor(ms / 2 + 0.5);
        public List<string> HumansShowing(Dictionary<string, object> f) => new List<string>();
        public void LogInfo(string message) => log.Add(new List<object> { "info", message });
        public void TickerText(string text, int priority) => log.Add(new List<object> { "tickerText", text, (double)priority });

        public object Later(double delayMs, Action action)
        {
            var id = "t" + (timers.Count + 1);
            timers.Add((id, delayMs, action));
            return id;
        }
        public void BossPublic() { }
        public void SyncTeamLp() { }
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public List<MatchPlayerState> AlivePlayersList;
        public List<MatchPlayerState> AlivePlayers() => AlivePlayersList ?? new List<MatchPlayerState>();

        // IMatchBossRunHost
        public IMatchFieldRunnerHost RunnerHost => null;
        public string RoomCode => "R1";
        public bool VirtualScheduler => false;
        public MatchHeadlessPacer Pacer { get; set; }
        public string AuthorityFor(Dictionary<string, object> f, string exclude) => "p0";
        public void SendTo(string playerId, Dictionary<string, object> payload) { }
        public void SendStart(string playerId, Dictionary<string, object> f) { }
        public void RunOnServer(Dictionary<string, object> f, string why) { }
        public IMatchSimBattle SpecBattle(Dictionary<string, object> spec, object sharedBoss) => null;
        public void HookBossLeaks(Dictionary<string, object> f, IMatchSimBattle battle) { }
        public void FieldDone(Dictionary<string, object> f) { }
        public void CheckFinalEnd() { }
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });
        public void Broadcast(Dictionary<string, object> msg)
            => log.Add(new List<object> { "broadcast", KitShared.Get(msg, "hp"), KitShared.Get(msg, "max"), KitShared.Get(msg, "teamLp") });

        // IMatchBossFinishHost
        public Dictionary<string, MatchPlayerState> Players { get; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, object>> LastResults { get; set; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public string HiddenBossId => "boss_2";
        public double HiddenLayerSum => 0;
        public bool HiddenReached { get; set; }
        public int Round => 1;
        public double Deadline { get; set; }
        public double OvertimeAt { get; set; }
        public object Runner { get; set; }
        public object BossWaves { get; set; }
        public object BossPairs { get; set; }
        public void StopClientCombat() { }
        public void CollectSimErrors(Dictionary<string, object> f, Dictionary<string, object> res) { }
        public void CharDamageTickers(MatchPlayerState ps, Dictionary<string, object> pp) { }
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object>
            {
                "dispatch", ps.playerId, hook,
                ev.ContainsKey("side") ? ev["side"] : null, KitShared.Get(ev, "mid"),
            });
        public void TickerFor(string kind, List<string> names, Dictionary<string, object> opts)
            => log.Add(new List<object> { "ticker", kind, names.Cast<object>().ToList(), KitShared.Get(opts, "playerId"), KitShared.Get(opts, "param") });
        public void Finish(Dictionary<string, object> result)
            => log.Add(new List<object> { "finish", KitShared.Get(result, "victory"), KitShared.Get(result, "reason") });
        public void StartRound(int round) { }

        // 开始 / 结束宿主
        public string BossId => "boss_1";
        public double Seed => 4242;
        public bool IsSolo { get; set; }
        public string StageId => null;
        public string ModeId => "mode_multi_hard";
        public Rng RngWaves { get; set; }
        public List<string> Factions { get; set; } = new List<string>();
        public MatchWaves.MatchWavesSetup WavesSetup { get; set; }
        public List<MatchPlayerState> Order;
        public IEnumerable<MatchPlayerState> OrderPlayers => Order ?? new List<MatchPlayerState>();
        public bool SchedulerInstant { get; set; }
        public double CombatTimeScale => Gd.CombatTimeScale;
        public double BossOvertimeAfterReal => Gd.BossOvertimeAfterReal;
        public Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset)
            => KitShared.M("side", side, "colOffset", colOffset);
        public IMatchSimBattle NewBossBattle(Dictionary<string, object> opts) => null;
        public void HookBossFieldLeaks(IMatchSimBattle battle) { }
        public void DefaultWatch() => log.Add(new List<object> { "defaultWatch" });
        public object MakeRunner(List<RunnerField> fields, Action<MatchFieldRunner> onTick, Action<MatchFieldRunner> onDone,
            bool emit = true) => null;
        public void StartRunner(object runner) { }
        public Dictionary<string, object> CcField(string fieldId, string kind, List<string> players,
            Dictionary<string, object> opts, Dictionary<string, object> boss)
        {
            log.Add(new List<object> { "ccField", fieldId, boss["poolHp"], boss["poolMax"] });
            return KitShared.M(
                "cc", true, "fieldId", fieldId, "kind", kind, "players", players.Cast<object>().ToList(),
                "battleId", "b." + fieldId, "spec", KitShared.M("fieldId", fieldId),
                "battle", null, "live", true, "done", false, "mode", null, "authority", null,
                "bossAcked", 0.0, "bossBy", new Dictionary<string, object>(StringComparer.Ordinal),
                "lpAcked", 0.0, "lpCum", 0.0);
        }
        public void Launch(List<Dictionary<string, object>> recs)
            => log.Add(new List<object> { "launch", (double)recs.Count });
        public void WatchBossFields(List<Dictionary<string, object>> recs)
            => log.Add(new List<object> { "watch", (double)recs.Count });
    }

    static void CompareMatchBossStart(string path, string root)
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

        BossStartHost MkHost(List<MatchPlayerState> alive, bool instant = false)
        {
            var h = new BossStartHost
            {
                Gd = gd, AlivePlayersList = alive, Order = alive,
                RngWaves = Rng.Create(Rng.DeriveSeed(4242, "waves")),
                IsSolo = alive.Count <= 1, SchedulerInstant = instant,
            };
            foreach (var ps in alive) h.Players[ps.playerId] = ps;
            return h;
        }

        MatchPlayerState Ps(string id, int seat, double lp)
            => new MatchPlayerState { m = new BossHostPlayer(), playerId = id, seat = seat, name = "N" + id, lp = lp };

        List<object> PairList(object pairs)
            => ((pairs as List<List<string>>) ?? new List<List<string>>())
                .Select(g => (object)g.Cast<object>().ToList()).ToList();

        Dictionary<string, object> State(BossStartHost h)
        {
            var fields = new List<object>();
            foreach (var f in h.Fields ?? new List<Dictionary<string, object>>())
            {
                var o = KitShared.Get(f, "opts") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var shared = KitShared.Get(o, "sharedBoss");
                fields.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = KitShared.Get(f, "fieldId"), ["kind"] = KitShared.Get(f, "kind"),
                    ["players"] = KitShared.Get(f, "players"),
                    ["live"] = Json.Truthy(KitShared.Get(f, "live")),
                    ["battle"] = KitShared.Get(f, "battle"),
                    ["opts"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["seed"] = KitShared.Get(o, "seed"), ["kind"] = KitShared.Get(o, "kind"),
                        ["modeId"] = KitShared.Get(o, "modeId"), ["round"] = KitShared.Get(o, "round"),
                        ["stageId"] = KitShared.Get(o, "stageId"),
                        ["rect"] = KitShared.Get(o, "rect"),
                        ["area"] = o.ContainsKey("area") ? o["area"] : null,
                        ["timeLimit"] = KitShared.Get(o, "timeLimit"),
                        ["players"] = KitShared.Get(o, "players"),
                        ["spawns"] = KitShared.Get(o, "spawns"),
                        ["routes"] = KitShared.Get(o, "routes"),
                        ["sharedMax"] = shared is IMatchBossPool sp ? (object)sp.MaxHp : null,
                        ["sharedHp"] = shared is IMatchBossPool sh ? (object)sh.Hp : null,
                        ["flags"] = KitShared.Get(o, "flags"),
                        ["fieldId"] = KitShared.Get(o, "fieldId"),
                        ["enemyOverrides"] = KitShared.Get(o, "enemyOverrides"),
                        ["waveId"] = KitShared.Get(o, "waveId"),
                        ["bossId"] = KitShared.Get(o, "bossId"),
                        ["recon"] = o.ContainsKey("reconChannel"),
                    },
                });
            }
            object pool = null;
            if (h.BossPool != null)
                pool = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["max"] = h.BossPool.MaxHp, ["hp"] = h.BossPool.Hp };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["phase"] = h.Phase, ["teamLp"] = h.TeamLp,
                ["lastResults"] = (double)h.LastResults.Count,
                ["bossPairs"] = h.BossPairs == null ? null : PairList(h.BossPairs),
                ["pool"] = pool, ["deadline"] = h.Deadline, ["overtimeAt"] = h.OvertimeAt,
                ["bossStartAt"] = double.IsNaN(h.BossStartAt) ? null : (object)h.BossStartAt,
                ["bossClockOn"] = h.BossClockOn, ["bossClock"] = h.BossClock,
                ["overtimeStart"] = h.OvertimeStartReal, ["overtimeApplied"] = h.OvertimeApplied,
                ["fields"] = fields,
                ["timers"] = h.timers.Select(t => (object)t.id).ToList(),
            };
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        {
            var alive = new List<MatchPlayerState> { Ps("p0", 0, 5), Ps("p1", 1, 5) };
            var h = MkHost(alive);
            MatchBossRounds.StartFinalAssault(h, false);
            got["start.duo"] = State(h);
        }
        {
            var alive = new List<MatchPlayerState> { Ps("p0", 0, 5) };
            var h = MkHost(alive);
            MatchBossRounds.StartFinalAssault(h, false);
            got["start.solo"] = State(h);
        }
        {
            var alive = new List<MatchPlayerState> { Ps("p0", 0, 5), Ps("p1", 1, 5), Ps("p2", 2, 5), Ps("p3", 3, 5) };
            var h = MkHost(alive);
            MatchBossRounds.StartFinalAssault(h, false);
            got["start.four"] = State(h);
        }
        {
            var alive = new List<MatchPlayerState> { Ps("p0", 0, 5), Ps("p1", 1, 5) };
            var h = MkHost(alive);
            MatchBossRounds.StartFinalAssault(h, true);
            got["start.hidden"] = State(h);
        }
        {
            var h = MkHost(new List<MatchPlayerState>());
            MatchBossRounds.StartFinalAssault(h, false);
            got["start.eliminated"] = State(h);
        }
        {
            var alive = new List<MatchPlayerState> { Ps("p0", 0, 5) };
            var h = MkHost(alive, instant: true);
            MatchBossRounds.StartFinalAssault(h, false);
            got["start.instant"] = State(h);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbossstart." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want)
            {
                int d = 0;
                while (d < have.Length && d < want.Length && have[d] == want[d]) d++;
                int from = Math.Max(0, d - 120);
                Fail("matchbossstart." + name + " @" + d + "\n  got=" + have.Substring(from, Math.Min(360, have.Length - from))
                    + "\n want=" + want.Substring(from, Math.Min(360, want.Length - from)));
            }
            count++;
        }
        Console.WriteLine("matchbossstart 对拍 " + count + " 项");
    }
}
