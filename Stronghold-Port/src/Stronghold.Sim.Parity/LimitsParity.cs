// Stronghold.Sim.Parity / LimitsParity.cs
//
// shared/plugins/limits.js 的对拍：常量 / dataBound / boundedCount / isStepKey。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLimits(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PLUGIN_SPAWN_ENTRIES"] = PluginLimits.PLUGIN_SPAWN_ENTRIES,
            ["PLUGIN_SPAWN_TOTAL"] = PluginLimits.PLUGIN_SPAWN_TOTAL,
            ["PLUGIN_ACTION_UNITS"] = PluginLimits.PLUGIN_ACTION_UNITS,
            ["PLUGIN_OFFER_SLOTS"] = PluginLimits.PLUGIN_OFFER_SLOTS,
            ["PLUGIN_OFFERS_MAX_WINDOW_SEC"] = PluginLimits.PLUGIN_OFFERS_MAX_WINDOW_SEC,
            ["PLUGIN_OFFERS_PER_PLUGIN"] = PluginLimits.PLUGIN_OFFERS_PER_PLUGIN,
            ["PLUGIN_TIMES_MAX"] = PluginLimits.PLUGIN_TIMES_MAX,
            ["PLUGIN_GAIN_COUNT_MAX"] = PluginLimits.PLUGIN_GAIN_COUNT_MAX,
            ["PLUGIN_GAIN_COUNT_KEYS"] = PluginLimits.PLUGIN_GAIN_COUNT_KEYS,
            ["PLUGIN_BOUND_FACTOR"] = PluginLimits.PLUGIN_BOUND_FACTOR,
            ["PLUGIN_BOUND_FLOOR"] = PluginLimits.PLUGIN_BOUND_FLOOR,
        };
        CheckStr("limits.constants", Canon(constants), spec.GetProperty("constants").GetString());
        n++;

        foreach (var c in spec.GetProperty("bounds").EnumerateArray())
        {
            CheckStr("limits.dataBound", Canon(PluginLimits.DataBound(FromJson(c.GetProperty("v")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("counts").EnumerateArray())
        {
            var got = PluginLimits.BoundedCount(FromJson(c.GetProperty("value")),
                c.GetProperty("max").GetDouble(), c.GetProperty("fallback").GetDouble());
            CheckStr("limits.boundedCount", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("keys").EnumerateArray())
        {
            CheckStr("limits.isStepKey", Canon(PluginLimits.IsStepKey(FromJson(c.GetProperty("key")))),
                c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("limits pure: " + n + " 项");
        return n;
    }
}
