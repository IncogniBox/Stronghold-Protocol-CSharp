// Stronghold.Sim.Parity / ProtocolSceneParity.cs
//
// ui/protocolScene.js 的等距几何对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareProtocolScene(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var points = spec.GetProperty("points").EnumerateArray()
                .Select(p => new[] { p[0].GetDouble(), p[1].GetDouble(), p[2].GetDouble() }).ToList();
            var isos = points.Select(p => ProtocolScene.Iso(p[0], p[1], p[2]))
                .Select(p => (object)new List<object> { p[0], p[1] }).ToList();
            var pts = points.Select(p => (object)ProtocolScene.Pt(ProtocolScene.Iso(p[0], p[1], p[2]))).ToList();

            var defenders = spec.GetProperty("nList").EnumerateArray()
                .Select(x => (object)ProtocolScene.Defenders(x.GetDouble())).ToList();

            var counts = spec.GetProperty("diffs").EnumerateArray().Select(d =>
            {
                string diff = d.ValueKind == JsonValueKind.String ? d.GetString() : null;
                double count = ProtocolScene.CountFor(diff);
                return (object)KitShared.M("count", count, "spikes", ProtocolScene.SpikeCountFor(diff),
                    "paths", ProtocolScene.SpikePaths(ProtocolScene.SpikeCountFor(diff)));
            }).ToList();

            var pads = ProtocolScene.PadPolys();
            var grid = ProtocolScene.GridLines();
            var callout = ProtocolScene.Callout();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["isos"] = isos,
                ["pts"] = pts,
                ["defenders"] = defenders,
                ["counts"] = counts,
                ["hull"] = ProtocolScene.HullFaces(),
                ["seams"] = ProtocolScene.SeamLines(),
                ["pads"] = pads,
                ["grid"] = grid,
                ["spikes"] = ProtocolScene.SpikeTriangles(),
                ["mast"] = new List<object> { ProtocolScene.MastTop()[0], ProtocolScene.MastTop()[1] },
                ["callAt"] = new List<object> { ProtocolScene.CallAt()[0], ProtocolScene.CallAt()[1] },
                ["labels"] = spec.GetProperty("labels").EnumerateArray()
                    .Select(x => (object)ProtocolScene.DefLabel(x.GetDouble())).ToList(),
                ["callout"] = callout,
            };
            CheckStr("protocolscene", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("protocolscene 对拍 " + n + " 项");
        return n;
    }
}
