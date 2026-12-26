// Stronghold.Sim.Parity / UiComponentsParity.cs
//
// ui/components.js `tierChipUrl` + ui/gameComponents.js `GAME_FILES` / `diyToken` / `makeLookups` 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiComponents(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tables = FromJson(spec.GetProperty("tables")) as Dictionary<string, object>;
            var assets = tables != null && tables.TryGetValue("assets", out var a) ? a : null;

            object Get(string k) => tables != null && tables.TryGetValue(k, out var v) ? v : null;
            Func<string, object, object> lookup = (file, id) =>
            {
                var t = Get(file) as Dictionary<string, object>;
                return t != null && id is string key && t.TryGetValue(key, out var v) ? v : null;
            };
            Func<string, object> list = _ => new List<object>();
            Func<string, string, string> localAsset = (g, name) => "/local/" + g + "/" + name + ".png";

            var tiers = new List<object>();
            foreach (var cs in spec.GetProperty("tiers").EnumerateArray())
            {
                var tag = cs.GetProperty("which").GetString();
                object t = tag == "num" ? (object)cs.GetProperty("v").GetDouble()
                    : tag == "str" ? cs.GetProperty("v").GetString()
                    : tag == "bool" ? (object)cs.GetProperty("v").GetBoolean()
                    : null;
                tiers.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tag"] = FromJson(cs), ["got"] = ComponentsUi.TierChipUrl(t, assets, localAsset),
                });
            }

            var gameFiles = new List<object>();
            foreach (var s in UiGameComponents.GAME_FILES) gameFiles.Add(s);

            var diys = new List<object>();
            var backups = Get("backups");
            foreach (var cs in spec.GetProperty("diys").EnumerateArray())
            {
                diys.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(),
                    ["got"] = UiGameComponents.DiyToken(FromJson(cs.GetProperty("id")), backups),
                });
            }

            var L = UiGameComponents.MakeLookups(false, lookup, Get, list);
            var lookups = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ready"] = L.ready,
                ["m"] = L.m,
                ["config"] = L.config,
                ["chess"] = L.chess("c1"),
                ["chessFalsy"] = L.chess("bad"),
                ["chessMissing"] = L.chess("nope"),
                ["bond"] = L.bond("b1"),
                ["item"] = L.item("i1"),
                ["band"] = L.band("band1"),
                ["enemy"] = L.enemy("e1"),
                ["boss"] = L.boss("boss1"),
                ["stage"] = L.stage("s1"),
                ["tokenDirect"] = L.token("t1"),
                ["tokenBackup"] = L.token("bt1"),
                ["tokenMissing"] = L.token("nope"),
                ["effect"] = L.effect("fx1"),
                ["garrison"] = L.garrison("g1"),
                ["factions"] = L.factions,
                ["choices"] = L.choices,
                ["backups"] = L.backups,
                ["list"] = L.list("chess"),
            };

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tiers"] = tiers, ["gameFiles"] = gameFiles, ["diys"] = diys, ["lookups"] = lookups,
            };
            CheckStr("uicomponents", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("uicomponents 对拍 " + n + " 项");
        return n;
    }
}
