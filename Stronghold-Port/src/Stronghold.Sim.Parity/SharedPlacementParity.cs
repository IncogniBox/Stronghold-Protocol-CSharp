// Stronghold.Sim.Parity / SharedPlacementParity.cs
//
// shared/highGround.js + itemRules.js(equipmentCapacity) + summonPlacement.js 的纯规则对拍。
using System;
using System.Collections.Generic;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSharedPlacement(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var baseTraits = new List<object>();
            foreach (var t in spec.GetProperty("traits").EnumerateArray())
                baseTraits.Add(HighGround.BaseTraitText(FromJson(t) as Dictionary<string, object>));

            var melee = new List<object>();
            foreach (var t in spec.GetProperty("melee").EnumerateArray())
                melee.Add(HighGround.MeleeOnHighGround(FromJson(t) as Dictionary<string, object>));

            var capacities = new List<object>();
            foreach (var cc in spec.GetProperty("capCases").EnumerateArray())
            {
                object rec = cc.TryGetProperty("rec", out var recEl) && recEl.ValueKind != JsonValueKind.Null
                    ? FromJson(recEl) : null;
                object fallback = cc.TryGetProperty("fallback", out var fbEl) ? FromJson(fbEl) : null;
                capacities.Add(ItemRules.EquipmentCapacity(rec, fallback));
            }

            var grids = new List<object>();
            foreach (var idEl in c.GetProperty("spec").GetProperty("gridIds").EnumerateArray())
                grids.Add(SummonPlacement.SummonPlacementGrid(FromJson(idEl)));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["PLACE_ON_RANGED"] = HighGround.PLACE_ON_RANGED,
                ["baseTraits"] = baseTraits,
                ["melee"] = melee,
                ["capacities"] = capacities,
                ["grids"] = grids,
            };
            CheckStr("sharedplacement", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shared placement rules: " + n + " 项");
        return n;
    }
}
