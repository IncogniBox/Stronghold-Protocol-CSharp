// Stronghold.Sim.Parity / PanelScreenParity.cs
//
// ui/extensions.js 的整屏三面对拍：actions.request / enter、ui.render / clear。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelScreen(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var requests = new List<object>();
            foreach (var item in spec.GetProperty("reqCases").EnumerateArray())
            {
                bool active = item[0].GetBoolean();
                bool closed = item[1].GetBoolean();
                string currentRoute = item[2].GetString();
                string route = item[3].GetString();
                var type = FromJson(item[4]);
                var fields = FromJson(item[5]);
                bool hasNet = item[6].GetBoolean();
                bool bad = item[7].GetBoolean();
                bool throwReq = item[8].GetBoolean();
                var rejected = new List<object>();
                var result = PanelScreenActions.Request("p/a", route, active, closed, currentRoute, type, fields, hasNet,
                    _ => bad ? "bad shape" : null,
                    (t, f) =>
                    {
                        if (throwReq) throw new Exception("boom");
                        return new Dictionary<string, object>(StringComparer.Ordinal) { ["t"] = t, ["f"] = f };
                    },
                    rejected);
                object shaped = result is PanelScreenActions.ScreenReject sr
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["reject"] = sr.Code }
                    : new Dictionary<string, object>(StringComparer.Ordinal) { ["value"] = result };
                requests.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["result"] = shaped, ["refused"] = rejected,
                });
            }

            var enters = new List<object>();
            foreach (var item in spec.GetProperty("enterCases").EnumerateArray())
            {
                string route = item[0].GetString();
                bool active = item[1].GetBoolean();
                bool closed = item[2].GetBoolean();
                var rawName = FromJson(item[3]);
                bool ready = item[4].GetBoolean();
                var rejected = new List<object>();
                string committed = null;
                bool ok = PanelScreenActions.Enter("p/a", route, active, closed, rawName, ready, v => committed = v, rejected);
                enters.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = ok, ["refused"] = rejected, ["committed"] = committed,
                });
            }

            var ui = new List<object>();
            foreach (var item in spec.GetProperty("uiCases").EnumerateArray())
            {
                bool hasHost = item[0].GetBoolean();
                bool active = item[1].GetBoolean();
                bool closed = item[2].GetBoolean();
                bool throwRender = item[3].GetBoolean();
                var rejected = new List<object>();
                bool render = PanelScreenActions.UiRender("p/a", hasHost, active, closed, _ =>
                {
                    if (throwRender) throw new Exception("boom");
                }, new Dictionary<string, object>(StringComparer.Ordinal) { ["v"] = 1.0 }, rejected);
                bool clear = PanelScreenActions.UiClear("p/a", hasHost, _ =>
                {
                    if (throwRender) throw new Exception("boom");
                }, rejected);
                ui.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["render"] = render, ["clear"] = clear, ["refused"] = rejected,
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["requests"] = requests, ["enters"] = enters, ["ui"] = ui,
            };
            CheckStr("panelscreen", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelscreen 对拍 " + n + " 项");
        return n;
    }
}
