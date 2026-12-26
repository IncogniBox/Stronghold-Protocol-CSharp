// Stronghold.Sim.Parity / MatchPlayerAcquireParity.cs
//
// server/match/player/acquire.js 的装备侧切片对拍（副本计数 / 装备合成 / 获得 / 库存不足）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeAcquireGd : IMatchGameData
    {
        static readonly Dictionary<string, Dictionary<string, object>> CHESS = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["c1"] = KitShared.M("chessId", "c1", "baseId", "c1", "name", "C1"),
            ["c1_b"] = KitShared.M("chessId", "c1_b", "baseId", "c1", "isGolden", true, "name", "C1B"),
            ["c2"] = KitShared.M("chessId", "c2", "baseId", "c2", "name", "C2"),
        };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["i1"] = KitShared.M("itemType", "EQUIP", "mergeable", true, "upgradeNum", 2.0, "goldenId", "i1_b"),
            ["i1_b"] = KitShared.M("isGolden", true, "itemType", "EQUIP"),
            ["i2"] = KitShared.M("itemType", "EQUIP", "mergeable", true, "upgradeNum", 3.0, "upgradeChessId", "i2_b"),
            ["i2_b"] = KitShared.M("isGolden", true, "itemType", "EQUIP"),
            ["i3"] = KitShared.M("itemType", "EQUIP", "mergeable", false),
            ["i4"] = KitShared.M("itemType", "EQUIP", "mergeable", true, "upgradeNum", 999.0, "goldenId", "i1_b"),
        };
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => _base.Bond(id);
        public List<string> VisibleChess => _base.VisibleChess;
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : null;
        public int PoolCopies(string id) => _base.PoolCopies(id);
        public int TierOf(string id) => _base.TierOf(id);
        public List<string> ShopItemsByTier(int tier) => _base.ShopItemsByTier(tier);
        public Dictionary<string, object> Item(string id) => id != null && ITEMS.TryGetValue(id, out var i) ? i : null;
        public int? ItemPoolCopies(string id) => _base.ItemPoolCopies(id);
        public bool IsGolden(string id) => _base.IsGolden(id);
        public string BaseIdOf(string id) => _base.BaseIdOf(id);
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M();
        public Dictionary<string, object> StandIn(string chessId) => null;
        public int MergeCount(string chessId) => 3;
        public string GoldenIdOf(string chessId) => chessId == "c1" ? "c1_b" : null;
        public int GoldenCopies => 3;
        public int ItemMergeCount => 2;
        public bool IsUnlimitedGiftItem(string itemId) => itemId == "i3";
        public Dictionary<string, object> RewardOffer()
            => KitShared.M("count", 2.0, "tierOffset", 1.0, "maxTier", 6.0, "price", 0.0);
    }

    sealed class FakeAcquirePool : IItemPool
    {
        public double left = 5;
        public bool can = true;
        public readonly List<object> owed = new List<object>();
        public int Need(string id) => 1;
        public double Left(string id) => left;
        public bool CanGain(string id) => can;
        public int Owe(string id, double copies) { owed.Add(KitShared.L(id, copies)); return (int)copies; }
        public int Repay(string id, double copies) => 0;
    }

    sealed class FakeAcquireHost : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        public readonly FakeAcquirePool pool = new FakeAcquirePool();
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public int NextUid() => ++_uid;
        public void Toast(MatchPlayerState ps, string kind, object message) => log.Add(KitShared.L("toast", kind, message));
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
            => log.Add(KitShared.L("dispatch", hook, KitShared.Get(ctx, "kind"), KitShared.Get(ctx, "itemId")));
        public IItemPool ItemPool => pool;
    }

    static void CompareMatchPlayerAcquire(string path)
    {
        var gd = new FakeAcquireGd();
        var host = new FakeAcquireHost();
        var st = new MatchPlayerState { m = host, gd = gd, playerId = "p1", name = "P1", prepsEnded = 2, ready = false };
        st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
        st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
        st.stats = new Dictionary<string, object>(StringComparer.Ordinal) { ["itemMerges"] = 0.0 };
        st.RecomputeHook = () => host.log.Add(KitShared.L("recompute"));

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        object Snap() => KitShared.M(
            "hand", st.hand.Select(p => (object)(p == null ? (object)null : KitShared.L(KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id")))).ToList(),
            "temp", st.temp.Select(p => (object)(p == null ? (object)null : KitShared.L(KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id")))).ToList(),
            "merges", st.stats["itemMerges"],
            "log", new List<object>(host.log),
            "owed", new List<object>(host.pool.owed));

        // 副本计数
        Put("countCopies", KitShared.L((double)st.CountCopies("c1")));
        st.Stow(st.NewPiece("chess", "c1"));
        st.Stow(st.NewPiece("chess", "c1"));
        st.Stow(st.NewPiece("chess", "c1_b"));
        Put("countCopies2", KitShared.L((double)st.CountCopies("c1"), st.CompletesChessMerge("c1"),
            st.CompletesChessMerge("c1_b"), st.CompletesChessMerge("nope")));

        // 可合成性
        Put("mergeable", new[] { "i1", "i1_b", "i3", "i4", "nope" }.Select(id => (object)st.ItemMergeable(id)).ToList());

        // 获得装备
        var a1 = st.AcquireItem("i1");
        Put("acquire.i1", a1);
        Put("acquire.again", st.AcquireItem("i1"));
        Put("afterAuto", Snap());
        Put("acquire.missing", st.AcquireItem("nope"));
        host.pool.can = false;
        Put("acquire.refused", st.AcquireItem("i1"));
        Put("afterRefused", Snap());
        host.pool.can = true;

        host.pool.left = 0;
        var disp = st.AcquireItem("i2", displayed: true);
        Put("acquire.displayed", disp == null ? null : KitShared.L(KitShared.Num(KitShared.Get(disp, "uid")), KitShared.Get(disp, "id")));
        Put("afterDisplayed", Snap());
        host.pool.left = 5;

        Put("acquire.defer", st.AcquireItem("i2", deferMerge: true));
        Put("afterDefer", Snap());

        // 直接合成
        st.temp[0] = st.NewPiece("item", "i2");
        st.temp[1] = st.NewPiece("item", "i2");
        Put("completes", KitShared.L(st.CompletesItemMerge("i2"), st.CompletesItemMerge("i1")));
        st.Stow(st.NewPiece("item", "i2"));
        st.CheckItemMerges();
        Put("checkMerges", true);
        Put("afterCheck", Snap());

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayeracquire." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayeracquire." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayeracquire 对拍 " + n + " 项");
    }
}
