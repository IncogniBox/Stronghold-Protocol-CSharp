// Stronghold.Sim.Parity / MatchBotCardParity.cs
//
// server/match/bot.js 的机变挑牌对拍（第 608 批）：bountyKillChance / bountyScore / tacticScore / canUseItem /
// botPickCard。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotCardHost : IMatchBotCardHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);
        public HashSet<string> Registry { get; set; } = new HashSet<string>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => baseId == "chess_char_3_04_a";
        public bool RegistryHas(string id) => Registry.Contains(id);
        public double RngBots() => 0.2;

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

    static void CompareMatchBotCard(string path, string root)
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
            ["effects"] = Load("effects.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        const string GROUND = "enemy_1000_gopro_2";
        const string FLY = "enemy_1005_yokai";
        const string YAN = "yanShip";
        const string SAR = "sargonShip";

        double uid = 1;
        Dictionary<string, object> Piece(string id, string dir = "RIGHT")
            => KitShared.M("kind", "chess", "id", id, "uid", uid++, "dir", dir);

        MatchPlayerState Ps(string id)
        {
            var ps = new MatchPlayerState
            {
                m = new BossHostPlayer(), gd = gd, playerId = id, alive = true,
                shop = KitShared.M("level", 4.0),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
                lp = 11,
            };
            ps.LoadoutForHook = _ => null;
            return ps;
        }

        var p0 = Ps("p0");
        p0.hand.AddRange(new[]
        {
            Piece("chess_char_1_03_a"), Piece("chess_char_2_04_a"), Piece("chess_char_3_03_a"),
            Piece("chess_char_1_12_a"),
        });
        p0.layers[YAN] = 25;
        p0.bonds[YAN] = KitShared.M("count", 3.0, "active", true);
        p0.bonds[SAR] = KitShared.M("count", 2.0, "active", false);
        p0.BotFocusId = YAN;
        p0.board.Set("11,4", Piece("chess_char_1_03_a"));
        p0.board.Set("10,5", Piece("chess_char_3_03_a"));
        p0.board.Set("12,4", Piece("chess_char_1_12_a"));
        p0.board.Set("10,6", KitShared.M("kind", "token", "id", "token_10015_dusk_drgn",
            "uid", uid++, "dir", "RIGHT"));
        p0.board.Set("12,5", Piece("chess_char_1_06_a", "UP"));

        var p1 = Ps("p1");
        p1.bonds[YAN] = KitShared.M("count", 3.0, "active", true);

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

        var h = new BotCardHost
        {
            Gd = gd, Round = 7, Order = new List<MatchPlayerState> { p0, p1 }, Wave = wave, Stage = stage,
            Pool = new List<KeyValuePair<string, int>>
            {
                new KeyValuePair<string, int>("chess_char_3_04_a", 5),
                new KeyValuePair<string, int>("chess_char_2_08_a", 2),
                new KeyValuePair<string, int>("chess_char_1_02_a", 4),
            },
        };
        h.Registry.Add("item:chess_item_6_01_m");
        h.Registry.Add("item:chess_item_1_03_e");

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- killChance --------------------------------------------------------------------------------------------
        {
            var ground = KitShared.M("kind", "bounty", "enemyKey", GROUND, "count", 2.0,
                "rounds", 2.0, "coin", 5.0, "payout", "kill");
            var fly = KitShared.M("kind", "bounty", "enemyKey", FLY, "count", 1.0,
                "rounds", 1.0, "coin", 3.0, "payout", "kill");
            var missing = KitShared.M("kind", "bounty", "enemyKey", "enemy_nonexistent");
            got["killChance"] = KitShared.M(
                "ground", MatchBot.BountyKillChance(h, p0, ground),
                "fly", MatchBot.BountyKillChance(h, p0, fly),
                "missing", MatchBot.BountyKillChance(h, p0, missing),
                "noCard", MatchBot.BountyKillChance(h, p0, null));
        }
        // ---- bountyScores ------------------------------------------------------------------------------------------
        {
            Dictionary<string, object> Card(Dictionary<string, object> over = null)
            {
                var card = KitShared.M("kind", "bounty", "enemyKey", GROUND, "count", 2.0,
                    "rounds", 2.0, "coin", 5.0, "payout", "kill");
                if (over != null) foreach (var kv in over) card[kv.Key] = kv.Value;
                return card;
            }
            got["bountyScores"] = KitShared.M(
                "kill", MatchBot.BountyScore(h, p0, Card()),
                "perfect", MatchBot.BountyScore(h, p0, Card(KitShared.M("payout", "perfect"))),
                "zero", MatchBot.BountyScore(h, p0, Card(KitShared.M("count", 1.0, "rounds", 1.0, "coin", 0.0))),
                "long", MatchBot.BountyScore(h, p0, Card(KitShared.M("count", 3.0, "rounds", 9.0, "coin", 8.0))),
                "fly", MatchBot.BountyScore(h, p0, Card(KitShared.M("enemyKey", FLY, "count", 1.0,
                    "rounds", 1.0, "coin", 3.0))),
                "noCount", MatchBot.BountyScore(h, p0, KitShared.M("kind", "bounty", "enemyKey", GROUND)));
        }
        // ---- tactic ------------------------------------------------------------------------------------------------
        {
            var ids = new[]
            {
                "allybuff_select_1", "allybuff_select_2_2", "allybuff_select_2_4", "allybuff_select_3",
                "allybuff_select_4", "allybuff_select_5", "allybuff_select_6", "allybuff_select_7_1",
                "allybuff_select_7_5", "allybuff_select_19", "no_such_effect",
            };
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in ids)
                outp[id] = MatchBot.TacticScore(h, p0, KitShared.M("kind", "tactic", "id", id));
            got["tactic"] = outp;
            got["tacticTeam"] = KitShared.M(
                "one", MatchBot.TacticScore(h, p0, KitShared.M("kind", "tactic", "id", "allybuff_select_1", "team", true)),
                "addlayer", MatchBot.TacticScore(h, p0, KitShared.M("kind", "tactic", "id", "allybuff_select_2_2", "team", true)));
        }
        // ---- canUse ------------------------------------------------------------------------------------------------
        {
            bool CanUse(string id) => MatchBot.CanUseItem(h, KitShared.M("id", id));
            got["canUse"] = KitShared.M(
                "normal", CanUse("chess_item_1_01_e_a"),
                "magicYes", CanUse("chess_item_6_01_m"),
                "magicNo", CanUse("chess_item_6_02_m"),
                "consumeYes", CanUse("chess_item_1_03_e_a"),
                "consumeNo", CanUse("chess_item_1_04_e_a"),
                "missing", CanUse("no_such_item"));
        }
        // ---- pick --------------------------------------------------------------------------------------------------
        {
            var cards = new List<Dictionary<string, object>>
            {
                KitShared.M("kind", "item", "id", "chess_item_1_01_e_a", "tier", 1.0),
                KitShared.M("kind", "item", "id", "chess_item_6_01_m", "tier", 2.0),
                KitShared.M("kind", "bounty", "enemyKey", GROUND, "count", 1.0,
                    "rounds", 1.0, "coin", 1000.0, "payout", "kill"),
                KitShared.M("kind", "tactic", "id", "allybuff_select_1"),
                null,
            };
            List<int> Avail(params int[] xs) => xs.ToList();
            got["pick"] = KitShared.M(
                "itemBest", MatchBot.BotPickCard(h, p0, cards, Avail(0, 1, 3, 4)),
                "bountyBest", MatchBot.BotPickCard(h, p0, cards, Avail(0, 2)),
                "nullFirst", MatchBot.BotPickCard(h, p0, cards, Avail(4, 3)),
                "onlyNull", MatchBot.BotPickCard(h, p0, cards, Avail(4)),
                "empty", MatchBot.BotPickCard(h, p0, cards, Avail()),
                "outOfRange", MatchBot.BotPickCard(h, p0, cards, Avail(9, 3)));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotcard." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotcard." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotcard 对拍 " + count + " 项");
    }
}
