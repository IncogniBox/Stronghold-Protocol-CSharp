// Stronghold.Sim.Parity / ResultViewParity.cs
//
// screens/result.js 的纯逻辑对拍：resultBonds / STAT_ROWS / StatRowsOf。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareResultView(string path)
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
                if (name == "bonds")
                {
                    var o = (Dictionary<string, object>)FromJson(e);
                    var recs = o.TryGetValue("recs", out var r) ? r as Dictionary<string, object> : null;
                    object bonds = o.TryGetValue("bonds", out var b) ? b : null;
                    outs.Add(ResultView.ResultBonds(bonds,
                        id => recs != null && recs.TryGetValue(id, out var rec) ? rec as Dictionary<string, object> : null));
                }
                else
                {
                    outs.Add(ResultView.StatRowsOf(FromJson(e) as Dictionary<string, object>));
                }
            }
            CheckStr("result " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("result 对拍 " + n + " 项");
        return n;
    }
}
