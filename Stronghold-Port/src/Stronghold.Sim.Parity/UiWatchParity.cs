// Stronghold.Sim.Parity / UiWatchParity.cs
//
// public/js/ui/gameLogic/watch.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiWatch(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var pub = (Dictionary<string, object>)FromJson(spec.GetProperty("pub"));
            var pubPrep = (Dictionary<string, object>)FromJson(spec.GetProperty("pubPrep"));

            var own = new List<object> { Watch.OwnFieldId("p1"), Watch.OwnFieldId(5.0), Watch.OwnFieldId(null) };
            var home = new List<object>();
            foreach (var hc in spec.GetProperty("home").EnumerateArray())
            {
                var id = FromJson(hc[0]);
                Dictionary<string, object> p;
                if (hc[1].TryGetProperty("phase", out var phEl))
                    p = phEl.GetString() == "PREP" ? pubPrep : pub;
                else p = (Dictionary<string, object>)FromJson(hc[1]);
                home.Add(Watch.HomeFieldId(p, id));
            }
            var cycle = new List<object>();
            foreach (var cc in spec.GetProperty("cycles").EnumerateArray())
                cycle.Add(Watch.CycleField(FromJson(cc[0]) as List<object>, cc[1].ValueKind == JsonValueKind.Null ? null : cc[1].GetString(),
                    cc[2].GetDouble()));
            var target = new List<object>();
            foreach (var tc in spec.GetProperty("targets").EnumerateArray())
            {
                var pubObj = tc[1].GetProperty("phase").GetString() == "PREP" ? pubPrep
                    : tc[1].GetProperty("phase").GetString() == "FINAL_ASSAULT"
                        ? new Dictionary<string, object>(pub, StringComparer.Ordinal) { ["phase"] = "FINAL_ASSAULT" }
                        : pub;
                target.Add(Watch.WatchTarget(FromJson(tc[0]) as Dictionary<string, object>, pubObj, FromJson(tc[2])));
            }
            var sw = new List<object>();
            foreach (var sc in spec.GetProperty("switch").EnumerateArray())
                sw.Add(Watch.SwitcherLabel(pub, sc[1].GetString(), FromJson(sc[2]), sc[3].GetBoolean()));
            var label = new List<object>();
            foreach (var lc in spec.GetProperty("labels").EnumerateArray())
                label.Add(Watch.FieldLabel(FromJson(lc[0]) as Dictionary<string, object>, pub, FromJson(lc[2])));
            var bubbles = new List<object>();
            foreach (var ec in spec.GetProperty("emotes").EnumerateArray())
            {
                var list = Watch.ActiveBubbles(FromJson(ec) as List<object>, 2000);
                bubbles.Add(list.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList());
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["own"] = own, ["home"] = home, ["cycle"] = cycle, ["target"] = target,
                ["switch"] = sw, ["label"] = label, ["bubbles"] = bubbles,
            };
            CheckStr("uiwatch", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui watch pure: " + n + " 项");
        return n;
    }
}
