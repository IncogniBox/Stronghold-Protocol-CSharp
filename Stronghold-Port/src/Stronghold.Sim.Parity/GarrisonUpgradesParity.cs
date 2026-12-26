// Stronghold.Sim.Parity / GarrisonUpgradesParity.cs
//
// 上游 0.4 `shared/garrisonUpgrades.js` 的对拍：`garrisonUpgradeKey` 与 `nextGarrisonUpgrade`。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareGarrisonUpgrades(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var keys = new List<object>();
            foreach (var k in spec.GetProperty("keys").EnumerateArray())
            {
                var g = k.GetProperty("g").ValueKind == JsonValueKind.Null
                    ? null : FromJson(k.GetProperty("g")) as Dictionary<string, object>;
                var baseEl = k.GetProperty("baseId");
                string baseId = baseEl.ValueKind == JsonValueKind.Null ? null : baseEl.GetString();
                keys.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["g"] = g, ["baseId"] = baseId,
                    ["out"] = ContentGarrisonsMeta.UpgradeKeyOf(g, baseId),
                });
            }

            var gifts = new List<object>();
            foreach (var g in spec.GetProperty("gifts").EnumerateArray())
            {
                var bb = g.GetProperty("bb").ValueKind == JsonValueKind.Null
                    ? null : FromJson(g.GetProperty("bb")) as Dictionary<string, object>;
                object fired = FromJson(g.GetProperty("fired"));
                var garrison = new Dictionary<string, object>(StringComparer.Ordinal) { ["bb"] = bb };
                gifts.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bb"] = bb, ["fired"] = fired,
                    ["out"] = ContentGarrisonsMeta.UpgradeGive(garrison, fired),
                });
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["keys"] = keys, ["gifts"] = gifts };
            CheckStr("garrisonupgrades", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("garrisonupgrades 对拍 " + n + " 项");
        return n;
    }
}
