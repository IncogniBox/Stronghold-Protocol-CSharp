// Stronghold.Sim.Parity / MatchBotRehearsalParity.cs
//
// server/match/bot.js 的布阵排练对拍（第 622 批）：distinctPlans / candidateOpts / createRehearsal / rehearse。
// 候选布阵真的各跑一场战斗；`_normalOpts` / `newBattle` 由本文件的宿主面提供。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotRehearsalHost : MatchBot.IMatchBotRehearsalHost, IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public string Phase => "PREP";
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();

        public MatchWaves.WaveBuild Wave { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public string StageId { get; set; }
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
        public int BotRehearsal { get; set; } = 3;

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => false;
        public double RngBots() => 0.5;

        public LayoutPlan Rehearse(MatchPlayerState ps, List<Dictionary<string, object>> chosen, List<LayoutPlan> plans)
            => MatchBot.Rehearse(this, ps, chosen, plans);

        public object Tables { get; set; }
        public double BaseSeed { get; set; } = 42;
        public double BaseTimeLimit { get; set; } = 45;

        public static List<object> Spawns() => KitShared.L(
            KitShared.M("time", 3.0, "key", "enemy_1000_gopro_2", "route", 0.0, "row", 10.0, "col", 16.0),
            KitShared.M("time", 8.0, "key", "enemy_1000_gopro_2", "route", 0.0, "row", 9.0, "col", 16.0),
            KitShared.M("time", 14.0, "key", "enemy_1000_gopro_2", "route", 0.0, "row", 11.0, "col", 16.0));

        public static List<object> Routes() => KitShared.L(KitShared.M("id", 0.0, "legs", KitShared.L(
            KitShared.M("r", 10.0, "c", 16.0), KitShared.M("r", 10.0, "c", 2.0))));

        public Dictionary<string, object> PreviewNormalOpts(MatchPlayerState ps, object board)
        {
            var units = new List<object>();
            if (board is Dictionary<string, object> b)
            {
                foreach (var kv in b)
                {
                    var q = kv.Value as Dictionary<string, object>;
                    if (q == null) continue;
                    var rc = MatchBoard.ParseKey(kv.Key);
                    units.Add(KitShared.M(
                        "chessId", KitShared.Get(q, "id"),
                        "uid", KitShared.Num(KitShared.Get(q, "uid")).ToString(CultureInfo.InvariantCulture),
                        "row", rc[0], "col", rc[1],
                        "dir", KitShared.Get(q, "dir") ?? "RIGHT"));
                }
            }
            return KitShared.M(
                "seed", BaseSeed, "kind", "normal", "stageId", StageId, "timeLimit", BaseTimeLimit,
                "players", KitShared.L(KitShared.M("playerId", ps.playerId, "dp", 99.0, "units", units)),
                "spawns", Spawns(), "routes", Routes(),
                "flags", new Dictionary<string, object>(StringComparer.Ordinal),
                "enemyOverrides", new Dictionary<string, object>(StringComparer.Ordinal),
                "content", "generic");
        }

        public Battle NewPreviewBattle(Dictionary<string, object> opts)
            => Spec.CreateBattleFromSpec(opts, Tables, opts);

        // —— IMatchHost ——
        public int NextUid() => 1;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchBotRehearsal(string path, string root)
    {
        var tables = ChoicesTables(root);
        var gd = new MatchGameData((Dictionary<string, object>)tables, "mode_multi_hard");
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();

        var host = new BotRehearsalHost
        {
            Gd = gd, StageId = stageId, Tables = tables,
            Wave = new MatchWaves.WaveBuild { templateId = "w_test", timeLimit = 45,
                routes = BotRehearsalHost.Routes() },
        };

        var ps = new MatchPlayerState { playerId = "p0", gd = gd, m = host };

        LayoutPlan Plan(params (double uid, string key)[] entries)
        {
            var p = new LayoutPlan();
            foreach (var e in entries) p.Set(e.uid, e.key);
            return p;
        }
        static Dictionary<string, object> PlanState(LayoutPlan p)
        {
            if (p == null) return null;
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in p.positions)
                d[kv.Key.ToString(CultureInfo.InvariantCulture)] = kv.Value;
            return d;
        }
        static List<Dictionary<string, object>> Chosen()
            => new List<Dictionary<string, object>>
            {
                KitShared.M("kind", "chess", "id", "chess_char_1_01_a", "uid", 1.0,
                    "items", new List<object>(), "dir", "RIGHT"),
            };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- distinct -----------------------------------------------------------------------------------------------
        {
            var p1 = Plan((1, "10,4"), (2, "11,4"));
            var p1b = Plan((2, "11,4"), (1, "10,4"));
            var p2 = Plan((1, "10,4"), (2, "11,4"));
            p2.SetDir(2, "LEFT");
            var p3 = Plan((1, "12,8"));
            got["distinct"] = MatchBot.DistinctPlans(new List<LayoutPlan> { p1, p1b, p2, p3 })
                .Select(p => (object)PlanState(p)).ToList();
        }
        // ---- rehearsal ----------------------------------------------------------------------------------------------
        {
            var plans = new List<LayoutPlan>
            {
                Plan((1, "10,4")), Plan((1, "12,8")), Plan((1, "10,8")),
            };
            var chosen = Chosen();
            var job = MatchBot.CreateRehearsal(host, ps, chosen, plans);
            var before = KitShared.M("inputs", (double)job.inputs.Count, "plans", (double)job.plans.Count,
                "cap", job.cap, "done", job.done);
            job.Run();
            var inputs = job.inputs.Select(o => (object)
                ((KitShared.Get(o, "players") as List<object> ?? new List<object>())
                    .Select(pl => KitShared.Get(pl, "units")).ToList())).ToList();
            got["rehearsal"] = KitShared.M("before", before, "inputs", inputs,
                "done", job.done, "best", PlanState(job.best));
        }
        // ---- rehearse -----------------------------------------------------------------------------------------------
        {
            var plans = new List<LayoutPlan>
            {
                Plan((1, "10,4")), Plan((1, "12,8")), Plan((1, "10,8")),
            };
            got["rehearse"] = PlanState(MatchBot.Rehearse(host, ps, Chosen(), plans));
        }
        // ---- gates --------------------------------------------------------------------------------------------------
        {
            var plans = new List<LayoutPlan> { Plan((1, "10,4")), Plan((1, "12,8")) };
            var noWaveHost = new BotRehearsalHost { Gd = gd, StageId = stageId, Tables = tables,
                Wave = null, BotRehearsal = 3 };
            var offHost = new BotRehearsalHost { Gd = gd, StageId = stageId, Tables = tables,
                Wave = host.Wave, BotRehearsal = 0 };
            var noWave = MatchBot.CreateRehearsal(noWaveHost, ps, Chosen(), plans);
            var onePlan = MatchBot.CreateRehearsal(host, ps, Chosen(), plans.Take(1).ToList());
            var off = MatchBot.CreateRehearsal(offHost, ps, Chosen(), plans);
            var fb = MatchBot.Rehearse(offHost, ps, Chosen(), plans);
            got["gates"] = KitShared.M("noWave", noWave != null, "onePlan", onePlan != null,
                "off", off != null, "fallback", PlanState(fb));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotrehearsal." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotrehearsal." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotrehearsal 对拍 " + count + " 项");
    }

    /// <summary>§37.37 adaptive 演练预算：`createRehearsalJob(..., limits)` 的 stage / tickBudget 停止与 stats。</summary>
    static void CompareMatchBotRehearsalLimits(string path, string root)
    {
        var tables = ChoicesTables(root);
        var gd = new MatchGameData((Dictionary<string, object>)tables, "mode_multi_hard");
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        var host = new BotRehearsalHost
        {
            Gd = gd, StageId = stageId, Tables = tables,
            Wave = new MatchWaves.WaveBuild { templateId = "w_test", timeLimit = 45,
                routes = BotRehearsalHost.Routes() },
        };
        var ps = new MatchPlayerState { playerId = "p0", gd = gd, m = host };

        LayoutPlan Plan(double uid, string key)
        {
            var p = new LayoutPlan();
            p.Set(uid, key);
            return p;
        }
        static Dictionary<string, object> PlanState(LayoutPlan p)
        {
            if (p == null) return null;
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in p.positions)
                d[kv.Key.ToString(CultureInfo.InvariantCulture)] = kv.Value;
            return d;
        }
        var chosen = new List<Dictionary<string, object>>
        {
            KitShared.M("kind", "chess", "id", "chess_char_1_01_a", "uid", 1.0,
                "items", new List<object>(), "dir", "RIGHT"),
        };
        var plans = new List<LayoutPlan> { Plan(1, "10,4"), Plan(1, "12,8"), Plan(1, "10,8") };
        var byUid = new Dictionary<double, Dictionary<string, object>>();
        foreach (var p in chosen) byUid[KitShared.Num(KitShared.Get(p, "uid"))] = p;
        // `candidateOpts`：把候选布阵映成一份预览输入
        List<Dictionary<string, object>> Inputs()
            => plans.Select(plan =>
            {
                var board = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in plan.positions)
                {
                    if (!byUid.TryGetValue(kv.Key, out var p)) continue;
                    var copy = new Dictionary<string, object>(p, StringComparer.Ordinal);
                    copy["dir"] = plan.DirOf(kv.Key);
                    board[kv.Value] = copy;
                }
                var opts = host.PreviewNormalOpts(ps, board);
                opts["fieldId"] = "r:" + ps.playerId;
                return opts;
            }).ToList();
        var inputs = Inputs();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Case(string name, int stage, int tickBudget)
        {
            var job = MatchBot.CreateRehearsalJob(host, ps, chosen, plans, inputs, null, stage, tickBudget);
            job.Run();
            got["limits." + name] = KitShared.M("cap", job.cap, "done", job.done,
                "stats", job.stats, "best", PlanState(job.best));
        }
        Case("budget", 0, 100);
        Case("stage", 2, 0);
        Case("combo", 1, 60);
        Case("early", 3, 20);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotrehearsallimits." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotrehearsallimits." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotrehearsallimits 对拍 " + count + " 项");
    }
}
