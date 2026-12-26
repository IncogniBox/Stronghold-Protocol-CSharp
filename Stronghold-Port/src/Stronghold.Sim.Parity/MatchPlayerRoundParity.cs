// Stronghold.Sim.Parity / MatchPlayerRoundParity.cs
//
// server/match/player/round.js 的对拍（startRound / endPrep / eliminate / recompute / bondsView / battleInput）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeRoundGd : IMatchGameData
    {
        static readonly Dictionary<string, Dictionary<string, object>> BONDS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("thresholds", new List<object> { 2.0 }),
                ["b2"] = KitShared.M("thresholds", new List<object> { 1.0 }),
            };
        static readonly Dictionary<string, Dictionary<string, object>> CHESS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("baseId", "c1", "charId", "ch1", "bonds", new List<object> { "b1" },
                    "skills", new List<object> { KitShared.M("index", 1.0, "isDefault", true) }),
                ["c2"] = KitShared.M("baseId", "c2", "charId", "ch2", "bonds", new List<object> { "b1" }),
                ["c3"] = KitShared.M("baseId", "c3", "charId", "ch3", "bonds", new List<object> { "b2" },
                    "rangeGrid", new List<object> { new List<object> { 0.0, 1.0 } }),
                ["c4"] = KitShared.M("baseId", "c4", "charId", "ch4", "bonds", new List<object>()),
                ["c5"] = KitShared.M("baseId", "c5", "charId", "ch5", "bonds", new List<object> { "b1" },
                    "garrisonIds", new List<object> { "g1" }),
                ["s1"] = KitShared.M("baseId", "s1", "chessId", "s1", "charId", "chs", "bonds", new List<object>()),
                ["d1"] = KitShared.M("baseId", "d1", "isDiy", true, "bonds", new List<object>()),
            };
        static readonly Dictionary<string, Dictionary<string, object>> STANDIN =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["s1"] = KitShared.M("chessId", "s1", "baseId", "s1", "charId", "chs", "bonds", new List<object>()),
            };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["e1"] = KitShared.M("id", "e1", "itemType", "EQUIP"),
                ["a1"] = KitShared.M("id", "a1", "itemType", "MAGIC"),
            };
        static readonly Dictionary<string, Dictionary<string, object>> TOKENS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["tk"] = KitShared.M("name", "TK", "ownerRange", true),
                ["plain"] = KitShared.M("name", "P"),
            };
        static readonly Dictionary<int, List<string>> SHOP_ITEMS = new Dictionary<int, List<string>>
        {
            [1] = new List<string> { "e1" },
            [2] = new List<string>(), [3] = new List<string>(), [4] = new List<string>(),
            [5] = new List<string>(), [6] = new List<string>(),
        };
        public List<string> leftover = new List<string>();
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string> { "b1", "b2" };
        public Dictionary<string, object> Bond(string id) => id != null && BONDS.TryGetValue(id, out var b) ? b : null;
        public List<string> VisibleChess => new List<string> { "c1", "c2", "c3", "c4" };
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : null;
        public Dictionary<string, object> Garrison(string id)
            => id == "g1"
                ? KitShared.M("effectKey", "act3autochess_gar_effect_switchcharinhand[trigger]") : null;
        public Dictionary<string, object> Token(string id) => id != null && TOKENS.TryGetValue(id, out var t) ? t : null;
        public int PoolCopies(string id) => 3;
        public int TierOf(string id) => 1;
        public List<string> ShopItemsByTier(int tier) => SHOP_ITEMS.TryGetValue(tier, out var l) ? l : new List<string>();
        public Dictionary<string, object> Item(string id) => id != null && ITEMS.TryGetValue(id, out var i) ? i : null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => id != null && id.EndsWith("_b", StringComparison.Ordinal);
        public string BaseIdOf(string id)
            => id != null && (id.EndsWith("_a", StringComparison.Ordinal) || id.EndsWith("_b", StringComparison.Ordinal))
                ? id.Substring(0, id.Length - 2) : id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => chessId == "c1"
                ? new List<Dictionary<string, object>> { KitShared.M("tokenId", "tk", "count", 1.0) }
                : new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M();
        public Dictionary<string, object> StandIn(string chessId)
            => chessId != null && STANDIN.TryGetValue(chessId, out var s) ? s : null;
        public int MergeCount(string chessId) => 3;
        public string GoldenIdOf(string chessId) => null;
        public int GoldenCopies => 3;
        public int ItemMergeCount => 2;
        public bool IsUnlimitedGiftItem(string itemId) => false;
        public Dictionary<string, object> ShopSlots(int level) => KitShared.M("chess", 2.0, "item", 1.0);
        public double ChessPrice(string id) => 2;
        public double ItemPrice(string id) => 1;
        public double SellPrice(string id) => 3;
        public double RefreshPrice => 1;
        public double? UpgradeBase(int level) => 3;
        public int MaxShopLevel => 6;
        public string ModeId => "official";
        public double Income(int round) => 5;
        public List<string> LeftoverKeptBands => leftover;
        public double EquipCapacity(IEnumerable<object> items, object extra = null)
            => 2 + (items?.Count() ?? 0) + (extra != null ? 1 : 0);
    }

    sealed class FakeRoundItemPool : IItemPool
    {
        public int Need(string id) => 1;
        public double Left(string id) => 5;
        public bool CanGain(string id) => true;
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies) => 0;
    }

    sealed class FakeRoundPool : IPiecePool
    {
        public bool Has(string baseId) => true;
        public int Left(string baseId) => 99;
        public int Take(string baseId, int n = 1, bool overdraw = false) => n;
        public int Give(string baseId, int n = 1) => 0;
    }

    sealed class FakeRoundHost : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        public readonly FakeRoundItemPool itemPool = new FakeRoundItemPool();
        public MatchPool.SharedPool pool;
        public readonly Rng shopRng = Rng.Create(321);
        public int Round { get; set; } = 1;
        public string Phase { get; set; } = "PREP";
        public string RoomCode => "R1";
        public object Rules { get; set; }
        public object Behaviour { get; set; }
        public int NextUid() => ++_uid;
        public Rng ShopRng => shopRng;
        public MatchPool.SharedPool MainPool => pool;
        public IItemPool ItemPool => itemPool;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["10,4"] = "melee", ["10,5"] = "melee", ["11,7"] = "melee",
                ["11,8"] = "melee", ["11,9"] = "melee",
            };
        public void MarkPrivate(MatchPlayerState ps) => log.Add(KitShared.L("dirty"));
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
        {
            if (hook == "onIncome") ctx["income"] = 6.0;
            log.Add(KitShared.L("dispatch", hook, ctx == null ? null : KitShared.Get(ctx, "bondId")));
        }
        public void DispatchItem(MatchPlayerState ps, Dictionary<string, object> item,
            Dictionary<string, object> holder, string hook, Dictionary<string, object> ev)
            => log.Add(KitShared.L("item", hook));
        public void Toast(MatchPlayerState ps, string kind, object message) => log.Add(KitShared.L("toast", kind, message));
    }

    static void CompareMatchPlayerRound(string path)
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

        (MatchPlayerState st, FakeRoundHost host, FakeRoundGd gd) Make(List<string> leftover = null)
        {
            var gd = new FakeRoundGd { leftover = leftover ?? new List<string>() };
            var host = new FakeRoundHost { pool = new MatchPool.SharedPool(gd) };
            var st = new MatchPlayerState
            {
                m = host,
                gd = gd,
                playerId = "p1",
                seat = 0,
                alive = true,
                prepsEnded = 2,
                handSize = 10,
                tempSize = 5,
                funds = 0,
                pendingFunds = 0,
            };
            st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
            st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
            st.stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fundsGained"] = 0.0, ["gold"] = 0.0, ["merges"] = 0.0, ["itemMerges"] = 0.0,
                ["gainedChess"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["refreshes"] = 0.0,
                ["itemsEquipped"] = 0.0, ["dmgDealt"] = 0.0, ["kills"] = 0.0, ["leaks"] = 0.0,
            };
            st.roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshes"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["spent"] = 0.0,
                ["gainedChess"] = 0.0, ["arts"] = 0.0,
            };
            st.shop = KitShared.M("level", 1.0, "upgradePrice", 3.0, "slots", new List<object>(),
                "frozen", true, "freeRefreshes", 0.0);
            st.offers = new List<Dictionary<string, object>>();
            st.layers = new Dictionary<string, double>(StringComparer.Ordinal);
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal);
            st.bounties = new List<Dictionary<string, object>>();
            st.effects = new List<Dictionary<string, object>>();
            st.bondCountBonus = new Dictionary<string, double>(StringComparer.Ordinal);
            st.loadout = new Dictionary<string, object>(StringComparer.Ordinal);
            st.ops = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ch1"] = KitShared.M("potential", 5.0, "cultivate", 3.0),
            };
            st.skins = new Dictionary<string, object>(StringComparer.Ordinal) { ["ch1"] = "skinA" };
            st.standIns = new List<string>();
            st._standInSet = new HashSet<string>(StringComparer.Ordinal);
            st.deviceOverrides = new Dictionary<string, bool>(StringComparer.Ordinal) { ["dev1"] = true };
            st.tileOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
            st.diy = new Dictionary<string, object>(StringComparer.Ordinal);
            st.PoolOfHook = _ => new FakeRoundPool();
            st.MainPoolHook = () => host.pool;
            st.DiyRollEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            st.DiyPickOfHook = id => id == "d1"
                ? KitShared.M("charId", "chd", "skillIndex", 2.0, "uniEquipId", "modd") : null;
            st.ReleaseItemStockHook = it => host.log.Add(KitShared.L("release", KitShared.Get(it, "uid")));
            return (st, host, gd);
        }

        object Snap(MatchPlayerState st, FakeRoundHost host)
        {
            var snap = KitShared.M(
                "funds", st.funds, "pending", st.pendingFunds, "ready", st.ready, "preps", (double)st.prepsEnded,
                "round", new Dictionary<string, object>(st.roundStats, StringComparer.Ordinal),
                "shop", st.shop,
                "hand", st.hand.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), KitShared.Get(p, "count")))).ToList(),
                "temp", st.temp.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), KitShared.Get(p, "count")))).ToList(),
                "board", st.board.Entries.Select(e => (object)KitShared.L(e.Key,
                    KitShared.Num(KitShared.Get(e.Value, "uid")), KitShared.Get(e.Value, "id"))).ToList(),
                "due", st._tempDue.OrderBy(kv => kv.Key)
                    .Select(kv => (object)KitShared.L((double)kv.Key, (double)kv.Value)).ToList(),
                "bonds", st.bonds,
                "log", new List<object>(host.log));
            host.log.Clear();
            return snap;
        }

        Dictionary<string, object> Mk(MatchPlayerState st, string id, Dictionary<string, object> extra = null)
        {
            var p = st.NewPiece("chess", id);
            if (extra != null) foreach (var kv in extra) p[kv.Key] = kv.Value;
            return p;
        }

        // ---- startRound ----------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            st.pendingFunds = 2;
            st.shop["upgradePrice"] = 3.0;
            st.board.Set("10,4", Mk(st, "c1"));
            st.shop["slots"] = new List<object>
            {
                KitShared.M("kind", "chess", "id", "c1", "basePrice", 2.0, "frozen", true, "sold", false),
                null, null,
            };
            host.log.Clear();
            st.StartRound(2);
            Put("start.round2", Snap(st, host));
        }

        // ---- endPrep -------------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            var p = Mk(st, "c1"); st.temp[0] = p; st._tempDue[(int)KitShared.Num(KitShared.Get(p, "uid"))] = 2;
            st.shop["slots"] = new List<object>
            {
                KitShared.M("kind", "chess", "id", "c1", "basePrice", 2.0, "frozen", false, "sold", false),
            };
            st.funds = 9;
            host.log.Clear();
            st.EndPrep();
            Put("endPrep.done", Snap(st, host));

            var (sk, hk, _) = Make(new List<string> { "keep" });
            sk.bandId = "keep"; sk.funds = 7;
            hk.log.Clear();
            sk.EndPrep();
            Put("endPrep.kept", Snap(sk, hk));
        }

        // ---- eliminate -----------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            var p = Mk(st, "c1"); st.board.Set("10,4", p);
            var it = st.NewPiece("item", "e1");
            ((List<object>)p["items"]).Add(it);
            st.hand[0] = Mk(st, "c2");
            st.temp[0] = st.NewPiece("item", "e1");
            st.offers.Add(KitShared.M("tier", 1.0, "source", "x", "label", null, "slots", new List<object>()));
            host.log.Clear();
            st.Eliminate(4);
            Put("eliminate.state", Snap(st, host));
        }

        // ---- recompute -----------------------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            var a = Mk(st, "c1"); st.board.Set("10,4", a);
            var b = Mk(st, "c2"); st.board.Set("10,5", b);
            var tok = st.NewPiece("token", "plain", KitShared.M("ownerUid", KitShared.Num(KitShared.Get(a, "uid"))));
            st.board.Set("11,7", tok);
            st.hand[0] = null; st.temp[0] = Mk(st, "c4");
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("count", 0.0, "active", false, "tier", 0.0, "layers", 0.0),
            };
            host.log.Clear();
            st.Recompute();
            Put("recompute.state", Snap(st, host));
        }

        // ---- 合法性失效 / 越界召唤物 -----------------------------------------------------------------------------------
        {
            var (st, host, _) = Make();
            var owner = Mk(st, "c3"); st.board.Set("11,7", owner); owner["dir"] = "RIGHT";
            var ownTok = KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", KitShared.Num(KitShared.Get(owner, "uid")));
            st.board.Set("11,8", ownTok);
            var far = KitShared.M("uid", (double)host.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", KitShared.Num(KitShared.Get(owner, "uid")));
            st.board.Set("10,4", far);
            var evicted = Mk(st, "c1"); st.board.Set("11,9", evicted);
            st._legalityStale = true;
            host.log.Clear();
            st.Recompute();
            Put("recompute.stale", Snap(st, host));
        }

        // ---- bondsView / activatedLayers -----------------------------------------------------------------------------
        {
            var (st, _, _) = Make();
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("count", 2.0, "active", true, "tier", 1.0, "layers", 2.0),
            };
            st.pendingLayerGains = new Dictionary<string, double>(StringComparer.Ordinal) { ["b1"] = 2 };
            Put("bonds.view", st.BondsView());
            Put("bonds.activated", st.ActivatedLayersNow());
        }

        // ---- battleInput ---------------------------------------------------------------------------------------------
        {
            var (st, _, _) = Make();
            var a = Mk(st, "c1"); a["dir"] = "UP";
            ((List<object>)a["items"]).Add(st.NewPiece("item", "e1"));
            ((Dictionary<string, object>)a["meta"])["data"] = KitShared.M("foo", 1.0);
            st.board.Set("10,4", a);
            var s = Mk(st, "s1"); st.board.Set("10,5", s);
            st.standIns = new List<string> { "s1" };
            st._standInSet = new HashSet<string>(StringComparer.Ordinal) { "s1" };
            var d = Mk(st, "d1"); st.board.Set("11,7", d);
            var c = Mk(st, "c4"); st.board.Set("11,8", c);
            var tok = st.NewPiece("token", "plain", KitShared.M("ownerUid", KitShared.Num(KitShared.Get(a, "uid"))));
            st.board.Set("11,9", tok);
            st.effects = new List<Dictionary<string, object>>
            {
                KitShared.M("id", "e1", "key", "k", "iconKind", "band", "params", KitShared.M("x", 1.0),
                    "counter", 2.0, "data", KitShared.M("y", 1.0), "battle", true),
                KitShared.M("id", "e2", "battle", false),
            };
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("count", 2.0, "active", true, "tier", 1.0, "layers", 1.0),
            };
            st.pendingLayerGains = new Dictionary<string, double>(StringComparer.Ordinal) { ["b1"] = 1 };
            var carry = new Dictionary<double, object>
            {
                [KitShared.Num(KitShared.Get(a, "uid"))] = KitShared.M("sp", 3.0),
                [KitShared.Num(KitShared.Get(tok, "uid"))] = KitShared.M("sp", 1.0),
            };
            Put("battle.input", st.BattleInput("R", 1, carry));
            Put("battle.reached", KitShared.Get(st.BattleInput(reached: true), "bonds"));

            // 规程 bench：棋盘上有换人守卫 + 手牌棋子 ⇒ battleInput 带整备区。
            var (sb, _, _) = Make();
            sb.board.Set("10,4", Mk(sb, "c5"));
            var bh1 = Mk(sb, "c1"); bh1["dir"] = "LEFT";
            ((List<object>)bh1["items"]).Add(sb.NewPiece("item", "e1"));
            sb.hand[0] = bh1;
            sb.hand[1] = Mk(sb, "c2");
            Put("battle.bench", KitShared.Get(sb.BattleInput(), "bench"));
        }

        // ---- reconChainEntry：0.4 已整块删除（侦察 / 特训随模式一起退场）----------------------------------------

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerround." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerround." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayerround 对拍 " + n + " 项");
    }
}
