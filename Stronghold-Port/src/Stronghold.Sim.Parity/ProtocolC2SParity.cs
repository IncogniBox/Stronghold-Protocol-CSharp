// Stronghold.Sim.Parity / ProtocolC2SParity.cs
//
// shared/protocol.js 的 C2S 表与 validateC2S 对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> C2SObjList(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();

    static int CompareProtocolC2S(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var meta = new List<object>();
        foreach (var c in spec.GetProperty("C2S").EnumerateArray())
        {
            var type = c.GetProperty("type").GetString();
            var s = ProtocolC2S.C2S[type];
            meta.Add(KitShared.M("type", type,
                "fields", C2SObjList(s.Fields.Select(f => f.Key)),
                "optional", C2SObjList(s.Optional)));
        }
        CheckStr("protocolc2s.C2S", Canon(meta), outs.GetProperty("C2S").GetString());
        n++;

        CheckStr("protocolc2s.S2C", Canon(C2SObjList(ProtocolC2S.S2C)), outs.GetProperty("S2C").GetString());
        n++;
        CheckStr("protocolc2s.EV", Canon(ProtocolC2S.EV), outs.GetProperty("EV").GetString());
        n++;

        var cases = new List<object>();
        foreach (var c in spec.GetProperty("cases").EnumerateArray())
        {
            var msg = FromJson(c.GetProperty("msg"));
            cases.Add(KitShared.M("msg", msg, "out", ProtocolC2S.ValidateC2S(msg)));
        }
        CheckStr("protocolc2s.cases", Canon(cases), outs.GetProperty("cases").GetString());
        n++;

        Console.WriteLine("protocolC2S 对拍 " + n + " 组（" + cases.Count + " 条消息）");
        return n;
    }
}
