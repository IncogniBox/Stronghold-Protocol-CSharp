// Stronghold.Sim.Parity / MatchInfraRulesParity.cs
//
// server/match/match/infra.js 的规则 getter 与 prep.js 的 prepDeadlineSeconds 对拍。
// 这里的 gd 用真实的 MatchGameData（data/*.json + mode_multi_hard），与 dump 侧的 GameData 同源。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeInfraPlayer : IMatchInfraPlayer
    {
        public string PlayerId { get; set; }
        public bool IsBot { get; set; }
        public bool Alive { get; set; } = true;
        public bool Left { get; set; }
        public string BandId { get; set; }
    }

    sealed class FakeInfraRulesHost : IMatchInfraRulesHost
    {
        public IMatchGameData Gd { get; set; }
        public List<IMatchInfraPlayer> Order { get; set; }
        public bool IsSolo { get; set; }
        public bool LoneHuman { get; set; }
        public double TimerScale { get; set; } = 1;
        public int UidSeq { get; set; }
        public List<string> pool = new List<string>();
        public IEnumerable<string> PoolChessIds => pool;
    }

    static void CompareMatchInfraRules(string path, string root)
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
            ["tokens"] = Load("tokens.json"),
            ["chess"] = Load("chess.json"),
            ["bonds"] = Load("bonds.json"),
            ["items"] = Load("items.json"),
            ["bands"] = Load("bands.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var scaleInputs = ((List<object>)P["scaleInputs"]).Select(x => Json.Num(x)).ToList();
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        int ci = 0;
        foreach (var c in ((List<object>)P["cases"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeInfraRulesHost
            {
                Gd = gd,
                IsSolo = c["isSolo"] is bool isSolo && isSolo,
                LoneHuman = c["loneHuman"] is bool lh && lh,
                TimerScale = Json.Num(c["timerScale"]),
                UidSeq = (int)Json.Num(c["uidSeq"]),
                Order = ((List<object>)c["order"]).Cast<Dictionary<string, object>>().Select(p => (IMatchInfraPlayer)new FakeInfraPlayer
                {
                    PlayerId = p["playerId"] as string,
                    IsBot = p["isBot"] is bool ib && ib,
                    Alive = p["alive"] is bool av && av,
                    Left = p["left"] is bool lf && lf,
                    BandId = p["bandId"] as string,
                }).ToList(),
                pool = ((List<object>)c["pool"]).OfType<string>().ToList(),
            };
            got["flags." + ci] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["soloUntimed"] = MatchInfraRules.SoloUntimed(host),
            };
            got["lists." + ci] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["humans"] = MatchInfraRules.Humans(host).Select(p => (object)p.PlayerId).ToList(),
                ["alive"] = MatchInfraRules.AlivePlayers(host).Select(p => (object)p.PlayerId).ToList(),
            };
            got["medic." + ci] = MatchInfraRules.TeamMedicGranted(host);
            var uids = new List<object>
            {
                (double)MatchInfraRules.NextUid(host),
                (double)MatchInfraRules.NextUid(host),
                (double)MatchInfraRules.NextUid(host),
            };
            got["uid." + ci] = uids;
            got["scaled." + ci] = scaleInputs.Select(x => (object)MatchInfraRules.Scaled(host, x)).ToList();
            var bonds = new List<object>();
            if (c.TryGetValue("bonds", out var bd) && bd is List<object> bdl)
                foreach (var b in bdl.OfType<string>())
                    bonds.Add(new List<object> { b, MatchInfraRules.BondInPool(host, b), MatchInfraRules.BondLive(host, b) });
            got["bonds." + ci] = bonds;
            ci++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchinfrarules." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchinfrarules." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchinfrarules 对拍 " + n + " 项");
    }
}
