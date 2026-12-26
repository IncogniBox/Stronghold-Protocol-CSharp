// Stronghold.Sim.Parity / BandProgressParity.cs
//
// 上游 0.4 `server/match/bandProgress.js` 的对拍：`progress` / `roundProgress`、
// 只认数字计数（数字字符串不算）、回合计数严格等值。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBandProgress(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var rows = new List<object>();
            foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                var bandEl = cs.GetProperty("band");
                var band = bandEl.ValueKind == JsonValueKind.Null
                    ? null : FromJson(bandEl) as Dictionary<string, object>;
                var counters = FromJson(cs.GetProperty("counters")) as Dictionary<string, object>;
                double round = cs.GetProperty("round").GetDouble();
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(),
                    ["out"] = MatchBandCommands.ProgressView(band, counters, round),
                });
            }
            CheckStr("bandprogress", Canon(new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = rows }),
                c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("bandprogress 对拍 " + n + " 项");
        return n;
    }
}
