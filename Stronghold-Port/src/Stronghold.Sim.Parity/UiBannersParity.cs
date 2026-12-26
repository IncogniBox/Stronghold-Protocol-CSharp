// Stronghold.Sim.Parity / UiBannersParity.cs
//
// public/js/ui/connBanner.js 的 bannerVisible 对拍（0.4 已删 goalBanner.js）。
// 脚本顺序与 tools/dump-ui-banners.mjs 一致（flags 外层、conns 内层）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiBanners(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var conns = spec.GetProperty("conns").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(x))
                .ToList();

            var visible = new List<object>();
            foreach (var f in spec.GetProperty("flags").EnumerateArray())
            {
                bool entered = f[0].GetBoolean(), restoring = f[1].GetBoolean(), stale = f[2].GetBoolean();
                foreach (var conn in conns)
                    visible.Add((object)ConnBanner.BannerVisible(conn, entered, restoring, stale));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["visible"] = visible,
            };
            CheckStr("uibanners", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui banners pure: " + n + " 项");
        return n;
    }
}
