// Stronghold.Sim.Parity / VfxFlightParity.cs
//
// public/js/render/vfx/flight.js 的对拍：投射物部件、ParacurveMovement 抛物线 + arcHeight、AmiyaS2Movement 摆动。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> PartDict(VfxFlight.Parts p) => new Dictionary<string, object>(StringComparer.Ordinal)
    {
        ["main"] = p.main, ["rope"] = p.rope, ["chain"] = p.chain,
        ["life"] = p.life.HasValue ? (object)p.life.Value : null,
    };

    static void CompareVfxFlight(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxflight.run") { Fail("vfxflight: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var seeds = spec.GetProperty("arcSeeds").EnumerateArray().Select(x => (int)x.GetDouble()).ToList();
            var ks = spec.GetProperty("ks").EnumerateArray().Select(x => x.GetDouble()).ToList();
            var hts = spec.GetProperty("hts").EnumerateArray().Select(x => x.GetDouble()).ToList();

            // ---- 部件 ----
            var partsOut = new List<object>();
            foreach (var pe in spec.GetProperty("parts").EnumerateArray())
            {
                var proj = pe.GetProperty("proj").ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(pe.GetProperty("proj"));
                partsOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = pe.GetProperty("name").GetString(), ["out"] = PartDict(VfxFlight.ProjectileParts(proj)),
                });
            }

            // ---- 抛物线 / arcHeight ----
            var arcsOut = new List<object>();
            foreach (var ae in spec.GetProperty("arcs").EnumerateArray())
            {
                string nm = ae.GetProperty("name").GetString();
                var mv = (Dictionary<string, object>)FromJson(ae.GetProperty("mv"));
                double hs = ae.GetProperty("hs").GetDouble();
                double ht = ae.GetProperty("ht").GetDouble();
                double dist = ae.GetProperty("dist").GetDouble();
                bool allSeeds = nm == "randomHeight" || nm == "randomInverse";
                var rows = new List<object>();
                foreach (var seed in allSeeds ? seeds : seeds.Take(2))
                {
                    var arc = VfxFlight.Paracurve(mv, hs, ht, dist, seed);
                    var hsRows = new List<object>();
                    if (arc != null)
                        foreach (var k in ks)
                            foreach (var endHt in hts)
                                hsRows.Add(new List<object> { k, endHt, VfxFlight.ArcHeight(arc, k, endHt) });
                    rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["seed"] = (double)seed,
                        ["arc"] = arc != null ? (object)arc.ToDict() : null,
                        ["hs"] = hsRows,
                    });
                }
                arcsOut.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = nm, ["rows"] = rows });
            }

            // ---- 摆动 ----
            var wobOut = new List<object>();
            foreach (var we in spec.GetProperty("wobble").EnumerateArray())
            {
                var mv = (Dictionary<string, object>)FromJson(we.GetProperty("mv"));
                var rows = new List<object>();
                foreach (var seed in seeds)
                {
                    var w = VfxFlight.Wobble(mv, seed);
                    rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["seed"] = (double)seed,
                        ["out"] = w != null ? (object)w.ToDict() : null,
                    });
                }
                wobOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = we.GetProperty("name").GetString(), ["rows"] = rows,
                });
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["parts"] = partsOut, ["arcs"] = arcsOut, ["wobble"] = wobOut,
            };
            CheckStr("vfxflight " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx flight: " + n + " 项");
    }
}
