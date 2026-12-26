// Stronghold.Sim.Parity / SkinPickerParity.cs
//
// ui/skinPicker.js 的纯判定对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSkinPicker(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var manifests = new List<object>();
            foreach (var m in spec.GetProperty("manifests").EnumerateArray()) manifests.Add(FromJson(m));

            var chars = new List<object>();
            foreach (var x in spec.GetProperty("chars").EnumerateArray()) chars.Add(FromJson(x));
            var ready = new List<bool>();
            foreach (var x in spec.GetProperty("ready").EnumerateArray()) ready.Add(x.GetBoolean());
            var stored = new List<object>();
            foreach (var x in spec.GetProperty("stored").EnumerateArray()) stored.Add(FromJson(x));

            var sections = new List<object>();
            foreach (var manifest in manifests)
                foreach (var charId in chars)
                    foreach (bool ok in ready)
                        foreach (var entries in stored)
                            sections.Add(SkinPicker.Section(manifest, charId, entries, ok));

            var previews = new List<object>();
            object mainManifest = manifests.Count > 0 ? manifests[0] : null;
            foreach (var p in spec.GetProperty("previews").EnumerateArray())
                previews.Add(SkinPicker.Section(mainManifest, "c1", new Dictionary<string, object>(StringComparer.Ordinal), true, FromJson(p)));

            var tiles = new List<object>();
            foreach (var ch in spec.GetProperty("chosen").EnumerateArray())
            {
                string chosen = ch.ValueKind == JsonValueKind.String ? ch.GetString() : null;
                var rows = new List<object>();
                foreach (var r in Skins.AvailableSkins(mainManifest, "c1"))
                {
                    var row = r as Dictionary<string, object>;
                    if (!(bool)KitShared.Get(row, "own") && !(bool)KitShared.Get(row, "playable")) continue;
                    bool tileChosen = SkinPicker.TileChosen(row, chosen);
                    rows.Add(KitShared.M(
                        "id", KitShared.Get(row, "id"),
                        "own", KitShared.Get(row, "own"),
                        "tileChosen", tileChosen,
                        "action", SkinPicker.TileAction(row, tileChosen)));
                }
                tiles.Add(rows);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sections"] = sections, ["previews"] = previews, ["tiles"] = tiles,
            };
            CheckStr("skinpicker", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("skinpicker 对拍 " + n + " 项");
        return n;
    }
}
