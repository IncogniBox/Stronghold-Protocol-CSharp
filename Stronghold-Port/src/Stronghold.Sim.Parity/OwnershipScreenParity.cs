// Stronghold.Sim.Parity / OwnershipScreenParity.cs
//
// screens/ownership.js 的纯判定对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareOwnershipScreen(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chessDict = FromJson(spec.GetProperty("chess")) as Dictionary<string, object>;
            var backups = FromJson(spec.GetProperty("backups")) as Dictionary<string, object>;
            var chessList = new List<object>(chessDict.Values);
            var roster = OwnershipModel.OwnershipRoster(chessList);

            var notOwned = new List<List<object>>();
            foreach (var no in spec.GetProperty("notOwned").EnumerateArray())
                notOwned.Add(FromJson(no) as List<object>);
            var offs = spec.GetProperty("offs").EnumerateArray().Select(x => x.GetBoolean()).ToList();

            var visible = new List<object>();
            foreach (var no in notOwned)
            {
                var row = new List<object>();
                foreach (bool off in offs)
                    row.Add(OwnershipScreen.VisibleList(roster, no, off)
                        .Select(x => KitShared.Get(x, "chessId")).ToList());
                visible.Add(row);
            }

            var romans = new List<object>();
            foreach (var t in spec.GetProperty("tiers").EnumerateArray())
                romans.Add(OwnershipScreen.RomanLabel(FromJson(t)));

            var empties = new List<object>();
            foreach (bool off in offs) empties.Add(OwnershipScreen.EmptyText(off));

            var owned = spec.GetProperty("owned").EnumerateArray().Select(x => x.GetBoolean()).ToList();
            var cards = new List<object>();
            foreach (var entry in chessDict.Values)
            {
                var chess = entry as Dictionary<string, object>;
                var row = new List<object>();
                foreach (bool own in owned) row.Add(OwnershipScreen.CardFacts(chess, backups, own));
                cards.Add(row);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["visible"] = visible, ["romans"] = romans, ["empties"] = empties, ["cards"] = cards,
            };
            CheckStr("ownershipscreen", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ownershipscreen 对拍 " + n + " 项");
        return n;
    }
}
