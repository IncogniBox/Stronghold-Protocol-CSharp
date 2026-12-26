// Stronghold.Sim.Parity / SpecResultParity.cs
//
// sim/spec.js 尾部的 resultDigest / compactResult / fitResult 对拍（含 JSON 数字格式与帧预算裁剪）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> SpecResultFull()
    {
        var mods = KitShared.M(
            "z", 1e-7, "y", 1e21, "s", "ok", "b", true, "n", null, "bad", double.NaN,
            "longkey_0123456789012345678901234567890123456789", 1.0);
        var leaked = KitShared.L(
            KitShared.M("enemyKey", "e1", "lpr", 12.5, "counted", false, "uniteRuntime", true,
                "sourcePlayerId", "p2", "tag", "T", "mods", mods),
            KitShared.M("enemyKey", "bad key!"),
            KitShared.M("enemyKey", "e2", "lpr", -5.0, "mods", KitShared.M("x", 1.0)));
        var unitsEnd = KitShared.L(
            KitShared.M("uid", 0.0, "defId", "bad key!", "hpPct", 2.0, "sp", 1e9, "skillActive", 1.0, "alive", false),
            KitShared.M("uid", 2.5, "defId", "chess_a", "hpPct", -1.0, "sp", -3.0),
            KitShared.M("uid", 3.0, "defId", "chess_b", "hpPct", 0.5, "sp", 12.34567, "skillActive", true, "alive", true),
            null);
        var unitStats = KitShared.L(
            KitShared.M("uid", 3.0, "defId", "chess_b", "kind", "operator", "dmg", -3.0, "kills", 2.9,
                "heal", 10.5, "taken", 4.4, "attacks", 4.7),
            KitShared.M("uid", 4.0, "defId", "bad key!", "kind", 123.0),
            null);
        var p1 = KitShared.M(
            "killed", 3.7, "total", 5.0, "perfect", true, "coins", 12.34567,
            "layerGains", KitShared.M("yanShip", 1.23456, "visiShip", 0.0, "bad key!", 3.0, "deputShip", 20000.0),
            "leaked", leaked,
            "damageDealt", 100.6, "bossDamage", -5.5, "healingDone", 7.4, "deaths", 1.9,
            "unitsEnd", unitsEnd, "unitStats", unitStats,
            "marks", KitShared.M("a", "x", "b", 2.0, "c", null, "d", KitShared.M("deep", 1.0)),
            "resolved", 4.6);
        return KitShared.M(
            "reason", "cleared", "time", 61.23456, "killed", 8.0, "total", 10.0, "errors", 2.0, "resolved", 9.0,
            "perPlayer", KitShared.M(
                "p1", p1,
                "p2", KitShared.M("killed", 1.0, "total", 2.0, "leaked", new List<object>(),
                    "unitsEnd", new List<object>(), "unitStats", new List<object>()),
                "p3", KitShared.M("killed", 0.0, "total", 2.0),
                "p4", KitShared.M("killed", 2.0, "total", 3.0),
                "p5", KitShared.M("killed", 9.0, "total", 9.0)),
            "unspawned", KitShared.L(
                KitShared.M("enemyKey", "e9", "time", 12.5, "sourcePlayerId", "p1", "tag", "x"),
                KitShared.M("enemyKey", "bad key!", "time", 1e7),
                KitShared.M("time", 1.0)));
    }

    static Dictionary<string, object> SpecResultWeird() => KitShared.M(
        "reason", "nope", "time", "42.5", "killed", "7", "total", null,
        "perPlayer", KitShared.M("p1", KitShared.M(
            "killed", "3", "coins", "1.5", "layerGains", null, "leaked", "x", "unitsEnd", "y", "unitStats", "z")));

    static Dictionary<string, object> SpecResultCase(string label, object res)
    {
        var compact = Spec.CompactResult(res);
        return KitShared.M(
            "label", label,
            "digest", Spec.ResultDigest(res),
            "compact", compact,
            "fit200", Spec.FitResult(compact, false, 200),
            "fit800", Spec.FitResult(compact, false, 800, "b1"),
            "fitBoss", Spec.FitResult(compact, true, 200));
    }

    static void CompareSpecResult(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "spec.digest":
                {
                    got = KitShared.L(
                        SpecResultCase("full", SpecResultFull()),
                        SpecResultCase("weird", SpecResultWeird()),
                        SpecResultCase("null", null),
                        SpecResultCase("empty", new Dictionary<string, object>()));
                    break;
                }
                default:
                    Fail("specresult: 未知场景 " + name);
                    continue;
            }
            CheckStr("specresult " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("spec result: " + n + " 项");
    }
}
