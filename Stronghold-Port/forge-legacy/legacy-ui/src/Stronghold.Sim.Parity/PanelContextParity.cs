// Stronghold.Sim.Parity / PanelContextParity.cs
//
// ui/extensions.js `panelContext(...)` 的装配对拍：键序、面板 / 整屏的分叉、extra 展开。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelContext(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var partsSpec = spec.GetProperty("parts");

            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var rec = FromJson(cs.GetProperty("rec")) as Dictionary<string, object>
                          ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var parts = new PanelContextParts
                {
                    Rec = rec,
                    Host = FromJson(cs.GetProperty("host")),
                    HostKey = FromJson(cs.GetProperty("hostKey")),
                    Session = Marker(partsSpec, "session"),
                    Net = Marker(partsSpec, "net"),
                    Data = Marker(partsSpec, "data"),
                    Log = Marker(partsSpec, "log"),
                    Me = Marker(partsSpec, "me"),
                    Cloud = Marker(partsSpec, "cloud"),
                    Battle = Marker(partsSpec, "battle"),
                    Screen = Marker(partsSpec, "screen"),
                    Actions = Marker(partsSpec, "actions"),
                    Ui = Marker(partsSpec, "ui"),
                    Extra = FromJson(cs.GetProperty("extra")) as Dictionary<string, object>,
                };
                var ctx = PanelContext.Build(parts);
                outs.Add(PanelContext.Entries(ctx));
            }

            CheckStr("panelcontext", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelcontext 对拍 " + n + " 项");
        return n;
    }

    static object Marker(JsonElement parts, string name)
        => parts.TryGetProperty(name, out var v) ? FromJson(v) : null;
}
