// Stronghold.Sim.Parity / SupportMetaParity.cs
//
// content/support/meta.js 的对拍：contentInfo 写入、metaBonds（比赛层覆盖 / 装备授予 / 特质授予）、
// distinctTiers、frontPiece / behindPiece。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeGameData : IContentGameData
    {
        public Dictionary<string, object> bonds = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> items = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> Bond(string id) => id != null && bonds.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> Item(string id) => id != null && items.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public object TierOf(string id) => id == "chess_b" ? 5.0 : 2.0;
    }

    sealed class FakeSupportMetaCtx : ISupportMetaCtx
    {
        public FakeGameData gd = new FakeGameData();
        public List<Dictionary<string, object>> board = new List<Dictionary<string, object>>();
        public Dictionary<string, Dictionary<string, object>> chessRecs = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public Func<double, Dictionary<string, object>, List<string>> pieceBonds;

        public double round => 7.0;
        public List<object> Hand() => KitShared.L(KitShared.M("kind", "chess"), null, KitShared.M("kind", "item"), KitShared.M("kind", "chess"));
        public Dictionary<string, object> RoundStats() => KitShared.M(
            "refreshes", 2.7, "buys", 3.0, "sells", 1.0, "spent", -4.9, "gainedChess", 2.5, "arts", 4294967299.0);
        public List<Dictionary<string, object>> Teammates() => new List<Dictionary<string, object>>
        {
            KitShared.M("playerId", "p2", "bandId", "band_x"),
            KitShared.M("playerId", "p3", "bandId", null),
        };
        public string BandId() => "band_y";
        public double ShopLevel() => 6.0;
        public double Funds() => 12.0;
        public bool TeamMedicGranted() => true;
        public List<Dictionary<string, object>> Board() => board;
        public Dictionary<string, object> Piece(double uid) => board.FirstOrDefault(p => KitShared.Num(KitShared.Get(p, "uid"), -1) == uid);
        public Dictionary<string, object> ChessRecord(string id) => id != null && chessRecs.TryGetValue(id, out var r) ? r : null;
        public List<string> PieceBonds(double uid, Dictionary<string, object> piece) => pieceBonds?.Invoke(uid, piece);
        public IContentGameData Gd => gd;
    }

    static FakeSupportMetaCtx MakeSupportMetaCtx()
    {
        var ctx = new FakeSupportMetaCtx();
        foreach (var id in new[] { "visiShip", "deputShip", "miraShip", "ghostBond" })
            ctx.gd.bonds[id] = KitShared.M("id", id);
        ctx.gd.items["item_a"] = KitShared.M("id", "item_a", "canGiveBond", true);
        ctx.gd.items["item_b"] = KitShared.M("id", "item_b", "giveBondId", "deputShip");
        ctx.gd.items["item_c"] = KitShared.M("id", "item_c", "giveBondId", "miraShip");
        ctx.gd.items["item_missing"] = KitShared.M("id", "item_missing", "giveBondId", "ghostBond");
        ctx.chessRecs["chess_a"] = KitShared.M("bonds", KitShared.L("visiShip"),
            "trait", KitShared.M("grantsBonds", KitShared.L("miraShip", "ghostBond")));
        ctx.chessRecs["chess_b"] = KitShared.M("bonds", KitShared.L("visiShip"));
        ctx.board = new List<Dictionary<string, object>>
        {
            KitShared.M("kind", "chess", "id", "chess_a", "uid", 1.0, "row", 10.0, "col", 5.0, "dir", "RIGHT", "tier", 3.0),
            KitShared.M("kind", "chess", "id", "chess_b", "uid", 2.0, "row", 10.0, "col", 6.0, "dir", "RIGHT", "tier", 4.0),
            KitShared.M("kind", "chess", "id", "chess_a", "uid", 3.0, "row", 9.0, "col", 5.0, "dir", "DOWN"),
            KitShared.M("kind", "item", "id", "item_a"),
        };
        return ctx;
    }

    static void CompareSupportMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "sm.register":
                {
                    var registry = new MetaRegistry();
                    ContentSupportMeta.RegisterSupportMeta(registry);
                    var ev = KitShared.M("kind", "normal", "input", new Dictionary<string, object>(StringComparer.Ordinal));
                    if (KitShared.Get(registry.globals["contentb_info"], "onBattleStart") is Action<ISupportMetaCtx, Dictionary<string, object>> fn)
                        fn(MakeSupportMetaCtx(), ev);
                    got = KitShared.Get(KitShared.Get(ev, "input") as Dictionary<string, object>, "contentInfo");
                    break;
                }
                case "sm.bonds":
                {
                    var ctx = MakeSupportMetaCtx();
                    var liveCtx = MakeSupportMetaCtx();
                    liveCtx.pieceBonds = (uid, piece) => uid == 9 ? new List<string> { "liveBond" } : null;
                    got = KitShared.M(
                        "live", ContentSupportMeta.MetaBonds(liveCtx, KitShared.M("kind", "chess", "uid", 9.0, "id", "chess_a")),
                        "morphTrait", ContentSupportMeta.MetaBonds(ctx, KitShared.M("kind", "chess", "id", "chess_a",
                            "items", KitShared.L(KitShared.M("id", "item_a"), KitShared.M("id", "item_b")))),
                        "oneItem", ContentSupportMeta.MetaBonds(ctx, KitShared.M("kind", "chess", "id", "chess_b",
                            "items", KitShared.L(KitShared.M("id", "item_b")))),
                        "missingBond", ContentSupportMeta.MetaBonds(ctx, KitShared.M("kind", "chess", "id", "chess_b",
                            "items", KitShared.L(KitShared.M("id", "item_a"), KitShared.M("id", "item_missing")))),
                        "freshPiece", ContentSupportMeta.MetaBonds(ctx, KitShared.M("kind", "chess", "uid", 2.0, "id", "stale",
                            "items", new List<object>())),
                        "notChess", ContentSupportMeta.MetaBonds(ctx, KitShared.M("kind", "item", "id", "item_a")));
                    break;
                }
                case "sm.tiers":
                {
                    var ctx = MakeSupportMetaCtx();
                    got = KitShared.M(
                        "all", ContentSupportMeta.DistinctTiers(ctx),
                        "pred", ContentSupportMeta.DistinctTiers(ctx, p => KitShared.Get(p, "id") as string == "chess_a"),
                        "front", ContentSupportMeta.FrontPiece(ctx, ctx.board[0]),
                        "behind", ContentSupportMeta.BehindPiece(ctx, ctx.board[0]),
                        "frontDown", ContentSupportMeta.FrontPiece(ctx, ctx.board[2]),
                        "noInts", ContentSupportMeta.FrontPiece(ctx, KitShared.M("kind", "chess", "row", 1.5, "col", 2.0)));
                    break;
                }
                default:
                    Fail("support-meta: 未知场景 " + name);
                    continue;
            }
            CheckStr("support-meta " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("support meta: " + n + " 项");
    }
}
