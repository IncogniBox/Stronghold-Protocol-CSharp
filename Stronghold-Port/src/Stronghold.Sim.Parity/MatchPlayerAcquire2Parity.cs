// Stronghold.Sim.Parity / MatchPlayerAcquire2Parity.cs
//
// server/match/player/acquire.js 棋子侧：获得 / 合成（落格）/ 晋升 / 变形 / 报价。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeQtyPool : IPiecePool
    {
        public int left = 20;
        public bool Has(string baseId) => true;
        public int Left(string baseId) => left;
        public int Take(string baseId, int n = 1, bool overdraw = false) => Math.Min(left, n);
        public int Give(string baseId, int n = 1) => n;
    }

    sealed class FakeAcquire2Host : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public readonly Rng shopRng = Rng.Create(1);
        public int NextUid() => ++_uid;
        public void MarkPrivate(MatchPlayerState ps) { }
        public void Toast(MatchPlayerState ps, string kind, object message) => log.Add(KitShared.L("toast", kind, message));
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
            => log.Add(KitShared.L("dispatch", hook, KitShared.Get(ctx, "kind"), KitShared.Get(ctx, "area")));
        public string DeployFieldOf(MatchPlayerState ps) => "normal";
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => new Dictionary<string, string>(StringComparer.Ordinal) { ["10,4"] = "melee", ["10,5"] = "melee" };
    }

    static void CompareMatchPlayerAcquire2(string path)
    {
        var gd = new FakeAcquireGd();
        var host = new FakeAcquire2Host();
        var qty = new FakeQtyPool();
        var st = new MatchPlayerState { m = host, gd = gd, playerId = "p1", name = "P1", prepsEnded = 2, ready = false };
        st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
        st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
        st.stats = new Dictionary<string, object>(StringComparer.Ordinal) { ["itemMerges"] = 0.0, ["merges"] = 0.0 };
        st.roundStats = new Dictionary<string, object>(StringComparer.Ordinal) { ["gainedChess"] = 0.0 };
        st.shop = KitShared.M("level", 1.0);
        st.PoolOfHook = _ => qty;
        st.LegalHook = (p, r, c) => true;
        st.RecomputeHook = () => host.log.Add(KitShared.L("recompute"));
        st.RollMainPoolHook = opts => "c2";
        st.DiyStockEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
        st.TickerForHook = (kind, args, extra) => host.log.Add(KitShared.L("ticker", kind, new List<object>(args)));
        st.BotEmoteOnMergeHook = (ps, info) => { };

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
        object Snap() => KitShared.M(
            "hand", st.hand.Select(p => (object)(p == null ? (object)null : KitShared.L(KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id")))).ToList(),
            "temp", st.temp.Select(p => (object)(p == null ? (object)null : KitShared.L(KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id")))).ToList(),
            "board", st.board.Entries.Select(e => (object)KitShared.L(e.Key,
                KitShared.Num(KitShared.Get(e.Value, "uid")), KitShared.Get(e.Value, "id"), KitShared.Get(e.Value, "dir"))).ToList(),
            "offers", st.offers.Cast<object>().ToList(),
            "merges", st.stats["merges"],
            "log", new List<object>(host.log));

        object Brief(Dictionary<string, object> p) => p == null ? null
            : KitShared.L(KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"));

        Put("acq.1", st.AcquireChess("c1"));
        Put("acq.2", st.AcquireChess("c1"));
        Put("acq.bad", st.AcquireChess("nope"));
        Put("acq.diySlot", st.AcquireChess("slot1"));
        Put("state.1", Snap());

        host.log.Clear();
        Put("acq.3", st.AcquireChess("c1"));
        Put("state.2", Snap());

        // 棋盘副本合成：精英落到被消耗副本的格子
        st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
        st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
        st.board.Clear();
        st.offers.Clear();
        host.log.Clear();
        var b1 = st.NewPiece("chess", "c1");
        b1["dir"] = "UP";
        var b2 = st.NewPiece("chess", "c1");
        st.board.Set("10,4", b1);
        st.board.Set("10,5", b2);
        Put("acq.boardMerge", Brief(st.AcquireChess("c1")));
        Put("state.3", Snap());

        // 晋升
        st.board.Clear();
        st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
        st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
        st.offers.Clear();
        host.log.Clear();
        var p1 = st.NewPiece("chess", "c1");
        st.Stow(p1);
        Put("promote", KitShared.L(st.Promote(p1), KitShared.Get(p1, "id"), KitShared.Get(p1, "poolCopies")));
        Put("promote.golden", st.Promote(p1));
        Put("promote.null", st.Promote(null));
        Put("state.4", Snap());

        // 变形
        st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
        st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
        st.board.Clear();
        st.offers.Clear();
        host.log.Clear();
        var t1 = st.NewPiece("chess", "c1");
        ((List<object>)t1["items"]).Add(st.NewPiece("item", "i1"));
        st.Stow(t1);
        Put("transform", Brief(st.TransformChess(t1, "c2")));
        Put("transform.bad", Brief(st.TransformChess(t1, "nope")));
        Put("state.5", Snap());

        // 报价
        st.offers.Clear();
        host.log.Clear();
        Put("offer.reward", st.PushRewardOffer("merge"));
        Put("offer.rewardIds", st.PushRewardOffer("merge", null, new List<string> { "c1", "c1", "nope" }, null));
        Put("offer.item", st.PushItemOffer(new List<string> { "i1", "i2", "i1", "nope" }, "effect", null, "L"));
        Put("offer.itemEmpty", st.PushItemOffer(new List<string>()));
        Put("state.6", Snap());

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayeracquire2." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayeracquire2." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayeracquire2 对拍 " + n + " 项");
    }
}
