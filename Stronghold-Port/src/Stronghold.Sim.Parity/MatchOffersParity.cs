// Stronghold.Sim.Parity / MatchOffersParity.cs
//
// server/match/match/offers.js（MatchOffers）的对拍：用假时钟 + 假定时器 + 桩玩家重放 dump 里的场景，
// 比对事件流与终态。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeOfferTimer
    {
        public int Id;
        public double Due;
        public Action Fn;
    }

    sealed class FakeOfferData : IMatchOfferData
    {
        public Dictionary<string, Dictionary<string, object>> items = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, object>> chess = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public Dictionary<string, object> Item(string id) => id != null && items.TryGetValue(id, out var r) ? r : null;
        public Dictionary<string, object> Chess(string id) => id != null && chess.TryGetValue(id, out var r) ? r : null;
    }

    sealed class FakeItemPool : IItemPool
    {
        public HashSet<string> canGain = new HashSet<string>(StringComparer.Ordinal);
        public int Need(string id) => 0;
        public double Left(string id) => 0;
        public bool CanGain(string id) => canGain.Contains(id);
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies) => 0;
    }

    sealed class FakeOfferPlayer : IMatchOfferPlayer
    {
        public string PlayerId { get; set; }
        public int Seat { get; set; }
        public bool Alive { get; set; }
        public bool Left { get; set; }
        public bool BotControlled { get; set; }
        public IMatchOfferData Data { get; set; }
        public Dictionary<string, object> Shop { get; } = new Dictionary<string, object>(StringComparer.Ordinal) { ["freeRefreshes"] = 0.0 };
        public double PendingFunds { get; set; }
        public double funds;
        public readonly Dictionary<string, double> layers = new Dictionary<string, double>(StringComparer.Ordinal);
        public readonly List<object> items = new List<object>();
        public readonly List<object> chess = new List<object>();
        public List<object> log;
        public HashSet<string> failItem = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> failChess = new HashSet<string>(StringComparer.Ordinal);

        public void AddFunds(double n, string reason)
        {
            funds += n;
            log.Add(new List<object> { "funds", PlayerId, n, reason });
        }
        public void AddLayers(string bondId, double n, string reason)
        {
            layers[bondId] = (layers.TryGetValue(bondId, out var v) ? v : 0) + n;
            log.Add(new List<object> { "layers", PlayerId, bondId, n, reason });
        }
        public bool AcquireItem(string itemId, string source)
        {
            if (failItem.Contains(itemId)) return false;
            items.Add(itemId);
            log.Add(new List<object> { "item", PlayerId, itemId, source });
            return true;
        }
        public bool AcquireChess(string chessId, string source)
        {
            if (failChess.Contains(chessId)) return false;
            chess.Add(chessId);
            log.Add(new List<object> { "chess", PlayerId, chessId, source });
            return true;
        }
        public void Dirty() => log.Add(new List<object> { "dirty", PlayerId });
    }

    sealed class FakeOffersHost : IMatchOffersHost
    {
        public List<object> Log = new List<object>();
        public List<FakeOfferPlayer> Players = new List<FakeOfferPlayer>();
        public List<object> plugins = new List<object>();
        public double T;
        int seq;
        public readonly List<FakeOfferTimer> Timers = new List<FakeOfferTimer>();
        public FakeItemPool itemPool = new FakeItemPool();
        public bool Disposed { get; set; }
        public bool Ended => false;
        public double Now => T;
        public double TimerScale => 1;
        public double Seed { get; set; }
        public IItemPool ItemPool => itemPool;
        public List<object> OfferPlugins => plugins;
        public IEnumerable<IMatchOfferPlayer> AlivePlayers() => Players.Where(p => p.Alive);
        public object Later(double ms, Action fn)
        {
            var t = new FakeOfferTimer { Id = ++seq, Due = T + ms, Fn = fn };
            Timers.Add(t);
            Log.Add(new List<object> { "later", (double)t.Id, ms });
            return t;
        }
        public void Cancel(object handle)
        {
            if (handle == null) return;
            var t = (FakeOfferTimer)handle;
            Log.Add(new List<object> { "cancel", (double)t.Id });
            Timers.Remove(t);
        }
        public void MarkPublic() => Log.Add(new List<object> { "public" });
    }

    static void CompareMatchOffers(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var scenarios = ((List<object>)P["scenarios"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        got["OFFER_CLOSED"] = MatchOffers.OFFER_CLOSED.Cast<object>().ToList();

        foreach (var sc in scenarios)
        {
            string name = sc["name"] as string;
            var host = new FakeOffersHost
            {
                plugins = ((List<object>)sc["offers"]).Cast<object>().ToList(),
                Seed = Json.Num(sc["seed"]),
            };
            if (sc.TryGetValue("canGain", out var cgv) && cgv is List<object> cg)
                foreach (var id in cg.OfType<string>()) host.itemPool.canGain.Add(id);
            else
                host.itemPool.canGain.Add("i1");

            var data = new FakeOfferData();
            data.items["i1"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "i1" };
            data.chess["chess_a"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "chess_a" };
            data.chess["chess_diy"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "chess_diy", ["isDiy"] = true };
            data.chess["chess_diy2"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "chess_diy2", ["isDiy"] = true, ["diyFor"] = "p1" };

            var failItem = new HashSet<string>(StringComparer.Ordinal);
            var failChess = new HashSet<string>(StringComparer.Ordinal);
            if (sc["failAcquire"] is Dictionary<string, object> fa)
            {
                if (fa.TryGetValue("item", out var fi) && fi is List<object> fil)
                    foreach (var x in fil.OfType<string>()) failItem.Add(x);
                if (fa.TryGetValue("chess", out var fc) && fc is List<object> fcl)
                    foreach (var x in fcl.OfType<string>()) failChess.Add(x);
            }
            foreach (var spec in ((List<object>)sc["players"]).Cast<Dictionary<string, object>>())
            {
                var p = new FakeOfferPlayer
                {
                    PlayerId = spec["playerId"] as string,
                    Seat = (int)Json.Num(spec["seat"]),
                    Alive = !(spec.TryGetValue("alive", out var al) && al is bool ab && !ab),
                    Left = spec.TryGetValue("left", out var lf) && lf is bool lb && lb,
                    BotControlled = spec.TryGetValue("bot", out var bo) && bo is bool bb && bb,
                    Data = data,
                    log = host.Log,
                    failItem = failItem,
                    failChess = failChess,
                };
                host.Players.Add(p);
            }

            var offers = new MatchOffers(host);

            foreach (var op in ((List<object>)sc["ops"]).Cast<Dictionary<string, object>>())
            {
                string kind = op["op"] as string;
                switch (kind)
                {
                    case "open":
                        host.Log.Add(new List<object> { "open", offers.OpenOfferWindow(op["at"] as string, (int)Json.Num(op["round"])) });
                        break;
                    case "tick":
                        host.T += Json.Num(op["ms"]);
                        break;
                    case "fire":
                    {
                        int guard = 0;
                        for (;;)
                        {
                            int idx = host.Timers.FindIndex(x => x.Due <= host.T);
                            if (idx < 0 || guard++ > 500) break;
                            var t = host.Timers[idx];
                            host.Timers.RemoveAt(idx);
                            host.Log.Add(new List<object> { "fire", (double)t.Id });
                            t.Fn();
                        }
                        break;
                    }
                    case "view":
                        host.Log.Add(new List<object> { "views", offers.OfferViews().Cast<object>().ToList() });
                        break;
                    case "blocking":
                        host.Log.Add(new List<object> { "blocking", offers.OfferBlocking() });
                        break;
                    case "pick":
                    {
                        var ps = host.Players.FirstOrDefault(p => p.PlayerId == (op["pid"] as string));
                        Dictionary<string, object> identity = null;
                        if (op.TryGetValue("identity", out var idt) && idt is Dictionary<string, object> idob) identity = idob;
                        else if (op.ContainsKey("cardId"))
                            identity = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pluginId"] = op.TryGetValue("pluginId", out var pg) ? pg : "pgA",
                                ["seq"] = op.TryGetValue("seq", out var sq) ? sq : 0.0,
                                ["cardId"] = op["cardId"],
                            };
                        int? idx = op.TryGetValue("idx", out var ix) && ix != null ? (int)Json.Num(ix) : (int?)null;
                        host.Log.Add(new List<object> { "pick", op["pid"], offers.RequestOffer(ps, op["offer"] as string, idx, identity) });
                        break;
                    }
                    case "refresh":
                    {
                        var ps = host.Players.FirstOrDefault(p => p.PlayerId == (op["pid"] as string));
                        int? idx = op.TryGetValue("idx", out var ix) && ix != null ? (int)Json.Num(ix) : (int?)null;
                        host.Log.Add(new List<object> { "refresh", op["pid"], offers.RequestOfferRefresh(ps, op["offer"] as string, idx) });
                        break;
                    }
                    case "changed":
                        offers.OffersChanged();
                        host.Log.Add(new List<object> { "changed" });
                        break;
                    case "setBot":
                        host.Players.First(p => p.PlayerId == (op["pid"] as string)).BotControlled = op["bot"] is bool b2 && b2;
                        host.Log.Add(new List<object> { "setBot", op["pid"], op["bot"] });
                        break;
                    case "declared":
                        host.Log.Add(new List<object> { "declared", op["at"], (double)(int)Json.Num(op["round"]), offers.OffersDeclared(op["at"] as string, (int)Json.Num(op["round"])) });
                        break;
                    case "resume":
                        offers.OfferResume = () => host.Log.Add(new List<object> { "resume" });
                        host.Log.Add(new List<object> { "arm" });
                        break;
                    case "dispose":
                        offers.OffersDispose();
                        host.Log.Add(new List<object> { "dispose" });
                        break;
                    case "state":
                        host.Log.Add(new List<object> { "state", Snapshot(offers, host) });
                        break;
                    default:
                        throw new Exception("unknown op " + kind);
                }
            }

            got["scenario." + name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.Log,
                ["final"] = Snapshot(offers, host),
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchoffers." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchoffers." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchoffers 对拍 " + n + " 项");
    }

    static Dictionary<string, object> Snapshot(MatchOffers offers, FakeOffersHost host)
    {
        var windows = new List<object>();
        foreach (var w in offers.OfferWin)
        {
            var picks = w.Picks.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => (object)new List<object>
            {
                kv.Key,
                kv.Value.Idx.HasValue ? (object)(double)kv.Value.Idx.Value : "n",
                kv.Value.Timeout,
            }).ToList();
            var refreshUsed = w.RefreshUsed.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => (object)new List<object>
            {
                kv.Key,
                kv.Value.Select(i => (object)(double)i).ToList(),
            }).ToList();
            var options = w.Options.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => (object)new List<object>
            {
                kv.Key,
                kv.Value.Select(c => KitShared.Get(c, "id")).ToList(),
            }).ToList();
            windows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = w.Id,
                ["seq"] = (double)w.Seq,
                ["closed"] = w.Closed,
                ["deadline"] = w.Deadline,
                ["slots"] = (double)w.Slots,
                ["picks"] = picks,
                ["refreshUsed"] = refreshUsed,
                ["options"] = options,
            });
        }
        var players = host.Players.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["playerId"] = p.PlayerId,
            ["funds"] = p.funds,
            ["pending"] = p.PendingFunds,
            ["free"] = Json.Num(KitShared.Get(p.Shop, "freeRefreshes"), 0),
            ["layers"] = p.layers.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
            ["items"] = p.items,
            ["chess"] = p.chess,
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["windows"] = windows,
            ["players"] = players,
            ["resume"] = offers.OfferResume != null,
            ["resumeTimer"] = offers.OfferResumeTimer != null,
            ["timers"] = host.Timers.Select(t => (object)(double)t.Id).ToList(),
        };
    }
}
