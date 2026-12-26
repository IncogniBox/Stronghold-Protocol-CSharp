// Stronghold.Sim.Parity / WatchBondsParity.cs
//
// public/js/ui/watchBonds.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWatchBonds(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var pub = (Dictionary<string, object>)FromJson(spec.GetProperty("pub"));
            var priv = (Dictionary<string, object>)FromJson(spec.GetProperty("priv"));
            var metaU = (Dictionary<string, object>)FromJson(spec.GetProperty("metaU"));
            var metaN = (Dictionary<string, object>)FromJson(spec.GetProperty("metaN"));
            var bonds = FromJson(spec.GetProperty("bonds")) as List<object>;
            var units = FromJson(spec.GetProperty("units")) as List<object>;
            var extra = FromJson(spec.GetProperty("extra")) as List<object>;
            Dictionary<string, object> Live(params object[] kv)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
                return d;
            }

            var screenField = new List<object>
            {
                WatchBonds.ScreenFieldId(),
                WatchBonds.ScreenFieldId(combat: true, battleFieldId: "b:1"),
                WatchBonds.ScreenFieldId(combat: true, home: "n:p1"),
                WatchBonds.ScreenFieldId(settle: true),
                WatchBonds.ScreenFieldId(watchingOther: true, watching: "n:p2", combat: true, battleFieldId: "b:1"),
                WatchBonds.ScreenFieldId(combat: true, battleFieldId: "", home: ""),
            };
            var owner = new List<object>
            {
                WatchBonds.BondOwnerId(pub, "p1"),
                WatchBonds.BondOwnerId(pub, "p1", "n:p2"),
                WatchBonds.BondOwnerId(pub, "p1", "n:p9"),
                WatchBonds.BondOwnerId(pub, "p1", "u:1", metaU, "L", true),
                WatchBonds.BondOwnerId(pub, "p1", "u:1", metaU, "R", true),
                WatchBonds.BondOwnerId(pub, "p1", "u:1", metaU),
                WatchBonds.BondOwnerId(pub, "p3", "u:1", null, "ALL", false, "p2"),
                WatchBonds.BondOwnerId(pub, "p3", "u:1"),
                WatchBonds.BondOwnerId(pub, "p1", "b:2", null, "ALL", false, "p3"),
                WatchBonds.BondOwnerId(pub, "p1", "zz"),
            };
            var watched = new List<object>
            {
                WatchBonds.WatchedPlayer(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = "n:p2", ["playerId"] = "p2",
                }, "n:p2"),
                WatchBonds.WatchedPlayer(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = "n:p2", ["playerId"] = "p2",
                }, "u:1"),
                WatchBonds.WatchedPlayer(null, "n:p2"),
                WatchBonds.WatchedPlayer(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = "n:p2", ["playerId"] = "",
                }, "n:p2"),
            };
            var layer = new List<object>
            {
                WatchBonds.PlayerLayer(metaU, pub, "p1", "p2"),
                WatchBonds.PlayerLayer(metaU, pub, "p1", "p1"),
                WatchBonds.PlayerLayer(metaN, pub, "p1", "p2"),
                WatchBonds.PlayerLayer(metaN, pub, "p1", "p2"),
                WatchBonds.PlayerLayer(metaU, pub, "p1", "p9"),
                WatchBonds.PlayerLayer(null, pub, "p1", "p1"),
            };
            var bondCases = new List<object>
            {
                WatchBonds.OwnerBonds(pub, priv, "p1", "p1"),
                WatchBonds.OwnerBonds(pub, null, "p1", "p1"),
                WatchBonds.OwnerBonds(pub, priv, "p1", "p2"),
                WatchBonds.OwnerBonds(pub, priv, "p1", "p9"),
            };
            var liveCases = new List<object>
            {
                WatchBonds.WithLiveLayers(bonds, null), WatchBonds.WithLiveLayers(bonds, Live("b1", 4.0)),
                WatchBonds.WithLiveLayers(bonds, Live("b1", 0.0)), WatchBonds.WithLiveLayers(bonds, Live("b1", 9.0, "b9", 2.0)),
                WatchBonds.WithLiveLayers(bonds, Live("b1", "4")), WatchBonds.WithLiveLayers(null, Live("b1", 2.0)),
                WatchBonds.WithLiveLayers(bonds, Live("b9", 2.0), "mode_recon_x"),
                WatchBonds.WithLiveLayers(bonds, Live("b9", 3.0), "mode_standard"),
                WatchBonds.WithLiveLayers(bonds, Live("b1", 2.5)),
            };
            var board = new List<object>
            {
                WatchBonds.OwnerBoard(new Dictionary<string, object>(StringComparer.Ordinal) { ["units"] = units }, "p2"),
                WatchBonds.OwnerBoard(new Dictionary<string, object>(StringComparer.Ordinal) { ["units"] = units }, "p2", extra),
                WatchBonds.OwnerBoard(null, "p2", extra),
                WatchBonds.OwnerBoard(null, "p2"),
                WatchBonds.OwnerBoard(new Dictionary<string, object>(), "p9"),
            };
            var strip = new List<object>
            {
                WatchBonds.StripView(pub, priv, "p1"),
                WatchBonds.StripView(pub, priv, "p1", "n:p2"),
                WatchBonds.StripView(pub, priv, "p1", "u:1", metaU, "R", true, null,
                    Live("p2", new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = 5.0 })),
            };
            var screen = new List<object>
            {
                WatchBonds.ScreenStrip(pub, priv, "p1", combat: true, battleFieldId: "u:1", field: metaU,
                    layers: new List<object> { new Dictionary<string, object>() }, layer: "L",
                    bondLayers: Live("p1", new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = 4.0 },
                        "p2", new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = 5.0 })),
                WatchBonds.ScreenStrip(pub, priv, "p1", watchingOther: true, watching: "n:p2",
                    who: new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "n:p2", ["playerId"] = "p2" },
                    bondLayers: Live("p2", new Dictionary<string, object>(StringComparer.Ordinal) { ["b2"] = 3.0 })),
                WatchBonds.ScreenStrip(pub, priv, "p1", settle: true, field: metaN, layers: new List<object>()),
            };
            var playerBonds = new List<object>
            {
                WatchBonds.PlayerBonds(pub, priv, "p1", "p2", Live("p2", new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = 4.0 })),
                WatchBonds.PlayerBonds(pub, priv, "p1", "p1"),
            };
            var detail = new List<object>
            {
                WatchBonds.DetailBondOwner(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "unit", ["unit"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["ownerId"] = "p2" },
                }, pub, "p1", "p3"),
                WatchBonds.DetailBondOwner(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "piece" }, pub, "p1", "p3"),
                WatchBonds.DetailBondOwner(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "chess", ["owner"] = "p2",
                }, pub, "p1", "p3"),
                WatchBonds.DetailBondOwner(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "shop" }, pub, "p1", "p3"),
                WatchBonds.DetailBondOwner(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "unit", ["unit"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["ownerId"] = "p9" },
                }, pub, "p1"),
            };
            var toggle = new List<object>
            {
                WatchBonds.ToggleBond(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = "b1", ["ownerId"] = "p1",
                }, "b1", "p1", "strip"),
                WatchBonds.ToggleBond(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = "b1", ["ownerId"] = "p1",
                }, "b1", "p2", "detail"),
                WatchBonds.ToggleBond(null, "b2", "p1", "detail"),
            };
            var popup = new List<object>
            {
                WatchBonds.PopupView(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = "b1", ["ownerId"] = "p2",
                }, pub, priv, "p1", new Dictionary<string, object>(StringComparer.Ordinal) { ["units"] = units },
                    null, Live("p2", new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = 4.0 })),
                WatchBonds.PopupView(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = "b1", ["ownerId"] = "p1",
                }, pub, priv, "p1", new Dictionary<string, object>(StringComparer.Ordinal) { ["units"] = units }, null, null),
                WatchBonds.PopupView(null, pub, priv, "p1"),
                WatchBonds.PopupView(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = "b9", ["ownerId"] = "p2",
                }, pub, priv, "p1", null, null),
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["screenField"] = screenField, ["owner"] = owner, ["watched"] = watched, ["layer"] = layer,
                ["bonds"] = bondCases, ["live"] = liveCases, ["board"] = board, ["strip"] = strip,
                ["screen"] = screen, ["playerBonds"] = playerBonds, ["detail"] = detail,
                ["toggle"] = toggle, ["popup"] = popup,
            };
            CheckStr("watchbonds", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("watchbonds pure: " + n + " 项");
        return n;
    }
}
