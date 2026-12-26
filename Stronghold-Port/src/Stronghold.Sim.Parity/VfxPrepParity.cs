// Stronghold.Sim.Parity / VfxPrepParity.cs
//
// public/js/render/promote.js + boardArt.js 的纯逻辑对拍（promotionsOf / sourceUrl）。
using System;
using System.Collections.Generic;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class PrepFakeAssets : VfxPrep.IBoardAssets
    {
        public readonly List<object> Calls = new List<object>();
        static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal) { "c", "noext", ".hidden" };
        public string LocalUrl(string group, string name)
        {
            Calls.Add(new List<object> { group, name });
            if (name == "empty") return "";
            if (name == "nonstr") return null;
            if (name == "nil") return null;
            return Seen.Contains(name) ? "local/" + group + "/" + name + ".png" : null;
        }
    }

    static int CompareVfxPrep(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = FromJson(spec.GetProperty("chess")) as Dictionary<string, object>;
            object ChessOf(object id)
                => id is string s && chess != null && chess.TryGetValue(s, out var v) ? v : null;

            var cases = new List<object[]>
            {
                new object[] { FromJson(spec.GetProperty("prev")), FromJson(spec.GetProperty("next")) },
                new object[] { new List<object>(), FromJson(spec.GetProperty("next")) },
                new object[] { FromJson(spec.GetProperty("prev2")), FromJson(spec.GetProperty("next2")) },
                new object[] { FromJson(spec.GetProperty("prev3")), FromJson(spec.GetProperty("next3")) },
                new object[] { FromJson(spec.GetProperty("prev")), null },
            };
            var promos = new List<object>();
            foreach (var cc in cases)
            {
                var entries = new List<object>();
                foreach (var kv in VfxPrep.PromotionsOf(cc[0], cc[1], ChessOf))
                    entries.Add(new List<object> { kv.Key, kv.Value });
                promos.Add(entries);
            }

            var paths = new List<string>();
            foreach (var p in spec.GetProperty("paths").EnumerateArray()) paths.Add(p.GetString());
            var assets = new PrepFakeAssets();
            var urls = new List<object>();
            foreach (var p in paths) urls.Add(VfxPrep.SourceUrl(assets, p));
            var urlsNull = new List<object>();
            for (int i = 0; i < 3; i++) urlsNull.Add(VfxPrep.SourceUrl(null, paths[i]));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["BOARD_GROUP"] = VfxPrep.BOARD_GROUP,
                ["promos"] = promos,
                ["urls"] = urls,
                ["urlsNull"] = urlsNull,
                ["calls"] = assets.Calls,
            };
            CheckStr("vxprep", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx prep pure: " + n + " 项");
        return n;
    }
}
