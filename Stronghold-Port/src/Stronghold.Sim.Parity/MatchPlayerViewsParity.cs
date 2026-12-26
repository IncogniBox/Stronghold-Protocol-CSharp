// Stronghold.Sim.Parity / MatchPlayerViewsParity.cs
//
// server/match/player/views.js 的对拍（pieceView / effectsView / privateView）+ choices.js 的悬赏文本小助手。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeViewsGd : IMatchGameData
    {
        static readonly Dictionary<string, Dictionary<string, object>> BONDS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("thresholds", new List<object> { 1.0 }),
                ["b2"] = KitShared.M("thresholds", new List<object> { 2.0 }),
            };
        static readonly Dictionary<string, Dictionary<string, object>> CHESS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("baseId", "c1", "charId", "ch1", "bonds", new List<object> { "b1" },
                    "skills", new List<object> { KitShared.M("index", 1.0, "isDefault", true) }),
                ["c2"] = KitShared.M("baseId", "c2", "charId", "ch2", "bonds", new List<object> { "b2" }),
            };
        static readonly Dictionary<string, Dictionary<string, object>> ITEMS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["e1"] = KitShared.M("id", "e1", "itemType", "EQUIP",
                    "params", KitShared.M("inherited_key", "columbia")),
                ["e2"] = KitShared.M("id", "e2", "itemType", "EQUIP"),
            };
        static readonly Dictionary<string, Dictionary<string, object>> TOKENS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["tk"] = KitShared.M("name", "TK"),
            };
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string> { "b1", "b2" };
        public Dictionary<string, object> Bond(string id) => id != null && BONDS.TryGetValue(id, out var b) ? b : null;
        public List<string> VisibleChess => new List<string> { "c1", "c2" };
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : null;
        public Dictionary<string, object> Token(string id) => id != null && TOKENS.TryGetValue(id, out var t) ? t : null;
        public int PoolCopies(string id) => 3;
        public int TierOf(string id) => 1;
        public List<string> ShopItemsByTier(int tier) => new List<string>();
        public Dictionary<string, object> Item(string id) => id != null && ITEMS.TryGetValue(id, out var i) ? i : null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => id != null && id.EndsWith("_b", StringComparison.Ordinal);
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M();
        public Dictionary<string, object> StandIn(string chessId) => null;
        public Dictionary<string, object> Band(string id)
            => id == "band1"
                ? KitShared.M("effectId", "effB", "effectName", "B", "desc", "D", "iconId", "iB", "bandId", "band1")
                : null;
        public Dictionary<string, object> Effect(string id)
            => id == "eff1" ? KitShared.M("descRaw", "后续的<@ba.vdown>每场</>作战") : null;
        public double Income(int round) => 0;
        public List<string> LeftoverKeptBands => new List<string>();
        public string ModeId => "official";
        public string MorphPairing => "official";
        public int MaxShopLevel => 6;
        public double RefreshPrice => 1;
        public double? UpgradeBase(int level) => 3;
        public Dictionary<string, object> ShopSlots(int level) => KitShared.M("chess", 3.0, "item", 1.0);
    }

    sealed class FakeViewsHost : IMatchHost
    {
        int _uid;
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public string RoomCode => "R1";
        public bool bossMate = true;
        public int NextUid() => ++_uid;
        public void MarkPrivate(MatchPlayerState ps) { }
        public List<object> PrepMapChars(MatchPlayerState ps) => new List<object> { KitShared.M("x", 1.0) };
        public List<object> NextEnemiesFor(MatchPlayerState ps) => new List<object> { "e1" };
        public Dictionary<string, object> BossMateView(MatchPlayerState ps)
            => bossMate ? KitShared.M("playerId", "p2") : null;
    }

    static void CompareMatchPlayerViews(string path)
    {
        var gd = new FakeViewsGd();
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

        (MatchPlayerState st, FakeViewsHost host) Make()
        {
            var host = new FakeViewsHost();
            var st = new MatchPlayerState
            {
                m = host,
                gd = gd,
                playerId = "p1",
                seat = 2,
                alive = true,
                ready = true,
                prepsEnded = 2,
                funds = 12,
                bandId = "band1",
                lp = 30,
            };
            st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
            st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
            st.stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dmgDealt"] = 2.5, ["kills"] = 3.0, ["leaks"] = 1.0, ["gold"] = 4.0,
                ["refreshes"] = 5.0, ["merges"] = 6.0, ["itemMerges"] = 7.0,
                ["fundsGained"] = 0.0, ["gainedChess"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0,
                ["itemsEquipped"] = 0.0,
            };
            st.roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshes"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["spent"] = 0.0,
                ["gainedChess"] = 0.0, ["arts"] = 0.0,
            };
            st.offers = new List<Dictionary<string, object>>();
            st.bounties = new List<Dictionary<string, object>>();
            st.effects = new List<Dictionary<string, object>>();
            st.layers = new Dictionary<string, double>(StringComparer.Ordinal);
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal);
            st.bondCountBonus = new Dictionary<string, double>(StringComparer.Ordinal);
            st.shop = KitShared.M("level", 2.0, "upgradePrice", 3.0, "slots", new List<object>(),
                "frozen", false, "freeRefreshes", 1.0);
            st.loadout = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("skill", 1.0, "module", "none"),
            };
            st.ops = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ch1"] = KitShared.M("potential", 5.0, "cultivate", 3.0),
            };
            st.skins = new Dictionary<string, object>(StringComparer.Ordinal) { ["ch1"] = "skinA" };
            st.standIns = new List<string> { "s1" };
            st._standInSet = new HashSet<string>(StringComparer.Ordinal) { "s1" };
            st.diy = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["slot1"] = KitShared.M("charId", "x", "skillIndex", 1.0, "uniEquipId", "m"),
            };
            st.diyBanned = new List<string> { "slot2" };
            // JS 夹具的 m 没有 _boardOps → privateView 的 boardOps 恒为 []
            st.BoardOpsSource = () => new List<object>();
            return (st, host);
        }

        Dictionary<string, object> Piece(double uid, string kind, string id, params (string k, object v)[] extra)
        {
            var p = KitShared.M("uid", uid, "kind", kind, "id", id);
            foreach (var (k, v) in extra) p[k] = v;
            return p;
        }

        // ---- 悬赏文本小助手 -------------------------------------------------------------------------------------------
        {
            var multi = KitShared.M("multiRound", true, "rounds", 99.0);
            var plain = KitShared.M("rounds", 1.0);
            Put("bounty.text-rich", MatchBounty.BountyText("接下来的<@ba.vdown>每场</>作战", multi));
            Put("bounty.text-plain", MatchBounty.BountyText("之后的每场作战", multi));
            Put("bounty.text-other", MatchBounty.BountyText("下场作战", multi));
            Put("bounty.text-normal", MatchBounty.BountyText("之后的每场作战", plain));
            Put("bounty.text-empty", MatchBounty.BountyText("", multi));
            Put("bounty.battles", new List<object>
            {
                MatchBounty.BountyBattles(multi),
                MatchBounty.BountyBattles(KitShared.M("rounds", 5.0)),
                MatchBounty.BountyBattles(KitShared.M()),
            });
            Put("bounty.multi", new List<object>
            {
                MatchBounty.IsMultiRoundBounty(multi),
                MatchBounty.IsMultiRoundBounty(KitShared.M("rounds", 90.0)),
                MatchBounty.IsMultiRoundBounty(KitShared.M("rounds", 3.0)),
            });
            Put("bounty.card", MatchBounty.BountyCard(gd, KitShared.M(
                "effectId", "eff1", "name", "N", "desc", "之后的每场作战", "rounds", 99.0,
                "multiRound", true, "tier", 2.0, "coin", 3.0, "payout", 4.0, "enemyKey", "en", "count", 2.0)));
            Put("bounty.cardPlain", MatchBounty.BountyCard(gd, KitShared.M(
                "effectId", "eff1", "name", "N", "desc", "", "rounds", 2.0)));
        }

        // ---- pieceView -----------------------------------------------------------------------------------------------
        {
            var (st, _) = Make();
            var p = Piece(1, "chess", "c1",
                ("items", new List<object> { KitShared.M("uid", 2.0, "id", "e1") }),
                ("meta", KitShared.M("data", KitShared.M("columbia",
                    KitShared.M("items", new List<object> { "a", "b" })))));
            Put("piece.chess", st.PieceView(p, new[] { 10.0, 4.0 }));
            Put("piece.plain", st.PieceView(Piece(3, "chess", "c2")));
            Put("piece.token", st.PieceView(Piece(4, "token", "tk",
                ("count", 0.0), ("ownerUid", 1.0))));
            Put("piece.item", st.PieceView(Piece(5, "item", "e1",
                ("meta", KitShared.M("data", KitShared.M("columbia",
                    KitShared.M("items", new List<object> { "x" })))))));
            Put("piece.noInherit", st.PieceView(Piece(6, "chess", "c1",
                ("items", new List<object> { KitShared.M("uid", 7.0, "id", "e2") }),
                ("meta", KitShared.M("data", KitShared.M("other",
                    KitShared.M("items", new List<object> { "q" })))))));
        }

        // ---- effectsView ---------------------------------------------------------------------------------------------
        {
            var (st, _) = Make();
            st.effects = new List<Dictionary<string, object>>
            {
                KitShared.M("id", "e1", "name", "", "desc", "", "iconKind", "", "iconId", "", "counter", 0.0),
                KitShared.M("id", "e2", "hidden", true),
                KitShared.M("id", "e3", "name", "E3", "desc", "D3", "iconKind", "choice", "iconId", "i3", "counter", 2.0),
            };
            st.bounties = new List<Dictionary<string, object>>
            {
                KitShared.M("id", "b1", "roundsLeft", 5.0, "card", KitShared.M(
                    "effectId", "eff1", "name", "", "desc", "", "multiRound", true, "rounds", 99.0)),
                KitShared.M("id", "b2", "roundsLeft", 99.0, "card", KitShared.M(
                    "effectId", "zz", "name", "B2", "desc", "之后每场作战")),
                KitShared.M("id", "b3", "card", KitShared.M("name", "B3", "desc", "之后的每场作战")),
            };
            Put("effects.view", st.EffectsView());
        }

        // ---- privateView（悬赏型个人选择）-----------------------------------------------------------------------------
        {
            var (st, _) = Make();
            st.shop["slots"] = new List<object>
            {
                KitShared.M("kind", "chess", "id", "c1", "basePrice", 2.0, "sold", false, "frozen", false, "support", true),
                KitShared.M("kind", "item", "id", "e1", "basePrice", 1.0, "sold", true, "frozen", true),
                null,
            };
            st.offers.Add(KitShared.M("tier", 2.0, "source", "merge", "label", "",
                "slots", new List<object>
                {
                    KitShared.M("kind", "chess", "id", "c1", "price", 0.0, "sold", false),
                    KitShared.M("kind", "item", "id", "e1", "price", 1.0, "sold", true),
                }));
            st.hand[0] = Piece(10, "chess", "c1", ("items", new List<object>()));
            st.temp[0] = Piece(11, "token", "tk", ("count", 2.0), ("ownerUid", 10.0));
            st.board.Set("10,4", Piece(10, "chess", "c1", ("items", new List<object>()), ("dir", "UP")));
            st.board.Set("11,7", Piece(12, "token", "tk", ("count", 1.0), ("ownerUid", 10.0)));
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("count", 1.0, "active", true, "tier", 1.0, "layers", 2.0),
            };
            st.pendingLayerGains = new Dictionary<string, double>(StringComparer.Ordinal) { ["b1"] = 1 };
            st.personalChoice = KitShared.M("id", "pc1", "round", 3.0, "sourceItemId", "item9",
                "cards", new List<object>
                {
                    KitShared.M("effectId", "eff1", "name", "Card", "desc", "之后的每场作战", "rounds", 99.0,
                        "multiRound", true, "tier", 1.0, "coin", 2.0, "payout", 3.0, "enemyKey", "k", "count", 1.0),
                });
            Put("private.bounty", st.PrivateView());
        }

        // ---- privateView（重构型个人选择 + 配对队友）------------------------------------------------------------------
        {
            var (st, host) = Make();
            st.hand[0] = Piece(10, "chess", "c1");
            st.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["b1"] = KitShared.M("count", 1.0, "active", true, "tier", 1.0, "layers", 0.0),
            };
            st.personalChoice = KitShared.M("id", "pc2", "round", 4.0, "kind", "recon",
                "cards", new List<object>
                {
                    KitShared.M("id", "t1", "name", "", "desc", ""),
                    KitShared.M("id", "t2", "name", "T2", "desc", "D2"),
                });
            Put("private.recon", st.PrivateView());
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerviews." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerviews." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayerviews 对拍 " + n + " 项");
    }
}
