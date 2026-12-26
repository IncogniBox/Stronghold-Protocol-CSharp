// Stronghold.Sim.Parity / MatchBotJunkParity.cs
//
// server/match/bot.js 的备战清理对拍（第 614 批）：sellJunk / lineupGain。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotJunkHost : IMatchBotBuyHost, IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public HashSet<string> PoolHasSet { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => PoolHasSet.Contains(baseId);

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

        // —— IMatchHost（出售要过 PREP 闸）——
        public int NextUid() => 0;
        public string Phase => "PREP";
    }

    static void CompareMatchBotJunk(string path, string root)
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
        var host = new BotJunkHost
        {
            Gd = gd, Wave = wave, Stage = stage,
            Pool = new List<KeyValuePair<string, int>>
            {
                new KeyValuePair<string, int>("chess_char_1_03_a", 5),
                new KeyValuePair<string, int>("chess_char_1_02_a", 4),
                new KeyValuePair<string, int>("chess_char_2_08_a", 2),
                new KeyValuePair<string, int>("chess_char_3_04_a", 5),
            },
        };
        host.PoolHasSet.Add("chess_char_3_04_a");

        double uid = 1;
        Dictionary<string, object> Piece(string id)
            => KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>());

        MatchPlayerState MakeBase()
        {
            uid = 1;
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", alive = true,
                shop = KitShared.M("level", 4.0),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
            ps.LoadoutForHook = _ => null;
            ps.board.Set("12,4", Piece("chess_char_1_03_a"));
            ps.board.Set("11,5", Piece("chess_char_3_03_a"));
            ps.board.Set("10,6", Piece("chess_char_1_12_a"));
            ps.hand.Add(Piece("chess_char_2_04_a"));
            ps.hand.Add(null);
            ps.hand.Add(Piece("chess_char_1_03_a"));
            ps.hand.Add(Piece("chess_char_1_02_a"));
            ps.hand.Add(Piece("chess_char_1_02_a"));
            ps.hand.Add(Piece("chess_char_2_02_a"));
            ps.hand.Add(Piece("chess_char_3_08_a"));
            ps.hand.Add(Piece("chess_char_2_08_a"));
            ps.hand.Add(null);
            ps.hand.Add(Piece("chess_char_6_03_a"));
            ps.layers["yanShip"] = 20;
            // JS 的 ps.deployCap = 3
            ps.deployCapMin = 3;
            ps.deployCapBonus = 3 - gd.DeployCap;
            host.Order = new List<MatchPlayerState> { ps };
            return ps;
        }

        var p1 = new MatchPlayerState
        {
            m = new BossHostPlayer(), gd = gd, playerId = "p1", alive = true,
            shop = KitShared.M("level", 4.0),
            hand = new List<Dictionary<string, object>>(),
            temp = new List<Dictionary<string, object>>(),
            bonds = { ["yanShip"] = KitShared.M("count", 3.0, "active", true) },
        };

        static List<double> Uids(List<Dictionary<string, object>> arr)
            => arr.Where(p => p != null).Select(p => KitShared.Num(KitShared.Get(p, "uid"))).OrderBy(x => x).ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- sellJunk ----------------------------------------------------------------------------------------------
        {
            var p0 = MakeBase();
            host.Order = new List<MatchPlayerState> { p0, p1 };
            var before = Uids(p0.temp).Concat(Uids(p0.hand)).ToList();
            var beforeAll = p0.AllChess().Select(p => KitShared.Num(KitShared.Get(p, "uid"))).OrderBy(x => x).ToList();
            MatchBot.SellJunk(host, p0);
            var after = Uids(p0.temp).Concat(Uids(p0.hand)).ToList();
            var sold = before.Where(u => !after.Contains(u)).OrderBy(x => x).ToList();
            got["sellJunk"] = KitShared.M(
                "sold", sold.Cast<object>().ToList(),
                "hand", Uids(p0.hand).Cast<object>().ToList(),
                "temp", Uids(p0.temp).Cast<object>().ToList(),
                "before", beforeAll.Cast<object>().ToList());
        }
        // ---- lineupGain --------------------------------------------------------------------------------------------
        {
            var p0 = MakeBase();
            host.Order = new List<MatchPlayerState> { p0, p1 };
            var ctx = MatchBot.BuyContext(host, p0);
            // 故意给一个没优化的阵容（治疗 / 不攻击 / 低阶），换人增益才有区别
            var set = p0.AllChess().Where(p => new double[] { 8, 9, 10 }
                .Contains(KitShared.Num(KitShared.Get(p, "uid")))).ToList();
            var cur = new BotLineup { set = set, score = MatchBot.LineupScore(host, p0, set, ctx) };
            var outv = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in new[] { "chess_char_1_03_a", "chess_char_2_02_a", "chess_char_1_02_a",
                "chess_char_6_03_a", "no_such_chess" })
                outv[id] = MatchBot.LineupGain(host, p0, id, ctx, cur);
            got["lineupGain"] = outv;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotjunk." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotjunk." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotjunk 对拍 " + count + " 项");
    }
}
