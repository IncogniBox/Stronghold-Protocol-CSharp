// Stronghold.Sim.Parity / SurfaceParity.cs
//
// shared/plugins/surface.js 的对拍：常量 / overlayNames / recordNames / buildSurface / surfaceMarkdown /
// uncoveredSdkExports。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Stronghold.Sim;

static partial class Program
{
    static Visual.Kind SurfaceKindFromJson(JsonElement e)
    {
        var k = new Visual.Kind();
        if (e.TryGetProperty("fields", out var fields))
        {
            k.fields = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in fields.EnumerateObject())
                k.fields[p.Name] = p.Value.ValueKind == JsonValueKind.String
                    ? (object)p.Value.GetString() : SurfaceKindFromJson(p.Value);
        }
        if (e.TryGetProperty("each", out var each))
        {
            k.each = each.ValueKind == JsonValueKind.String
                ? (object)each.GetString() : SurfaceKindFromJson(each);
            k.key = new Regex("^.*\\z", RegexOptions.CultureInvariant);
        }
        if (e.TryGetProperty("max", out var max)) k.max = max.GetDouble();
        if (e.TryGetProperty("keyName", out var kn)) k.keyName = kn.GetString();
        if (e.TryGetProperty("keyProblem", out var kp)) k.keyProblem = kp.GetBoolean();
        return k;
    }

    static List<Visual.AssetContainer> SurfaceContainersFromJson(JsonElement arr)
    {
        var list = new List<Visual.AssetContainer>();
        foreach (var c in arr.EnumerateArray())
        {
            var container = new Visual.AssetContainer
            {
                path = c.GetProperty("path").EnumerateArray().Select(x => x.GetString()).ToArray(),
                record = c.GetProperty("record").ValueKind == JsonValueKind.String
                    ? (object)c.GetProperty("record").GetString()
                    : SurfaceKindFromJson(c.GetProperty("record")),
            };
            if (c.TryGetProperty("keys", out var keys))
                container.keys = keys.EnumerateArray().Select(x => x.GetString()).ToArray();
            list.Add(container);
        }
        return list;
    }

    static int CompareSurface(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var c = spec.GetProperty("constants");
        CheckStr("surface.SURFACE_SINCE", Surface.SURFACE_SINCE, c.GetProperty("SURFACE_SINCE").GetString());
        CheckStr("surface.SURFACE_SINCE_NEXT", Surface.SURFACE_SINCE_NEXT, c.GetProperty("SURFACE_SINCE_NEXT").GetString());
        CheckStr("surface.SURFACE_MARKERS", Canon(Surface.SURFACE_MARKERS), Canon(FromJson(c.GetProperty("SURFACE_MARKERS"))));
        CheckStr("surface.SDK_EXPORTS", Canon(Surface.SDK_EXPORTS), Canon(FromJson(c.GetProperty("SDK_EXPORTS"))));
        CheckStr("surface.PLUGIN_API", Canon(Surface.PLUGIN_API), Canon(FromJson(c.GetProperty("PLUGIN_API"))));
        CheckStr("surface.SDK_ID", Sdk.SDK_ID, c.GetProperty("SDK_ID").GetString());
        CheckStr("surface.SDK_MEMBERS", Canon(Sdk.SDK_MEMBERS), Canon(FromJson(c.GetProperty("SDK_MEMBERS"))));
        n += 7;

        foreach (var o in spec.GetProperty("overlayCases").EnumerateArray())
        {
            var containersEl = o.GetProperty("containers");
            var containers = containersEl.ValueKind == JsonValueKind.Null
                ? null : SurfaceContainersFromJson(containersEl);
            CheckStr("surface.overlayNames[" + o.GetProperty("name").GetString() + "]",
                Canon(Surface.OverlayNames(containers)), o.GetProperty("out").GetString());
            n++;
        }

        foreach (var r in spec.GetProperty("recordCases").EnumerateArray())
        {
            var schemaEl = r.GetProperty("schema");
            var schema = schemaEl.ValueKind == JsonValueKind.Null
                ? null : (Dictionary<string, object>)FromJson(schemaEl);
            CheckStr("surface.recordNames[" + r.GetProperty("name").GetString() + "]",
                Canon(Surface.RecordNames(schema)), r.GetProperty("out").GetString());
            n++;
        }

        foreach (var s in spec.GetProperty("surfaceCases").EnumerateArray())
        {
            var extra = new Dictionary<string, object>(StringComparer.Ordinal);
            var dslEl = s.GetProperty("dsl");
            if (dslEl.ValueKind != JsonValueKind.Null) extra["dsl"] = FromJson(dslEl);
            var routesEl = s.GetProperty("routes");
            if (routesEl.ValueKind != JsonValueKind.Null) extra["studioRoutes"] = FromJson(routesEl);
            CheckStr("surface.buildSurface[" + s.GetProperty("name").GetString() + "]",
                Canon(Surface.BuildSurface(extra)), s.GetProperty("out").GetString());
            n++;
        }

        foreach (var m in spec.GetProperty("markdownCases").EnumerateArray())
        {
            var rowsEl = m.GetProperty("rows");
            var rows = rowsEl.ValueKind == JsonValueKind.Null
                ? Surface.BuildSurface() : (List<object>)FromJson(rowsEl);
            CheckStr("surface.markdown[" + m.GetProperty("name").GetString() + "]",
                Surface.SurfaceMarkdown(rows), m.GetProperty("out").GetString());
            n++;
        }

        foreach (var u in spec.GetProperty("uncoveredCases").EnumerateArray())
        {
            var ns = (Dictionary<string, object>)FromJson(u.GetProperty("ns"));
            var rowsEl = u.GetProperty("rows");
            var rows = rowsEl.ValueKind == JsonValueKind.Null
                ? Surface.BuildSurface() : (List<object>)FromJson(rowsEl);
            CheckStr("surface.uncovered[" + u.GetProperty("name").GetString() + "]",
                Canon(Surface.UncoveredSdkExports(ns, rows)), u.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("surface 对拍 " + n + " 项");
        return n;
    }
}
