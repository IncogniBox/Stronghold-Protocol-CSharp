// Stronghold.Sim.Parity / BossPlatesParity.cs
//
// public/js/ui/bossPlates.js 的纯逻辑对拍：时长常量 / bossRoundOver / endPlateOf / finalPlateRows / finalRowsY /
// bossIconOf。脚本顺序与 tools/dump-bossplates.mjs 一致（phases 外层、pubs 内层）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBossPlates(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tables = (Dictionary<string, object>)FromJson(spec.GetProperty("tables"));
            var bosses = (Dictionary<string, object>)tables["bosses"];
            object assets = tables["assets"];

            Dictionary<string, object> Pub(JsonElement e)
                => e.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(e);

            var pubs = spec.GetProperty("pubs").EnumerateArray().Select(Pub).ToList();
            var over = pubs.Select(p => (object)BossPlates.BossRoundOver(p)).ToList();

            var end = new List<object>();
            foreach (var ph in spec.GetProperty("phases").EnumerateArray())
            {
                string phase = ph.ValueKind == JsonValueKind.String ? ph.GetString() : null;
                foreach (var p in pubs) end.Add(BossPlates.EndPlateOf(phase, p));
            }

            var rows = spec.GetProperty("rowPubs").EnumerateArray()
                .Select(p => (object)BossPlates.FinalPlateRows(Pub(p))).ToList();
            var ys = spec.GetProperty("ns").EnumerateArray()
                .Select(v => (object)BossPlates.FinalRowsY(FromJson(v))).ToList();
            var icons = spec.GetProperty("bosses").EnumerateArray().Select(id =>
            {
                object bossId = id.ValueKind == JsonValueKind.Null ? null : FromJson(id);
                return (object)BossPlates.BossIconOf(bossId, assets,
                    bid => bosses.TryGetValue(DataUtils.JsString(bid), out var b) ? b : null);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ms"] = new List<object> { BossPlates.FINAL_PLATE_MS, BossPlates.CORE_PLATE_MS, BossPlates.END_PLATE_MS },
                ["over"] = over, ["end"] = end, ["rows"] = rows, ["ys"] = ys, ["icons"] = icons,
            };
            CheckStr("bossplates", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("boss plates pure: " + n + " 项");
        return n;
    }
}
