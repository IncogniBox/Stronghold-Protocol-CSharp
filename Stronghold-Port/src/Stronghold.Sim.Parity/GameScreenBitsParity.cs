// Stronghold.Sim.Parity / GameScreenBitsParity.cs
//
// screens/game/ 三个小组件的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareGameScreenBits(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var chess = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("chess").EnumerateObject()) chess[p.Name] = FromJson(p.Value);
            Func<object, Dictionary<string, object>> getChess = id =>
                id is string s && chess.TryGetValue(s, out var v) ? v as Dictionary<string, object> : null;

            var events = new List<object>();
            foreach (var e in spec.GetProperty("events").EnumerateArray()) events.Add(FromJson(e));

            var keepEarly = new List<object>();
            foreach (var e in events) keepEarly.Add(GameScreenBits.KeepEarly(e));

            var standIns = new List<object>();
            var backups = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("standIns").EnumerateArray())
                standIns.Add(GameScreenBits.StandInPieces(FromJson(p) as Dictionary<string, object>, getChess, backups));

            var diyData = new Dictionary<string, object>(StringComparer.Ordinal) { ["chess"] = chess, ["backups"] = backups };
            var diy = new List<object>();
            foreach (var p in spec.GetProperty("diy").EnumerateArray())
                diy.Add(GameScreenBits.DiyPieces(FromJson(p) as Dictionary<string, object>, getChess, diyData));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["keepEarly"] = keepEarly,
                ["audioEarly"] = GameScreenBits.AudioEarly(events),
                ["standIns"] = standIns,
                ["diy"] = diy,
                ["marks"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["HUD_HZ_MS"] = GameScreenBits.HUD_HZ_MS,
                    ["SEL_RANGE"] = GameScreenBits.SEL_RANGE,
                    ["MERGE_HL"] = GameScreenBits.MERGE_HL,
                },
            };
            CheckStr("gamescreenbits", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("gamescreenbits 对拍 " + n + " 项");
        return n;
    }
}
