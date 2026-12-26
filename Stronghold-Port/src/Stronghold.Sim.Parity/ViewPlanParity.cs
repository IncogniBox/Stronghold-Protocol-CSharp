// Stronghold.Sim.Parity / ViewPlanParity.cs
//
// render/app/view.js 的对拍（0.4：固定 19×21，没有布局参数）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareViewPlan(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var kinds = new List<object>();
            foreach (var k in spec.GetProperty("kinds").EnumerateArray()) kinds.Add(FromJson(k));
            var optsList = new List<Dictionary<string, object>>();
            foreach (var o in spec.GetProperty("opts").EnumerateArray()) optsList.Add(FromJson(o) as Dictionary<string, object>);

            var views = new List<object>();
            foreach (var kind in kinds)
            {
                var byOpt = new List<object>();
                foreach (var opts in optsList)
                {
                    var vk = ViewPlan.ViewKind(kind, opts);
                    byOpt.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["kind"] = vk,
                        ["pen"] = ViewPlan.ShowsPen(vk),
                        ["penShown"] = ViewPlan.PenShown(vk),
                        ["leader"] = ViewPlan.LeaderShown(vk),
                        ["area"] = ViewPlan.RestView(vk)["area"],
                        ["band"] = ViewPlan.BandFor(vk),
                        ["field"] = ViewPlan.FieldRows(vk),
                        ["rest"] = ViewPlan.RestView(vk),
                    });
                }
                views.Add(byOpt);
            }

            var flights = new List<object>();
            foreach (var pair in spec.GetProperty("flights").EnumerateArray())
                flights.Add(ViewPlan.FlightView(pair[0].GetString(), pair[1].GetString()));

            var boardPrefs = new List<object>();
            foreach (var bp in spec.GetProperty("boardPrefs").EnumerateArray())
                boardPrefs.Add(ViewPlan.BoardPreference(FromJson(bp[0]), FromJson(bp[1])));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["views"] = views, ["flights"] = flights, ["boardPrefs"] = boardPrefs,
            };
            CheckStr("viewplan", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("viewplan 对拍 " + n + " 项");
        return n;
    }
}
