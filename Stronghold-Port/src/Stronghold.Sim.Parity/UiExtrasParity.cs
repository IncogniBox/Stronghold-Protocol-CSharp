// Stronghold.Sim.Parity / UiExtrasParity.cs
//
// tune.js / matchChrome.js / skins.js 三块小判据的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiExtras(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var away = new List<object>();
            foreach (var a in spec.GetProperty("away").EnumerateArray())
                away.Add(UiMatchChrome.AwayEnds(FromJson(a[0]), FromJson(a[1])));

            var skinSets = new List<object>();
            foreach (var s in spec.GetProperty("skinSets").EnumerateArray()) skinSets.Add(FromJson(s));
            var skinOps = new List<List<object>>();
            foreach (var op in spec.GetProperty("skinOps").EnumerateArray())
                skinOps.Add(new List<object> { FromJson(op[0]), FromJson(op[1]) });
            var clears = new List<object>();
            foreach (var v in spec.GetProperty("clears").EnumerateArray()) clears.Add(FromJson(v));

            var setOut = new List<object>();
            foreach (var s in skinSets) setOut.Add(UiSkinsWrites.SetSkins(s));

            var setSkinOut = new List<object>();
            foreach (var s in skinSets.GetRange(0, 3))
            {
                var row = new List<object>();
                foreach (var op in skinOps) row.Add(UiSkinsWrites.SetSkin(s, op[0], op[1]));
                setSkinOut.Add(row);
            }

            var clearOut = new List<object>();
            foreach (var s in skinSets.GetRange(0, 3))
            {
                var row = new List<object>();
                foreach (var id in clears) row.Add(UiSkinsWrites.ClearSkin(s, id));
                clearOut.Add(row);
            }

            var forOut = new List<object>();
            var forIds = new[] { "char_a", "char_b", "no", "", null };
            foreach (var s in skinSets.GetRange(0, 3))
            {
                var row = new List<object>();
                foreach (var id in forIds) row.Add(UiSkinsWrites.SkinFor(s, id));
                forOut.Add(row);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tune"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["CAMERA_MS"] = FieldTune.CAMERA_MS,
                    ["PEN_CAMERA_MS"] = FieldTune.PEN_CAMERA_MS,
                    ["FOLD_CAMERA_MS"] = FieldTune.FOLD_CAMERA_MS,
                    ["BOARD3D_RETRY_MS"] = FieldTune.BOARD3D_RETRY_MS,
                    ["BOARD3D_STABLE_MS"] = FieldTune.BOARD3D_STABLE_MS,
                    ["RANGE_GROUPS"] = FieldTune.RANGE_GROUPS,
                    ["LEADER_HIT_STYLE"] = FieldTune.LEADER_HIT_STYLE,
                    ["CHAIN_KINDS"] = FieldTune.CHAIN_KINDS,
                    ["DROP_PENDING_MS"] = FieldTune.DROP_PENDING_MS,
                    ["DRAG_HOLD_TILES"] = FieldTune.DRAG_HOLD_TILES,
                    ["DEPLOY_REPLAY_MS"] = FieldTune.DEPLOY_REPLAY_MS,
                },
                ["exitText"] = UiMatchChrome.EXIT_TEXT,
                ["away"] = away,
                ["skins"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["set"] = setOut, ["setSkin"] = setSkinOut, ["clear"] = clearOut, ["for"] = forOut,
                },
            };
            CheckStr("uiextras", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("uiextras 对拍 " + n + " 项");
        return n;
    }
}
