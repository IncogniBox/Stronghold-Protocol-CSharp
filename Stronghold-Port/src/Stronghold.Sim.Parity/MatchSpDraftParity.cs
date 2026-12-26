// Stronghold.Sim.Parity / MatchSpDraftParity.cs
//
// server/match/match/spDraft.js 的机变草稿助手对拍：spTurn / spCardAvailable / pickCard 门禁 / _applyCard / addBounty。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeSpHost : IMatchSpDraftHost
    {
        public string Phase { get; set; }
        public MatchSpState Sp { get; set; }
        public HashSet<string> gainable = new HashSet<string>(StringComparer.Ordinal);
        public bool ItemCanGain(string id) => gainable.Contains(id);
        public IMatchGameData Gd { get; set; }
        public int uid;
        public int NextUid() => ++uid;
        public List<object> log = new List<object>();
        public void MarkPrivate(MatchPlayerState ps) => log.Add(new List<object> { "markPrivate", ps.playerId });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void ApplyCardEffects(MatchPlayerState ps, Dictionary<string, object> card) { }
        public void OnPickCard(MatchPlayerState ps, Dictionary<string, object> card) { }
        public void StartSpTurn() => log.Add(new List<object> { "startSpTurn" });
        public void Dirty(MatchPlayerState ps) => log.Add(new List<object> { "dirty", ps.playerId });
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "error", label, e?.Message });
        public string BattlePrefix { get; set; } = "M1";
        public int Round { get; set; } = 5;
        public Rng RngMeta { get; set; }
        public int BotPickCard(MatchPlayerState ps, List<Dictionary<string, object>> cards, List<int> indices)
            => indices.Count > 0 ? indices[0] : 0;
        public void ReconRunKey(MatchPlayerState ps, Dictionary<string, object> card)
            => log.Add(new List<object> { "runKey", ps.playerId, "choice:" + (KitShared.Get(card, "id") as string), "recon" });
        public void ReconDispatch(MatchPlayerState ps, Dictionary<string, object> card)
            => log.Add(new List<object> { "dispatch", ps.playerId, "onChoicePick", "recon" });
    }

    sealed class SharedPoolAdapter : IMatchChessDrawPool
    {
        public MatchPool.SharedPool p;
        public bool Has(string baseId) => p.Has(baseId);
        public int Left(string baseId) => p.Left(baseId);
        public string Roll(Rng rng, MatchPool.SharedPool.RollOpts opts) => p.Roll(rng, opts);
    }

    sealed class FakeRollHost : IMatchSpRollHost
    {
        public IMatchGameData Gd { get; set; }
        public Rng RngMeta { get; set; }
        public MatchPool.SharedItemPool itemPool;
        public IMatchChessDrawPool Pool { get; set; }
        public bool ItemCanGain(string id) => itemPool.CanGain(id);
        public string PickItem(Rng rng, List<string> ids, Dictionary<string, double> weights)
            => itemPool.Pick(rng, ids, weights);
    }

    static void CompareMatchSpDraft(string path, string root)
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
            ["choices"] = Load("choices.json"),
            ["items"] = Load("items.json"),
            ["bands"] = Load("bands.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        int ci = 0;
        foreach (var c in ((List<object>)P["sp"]).Cast<Dictionary<string, object>>())
        {
            MatchSpState sp = null;
            if (c["sp"] is Dictionary<string, object> spd)
            {
                sp = new MatchSpState
                {
                    order = (spd["order"] as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                    idx = (int)Json.Num(spd["idx"]),
                    cards = ((spd["cards"] as List<object>) ?? new List<object>()).Cast<Dictionary<string, object>>().ToList(),
                };
                if (spd["picks"] is Dictionary<string, object> pk)
                    foreach (var kv in pk) sp.picks[kv.Key] = (int)Json.Num(kv.Value);
                if (spd["taken"] is Dictionary<string, object> tk)
                    foreach (var kv in tk) sp.taken[(int)Json.Num(kv.Key)] = kv.Value as string;
            }
            var host = new FakeSpHost
            {
                Phase = c["phase"] as string,
                Sp = sp,
                Gd = gd,
                gainable = new HashSet<string>(((List<object>)c["canGain"]).OfType<string>(), StringComparer.Ordinal),
            };
            var psById = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
            MatchPlayerState PsOf(string id, bool alive = true)
            {
                if (!psById.TryGetValue(id, out var ps))
                {
                    ps = new MatchPlayerState { playerId = id, alive = alive };
                    psById[id] = ps;
                }
                return ps;
            }
            PsOf("p0", c["alive"] is bool av && av);
            var ops = (List<object>)c["ops"];
            int k = 0;
            foreach (var opRaw in ops)
            {
                var op = (Dictionary<string, object>)opRaw;
                string kind = op["op"] as string;
                if (kind == "pick")
                {
                    var ps = PsOf(op.TryGetValue("pid", out var pid) ? pid as string : "p0");
                    got[$"sp.{ci}.pick.{k}"] = MatchSpDraft.PickCard(host, ps, op["idx"]);
                }
                else if (kind == "available")
                {
                    int idx = (int)Json.Num(op["idx"]);
                    var card = sp != null ? sp.cards[idx] : null;
                    got[$"sp.{ci}.available.{k}"] = MatchSpDraft.SpCardAvailable(host, card);
                }
                k++;
            }
            var picks = new List<object>();
            if (sp != null)
                foreach (var kv in sp.picks.OrderBy(x => x.Key, StringComparer.Ordinal))
                    picks.Add(new List<object> { kv.Key, (double)kv.Value });
            var taken = new List<object>();
            if (sp != null)
                foreach (var kv in sp.taken.OrderBy(x => x.Key))
                    taken.Add(new List<object> { kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), kv.Value });
            got[$"sp.{ci}.state"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["picks"] = picks,
                ["taken"] = taken,
            };
            ci++;
        }

        int bi = 0;
        foreach (var card in ((List<object>)P["bounty"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeSpHost { Phase = "PREP", Gd = gd, uid = 50 };
            var ps = new MatchPlayerState { playerId = "p0", alive = true };
            var ret = MatchSpDraft.AddBounty(host, ps, card);
            got["bounty." + bi] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ret"] = ret,
                ["bounties"] = ps.bounties.Cast<object>().ToList(),
            };
            bi++;
        }

        var itemPool = new MatchPool.SharedItemPool(gd, () => new List<IMatchOwner>());
        var piecePool = new SharedPoolAdapter { p = new MatchPool.SharedPool(gd) };
        var emptyPool = new SharedPoolAdapter { p = new MatchPool.SharedPool(gd, gd.VisibleChess) };

        int ri = 0;
        foreach (var c in ((List<object>)P["rollItem"]).Cast<Dictionary<string, object>>())
        {
            var opts = (Dictionary<string, object>)c["opts"];
            var host = new FakeRollHost
            {
                Gd = gd,
                RngMeta = Rng.Create(Json.Num(c["seed"])),
                itemPool = itemPool,
                Pool = piecePool,
            };
            var ro = new RollItemOptions
            {
                pool = opts.TryGetValue("pool", out var pl) ? pl as string : null,
                tier = opts.TryGetValue("tier", out var t) && t is double td ? td : (double?)null,
                minTier = opts.TryGetValue("minTier", out var mn) && mn is double mnd ? mnd : (double?)null,
                maxTier = opts.TryGetValue("maxTier", out var mx) && mx is double mxd ? mxd : 6,
                shopLevel = opts.TryGetValue("shopLevel", out var sl) && sl is double sld ? sld : 6,
                exclude = opts.TryGetValue("exclude", out var ex) && ex is List<object> exl
                    ? exl.OfType<string>().ToList() : new List<string>(),
            };
            got["rollItem." + ri++] = MatchSpDraft.RollItemId(host, ro);
        }

        int rpi = 0;
        foreach (var c in ((List<object>)P["rollPool"]).Cast<Dictionary<string, object>>())
        {
            var opts = (Dictionary<string, object>)c["opts"];
            var host = new FakeRollHost
            {
                Gd = gd,
                RngMeta = Rng.Create(Json.Num(c["seed"])),
                itemPool = itemPool,
                Pool = opts.TryGetValue("pool", out var pl) && Equals(pl, "empty") ? emptyPool : piecePool,
            };
            var ro = new RollPoolOptions
            {
                shopLevel = opts.TryGetValue("shopLevel", out var sl) && sl is double sld ? sld : 6,
                exclude = opts.TryGetValue("exclude", out var ex) && ex is List<object> exl
                    ? exl.OfType<string>().ToList() : new List<string>(),
            };
            got["rollPool." + rpi++] = MatchSpDraft.RollPool(host, c["poolId"] as string, ro);
        }

        int pci = 0;
        foreach (var c in ((List<object>)P["pc"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeSpHost
            {
                Phase = c["phase"] as string,
                Gd = gd,
                BattlePrefix = "M1",
                Round = 5,
                RngMeta = Rng.Create(Json.Num(c["seed"])),
            };
            var ps = new MatchPlayerState { playerId = "p0", alive = true };
            ps.ready = c["ready"] is bool rdy && rdy;
            if (c["pending"] is Dictionary<string, object> pending)
                ps.personalChoice = new Dictionary<string, object>(pending, StringComparer.Ordinal);
            string op = c["op"] as string;
            object ret = null;
            if (op == "offerBounty")
            {
                var cands = c["candidates"] is List<object> cl
                    ? cl.Cast<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
                ret = MatchSpDraft.OfferBountyChoice(host, ps, cands, "item_whip");
            }
            else if (op == "pick")
            {
                ret = MatchSpDraft.PickPersonalChoice(host, ps,
                    c["idx"] is double idxd ? idxd : (object)null, c["choiceId"] as string);
            }
            else
            {
                ret = MatchSpDraft.AutoPickPersonalChoice(host, ps, c["mode"] as string);
            }
            got["pc." + pci++] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ret"] = ret,
                ["personalChoice"] = ps.personalChoice,
                ["bounties"] = ps.bounties.Cast<object>().ToList(),
                ["log"] = host.log,
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchspdraft." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchspdraft." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchspdraft 对拍 " + n + " 项");
    }
}
