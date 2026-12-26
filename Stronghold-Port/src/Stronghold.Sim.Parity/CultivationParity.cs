// Stronghold.Sim.Parity / CultivationParity.cs
//
// screens/cultivation.js 的纯逻辑对拍：cultivateName / cultivateDesc / potentialEditable / cultivationView。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareCultivation(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var ns = spec.GetProperty("ns").EnumerateArray().Select(FromJson).ToList();

            Func<JsonElement, Func<string, Dictionary<string, object>>> LookupOf = effectsEl =>
            {
                var table = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
                if (effectsEl.TryGetProperty("effects", out var eff) && eff.ValueKind == JsonValueKind.Object)
                    foreach (var p in eff.EnumerateObject())
                        table[p.Name] = FromJson(p.Value) as Dictionary<string, object>;
                return id => table.TryGetValue(id, out var rec) ? rec : null;
            };
            var withEffects = LookupOf(spec.GetProperty("effects"));
            var withoutEffects = LookupOf(spec.GetProperty("noEffects"));
            var chess = FromJson(spec.GetProperty("chess")) as Dictionary<string, object>;

            var namesWith = ns.Select(x => (object)Cultivation.CultivateName(x, withEffects)).ToList();
            var descsWith = ns.Select(x => (object)Cultivation.CultivateDesc(x, withEffects)).ToList();
            var namesWithout = ns.Select(x => (object)Cultivation.CultivateName(x, withoutEffects)).ToList();
            var descsWithout = ns.Select(x => (object)Cultivation.CultivateDesc(x, withoutEffects)).ToList();

            var edits = spec.GetProperty("edits").EnumerateArray().Select(e =>
            {
                object id = e[0].ValueKind == JsonValueKind.Null ? null : e[0].GetString();
                var tables = e[1].ValueKind == JsonValueKind.Null ? chess : FromJson(e[1]) as Dictionary<string, object>;
                return (object)Cultivation.PotentialEditable(id as string, tables);
            }).ToList();

            var views = spec.GetProperty("views").EnumerateArray().Select(v =>
            {
                object id = v[0].ValueKind == JsonValueKind.Null ? null : v[0].GetString();
                object ops = FromJson(v[1]);
                var tables = v[2].ValueKind == JsonValueKind.Null ? chess : FromJson(v[2]) as Dictionary<string, object>;
                return (object)Cultivation.CultivationView(id as string, ops, tables);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["namesWith"] = namesWith, ["descsWith"] = descsWith,
                ["namesWithout"] = namesWithout, ["descsWithout"] = descsWithout,
                ["edits"] = edits, ["views"] = views,
            };
            CheckStr("cultivation", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("cultivation 对拍 " + n + " 项");
        return n;
    }
}
