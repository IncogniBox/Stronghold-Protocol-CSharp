// Stronghold.Sim.Parity / EnabledParity.cs
//
// shared/enabled.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSharedEnabled(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var decls = new List<object>();
            foreach (var d in spec.GetProperty("decls").EnumerateArray())
                decls.Add(d.GetProperty("declared").GetBoolean()
                    ? Enabled.ParseEnabledDecl(FromJson(d.GetProperty("raw")))
                    : Enabled.ParseEnabledDecl(null, false));
            var packs = spec.GetProperty("manifests").EnumerateArray()
                .Select(m => (object)Enabled.PackEnabled(
                    m.ValueKind == JsonValueKind.Null ? null : FromJson(m) as Dictionary<string, object>))
                .ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["constants"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bad"] = Enabled.ENABLED_BAD_SHAPE, ["skip"] = Enabled.ENABLED_SKIP_CODE,
                    ["field"] = Enabled.ENABLED_FIELD,
                },
                ["decls"] = decls, ["packs"] = packs,
            };
            CheckStr("sharedenabled", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shared enabled pure: " + n + " 项");
        return n;
    }
}
