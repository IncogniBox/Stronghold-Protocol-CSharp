// Stronghold.Sim.Parity / MatchBootstrapParity.cs
//
// server/match/Match.js 构造器的纯装配对拍（第 634 批）：三个场景（coop / solo / variant）的
// 选项归一化、派生标量、随机流、抽图与禁用抽签、布局与整备区容量、助战供给、共享池。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;
using Ctx = System.Collections.Generic.Dictionary<string, object>;

static partial class Program
{
    static List<object> SeatsOf(int n, int botsFrom)
        => Enumerable.Range(0, n).Select(i => (object)KitShared.M(
            "seat", (double)i, "playerId", "p" + i, "name", "P" + i,
            "isBot", i >= botsFrom, "connected", true)).ToList();

    static void CompareMatchBootstrap(string path, string root)
    {
        Ctx Load(string file)
            => (Ctx)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", file)));
        var data = new Ctx(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"), ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"), ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"), ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"), ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"), ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"), ["garrisons"] = Load("garrisons.json"),
            ["choices"] = Load("choices.json"),
        };

        Ctx OptionsOf(string name)
        {
            switch (name)
            {
                case "coop":
                    return KitShared.M("seats", SeatsOf(4, 0), "mode", "coop", "difficulty", "NORMAL",
                        "data", data, "seed", 12345.0);
                case "solo":
                    return KitShared.M("seats", SeatsOf(2, 1), "mode", "solo", "difficulty", "HARD",
                        "data", data, "seed", 777.0);
                case "variant":
                    return KitShared.M("seats", SeatsOf(5, 2), "mode", "coop", "difficulty", "NORMAL",
                        "seatCap", 20.0, "seed", 4242.0,
                        "timerScale", 2.0, "combatSpeed", 3.0, "botRehearsal", 5.0,
                        "dev", true, "aiPicksLast", true, "matchNo", 3.0,
                        "data", data,
                        "mods", KitShared.M("digest", new string('x', 64), "packs", new List<object>
                        {
                            KitShared.M("id", "pk_b",
                                "variants", new List<object>
                                {
                                    KitShared.M("axis", "form", "default", "elite"),
                                },
                                "behaviour", new List<object>()),
                            KitShared.M("id", "pk_a",
                                "variants", new List<object>(),
                                "behaviour", new List<object>
                                {
                                    KitShared.M("switch", "morphPairing", "option", "plus"),
                                }),
                        }));
                default:
                    return null;
            }
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            var opts = OptionsOf(name);
            if (opts == null)
            {
                Fail("matchbootstrap." + name + " (missing scenario)");
                continue;
            }
            var got = MatchBootstrap.Run(opts, data);
            string have = Canon(got);
            if (have != want) Fail("matchbootstrap." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbootstrap 对拍 " + count + " 项");
    }
}
