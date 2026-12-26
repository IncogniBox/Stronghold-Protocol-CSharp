// Stronghold.Sim.Parity / VfxBoardAtlasParity.cs
//
// public/js/render/board3d/atlas.js 的纯逻辑对拍（SOURCES / SURFACES / cleanSurface / resolveUvTable /
// surfaceUV / sideRect / tintRgb）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> BAArr(double[] xs) => xs.Select(x => (object)x).ToList();

    static Dictionary<string, object> BARaw(BoardSurface s)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["src"] = s.src, ["rect"] = BAArr(s.rect),
        };
        if (s.hasRot) d["rot"] = (double)s.rot;
        if (s.hasFlipX) d["flipX"] = s.flipX;
        if (s.hasTint) d["tint"] = s.tint;
        return d;
    }

    static Dictionary<string, object> BAClean(BoardSurface s)
    {
        if (s == null) return null;
        var d = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["src"] = s.src, ["rect"] = BAArr(s.rect), ["rot"] = (double)s.rot, ["flipX"] = s.flipX,
        };
        if (s.hasTint) d["tint"] = s.tint;
        return d;
    }

    static Dictionary<string, object> BATable(BoardSurface s)
    {
        if (s == null) return null;
        var d = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["src"] = s.src, ["rect"] = BAArr(s.rect), ["rot"] = (double)s.rot, ["flipX"] = s.flipX,
        };
        if (s.hasTint) d["tint"] = s.tint;
        return d;
    }

    static int CompareVfxBoardAtlas(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var sources = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in VfxBoardAtlas.SOURCES)
                sources[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["w"] = kv.Value.w, ["h"] = kv.Value.h,
                };
            var raw = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in VfxBoardAtlas.SURFACES) raw[kv.Key] = BARaw(kv.Value);

            var cleans = new List<object>();
            foreach (var cc in spec.GetProperty("cleanCases").EnumerateArray())
                cleans.Add(BAClean(VfxBoardAtlas.CleanSurface(FromJson(cc))));

            var tables = new List<object>();
            foreach (var tc in spec.GetProperty("tableCases").EnumerateArray())
            {
                var tiles = FromJson(tc.GetProperty("tiles"));
                var table = VfxBoardAtlas.ResolveUvTable(tiles);
                var td = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in table) td[kv.Key] = BATable(kv.Value);
                tables.Add(td);
            }

            var flip = spec.GetProperty("flipSurface");
            var flipSurface = VfxBoardAtlas.CleanSurface(FromJson(flip));
            var uvs = new List<object>();
            foreach (var uc in spec.GetProperty("uvCases").EnumerateArray())
            {
                string key = uc[0].GetString();
                var sub = uc[1].ValueKind == JsonValueKind.Null ? null : uc[1].EnumerateArray().Select(x => x.GetDouble()).ToArray();
                double inset = uc[2].GetDouble();
                var surface = key == "flipSurf" ? flipSurface : VfxBoardAtlas.ResolveUvTable(null)[key];
                uvs.Add(BAArr(VfxBoardAtlas.SurfaceUV(surface, sub, inset)));
            }

            var sides = new List<object>();
            foreach (var sc in spec.GetProperty("sideCases").EnumerateArray())
            {
                var surface = VfxBoardAtlas.ResolveUvTable(null)[sc[0].GetString()];
                sides.Add(BAArr(VfxBoardAtlas.SideRect(surface, sc[1].GetDouble(), sc[2].GetDouble())));
            }

            var tints = new List<object>();
            foreach (var tc in spec.GetProperty("tintCases").EnumerateArray())
                tints.Add(BAArr(VfxBoardAtlas.TintRgb(FromJson(tc))));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["SOURCES"] = sources,
                ["SURFACES"] = raw,
                ["cleans"] = cleans,
                ["tables"] = tables,
                ["uvs"] = uvs,
                ["sides"] = sides,
                ["tints"] = tints,
            };
            CheckStr("vxboardatlas", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx board atlas pure: " + n + " 项");
        return n;
    }
}
