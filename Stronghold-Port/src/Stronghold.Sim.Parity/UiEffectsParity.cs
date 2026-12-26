// Stronghold.Sim.Parity / UiEffectsParity.cs
//
// public/js/ui/effectsList.js 的 bountyCounterText / effectDesc、ui/lang.js 的 sentText 对拍。
// （0.4 删掉了 ui/bondStrip.js 的 bondBoardKey。）data 查表由 spec 注入。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiEffects(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tables = (Dictionary<string, object>)FromJson(spec.GetProperty("tables"));
            var raw = (Dictionary<string, object>)FromJson(spec.GetProperty("raw"));

            object Lookup(Dictionary<string, object> src, string table, object id)
            {
                if (!(src.TryGetValue(table, out var t) && t is Dictionary<string, object> d)) return null;
                return d.TryGetValue(DataUtils.JsString(id), out var v) ? v : null;
            }
            object LookupTable(string table, object id) => Lookup(tables, table, id);
            object LookupRaw(string table, object id) => Lookup(raw, table, id);

            var counters = spec.GetProperty("counters").EnumerateArray()
                .Select(x => (object)EffectsList.BountyCounterText(
                    x.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(x))).ToList();
            var desc = spec.GetProperty("effects").EnumerateArray()
                .Select(x => (object)EffectsList.EffectDesc((Dictionary<string, object>)FromJson(x), LookupRaw, LookupTable))
                .ToList();
            var sent = spec.GetProperty("sent").EnumerateArray()
                .Select(p => EffectsList.SentText(FromJson(p[0]), FromJson(p[1]), FromJson(p[2]))).ToList();
            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["counter"] = counters, ["desc"] = desc, ["sent"] = sent,
            };
            CheckStr("uieffects", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui effects pure: " + n + " 项");
        return n;
    }
}
