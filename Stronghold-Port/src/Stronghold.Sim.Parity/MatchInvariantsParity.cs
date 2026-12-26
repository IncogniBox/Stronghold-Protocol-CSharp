// Stronghold.Sim.Parity / MatchInvariantsParity.cs
//
// server/match/invariants.js 的对拍：C# 侧按 dump 的 probes 重建棋手 / 池 / 对局面，逐 case 比对违规清单。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class InvOwner : IMatchOwner
    {
        readonly MatchPlayerState ps;
        public InvOwner(MatchPlayerState ps) { this.ps = ps; }
        public IEnumerable<Dictionary<string, object>> Hand => ps.hand;
        public IEnumerable<Dictionary<string, object>> Temp => ps.temp;
        public IEnumerable<Dictionary<string, object>> BoardPieces => ps.board.Values;
    }

    sealed class FakeInvariantMatch : IMatchHost
    {
        public IMatchGameData gd;
        public List<MatchPlayerState> players = new List<MatchPlayerState>();
        public string phase = "PREP";
        public int round = 3;
        public double? teamLp;
        public MatchBossPoolView bossPool;
        public bool variant;
        public List<string> bannedChess = new List<string>();
        public List<string> fieldIds = new List<string>();
        public Dictionary<string, string> deployMap = new Dictionary<string, string>(StringComparer.Ordinal);
        public MatchPool.SharedPool pool;
        public MatchPool.SharedItemPool itemPool;

        public IMatchGameData GData => gd;
        public int NextUid() => 1;
        public string Phase => phase;
        public int Round => round;
        public double? TeamLp => teamLp;
        public MatchBossPoolView BossPool => bossPool;
        public bool Variant => variant;
        public IEnumerable<string> BannedChess => bannedChess;
        public IEnumerable<string> FieldIds => fieldIds;
        public IEnumerable<MatchPlayerState> AllPlayers => players;
        public IEnumerable<MatchPlayerState> OrderPlayers => players;
        public MatchPool.SharedPool Pool => pool;
        public MatchPool.SharedItemPool RawItemPool => itemPool;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field) => deployMap;
        public string DeployFieldOf(MatchPlayerState ps) => "normal";
    }

    static void CompareMatchInvariants(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();

        static List<Dictionary<string, object>> Pieces(object raw)
            => (raw as List<object> ?? new List<object>())
                .Select(x => x as Dictionary<string, object>).ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        for (int i = 0; i < cases.Count; i++)
        {
            var c = cases[i];
            var host = new FakeInvariantMatch
            {
                gd = gd,
                phase = c["phase"] as string,
                round = (int)Json.Num(c["round"]),
                teamLp = c["teamLp"] is double tl ? tl : (double?)null,
                variant = Json.Truthy(c["variant"]),
                bannedChess = ((List<object>)c["bannedChess"]).OfType<string>().ToList(),
                fieldIds = ((List<object>)c["fields"]).OfType<string>().ToList(),
                deployMap = ((Dictionary<string, object>)c["map"]).ToDictionary(kv => kv.Key, kv => Convert.ToString(kv.Value), StringComparer.Ordinal),
            };
            if (c["bossPool"] is Dictionary<string, object> bp)
                host.bossPool = new MatchBossPoolView { hp = Json.Num(bp["hp"]), maxHp = Json.Num(bp["maxHp"]) };

            foreach (var pd in ((List<object>)c["players"]).Cast<Dictionary<string, object>>())
            {
                var ps = new MatchPlayerState
                {
                    playerId = pd["playerId"] as string,
                    seat = (int)Json.Num(pd["seat"]),
                    funds = Json.Num(pd["funds"]),
                    pendingFunds = Json.Num(pd["pendingFunds"]),
                    lp = Json.Num(pd["lp"]),
                    alive = Json.Truthy(pd["alive"]),
                    bandId = pd["bandId"] as string,
                    ready = Json.Truthy(pd["ready"]),
                    left = Json.Truthy(pd["left"]),
                    hand = Pieces(pd["hand"]),
                    temp = Pieces(pd["temp"]),
                    shop = (Dictionary<string, object>)pd["shop"],
                    bonds = (Dictionary<string, object>)pd["bonds"],
                    offers = ((List<object>)pd["offers"]).Cast<Dictionary<string, object>>().ToList(),
                    bounties = ((List<object>)pd["bounties"]).Cast<Dictionary<string, object>>().ToList(),
                    personalChoice = pd["personalChoice"] as Dictionary<string, object>,
                    gd = gd,
                    m = host,
                };
                var layers = (Dictionary<string, object>)pd["layers"];
                if (layers != null)
                    foreach (var kv in layers) ps.layers[kv.Key] = Json.Num(kv.Value);
                foreach (var entry in (List<object>)pd["board"])
                {
                    var pair = (List<object>)entry;
                    ps.board.Set((string)pair[0], (Dictionary<string, object>)pair[1]);
                }
                host.players.Add(ps);
            }

            host.pool = new MatchPool.SharedPool(gd, host.bannedChess);
            foreach (var t in ((List<object>)c["poolTakes"]).Cast<List<object>>())
                host.pool.Take((string)t[0], (int)Json.Num(t[1]));
            host.itemPool = new MatchPool.SharedItemPool(gd,
                () => host.players.Select(p => (IMatchOwner)new InvOwner(p)).ToList());

            var violations = MatchInvariants.CollectViolations(host);
            got["case." + i + "." + (c["name"] as string)] = violations.Cast<object>().ToList();
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchinvariants." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchinvariants." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchinvariants 对拍 " + n + " 项");
    }
}
