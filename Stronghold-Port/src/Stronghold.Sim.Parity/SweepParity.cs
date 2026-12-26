// Stronghold.Sim.Parity / SweepParity.cs
//
// screens/sweep.js 的纯逻辑对拍：enemyGrade / codexEnemies / bossEnemyKeys。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSweep(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var specEl = c.GetProperty("spec");
            List<object> levels = specEl.TryGetProperty("levels", out var levelsEl)
                ? FromJson(levelsEl) as List<object> : null;
            var outs = new List<object>();
            foreach (var e in specEl.GetProperty("cases").EnumerateArray())
            {
                if (name == "grade")
                {
                    object key = e.GetProperty("key").ValueKind == JsonValueKind.Null ? null : FromJson(e.GetProperty("key"));
                    object v = e.GetProperty("v").ValueKind == JsonValueKind.Null ? null : FromJson(e.GetProperty("v"));
                    var caseLevels = e.TryGetProperty("levels", out var caseLevelsEl) && caseLevelsEl.ValueKind != JsonValueKind.Null
                        ? FromJson(caseLevelsEl) as List<object> : levels;
                    outs.Add(Sweep.EnemyGrade(key, v, caseLevels));
                }
                else if (name == "codex")
                {
                    object val = e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                    var list = val is Dictionary<string, object> d ? d.TryGetValue("list", out var l) ? l : null : null;
                    var keys = new List<object>();
                    foreach (var item in Sweep.CodexEnemies(list))
                        keys.Add(((Dictionary<string, object>)item).TryGetValue("key", out var k) ? k : null);
                    outs.Add(keys);
                }
                else
                {
                    var boss = e.ValueKind == JsonValueKind.Null ? null : FromJson(e) as Dictionary<string, object>;
                    outs.Add(Sweep.BossEnemyKeys(boss));
                }
            }
            CheckStr("sweep " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("sweep 对拍 " + n + " 项");
        return n;
    }
}
