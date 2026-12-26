// Stronghold.Sim.Parity / ComponentsUiParity.cs
//
// ui/components.js 的纯部分对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareComponentsUi(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var romans = new List<object>();
            foreach (var v in spec.GetProperty("numValues").EnumerateArray()) romans.Add(ComponentsUi.Roman(FromJson(v)));

            var tiers = new List<object>();
            foreach (var v in spec.GetProperty("tiers").EnumerateArray()) tiers.Add(ComponentsUi.TierLevel(FromJson(v)));

            var deadlines = new List<object>();
            foreach (var v in spec.GetProperty("deadlines").EnumerateArray())
            {
                object d = FromJson(v);
                deadlines.Add(new List<object> { ComponentsUi.HasDeadline(d), ComponentsUi.SecondsLeft(d, 4000) });
            }

            var doctors = new List<object>();
            foreach (var v in spec.GetProperty("doctor").EnumerateArray()) doctors.Add(ComponentsUi.DoctorNo(FromJson(v)));

            var pings = new List<object>();
            foreach (var row in spec.GetProperty("pings").EnumerateArray())
                pings.Add(ComponentsUi.PingInfo(FromJson(row[0]), row[1].GetBoolean()));

            var diffs = new List<object>();
            var modes = new List<object>();
            foreach (var m in spec.GetProperty("modes").EnumerateArray()) modes.Add(FromJson(m));
            foreach (var d in spec.GetProperty("diffs").EnumerateArray())
            {
                object diff = FromJson(d);
                var row = new List<object>();
                foreach (var m in modes) row.Add(ComponentsUi.DifficultyInfo(diff, m));
                diffs.Add(row);
            }

            var progress = new List<object>();
            foreach (var row in spec.GetProperty("progress").EnumerateArray())
                progress.Add(ComponentsUi.ProgressInfo(FromJson(row[0]), FromJson(row[1])));

            var countdowns = new List<object>();
            foreach (var row in spec.GetProperty("countdowns").EnumerateArray())
            {
                bool hasSeconds = row.TryGetProperty("hasSeconds", out var hs) && hs.GetBoolean();
                object seconds = row.TryGetProperty("seconds", out var sv) ? FromJson(sv) : null;
                object deadline = row.TryGetProperty("deadline", out var dl) ? FromJson(dl) : null;
                double now = row.TryGetProperty("now", out var nw) ? nw.GetDouble() : 0;
                object total = row.TryGetProperty("total", out var tt) ? FromJson(tt) : null;
                double warnAt = row.TryGetProperty("warnAt", out var wa) ? wa.GetDouble() : 10;
                double bars = row.TryGetProperty("bars", out var bs) ? bs.GetDouble() : 5;
                countdowns.Add(ComponentsUi.CountdownInfo(hasSeconds, seconds, deadline, now, total, warnAt, (int)bars));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["icons"] = ComponentsUi.ICONS, ["romans"] = romans, ["tiers"] = tiers,
                ["deadlines"] = deadlines, ["doctors"] = doctors, ["pings"] = pings,
                ["difficulties"] = diffs, ["progress"] = progress, ["countdowns"] = countdowns,
            };
            CheckStr("componentsui", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("componentsui 对拍 " + n + " 项");
        return n;
    }
}
