// Stronghold.Sim.Parity / UiTerrainParity.cs
//
// public/js/ui/gameLogic/terrain.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiTerrain(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var stage = (Dictionary<string, object>)FromJson(spec.GetProperty("stage"));
            var units = FromJson(spec.GetProperty("units")) as List<object>;
            var events = FromJson(spec.GetProperty("events")) as List<object>;

            var terrain = new List<object>();
            foreach (var tc in spec.GetProperty("terrainCases").EnumerateArray())
                terrain.Add(UiTerrain.TerrainInfo(stage, tc[0].GetDouble(), tc[1].GetDouble()));
            var terrainNull = new List<object> { UiTerrain.TerrainInfo(null, 0, 0), null };

            var device = new List<object>();
            foreach (var dc in spec.GetProperty("deviceCases").EnumerateArray())
                device.Add(UiTerrain.DeviceInfo(stage, dc[0].GetDouble(), dc[1].GetDouble()));
            var deviceRoles = new List<object>
            {
                UiTerrain.DeviceInfo(stage, 1, 4, new[] { "platform" }),
                UiTerrain.DeviceInfo(stage, 1, 2, new[] { "crate" }),
                UiTerrain.DeviceInfo(stage, 1, 2, new string[0]),
            };

            var snap = new Dictionary<object, object>()
            {
                [7.0] = new List<object> { 7.0, 3.0, 0.0, 10.0, 100.0, 0.0 },
                [8.0] = new List<object> { 8.0, 2.0, 0.0, 0.0, 100.0, 0.0 },
                [9.0] = new List<object> { 9.0, 5.0, 0.0, 5.0, 100.0, 0.0 },
            };
            var tipAt = new List<object>
            {
                UiTerrain.DeviceTipAt(stage, 0, 3, units, null),
                UiTerrain.DeviceTipAt(stage, 0, 3, units, snap),
                UiTerrain.DeviceTipAt(stage, 0, 2, units, snap),
                UiTerrain.DeviceTipAt(stage, 0, 3, units, new Dictionary<object, object>()),
                UiTerrain.DeviceTipAt(stage, 1, 4, units, snap),
                UiTerrain.DeviceTipAt(stage, 1, 2, units, snap),
                UiTerrain.DeviceTipAt(stage, 0, 0, units, snap),
            };

            var notedMap = UiTerrain.NoteDeviceUnits(new Dictionary<object, object>(), units, events);
            var noted = notedMap.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
            var prior = new Dictionary<object, object>() { [1.0] = "a" };
            var withB = new Dictionary<object, object>() { [2.0] = "b" };
            var forEntry = new List<object>
            {
                Entries(UiTerrain.DeviceUnitsForEntry(prior, new Dictionary<object, object>(), true)),
                Entries(UiTerrain.DeviceUnitsForEntry(prior, new Dictionary<object, object>(), false)),
                Entries(UiTerrain.DeviceUnitsForEntry(prior, withB, true)),
                Entries(UiTerrain.DeviceUnitsForEntry(null, null, true)),
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["terrain"] = terrain, ["terrainNull"] = terrainNull, ["device"] = device,
                ["deviceRoles"] = deviceRoles, ["tipAt"] = tipAt, ["noted"] = noted, ["forEntry"] = forEntry,
            };
            CheckStr("uiterrain", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui terrain pure: " + n + " 项");
        return n;
    }

    static List<object> Entries(Dictionary<object, object> map)
        => map.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
}
