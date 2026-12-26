// Stronghold.Sim.Parity / UiPanelParity.cs
//
// public/js/ui/gameLogic/panel.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiPanel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var slotCases = new List<object>();
            foreach (var sc in spec.GetProperty("slotCases").EnumerateArray())
                slotCases.Add(Panel.PanelSlots(FromJson(sc[0]) as Dictionary<string, object>,
                    sc[1].GetDouble(), sc[2].GetBoolean()));

            var sides = new List<object>();
            foreach (var sc in spec.GetProperty("sides").EnumerateArray())
            {
                var uf = FromJson(sc[0]) as Dictionary<string, object>;
                var vp = FromJson(sc[1]) as Dictionary<string, object>;
                var slots = vp != null ? Panel.PanelSlots(vp, sc[2].GetDouble()) : null;
                sides.Add(Panel.PanelSide(uf, slots));
            }

            var places = new List<object>();
            foreach (var pc in spec.GetProperty("placeCases").EnumerateArray())
                places.Add(Panel.BondPopupPlace(FromJson(pc[0]) as Dictionary<string, object>,
                    FromJson(pc[1]) as Dictionary<string, object>, pc[2].GetDouble(),
                    pc[3].ValueKind == JsonValueKind.Null ? null : pc[3].GetString()));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["slotCases"] = slotCases, ["sides"] = sides, ["places"] = places,
            };
            CheckStr("uipanel", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui panel pure: " + n + " 项");
        return n;
    }
}
