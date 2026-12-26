// Stronghold.Sim.Parity / BondTimersParity.cs
//
// 上游 0.4 `server/sim/content/bonds/timers.js` 的 `bondTimerView` 对拍：层数 / 下一次到期（向上取整 0.1s）、
// 非己方 / 未部署 / 隐匿为空、窗口项取 mem 的起始时刻。NaN / ±Infinity 在 spec 里以字符串编码。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double NumEl(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number) return e.GetDouble();
        string s = e.GetString();
        return s == "Infinity" ? double.PositiveInfinity
            : s == "-Infinity" ? double.NegativeInfinity
            : double.NaN;
    }

    static double? MemEl(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number) return e.GetDouble();
        if (e.ValueKind != JsonValueKind.String) return null;
        string s = e.GetString();
        return s == "NaN" ? double.NaN
            : s == "Infinity" ? double.PositiveInfinity
            : s == "-Infinity" ? double.NegativeInfinity
            : (double?)null;
    }

    static int CompareBondTimers(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            double windowDuration = spec.GetProperty("windowDuration").GetDouble();
            var rows = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var u = cs.GetProperty("unit");
                var buffs = new List<(string key, double timeLeft)>();
                foreach (var b in u.GetProperty("buffs").EnumerateArray())
                    buffs.Add((b.GetProperty("key").GetString(), NumEl(b.GetProperty("timeLeft"))));
                var mem = new Dictionary<string, double?>(StringComparer.Ordinal);
                foreach (var p in u.GetProperty("mem").EnumerateObject()) mem[p.Name] = MemEl(p.Value);
                var view = BondTimers.View(
                    u.GetProperty("alive").GetBoolean(), u.GetProperty("deployed").GetBoolean(),
                    u.GetProperty("hidden").GetBoolean(), u.GetProperty("side").GetString(),
                    buffs, k => mem.TryGetValue(k, out var v) ? v : null,
                    cs.GetProperty("time").GetDouble(), _ => windowDuration);
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(), ["out"] = view,
                });
            }
            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = rows };
            CheckStr("bondtimers", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("bondtimers 对拍 " + n + " 项");
        return n;
    }
}
