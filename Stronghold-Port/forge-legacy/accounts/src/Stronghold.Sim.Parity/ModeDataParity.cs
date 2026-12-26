// Stronghold.Sim.Parity / ModeDataParity.cs
//
// shared/namecards.js 的对拍（0.4 的 shared/randomMode.js 已移除）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareNamecards(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var check = doc.RootElement.GetProperty("checks")[0];
        var all = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["NAMECARDS"] = Namecards.NAMECARDS,
            ["NAMECARD_IDS"] = Namecards.NAMECARD_IDS.Select(x => (object)x).ToList(),
        };
        CheckStr("namecards", Canon(all), check.GetProperty("outs").GetProperty("all").GetString());
        Console.WriteLine("namecards 对拍 1 组");
        return 1;
    }
}
