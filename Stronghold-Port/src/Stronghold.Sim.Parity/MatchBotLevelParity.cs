// Stronghold.Sim.Parity / MatchBotLevelParity.cs
//
// server/match/bot.js 的调度中心升级对拍（第 615 批）：diyOpensAt / fundsReserve / levelUp。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class BotLevelHost : IMatchBotBuyHost, IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 3;
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<KeyValuePair<string, int>> Pool { get; set; } = new List<KeyValuePair<string, int>>();
        public Dictionary<string, BotTraits> TraitsCache { get; } = new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        public List<MatchPlayerState> AlivePlayers() => Order;
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps) => Pool;
        public bool PoolHas(MatchPlayerState ps, string baseId) => false;

        public MatchWaves.WaveBuild Wave => null;
        public Dictionary<string, object> Stage => new Dictionary<string, object>(StringComparer.Ordinal);
        public string StageId => "s_test";
        public MatchBotModel CachedPath { get; set; }
        public string CachedPathKey { get; set; }
        public MatchBotBossWave BossGroupOf(MatchPlayerState ps) => null;
        public string NormalSideOf(MatchPlayerState ps) => null;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public List<object> StageRoutes => null;

        public int NextUid() => 0;
        public string Phase => "PREP";
    }

    static void CompareMatchBotLevel(string path, string root)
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
        var host = new BotLevelHost { Gd = gd };

        double uid;
        MatchPlayerState MkPs(double level = 1, double price = 5, double funds = 0,
            string bandId = null, MatchDiyStock stock = null, int chess = 0, int deployCap = 8)
        {
            uid = 1;
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", alive = true,
                shop = KitShared.M("level", level, "upgradePrice", price),
                funds = funds, bandId = bandId, diyStock = stock, deployCapMin = deployCap,
                hand = new List<Dictionary<string, object>>(),
                temp = new List<Dictionary<string, object>>(),
            };
            for (int i = 0; i < chess; i++)
                ps.hand.Add(KitShared.M("kind", "chess", "id", "chess_char_1_03_a", "uid", uid++,
                    "items", new List<object>()));
            ps.deployCapBonus = deployCap - gd.DeployCap;
            host.Order = new List<MatchPlayerState> { ps };
            return ps;
        }

        static Dictionary<string, object> State(MatchPlayerState ps) => KitShared.M(
            "level", KitShared.Num(KitShared.Get(ps.shop, "level")),
            "price", KitShared.Num(KitShared.Get(ps.shop, "upgradePrice")),
            "funds", ps.funds);

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- diyOpensAt --------------------------------------------------------------------------------------------
        {
            var stock = new MatchDiyStock();
            stock.entries.Set("slot_a", new MatchDiyStock.Entry { shopLevel = 2, left = 1 });
            stock.entries.Set("slot_b", new MatchDiyStock.Entry { shopLevel = 4, left = 0 });
            var ps = MkPs(stock: stock);
            got["diyOpen"] = KitShared.M(
                "at1", MatchBot.DiyOpensAt(ps, 1),
                "at2", MatchBot.DiyOpensAt(ps, 2),
                "at3", MatchBot.DiyOpensAt(ps, 3),
                "at4", MatchBot.DiyOpensAt(ps, 4));
            got["diyNone"] = KitShared.M(
                "none", MatchBot.DiyOpensAt(MkPs(), 2),
                "empty", MatchBot.DiyOpensAt(MkPs(stock: new MatchDiyStock()), 2));
        }
        // ---- fundsReserve ------------------------------------------------------------------------------------------
        {
            got["reserve"] = KitShared.M(
                "none", MatchBot.FundsReserve(host, MkPs()),
                "cannot", MatchBot.FundsReserve(host, MkPs(bandId: "band_cannot")));
        }
        // ---- levelUp -----------------------------------------------------------------------------------------------
        {
            var cases = new List<(string name, MatchPlayerState ps, int round, bool spare)>();
            cases.Add(("poor", MkPs(funds: 6), 3, false));
            cases.Add(("boardReady", MkPs(funds: 6, chess: 8), 3, false));
            cases.Add(("rich", MkPs(level: 3, price: 11, funds: 100, chess: 6), 7, false));
            cases.Add(("priceZero", MkPs(level: 1, price: 0, funds: 0), 3, false));
            cases.Add(("spareYes", MkPs(level: 4, price: 12, funds: 18, chess: 6), 7, true));
            cases.Add(("spareNo", MkPs(level: 4, price: 12, funds: 17, chess: 6), 7, true));
            var diyStock = new MatchDiyStock();
            diyStock.entries.Set("slot_a", new MatchDiyStock.Entry { shopLevel = 2, left = 1 });
            cases.Add(("diy", MkPs(funds: 20, stock: diyStock, chess: 6), 5, false));
            cases.Add(("maxLevel", MkPs(level: 6, price: 0, funds: 100, chess: 8), 8, false));
            var outv = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (name, ps, round, spare) in cases)
            {
                host.Round = round;
                host.Order = new List<MatchPlayerState> { ps };
                MatchBot.LevelUp(host, ps, spare);
                outv[name] = State(ps);
            }
            got["levelUp"] = outv;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotlevel." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotlevel." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotlevel 对拍 " + count + " 项");
    }
}
