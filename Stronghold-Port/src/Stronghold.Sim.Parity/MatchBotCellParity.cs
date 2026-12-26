// Stronghold.Sim.Parity / MatchBotCellParity.cs
//
// server/match/bot.js 的装备目标对拍（第 616 批）：slotFree / cellTarget / lastPerfect。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotCellHost : IMatchBotBuyHost, MatchBot.IMatchBotResultHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);
        public Dictionary<string, object> Result { get; set; }

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => false;
        public Dictionary<string, object> LastResult(string playerId) => Result;

        public MatchWaves.WaveBuild Wave => null;
        public Dictionary<string, object> Stage => new Dictionary<string, object>(StringComparer.Ordinal);
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;
    }

    static void CompareMatchBotCell(string path, string root)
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
        var host = new BotCellHost { Gd = gd };

        double uid;
        Dictionary<string, object> Piece(string id, Dictionary<string, object> over = null)
        {
            var p = KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>());
            if (over != null) foreach (var kv in over) p[kv.Key] = kv.Value;
            return p;
        }
        MatchPlayerState MkPs()
        {
            var ps = new MatchPlayerState
            {
                m = new BossHostPlayer(), gd = gd, playerId = "p0", alive = true,
                shop = KitShared.M("level", 4.0),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
            ps.LoadoutForHook = _ => null;
            return ps;
        }
        static List<object> ItemList(params string[] ids)
            => ids.Select(id => (object)KitShared.M("id", id)).ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- slotFree ----------------------------------------------------------------------------------------------
        {
            uid = 1;
            var ps = MkPs();
            ps.hand.Add(Piece("chess_char_1_03_a"));
            ps.hand.Add(Piece("chess_char_1_06_a",
                KitShared.M("items", ItemList("chess_item_1_01_e_a", "chess_item_1_02_e_a"))));
            got["slotFree"] = KitShared.M(
                "empty", MatchBot.SlotFree(ps, ps.hand[0]),
                "full", MatchBot.SlotFree(ps, ps.hand[1]));
        }
        // ---- cellTarget --------------------------------------------------------------------------------------------
        {
            uid = 1;
            var ps = MkPs();
            ps.hand.Add(Piece("chess_char_1_03_a"));
            ps.hand.Add(Piece("chess_char_3_08_a"));
            ps.hand.Add(Piece("chess_char_2_02_a"));
            ps.hand.Add(Piece("chess_char_1_03_b"));
            ps.hand.Add(Piece("chess_char_6_03_a"));
            ps.hand.Add(Piece("chess_char_1_02_a"));
            ps.hand.Add(Piece("chess_char_1_02_a"));
            ps.hand.Add(Piece("chess_char_1_12_a", KitShared.M("items", ItemList("chess_item_5_08_e_a"))));
            ps.hand.Add(Piece("chess_char_2_04_a",
                KitShared.M("items", ItemList("chess_item_1_01_e_a", "chess_item_1_02_e_a"))));
            var ctx = new BotBuyContext
            {
                copies = new Dictionary<string, int>(StringComparer.Ordinal) { ["chess_char_1_02_a"] = 2 },
            };
            var target = MatchBot.CellTarget(host, ps, ctx);
            got["cellTarget"] = KitShared.M(
                "uid", target != null ? (object)KitShared.Num(KitShared.Get(target, "uid")) : null);
        }
        // ---- cellNone ----------------------------------------------------------------------------------------------
        {
            uid = 1;
            var ps = MkPs();
            ps.hand.Add(Piece("chess_char_1_03_b"));
            ps.hand.Add(Piece("chess_char_6_03_a"));
            ps.hand.Add(Piece("chess_char_2_04_a",
                KitShared.M("items", ItemList("chess_item_1_01_e_a", "chess_item_1_02_e_a"))));
            var ctx = new BotBuyContext { copies = new Dictionary<string, int>(StringComparer.Ordinal) };
            var target = MatchBot.CellTarget(host, ps, ctx);
            got["cellNone"] = KitShared.M("uid", target != null ? (object)1.0 : null);
        }
        // ---- lastPerfect -------------------------------------------------------------------------------------------
        {
            var ps = new MatchPlayerState { playerId = "p0" };
            bool Check(Dictionary<string, object> r)
            {
                host.Result = r;
                return MatchBot.LastPerfect(host, ps);
            }
            got["lastPerfect"] = KitShared.M(
                "none", Check(null),
                "clean", Check(KitShared.M("perfect", true, "leaked", new List<object>())),
                "leak", Check(KitShared.M("perfect", true, "leaked",
                    new List<object> { KitShared.M("count", 2.0) })),
                "uncounted", Check(KitShared.M("perfect", true, "leaked",
                    new List<object> { KitShared.M("count", 2.0, "counted", false) })),
                "notPerfect", Check(KitShared.M("perfect", false, "leaked", new List<object>())),
                "noFlag", Check(KitShared.M("leaked", new List<object>())));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotcell." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotcell." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotcell 对拍 " + count + " 项");
    }
}
