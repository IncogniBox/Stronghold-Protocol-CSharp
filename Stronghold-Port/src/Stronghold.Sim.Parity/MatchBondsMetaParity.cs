// Stronghold.Sim.Parity / MatchBondsMetaParity.cs
//
// server/match/bondsMeta.js 的对拍（pieceBonds / computeBonds / offBondCounts / bondList / bondsWithGains / 快照）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeBondsGd : IMatchGameData
    {
        public static readonly Dictionary<string, Dictionary<string, object>> BONDS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["bBoard"] = KitShared.M("isCore", true, "thresholds", new List<object> { 2.0, 4.0 }),
                ["bDeck"] = KitShared.M("countMode", "BOARD_AND_DECK", "thresholds", new List<object> { 1.0, 2.0 }),
                ["bGolden"] = KitShared.M("countMode", "BOARD_ALL_CHESS", "thresholds", new List<object> { 1.0 }),
                ["bGoldTpl"] = KitShared.M("thresholdTemplate", "count_threshold_upward_golden",
                    "thresholds", new List<object> { 1.0 }),
                ["maniShip"] = KitShared.M("isCore", true, "thresholds", new List<object> { 1.0 }),
                ["deputShip"] = KitShared.M("thresholds", new List<object> { 1.0, 2.0 }),
                ["soloShip"] = KitShared.M("thresholdTemplate", "count_threshold_downward",
                    "thresholds", new List<object> { 1.0 }, "maxCount", 2.0),
                ["traitBond"] = KitShared.M("thresholds", new List<object> { 1.0 }),
                ["morphBond"] = KitShared.M("thresholds", new List<object> { 1.0 }),
                ["inactiveB"] = KitShared.M("thresholds", new List<object> { 1.0 }),
            };
        public static readonly List<string> BOND_IDS = new List<string>
        {
            "bBoard", "bDeck", "bGolden", "bGoldTpl", "maniShip", "deputShip", "soloShip", "traitBond", "morphBond", "inactiveB",
        };
        static readonly Dictionary<string, Dictionary<string, object>> CHESS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("bonds", new List<object> { "bBoard", "bDeck", "soloShip" }),
                ["c1_b"] = KitShared.M("isGolden", true, "bonds", new List<object> { "bBoard" }),
                ["c2"] = KitShared.M("bonds", new List<object> { "bDeck", "bBoard" }),
                ["c3"] = KitShared.M("bonds", new List<object> { "deputShip" },
                    "trait", KitShared.M("grantsBonds", new List<object> { "traitBond" })),
                ["c4"] = KitShared.M("bonds", new List<object> { "inactiveB" }),
                ["c5"] = KitShared.M("bonds", new List<object> { "maniShip", "bBoard" }),
                ["c6"] = KitShared.M("bonds", new List<object>()),
            };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["ic"] = KitShared.M("canGiveBond", true),
                ["ig"] = KitShared.M("giveBondId", "morphBond"),
            };
        readonly FakePoolGd _base = new FakePoolGd();
        public HashSet<string> inactive = new HashSet<string>(StringComparer.Ordinal) { "inactiveB" };

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => inactive;
        public List<string> BondIds => BOND_IDS;
        public Dictionary<string, object> Bond(string id) => id != null && BONDS.TryGetValue(id, out var b) ? b : null;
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
        public string MorphPairing => "official";
    }

    sealed class FakeBondsHost : IMatchHost
    {
        int _uid;
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public object Rules { get; set; }
        public int NextUid() => ++_uid;
    }

    static void CompareMatchBondsMeta(string path)
    {
        var gd = new FakeBondsGd();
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

        Dictionary<string, object> Piece(double uid, string id, params string[] items)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["uid"] = uid, ["kind"] = "chess", ["id"] = id,
                ["items"] = items.Select(x => (object)KitShared.M("id", x)).ToList(),
            };

        (MatchPlayerState st, FakeBondsHost host) Make()
        {
            var host = new FakeBondsHost();
            var st = new MatchPlayerState { m = host, gd = gd };
            st.hand = new List<Dictionary<string, object>>();
            st.layers = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["bBoard"] = 3, ["bDeck"] = 1, ["maniShip"] = 2,
            };
            st.bondCountBonus = new Dictionary<string, double>(StringComparer.Ordinal) { ["deputShip"] = 1 };
            st.board.Set("10,1", Piece(1, "c1"));
            st.board.Set("10,2", Piece(2, "c1_b"));
            st.board.Set("10,3", Piece(3, "c2"));
            st.board.Set("10,4", Piece(4, "c3"));
            st.board.Set("10,5", Piece(5, "c4"));
            st.board.Set("11,1", Piece(6, "c5"));
            st.hand = new List<Dictionary<string, object>> { Piece(7, "c2"), Piece(8, "c3"), null };
            return (st, host);
        }

        // ---- pieceBonds ----------------------------------------------------------------------------------------------
        {
            var (st, _) = Make();
            var c6 = Piece(9, "c6", "ic", "ig");
            Put("piece.plain", MatchBondsMeta.PieceBonds(gd, Piece(1, "c1")).Cast<object>().ToList());
            Put("piece.trait", MatchBondsMeta.PieceBonds(gd, Piece(4, "c3")).Cast<object>().ToList());
            Put("piece.morphOfficial", MatchBondsMeta.PieceBonds(gd, c6).Cast<object>().ToList());
            Put("piece.morphPlus", MatchBondsMeta.PieceBonds(gd, c6,
                KitShared.M("morphPairing", "plus")).Cast<object>().ToList());
            Put("piece.singleCarrier", MatchBondsMeta.PieceBonds(gd, Piece(10, "c6", "ic")).Cast<object>().ToList());
            var extra = Piece(11, "c6");
            extra["meta"] = KitShared.M("data", KitShared.M("bondGrants",
                new List<object> { "traitBond", "zz" }));
            Put("piece.extraGrants", MatchBondsMeta.PieceBonds(gd, extra).Cast<object>().ToList());
        }

        // ---- computeBonds / 调和 / 助力 / 独行 -----------------------------------------------------------------------
        {
            var (st, _) = Make();
            var bonds = MatchBondsMeta.ComputeBonds(gd, st);
            Put("compute.all", bonds);
            Put("compute.activatedLayers", MatchBondsMeta.ActivatedLayers(bonds));
            Put("compute.thresholds", MatchBondsMeta.ThresholdsOf(FakeBondsGd.BONDS["bBoard"]).Cast<object>().ToList());
            Put("compute.thresholdsFallback", new List<object>
            {
                MatchBondsMeta.ThresholdsOf(KitShared.M("activeCount", 3.0)).Cast<object>().ToList(),
                MatchBondsMeta.ThresholdsOf(KitShared.M()).Cast<object>().ToList(),
            });
            Put("compute.tier", new List<object>
            {
                MatchBondsMeta.TierFor(FakeBondsGd.BONDS["bBoard"], 1),
                MatchBondsMeta.TierFor(FakeBondsGd.BONDS["bBoard"], 3),
                MatchBondsMeta.TierFor(FakeBondsGd.BONDS["soloShip"], 3),
            });

            var st2 = new MatchPlayerState { m = st.m, gd = gd };
            st2.hand = st.hand; st2.layers = st.layers; st2.bondCountBonus = st.bondCountBonus;
            foreach (var e in st.board.Entries) st2.board.Set(e.Key, e.Value);
        }

        // ---- 关闭的盟约（offBondCounts）------------------------------------------------------------------------------
        {
            var (st, _) = Make();
            Put("off.counts", MatchBondsMeta.OffBondCounts(gd, st));
            var gd2 = new FakeBondsGd { inactive = new HashSet<string>(StringComparer.Ordinal) };
            Put("off.none", MatchBondsMeta.OffBondCounts(gd2, st));
        }

        // ---- bondList ------------------------------------------------------------------------------------------------
        {
            var (st, _) = Make();
            var bonds = MatchBondsMeta.ComputeBonds(gd, st);
            var off = MatchBondsMeta.OffBondCounts(gd, st);
            Put("list.basic", MatchBondsMeta.BondList(gd, bonds));
            Put("list.full", MatchBondsMeta.BondList(gd, bonds, true, off));
            Put("list.noOff", MatchBondsMeta.BondList(gd, bonds, false, null));
        }

        // ---- bondsWithGains / bondSnapshot ---------------------------------------------------------------------------
        {
            var (st, _) = Make();
            var bonds = MatchBondsMeta.ComputeBonds(gd, st);
            var gains = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["bBoard"] = 2, ["bDeck"] = 1000, ["zz"] = 1,
            };
            Put("gains.basic", MatchBondsMeta.BondsWithGains(bonds, gains));
            Put("gains.same", ReferenceEquals(MatchBondsMeta.BondsWithGains(bonds,
                new Dictionary<string, double>(StringComparer.Ordinal) { ["zz"] = 1 }), bonds));
            Put("gains.none", ReferenceEquals(MatchBondsMeta.BondsWithGains(bonds, null), bonds));
            Put("snapshot", MatchBondsMeta.BondSnapshot(bonds));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbondsmeta." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbondsmeta." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchbondsmeta 对拍 " + n + " 项");
    }
}
