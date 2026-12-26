// Stronghold.Sim.Parity / LobbyExtrasParity.cs
//
// screens/lobby.js 的 recentRooms / rememberRoom、screens/records.js 的 lastLocalRecord、
// screens/stats.js 的 HISTORY_PAGE 对拍（0.4 已删 recruitingRooms）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLobbyExtras(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var recent = spec.GetProperty("recent").EnumerateArray()
                .Select(r => (object)LobbyCodes.RecentRooms(FromJson(r))).ToList();

            var remember = spec.GetProperty("remember").EnumerateArray().Select(p =>
            {
                object stored = FromJson(p[0]);
                object code = FromJson(p[1]);
                if (!LobbyCodes.IsRoomCode(code)) return stored;
                return (object)LobbyCodes.RememberRoom(stored, code);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["historyPage"] = RecordsView.HISTORY_PAGE,
                ["recent"] = recent, ["remember"] = remember,
            };
            CheckStr("lobbyextras", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("lobbyextras 对拍 " + n + " 项");
        return n;
    }
}
