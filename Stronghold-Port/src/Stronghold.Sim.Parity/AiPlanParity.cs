// Stronghold.Sim.Parity / AiPlanParity.cs
//
// 上游 0.4 `server/match/aiPlan.js` 纯函数对拍（第 724r 批）：validPlan / validNote / validUsage / planMain。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareAiPlan(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var raw = new Dictionary<string, object>(StringComparer.Ordinal)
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
        };
        var gd = new MatchGameData(raw, "mode_multi_hard");
        var regConfig = new Dictionary<string, object>(
            (Dictionary<string, object>)raw["config"], StringComparer.Ordinal)
        {
            ["version"] = KitShared.M("rules", KitShared.M("bondDraw", "regulation")),
        };
        var regData = new Dictionary<string, object>(raw, StringComparer.Ordinal) { ["config"] = regConfig };
        var gdReg = new MatchGameData(regData, "mode_multi_hard");

        Dictionary<string, object> Plan(params (string id, double pr)[] bonds)
            => KitShared.M("bonds", bonds.Select(b => (object)KitShared.M("id", b.id, "priority", b.pr)).ToList());

        var got = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["valid.empty"] = AiPlan.ValidPlan(new Dictionary<string, object>(StringComparer.Ordinal)),
            ["valid.buy"] = AiPlan.ValidPlan(KitShared.M("buy", new List<object> { "a" })),
            ["valid.buyString"] = AiPlan.ValidPlan(KitShared.M("buy", "a")),
            ["valid.bonds"] = AiPlan.ValidPlan(Plan(("sargonShip", 5))),
            ["valid.bondsZero"] = AiPlan.ValidPlan(Plan(("sargonShip", 0))),
            ["valid.economy"] = AiPlan.ValidPlan(KitShared.M("economy", KitShared.M("level", 6.0))),
            ["valid.economyHigh"] = AiPlan.ValidPlan(KitShared.M("economy", KitShared.M("level", 7.0))),
            ["valid.holdNoWhy"] = AiPlan.ValidPlan(KitShared.M("economy", KitShared.M("holdLevel", true))),
            ["valid.equip"] = AiPlan.ValidPlan(KitShared.M("items",
                KitShared.M("equip", new List<object> { KitShared.M("id", "a", "target", "b") }))),
            ["valid.placement"] = AiPlan.ValidPlan(KitShared.M("placements",
                new List<object> { KitShared.M("id", "a", "row", 12.0, "col", 10.0, "dir", "UP") })),
            ["valid.placementBad"] = AiPlan.ValidPlan(KitShared.M("placements",
                new List<object> { KitShared.M("id", "a", "row", 13.0, "col", 0.0) })),
            ["valid.choice"] = AiPlan.ValidPlan(KitShared.M("choice", "a12")),
            ["valid.choiceBad"] = AiPlan.ValidPlan(KitShared.M("choice", "b1")),
            ["note.none"] = AiPlan.ValidNote(null),
            ["note.max"] = AiPlan.ValidNote(new string('x', 300)),
            ["note.over"] = AiPlan.ValidNote(new string('x', 301)),
            ["usage.none"] = AiPlan.ValidUsage(null),
            ["usage.ok"] = AiPlan.ValidUsage(KitShared.M("inputTokens", 1.0, "outputTokens", 2.0)),
            ["usage.frac"] = AiPlan.ValidUsage(KitShared.M("inputTokens", 1.5)),
            ["usage.extra"] = AiPlan.ValidUsage(KitShared.M("foo", 1.0)),
            ["main.top"] = AiPlan.PlanMain(Plan(("sargonShip", 3), ("kjeragShip", 5)), gd, _ => true),
            ["main.reverse"] = AiPlan.PlanMain(Plan(("kjeragShip", 1), ("sargonShip", 5)), gd, _ => true),
            ["main.none"] = AiPlan.PlanMain(Plan(), gd, _ => true),
            ["main.regBlocked"] = AiPlan.PlanMain(Plan(("sargonShip", 5), ("kjeragShip", 4)), gdReg, _ => false),
            ["main.regOpen"] = AiPlan.PlanMain(Plan(("sargonShip", 5), ("kjeragShip", 4)), gdReg, _ => true),
        };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("aiplan." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("aiplan." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("aiplan 对拍 " + count + " 项");
    }
}
