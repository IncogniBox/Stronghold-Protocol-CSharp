// Stronghold.Sim.Parity / EquipHandParity.cs
//
// 上游 0.4 规程装备栏（`config.version.rules.equipHand`）的 PlayerState 对拍：
// stow / handSlot / tempPieces / tempDue / resolveTemp / move / ready 的手牌—装备行分流。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class EquipHandItemPool : IItemPool
    {
        public int Need(string id) => 1;
        public double Left(string id) => 9;
        public bool CanGain(string id) => true;
        public int Owe(string id, double copies) => 0;
        public int Repay(string id, double copies) => 0;
    }

    sealed class EquipHandHost : IMatchHost
    {
        int _uid = 1000;
        public int Round { get; set; } = 7;
        public string Phase { get; set; } = "PREP";
        public int Toasts;
        public readonly EquipHandItemPool itemPool = new EquipHandItemPool();
        public int NextUid() => _uid;
        public void Toast(MatchPlayerState ps, string kind, object message) => Toasts++;
        public IItemPool ItemPool => itemPool;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(null);
    }

    static void CompareEquipHand(string path, string root)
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
        // 规程：config.version.rules.equipHand = true（只改夹具里的副本）
        ((Dictionary<string, object>)data["config"])["version"] =
            KitShared.M("rules", KitShared.M("equipHand", true));
        var gd = new MatchGameData(data, "mode_multi_hard");

        MatchPlayerState Make(out EquipHandHost host)
        {
            host = new EquipHandHost();
            return new MatchPlayerState
            {
                m = host, gd = gd, playerId = "p0", alive = true, isBot = true,
                hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList(),
                temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList(),
            };
        }
        static Dictionary<string, object> Item(double uid, string id = "chess_item_1_01_e_a")
            => KitShared.M("kind", "item", "id", id, "uid", uid);
        static Dictionary<string, object> Chess(double uid, string id = "chess_char_1_03_a")
            => KitShared.M("kind", "chess", "id", id, "uid", uid, "items", new List<object>(), "dir", "RIGHT");
        static List<object> TempLayout(MatchPlayerState ps)
            => ps.temp.Select(p => (object)(p == null ? null
                : new List<object> { KitShared.Get(p, "uid"), KitShared.Get(p, "id") })).ToList();
        static List<object> HandLayout(MatchPlayerState ps)
            => ps.hand.Select(p => (object)(p == null ? null : KitShared.Get(p, "uid"))).ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- 初始 + stow ----
        {
            var ps = Make(out var h);
            got["init"] = KitShared.M("itemSlot", (double)ps.HandSlot("item"),
                "chessSlot", (double)ps.HandSlot("chess"), "tempEmpty", ps.TempEmpty);
            var first = Item(1);
            got["stow.item"] = KitShared.M("ret", ps.Stow(first), "temp", TempLayout(ps),
                "due", ps.TempDue(first));
            got["stow.chess"] = KitShared.M("ret", ps.Stow(Chess(2)), "hand", HandLayout(ps));
            _ = h;
        }
        // ---- 可见行满：第六件装备进隐藏暂存 ----
        {
            var ps = Make(out var h);
            for (int i = 1; i <= 5; i++) ps.Stow(Item(i));
            var hidden = Item(6);
            got["overflow.item"] = KitShared.M("ret", ps.Stow(hidden), "temp", TempLayout(ps),
                "len", (double)ps.temp.Count, "idx", (double)ps.temp.IndexOf(hidden),
                "due", ps.TempDue(hidden),
                "pieces", ps.TempPieces().Select(p => (object)KitShared.Get(p, "uid")).ToList(),
                "empty", ps.TempEmpty, "toasts", (double)h.Toasts);
        }
        // ---- 手牌满：棋子进隐藏暂存 ----
        {
            var ps = Make(out var h);
            for (int i = 1; i <= 5; i++) ps.Stow(Item(i));
            for (int i = 1; i <= 10; i++) ps.Stow(Chess(10 + i));
            var hiddenChess = Chess(30);
            got["overflow.chess"] = KitShared.M("ret", ps.Stow(hiddenChess), "temp", TempLayout(ps),
                "idx", (double)ps.temp.IndexOf(hiddenChess), "due", ps.TempDue(hiddenChess),
                "pieces", ps.TempPieces().Select(p => (object)KitShared.Get(p, "uid")).ToList(),
                "empty", ps.TempEmpty, "toasts", (double)h.Toasts);
        }
        // ---- resolveTemp ----
        {
            var ps = Make(out var h);
            for (int i = 1; i <= 5; i++) ps.Stow(Item(i));
            ps.Stow(Item(6));
            ps.prepsEnded = 1;
            ps.ResolveTemp();
            got["resolve"] = KitShared.M("temp", TempLayout(ps), "len", (double)ps.temp.Count,
                "pieces", ps.TempPieces().Select(p => (object)KitShared.Get(p, "uid")).ToList());
            _ = h;
        }
        // ---- move ----
        {
            var ps = Make(out var h);
            ps.Stow(Item(1));
            ps.Stow(Item(2));
            var bad = ps.Move(1, KitShared.M("area", "hand", "idx", 0.0));
            var swap = ps.Move(1, KitShared.M("area", "temp", "idx", 3.0));
            got["move"] = KitShared.M("bad", KitShared.Get(bad, "error"), "ok", MatchBoard.Truthy(KitShared.Get(swap, "ok")),
                "temp", TempLayout(ps));
            _ = h;
        }
        // ---- ready ----
        {
            var ps = Make(out var h);
            for (int i = 1; i <= 5; i++) ps.Stow(Item(i));
            var ok = ps.SetReady(true);
            got["ready.row"] = KitShared.M("ok", MatchBoard.Truthy(KitShared.Get(ok, "ok")), "ready", ps.ready);
            var p2 = Make(out var h2);
            p2.PutTemp(5, Chess(40));
            var no = p2.SetReady(true);
            got["ready.hidden"] = KitShared.M("ok", MatchBoard.Truthy(KitShared.Get(no, "ok")),
                "error", KitShared.Get(no, "error"), "ready", p2.ready);
            _ = h;
            _ = h2;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("equiphand." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("equiphand." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("equiphand 对拍 " + count + " 项");
    }
}
