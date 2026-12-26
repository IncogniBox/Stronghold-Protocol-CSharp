// Stronghold.Sim.Parity / TestConsoleParity.cs
//
// public/js/ui/testConsole.js 的私有助手 num / shopSlots / ownedTokenIds 的对拍。
// 脚本顺序与 tools/dump-testconsole.mjs 一致（data 桩 → tables 由 spec 注入）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareTestConsole(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tables = spec.GetProperty("tables");
            var chess = (Dictionary<string, object>)FromJson(tables.GetProperty("chess"));
            var tokens = (Dictionary<string, object>)FromJson(tables.GetProperty("tokens"));

            var num = spec.GetProperty("nums").EnumerateArray()
                .Select(v => (object)TestConsole.Num(FromJson(v))).ToList();
            var shop = spec.GetProperty("shops").EnumerateArray()
                .Select(v => (object)TestConsole.ShopSlots(FromJson(v))).ToList();
            var owned = spec.GetProperty("owned").EnumerateArray()
                .Select(v => (object)TestConsole.OwnedTokenIds((List<object>)FromJson(v), chess, tokens)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["num"] = num, ["shop"] = shop, ["owned"] = owned,
            };
            CheckStr("testconsole", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("test console pure: " + n + " 项");
        return n;
    }
}
