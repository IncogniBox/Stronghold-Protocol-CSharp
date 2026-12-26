// Stronghold.Sim.Parity / RoomExtrasParity.cs
//
// screens/title.js 与 screens/room.js 的小纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareRoomExtras(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var enters = spec.GetProperty("names").EnumerateArray().Select(x =>
            {
                var calls = new List<object>();
                bool ok = RoomExtras.EnterSession(FromJson(x),
                    nm => calls.Add(new List<object> { "save", nm }),
                    v => calls.Add(new List<object> { "entered", v }),
                    nm => calls.Add(new List<object> { "store", nm }),
                    nm => calls.Add(new List<object> { "net", nm }));
                return (object)KitShared.M("ok", ok, "calls", calls);
            }).ToList();

            var assetNames = spec.GetProperty("assetNames").EnumerateArray()
                .Select(ns => (IList<string>)ns.EnumerateArray().Select(s => s.GetString()).ToList()).ToList();
            var assets = spec.GetProperty("assets").EnumerateArray()
                .Select(a => (object)assetNames
                    .Select(ns => (object)RoomExtras.FindUiAsset(FromJson(a), ns)).ToList()).ToList();

            var links = spec.GetProperty("links").EnumerateArray().Select(l =>
            {
                var loc = l[0];
                object origin = loc.ValueKind == JsonValueKind.Object ? FromJson(loc.GetProperty("origin")) : null;
                object pathname = loc.ValueKind == JsonValueKind.Object && loc.TryGetProperty("pathname", out var pn)
                    ? FromJson(pn) : null;
                string node = l[3].ValueKind == JsonValueKind.String ? l[3].GetString() : null;
                return (object)RoomExtras.InviteLink(origin, pathname, FromJson(l[1]),
                    l[2].GetBoolean(), () => node);
            }).ToList();

            var myIds = spec.GetProperty("myIds").EnumerateArray().Select(FromJson).ToList();
            var edits = spec.GetProperty("rooms").EnumerateArray()
                .Select(r => (object)myIds
                    .Select(id => (object)RoomExtras.CanEditRoomMods(FromJson(r) as Dictionary<string, object>, id))
                    .ToList()).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["enters"] = enters, ["assets"] = assets, ["links"] = links, ["edits"] = edits,
            };
            CheckStr("roomextras", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("roomextras 对拍 " + n + " 项");
        return n;
    }
}
