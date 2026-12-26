// Stronghold.Sim.Parity / GroundPathsParity.cs
//
// groundPaths.js 的对拍：每个官方关卡重算路径（无装置 / 有装置）与部署格，并与 data/stages.json 的构建期结果对照；
// 另含插件波次额外路线的过滤规则。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object PathsSnap(Dictionary<string, List<Cell>> paths)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in paths)
            outp[kv.Key] = kv.Value.Select(c => (object)KitShared.L((double)c.r, (double)c.c)).ToList();
        return outp;
    }

    static void CompareGroundPaths(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var tables = PlayersDataTables(root);
        var stages = (Dictionary<string, object>)tables["stages"];
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            if (name == "gp.routes")
            {
                var stage = (Dictionary<string, object>)stages[stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First()];
                var routes = new List<Dictionary<string, object>>
                {
                    KitShared.M("motion", "WALK", "start", KitShared.L(10.0, 3.0), "end", KitShared.L(10.0, 7.0)),
                    KitShared.M("motion", "FLY", "start", KitShared.L(0.0, 0.0), "end", KitShared.L(18.0, 20.0)),
                    KitShared.M("motion", "WALK", "start", KitShared.L(0.0, 0.0), "end", KitShared.L(5.0, 8.0)),
                };
                var r = GroundPaths.Compute(stage, routes);
                got = KitShared.M(
                    "groundPaths", PathsSnap(r.paths),
                    "groundPathsWithDevices", PathsSnap(r.withDevices),
                    "keys", r.paths.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                    "keysWithDevices", r.withDevices.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList());
            }
            else if (name.StartsWith("gp.", StringComparison.Ordinal))
            {
                var stage = (Dictionary<string, object>)stages[name.Substring(3)];
                var r = GroundPaths.Compute(stage);
                var pathsSnap = PathsSnap(r.paths);
                var withSnap = PathsSnap(r.withDevices);
                var tiles = GroundPaths.ComputeDeployTiles(stage);
                got = KitShared.M(
                    "groundPaths", pathsSnap,
                    "groundPathsWithDevices", withSnap,
                    "deployTiles", tiles,
                    "officialPaths", stage.TryGetValue("groundPaths", out var op) ? op : null,
                    "officialWithDevices", stage.TryGetValue("groundPathsWithDevices", out var ow) ? ow : null,
                    "officialDeployTiles", stage.TryGetValue("deployTiles", out var ot) ? ot : null,
                    "officialMatch", Canon(pathsSnap) == Canon(stage.TryGetValue("groundPaths", out var op2) ? op2 : null),
                    "officialWithDevicesMatch", Canon(withSnap) == Canon(stage.TryGetValue("groundPathsWithDevices", out var ow2) ? ow2 : null),
                    "officialTilesMatch", Canon(tiles) == Canon(stage.TryGetValue("deployTiles", out var ot2) ? ot2 : null));
            }
            else
            {
                Fail("groundpaths: 未知场景 " + name);
                continue;
            }
            CheckStr("groundpaths " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("groundpaths: " + n + " 项");
    }
}
