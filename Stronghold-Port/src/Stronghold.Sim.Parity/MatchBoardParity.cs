// Stronghold.Sim.Parity / MatchBoardParity.cs
//
// server/match/board.js 的对拍：官方 13 张地图 × 三个场地的布阵地图、类别、合法格与棋盘助手。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class ThrowingPlaceClass : IPlaceClassSource
    {
        public Dictionary<string, object> FieldRecord(Dictionary<string, object> rec) => throw new Exception("x");
    }

    sealed class StandInPlaceClass : IPlaceClassSource
    {
        public Dictionary<string, object> FieldRecord(Dictionary<string, object> rec)
            => KitShared.M("position", "ALL");
    }

    static void CompareMatchBoard(string root, string path)
    {
        var stages = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "stages.json")));
        var chess = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "chess.json")));
        var tokens = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "tokens.json")));

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static Dictionary<string, object> RectOf(Rect r)
            => KitShared.M("r0", (double)r.r0, "r1", (double)r.r1, "c0", (double)r.c0, "c1", (double)r.c1);
        static List<object> Ints(int[] a) => new List<object> { (double)a[0], (double)a[1] };
        static List<object> Nums(double[] a) => new List<object> { a[0], a[1] };
        static List<object> Pairs(Dictionary<string, string> map)
            => map.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
        static List<object> Cells(List<int[]> list)
            => list.Select(c => (object)new List<object> { (double)c[0], (double)c[1] }).ToList();

        Put("FIELD", RectOf(MatchBoard.FIELD));
        Put("BOARD_ROWS_ABOVE_BOSS", (double)MatchBoard.BOARD_ROWS_ABOVE_BOSS);
        Put("BOSS_MIRROR_COL", (double)MatchBoard.BOSS_MIRROR_COL);
        Put("DEPLOY_FIELDS", MatchBoard.DEPLOY_FIELDS.Cast<object>().ToList());
        Put("tileKey(10,5)", MatchBoard.TileKey(10, 5));
        Put("parseKey(\"10,5\")", Nums(MatchBoard.ParseKey("10,5")));
        Put("pieceDir(UP)", MatchBoard.PieceDir(KitShared.M("dir", "UP")));
        Put("pieceDir(none)", MatchBoard.PieceDir(KitShared.M()));
        Put("pieceDir(bad)", MatchBoard.PieceDir(KitShared.M("dir", "X")));
        Put("parseDir(null)", MatchBoard.ParseDir(null));
        Put("parseDir(LEFT)", MatchBoard.ParseDir("LEFT"));
        Put("parseDir(bad)", MatchBoard.ParseDir("X"));
        Put("inField(9,2)", MatchBoard.InField(9, 2));
        Put("inField(8,2)", MatchBoard.InField(8, 2));
        Put("inField(9,11)", MatchBoard.InField(9, 11));
        Put("fieldTile(bossL,10,8)", Ints(MatchBoard.FieldTile("bossL", 10, 8)));
        Put("boardTileOf(bossR,3,12)", Ints(MatchBoard.BoardTileOf("bossR", 3, 12)));

        // 每张官方地图 × 三个场地
        foreach (var id in stages.Keys.OrderBy(x => x, StringComparer.Ordinal))
        {
            var stage = stages[id] as Dictionary<string, object>;
            foreach (var field in new[] { "normal", "bossL", "bossR" })
                Put("deploy." + id + "." + field, Pairs(MatchBoard.BuildDeployMap(stage, new DeployMapOpts { field = field })));
        }
        string devStageId = stages.Keys.OrderBy(x => x, StringComparer.Ordinal)
            .FirstOrDefault(id => KitShared.Get(stages[id], "devices") is List<object> ds && ds.Count > 0);
        if (devStageId != null)
        {
            var st = stages[devStageId] as Dictionary<string, object>;
            var devices = KitShared.Get(st, "devices") as List<object>;
            var withAlias = devices.Select(d => d as Dictionary<string, object>)
                .FirstOrDefault(d => d != null && KitShared.Get(d, "alias") != null);
            if (withAlias != null)
            {
                string alias = KitShared.Get(withAlias, "alias") as string;
                Put("deploy." + devStageId + ".aliasOff", Pairs(MatchBoard.BuildDeployMap(st,
                    new DeployMapOpts { deviceOverrides = new Dictionary<string, bool> { [alias] = false } })));
                Put("deploy." + devStageId + ".aliasOn", Pairs(MatchBoard.BuildDeployMap(st,
                    new DeployMapOpts { deviceOverrides = new Dictionary<string, bool> { [alias] = true } })));
            }
            Put("deploy." + devStageId + ".tileOverrides", Pairs(MatchBoard.BuildDeployMap(st, new DeployMapOpts
            {
                tileOverrides = new Dictionary<string, string>
                {
                    ["10,4"] = "none", ["10,5"] = "melee", ["9,2"] = "ranged",
                },
            })));
        }
        Put("deploy.null", Pairs(MatchBoard.BuildDeployMap(null)));

        // 类别
        string meleeId = chess.Keys.OrderBy(x => x, StringComparer.Ordinal)
            .FirstOrDefault(id => (KitShared.Get(chess[id], "position") as string ?? "").ToUpperInvariant() == "MELEE");
        string rangedId = chess.Keys.OrderBy(x => x, StringComparer.Ordinal)
            .FirstOrDefault(id => (KitShared.Get(chess[id], "position") as string ?? "").ToUpperInvariant() == "RANGED");
        string tokenOnly = tokens.Keys.OrderBy(x => x, StringComparer.Ordinal)
            .FirstOrDefault(id => KitShared.Get(tokens[id], "rangedTilesOnly") is bool b && b);
        var meleeRec = chess[meleeId] as Dictionary<string, object>;
        var rangedRec = chess[rangedId] as Dictionary<string, object>;
        Put("positionClass(melee)", MatchBoard.PositionClass(meleeRec));
        Put("positionClass(ranged)", MatchBoard.PositionClass(rangedRec));
        Put("positionClass(null)", MatchBoard.PositionClass(null));
        Put("positionClass(token)", tokenOnly == null ? null : MatchBoard.PositionClass(tokens[tokenOnly] as Dictionary<string, object>));
        Put("basePositionClass(melee)", MatchBoard.BasePositionClass(meleeRec));
        Put("basePositionClass(token)", tokenOnly == null ? null : MatchBoard.BasePositionClass(tokens[tokenOnly] as Dictionary<string, object>));
        Put("placeClass(nullPs)", MatchBoard.PlaceClass(null, meleeRec));
        Put("placeClass(standIn)", MatchBoard.PlaceClass(new StandInPlaceClass(), meleeRec));
        Put("placeClass(throws)", MatchBoard.PlaceClass(new ThrowingPlaceClass(), rangedRec));

        // 合法格 / 范围 / 排序
        string stageId = stages.Keys.OrderBy(x => x, StringComparer.Ordinal).First();
        var dmap = MatchBoard.BuildDeployMap(stages[stageId] as Dictionary<string, object>);
        Put("legalTiles(melee)", Cells(MatchBoard.LegalTiles(dmap, "melee")));
        Put("legalTiles(ranged)", Cells(MatchBoard.LegalTiles(dmap, "ranged")));
        Put("legalTiles(all)", Cells(MatchBoard.LegalTiles(dmap, "all")));
        Put("legalTiles(high)", Cells(MatchBoard.LegalTiles(dmap, "high")));
        var firstMelee = MatchBoard.LegalTiles(dmap, "melee")[0];
        var firstRanged = MatchBoard.LegalTiles(dmap, "ranged")[0];
        Put("canPlace(melee@melee)", MatchBoard.CanPlace(dmap, "melee", firstMelee[0], firstMelee[1]));
        Put("canPlace(melee@ranged)", MatchBoard.CanPlace(dmap, "melee", firstRanged[0], firstRanged[1]));
        Put("canPlace(ranged@melee)", MatchBoard.CanPlace(dmap, "ranged", firstMelee[0], firstMelee[1]));
        Put("canPlace(high@ranged)", MatchBoard.CanPlace(dmap, "high", firstRanged[0], firstRanged[1]));
        Put("canPlace(out)", MatchBoard.CanPlace(dmap, "all", 0, 0));

        var grid = new List<object>
        {
            KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0), KitShared.L(1.0, 0.0),
            KitShared.L(-1.0, 0.0), KitShared.L("1", "2"),
        };
        foreach (var dir in new[] { "UP", "RIGHT", "DOWN", "LEFT" })
            Put("ownerRangeKeys(" + dir + ")", MatchBoard.OwnerRangeKeys(grid, 10, 5, dir)
                .OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());
        Put("ownerRangeKeys(null)", MatchBoard.OwnerRangeKeys(null, 10, 5, "RIGHT")
            .OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());

        var board = new List<KeyValuePair<string, Dictionary<string, object>>>
        {
            new KeyValuePair<string, Dictionary<string, object>>("10,4", KitShared.M("id", "a")),
            new KeyValuePair<string, Dictionary<string, object>>("12,2", KitShared.M("id", "b")),
            new KeyValuePair<string, Dictionary<string, object>>("9,10", KitShared.M("id", "c")),
            new KeyValuePair<string, Dictionary<string, object>>("10,4b", KitShared.M("id", "d")),
        };
        Put("boardOrder", MatchBoard.BoardOrder(board)
            .Select(e => (object)KitShared.M("r", e.r, "c", e.c, "id", KitShared.Get(e.piece, "id")))
            .ToList());

        var tiles = new List<Dictionary<string, object>>
        {
            KitShared.M("key", "10,4"), KitShared.M("key", "9,2", "dir", "UP"),
            KitShared.M("key", "11,7"), KitShared.M("key", "0,0"),
        };
        Put("mergeTile(none)", MatchBoard.MergeTile(tiles));
        Put("mergeTile(some)", MatchBoard.MergeTile(tiles, (r, c) => c == 7));
        Put("mergeTile(out)", MatchBoard.MergeTile(new List<Dictionary<string, object>> { KitShared.M("key", "0,0") }));
        Put("mergeTile(empty)", MatchBoard.MergeTile(new List<Dictionary<string, object>>()));

        Put("freeSlot", (double)MatchBoard.FreeSlot(new List<object> { null, 1.0, null }));
        Put("freeSlot(full)", (double)MatchBoard.FreeSlot(new List<object> { 1.0, 2.0 }));
        Put("countFree", (double)MatchBoard.CountFree(new List<object> { null, 1.0, null }));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchboard." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchboard." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchboard 对拍 " + n + " 项");
    }
}
