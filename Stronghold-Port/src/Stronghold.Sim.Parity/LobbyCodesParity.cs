// Stronghold.Sim.Parity / LobbyCodesParity.cs
//
// screens/lobby.js 的码助手对拍：normalizeCode / codeArg / parseRoomParam（0.4 已删 seatCap /
// hasRoomModPicker / LAYER_TEXT）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLobbyCodes(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var codes = spec.GetProperty("codes").EnumerateArray()
                .Select(v => (object)LobbyCodes.NormalizeCode(FromJson(v))).ToList();

            var args = spec.GetProperty("args").EnumerateArray()
                .Select(a => (object)LobbyCodes.CodeArg(FromJson(a[0]), a[1].GetString())).ToList();

            var roomParam = spec.GetProperty("searches").EnumerateArray()
                .Select(s => (object)LobbyCodes.ParseRoomParam(s.ValueKind == JsonValueKind.Null ? null : s.GetString())).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["roomCodeLen"] = (double)LobbyCodes.ROOM_CODE_LEN,
                ["codes"] = codes, ["args"] = args, ["roomParam"] = roomParam,
            };
            CheckStr("lobbycodes", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("lobbycodes 对拍 " + n + " 项");
        return n;
    }
}
