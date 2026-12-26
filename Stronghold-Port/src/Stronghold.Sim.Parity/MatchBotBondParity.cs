// Stronghold.Sim.Parity / MatchBotBondParity.cs
//
// server/match/bot.js 的盟约计划对拍（第 606 批）：ownedBonds / bondPoolStats / mainCoreBond / bondPlan。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotBondHost : IMatchBotBondHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 5;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
    }

    static void CompareMatchBotBond(string path, string root)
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
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        const string YAN = "yanShip";
        const string SAR = "sargonShip";

        double uid = 1;
        MatchPlayerState Ps(string id)
        {
            var ps = new MatchPlayerState
            {
                m = new BossHostPlayer(), playerId = id, alive = true,
                shop = KitShared.M("level", 4.0),
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
            return ps;
        }
        Dictionary<string, object> Piece(string id) => KitShared.M("kind", "chess", "id", id, "uid", uid++);

        var p0 = Ps("p0");
        p0.hand.AddRange(new[]
        {
            Piece("chess_char_1_03_a"), Piece("chess_char_2_04_a"), Piece("chess_char_3_03_a"),
            Piece("chess_char_1_12_a"), Piece("chess_char_2_06_a"),
            Piece("chess_char_1_06_a"),
            Piece("chess_char_1_09_a"),
        });
        p0.layers[YAN] = 25;
        p0.layers[SAR] = 5;
        p0.BotFocusId = SAR;
        var p1 = Ps("p1");
        p1.bonds[YAN] = KitShared.M("count", 3.0);

        var h = new BotBondHost
        {
            Gd = gd, Round = 5, Order = new List<MatchPlayerState> { p0, p1 },
            Pool = new List<KeyValuePair<string, int>>
            {
                new KeyValuePair<string, int>("chess_char_3_04_a", 5),
                new KeyValuePair<string, int>("chess_char_2_08_a", 2),
                new KeyValuePair<string, int>("chess_char_1_02_a", 4),
                new KeyValuePair<string, int>("chess_char_9_99_z", 9),
            },
        };

        Dictionary<string, object> PlanView(BotBondPlan plan, MatchPlayerState ps)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = plan.key, ["focus"] = plan.focus, ["second"] = plan.second,
                ["focusId"] = ps.BotFocusId,
            };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- plan --------------------------------------------------------------------------------------------------
        {
            var plan = MatchBot.BondPlan(h, p0);
            got["plan"] = PlanView(plan, p0);
        }
        // ---- cached ------------------------------------------------------------------------------------------------
        {
            var first = MatchBot.BondPlan(h, p0);
            var second = MatchBot.BondPlan(h, p0);
            got["cached"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["same"] = ReferenceEquals(first, second),
                ["focus"] = second.focus, ["second"] = second.second, ["key"] = second.key,
            };
        }
        // ---- none --------------------------------------------------------------------------------------------------
        {
            var empty = Ps("p9");
            empty.hand.Add(Piece("chess_char_1_10_a"));
            var h9 = new BotBondHost { Gd = gd, Round = 1, Order = new List<MatchPlayerState> { empty } };
            var plan = MatchBot.BondPlan(h9, empty);
            got["none"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = plan.key, ["focus"] = plan.focus, ["second"] = plan.second,
                ["focusId"] = empty.BotFocusId,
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
                Fail("matchbotbond." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotbond." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotbond 对拍 " + count + " 项");
    }
}
