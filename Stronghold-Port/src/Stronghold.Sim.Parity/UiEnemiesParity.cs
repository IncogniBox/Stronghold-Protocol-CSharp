// Stronghold.Sim.Parity / UiEnemiesParity.cs
//
// public/js/ui/gameLogic/enemies.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiEnemies(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var enemies = (Dictionary<string, object>)FromJson(spec.GetProperty("enemies"));
            Func<string, Dictionary<string, object>> getEnemy = k
                => enemies.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;

            var groups = new List<object>();
            foreach (var g in spec.GetProperty("groups").EnumerateArray())
                groups.Add(UiEnemies.GroupEnemies(g.ValueKind == JsonValueKind.Null ? null : FromJson(g) as List<object>, getEnemy));

            var stage = FromJson(spec.GetProperty("stage")) as Dictionary<string, object>;
            Dictionary<string, object> Opts(string side, Dictionary<string, object> st) => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["stage"] = st, ["side"] = side,
            };

            var zoneLower = new List<object>
            {
                UiEnemies.PenZoneTiles("lower"),
                UiEnemies.PenZoneTiles("lower"),
            };
            var zoneUpper = new List<object>
            {
                UiEnemies.PenZoneTiles("upper"),
                UiEnemies.PenZoneTiles("upper"),
            };

            var place = new List<object>();
            var placeList = FromJson(spec.GetProperty("place")) as List<object>;
            var place2List = FromJson(spec.GetProperty("place2")) as List<object>;
            place.Add(UiEnemies.PenPlacement(placeList, Opts("L", stage)));
            place.Add(UiEnemies.PenPlacement(placeList, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["stage"] = stage, ["cap"] = 2.0,
            }));
            place.Add(UiEnemies.PenPlacement(place2List, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cap"] = 4.0,
            }));
            place.Add(UiEnemies.PenPlacement(null, Opts("L", stage)));

            var preview = spec.GetProperty("preview").EnumerateArray()
                .Select(p => (object)UiEnemies.PreviewEnemyKey(FromJson(p))).ToList();
            var factions = spec.GetProperty("factions").EnumerateArray()
                .Select(f => (object)UiEnemies.FactionTypes(f.ValueKind == JsonValueKind.Null ? null : FromJson(f) as List<object>))
                .ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pen"] = UiEnemies.PEN, ["group"] = groups,
                ["zoneLower"] = zoneLower, ["zoneUpper"] = zoneUpper,
                ["place"] = place, ["preview"] = preview, ["factions"] = factions,
            };
            CheckStr("uienemies", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui enemies pure: " + n + " 项");
        return n;
    }
}
