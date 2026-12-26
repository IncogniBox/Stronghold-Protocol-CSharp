// Stronghold.Sim.Parity / MatchBotArrangeParity.cs
//
// server/match/bot.js 的布阵落子对拍（第 618 批）：arrange（含 applyPlan / liftTokens / placeTokens）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotArrangeHost : MatchBot.IMatchBotArrangeHost, IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => false;

        public MatchWaves.WaveBuild Wave { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;

        public int BotRehearsal => 0;
        public LayoutPlan Rehearse(MatchPlayerState ps, List<Dictionary<string, object>> chosen, List<LayoutPlan> plans)
            => plans[0];

        uint seed = 12345;
        public void ResetRng() => seed = 12345;
        public double RngBots()
        {
            seed = unchecked(seed * 1664525u + 1013904223u);
            return seed / 4294967296.0;
        }

        // —— IMatchHost ——
        public int NextUid() => 0;
        public string Phase => "PREP";
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchBotArrange(string path, string root)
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
            },
            spawns = new List<object>
            {
                KitShared.M("enemyKey", GROUND, "count", 2.0, "routeIndex", 0.0, "tag", null,
                    "actionIndex", 0.0, "mods", new Dictionary<string, object>(StringComparer.Ordinal)),
            },
        };
        var stage = KitShared.M("groundPaths", KitShared.M("12,5->9,5", Pts(12, 5, 11, 5, 10, 5, 9, 5)),
            "devices", new List<object>());

        var host = new BotArrangeHost
        {
            Gd = gd, Wave = wave, Stage = stage,
            Pool = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>("chess_char_1_02_a", 5) },
        };

        double uid;
        Dictionary<string, object> Piece(string id)
            => KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>(), "dir", "RIGHT");

        MatchPlayerState MkPs()
        {
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", alive = true,
                shop = KitShared.M("level", 4.0),
                hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList(),
                temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList(),
            };
            ps.LoadoutForHook = _ => null;
            host.Order = new List<MatchPlayerState> { ps };
            return ps;
        }
        static void HandPut(MatchPlayerState ps, Dictionary<string, object> p)
        {
            int i = ps.hand.FindIndex(x => x == null);
            ps.hand[i] = p;
        }

        static Dictionary<string, object> State(MatchPlayerState ps)
        {
            var board = ps.board.Entries
                .Select(kv => (object)new List<object>
                {
                    kv.Key, KitShared.Num(KitShared.Get(kv.Value, "uid")),
                    MatchBoard.PieceDir(kv.Value),
                })
                .OrderBy(o => (string)((List<object>)o)[0], StringComparer.Ordinal)
                .ToList();
            return KitShared.M(
                "board", board,
                "hand", ps.hand.Where(p => p != null)
                    .Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList(),
                "temp", ps.temp.Where(p => p != null)
                    .Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList(),
                "deploy", (double)ps.DeployCount);
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- basic -------------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            uid = 1;
            var ps = MkPs();
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_char_3_03_a"));
            HandPut(ps, Piece("chess_char_1_02_a"));
            MatchBot.Arrange(host, ps, false);
            got["basic"] = State(ps);
        }
        // ---- swap --------------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            uid = 1;
            var ps = MkPs();
            ps.board.Set("11,4", Piece("chess_char_6_03_a"));
            ps.board.Set("10,5", Piece("chess_char_1_10_a"));
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_char_3_03_a"));
            MatchBot.Arrange(host, ps, false);
            got["swap"] = State(ps);
        }
        // ---- token -------------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            uid = 1;
            var ps = MkPs();
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_char_3_03_a"));
            HandPut(ps, KitShared.M("kind", "token", "id", "token_10015_dusk_drgn", "uid", uid++,
                "items", new List<object>(), "count", 1.0));
            MatchBot.Arrange(host, ps, false);
            got["token"] = State(ps);
        }
        // ---- replay ------------------------------------------------------------------------------------------------
        {
            host.ResetRng();
            uid = 1;
            var ps = MkPs();
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_char_3_03_a"));
            HandPut(ps, Piece("chess_char_1_02_a"));
            MatchBot.Arrange(host, ps, false);
            var first = State(ps);
            MatchBot.Arrange(host, ps, false);
            got["replay"] = KitShared.M("first", first, "second", State(ps));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotarrange." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotarrange." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotarrange 对拍 " + count + " 项");
    }
}
