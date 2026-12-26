// Stronghold.Sim.Parity / TeamPanelParity.cs
//
// public/js/ui/teamPanel.js 的纯助手对拍：rowLp / teammateFieldShown / teammateClickWatches / prepDblClickWatches /
// rowLpTip / AVATAR_CLICK_GAP_MS。脚本顺序与 tools/dump-teampanel.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareTeamPanel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            Dictionary<string, object> Obj(JsonElement e)
                => e.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(e);

            var players = spec.GetProperty("players").EnumerateArray().Select(Obj).ToList();
            var pubs = spec.GetProperty("pubs").EnumerateArray().Select(Obj).ToList();
            var selfs = spec.GetProperty("selfs").EnumerateArray().Select(Obj).ToList();
            var ulocals = spec.GetProperty("ulocal").EnumerateArray().Select(Obj).ToList();

            var rows = new List<object>();
            foreach (var p in players)
                foreach (var pub in pubs)
                    foreach (var self in selfs)
                        foreach (var ul in ulocals)
                            rows.Add(TeamPanel.RowLp(p, pub, self, ul, 10d));

            var shown = spec.GetProperty("shown").EnumerateArray()
                .Select(pair => (object)TeamPanel.TeammateFieldShown(FromJson(pair[0]), Obj(pair[1]))).ToList();

            var click = spec.GetProperty("click").EnumerateArray().Select(triple =>
            {
                var o = (Dictionary<string, object>)FromJson(triple[0]);
                bool asked = o != null && o.TryGetValue("askedRecently", out var ar) && Json.Truthy(ar);
                object observe = o != null && o.TryGetValue("observe", out var ob) ? ob : null;
                return (object)TeamPanel.TeammateClickWatches(observe, FromJson(triple[1]), Obj(triple[2]), asked);
            }).ToList();

            var dbl = spec.GetProperty("dbl").EnumerateArray().Select(list =>
            {
                var o = (Dictionary<string, object>)FromJson(list);
                object Get2(string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
                bool hasObserve = Json.Truthy(Get2("hasObserve"));
                var view = Get2("view") as Dictionary<string, object>;
                Func<object, object> canObserve = hasObserve ? (_ => view) : null;
                return (object)TeamPanel.PrepDblClickWatches(Get2("phase") as string, Json.Truthy(Get2("self")),
                    hasObserve, canObserve, Get2("watching"), Get2("player") as Dictionary<string, object>,
                    Json.Truthy(Get2("askedRecently")));
            }).ToList();

            var tips = spec.GetProperty("tips").EnumerateArray()
                .Select(l => (object)TeamPanel.RowLpTip(Obj(l), 10d)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gap"] = TeamPanel.AVATAR_CLICK_GAP_MS, ["rowLp"] = rows, ["shown"] = shown,
                ["click"] = click, ["dbl"] = dbl, ["tips"] = tips,
            };
            CheckStr("teampanel", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("team panel pure: " + n + " 项");
        return n;
    }
}
