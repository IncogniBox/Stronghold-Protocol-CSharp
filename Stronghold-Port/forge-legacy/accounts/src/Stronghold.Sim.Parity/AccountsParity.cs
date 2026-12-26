// Stronghold.Sim.Parity / AccountsParity.cs
//
// ui/accounts.js 的 viewOf / storeRows 与 ui/reconTrain.js 的 prev / pieces / ready 对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareAccounts(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var outs = new List<object>();
            foreach (var e in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                object val = e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                switch (name)
                {
                    case "view": outs.Add(Accounts.ViewOf(val)); break;
                    case "store":
                    {
                        var cache = new Dictionary<string, object>(StringComparer.Ordinal);
                        var perOps = new List<object>();
                        foreach (var op in ((Dictionary<string, object>)val)["ops"] as List<object>)
                        {
                            var o = (Dictionary<string, object>)op;
                            var ids = o["ids"] as List<object> ?? new List<object>();
                            perOps.Add(Accounts.StoreRows(cache, ids, o.TryGetValue("rows", out var r) ? r : null));
                        }
                        outs.Add(perOps);
                        break;
                    }
                }
            }
            CheckStr("accounts " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("accounts 对拍 " + n + " 项");
        return n;
    }
}
