// Stronghold.Sim.Parity / MatchBossRoundsParity.cs
//
// server/match/match/bossRounds.js 的记账部分（血池上限 / 预算 / 累计记账 / 队伍 LP / 加时 / LP 份额）对拍（第 581 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BossHostPlayer : IMatchHost
    {
        public int NextUid() => 0;
        public int Round => 1;
        public string Phase => "";
        public readonly Dictionary<string, int> marks = new Dictionary<string, int>(StringComparer.Ordinal);
        public void MarkPrivate(MatchPlayerState ps)
        {
            marks.TryGetValue(ps.playerId, out var n);
            marks[ps.playerId] = n + 1;
        }
    }

    sealed class BossRoundsHost : IMatchBossRoundsHost
    {
        public IMatchGameData Gd { get; set; }
        public double elapsed;
        public double FieldElapsed(Dictionary<string, object> f) => elapsed;
        public MatchFinalAssault.SharedBossPool pool;
        public IMatchBossPool BossPool { get => pool; set => pool = value as MatchFinalAssault.SharedBossPool; }
        public string FinalEnding { get; set; }
        public double? TeamLp { get; set; }
        public bool ClientCombat { get; set; }
        public string Phase { get; set; } = "COMBAT";
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public bool Disposed => false;
        public bool Ended => false;
        public object BossPubTimer { get; set; }
        public double BossPubAt { get; set; }
        public double OvertimeApplied { get; set; }
        public double OvertimeStartReal { get; set; } = 150;
        public double now;
        public double Now() => now;
        public readonly List<object> log = new List<object>();
        public readonly List<(string id, double delay, Action action)> timers = new List<(string, double, Action)>();
        int seq;
        public List<MatchPlayerState> alive = new List<MatchPlayerState>();

        public object Later(double delayMs, Action action)
        {
            var id = "t" + (++seq);
            timers.Add((id, delayMs, action));
            return id;
        }

        public void BossPublic() => MatchBossRounds.BossPublic(this);
        public void SyncTeamLp() => MatchBossRounds.SyncTeamLp(this);
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public List<MatchPlayerState> AlivePlayers() => alive;
    }

    static void CompareMatchBossRounds(string path, string root)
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

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Field(string id, Dictionary<string, object> over = null)
        {
            var f = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true, ["fieldId"] = id, ["kind"] = "boss",
                ["players"] = new List<object> { "p0", "p1" }, ["battleId"] = "b." + id,
                ["done"] = false, ["mode"] = "client", ["authority"] = "p0", ["resultSource"] = null,
                ["bossAcked"] = 0.0, ["bossBy"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["bossReported"] = null, ["lpAcked"] = 0.0, ["lpCum"] = 0.0, ["lpReported"] = 0.0,
                ["leaksBy"] = null,
            };
            if (over != null) foreach (var kv in over) f[kv.Key] = kv.Value;
            return f;
        }

        object FSum(Dictionary<string, object> f) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["bossAcked"] = KitShared.Get(f, "bossAcked"),
            ["bossBy"] = KitShared.Get(f, "bossBy"),
            ["bossReported"] = KitShared.Get(f, "bossReported"),
            ["lpAcked"] = KitShared.Get(f, "lpAcked"),
            ["lpCum"] = KitShared.Get(f, "lpCum"),
            ["lpReported"] = KitShared.Get(f, "lpReported"),
            ["leaksBy"] = KitShared.Get(f, "leaksBy"),
        };

        // ---- _bossPoolHp / _bossEnemyOverrides ---------------------------------------------------------------------
        var poolCases = new (IMatchGameData gd, string bossId, double alive)[]
        {
            (gd, "boss_1", 4),
        };
        for (int i = 0; i < poolCases.Length; i++)
        {
            var c = poolCases[i];
            got["poolHp." + i] = MatchBossRounds.BossPoolHpFor(c.gd, c.bossId, c.alive);
        }
        // ---- 预算 --------------------------------------------------------------------------------------------------
        var poolBudget = new MatchFinalAssault.SharedBossPool(1000);
        got["budget.dmg"] = MatchBossRounds.BossDmgBudget(poolBudget, 10);
        got["budget.lp"] = MatchBossRounds.BossLpBudget(10);
        got["budget.zero"] = new List<object>
        {
            MatchBossRounds.BossDmgBudget(poolBudget, 0), MatchBossRounds.BossLpBudget(0),
        };

        // ---- _creditBoss -------------------------------------------------------------------------------------------
        object RunCredit(double elapsed, double? poolMax, string finalEnding, Dictionary<string, object> field,
            object cum, object by)
        {
            var h = new BossRoundsHost
            {
                Gd = gd, elapsed = elapsed, FinalEnding = finalEnding,
                BossPool = poolMax.HasValue ? new MatchFinalAssault.SharedBossPool(poolMax.Value) : null,
            };
            MatchBossRounds.CreditBoss(h, field, cum, by);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(),
                ["f"] = FSum(field),
                ["pool"] = h.BossPool != null
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["hp"] = h.pool.hp,
                        ["byPlayer"] = h.pool.byPlayer.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                    }
                    : null,
            };
        }
        got["credit.0"] = RunCredit(1, 1000, null, Field("b1"), 150.0, KitShared.M("p0", 100.0, "p1", 50.0));
        {
            var f2 = Field("b2");
            var h = new BossRoundsHost { Gd = gd, elapsed = 1, BossPool = new MatchFinalAssault.SharedBossPool(1000) };
            MatchBossRounds.CreditBoss(h, f2, 150.0, KitShared.M("p0", 100.0, "p1", 50.0));
            MatchBossRounds.CreditBoss(h, f2, 250.0, KitShared.M("p0", 200.0, "p1", 50.0));
            got["credit.1"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["f"] = FSum(f2),
                ["pool"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hp"] = h.pool.hp,
                    ["byPlayer"] = h.pool.byPlayer.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                },
            };
        }
        got["credit.2"] = RunCredit(1, 1000, null, Field("b3"), 150.0, null);
        got["credit.3"] = RunCredit(1, 1000, "forced", Field("b4"), 150.0, KitShared.M("p0", 100.0));
        got["credit.4"] = RunCredit(1, null, null, Field("b5"), 150.0, KitShared.M("p0", 100.0));
        got["credit.5"] = RunCredit(1, 1000, null, Field("b6"), double.NaN, KitShared.M("p0", 100.0));
        got["credit.6"] = RunCredit(1, 1000, null,
            Field("b7", new Dictionary<string, object>(StringComparer.Ordinal) { ["bossAcked"] = 500.0 }),
            150.0, KitShared.M("p0", 100.0));

        // ---- _creditLp ---------------------------------------------------------------------------------------------
        {
            var f1 = Field("l1");
            var h = new BossRoundsHost { Gd = gd, elapsed = 0 };
            MatchBossRounds.CreditLp(h, f1, 40.0, true);
            MatchBossRounds.CreditLp(h, f1, 40.0, true);
            got["lp.0"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h.log.ToList(), ["f"] = FSum(f1),
            };
            var f2 = Field("l2");
            var h2 = new BossRoundsHost { Gd = gd, elapsed = 5 };
            MatchBossRounds.CreditLp(h2, f2, 40.0, true);
            got["lp.1"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h2.log.ToList(), ["f"] = FSum(f2),
            };
            var f3 = Field("l3");
            var h3 = new BossRoundsHost { Gd = gd };
            MatchBossRounds.CreditLp(h3, f3, 3.0, false);
            MatchBossRounds.CreditLp(h3, f3, 2.0, false);
            got["lp.2"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h3.log.ToList(), ["f"] = FSum(f3),
            };
            var h4 = new BossRoundsHost { Gd = gd };
            MatchBossRounds.CreditLp(h4, Field("l4"), -1.0, false);
            MatchBossRounds.CreditLp(h4, Field("l5"), double.NaN, false);
            got["lp.3"] = h4.log.ToList();
        }

        // ---- _noteLeaksBy / _bossLeaksAgree ------------------------------------------------------------------------
        {
            var f = Field("n1");
            var h = new BossRoundsHost { Gd = gd };
            MatchBossRounds.NoteLeaksBy(f, KitShared.M("p0", 2.0, "p1", 1.0));
            MatchBossRounds.NoteLeaksBy(f, KitShared.M("p0", 1.0, "p1", 3.0));
            got["leaksBy.0"] = f["leaksBy"];
            var f2 = Field("n2");
            MatchBossRounds.NoteLeaksBy(f2, null);
            got["leaksBy.1"] = f2["leaksBy"];
            var res = KitShared.M("perPlayer", KitShared.M(
                "p0", KitShared.M("leaked", KitShared.L(KitShared.M("lpr", 1.0), KitShared.M("lpr", 2.0))),
                "p1", KitShared.M("leaked", KitShared.L())));
            var agree = new List<object>();
            agree.Add(MatchBossRounds.BossLeaksAgree(Field("a1"), res, "p0"));
            agree.Add(MatchBossRounds.BossLeaksAgree(Field("a2", new Dictionary<string, object>(StringComparer.Ordinal)
                { ["resultSource"] = "server" }), res, "p0"));
            agree.Add(MatchBossRounds.BossLeaksAgree(Field("a3", new Dictionary<string, object>(StringComparer.Ordinal)
                { ["lpReported"] = 5.0, ["leaksBy"] = null }), res, "p0"));
            agree.Add(MatchBossRounds.BossLeaksAgree(Field("a4", new Dictionary<string, object>(StringComparer.Ordinal)
                { ["lpReported"] = 5.0, ["leaksBy"] = KitShared.M("p0", 3.0, "p1", 0.0) }), res, "p0"));
            agree.Add(MatchBossRounds.BossLeaksAgree(Field("a5", new Dictionary<string, object>(StringComparer.Ordinal)
                { ["lpReported"] = 5.0, ["leaksBy"] = KitShared.M("p0", 4.0, "p1", 0.0) }), res, "p0"));
            agree.Add(MatchBossRounds.BossLeaksAgree(Field("a6", new Dictionary<string, object>(StringComparer.Ordinal)
                { ["cc"] = false, ["lpReported"] = 5.0, ["leaksBy"] = null }), res, "p0"));
            agree.Add(MatchBossRounds.BossLeaksAgree(Field("a7", new Dictionary<string, object>(StringComparer.Ordinal)
                { ["lpReported"] = 5.0, ["leaksBy"] = KitShared.M("p0", 3.0) }), res, "p1"));
            got["agree"] = agree;
        }

        // ---- _bossLeak / _teamLpLoss / _bossPublic ------------------------------------------------------------------
        {
            var h = new BossRoundsHost { Gd = gd, TeamLp = 100 };
            MatchBossRounds.BossLeak(h, KitShared.M("lpr", 2.0));
            MatchBossRounds.BossLeak(h, KitShared.M());
            MatchBossRounds.BossLeak(h, null);
            got["leak.0"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["teamLp"] = h.TeamLp, ["log"] = h.log.ToList() };
            var h2 = new BossRoundsHost { Gd = gd, TeamLp = null };
            MatchBossRounds.BossLeak(h2, KitShared.M("lpr", 2.0));
            got["leak.1"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["teamLp"] = h2.TeamLp, ["log"] = h2.log.ToList() };

            var h3 = new BossRoundsHost { Gd = gd, TeamLp = 50 };
            MatchBossRounds.TeamLpLoss(h3, 5.0);
            MatchBossRounds.TeamLpLoss(h3, 0.0);
            MatchBossRounds.TeamLpLoss(h3, -3.0);
            MatchBossRounds.TeamLpLoss(h3, double.NaN);
            MatchBossRounds.TeamLpLoss(h3, 100.0);
            got["lpLoss.0"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["teamLp"] = h3.TeamLp, ["log"] = h3.log.ToList() };

            var h4 = new BossRoundsHost
            {
                Gd = gd, TeamLp = 50, ClientCombat = true, Phase = Phase.FINAL_ASSAULT,
                Fields = new List<Dictionary<string, object>> { Field("c1") },
            };
            MatchBossRounds.TeamLpLoss(h4, 5.0);
            got["lpLoss.1"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["teamLp"] = h4.TeamLp, ["log"] = h4.log.ToList(), ["timer"] = h4.BossPubTimer,
                ["timers"] = h4.timers.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                { ["id"] = t.id, ["delay"] = t.delay }).ToList(),
            };

            var h5 = new BossRoundsHost { Gd = gd, now = 200, BossPubAt = 100 };
            MatchBossRounds.BossPublic(h5);
            MatchBossRounds.BossPublic(h5);
            got["public.arm"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = h5.log.ToList(),
                ["timers"] = h5.timers.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                { ["id"] = t.id, ["delay"] = t.delay }).ToList(),
                ["timer"] = h5.BossPubTimer,
            };
            h5.timers[0].action();
            got["public.fire"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h5.log.ToList(), ["timer"] = h5.BossPubTimer, ["at"] = h5.BossPubAt };
        }

        // ---- _applyOvertime ----------------------------------------------------------------------------------------
        {
            var h = new BossRoundsHost { Gd = gd, TeamLp = 100, OvertimeStartReal = 150 };
            MatchBossRounds.ApplyOvertime(h, 0);
            MatchBossRounds.ApplyOvertime(h, 1000);
            MatchBossRounds.ApplyOvertime(h, 1200);
            got["overtime.0"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["teamLp"] = h.TeamLp, ["applied"] = h.OvertimeApplied, ["log"] = h.log.ToList() };
        }

        // ---- _syncTeamLp -------------------------------------------------------------------------------------------
        {
            List<object> Row(IEnumerable<MatchPlayerState> ps, BossHostPlayer fk)
                => ps.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["lp"] = p.lp,
                    ["dirty"] = (double)(fk.marks.TryGetValue(p.playerId, out var dv) ? dv : 0),
                }).ToList();
            MatchPlayerState Mk(int seat, double? lpAtFinal, double lp, BossHostPlayer fk)
                => new MatchPlayerState
                {
                    playerId = "p" + seat, seat = seat, lp = lp, lpAtFinal = lpAtFinal, m = fk,
                };

            var fake = new BossHostPlayer();
            var alive = new List<MatchPlayerState> { Mk(0, 10, 10, fake), Mk(1, 20, 20, fake), Mk(2, 30, 30, fake) };
            var h = new BossRoundsHost { Gd = gd, TeamLp = 25, alive = alive };
            MatchBossRounds.SyncTeamLp(h);
            got["sync.0"] = Row(alive, fake);

            var fake1 = new BossHostPlayer();
            var alive0 = new List<MatchPlayerState> { Mk(0, 0, 5, fake1), Mk(1, 0, 5, fake1), Mk(2, 0, 5, fake1) };
            var h2 = new BossRoundsHost { Gd = gd, TeamLp = 25, alive = alive0 };
            MatchBossRounds.SyncTeamLp(h2);
            got["sync.1"] = Row(alive0, fake1);

            var fake2 = new BossHostPlayer();
            var aliveNull = new List<MatchPlayerState> { Mk(0, null, 3, fake2) };
            var h3 = new BossRoundsHost { Gd = gd, TeamLp = 25, alive = aliveNull };
            MatchBossRounds.SyncTeamLp(h3);
            got["sync.2"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["lp"] = aliveNull[0].lp, ["dirty"] = (double)(fake2.marks.TryGetValue("p0", out var d2) ? d2 : 0) };

            var fake3 = new BossHostPlayer();
            var h4 = new BossRoundsHost { Gd = gd, TeamLp = null, alive = new List<MatchPlayerState> { Mk(0, 10, 3, fake3) } };
            MatchBossRounds.SyncTeamLp(h4);
            got["sync.3"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["lp"] = h4.alive[0].lp, ["dirty"] = (double)(fake3.marks.TryGetValue("p0", out var d3) ? d3 : 0), ["teamLp"] = h4.TeamLp };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbossrounds." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbossrounds." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchbossrounds 对拍 " + n + " 项");
    }
}



