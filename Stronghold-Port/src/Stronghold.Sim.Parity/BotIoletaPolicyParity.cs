// Stronghold.Sim.Parity / BotIoletaPolicyParity.cs
//
// 上游 0.4 `server/match/botIoletaPolicy.js` 的策略对拍（计划 / 目标 / 核心 / 可搜目标 / 买分加成 / 升级资格）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class IoletaPool : IPiecePool
    {
        public readonly Dictionary<string, int> stock;
        public IoletaPool(Dictionary<string, int> stock) { this.stock = stock ?? new Dictionary<string, int>(); }
        public bool Has(string baseId) => Left(baseId) > 0;
        public int Left(string baseId) => stock.TryGetValue(baseId, out var n) ? n : 3;
        public int Take(string baseId, int n = 1, bool overdraw = false) => Math.Min(n, Left(baseId));
        public int Give(string baseId, int n = 1) => n;
    }

    static int CompareBotIoletaPolicy(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"), ["stages"] = Load("stages.json"), ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"), ["config"] = Load("config.json"), ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"), ["bonds"] = Load("bonds.json"), ["chess"] = Load("chess.json"),
            ["items"] = Load("items.json"), ["tokens"] = Load("tokens.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        double uid = 0;
        Dictionary<string, object> Piece(string id)
            => KitShared.M("kind", "chess", "id", id, "uid", ++uid, "items", new List<object>());

        MatchPlayerState Ps(IoletaHost host, double level, double upgrade)
        {
            var ps = new MatchPlayerState
            {
                m = host, playerId = "p1", seat = 0, alive = true, bandId = "band_ioleta",
                shop = KitShared.M("level", level, "upgradePrice", upgrade, "slots", new List<object>()),
                hand = new List<Dictionary<string, object>>(), temp = new List<Dictionary<string, object>>(),
                layers = new Dictionary<string, double>(StringComparer.Ordinal),
                bondCountBonus = new Dictionary<string, double>(StringComparer.Ordinal),
                funds = 50, deployCapMin = 8,
                botStrategyState = null,
            };
            ps.gd = gd;
            ps.PoolOfHook = _ => new IoletaPool(null);
            return ps;
        }

        IoletaHost Host(int round)
        {
            var host = new IoletaHost { Gd = gd, Round = round };
            return host;
        }

        var cases = new List<(string name, MatchPlayerState ps, IoletaHost host)>();
        // 1) 空手起步
        {
            var h = Host(4);
            cases.Add(("fresh", Ps(h, 1, 3), h));
        }
        // 2) 已有的核心成员 + 可见目标
        {
            var h = Host(5);
            var ps = Ps(h, 2, 3);
            foreach (var id in new[] { "chess_char_1_06_a", "chess_char_1_13_a", "chess_char_1_09_a" })
                if (gd.Chess(id) != null) ps.board.Set("10,4", Piece(id));
            var vis = gd.VisibleChess.FirstOrDefault(id =>
                (KitShared.Get(gd.Chess(id), "bonds") as List<object> ?? new List<object>()).Contains("steadShip"));
            if (vis != null)
                ps.shop["slots"] = new List<object> { KitShared.M("kind", "chess", "id", vis, "basePrice", 2.0, "sold", false) };
            cases.Add(("partial", ps, h));
        }
        // 3) 备选盟约（奥术 / 迅捷）
        {
            var h = Host(6);
            var ps = Ps(h, 3, 4);
            var alt = gd.VisibleChess.FirstOrDefault(id =>
                (KitShared.Get(gd.Chess(id), "bonds") as List<object> ?? new List<object>()).Contains("arcaneShip"))
                ?? gd.VisibleChess.FirstOrDefault(id =>
                    (KitShared.Get(gd.Chess(id), "bonds") as List<object> ?? new List<object>()).Contains("swiftShip"));
            if (alt != null) ps.board.Set("10,4", Piece(alt));
            ps.layers["arcaneShip"] = 12;
            cases.Add(("fallback", ps, h));
        }
        // 4) 高层 / 有精英
        {
            var h = Host(7);
            var ps = Ps(h, 4, 5);
            var elite = gd.VisibleChess.FirstOrDefault(id => id.EndsWith("_b", StringComparison.Ordinal) && gd.Chess(id) != null);
            if (elite != null) ps.board.Set("10,4", Piece(elite));
            ps.layers["deputShip"] = 20;
            ps.layers["steadShip"] = 8;
            cases.Add(("elite", ps, h));
        }

        var probeIds = new[] { "chess_char_1_06_a", "chess_char_1_13_a", "chess_char_1_09_a",
            "chess_char_1_02_a", "chess_char_3_16_a", "chess_char_3_05_a" }
            .Where(id => gd.Chess(id) != null).ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (name, ps, host) in cases)
        {
            host.Player = ps;
            var plan = BotIoletaPolicy.RefreshIoletaPlan(host, ps);
            Dictionary<string, object> planView = plan == null ? null : KitShared.M(
                "framework", plan.framework, "fallback", plan.fallback,
                "goals", plan.goals.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                "targets", plan.targets.Cast<object>().ToList(), "round", (double)plan.round);
            var ctx = new BotBuyContext { copies = new Dictionary<string, int>(StringComparer.Ordinal), owned = new BotOwned() };
            got[name] = KitShared.M(
                "plan", planView,
                "enabled", ps.bandId == "band_ioleta",
                "targets", probeIds.Select(id => (object)BotIoletaPolicy.IoletaTarget(host, ps, id)).ToList(),
                "core", probeIds.Select(id => (object)BotIoletaPolicy.IoletaCore(host, ps, id)).ToList(),
                "search", BotIoletaPolicy.IoletaSearchTargets(host, ps)
                    .Select(t => KitShared.Get(t, "base")).Cast<object>().ToList(),
                "bonus", probeIds.Select(id => (object)BotIoletaPolicy.IoletaBuyBonus(host, ps, id, ctx)).ToList(),
                "canLevel", BotIoletaPolicy.IoletaCanLevel(host, ps));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (!got.TryGetValue(name, out var value)) { Fail("botioletapolicy." + name + " (missing in C#)"); continue; }
            string want = c.GetProperty("out").GetString();
            string have = Canon(value);
            if (have != want) Fail("botioletapolicy." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("botioletapolicy 对拍 " + n + " 项");
        return n;
    }

    sealed class IoletaHost : IMatchHost, IMatchBotBondHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 5;
        public MatchPlayerState Player { get; set; }
        public int NextUid() => 0;
        public string Phase => "PREP";
        public void MarkPrivate(MatchPlayerState ps) { }
        public List<MatchPlayerState> AlivePlayers() => new List<MatchPlayerState> { Player };
        public IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps)
            => new List<KeyValuePair<string, int>>();
    }
}
