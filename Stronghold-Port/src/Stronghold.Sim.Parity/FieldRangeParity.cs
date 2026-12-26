// Stronghold.Sim.Parity / FieldRangeParity.cs
//
// public/js/screens/game/range.js `inspectRange` 的对拍：棋子 / 单位两条入口、准备阶段与快照门、朝向链、
// 召唤物变体 / 补位 / 配置记录、live.range 覆盖与空范围。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareFieldRange(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var cases = new List<object>();
            foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                var chessMap = FromJson(cs.GetProperty("chessMap")) as Dictionary<string, object>;
                var pieces = FromJson(cs.GetProperty("pieces")) as Dictionary<string, object>;
                Func<object, object> getChess = id => id is string key && chessMap != null && chessMap.TryGetValue(key, out var v) ? v : null;
                Func<object, Dictionary<string, object>> getPiece = uid =>
                    uid is string key && pieces != null && pieces.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;

                var res = FieldRange.Inspect(
                    cs.GetProperty("target").ValueKind == JsonValueKind.Null ? null : FromJson(cs.GetProperty("target")) as Dictionary<string, object>,
                    cs.GetProperty("detail").ValueKind == JsonValueKind.Null ? null : FromJson(cs.GetProperty("detail")) as Dictionary<string, object>,
                    getPiece,
                    cs.GetProperty("showPrep").GetBoolean(),
                    FromJson(cs.GetProperty("field")) as Dictionary<string, object>,
                    FromJson(cs.GetProperty("snapshot")),
                    FromJson(cs.GetProperty("live")) as Dictionary<string, object>,
                    FromJson(cs.GetProperty("loadout")) as Dictionary<string, object>,
                    getChess,
                    FromJson(cs.GetProperty("backups")) as Dictionary<string, object>);

                object got = res == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["grid"] = res.grid, ["row"] = res.row, ["col"] = res.col, ["dir"] = res.dir,
                    ["healing"] = res.healing,
                };
                cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(), ["got"] = got,
                });
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases };
            CheckStr("fieldrange", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fieldrange 对拍 " + n + " 项");
        return n;
    }
}
