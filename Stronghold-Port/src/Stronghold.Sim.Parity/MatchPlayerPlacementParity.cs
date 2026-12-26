// Stronghold.Sim.Parity / MatchPlayerPlacementParity.cs
//
// server/match/player/placement.js 的对拍（g.move / 布阵合法性 / 召唤物范围 / 退回与原地转向）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakePlacementGd : IMatchGameData
    {
        static List<object> Grid(params double[] pairs)
        {
            var outp = new List<object>();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                outp.Add(new List<object> { pairs[i], pairs[i + 1] });
            return outp;
        }

        static readonly Dictionary<string, Dictionary<string, object>> CHESS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["c1"] = KitShared.M("name", "C1", "position", "MELEE", "rangeGrid", Grid(0, 1, 0, 2)),
                ["c2"] = KitShared.M("name", "C2", "position", "RANGED", "rangeGrid", Grid(0, 1)),
                ["c3"] = KitShared.M("name", "C3", "position", "MELEE"),
                ["c5"] = KitShared.M("name", "C5", "position", "MELEE", "rangeGrid", Grid(0, 1, 0, 2, 0, 3)),
                ["c7"] = KitShared.M("name", "C7", "position", "MELEE", "rangeGrid", Grid(0, 1, 0, -1)),
            };

        static readonly Dictionary<string, Dictionary<string, object>> TOKENS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["tk"] = KitShared.M("name", "TK", "ownerRange", true),
                ["tk2"] = KitShared.M("name", "TK2"),
                ["out1"] = KitShared.M("name", "OUT", "ownerRangeOutside", true),
                ["token_10032_jesca2_jckshd"] = KitShared.M("name", "SHIELD"),
            };

        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => _base.Bond(id);
        public List<string> VisibleChess => _base.VisibleChess;
        public Dictionary<string, object> Chess(string id) => id != null && CHESS.TryGetValue(id, out var c) ? c : null;
        public Dictionary<string, object> Token(string id) => id != null && TOKENS.TryGetValue(id, out var t) ? t : null;
        public int PoolCopies(string id) => _base.PoolCopies(id);
        public int TierOf(string id) => _base.TierOf(id);
        public List<string> ShopItemsByTier(int tier) => _base.ShopItemsByTier(tier);
        public Dictionary<string, object> Item(string id) => _base.Item(id);
        public int? ItemPoolCopies(string id) => _base.ItemPoolCopies(id);
        public bool IsGolden(string id) => _base.IsGolden(id);
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M();
        public Dictionary<string, object> StandIn(string chessId) => null;
    }

    sealed class FakePlacementHost : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        readonly Dictionary<string, string> _map;
        public FakePlacementHost(Dictionary<string, string> map) { _map = map; }
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public int NextUid() => ++_uid;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => new Dictionary<string, string>(_map, StringComparer.Ordinal);
        public void Toast(MatchPlayerState ps, string kind, object message) => log.Add(KitShared.L("toast", kind, message));
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx)
            => log.Add(KitShared.L("dispatch", hook, KitShared.Num(KitShared.Get(KitShared.Get(ctx, "piece"), "uid"))));
    }

    static void CompareMatchPlayerPlacement(string path)
    {
        var gd = new FakePlacementGd();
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

        var map = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["10,4"] = "melee", ["10,5"] = "melee", ["10,6"] = "melee", ["10,7"] = "ranged",
            ["11,5"] = "melee", ["11,6"] = "melee", ["11,7"] = "melee", ["11,8"] = "melee",
            ["11,9"] = "melee", ["11,10"] = "melee", ["12,7"] = "melee",
        };
        var map2 = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int r = 9; r <= 12; r++)
            for (int c = 2; c <= 10; c++) map2[r + "," + c] = "melee";

        (MatchPlayerState st, FakePlacementHost host) Make(Dictionary<string, string> deploy)
        {
            var host = new FakePlacementHost(deploy);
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
            st.RecomputeHook = () => host.log.Add(KitShared.L("recompute"));
            return (st, host);
        }

        object Snap(MatchPlayerState st) => KitShared.M(
            "hand", st.hand.Select(p => (object)(p == null ? null : KitShared.L(
                KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"),
                KitShared.Get(p, "count")))).ToList(),
            "temp", st.temp.Select(p => (object)(p == null ? null : KitShared.L(
                KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"),
                KitShared.Get(p, "count")))).ToList(),
            "board", st.board.Entries.Select(e => (object)KitShared.L(e.Key,
                KitShared.Num(KitShared.Get(e.Value, "uid")), KitShared.Get(e.Value, "id"),
                KitShared.Get(e.Value, "dir"), KitShared.Get(e.Value, "count"))).ToList());

        void Fill(MatchPlayerState st)
        {
            while (st.hand.Any(p => p == null)) st.Stow(st.NewPiece("chess", "c3"));
        }

        // ---- 闸 -------------------------------------------------------------------------------------------------------
        {
            var (st, host) = Make(map);
            Put("gate.ok", st.Gate());
            st.ready = true;
            Put("gate.ready", st.Gate());
            Put("gate.allow", st.Gate(allowWhenReady: true));
            st.ready = false; host.Phase = "BATTLE";
            Put("gate.phase", st.Gate());
            host.Phase = "PREP"; st.alive = false;
            Put("gate.dead", st.Gate());
        }

        // ---- 合法性 ---------------------------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var melee = st.NewPiece("chess", "c1");
            var ranged = st.NewPiece("chess", "c2");
            var owner = st.NewPiece("chess", "c5");
            st.board.Set("11,7", owner);
            var tk = st.NewPiece("token", "tk", KitShared.M("ownerUid", KitShared.Num(KitShared.Get(owner, "uid"))));
            var outTok = st.NewPiece("token", "out1", KitShared.M("ownerUid", KitShared.Num(KitShared.Get(owner, "uid"))));
            var shield = st.NewPiece("token", "token_10032_jesca2_jckshd",
                KitShared.M("ownerUid", KitShared.Num(KitShared.Get(owner, "uid"))));
            Put("legal.melee", new List<object> { st.Legal(melee, 10, 4), st.Legal(melee, 10, 7) });
            Put("legal.ranged", new List<object> { st.Legal(ranged, 10, 4), st.Legal(ranged, 10, 7) });
            Put("legal.tokenRange", new List<object> { st.Legal(tk, 11, 8), st.Legal(tk, 11, 6), st.Legal(tk, 10, 4) });
            Put("legal.tokenOut", new List<object> { st.Legal(outTok, 11, 8), st.Legal(outTok, 11, 6) });
            Put("legal.tokenAdj", new List<object>
            {
                st.Legal(shield, 11, 6), st.Legal(shield, 11, 8), st.Legal(shield, 10, 7),
                st.Legal(shield, 12, 7), st.Legal(shield, 11, 7),
            });
            Put("inField", new List<object> { st.InFieldAt(10, 4), st.InFieldAt(13, 4), st.InFieldAt(10.5, 4) });
        }

        // ---- move 的拒绝分支 ------------------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var item = st.NewPiece("item", "i1");
            var chess = st.NewPiece("chess", "c1");
            st.hand[0] = item; st.hand[1] = chess;
            ((List<object>)chess["items"]).Add(item); st.hand[0] = null;
            Put("move.equipped", st.Move(KitShared.Num(KitShared.Get(item, "uid")),
                KitShared.M("area", "board", "row", 10.0, "col", 4.0)));
            var item2 = st.NewPiece("item", "i1"); st.hand[0] = item2;
            Put("move.itemToBoard", st.Move(KitShared.Num(KitShared.Get(item2, "uid")),
                KitShared.M("area", "board", "row", 10.0, "col", 4.0)));
            double cu = KitShared.Num(KitShared.Get(chess, "uid"));
            Put("move.badDir", st.Move(cu, KitShared.M("area", "board", "row", 10.0, "col", 4.0, "dir", "SIDE")));
            Put("move.noTarget", st.Move(cu, null));
            Put("move.badArea", st.Move(cu, KitShared.M("area", "shop")));
            Put("move.handBad", st.Move(cu, KitShared.M("area", "hand", "idx", 99.0)));
            Put("move.handFloat", st.Move(cu, KitShared.M("area", "hand", "idx", 1.5)));
            Put("move.missing", st.Move(999, KitShared.M("area", "hand", "idx", 0.0)));
        }

        // ---- 手牌 → 棋盘 / 撤退 ---------------------------------------------------------------------------------------
        {
            var (st, host) = Make(map);
            var c = st.NewPiece("chess", "c1"); st.hand[5] = c;
            Put("deploy.ok", st.Move(KitShared.Num(KitShared.Get(c, "uid")),
                KitShared.M("area", "board", "row", 10.0, "col", 4.0), "UP"));
            Put("deploy.state", Snap(st));
            Put("deploy.log", new List<object>(host.log)); host.log.Clear();
            Put("withdraw.empty", st.Move(KitShared.Num(KitShared.Get(c, "uid")),
                KitShared.M("area", "hand", "idx", 0.0)));
            Put("withdraw.state", Snap(st));
        }

        // ---- 放到被占格：召唤物退回手牌槽 / 干员回原槽 -----------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var owner = st.NewPiece("chess", "c5"); st.board.Set("11,7", owner);
            double ownerUid = KitShared.Num(KitShared.Get(owner, "uid"));
            var tok = KitShared.M("uid", (double)st.m.NextUid(), "kind", "token", "id", "tk2",
                "count", 2.0, "ownerUid", ownerUid);
            st.board.Set("10,4", tok);
            var c = st.NewPiece("chess", "c1"); st.hand[3] = c;
            Put("deploy.tokenSwap", st.Move(KitShared.Num(KitShared.Get(c, "uid")),
                KitShared.M("area", "board", "row", 10.0, "col", 4.0)));
            Put("deploy.tokenSwapState", Snap(st));

            st.board.Clear(); st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
            var c2 = st.NewPiece("chess", "c2"); st.board.Set("10,5", c2);
            var c3 = st.NewPiece("chess", "c1"); st.hand[2] = c3;
            Put("deploy.chessSwap", st.Move(KitShared.Num(KitShared.Get(c3, "uid")),
                KitShared.M("area", "board", "row", 10.0, "col", 5.0)));
            Put("deploy.chessSwapState", Snap(st));
        }

        // ---- 部署上限 -------------------------------------------------------------------------------------------------
        {
            var (st, _) = Make(map2);
            foreach (var (r, c) in new[] { (9, 2), (9, 3), (9, 4), (9, 5), (9, 6), (9, 7), (9, 8), (9, 9) })
                st.board.Set(r + "," + c, st.NewPiece("chess", "c1"));
            var extra = st.NewPiece("chess", "c1"); st.hand[0] = extra;
            Put("deploy.cap", st.Move(KitShared.Num(KitShared.Get(extra, "uid")),
                KitShared.M("area", "board", "row", 9.0, "col", 10.0)));
            Put("deploy.capState", Snap(st));
        }

        // ---- 棋盘内移动 / 交换 / 原地转向 -----------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var a = st.NewPiece("chess", "c1"); a["dir"] = "UP";
            var b = st.NewPiece("chess", "c1"); b["dir"] = "DOWN";
            st.board.Set("10,4", a); st.board.Set("10,5", b);
            double au = KitShared.Num(KitShared.Get(a, "uid"));
            Put("board.swap", st.Move(au, KitShared.M("area", "board", "row", 10.0, "col", 5.0), "LEFT"));
            Put("board.swapState", Snap(st));
            Put("board.move", st.Move(au, KitShared.M("area", "board", "row", 10.0, "col", 6.0), "RIGHT"));
            Put("board.moveState", Snap(st));
            Put("board.same", st.Move(au, KitShared.M("area", "board", "row", 10.0, "col", 6.0), "RIGHT"));
            Put("board.reorient", st.Move(au, KitShared.M("area", "board", "row", 10.0, "col", 6.0), "UP"));
            Put("board.reorientState", Snap(st));
        }

        // ---- 召唤物放上棋盘 -------------------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var owner = st.NewPiece("chess", "c5"); st.board.Set("11,7", owner);
            double ownerUid = KitShared.Num(KitShared.Get(owner, "uid"));
            var tok = st.NewPiece("token", "tk", KitShared.M("count", 2.0, "ownerUid", ownerUid));
            st.hand[1] = tok;
            Put("token.split", st.Move(KitShared.Num(KitShared.Get(tok, "uid")),
                KitShared.M("area", "board", "row", 11.0, "col", 8.0), "DOWN"));
            Put("token.splitState", Snap(st));
            Put("token.last", st.Move(KitShared.Num(KitShared.Get(tok, "uid")),
                KitShared.M("area", "board", "row", 11.0, "col", 9.0)));
            Put("token.lastState", Snap(st));
            var fresh = st.NewPiece("token", "tk", KitShared.M("count", 1.0, "ownerUid", ownerUid));
            st.hand[2] = fresh;
            double fu = KitShared.Num(KitShared.Get(fresh, "uid"));
            Put("token.occupied", st.Move(fu, KitShared.M("area", "board", "row", 11.0, "col", 9.0)));
            Put("token.outOfRange", st.Move(fu, KitShared.M("area", "board", "row", 10.0, "col", 4.0)));
            Put("token.outOfField", st.Move(fu, KitShared.M("area", "board", "row", 13.0, "col", 4.0)));
        }

        // ---- 召唤物没有主人 / 与主人交换 -------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var tok = st.NewPiece("token", "tk", KitShared.M("count", 1.0, "ownerUid", 999.0));
            st.hand[0] = tok;
            Put("token.noOwner", st.Move(KitShared.Num(KitShared.Get(tok, "uid")),
                KitShared.M("area", "board", "row", 11.0, "col", 8.0)));

            var (st2, _) = Make(map);
            var owner = st2.NewPiece("chess", "c7"); st2.board.Set("11,7", owner);
            var t2 = KitShared.M("uid", (double)st2.m.NextUid(), "kind", "token", "id", "tk2",
                "count", 1.0, "ownerUid", KitShared.Num(KitShared.Get(owner, "uid")));
            st2.board.Set("11,8", t2);
            Put("token.swapOwner", st2.Move(KitShared.Num(KitShared.Get(t2, "uid")),
                KitShared.M("area", "board", "row", 11.0, "col", 7.0), "UP"));
            Put("token.swapOwnerState", Snap(st2));
        }

        // ---- 召唤物 / 干员回手牌 ---------------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var owner = st.NewPiece("chess", "c5"); st.board.Set("11,7", owner);
            double ownerUid = KitShared.Num(KitShared.Get(owner, "uid"));
            var tok = KitShared.M("uid", (double)st.m.NextUid(), "kind", "token", "id", "tk",
                "count", 2.0, "ownerUid", ownerUid);
            st.board.Set("11,8", tok);
            Put("token.toHand", st.Move(KitShared.Num(KitShared.Get(tok, "uid")),
                KitShared.M("area", "hand", "idx", 4.0)));
            Put("token.toHandState", Snap(st));

            Fill(st);
            var tok2 = KitShared.M("uid", (double)st.m.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", ownerUid);
            st.board.Set("11,9", tok2);
            double t2u = KitShared.Num(KitShared.Get(tok2, "uid"));
            Put("token.handFull", st.Move(t2u, KitShared.M("area", "hand", "idx", 0.0)));
            Put("token.handFullState", Snap(st));

            st.hand[2] = KitShared.M("uid", (double)st.m.NextUid(), "kind", "token", "id", "tk",
                "count", 3.0, "ownerUid", ownerUid);
            Put("token.stack", st.Move(t2u, KitShared.M("area", "hand", "idx", 1.0)));
            Put("token.stackState", Snap(st));
        }

        // ---- 撤退到有人的手牌槽 ---------------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var a = st.NewPiece("chess", "c1"); a["dir"] = "UP"; st.board.Set("10,4", a);
            st.hand[0] = KitShared.M("uid", (double)st.m.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", KitShared.Num(KitShared.Get(a, "uid")));
            Put("withdraw.ownStack", st.Move(KitShared.Num(KitShared.Get(a, "uid")),
                KitShared.M("area", "hand", "idx", 0.0)));
            Put("withdraw.ownStackState", Snap(st));

            var (st2, _) = Make(map);
            var b = st2.NewPiece("chess", "c1"); b["dir"] = "LEFT"; st2.board.Set("10,4", b);
            var c2 = st2.NewPiece("chess", "c2"); st2.hand[1] = c2;
            Put("withdraw.chess", st2.Move(KitShared.Num(KitShared.Get(b, "uid")),
                KitShared.M("area", "hand", "idx", 1.0)));
            Put("withdraw.chessState", Snap(st2));

            var (st3, _) = Make(map);
            var d = st3.NewPiece("chess", "c1"); st3.board.Set("10,4", d);
            var item = st3.NewPiece("item", "i1"); st3.hand[2] = item;
            Put("withdraw.item", st3.Move(KitShared.Num(KitShared.Get(d, "uid")),
                KitShared.M("area", "hand", "idx", 2.0)));
            Put("withdraw.itemState", Snap(st3));

            var (st4, _) = Make(map);
            var e = st4.NewPiece("chess", "c1"); st4.board.Set("10,4", e);
            Fill(st4);
            st4.hand[0] = st4.NewPiece("item", "i1");
            Put("withdraw.full", st4.Move(KitShared.Num(KitShared.Get(e, "uid")),
                KitShared.M("area", "hand", "idx", 0.0)));
            Put("withdraw.fullState", Snap(st4));
        }

        // ---- 手牌 / 临时区的槽位换位 -----------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var a = st.NewPiece("chess", "c1"); st.hand[0] = a;
            var b = st.NewPiece("chess", "c2"); st.hand[3] = b;
            Put("slots.swapHand", st.Move(KitShared.Num(KitShared.Get(a, "uid")),
                KitShared.M("area", "hand", "idx", 3.0)));
            Put("slots.swapHandState", Snap(st));
            var t = st.NewPiece("chess", "c3"); st.temp[1] = t;
            Put("slots.tempToHand", st.Move(KitShared.Num(KitShared.Get(t, "uid")),
                KitShared.M("area", "hand", "idx", 5.0)));
            Put("slots.tempToHandState", Snap(st));
        }

        // ---- 范围外收回（LiftOutOfRange）-----------------------------------------------------------------------------
        {
            var (st, host) = Make(map);
            var owner = st.NewPiece("chess", "c5"); st.board.Set("11,7", owner);
            double ownerUid = KitShared.Num(KitShared.Get(owner, "uid"));
            Dictionary<string, object> T(string id) => KitShared.M("uid", (double)st.m.NextUid(),
                "kind", "token", "id", id, "count", 1.0, "ownerUid", ownerUid);
            st.board.Set("11,9", T("tk"));
            st.board.Set("11,5", T("tk"));
            st.board.Set("11,8", T("out1"));
            st.board.Set("11,10", T("token_10032_jesca2_jckshd"));
            st.board.Set("11,6", T("token_10032_jesca2_jckshd"));
            Put("lift.count", (double)st.LiftOutOfRange());
            Put("lift.state", Snap(st));
            Put("lift.log", new List<object>(host.log)); host.log.Clear();
        }

        // ---- 转向的槽位检查 -------------------------------------------------------------------------------------------
        {
            var (st, _) = Make(map);
            var owner = st.NewPiece("chess", "c5"); owner["dir"] = "RIGHT"; st.board.Set("11,7", owner);
            double ownerUid = KitShared.Num(KitShared.Get(owner, "uid"));
            st.board.Set("11,9", KitShared.M("uid", (double)st.m.NextUid(), "kind", "token", "id", "tk",
                "count", 1.0, "ownerUid", ownerUid));
            Put("room.free", st.RoomForOutOfRange(owner, "11,7", "UP"));
            Put("room.sameDir", st.RoomForOutOfRange(owner, "11,7", "RIGHT"));
            Fill(st);
            for (int i = 0; i < 5; i++) st.temp[i] = st.NewPiece("chess", "c3");
            Put("room.full", st.RoomForOutOfRange(owner, "11,7", "UP"));
            Put("reorient.full", st.Move(KitShared.Num(KitShared.Get(owner, "uid")),
                KitShared.M("area", "board", "row", 11.0, "col", 7.0), "UP"));
            Put("reorient.fullState", Snap(st));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerplacement." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerplacement." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayerplacement 对拍 " + n + " 项");
    }
}
