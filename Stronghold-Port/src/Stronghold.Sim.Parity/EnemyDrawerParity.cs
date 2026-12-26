// Stronghold.Sim.Parity / EnemyDrawerParity.cs
//
// ui/enemyDrawer.js 的纯助手对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareEnemyDrawer(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var bosses = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("bosses").EnumerateObject())
                bosses[p.Name] = (Dictionary<string, object>)FromJson(p.Value);
            var enemies = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("enemies").EnumerateObject())
                enemies[p.Name] = (Dictionary<string, object>)FromJson(p.Value);
            var types = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("types").EnumerateObject())
                types[p.Name] = (Dictionary<string, object>)FromJson(p.Value);

            Func<string, Dictionary<string, object>> getBoss = id => bosses.TryGetValue(id, out var v) ? v : null;
            Func<string, Dictionary<string, object>> getEnemy = id => enemies.TryGetValue(id, out var v) ? v : null;
            Func<string, Dictionary<string, object>> getType = id => types.TryGetValue(id, out var v) ? v : null;

            var totals = spec.GetProperty("rows").EnumerateArray()
                .Select(r => (object)EnemyDrawer.TotalCount(FromJson(r))).ToList();

            var bossOut = spec.GetProperty("pubs").EnumerateArray()
                .Select(p => EnemyDrawer.Boss(FromJson(p), getBoss, getEnemy)).ToList();

            var tags = spec.GetProperty("tags").EnumerateArray()
                .Select(x => (object)EnemyDrawer.TagLabel(FromJson(x))).ToList();

            var factions = spec.GetProperty("factions").EnumerateArray()
                .Select(x => (object)EnemyDrawer.FactionLabel(FromJson(x), getType)).ToList();

            var ranks = spec.GetProperty("ranks").EnumerateArray()
                .Select(x => (object)EnemyDrawer.RankClass(FromJson(x))).ToList();

            var rounds = spec.GetProperty("rounds").EnumerateArray()
                .Select(r => EnemyDrawer.RoundLabel(KitShared.M("round", FromJson(r)))).ToList();

            var headers = spec.GetProperty("headers").EnumerateArray()
                .Select(h => (object)EnemyDrawer.HeaderLine(FromJson(h[0]), h[1].GetDouble())).ToList();

            var chips = spec.GetProperty("chipRows").EnumerateArray()
                .Select(r => (object)EnemyDrawer.RowChips(FromJson(r), getType)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["totals"] = totals, ["bosses"] = bossOut, ["tags"] = tags, ["factions"] = factions,
                ["ranks"] = ranks, ["rounds"] = rounds, ["headers"] = headers, ["chips"] = chips,
            };
            CheckStr("enemydrawer", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("enemydrawer 对拍 " + n + " 项");
        return n;
    }
}
