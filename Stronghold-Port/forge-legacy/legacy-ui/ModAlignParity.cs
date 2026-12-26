// Stronghold.Sim.Parity / ModAlignParity.cs
//
// public/js/mods/align.js 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareModAlign(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var catalog = FromJson(spec.GetProperty("catalog"));

            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("files").EnumerateObject()) files[p.Name] = Convert.FromHexString(p.Value.GetString());

            var roomData = new List<object>();
            foreach (var rd in spec.GetProperty("roomData").EnumerateArray())
                roomData.Add(UiModAlign.RoomDataBase(FromJson(rd[0]), FromJson(rd[1])));

            var modsCases = new List<object>();
            foreach (var m in spec.GetProperty("modsCases").EnumerateArray()) modsCases.Add(FromJson(m));

            var plans = new List<object>();
            foreach (var sc in spec.GetProperty("storeCases").EnumerateArray())
            {
                var have = new HashSet<string>(StringComparer.Ordinal);
                foreach (var v in sc.GetProperty("present").EnumerateArray()) have.Add(v.GetString());
                var bad = new HashSet<string>(StringComparer.Ordinal);
                foreach (var v in sc.GetProperty("corrupt").EnumerateArray()) bad.Add(v.GetString());
                Func<string, bool> has = k => have.Contains(k);
                Func<string, byte[]> read = k => have.Contains(k)
                    ? (bad.Contains(k) ? new byte[] { 9, 9, 9 } : files[k])
                    : null;

                var row = new List<object>();
                foreach (var m in modsCases)
                {
                    var plan = UiModAlign.PlanAlignment(catalog as Dictionary<string, object>, m, read, has);
                    row.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["plan"] = plan,
                        ["missing"] = UiModAlign.MissingPackIds(plan),
                    });
                }
                plans.Add(row);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["roomData"] = roomData,
                ["plans"] = plans,
                ["prefixes"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ROOM_DATA_PREFIX"] = UiModAlign.ROOM_DATA_PREFIX,
                    ["DATA_PREFIX"] = UiModAlign.DATA_PREFIX,
                },
            };
            CheckStr("modalign", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("modalign 对拍 " + n + " 项");
        return n;
    }
}
