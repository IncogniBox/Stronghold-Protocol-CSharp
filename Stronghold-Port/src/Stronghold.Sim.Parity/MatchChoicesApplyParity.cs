// Stronghold.Sim.Parity / MatchChoicesApplyParity.cs
//
// server/match/choices.js 的落地侧（applyCard / applyDefault）对拍：桩玩家记录调用序列，桩对局面记录派发 / 抽签。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeChoicePlayer : IChoicePlayer
    {
        public string PlayerId { get; set; }
        public bool Alive { get; set; }
        public IMatchGameData GData => null;
        public Dictionary<string, object> Shop { get; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> Effects { get; } = new List<Dictionary<string, object>>();
        public Dictionary<string, bool> DeviceOverrides { get; } = new Dictionary<string, bool>(StringComparer.Ordinal);
        public readonly List<object> log = new List<object>();
        public double funds;
        public Dictionary<string, double> layers = new Dictionary<string, double>(StringComparer.Ordinal);
        public List<object> hand = new List<object>();
        public List<object> bounties = new List<object>();
        public FakeChoiceHost host;

        public void AddFunds(double n) { log.Add(new List<object> { "funds", n }); funds += n; }
        public void AddLayers(string bondId, double n, bool requireActive, string reason)
        {
            log.Add(new List<object> { "layers", bondId, n, reason, requireActive });
            layers[bondId] = (layers.TryGetValue(bondId, out var v) ? v : 0) + n;
        }
        public void AcquireItem(string itemId, string source)
        {
            log.Add(new List<object> { "item", itemId, source });
            hand.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "item", ["id"] = itemId });
        }
        public void AcquireChess(string chessId, string source)
        {
            log.Add(new List<object> { "chess", chessId, source });
            hand.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "chess", ["id"] = chessId });
        }
        public void Dirty() => log.Add(new List<object> { "dirty" });
        public void Recompute() => log.Add(new List<object> { "recompute" });
        public void InvalidateDeployMap() => log.Add(new List<object> { "invalidate" });
        public int NextUid() => host.NextUid();
        public MatchPool.SharedPool MainPool() => host.Pool;
        public List<KeyValuePair<string, MatchPool.SharedPool.Entry>> DiyStockEntries() => null;
    }

    sealed class FakeChoiceHost : IChoiceApplyHost
    {
        public IMatchGameData GData { get; set; }
        public Rng RngMeta { get; set; }
        public MatchPool.SharedPool Pool { get; set; }
        public List<FakeChoicePlayer> players = new List<FakeChoicePlayer>();
        public bool runKeyResult;
        public List<string> rollIds = new List<string>();
        public int rollIdx;
        public int uid = 1;
        public readonly List<object> log = new List<object>();

        public IEnumerable<IChoicePlayer> AlivePlayers() => players.Where(p => p.Alive);
        public bool RunKey(IChoicePlayer p, string key, string hook, Dictionary<string, object> ctx, Dictionary<string, object> ev)
        {
            log.Add(new List<object> { "runKey", p.PlayerId, key, hook, ctx.TryGetValue("kind", out var k) ? k : null });
            return runKeyResult;
        }
        public void Dispatch(IChoicePlayer p, string hook, Dictionary<string, object> ev, string skipKey)
            => log.Add(new List<object> { "dispatch", p.PlayerId, hook, ev["picker"], ev["forTeammate"], skipKey });
        public void AddBounty(IChoicePlayer p, Dictionary<string, object> src)
        {
            object id = KitShared.Get(src, "id") ?? KitShared.Get(src, "effectId");
            log.Add(new List<object> { "bounty", p.PlayerId, KitShared.Get(src, "effectId") ?? id });
            ((FakeChoicePlayer)p).bounties.Add(id);
        }
        public string RollItemId(Dictionary<string, object> opts)
        {
            log.Add(new List<object> { "rollItem", new Dictionary<string, object>(opts, StringComparer.Ordinal) });
            return rollIds[rollIdx++ % rollIds.Count];
        }
        public int NextUid() => uid++;
    }

    static void CompareMatchChoicesApply(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cards = ((List<object>)P["cards"]).Cast<Dictionary<string, object>>().ToList();
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();
        var rollIds = ((List<object>)P["rollIds"]).OfType<string>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        for (int i = 0; i < cases.Count; i++)
        {
            var host = new FakeChoiceHost
            {
                GData = gd, RngMeta = Rng.Create(17), Pool = new MatchPool.SharedPool(gd),
                runKeyResult = Json.Truthy(cases[i]["runKey"]), rollIds = rollIds,
            };
            host.players = new[] { "p1", "p2", "p3" }.Select((pid, idx) =>
            {
                var p = new FakeChoicePlayer { PlayerId = pid, Alive = idx < 2, funds = 5, host = host };
                p.Shop["level"] = 3.0;
                p.Shop["freeRefreshes"] = 1.0;
                return p;
            }).ToList();

            int cardIdx = (int)Json.Num(cases[i]["card"]);
            MatchChoices.ApplyCard(host, host.players[0], cards[cardIdx]);

            var snaps = host.players.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = p.PlayerId,
                ["log"] = p.log,
                ["funds"] = p.funds,
                ["layers"] = p.layers.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["freeRefreshes"] = Json.Num(p.Shop["freeRefreshes"]),
                ["deviceOverrides"] = p.DeviceOverrides.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["effects"] = p.Effects.Cast<object>().ToList(),
                ["hand"] = p.hand,
                ["bounties"] = p.bounties,
            }).ToList();
            got["case." + i] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["host"] = host.log, ["players"] = snaps,
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchchoicesapply." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchchoicesapply." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchchoicesapply 对拍 " + n + " 项");
    }
}
