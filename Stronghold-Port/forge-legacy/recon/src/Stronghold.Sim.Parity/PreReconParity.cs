// Stronghold.Sim.Parity / PreReconParity.cs
//
// screens/preRecon.js 的纯逻辑对拍：activeLoadOpts / reconProtocolRows / normalizeChoice / choiceNames。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePreRecon(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var e in spec.GetProperty("cases").EnumerateArray())
            {
                object val = e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                switch (name)
                {
                    case "loads":
                    {
                        var ids = new List<object>();
                        foreach (var o in PreRecon.ActiveLoadOpts(val))
                            ids.Add(((Dictionary<string, object>)o)["id"]);
                        outs.Add(ids);
                        break;
                    }
                    case "rows":
                    {
                        var o = (Dictionary<string, object>)val;
                        outs.Add(PreRecon.ReconProtocolRows(
                            o.TryGetValue("choices", out var ch) ? ch as Dictionary<string, object> : null,
                            o.TryGetValue("selfId", out var sid) ? sid : null, ToastT));
                        break;
                    }
                    case "norm":
                        outs.Add(PreRecon.NormalizeChoice(val));
                        break;
                    case "names":
                    {
                        var o = (Dictionary<string, object>)val;
                        var enemyMap = FromJson(spec.GetProperty("enemy")) as Dictionary<string, object>;
                        outs.Add(PreRecon.ChoiceNames(
                            o.TryGetValue("choices", out var ch) ? ch : null,
                            o.TryGetValue("id", out var id) ? id : null,
                            k => enemyMap != null && enemyMap.TryGetValue(k, out var rec) ? rec as Dictionary<string, object> : null,
                            ToastT));
                        break;
                    }
                }
            }
            CheckStr("prerecon " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("preRecon 对拍 " + n + " 项");
        return n;
    }
}
