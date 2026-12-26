// Stronghold.Sim.Parity / RoomSeatsParity.cs
//
// screens/room.js 的座位助手对拍：normalizeSeats / aiLastOption（0.4 已删 seatCapRoomRange /
// isAlignBlocked / hostStartAlignBlocked）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareRoomSeats(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var seats = spec.GetProperty("rooms").EnumerateArray()
                .Select(r => (object)RoomSeats.NormalizeSeats(FromJson(r) as Dictionary<string, object>)).ToList();

            var ai = new List<object>();
            foreach (var a in spec.GetProperty("ai").EnumerateArray())
                ai.Add(RoomSeats.AiLastOption(FromJson(a[0]) as Dictionary<string, object>, FromJson(a[1])));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["maxSeats"] = RoomSeats.MAX_SEATS,
                ["seats"] = seats, ["ai"] = ai,
            };
            CheckStr("roomseats", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("roomseats 对拍 " + n + " 项");
        return n;
    }
}
