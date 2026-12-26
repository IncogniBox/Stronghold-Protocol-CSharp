// Stronghold.Sim.Parity / ContentMetaParity.cs
//
// content 聚合入口 registerMeta 的对拍：bonds（support → core → addon）→ bands → garrisons → items → choices。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object RegistrySnap(Dictionary<string, Dictionary<string, object>> map)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in map.OrderBy(k => k.Key, StringComparer.Ordinal))
            outp[kv.Key] = kv.Value.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList();
        return outp;
    }

    static void CompareContentMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "cm.register":
                {
                    var tables = ChoicesTables(root);
                    var registry = Content.RegisterAllMeta(new MetaRegistry(), tables);
                    var counts = KitShared.M(
                        "globals", (double)registry.globals.Count, "bonds", (double)registry.bonds.Count,
                        "garrisons", (double)registry.garrisons.Count, "items", (double)registry.items.Count,
                        "bands", (double)registry.bands.Count, "choices", (double)registry.choices.Count);
                    got = KitShared.M(
                        "globals", RegistrySnap(registry.globals),
                        "bonds", RegistrySnap(registry.bonds),
                        "garrisons", RegistrySnap(registry.garrisons),
                        "items", RegistrySnap(registry.items),
                        "bands", RegistrySnap(registry.bands),
                        "choices", RegistrySnap(registry.choices),
                        "counts", counts);
                    break;
                }
                default:
                    Fail("contentmeta: 未知场景 " + name);
                    continue;
            }
            CheckStr("contentmeta " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("content meta: " + n + " 项");
    }
}
