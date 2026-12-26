// Stronghold.Sim.Parity / MatchBotLineupParity.cs
//
// server/match/bot.js 的阵容评估对拍（第 613 批）：lineupScore / chooseLineup。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotLineupHost : IMatchBotBuyHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => false;

        // —— fieldModel 的宿主面 ——
        public MatchWaves.WaveBuild Wave { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
    }

    static void CompareMatchBotLineup(string path, string root)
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
        const string GROUND = "enemy_1000_gopro_2";
        const string FLY = "enemy_1005_yokai";

        static List<object> Pts(params double[] xs)
        {
            var list = new List<object>();
            for (int i = 0; i + 1 < xs.Length; i += 2)
                list.Add(new List<object> { xs[i], xs[i + 1] });
            return list;
        }

        var wave = new MatchWaves.WaveBuild
        {
            templateId = "w_test",
            routes = new List<object>
            {
                KitShared.M("start", new List<object> { 12.0, 5.0 }, "end", new List<object> { 9.0, 5.0 },
                    "checkpoints", new List<object>(), "motion", "WALK"),
                KitShared.M("start", new List<object> { 12.0, 7.0 }, "end", new List<object> { 9.0, 7.0 },
                    "checkpoints", new List<object>(), "motion", "FLY"),
            },
            spawns = new List<object>
            {
                KitShared.M("enemyKey", GROUND, "count", 2.0, "routeIndex", 0.0, "tag", null,
                    "actionIndex", 0.0, "mods", new Dictionary<string, object>(StringComparer.Ordinal)),
                KitShared.M("enemyKey", FLY, "count", 3.0, "routeIndex", 1.0, "tag", null,
                    "actionIndex", 0.0, "mods", new Dictionary<string, object>(StringComparer.Ordinal)),
            },
        };
        var stage = KitShared.M(
            "groundPaths", KitShared.M(
                "12,5->9,5", Pts(12, 5, 11, 5, 10, 5, 9, 5),
                "12,7->9,7", Pts(12, 7, 11, 7, 10, 7, 9, 7)),
            "devices", new List<object>());

        var h = new BotLineupHost
        {
            Gd = gd, Wave = wave, Stage = stage,
            Pool = new List<KeyValuePair<string, int>>
            {
                new KeyValuePair<string, int>("chess_char_1_03_a", 5),
                new KeyValuePair<string, int>("chess_char_2_08_a", 2),
                new KeyValuePair<string, int>("chess_char_3_04_a", 5),
            },
        };

        double uid = 1;
        Dictionary<string, object> Piece(string id)
            => KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>());

        var p0 = new MatchPlayerState
        {
            m = new BossHostPlayer(), gd = gd, playerId = "p0", alive = true,
            shop = KitShared.M("level", 4.0),
            hand = new List<Dictionary<string, object>>(),
            temp = new List<Dictionary<string, object>>(),
        };
        p0.LoadoutForHook = _ => null;
        p0.board.Set("11,4", Piece("chess_char_1_03_a"));
        p0.board.Set("10,5", Piece("chess_char_3_03_a"));
        p0.hand.Add(Piece("chess_char_2_04_a"));
        p0.hand.Add(null);
        p0.hand.Add(Piece("chess_char_1_02_a"));
        p0.hand.Add(Piece("chess_char_2_02_a"));
        p0.hand.Add(Piece("chess_char_3_08_a"));
        p0.hand.Add(null);
        p0.hand.Add(Piece("chess_char_1_12_a"));
        p0.layers["yanShip"] = 20;
        // JS 的 ps.deployCap = 4
        p0.deployCapMin = 4;
        p0.deployCapBonus = 4 - gd.DeployCap;

        var p1 = new MatchPlayerState
        {
            m = new BossHostPlayer(), gd = gd, playerId = "p1", alive = true,
            shop = KitShared.M("level", 4.0),
            hand = new List<Dictionary<string, object>>(),
            temp = new List<Dictionary<string, object>>(),
            bonds = { ["yanShip"] = KitShared.M("count", 3.0, "active", true) },
        };
        h.Order = new List<MatchPlayerState> { p0, p1 };

        var model = MatchBot.Field(h, p0);
        var plan = MatchBot.BondPlan(h, p0);
        var ctx = new BotBuyContext
        {
            ps = p0, focus = plan.focus, second = plan.second,
            roles = MatchBot.Roles(h, p0), fly = model.flyTotal, model = model,
        };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- lineupScore -------------------------------------------------------------------------------------------
        {
            var all = p0.AllChess();
            var set = all.Take(4).ToList();
            got["score"] = KitShared.M(
                "full", MatchBot.LineupScore(h, p0, set, ctx),
                "empty", MatchBot.LineupScore(h, p0, new List<Dictionary<string, object>>(), ctx),
                "handSlots0", MatchBot.LineupScore(h, p0, set, ctx, 0),
                "handSlots2", MatchBot.LineupScore(h, p0, set, ctx, 2),
                "uids", set.Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList());
        }
        // ---- chooseLineup ------------------------------------------------------------------------------------------
        {
            var lineup = MatchBot.ChooseLineup(h, p0, ctx);
            got["choose"] = KitShared.M(
                "set", lineup.set.Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList(),
                "bench", lineup.bench.Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList(),
                "score", lineup.score,
                "cap", (double)Math.Min(p0.DeployCap, p0.AllChess().Count));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotlineup." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotlineup." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotlineup 对拍 " + count + " 项");
    }
}
