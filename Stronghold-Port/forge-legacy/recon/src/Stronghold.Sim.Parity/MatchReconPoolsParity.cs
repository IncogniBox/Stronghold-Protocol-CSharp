// Stronghold.Sim.Parity / MatchReconPoolsParity.cs
//
// server/match/match/reconPools.js 的对拍：重构对局的配对池 / 自主禁用 / 盟约倾向 / 自选库存重建。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeReconPlayer : IMatchReconPlayer
    {
        public string PlayerId { get; set; }
        public int Seat { get; set; }
        public bool hasDiy;
    }

    sealed class FakeReconHost : IMatchReconPoolsHost
    {
        public IMatchGameData GData { get; set; }
        public List<FakeReconPlayer> OrderList = new List<FakeReconPlayer>();
        public List<string> DisabledBonds { get; set; } = new List<string>();
        public List<string> StaticInactiveBonds { get; set; } = new List<string>();
        public List<string> BannedChess { get; set; } = new List<string>();
        public List<string> SupportSupply { get; set; } = new List<string>();
        public Dictionary<string, object> ReconChoices { get; set; }
        public List<object> Log = new List<object>();
        public IEnumerable<IMatchReconPlayer> Order => OrderList;
        public bool HasInitDiyStock(IMatchReconPlayer ps) => ((FakeReconPlayer)ps).hasDiy;
        public void InitDiyStock(IMatchReconPlayer ps, HashSet<string> off)
            => Log.Add(new List<object> { "diy", ps.PlayerId, off.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList() });
    }

    static void CompareMatchReconPools(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var config = (Dictionary<string, object>)data["config"];
        var modes = (Dictionary<string, object>)config["modes"];
        var baseMode = (Dictionary<string, object>)modes["mode_multi_hard"];
        var reconMode = new Dictionary<string, object>(baseMode, StringComparer.Ordinal) { ["modeId"] = "mode_recon_1" };
        modes["mode_recon_1"] = reconMode;
        var gdRecon = new MatchGameData(data, "mode_recon_1");
        var gdPlain = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var c in cases)
        {
            string name = c["name"] as string;
            var host = new FakeReconHost
            {
                GData = (c["mode"] as string) == "plain" ? gdPlain : gdRecon,
                DisabledBonds = Strings(c, "disabledBonds"),
                StaticInactiveBonds = Strings(c, "staticInactiveBonds"),
                BannedChess = Strings(c, "bannedChess"),
                SupportSupply = Strings(c, "supportSupply"),
                ReconChoices = c.TryGetValue("reconChoices", out var rc) ? rc as Dictionary<string, object> : null,
            };
            foreach (var o in ((List<object>)c["order"]).Cast<Dictionary<string, object>>())
            {
                host.OrderList.Add(new FakeReconPlayer
                {
                    PlayerId = o["playerId"] as string,
                    Seat = (int)Json.Num(o["seat"]),
                    hasDiy = !(o.TryGetValue("noDiy", out var nd) && nd is bool b && b),
                });
            }

            var module = new MatchReconPools(host);
            foreach (var op in ((List<object>)c["ops"]).Cast<Dictionary<string, object>>())
            {
                string kind = op["op"] as string;
                switch (kind)
                {
                    case "init":
                        module.InitReconPools();
                        host.Log.Add(new List<object>
                        {
                            "init",
                            module.ByKey != null
                                ? module.ByKey.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList()
                                : null,
                        });
                        break;
                    case "keys":
                    {
                        if (module.ByKey == null) { host.Log.Add(new List<object> { "keys", null }); break; }
                        var keys = module.ByKey
                            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => (object)new List<object> { kv.Key, kv.Value.players.Cast<object>().ToList() })
                            .ToList();
                        var byPlayer = module.ByPlayer
                            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => (object)module.ByKey.First(x => ReferenceEquals(x.Value.pool, kv.Value)).Key)
                            .ToList();
                        host.Log.Add(new List<object>
                        {
                            "keys",
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["keys"] = keys, ["byPlayer"] = byPlayer },
                        });
                        break;
                    }
                    case "poolFor":
                    {
                        var ps = host.OrderList.FirstOrDefault(p => p.PlayerId == (op["pid"] as string));
                        var pool = module.ReconPoolFor(ps);
                        object val = null;
                        if (pool != null)
                        {
                            var ids = op.TryGetValue("ids", out var idv) ? (idv as List<object>)?.OfType<string>().ToList() : new List<string>();
                            val = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["size"] = (double)pool.Entries.Count(),
                                ["caps"] = (ids ?? new List<string>())
                                    .Select(id => (object)new List<object> { id, (double)pool.Cap(id), (double)pool.Left(id) }).ToList(),
                            };
                        }
                        host.Log.Add(new List<object> { "poolFor", op["pid"], val });
                        break;
                    }
                    case "selfBan":
                    {
                        var ps = host.OrderList.FirstOrDefault(p => p.PlayerId == (op["pid"] as string));
                        var set = module.ReconSelfBannedChess(ps);
                        host.Log.Add(new List<object>
                        {
                            "selfBan", op["pid"],
                            set != null ? set.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList() : null,
                        });
                        break;
                    }
                    case "lean":
                    {
                        var ps = host.OrderList.FirstOrDefault(p => p.PlayerId == (op["pid"] as string));
                        var map = module.ReconBondLeanWeights(ps);
                        host.Log.Add(new List<object>
                        {
                            "lean", op["pid"],
                            map != null
                                ? map.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList()
                                : null,
                        });
                        break;
                    }
                    case "apply":
                        module.ApplyReconSelfBans();
                        host.Log.Add(new List<object> { "apply" });
                        break;
                    case "setChoices":
                        host.ReconChoices = op["choices"] as Dictionary<string, object>;
                        break;
                    default:
                        throw new Exception("unknown op " + kind);
                }
            }

            got["case." + name] = new Dictionary<string, object>(StringComparer.Ordinal) { ["log"] = host.Log };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchreconpools." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchreconpools." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchreconpools 对拍 " + n + " 项");
    }

    static List<string> Strings(Dictionary<string, object> d, string key)
        => d.TryGetValue(key, out var v) ? (v as List<object>)?.OfType<string>().ToList() ?? new List<string>() : new List<string>();
}
