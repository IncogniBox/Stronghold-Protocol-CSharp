// Stronghold.Sim.Parity / BotStrategiesParity.cs
//
// 上游 0.4 `server/match/botStrategies.js` 的策略选择对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> TryOut(Func<object> fn)
    {
        try { return KitShared.M("ok", fn()); }
        catch (Exception e) { return KitShared.M("error", e.Message); }
    }

    static int CompareBotStrategies(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        got["ids"] = new List<object>
        {
            TryOut(() => BotStrategies.GetBotStrategy("legacy").id),
            TryOut(() => BotStrategies.GetBotStrategy("ioleta").id),
            TryOut(() => BotStrategies.GetBotStrategy("adaptive").id),
            TryOut(() => BotStrategies.GetBotStrategy("ioleta-adaptive").id),
            TryOut(() => BotStrategies.GetBotStrategy("external").id),
            TryOut(() => BotStrategies.GetBotStrategy("").id),
            TryOut(() => BotStrategies.GetBotStrategy(null).id),
        };
        got["unknown"] = TryOut(() => BotStrategies.GetBotStrategy("nope").id);

        Dictionary<string, object> SeatIds(object selection)
        {
            var map = BotStrategies.GetBotStrategySeats(selection);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in map) outp[kv.Key.ToString()] = kv.Value.id;
            return outp;
        }
        got["seats"] = new List<object>
        {
            TryOut(() => (object)SeatIds("0:ioleta,3:adaptive")),
            TryOut(() => (object)SeatIds(new Dictionary<string, object>(StringComparer.Ordinal) { ["1"] = "adaptive" })),
            TryOut(() => (object)SeatIds(null)),
            TryOut(() => (object)SeatIds("")),
            TryOut(() => (object)SeatIds("4:legacy")),
            TryOut(() => (object)SeatIds("0:")),
            TryOut(() => (object)SeatIds("0:legacy,0:ioleta")),
            TryOut(() => (object)SeatIds("0:legacy,1:legacy,2:legacy,3:legacy,0:legacy")),
            TryOut(() => (object)SeatIds("0:nope")),
        };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            string want = c.GetProperty("out").GetString();
            if (!got.TryGetValue(name, out var value)) { Fail("botstrategies." + name + " (missing in C#)"); continue; }
            string have = Canon(value);
            if (have != want) Fail("botstrategies." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("botstrategies 对拍 " + n + " 项");
        return n;
    }
}
