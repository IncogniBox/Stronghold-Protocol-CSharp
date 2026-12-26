// Stronghold.Sim.Parity / TickerParity.cs
//
// public/js/ui/ticker.js 的队列规则对拍：行存活 / 顶替判定 / 按优先级入队 / 换回合清理 / 取下一行。
// 脚本顺序与 tools/dump-ui-ticker.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareTicker(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            Dictionary<string, object> Line(JsonElement e) => e.ValueKind == JsonValueKind.Null
                ? null : (Dictionary<string, object>)FromJson(e);
            List<object> Lines(JsonElement e) => e.ValueKind == JsonValueKind.Array
                ? (List<object>)FromJson(e) : new List<object>();
            object RoundOf(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : FromJson(e);

            var live = spec.GetProperty("liveCases").EnumerateArray()
                .Select(pair => (object)Ticker.TickerLineLive(Line(pair[0]), RoundOf(pair[1]))).ToList();
            var super = spec.GetProperty("superCases").EnumerateArray()
                .Select(pair => (object)Ticker.TickerSupersedes(Line(pair[0]), Line(pair[1]))).ToList();
            var enqueue = spec.GetProperty("enqCases").EnumerateArray()
                .Select(cs => (object)Ticker.EnqueueTickerLines(Lines(cs[0]), Line(cs[1]), Lines(cs[2]))).ToList();
            var enqueue2 = spec.GetProperty("enqMaxCases").EnumerateArray()
                .Select(cs => (object)Ticker.EnqueueTickerLines(Lines(cs.GetProperty("q")), Line(cs.GetProperty("c")),
                    Lines(cs.GetProperty("f")), cs.GetProperty("max").GetDouble())).ToList();
            var prune = spec.GetProperty("pruneCases").EnumerateArray()
                .Select(cs => (object)Ticker.PruneTickerLines(Lines(cs[0]), Line(cs[1]), RoundOf(cs[2]))).ToList();
            var next = spec.GetProperty("nextCases").EnumerateArray()
                .Select(cs => (object)Ticker.NextTickerLine(Lines(cs[0]), RoundOf(cs[1]))).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["live"] = live, ["super"] = super, ["enqueue"] = enqueue, ["enqueue2"] = enqueue2,
                ["prune"] = prune, ["next"] = next,
            };
            CheckStr("uiticker", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui ticker pure: " + n + " 项");
        return n;
    }
}
