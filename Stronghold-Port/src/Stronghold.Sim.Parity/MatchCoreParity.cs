// Stronghold.Sim.Parity / MatchCoreParity.cs
//
// server/match/Match.js 的纯前置（benchSizesOf；parseVerify 在不可导入的 Match.js 内，按源码逐字移植）+
// effectsMeta.js 的 offerLabel 对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchCore(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var sources = (List<object>)P["sources"];

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> L(IEnumerable<object> xs) => xs.ToList();

        Put("offerLabel", L(sources.Select(s =>
            (object)MatchEffectsMeta.OfferLabel(gd, s as Dictionary<string, object>))));
        Put("offerLabel.meta", new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["bandId"] = P["bandId"],
            ["bandName"] = MatchEffectsMeta.OfferLabel(gd, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = "band", ["bandId"] = P["bandId"],
            }),
            ["itemId"] = P["itemId"],
            ["itemName"] = MatchEffectsMeta.OfferLabel(gd, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = "item", ["piece"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = P["itemId"] },
            }),
            ["chessId"] = P["chessId"],
            ["chessName"] = MatchEffectsMeta.OfferLabel(gd, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = "garrison", ["piece"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = P["chessId"] },
            }),
        });

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchcore." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchcore." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchcore 对拍 " + n + " 项");
    }
}
