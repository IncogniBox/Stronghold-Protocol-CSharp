// Stronghold.Sim.Parity / MatchPlayerPiecesParity.cs
//
// server/match/player/pieces.js 的对拍（新棋子 / 定位 / 装填 / 临时区 / 计数 / 副本 / 召唤物堆叠）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeMatchHost : IMatchHost
    {
        int _uid;
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public int NextUid() => ++_uid;
        public int Uid => _uid;
    }

    sealed class FakeGivePool : IPiecePool
    {
        public readonly List<object> given = new List<object>();
        public int Give(string baseId, int n) { given.Add(KitShared.L(baseId, (double)n)); return n; }
        public int Take(string baseId, int n = 1, bool overdraw = false) => 0;
        public int Left(string baseId) => 99;
        public bool Has(string baseId) => true;
    }

    sealed class FakePlayerGd : IMatchGameData
    {
        static readonly Dictionary<string, Dictionary<string, object>> CHESS = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["c1"] = KitShared.M("name", "C1"), ["c2"] = KitShared.M("name", "C2"),
            ["c5"] = KitShared.M("name", "C5"),
        };
        static readonly Dictionary<string, List<Dictionary<string, object>>> PLACEABLE = new Dictionary<string, List<Dictionary<string, object>>>(StringComparer.Ordinal)
        {
            ["c5"] = new List<Dictionary<string, object>>
            {
                KitShared.M("tokenId", "tk", "count", 2.0),
                KitShared.M("tokenId", "tk2", "count", 1.0),
            },
        };
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => _base.Bond(id);
        public List<string> VisibleChess => _base.VisibleChess;
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : _base.Chess(id);
        public int PoolCopies(string id) => _base.PoolCopies(id);
        public int TierOf(string id) => _base.TierOf(id);
        public List<string> ShopItemsByTier(int tier) => _base.ShopItemsByTier(tier);
        public Dictionary<string, object> Item(string id) => _base.Item(id);
        public int? ItemPoolCopies(string id) => _base.ItemPoolCopies(id);
        public bool IsGolden(string id) => _base.IsGolden(id);
        public string BaseIdOf(string id) => _base.BaseIdOf(id);
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => chessId != null && PLACEABLE.TryGetValue(chessId, out var l) ? l : new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M("chess", CHESS, "backups", new Dictionary<string, object>());
        public Dictionary<string, object> StandIn(string chessId) => null;
    }

    static void CompareMatchPlayerPieces(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;

        var host = new FakeMatchHost();
        var gd = new FakePlayerGd();
        var pool = new FakeGivePool();
        var st = new MatchPlayerState
        {
            m = host,
            gd = gd,
            prepsEnded = 2,
            ready = false,
            handSize = 10,
            tempSize = 5,
        };
        st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
        st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
        st.PoolOfHook = _ => new MatchPool.SharedPool(gd);   // 占位：returnCopies 走 FakeGivePool

        object Snap() => KitShared.M(
            "hand", st.hand.Select(p => (object)(p == null ? (object)null : KitShared.Num(KitShared.Get(p, "uid")))).ToList(),
            "temp", st.temp.Select(p => (object)(p == null ? (object)null : KitShared.Num(KitShared.Get(p, "uid")))).ToList(),
            "board", st.board.Entries.Select(e => (object)KitShared.L(e.Key,
                KitShared.Num(KitShared.Get(e.Value, "uid")), KitShared.Get(e.Value, "dir"))).ToList(),
            "due", st._tempDue.OrderBy(kv => kv.Key).Select(kv => (object)KitShared.L((double)kv.Key, (double)kv.Value)).ToList(),
            "counts", st.hand.Concat(st.temp).Where(p => p != null)
                .Select(p => (object)KitShared.L(KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "count"))).ToList());

        var c1 = st.NewPiece("chess", "c1");
        var c2 = st.NewPiece("chess", "c2");
        var tk = st.NewPiece("token", "tk", KitShared.M("count", 3.0, "ownerUid", KitShared.Num(KitShared.Get(c1, "uid"))));
        Put("new.chess", c1);
        Put("new.token", tk);

        Put("stow.first", new List<object> { st.Stow(c1), st.Stow(c2), st.Stow(tk) });
        Put("stow.prefer", st.Stow(st.NewPiece("token", "tk"), preferIdx: 0));
        Put("stow.preferTaken", st.Stow(st.NewPiece("token", "tk"), preferIdx: 0));
        while (st.hand.Any(p => p == null)) st.Stow(st.NewPiece("chess", "c2"));
        Put("stow.full", new List<object>
        {
            st.Stow(st.NewPiece("chess", "c1")),
            st.Stow(st.NewPiece("chess", "c1"), allowTemp: false),
        });
        Put("afterStow", Snap());

        // find
        var handPiece = st.hand.First(p => p != null && Equals(KitShared.Get(p, "kind"), "chess"));
        var tempPiece = st.temp.First(p => p != null);
        var equipped = st.NewPiece("item", "c1");
        ((List<object>)st.hand.First(p => ReferenceEquals(p, handPiece))["items"]).Add(equipped);
        var boardPiece = st.NewPiece("chess", "c1");
        st.board.Set("10,4", boardPiece);
        var equipped2 = st.NewPiece("item", "c1");
        ((List<object>)boardPiece["items"]).Add(equipped2);

        object Brief(Dictionary<string, object> loc)
        {
            if (loc == null) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["area"] = KitShared.Get(loc, "area"),
                ["idx"] = KitShared.Get(loc, "idx"),
                ["key"] = KitShared.Get(loc, "key"),
            };
            var holder = KitShared.Get(loc, "holder") as Dictionary<string, object>;
            outp["holder"] = holder == null ? null : (object)KitShared.Num(KitShared.Get(holder, "uid"));
            return outp;
        }
        Put("find.hand", Brief(st.Find(KitShared.Num(KitShared.Get(handPiece, "uid")))));
        Put("find.equipped", Brief(st.Find(KitShared.Num(KitShared.Get(equipped, "uid")))));
        Put("find.temp", Brief(st.Find(KitShared.Num(KitShared.Get(tempPiece, "uid")))));
        Put("find.board", Brief(st.Find(KitShared.Num(KitShared.Get(boardPiece, "uid")))));
        Put("find.boardEquipped", Brief(st.Find(KitShared.Num(KitShared.Get(equipped2, "uid")))));
        Put("find.missing", Brief(st.Find(99999)));
        Put("find.float", Brief(st.Find(1.5)));

        Put("allChess", st.AllChess().Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList());
        Put("chessLocations", st.ChessLocations().Select(l => (object)KitShared.L(
            KitShared.Get(l, "area"), KitShared.Get(l, "idx"), KitShared.Get(l, "key"),
            KitShared.Num(KitShared.Get(KitShared.Get(l, "piece"), "uid")))).ToList());

        // detach / tempPieces / fill
        var firstTemp = st.temp.First(p => p != null);
        Put("tempPieces", st.TempPieces().Select(p => (object)KitShared.Num(KitShared.Get(p, "uid"))).ToList());
        st.hand[0] = null;
        st.hand[1] = null;
        Put("fillCount", (double)st.FillHandFromTemp());
        Put("afterFill", Snap());

        // 每回合计数
        var pc = st.hand.First(p => p != null);
        Put("roundCount0", new List<object>
        {
            st.PieceRoundCount(pc, "refresh"), st.BumpPieceRoundCount(pc, "refresh"),
            st.BumpPieceRoundCount(pc, "refresh", 2),
        });
        Put("roundCount1", st.PieceRoundCount(pc, "refresh"));
        host.Round = 4;
        Put("roundCount2", new List<object>
        {
            st.PieceRoundCount(pc, "refresh"), st.BumpPieceRoundCount(pc, "refresh"),
        });
        Put("roundCountBad", new List<object>
        {
            st.BumpPieceRoundCount(null, "x"), st.BumpPieceRoundCount(pc, null),
            st.BumpPieceRoundCount(pc, "x", double.NaN),
        });

        // returnCopies：用假池（记录 give）
        var owned = st.hand.First(p => p != null && Equals(KitShared.Get(p, "kind"), "chess"));
        owned["poolCopies"] = 3.0;
        st.PoolOfHook = _ => pool;
        st.ReturnCopies(owned);
        Put("returnCopies", KitShared.M("poolCopies", owned["poolCopies"], "given", new List<object>(pool.given)));
        st.ReturnCopies(null);
        st.ReturnCopies(KitShared.M("kind", "token", "id", "tk", "poolCopies", 2.0));

        // 召唤物
        var owner = boardPiece;
        st.board.Set("9,2", KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
            "count", 2.0, "ownerUid", KitShared.Num(KitShared.Get(owner, "uid"))));
        st.hand[0] = KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
            "count", 1.0, "ownerUid", KitShared.Num(KitShared.Get(owner, "uid")));
        Put("tokenCount", st.TokenCountOf(KitShared.Num(KitShared.Get(owner, "uid")), "tk"));
        Put("tokenCountOther", st.TokenCountOf(999, "tk"));
        Put("tokensBeforeRemove", Snap());
        st.RemoveTokensOf(KitShared.Num(KitShared.Get(owner, "uid")));
        Put("afterRemoveTokens", Snap());

        var owner2 = KitShared.M("uid", (double)host.NextUid(), "kind", "chess", "id", "c5");
        st.board.Set("11,7", owner2);
        st.board.Set("10,7", KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
            "count", 1.0, "ownerUid", KitShared.Num(KitShared.Get(owner2, "uid"))));
        st.board.Set("10,8", KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk2",
            "count", 2.0, "ownerUid", KitShared.Num(KitShared.Get(owner2, "uid"))));
        // 0.4.1 删除了 _liftTokensOf：移走召唤物统一走 removeTokensOf
        st.RemoveTokensOf(KitShared.Num(KitShared.Get(owner2, "uid")));
        Put("afterRemoveOwner2", Snap());

        st.GrantTokensFor(owner2);
        Put("afterGrant", Snap());
        st.GrantTokensFor(KitShared.M("uid", 999.0, "kind", "token", "id", "x"));
        Put("grantChessOnly", null);

        st.ReconcileTokensFor(owner2);
        Put("afterReconcile", Snap());

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerpieces." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerpieces." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayerpieces 对拍 " + n + " 项");
    }
}
