// Stronghold.Sim.Parity / MatchBotLeaderParity.cs
//
// 上游 0.4 `server/match/bot.js` §37.33 首领链条 / §37.74 闪烁首领停手方案对拍：
// leaderChainPlan / leaderHoldPlans 的落点与朝向（合成首领波次 + 固定阵容）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotLeaderHost : IMatchBotPlanHost, IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public MatchWaves.WaveBuild Wave => null;
        public Dictionary<string, object> Stage { get; set; }
        public int Round { get; set; }
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossWave { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => BossWave;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;

        uint seed = 12345;
        public void ResetRng() => seed = 12345;
        public double RngBots()
        {
            seed = unchecked(seed * 1664525u + 1013904223u);
            return seed / 4294967296.0;
        }

        // —— IMatchHost ——（空棋盘：buildDeployMap(null) 的开阔布阵图）
        public int NextUid() => 0;
        public string Phase => "";
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchBotLeader(string path, string root)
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
            ["bands"] = Load("bands.json"),
            ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"),
            ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"),
            ["garrisons"] = Load("garrisons.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        static List<object> Pts(params double[] xs)
        {
            var list = new List<object>();
            for (int i = 0; i + 1 < xs.Length; i += 2)
                list.Add(new List<object> { xs[i], xs[i + 1] });
            return list;
        }
        // 首领场：路线在场地坐标（板面行 = 场地行 + 7），折返路线上有一个死路（10,5）
        var stage = KitShared.M(
            "groundPaths", KitShared.M("5,5->2,5", Pts(5, 5, 4, 5, 3, 5, 4, 5, 5, 5)),
            "devices", new List<object>());

        MatchBotBossWave BossWave(string enemyKey) => new MatchBotBossWave
        {
            side = "L",
            wave = new MatchWaves.WaveBuild
            {
                templateId = "w_boss",
                routes = new List<object>
                {
                    KitShared.M("start", new List<object> { 5.0, 5.0 }, "end", new List<object> { 2.0, 5.0 },
                        "checkpoints", KitShared.L(
                            new List<object> { 4.0, 5.0 }, new List<object> { 3.0, 5.0 }),
                        "motion", "WALK",
                        "steps", KitShared.L(KitShared.M("t", "patrol"))),
                },
                spawns = new List<object>
                {
                    KitShared.M("enemyKey", enemyKey, "count", 1.0, "routeIndex", 0.0,
                        "tag", "boss", "actionIndex", 0.0,
                        "mods", new Dictionary<string, object>(StringComparer.Ordinal)),
                },
            },
        };

        BotLeaderHost Host(string enemyKey, int round) => new BotLeaderHost
        {
            Gd = gd, Stage = stage, Round = round, BossWave = BossWave(enemyKey),
        };

        var ps = new MatchPlayerState { playerId = "p0", gd = gd, alive = true };

        Dictionary<string, object> Piece(string kind, string id, double uid)
            => KitShared.M("kind", kind, "id", id, "uid", uid, "items", new List<object>());
        var chosen = new List<Dictionary<string, object>>
        {
            Piece("chess", "chess_char_1_03_a", 7),
            Piece("chess", "chess_char_3_03_a", 3),
            Piece("token", "token_10015_dusk_drgn", 5),
            Piece("chess", "chess_char_1_06_a", 1),
            Piece("chess", "chess_char_1_02_a", 9),
        };

        static Dictionary<string, object> PlanState(LayoutPlan plan)
        {
            if (plan == null) return null;
            var entries = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in plan.positions) entries[MatchBoard.JsStr(kv.Key)] = kv.Value;
            var dirs = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in plan.DirEntries) dirs[MatchBoard.JsStr(kv.Key)] = kv.Value;
            return KitShared.M("entries", entries, "dirs", dirs);
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- leaderChainPlan ----
        {
            var m = Host("enemy_2016_csphtm", gd.BossRound);
            m.ResetRng();
            ps.m = m;
            var basePlan = MatchBot.PlanLayout(m, ps, chosen);
            got["chain.base"] = PlanState(basePlan);
            got["chain.plan"] = PlanState(MatchBot.LeaderChainPlan(m, ps, chosen, basePlan));
        }
        // ---- leaderHoldPlans ----
        {
            var m = Host("enemy_2016_csphtm", gd.BossRound);
            m.ResetRng();
            ps.m = m;
            got["hold.plans"] = MatchBot.LeaderHoldPlans(m, ps, chosen)
                .Select(p => (object)PlanState(p)).ToList();
        }
        // ---- 门槛 ----
        {
            var off = Host("enemy_2016_csphtm", 1);
            off.ResetRng();
            ps.m = off;
            var offBase = MatchBot.PlanLayout(off, ps, chosen);
            got["gates.chainOffRound"] = PlanState(MatchBot.LeaderChainPlan(off, ps, chosen, offBase));
            got["gates.holdOffRound"] = (double)MatchBot.LeaderHoldPlans(off, ps, chosen).Count;
            var plain = Host("enemy_1000_gopro_2", gd.BossRound);
            plain.ResetRng();
            ps.m = plain;
            var plainBase = MatchBot.PlanLayout(plain, ps, chosen);
            got["gates.chainPlain"] = PlanState(MatchBot.LeaderChainPlan(plain, ps, chosen, plainBase));
            got["gates.holdPlain"] = (double)MatchBot.LeaderHoldPlans(plain, ps, chosen).Count;
        }

        // ---- bossGroundPath：真实 stage.rows + 障碍（栅栏 / 箱）上的巡逻路径 ----
        {
            var stages = (Dictionary<string, object>)data["stages"];
            var real = (Dictionary<string, object>)stages[stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First()];
            var stage2 = KitShared.M("rows", KitShared.Get(real, "rows"), "tiles", KitShared.Get(real, "tiles"),
                "legend", KitShared.Get(real, "tiles"), "groundPaths", KitShared.M(),
                "devices", KitShared.L(
                    KitShared.M("role", "crate", "active", true, "pos", KitShared.L(4.0, 10.0)),
                    KitShared.M("role", "crate", "active", true, "pos", KitShared.L(4.0, 11.0))));
            var route2 = KitShared.M("start", KitShared.L(5.0, 10.0), "end", KitShared.L(5.0, 10.0),
                "checkpoints", KitShared.L(KitShared.L(2.0, 10.0)), "motion", "WALK");
            var boss2 = new MatchBotBossWave
            {
                side = "L",
                wave = new MatchWaves.WaveBuild
                {
                    templateId = "w_boss",
                    routes = KitShared.L(route2),
                    spawns = KitShared.L(KitShared.M("enemyKey", "enemy_2016_csphtm", "count", 1.0,
                        "routeIndex", 0.0, "tag", "boss", "actionIndex", 0.0,
                        "mods", new Dictionary<string, object>(StringComparer.Ordinal))),
                },
            };
            var m2 = new BotLeaderHost { Gd = gd, Stage = stage2, Round = gd.BossRound, BossWave = boss2 };
            ps.m = m2;
            var model = MatchBot.Field(m2, ps);
            got["path.model"] = KitShared.M(
                "routes", model.routes.Select(r => (object)KitShared.M("n", r.n, "fly", r.fly,
                    "tiles", r.tiles.Cast<object>().ToList(), "dwell", r.dwell, "lead", r.lead)).ToList(),
                "lead", model.lead == null ? null
                    : model.lead.tiles.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());
            m2.ResetRng();
            var base2 = MatchBot.PlanLayout(m2, ps, chosen);
            got["path.chain"] = PlanState(MatchBot.LeaderChainPlan(m2, ps, chosen, base2));
            got["path.hold"] = MatchBot.LeaderHoldPlans(m2, ps, chosen)
                .Select(p => (object)PlanState(p)).ToList();
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotleader." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotleader." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotleader 对拍 " + count + " 项");
    }
}
