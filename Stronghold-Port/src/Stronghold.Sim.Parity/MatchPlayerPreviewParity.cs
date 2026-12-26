// Stronghold.Sim.Parity / MatchPlayerPreviewParity.cs
//
// server/match/preview.js 的 previewPlayer 对拍（第 623 批）：脱离棋盘 / 手牌 / 临时区、重算盟约、钉住部署图。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class PreviewHost : IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round => 7;
        public string Phase => "PREP";
        public int NextUid() => 1;
        public string DeployFieldOf(MatchPlayerState ps) => null;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareMatchPlayerPreview(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"),
            ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"),
            ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"),
            ["garrisons"] = Load("garrisons.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var host = new PreviewHost { Gd = gd };

        double uid;
        Dictionary<string, object> Piece(string id)
            => KitShared.M("kind", "chess", "id", id, "uid", uid++, "items", new List<object>(), "dir", "RIGHT");

        MatchPlayerState MkPs()
        {
            var ps = new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", seat = 0, alive = true, isBot = true,
                shop = KitShared.M("level", 4.0, "upgradePrice", 0.0,
                    "slots", new List<object>(), "frozen", false, "freeRefreshes", 0.0),
                hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList(),
                temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList(),
            };
            ps.handSize = 10;
            ps.tempSize = 5;
            ps.stats = new Dictionary<string, object>(StringComparer.Ordinal);
            ps.roundStats = new Dictionary<string, object>(StringComparer.Ordinal);
            ps.layers = new Dictionary<string, double>(StringComparer.Ordinal);
            ps.LoadoutForHook = _ => null;
            ps.DiyRollEntriesHook = () => new List<KeyValuePair<string, MatchPool.SharedPool.Entry>>();
            // JS 的 PlayerState 构造末尾会 recompute（空棋盘也要有 23 个盟约键）
            ps.Recompute();
            return ps;
        }
        static void HandPut(MatchPlayerState ps, Dictionary<string, object> p)
            => ps.hand[ps.hand.FindIndex(x => x == null)] = p;
        static void TempAt(MatchPlayerState ps, int i, Dictionary<string, object> p) => ps.temp[i] = p;

        static Dictionary<string, object> BondsOf(Dictionary<string, object> bonds)
        {
            var outd = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in bonds ?? new Dictionary<string, object>())
            {
                var v = kv.Value as Dictionary<string, object>;
                if (v == null) continue;
                outd[kv.Key] = KitShared.M(
                    "count", KitShared.Get(v, "count"),
                    "tier", KitShared.Get(v, "tier"),
                    "active", KitShared.Get(v, "active"));
            }
            return outd;
        }
        static List<object> MapState(Dictionary<string, string> map)
            => map.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
        static List<object> BoardState(JsMap<Dictionary<string, object>> board)
            => board.Entries
                .Select(kv => (object)new List<object>
                {
                    kv.Key, KitShared.Num(KitShared.Get(kv.Value, "uid")), KitShared.Get(kv.Value, "id"),
                    (KitShared.Get(kv.Value, "items") as List<object> ?? new List<object>())
                        .Select(it => (object)KitShared.Get(it, "id")).ToList(),
                })
                .OrderBy(o => (string)((List<object>)o)[0], StringComparer.Ordinal).ToList();
        static List<object> SlotState(List<Dictionary<string, object>> arr)
            => arr.Select(p => p == null ? null : (object)new List<object>
            {
                KitShared.Num(KitShared.Get(p, "uid")), KitShared.Get(p, "id"),
            }).ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- default ------------------------------------------------------------------------------------------------
        {
            uid = 1;
            var ps = MkPs();
            ps.board.Set("10,4", Piece("chess_char_1_03_a"));
            ps.board.Set("11,5", Piece("chess_char_6_03_a"));
            HandPut(ps, Piece("chess_char_1_03_a"));
            HandPut(ps, Piece("chess_char_3_03_a"));
            TempAt(ps, 4, Piece("chess_char_1_02_a"));
            var liveBefore = KitShared.M(
                "board", BoardState(ps.board), "hand", SlotState(ps.hand), "temp", SlotState(ps.temp),
                "bonds", BondsOf(ps.bonds));
            var copy = ps.PreviewPlayer();
            var snap = KitShared.M(
                "isSame", ReferenceEquals(copy, ps),
                "hasOwnBoard", !ReferenceEquals(copy.board, ps.board),
                "board", BoardState(copy.board),
                "hand", SlotState(copy.hand),
                "temp", SlotState(copy.temp),
                "bonds", BondsOf(copy.bonds),
                "deployMap", MapState(copy.DeployMap()),
                "liveAfter", KitShared.M(
                    "board", BoardState(ps.board), "hand", SlotState(ps.hand), "temp", SlotState(ps.temp),
                    "bonds", BondsOf(ps.bonds)),
                "liveBefore", liveBefore);
            // 改副本不碰真棋盘
            ((Dictionary<string, object>)copy.board.Get("10,4"))["id"] = "chess_char_1_10_a";
            copy.hand[0]["id"] = "chess_char_1_10_a";
            snap["afterMutation"] = KitShared.M(
                "liveBoard", BoardState(ps.board), "copyBoard", BoardState(copy.board));
            got["default"] = snap;
        }
        // ---- custom -------------------------------------------------------------------------------------------------
        {
            uid = 1;
            var ps = MkPs();
            var b1 = Piece("chess_char_1_03_a");
            var b2 = Piece("chess_char_1_02_a");
            HandPut(ps, b1);
            HandPut(ps, b2);
            HandPut(ps, Piece("chess_char_3_03_a"));
            var board = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["10,4"] = new Dictionary<string, object>(b1, StringComparer.Ordinal),
                ["11,5"] = new Dictionary<string, object>(b2, StringComparer.Ordinal),
            };
            var copy = ps.PreviewPlayer(board);
            got["custom"] = KitShared.M(
                "board", BoardState(copy.board),
                "hand", SlotState(copy.hand),
                "bonds", BondsOf(copy.bonds),
                "deployMap", MapState(copy.DeployMap()),
                "liveBoard", BoardState(ps.board),
                "liveHand", SlotState(ps.hand));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerpreview." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerpreview." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchplayerpreview 对拍 " + count + " 项");
    }
}
