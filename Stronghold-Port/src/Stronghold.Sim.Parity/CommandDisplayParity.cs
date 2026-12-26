// Stronghold.Sim.Parity / CommandDisplayParity.cs
//
// 上游 0.4 `shared/commandDisplay.js` 的对拍：指令行、被替换的盟约效果行、保留的起始被动行、
// 准备计数挂载与 `commandDisplayText` 的占位符清理。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareCommandDisplay(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var effects = FromJson(spec.GetProperty("effects")) as Dictionary<string, object>;
            object EffectOf(string id)
                => id != null && effects != null && effects.TryGetValue(id, out var v) ? v : null;

            var cases = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var o = FromJson(cs.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
                object Get(string k) => o.TryGetValue(k, out var v) ? v : null;
                object outp = CommandDisplay.Effects(
                    Get("bands"), Get("originalBandId") as string, Get("commandEffectId") as string,
                    EffectOf, Get("progress"), Get("commandType") as string,
                    Get("bonds"), Get("bondStates"), Get("effectOverrides"));
                cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(), ["out"] = outp,
                });
            }

            var texts = new List<object>();
            foreach (var t in spec.GetProperty("texts").EnumerateArray())
                texts.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["desc"] = FromJson(t), ["out"] = CommandDisplay.Text(FromJson(t)),
                });

            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases, ["texts"] = texts };
            CheckStr("commanddisplay", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("commanddisplay 对拍 " + n + " 项");
        return n;
    }
}
