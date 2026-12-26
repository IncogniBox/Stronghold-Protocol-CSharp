// Stronghold.Sim.Parity / LobbyLinksParity.cs
//
// public/js/screens/lobbyLinks.js 的纯逻辑对拍：`?playtest=` 深链解析。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLobbyLinks(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            CheckStr("lobbylinks.default", LobbyLinks.DEFAULT_DIFFICULTY, c.GetProperty("default").GetString());
            var outs = new List<object>();
            foreach (var s in c.GetProperty("spec").GetProperty("searches").EnumerateArray())
                outs.Add(LobbyLinks.ParsePlaytestParam(s.ValueKind == JsonValueKind.Null ? null : s.GetString()));
            CheckStr("lobbylinks", Canon(outs), c.GetProperty("out").GetString());
            n += 2;
        }
        Console.WriteLine("lobbylinks 对拍 " + n + " 项");
        return n;
    }
}
