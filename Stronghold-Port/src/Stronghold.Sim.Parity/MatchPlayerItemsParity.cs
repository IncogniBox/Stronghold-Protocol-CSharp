// Stronghold.Sim.Parity / MatchPlayerItemsParity.cs
//
// server/match/player/items.js 的对拍（g.equip / g.art / g.destroy / destroyItem / g.unequip）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeItemsGd : IMatchGameData
    {
        static readonly Dictionary<string, Dictionary<string, object>> CHESS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("name", "C1"),
                ["c2"] = KitShared.M("name", "C2"),
                ["c3"] = KitShared.M("name", "C3"),
            };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["e1"] = KitShared.M("id", "e1", "itemType", "EQUIP"),
                ["e2"] = KitShared.M("id", "e2", "itemType", "EQUIP"),
                ["e3"] = KitShared.M("id", "e3", "itemType", "EQUIP"),
                ["e4"] = KitShared.M("id", "e4", "itemType", "EQUIP"),
                ["wide"] = KitShared.M("id", "wide", "itemType", "EQUIP",
                    "params", KitShared.M("slot_cap", 1.0)),
                ["morph"] = KitShared.M("id", "morph", "itemType", "EQUIP", "canGiveBond", true),
                ["m1"] = KitShared.M("id", "m1", "itemType", "EQUIP", "mergeable", true,
                    "upgradeNum", 2.0, "goldenId", "m1_b"),
                ["m1_b"] = KitShared.M("id", "m1_b", "itemType", "EQUIP", "isGolden", true),
                ["cons1"] = KitShared.M("id", "cons1", "itemType", "EQUIP", "kind", "consume_on_equip_test"),
                ["a1"] = KitShared.M("id", "a1", "itemType", "MAGIC",
                    "rangeGrid", new List<object>
                    {
                        new List<object> { 0.0, 0.0 }, new List<object> { 0.0, 1.0 },
                    }),
                ["a2"] = KitShared.M("id", "a2", "itemType", "MAGIC"),
            };
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => null;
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
    }

    sealed class FakeItemsItemPool : IItemPool
    {
        public readonly List<object> repaid = new List<object>();
        public Action<string, double> onRepay;
        public int Need(string id) => 1;
        public double Left(string id) => 5;
        public bool CanGain(string id) => true;
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies)
        {
            repaid.Add(KitShared.L(id, copies));
            onRepay?.Invoke(id, copies);
            return (int)copies;
        }
    }

    sealed class FakeItemsPool : IPiecePool
    {
        public bool Has(string baseId) => true;
        public int Left(string baseId) => 99;
        public int Take(string baseId, int n = 1, bool overdraw = false) => n;
        public int Give(string baseId, int n = 1) => 0;
    }

    sealed class FakeItemsHost : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        public readonly FakeItemsItemPool itemPool = new FakeItemsItemPool();
        public readonly HashSet<string> registry = new HashSet<string>(StringComparer.Ordinal);
        public Action<Dictionary<string, object>> onEquipMutate;
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public object Rules { get; set; }
        public object Behaviour { get; set; }
        public int NextUid() => ++_uid;
        public void MarkPrivate(MatchPlayerState ps) => log.Add(KitShared.L("dirty"));
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
            => log.Add(KitShared.L("dispatch", hook));
        public bool RegistryHas(string key) => registry.Contains(key);
        public void DispatchItem(MatchPlayerState ps, Dictionary<string, object> item,
            Dictionary<string, object> holder, string hook, Dictionary<string, object> ev)
        {
            log.Add(KitShared.L("item", hook,
                item == null ? null : KitShared.Get(item, "uid"),
                holder == null ? null : KitShared.Get(holder, "uid"),
                ev == null ? null : KitShared.Get(ev, "reason")));
            if (hook == "onEquip") onEquipMutate?.Invoke(ev);
        }
        public IItemPool ItemPool => itemPool;
    }

    static void CompareMatchPlayerItems(string path)
    {
        var gd = new FakeItemsGd();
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

        (MatchPlayerState st, FakeItemsHost host) Make()
        {
            var host = new FakeItemsHost();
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
                ["itemsEquipped"] = 0.0,
            };
            st.roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshes"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["spent"] = 0.0,
                ["gainedChess"] = 0.0, ["arts"] = 0.0,
            };
            st.effects = new List<Dictionary<string, object>>();
            st.layers = new Dictionary<string, double>(StringComparer.Ordinal);
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal);
            st.PoolOfHook = _ => new FakeItemsPool();
            st.RecomputeHook = () => host.log.Add(KitShared.L("recompute"));
            host.itemPool.onRepay = (id, n) => host.log.Add(KitShared.L("repay", id, n));
            st.ReleaseItemStockHook = null;
            return (st, host);
        }

        object Snap(MatchPlayerState st, FakeItemsHost host)
        {
            object Items(Dictionary<string, object> p) => (KitShared.Get(p, "items") as List<object> ?? new List<object>())
                .Select(it => (object)KitShared.Num(KitShared.Get(it as Dictionary<string, object>, "uid"))).ToList();
            var snap = KitShared.M(
                "hand", st.hand.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), Items(p)))).ToList(),
                "temp", st.temp.Select(p => (object)(p == null ? null : KitShared.L(
                    KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"), Items(p)))).ToList(),
                "board", st.board.Entries.Select(e => (object)KitShared.L(e.Key,
                    KitShared.Num(KitShared.Get(e.Value, "uid")), KitShared.Get(e.Value, "id"), Items(e.Value))).ToList(),
                "equipped", KitShared.Num(KitShared.Get(st.stats, "itemsEquipped")),
                "arts", KitShared.Num(KitShared.Get(st.roundStats, "arts")),
                "log", new List<object>(host.log));
            host.log.Clear();
            return snap;
        }

        Dictionary<string, object> Chess(MatchPlayerState st, string id = "c1") => st.NewPiece("chess", id);
        Dictionary<string, object> Item(MatchPlayerState st, string id) => st.NewPiece("item", id);
        double U(Dictionary<string, object> p) => KitShared.Num(KitShared.Get(p, "uid"));

        // ---- 装备：基本 / 第三件顶替 / 指定顶替 -----------------------------------------------------------------------
        {
            var (st, host) = Make();
            var t1 = Chess(st); st.hand[0] = t1;
            var e1 = Item(st, "e1"); st.hand[1] = e1;
            Put("equip.first", st.Equip(U(e1), U(t1)));
            Put("equip.firstState", Snap(st, host));
            var e2 = Item(st, "e2"); st.hand[1] = e2;
            Put("equip.second", st.Equip(U(e2), U(t1)));
            Put("equip.secondState", Snap(st, host));
            var e3 = Item(st, "e3"); st.hand[1] = e3;
            Put("equip.third", st.Equip(U(e3), U(t1)));
            Put("equip.thirdState", Snap(st, host));
            Put("equip.badReplace", st.Equip(U(Item(st, "e4")), U(t1), 999));
            var e4 = Item(st, "e4"); st.hand[1] = e4;
            Put("equip.replaceUid", st.Equip(U(e4), U(t1), U(e2)));
            Put("equip.replaceState", Snap(st, host));
        }

        // ---- 装备：拒绝分支 -------------------------------------------------------------------------------------------
        {
            var (st, host) = Make();
            var t1 = Chess(st); st.hand[0] = t1;
            var e1 = Item(st, "e1"); st.hand[1] = e1;
            Put("equip.missingItem", st.Equip(999, U(t1)));
            var axisArt = Item(st, "a1"); st.hand[3] = axisArt;
            Put("equip.notEquip", st.Equip(U(axisArt), U(t1)));
            Put("equip.badTarget", st.Equip(U(e1), 999));
            Put("equip.itemTarget", st.Equip(U(e1), U(Item(st, "e2"))));
        }

        // ---- 装备：格位上限（slot_cap）--------------------------------------------------------------------------------
        {
            var (st, host) = Make();
            var t1 = Chess(st); st.hand[0] = t1;
            foreach (var id in new[] { "e1", "e2", "wide", "e3" })
            {
                var it = Item(st, id); st.hand[1] = it;
                Put("capacity." + id, st.Equip(U(it), U(t1)));
            }
            Put("capacity.state", Snap(st, host));
        }

        // ---- 装备：合成（同名普通件已成对）----------------------------------------------------------------------------
        {
            var (st, host) = Make();
            var t1 = Chess(st); st.hand[0] = t1;
            var m1 = Item(st, "m1"); st.hand[1] = m1;
            st.Equip(U(m1), U(t1));
            var m2 = Item(st, "m1"); st.hand[1] = m2;
            host.log.Clear();
            Put("equip.merge", st.Equip(U(m2), U(t1)));
            Put("equip.mergeState", Snap(st, host));
        }

        // ---- 消耗型装备 ----------------------------------------------------------------------------------------------
        {
            var (st, host) = Make();
            host.registry.Add("item:cons1");
            var t1 = Chess(st); st.hand[0] = t1;
            foreach (var id in new[] { "e1", "e2" })
            {
                var it = Item(st, id); st.hand[1] = it; st.Equip(U(it), U(t1));
            }
            var cons = Item(st, "cons1"); st.hand[1] = cons;
            host.log.Clear();
            Put("consume.ok", st.Equip(U(cons), U(t1)));
            Put("consume.state", Snap(st, host));

            var (sr, hr) = Make();
            hr.registry.Add("item:cons1");
            var tr = Chess(sr); sr.hand[0] = tr;
            foreach (var id in new[] { "e1", "e2" })
            {
                var it = Item(sr, id); sr.hand[1] = it; sr.Equip(U(it), U(tr));
            }
            var cr = Item(sr, "cons1"); sr.hand[1] = cr;
            hr.onEquipMutate = ev => ev["error"] = "BAD_TARGET";
            hr.log.Clear();
            Put("consume.refuse", sr.Equip(U(cr), U(tr)));
            Put("consume.refuseState", Snap(sr, hr));

            var (sk, hk) = Make();
            hk.registry.Add("item:cons1");
            var tk = Chess(sk); sk.hand[0] = tk;
            foreach (var id in new[] { "e1", "e2" })
            {
                var it = Item(sk, id); sk.hand[1] = it; sk.Equip(U(it), U(tk));
            }
            var ck = Item(sk, "cons1"); sk.hand[1] = ck;
            hk.onEquipMutate = ev => ev["keep"] = true;
            hk.log.Clear();
            Put("consume.keep", sk.Equip(U(ck), U(tk)));
            Put("consume.keepState", Snap(sk, hk));

            var (sn, _) = Make();
            var tn = Chess(sn); sn.hand[0] = tn;
            var cn = Item(sn, "cons1"); sn.hand[1] = cn;
            Put("consume.noEffect", sn.Equip(U(cn), U(tn)));
        }

        // ---- 变形同构体（plus 档）-------------------------------------------------------------------------------------
        {
            var (st, host) = Make();
            host.Rules = KitShared.M("morphPairing", "plus");
            var t1 = Chess(st); st.hand[0] = t1;
            Put("plus.policy", KitShared.M("occupies", st.SlotPolicy().Occupies(gd.Item("morph"))));
            foreach (var id in new[] { "e1", "e2" })
            {
                var it = Item(st, id); st.hand[1] = it; st.Equip(U(it), U(t1));
            }
            var mo = Item(st, "morph"); st.hand[1] = mo;
            Put("plus.morph", st.Equip(U(mo), U(t1)));
            Put("plus.state", Snap(st, host));
            var mo2 = Item(st, "morph"); st.hand[1] = mo2;
            Put("plus.secondMorph", st.Equip(U(mo2), U(t1)));
            var e3 = Item(st, "e3"); st.hand[1] = e3;
            Put("plus.replaceMorph", st.Equip(U(e3), U(t1), U(mo)));
            Put("plus.third", st.Equip(U(e3), U(t1)));
            Put("plus.thirdState", Snap(st, host));
        }

        // ---- 法术 ----------------------------------------------------------------------------------------------------
        {
            var (st, host) = Make();
            host.registry.Add("item:a1");
            var a1 = Item(st, "a1"); st.hand[0] = a1;
            st.board.Set("10,5", Chess(st, "c1"));
            st.board.Set("9,5", Chess(st, "c2"));
            st.board.Set("11,5", Chess(st, "c3"));
            Put("art.up", st.UseArt(U(a1), 10, 5, "UP"));
            Put("art.state", Snap(st, host));

            var (s2, h2) = Make();
            h2.registry.Add("item:a1");
            var a2 = Item(s2, "a1"); s2.hand[0] = a2;
            Put("art.badDir", s2.UseArt(U(a2), 10, 5, "SIDE"));
            Put("art.outOfField", s2.UseArt(U(a2), 13, 5, "UP"));
            s2.roundStats["arts"] = 2.0;
            Put("art.limit", s2.UseArt(U(a2), 10, 5, "UP"));
            var e = Item(s2, "e1"); s2.hand[1] = e;
            Put("art.notArt", s2.UseArt(U(e), 10, 5, "UP"));
            var a3 = Item(s2, "a2"); s2.hand[2] = a3;
            s2.roundStats["arts"] = 0.0;
            Put("art.noEffect", s2.UseArt(U(a3), 10, 5, "UP"));
        }

        // ---- 销毁 / 内容层销毁 ---------------------------------------------------------------------------------------
        {
            var (st, host) = Make();
            var it = Item(st, "e1"); st.hand[0] = it;
            Put("destroy.hand", st.Destroy(U(it)));
            Put("destroy.handState", Snap(st, host));
            Put("destroy.missing", st.Destroy(999));
            var ch = Chess(st); st.hand[0] = ch;
            Put("destroy.chess", st.Destroy(U(ch)));
            var eq = Item(st, "e2"); st.hand[1] = eq; st.Equip(U(eq), U(ch));
            host.log.Clear();
            Put("destroy.equipped", st.Destroy(U(eq)));
            Put("destroy.equippedState", Snap(st, host));
        }

        // ---- 拆卸 ----------------------------------------------------------------------------------------------------
        {
            var (st, host) = Make();
            var t1 = Chess(st); st.hand[0] = t1;
            var it = Item(st, "e1"); st.hand[1] = it; st.Equip(U(it), U(t1));
            Put("unequip.locked", st.Unequip(U(it)));
            host.Rules = KitShared.M("unequip", "allow");
            host.log.Clear();
            Put("unequip.ok", st.Unequip(U(it)));
            Put("unequip.state", Snap(st, host));
            Put("unequip.notEquipped", st.Unequip(U(it)));

            var (sp, _) = Make();
            var tp = Chess(sp); sp.hand[0] = tp;
            var ip = Item(sp, "e1"); sp.hand[1] = ip; sp.Equip(U(ip), U(tp));
            sp.effects = new List<Dictionary<string, object>> { KitShared.M("unequip", true) };
            Put("unequip.player", sp.Unequip(U(ip)));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayeritems." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayeritems." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayeritems 对拍 " + n + " 项");
    }
}
