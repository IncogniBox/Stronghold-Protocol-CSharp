// Stronghold.Sim.Parity / FieldHostParity.cs
//
// public/js/ui/fieldHost.js 的相机避让几何对拍：HUD_REM / hudPadding / hudBands / cornerBand。
// 脚本顺序与 tools/dump-fieldhost.mjs 一致（doms × kinds × sizes × shops）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareFieldHost(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var kinds = spec.GetProperty("kinds").EnumerateArray().Select(k => k.ValueKind == JsonValueKind.Null ? null : k.GetString()).ToList();
            var sizes = spec.GetProperty("sizes").EnumerateArray()
                .Select(s => (s.GetProperty("width").GetDouble(), s.GetProperty("height").GetDouble())).ToList();
            var shops = spec.GetProperty("shops").EnumerateArray().Select(s => s.ValueKind == JsonValueKind.Null ? (bool?)null : s.GetBoolean()).ToList();

            var pads = new List<object>();
            var bands = new List<object>();
            foreach (var dj in spec.GetProperty("doms").EnumerateArray())
            {
                var dom = new FieldHostDom
                {
                    rem = dj.TryGetProperty("rem", out var r) ? r.GetDouble() : 100,
                    fieldTop = dj.TryGetProperty("oy", out var oy) ? oy.GetDouble() : 0,
                    hudTop = dj.TryGetProperty("hudTop", out var ht) ? ht.GetDouble() : (double?)null,
                    hudBottom = dj.TryGetProperty("hudBottom", out var hb) ? hb.GetDouble() : (double?)null,
                    coarse = dj.TryGetProperty("coarse", out var co) && co.ValueKind == JsonValueKind.True,
                    tapMin = dj.TryGetProperty("tapMin", out var tm) ? tm.GetDouble() : 0,
                };
                if (dj.TryGetProperty("buttons", out var btns) && btns.ValueKind == JsonValueKind.Array)
                    foreach (var b in btns.EnumerateArray())
                        dom.cornerButtons.Add((b.GetProperty("top").GetDouble(), b.GetProperty("height").GetDouble()));

                var bandsThis = new List<object>();
                foreach (var kind in kinds)
                    foreach (var (w, h) in sizes)
                    {
                        pads.Add(FieldHost.HudPadding(kind, w, h, dom));
                        foreach (var shop in shops)
                            bandsThis.Add(FieldHost.HudBands(kind, w, h, dom, shop == false));
                    }
                bands.Add(bandsThis);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rem"] = new Dictionary<string, object>(
                    FieldHost.HUD_REM.ToDictionary(kv => kv.Key, kv => (object)kv.Value), StringComparer.Ordinal),
                ["pads"] = pads, ["bands"] = bands,
            };
            CheckStr("fieldhost", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("field host pure: " + n + " 项");
        return n;
    }
}
