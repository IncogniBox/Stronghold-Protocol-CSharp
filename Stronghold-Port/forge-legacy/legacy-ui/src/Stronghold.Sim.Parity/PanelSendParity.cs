// Stronghold.Sim.Parity / PanelSendParity.cs
//
// ui/extensions.js 的 ctx.session.send 对拍：白名单 / 合并 / 校验 / 重画 / 发送。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelSend(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var results = new List<object>();
            foreach (var item in spec.GetProperty("cases").EnumerateArray())
            {
                var rejected = new List<object>();
                int mergedCalls = 0;
                int changed = 0;
                List<object> sent = null;
                bool hasNet = item[2].GetBoolean();
                bool bad = item[3].GetBoolean();
                bool ok = PanelSessionSend.Send("p/a", FromJson(item[0]), FromJson(item[1]), hasNet,
                    picks =>
                    {
                        mergedCalls++;
                        var merged = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (picks is Dictionary<string, object> pd)
                            foreach (var kv in pd) merged[kv.Key] = kv.Value;
                        else if (picks is List<object> pl)
                            for (int i = 0; i < pl.Count; i++) merged[i.ToString()] = pl[i];
                        merged["char_z"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["skinId"] = "z" };
                        return merged;
                    },
                    _ => bad ? "bad shape" : null,
                    () => changed++,
                    (t, o) => { sent = new List<object> { t, o }; return true; },
                    rejected);
                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = ok, ["refused"] = rejected, ["mergedCalls"] = (double)mergedCalls,
                    ["changed"] = (double)changed, ["sent"] = sent,
                });
            }
            CheckStr("panelsend", Canon(results), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelsend 对拍 " + n + " 项");
        return n;
    }
}
