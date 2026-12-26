// Stronghold.Sim.Parity / MatchBossFinishParity.cs
//
// server/match/match/bossRounds.js 的 `_finishFinal` / `_finalDone` / `devNextRoundAfterBoss` 对拍（第 590 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BossFinishHost : IMatchBossFinishHost
    {
        public IMatchGameData Gd { get; set; }
        public double FieldElapsed(Dictionary<string, object> f) => 0;
        public MatchFinalAssault.SharedBossPool pool;
        public IMatchBossPool BossPool { get => pool; set => pool = value as MatchFinalAssault.SharedBossPool; }
        public string FinalEnding { get; set; }
        public double? TeamLp { get; set; } = 100;
        public bool ClientCombat => false;
        public string Phase { get; set; } = "FINAL_ASSAULT";
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public bool Disposed => false;
        public bool Ended => false;
        public object BossPubTimer { get; set; }
        public double BossPubAt { get; set; }
        public double OvertimeApplied { get; set; }
        public double OvertimeStartReal { get; set; } = 150;
        public double Now() => 1000;
        public double GameSpeed => 2;
        public double BossStartAt { get; set; }
        public void ClearWatchers() { }
        public object BossClock { get; set; }
        public bool BossClockOn { get; set; }
        public bool Paused => false;
        public double LastPoolAt { get; set; }
        public object PoolTimer { get; set; }
        public string LastPoolKey { get; set; }
        public double Scaled(double ms) => Math.Floor(ms / 2 + 0.5);
        public List<string> HumansShowing(Dictionary<string, object> f) => new List<string>();
        public void LogInfo(string message) => log.Add(new List<object> { "info", message });

        public Dictionary<string, MatchPlayerState> Players { get; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, object>> LastResults { get; set; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public string HiddenBossId => null;
        public double HiddenLayerSum => 0;
        public bool HiddenReached { get; set; }
        public int Round => 3;
        public double Deadline { get; set; }
        public double OvertimeAt { get; set; }
        public object Runner { get; set; }
        public object BossWaves { get; set; }
        public object BossPairs { get; set; }

        public readonly List<object> log = new List<object>();
        public readonly List<(string h, double ms, Action fn)> timers = new List<(string, double, Action)>();

        public object Later(double delayMs, Action action)
        {
            var h = "t" + delayMs;
            timers.Add((h, delayMs, action));
            return h;
        }
        public void BossPublic() { }
        public void SyncTeamLp() => log.Add(new List<object> { "syncTeamLp" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public List<MatchPlayerState> AlivePlayers() => Players.Values.ToList();

        // IMatchBossRunHost
        public IMatchFieldRunnerHost RunnerHost => null;
        public string RoomCode => "R1";
        public bool VirtualScheduler => false;
        public MatchHeadlessPacer Pacer { get; set; }
        public string AuthorityFor(Dictionary<string, object> f, string exclude) => null;
        public void SendTo(string playerId, Dictionary<string, object> payload) { }
        public void SendStart(string playerId, Dictionary<string, object> f) { }
        public void RunOnServer(Dictionary<string, object> f, string why) { }
        public IMatchSimBattle SpecBattle(Dictionary<string, object> spec, object sharedBoss) => null;
        public void HookBossLeaks(Dictionary<string, object> f, IMatchSimBattle battle) { }
        public void FieldDone(Dictionary<string, object> f) { }
        public void CheckFinalEnd() { }
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e.Message });

        public void Broadcast(Dictionary<string, object> msg) { }
        public void StopClientCombat() => log.Add(new List<object> { "stopClientCombat" });
        public void CollectSimErrors(Dictionary<string, object> f, Dictionary<string, object> res)
            => log.Add(new List<object> { "collectSimErrors", KitShared.Get(f, "fieldId"), res != null });
        public void CharDamageTickers(MatchPlayerState ps, Dictionary<string, object> pp)
            => log.Add(new List<object> { "charDamage", ps.playerId, KitShared.Get(pp, "killed") });
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object>
            {
                "dispatch", ps.playerId, hook, KitShared.Get(ev, "perfect"), KitShared.Get(ev, "boss"),
                KitShared.Get(ev, "lpLoss"),
            });
        public void TickerText(string text, int priority) => log.Add(new List<object> { "ticker", text, (double)priority });
        public void Finish(Dictionary<string, object> result) => log.Add(new List<object>
        {
            "finish", KitShared.Get(result, "victory"), KitShared.Get(result, "hiddenCleared"),
            KitShared.Get(result, "reason"),
        });
        public void StartRound(int round) => log.Add(new List<object> { "startRound", (double)round });
    }

    static void CompareMatchBossFinish(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Field(string id, List<object> players)
            => KitShared.M(
                "cc", false, "fieldId", id, "kind", "boss", "players", players, "done", false, "live", true,
                "bossAcked", 0.0, "bossBy", new Dictionary<string, object>(StringComparer.Ordinal),
                "result", null, "resultSource", null);

        BossFinishHost MkHost(List<MatchPlayerState> players, List<Dictionary<string, object>> fields,
            double? poolHp, string phase = "FINAL_ASSAULT")
        {
            var h = new BossFinishHost { Phase = phase, Fields = fields };
            h.BossPool = poolHp.HasValue ? new MatchFinalAssault.SharedBossPool(1000) : null;
            if (poolHp.HasValue) h.pool.hp = poolHp.Value;
            foreach (var ps in players) h.Players[ps.playerId] = ps;
            return h;
        }

        MatchPlayerState MkPs(string id, Dictionary<string, object> over = null)
        {
            var ps = new MatchPlayerState { m = new BossHostPlayer(), playerId = id, name = "N" + id };
            ps.stats["dmgDealt"] = 1.0;
            ps.stats["kills"] = 0.0;
            ps.stats["fundsGained"] = 0.0;
            if (over != null)
            {
                if (over.ContainsKey("bounties")) ps.bounties = (List<Dictionary<string, object>>)over["bounties"];
            }
            return ps;
        }

        Dictionary<string, object> State(BossFinishHost h, MatchPlayerState ps) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["log"] = h.log.ToList(),
            ["timers"] = h.timers.Select(t => (object)new List<object> { t.h, t.ms }).ToList(),
            ["deadline"] = h.Deadline, ["overtimeAt"] = h.OvertimeAt,
            ["runner"] = h.Runner == null ? "null" : h.Runner,
            ["lastResults"] = h.LastResults.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
            ["ps"] = ps == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dmgDealt"] = ps.stats["dmgDealt"], ["kills"] = ps.stats["kills"],
                ["creditedKills"] = ps.creditedKills, ["pendingFunds"] = ps.pendingFunds,
                ["fundsGained"] = ps.stats["fundsGained"],
                ["dirtied"] = (double)(((BossHostPlayer)ps.m).marks.TryGetValue(ps.playerId, out var d) ? d : 0),
                ["bounties"] = (double)ps.bounties.Count,
            },
        };

        Dictionary<string, object> Pp(double killed = 3, bool perfect = true, bool synthetic = false,
            List<object> leaked = null, double coins = 4)
            => KitShared.M(
                "damageDealt", 12.5, "killed", killed, "creditedKills", 2.0, "perfect", perfect,
                "leaked", leaked ?? new List<object>(), "synthetic", synthetic, "coins", coins);

        // ---- 胜利 --------------------------------------------------------------------------------------------------
        {
            var ps = MkPs("p0", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bounties"] = new List<Dictionary<string, object>>
                {
                    KitShared.M("card", KitShared.M("payout", "perfect", "coin", 5.0), "roundsLeft", 2.0),
                },
            });
            var h = MkHost(new List<MatchPlayerState> { ps },
                new List<Dictionary<string, object>> { Field("b1", new List<object> { "p0", "p1" }) }, 0);
            MatchBossRounds.FinishFinal(h, false, f => KitShared.M(
                "perPlayer", KitShared.M("p0", Pp(), "p1", Pp(3, false, false, null, 4)), "synthetic", false));
            h.timers[0].fn();
            got["finish.victory"] = State(h, ps);
        }

        // ---- 隐秘核心 ----------------------------------------------------------------------------------------------
        {
            var ps = MkPs("p0");
            var h = MkHost(new List<MatchPlayerState> { ps },
                new List<Dictionary<string, object>> { Field("f1", new List<object> { "p0" }) }, 0, "HIDDEN_CORE");
            MatchBossRounds.FinishFinal(h, true, f => KitShared.M(
                "perPlayer", KitShared.M("p0", Pp()), "synthetic", false));
            h.timers[0].fn();
            got["finish.hiddenWin"] = State(h, ps);

            var q = MkPs("p0");
            var b = MkHost(new List<MatchPlayerState> { q },
                new List<Dictionary<string, object>> { Field("f1", new List<object> { "p0" }) }, 50, "HIDDEN_CORE");
            MatchBossRounds.FinishFinal(b, true, f => KitShared.M(
                "perPlayer", KitShared.M("p0", Pp()), "synthetic", false));
            b.timers[0].fn();
            got["finish.hiddenLose"] = State(b, q);
        }

        // ---- 阶段不对 ----------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>(),
                new List<Dictionary<string, object>> { Field("f1", new List<object> { "p0" }) }, 0, "COMBAT");
            MatchBossRounds.FinishFinal(h, false, f => KitShared.M("perPlayer", KitShared.M(), "synthetic", false));
            got["finish.wrongPhase"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["timers"] = (double)h.timers.Count };
        }

        // ---- 替身 / 计数的漏怪 ⇒ 不完美 ----------------------------------------------------------------------------
        {
            var a = MkPs("p0", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bounties"] = new List<Dictionary<string, object>>
                {
                    KitShared.M("card", KitShared.M("payout", "perfect", "coin", 5.0), "roundsLeft", 2.0),
                },
            });
            var h = MkHost(new List<MatchPlayerState> { a },
                new List<Dictionary<string, object>> { Field("f1", new List<object> { "p0" }) }, 0);
            MatchBossRounds.FinishFinal(h, false, f => KitShared.M(
                "perPlayer", KitShared.M("p0", Pp(3, true, true)), "synthetic", true));
            h.timers[0].fn();
            got["finish.synthetic"] = State(h, a);

            var b = MkPs("p0", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bounties"] = new List<Dictionary<string, object>>
                {
                    KitShared.M("card", KitShared.M("payout", "perfect", "coin", 5.0), "roundsLeft", 2.0),
                },
            });
            var h2 = MkHost(new List<MatchPlayerState> { b },
                new List<Dictionary<string, object>> { Field("f1", new List<object> { "p0" }) }, 0);
            MatchBossRounds.FinishFinal(h2, false, f => KitShared.M(
                "perPlayer", KitShared.M("p0", Pp(3, true, false,
                    new List<object> { KitShared.M("counted", true) })), "synthetic", false));
            h2.timers[0].fn();
            got["finish.leaked"] = State(h2, b);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbossfinish." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbossfinish." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbossfinish 对拍 " + count + " 项");
    }
}
