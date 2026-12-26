// Stronghold.Sim.Parity / MatchBossTickParity.cs
//
// server/match/match/bossRounds.js 的 `_openTeamLp` / `_settleBossBounties` / `_bossTick` 对拍（第 589 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BossTickRunner : IMatchBossTickRunner
    {
        public double time;
        public int ticks;
        public readonly List<string> forced = new List<string>();
        public double Time => time;
        public int Ticks => ticks;
        public void ForceAllPublic(string reason = "forced") => forced.Add(reason);
    }

    sealed class BossTickHost : IMatchBossTickHost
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
        public bool Disposed => false;
        public bool Ended => false;
        public object BossPubTimer { get; set; }
        public double BossPubAt { get; set; }
        public double OvertimeApplied { get; set; }
        public double OvertimeStartReal { get; set; } = 150;
        public double nowVal = 1000;
        public double Now() => nowVal;
        public readonly List<object> log = new List<object>();
        public readonly List<(string h, double ms, Action fn)> timers = new List<(string, double, Action)>();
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
        public void Flush() => log.Add(new List<object> { "flush" });
        public void Broadcast(Dictionary<string, object> msg) => log.Add(new List<object> { "broadcast", msg });
        public List<MatchPlayerState> AlivePlayersList;
        public List<MatchPlayerState> AlivePlayers() => AlivePlayersList ?? new List<MatchPlayerState>();
    }

    static void CompareMatchBossTick(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        var host = new BossHostPlayer();

        BossTickHost MkHost(double? teamLp, double? poolHp, List<Dictionary<string, object>> fields)
        {
            var h = new BossTickHost { TeamLp = teamLp, Fields = fields };
            h.log.Clear();
            h.Gd = new BossEndGd { log = h.log };
            if (poolHp.HasValue)
            {
                h.pool = new MatchFinalAssault.SharedBossPool(1000);
                h.pool.hp = poolHp.Value;
            }
            return h;
        }

        // ---- _openTeamLp -------------------------------------------------------------------------------------------
        {
            var players = new List<MatchPlayerState>
            {
                new MatchPlayerState { m = host, playerId = "p0", lp = 3 },
                new MatchPlayerState { m = host, playerId = "p1", lp = 5.7 },
                new MatchPlayerState { m = host, playerId = "p2", lp = -2 },
            };
            var h = MkHost(100, null, new List<Dictionary<string, object>>());
            h.AlivePlayersList = players;
            MatchBossRounds.OpenTeamLp(h);
            got["openTeamLp"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["teamLp"] = h.TeamLp,
                ["at"] = players.Select(p => (object)p.lpAtFinal).ToList(),
            };
        }

        // ---- _settleBossBounties -----------------------------------------------------------------------------------
        (MatchPlayerState ps, BossHostPlayer ph) Ps(List<(string payout, double coin, double roundsLeft)> bounties,
            double funds = 0)
        {
            var ph = new BossHostPlayer();
            var ps = new MatchPlayerState { m = ph, playerId = "p0" };
            ps.pendingFunds = 0;
            ps.stats["fundsGained"] = funds;
            foreach (var (payout, coin, roundsLeft) in bounties)
                ps.bounties.Add(KitShared.M(
                    "card", KitShared.M("payout", payout, "coin", coin),
                    "roundsLeft", roundsLeft));
            return (ps, ph);
        }
        Dictionary<string, object> St(MatchPlayerState ps, BossHostPlayer ph)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pendingFunds"] = ps.pendingFunds,
                ["fundsGained"] = ps.stats["fundsGained"],
                ["dirtied"] = (double)(ph.marks.TryGetValue("p0", out var d) ? d : 0),
                ["bounties"] = ps.bounties.Select(b => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["card"] = b["card"], ["roundsLeft"] = b["roundsLeft"],
                }).ToList(),
            };
        {
            var (ps, ph) = Ps(new List<(string, double, double)>
            {
                ("perfect", 5, 2), ("perfect", 7, 1), ("normal", 9, 3),
            }, 4);
            MatchBossRounds.SettleBossBounties(ps, KitShared.M("coins", 12.7), true);
            got["bounties.perfect"] = St(ps, ph);
        }
        {
            var (ps, ph) = Ps(new List<(string, double, double)> { ("perfect", 5, 2) });
            MatchBossRounds.SettleBossBounties(ps, KitShared.M("coins", 3.0), false);
            got["bounties.plain"] = St(ps, ph);
        }
        {
            var (ps, ph) = Ps(new List<(string, double, double)>(0), 4);
            MatchBossRounds.SettleBossBounties(ps, KitShared.M(), true);
            got["bounties.none"] = St(ps, ph);
        }
        {
            var (ps, ph) = Ps(new List<(string, double, double)> { ("normal", 9, 1) });
            MatchBossRounds.SettleBossBounties(ps, KitShared.M("coins", 0.0), false);
            got["bounties.zero"] = St(ps, ph);
        }

        // ---- _bossTick ---------------------------------------------------------------------------------------------
        {
            var h = MkHost(0, 500, new List<Dictionary<string, object>> { KitShared.M("cc", true) });
            var runner = new BossTickRunner { time = 2, ticks = 30 };
            MatchBossRounds.BossTick(h, runner);
            got["tick.force"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["forced"] = runner.forced.Cast<object>().ToList(),
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.h, t.ms }).ToList(),
                ["pubTimer"] = h.BossPubTimer,
            };
        }
        {
            var h = MkHost(100, 500, new List<Dictionary<string, object>> { KitShared.M("cc", true) });
            var runner = new BossTickRunner { time = 1, ticks = 5 };
            MatchBossRounds.BossTick(h, runner);
            got["tick.cc"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["forced"] = runner.forced.Cast<object>().ToList(),
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.h, t.ms }).ToList(),
                ["pubTimer"] = h.BossPubTimer,
            };
        }
        {
            var h = MkHost(100, 500, new List<Dictionary<string, object>> { KitShared.M("cc", false) });
            var runner = new BossTickRunner { time = 1, ticks = 6 };
            MatchBossRounds.BossTick(h, runner);
            got["tick.markPublic"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["forced"] = runner.forced.Cast<object>().ToList() };
        }
        {
            var h = MkHost(100, 500, new List<Dictionary<string, object>> { KitShared.M("cc", false) });
            var runner = new BossTickRunner { time = 1, ticks = 30 };
            MatchBossRounds.BossTick(h, runner);
            got["tick.flush30"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["forced"] = runner.forced.Cast<object>().ToList() };
        }
        {
            var h = MkHost(null, 500, new List<Dictionary<string, object>> { KitShared.M("cc", true) });
            var runner = new BossTickRunner { time = 0, ticks = 30 };
            MatchBossRounds.BossTick(h, runner);
            got["tick.nullLp"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["forced"] = runner.forced.Cast<object>().ToList(),
                ["timers"] = h.timers.Select(t => (object)new List<object> { t.h, t.ms }).ToList(),
                ["pubTimer"] = h.BossPubTimer,
            };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbosstick." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbosstick." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbosstick 对拍 " + count + " 项");
    }
}
