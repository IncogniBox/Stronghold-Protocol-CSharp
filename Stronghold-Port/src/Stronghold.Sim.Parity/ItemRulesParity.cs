// Stronghold.Sim.Parity / ItemRulesParity.cs
//
// shared/itemRules.js 的对拍：装备的自编限制与自选件判定。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareItemRules(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var got = new List<object>();
            foreach (var row in spec.EnumerateArray())
            {
                var label = FromJson(row[0]);
                object a = FromJson(row[1]);
                object b = row.GetArrayLength() > 2 ? FromJson(row[2]) : null;
                bool res = name switch
                {
                    "itemtext" => ItemRules.ItemTextForbidsDiy(a, b),
                    "itemforbids" => ItemRules.ItemForbidsDiy(a),
                    "chessisdiy" => ItemRules.ChessIsDiy(a),
                    _ => false,
                };
                got.Add(new List<object> { label, res });
            }
            CheckStr("itemrules." + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("itemrules 对拍 " + n + " 项");
        return n;
    }
}
