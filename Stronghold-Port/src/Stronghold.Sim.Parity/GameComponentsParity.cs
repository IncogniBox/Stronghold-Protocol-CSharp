// Stronghold.Sim.Parity / GameComponentsParity.cs
//
// ui/gameComponents.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static double OptNum(JsonElement row, string key, double fallback)
        => row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fallback;

    static object Opt(JsonElement row, string key)
        => row.TryGetProperty(key, out var v) ? FromJson(v) : null;

    static int CompareGameComponents(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var gears = new List<object>();
            foreach (var g in spec.GetProperty("gears").EnumerateArray())
            {
                if (g.ValueKind != JsonValueKind.Object)
                {
                    gears.Add(GameComponents.GearPath());
                    continue;
                }
                gears.Add(GameComponents.GearPath(
                    (int)OptNum(g, "teeth", 8), OptNum(g, "rTip", 10), OptNum(g, "rRoot", 7.4),
                    OptNum(g, "tipW", 3.2), OptNum(g, "rootW", 4.4), OptNum(g, "rHole", 3.3)));
            }

            var thumbs = new List<object>();
            foreach (var row in spec.GetProperty("thumbs").EnumerateArray())
            {
                string kind = row.TryGetProperty("kind", out var k) ? k.GetString() : "chess";
                string id = row.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String ? idEl.GetString() : null;
                var rec = Opt(row, "rec") as Dictionary<string, object>;
                var item = Opt(row, "item") as Dictionary<string, object>;
                var token = Opt(row, "token") as Dictionary<string, object>;
                var enemy = Opt(row, "enemy") as Dictionary<string, object>;
                object golden = Opt(row, "golden");
                object tier = Opt(row, "tier");
                bool showTier = !row.TryGetProperty("showTier", out var st) || st.ValueKind != JsonValueKind.False;
                object title = Opt(row, "title");
                thumbs.Add(GameComponents.ThumbFacts(kind, id, rec, item, token, enemy, golden, tier, showTier, title));
            }

            var lps = new List<object>();
            foreach (var row in spec.GetProperty("lps").EnumerateArray())
            {
                object value = FromJson(row[0]);
                object pending = row.GetArrayLength() > 1 ? FromJson(row[1]) : null;
                object note = row.GetArrayLength() > 2 ? FromJson(row[2]) : null;
                object tip = row.GetArrayLength() > 3 ? FromJson(row[3]) : null;
                lps.Add(GameComponents.LpDisplay(value, pending, note, tip));
            }

            var pieces = new List<object>();
            foreach (var pair in spec.GetProperty("pieces").EnumerateArray())
                pieces.Add(GameComponents.IsGoldenPiece(FromJson(pair[0]), FromJson(pair[1])));

            var diy = new List<object>();
            foreach (var b in spec.GetProperty("backups").EnumerateArray())
            {
                object backups = FromJson(b);
                var row = new List<object>();
                foreach (var id in spec.GetProperty("tokenIds").EnumerateArray())
                    row.Add(GameComponents.DiyToken(backups, FromJson(id)));
                diy.Add(row);
            }

            var bonds = new List<object>();
            foreach (var b in spec.GetProperty("bonds").EnumerateArray())
                bonds.Add(GameComponents.BondGlyphText(FromJson(b)));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gears"] = gears, ["glyphs"] = GameComponents.GLYPHS, ["thumbs"] = thumbs,
                ["lps"] = lps, ["pieces"] = pieces, ["diyTokens"] = diy, ["bondTexts"] = bonds,
            };
            CheckStr("gamecomponents", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("gamecomponents 对拍 " + n + " 项");
        return n;
    }
}
