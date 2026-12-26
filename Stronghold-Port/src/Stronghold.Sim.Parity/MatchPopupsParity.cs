// Stronghold.Sim.Parity / MatchPopupsParity.cs
//
// public/js/ui/matchPopups.js 的纯判定对拍：ROUND_POPUP_MS / BATTLE_OVER_MS / roundDigits / roundsToBoss / phasePopupOf。
// 脚本顺序与 tools/dump-matchpopups.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareMatchPopups(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var ns = spec.GetProperty("ns").EnumerateArray().Select(v => (object)MatchPopups.RoundDigits(FromJson(v))).ToList();
            var pubs = spec.GetProperty("pubs").EnumerateArray().Select(p =>
                (object)(p.ValueKind == JsonValueKind.Null ? MatchPopups.RoundsToBoss(null)
                    : MatchPopups.RoundsToBoss((Dictionary<string, object>)FromJson(p)))).ToList();
            var banners = spec.GetProperty("banners").EnumerateArray()
                .Select(b => b.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(b)).ToList();
            var popup = new List<object>();
            foreach (var ph in spec.GetProperty("phases").EnumerateArray())
            {
                string phase = ph.ValueKind == JsonValueKind.String ? ph.GetString() : null;
                foreach (var b in banners) popup.Add(MatchPopups.PhasePopupOf(phase, b));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ms"] = new List<object> { MatchPopups.ROUND_POPUP_MS },
                ["digits"] = ns, ["boss"] = pubs, ["popup"] = popup,
            };
            CheckStr("matchpopups", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("match popups pure: " + n + " 项");
        return n;
    }
}
