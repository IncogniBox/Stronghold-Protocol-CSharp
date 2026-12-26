// Stronghold.Sim.Parity / MatchPlayerPrepParity.cs
//
// server/match/player/prep.js 的对拍（特训 / 取消 / 精锐续接 / 特质并集 / g.reward / Ready / 临时区结算）
// 外加 economy.js 的资金三件套（addFunds / spend / _afterSpend）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakePrepGd : IMatchGameData
    {
        public bool recon;
        static readonly Dictionary<string, Dictionary<string, object>> CHESS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("name", "C1", "bonds", new List<object> { "b1", "b2" },
                    "trait", KitShared.M("grantsBonds", new List<object> { "b3" }),
                    "garrisonIds", new List<object> { "g1" }),
                ["c2"] = KitShared.M("name", "C2", "bonds", new List<object> { "b9" },
                    "garrisonIds", new List<object> { "g2" }),
                ["c3"] = KitShared.M("name", "C3"),
                ["c1_b"] = KitShared.M("name", "C1B", "isGolden", true),
                ["slot1"] = KitShared.M("name", "S1", "isDiy", true),
                ["slot1d"] = KitShared.M("name", "S1D", "isDiy", true, "diyFor", "slot1"),
            };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["i1"] = KitShared.M("itemType", "MAGIC"),
                ["chess_item_5_08_e_a"] = KitShared.M("itemType", "MAGIC"),
            };
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => id != null ? KitShared.M("id", id) : null;
        public List<string> VisibleChess => _base.VisibleChess;
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : null;
        public Dictionary<string, object> Token(string id) => null;
        public int PoolCopies(string id) => _base.PoolCopies(id);
        public int TierOf(string id) => _base.TierOf(id);
        public List<string> ShopItemsByTier(int tier) => _base.ShopItemsByTier(tier);
        public Dictionary<string, object> Item(string id) => id != null && ITEMS.TryGetValue(id, out var i) ? i : null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => id != null && id.EndsWith("_b", StringComparison.Ordinal);
        public string BaseIdOf(string id)
            => id != null && (id.EndsWith("_a", StringComparison.Ordinal) || id.EndsWith("_b", StringComparison.Ordinal))
                ? id.Substring(0, id.Length - 2) : id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M();
        public Dictionary<string, object> StandIn(string chessId) => null;
        public int MergeCount(string chessId) => 3;
        public string GoldenIdOf(string chessId) => null;
        public int GoldenCopies => 3;
        public int ItemMergeCount => 2;
        public bool IsUnlimitedGiftItem(string itemId) => false;
        public bool IsRecon => recon;
    }

    sealed class FakePrepItemPool : IItemPool
    {
        public int Need(string id) => 1;
        public double Left(string id) => 5;
        public bool CanGain(string id) => true;
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies) => 0;
    }

    sealed class FakePrepPool : IPiecePool
    {
        public readonly List<object> given = new List<object>();
        public bool Has(string baseId) => true;
        public int Left(string baseId) => 99;
        public int Take(string baseId, int n = 1, bool overdraw = false) => n;
        public int Give(string baseId, int n = 1) { given.Add(KitShared.L(baseId, (double)n)); return n; }
    }

    sealed class FakePrepHost : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        public readonly FakePrepItemPool itemPool = new FakePrepItemPool();
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public int NextUid() => ++_uid;
        public void MarkPrivate(MatchPlayerState ps) => log.Add(KitShared.L("dirty"));
        public void Toast(MatchPlayerState ps, string kind, object message) => log.Add(KitShared.L("toast", kind, message));
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
            => log.Add(KitShared.L("dispatch", hook, KitShared.Get(ctx, "amount"), KitShared.Get(ctx, "reason")));
        public void OnReadyChanged(MatchPlayerState ps) => log.Add(KitShared.L("ready", ps.ready));
        public IItemPool ItemPool => itemPool;
    }

    static void CompareMatchPlayerPrep(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = Copy(value);
        static object Copy(object v)
        {
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = Copy(kv.Value);
                return o;
            }
            if (v is List<object> l) return l.Select(Copy).ToList();
            return v;
        }

        (MatchPlayerState st, FakePrepHost host, FakePrepPool pool) Make(
            bool isRecon = false, int round = 3, string phase = "PREP")
        {
            var host = new FakePrepHost { Round = round, Phase = phase };
            var gd = new FakePrepGd { recon = isRecon };
            var pool = new FakePrepPool();
            var st = new MatchPlayerState
            {
                m = host,
                gd = gd,
                prepsEnded = 2,
                handSize = 10,
                tempSize = 5,
            };
            st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
            st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
            st.stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fundsGained"] = 0.0, ["gold"] = 0.0, ["merges"] = 0.0, ["itemMerges"] = 0.0,
                ["gainedChess"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["refreshes"] = 0.0,
            };
            st.roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshes"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["spent"] = 0.0,
                ["gainedChess"] = 0.0, ["arts"] = 0.0,
            };
            st.PoolOfHook = _ => pool;
            st.RecomputeHook = () => host.log.Add(KitShared.L("recompute"));
            st.ReleaseItemStockHook = it => host.log.Add(KitShared.L("release", KitShared.Get(it, "uid")));
            return (st, host, pool);
        }

        object Snap(MatchPlayerState st, FakePrepHost host)
        {
            var snap = KitShared.M(
                "hand", st.hand.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), KitShared.Get(p, "count")))).ToList(),
                "temp", st.temp.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), KitShared.Get(p, "count")))).ToList(),
                "board", st.board.Entries.Select(e => (object)KitShared.L(e.Key,
                    KitShared.Num(KitShared.Get(e.Value, "uid")), KitShared.Get(e.Value, "id"))).ToList(),
                "ready", st.ready,
                "funds", st.funds,
                "stats", KitShared.M("gold", KitShared.Num(KitShared.Get(st.stats, "gold")),
                    "fundsGained", KitShared.Num(KitShared.Get(st.stats, "fundsGained"))),
                "round", KitShared.M("spent", KitShared.Num(KitShared.Get(st.roundStats, "spent"))),
                "offers", st.offers.Cast<object>().ToList(),
                "counters", new Dictionary<string, object>(st.counters, StringComparer.Ordinal),
                "due", st._tempDue.OrderBy(kv => kv.Key)
                    .Select(kv => (object)KitShared.L((double)kv.Key, (double)kv.Value)).ToList(),
                "log", new List<object>(host.log));
            host.log.Clear();
            return snap;
        }


        // ---- g.reward ------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make(isRecon: true, round: 4);
            st.funds = 5;
            st.offers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = 1.0, ["source"] = "merge", ["label"] = null,
                ["slots"] = new List<object>
                {
                    KitShared.M("kind", "chess", "id", "c1", "price", 0.0, "sold", false),
                    KitShared.M("kind", "chess", "id", "slot1", "price", 2.0, "sold", false),
                },
            });
            Put("reward.pick", st.PickReward(0));
            Put("reward.state", Snap(st, host));
            st.offers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = 1.0, ["source"] = "merge", ["label"] = null,
                ["slots"] = new List<object>
                {
                    KitShared.M("kind", "chess", "id", "slot1", "price", 2.0, "sold", false),
                    KitShared.M("kind", "item", "id", "i1", "price", 1.0, "sold", false),
                },
            });
            Put("reward.diyNoFor", st.PickReward(0));
            Put("reward.item", st.PickReward(1));
            Put("reward.afterItem", Snap(st, host));
            Put("reward.noOffer", st.PickReward(0));
            st.offers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = 1.0, ["source"] = "x", ["label"] = null,
                ["slots"] = new List<object> { KitShared.M("kind", "chess", "id", "c1", "price", 0.0, "sold", true) },
            });
            Put("reward.sold", st.PickReward(0));
            st.offers.Clear();
            st.offers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = 1.0, ["source"] = "x", ["label"] = null,
                ["slots"] = new List<object> { KitShared.M("kind", "chess", "id", "c1", "price", 99.0, "sold", false) },
            });
            Put("reward.noFunds", st.PickReward(0));
            while (st.hand.Any(p => p == null)) st.Stow(st.NewPiece("chess", "c3"));
            Put("reward.handFull", st.PickReward(0));
            st.offers.Clear();
            st.offers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = 1.0, ["source"] = "x", ["label"] = null,
                ["slots"] = new List<object> { KitShared.M("kind", "bond", "id", "b1", "price", 0.0, "sold", false) },
            });
            Put("reward.unknownKind", st.PickReward(0));
        }

        // ---- Cathy 细胞（#677）----------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make(isRecon: true, round: 4);
            st.funds = 10;
            for (int k = 0; k < 2; k++)
                st.offers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tier"] = 1.0, ["source"] = "band:band_cathy", ["label"] = null,
                    ["slots"] = new List<object>
                    {
                        KitShared.M("kind", "item", "id", "chess_item_5_08_e_a", "price", 0.0, "sold", false),
                        KitShared.M("kind", "item", "id", "i1", "price", 0.0, "sold", false),
                    },
                });
            Put("cathy.pick", st.PickReward(0));
            Put("cathy.state", Snap(st, host));
        }

        // ---- Ready ---------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make(isRecon: true, round: 4);
            Put("ready.on", st.SetReady(true));
            Put("ready.onState", Snap(st, host));
            Put("ready.same", st.SetReady(true));
            Put("ready.off", st.SetReady(false));
            Put("ready.offState", Snap(st, host));
            st.temp[0] = st.NewPiece("chess", "c1");
            Put("ready.temp", st.SetReady(true));
            st.temp[0] = null;
            st.personalChoice = KitShared.M("id", "x");
            Put("ready.choice", st.SetReady(true));
            st.personalChoice = null; st.alive = false;
            Put("ready.dead", st.SetReady(true));
            st.alive = true; host.Phase = "BATTLE";
            Put("ready.phase", st.SetReady(true));

            var (s2, h2, _) = Make(isRecon: true, round: 4);
            s2.temp[0] = s2.NewPiece("chess", "c1");
            s2._tempDue[(int)KitShared.Num(KitShared.Get(s2.temp[0], "uid"))] = 5;
            s2.ready = true;
            Put("ready.unready", s2.SetReady(false));
            Put("ready.unreadyState", Snap(s2, h2));
        }

        // ---- 临时区结算 -----------------------------------------------------------------------------------------------
        {
            var (st, host, pool) = Make(isRecon: true, round: 4);
            var chess = st.NewPiece("chess", "c1", KitShared.M("poolCopies", 2.0));
            var it = st.NewPiece("item", "i1");
            var tok = KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", 999.0);
            var future = st.NewPiece("chess", "c3");
            st.temp[0] = chess; st.temp[1] = it; st.temp[2] = tok; st.temp[3] = future;
            var item = st.NewPiece("item", "i1");
            ((List<object>)chess["items"]).Add(item);
            st._tempDue[(int)KitShared.Num(KitShared.Get(chess, "uid"))] = 2;
            st._tempDue[(int)KitShared.Num(KitShared.Get(it, "uid"))] = 2;
            st._tempDue[(int)KitShared.Num(KitShared.Get(tok, "uid"))] = 2;
            st._tempDue[(int)KitShared.Num(KitShared.Get(future, "uid"))] = 5;
            host.log.Clear();
            st.ResolveTemp();
            Put("temp.state", Snap(st, host));
            Put("temp.given", new List<object>(pool.given));
        }

        // ---- 资金 ----------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make(isRecon: true, round: 4);
            Put("funds.add", new List<object> { st.AddFunds(2.7), st.funds });
            Put("funds.neg", new List<object> { st.AddFunds(-5), st.funds });
            Put("funds.bad", new List<object> { st.AddFunds(0), st.AddFunds(double.PositiveInfinity), st.funds });
            st.funds = 5;
            Put("funds.spend", new List<object>
            {
                st.Spend(3), st.funds, KitShared.Num(KitShared.Get(st.stats, "gold")),
                KitShared.Num(KitShared.Get(st.roundStats, "spent")),
            });
            Put("funds.spendBad", new List<object> { st.Spend(99), st.funds });
            st.stats["gold"] = 3.0;
            host.log.Clear();
            st.AfterSpend(2, "buy");
            st.AfterSpend(0, "buy");
            Put("funds.after", new List<object>(host.log)); host.log.Clear();
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerprep." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerprep." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayerprep 对拍 " + n + " 项");
    }
}
