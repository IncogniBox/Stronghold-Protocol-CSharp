// Stronghold.Sim.Parity / UiFormatParity.cs
//
// public/js/ui/gameLogic/format.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiFormat(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var snaps = new List<object>();
            foreach (var s in spec.GetProperty("snaps").EnumerateArray())
                snaps.Add(Format.SnapHud(s.ValueKind == JsonValueKind.Null ? null
                    : (Dictionary<string, object>)FromJson(s)));

            var fracs = new List<object>();
            var fracRaw = new List<double?>();
            foreach (var b in spec.GetProperty("bossHp").EnumerateArray())
                fracs.Add(Format.BossFrac(b.ValueKind == JsonValueKind.Null ? null
                    : (Dictionary<string, object>)FromJson(b)));
            foreach (var f in spec.GetProperty("fracs").EnumerateArray())
                fracRaw.Add(f.ValueKind == JsonValueKind.Null ? (double?)null : f.GetDouble());
            var pcts = fracRaw.Select(f => (object)Format.BossPctText(f)).ToList();

            var flags = new List<object>();
            foreach (var fc in spec.GetProperty("flags").EnumerateArray())
                flags.Add(Format.HasFlag(FromJson(fc[0]), fc[1].GetInt32()));

            var intervals = new List<object>();
            foreach (var ic in spec.GetProperty("intervals").EnumerateArray())
                intervals.Add(Format.AttackInterval(FromJson(ic[0]),
                    ic.GetArrayLength() > 1 ? FromJson(ic[1]) : null));

            var nums = spec.GetProperty("nums").EnumerateArray()
                .Select(v => (object)Format.FmtNum(FromJson(v))).ToList();

            var box = new List<object>();
            foreach (var g in spec.GetProperty("grids").EnumerateArray())
                box.Add(Format.RangeGridBox(g.ValueKind == JsonValueKind.Null ? null : FromJson(g) as List<object>));
            var boxMirror = new List<object>();
            foreach (var g in spec.GetProperty("grids").EnumerateArray())
                boxMirror.Add(Format.RangeGridBox(g.ValueKind == JsonValueKind.Null ? null : FromJson(g) as List<object>, true));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["status"] = Format.STATUS_META, ["snap"] = snaps, ["frac"] = fracs, ["pct"] = pcts,
                ["flag"] = flags, ["interval"] = intervals, ["num"] = nums, ["box"] = box,
                ["boxMirror"] = boxMirror,
            };
            CheckStr("uiformat", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui format pure: " + n + " 项");
        return n;
    }
}
