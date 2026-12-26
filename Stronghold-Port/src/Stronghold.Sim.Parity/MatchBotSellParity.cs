// Stronghold.Sim.Parity / MatchBotSellParity.cs
//
// server/match/bot.js 的板凳出售对拍（第 612 批）：sellWeakestHand（含 context / pieceValue / 突变细胞 / unseen）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotSellHost : IMatchBotBuyHost, IMatchHost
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

        // —— IMatchHost（出售要过 PREP 闸）——
        public int NextUid() => 0;
        public string Phase => "PREP";
    }

    static void CompareMatchBotSell(string path, string root)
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
        var host = new BotSellHost
        {
            Gd = gd, Wave = wave, Stage = stage,
            Pool = new List<KeyValuePair<string, int>>
            {
                new KeyValuePair<string, int>("chess_char_1_03_a", 5),
                new KeyValuePair<string, int>("chess_char_1_02_a", 4),
            },
        };

        double uid;
        Dictionary<string, object> Piece(string id, Dictionary<string, object> over = null)
        {
            var p = KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>());
            if (over != null) foreach (var kv in over) p[kv.Key] = kv.Value;
            return p;
        }
        MatchPlayerState Base(out List<Dictionary<string, object>> hand)
        {
            uid = 1;
            hand = new List<Dictionary<string, object>>
            {
                Piece("chess_char_1_03_a"),
                Piece("chess_char_1_02_a"),
                Piece("chess_char_1_03_a"),
                Piece("chess_char_2_02_a"),
                Piece("chess_char_3_08_a"),
                KitShared.M("kind", "token", "id", "token_10015_dusk_drgn", "uid", 90.0),
            };
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", alive = true,
                shop = KitShared.M("level", 4.0),
                hand = hand,
                temp = new List<Dictionary<string, object>>(),
            };
            ps.LoadoutForHook = _ => null;
            host.Order = new List<MatchPlayerState> { ps };
            return ps;
        }

        static List<double> Uids(List<Dictionary<string, object>> arr)
            => arr.Where(p => p != null).Select(p => KitSharpNum(KitShared.Get(p, "uid"))).OrderBy(x => x).ToList();
        static double KitSharpNum(object v) => KitShared.Num(v, double.NaN);
        static List<double> AllUids(MatchPlayerState ps)
            => Uids(ps.temp).Concat(Uids(ps.hand)).ToList();
        static Dictionary<string, object> State(bool ok, MatchPlayerState ps, List<double> before)
        {
            var after = AllUids(ps);
            double? sold = null;
            foreach (var u in before) if (!after.Contains(u)) { sold = u; break; }
            return KitShared.M(
                "ok", ok,
                "sold", sold.HasValue ? (object)sold.Value : null,
                "hand", Uids(ps.hand).Cast<object>().ToList(),
                "temp", Uids(ps.temp).Cast<object>().ToList());
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- default -----------------------------------------------------------------------------------------------
        {
            var ps = Base(out _);
            var before = AllUids(ps);
            got["default"] = State(MatchBot.SellWeakestHand(host, ps), ps, before);
        }
        // ---- noKeepPairs -------------------------------------------------------------------------------------------
        {
            var ps = Base(out _);
            var before = AllUids(ps);
            got["noKeepPairs"] = State(
                MatchBot.SellWeakestHand(host, ps, new MatchBot.SellWeakestOpts { keepPairs = false }), ps, before);
        }
        // ---- handOnly：手牌空、弱块在 temp ⇒ 不卖 -------------------------------------------------
        {
            uid = 1;
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", alive = true,
                shop = KitShared.M("level", 4.0),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>> { Piece("chess_char_3_08_a") },
            };
            ps.LoadoutForHook = _ => null;
            host.Order = new List<MatchPlayerState> { ps };
            var before = AllUids(ps);
            got["handOnly"] = State(
                MatchBot.SellWeakestHand(host, ps, new MatchBot.SellWeakestOpts { handOnly = true }), ps, before);
        }
        // ---- below -------------------------------------------------------------------------------------------------
        {
            var ps = Base(out _);
            var before = AllUids(ps);
            got["below"] = State(
                MatchBot.SellWeakestHand(host, ps, new MatchBot.SellWeakestOpts { below = -1000 }), ps, before);
        }
        // ---- keepFresh ---------------------------------------------------------------------------------------------
        {
            var ps = Base(out var hand);
            hand[4]["boughtRound"] = 7.0;   // 不攻击那块是本回合买的
            hand[1]["uid"] = 999.0;         // 弱近战是「上次备战结束后新得到」
            MatchBot.RememberOwned(ps);     // 记下的只有现有的（999 不在）
            hand[1]["uid"] = 2.0;
            var before = AllUids(ps);
            got["keepFresh"] = State(
                MatchBot.SellWeakestHand(host, ps, new MatchBot.SellWeakestOpts { keepFresh = true }), ps, before);
        }
        // ---- mutation ----------------------------------------------------------------------------------------------
        {
            var ps = Base(out var hand);
            hand[4]["items"] = new List<object> { KitShared.M("id", "chess_item_5_08_e_a") };
            var before = AllUids(ps);
            got["mutation"] = State(MatchBot.SellWeakestHand(host, ps), ps, before);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotsell." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotsell." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotsell 对拍 " + count + " 项");
    }
}
