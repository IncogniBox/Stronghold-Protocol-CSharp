// Stronghold.Sim.Parity / PanelProvidersParity.cs
//
// ui/extensions.js 的 appearance / sources 提供者注册判据对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelProviders(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var app = new List<object>();
            var src = new List<object>();
            foreach (var item in spec.GetProperty("cases").EnumerateArray())
            {
                var rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "p/a" };
                bool export = item.GetProperty("export").GetBoolean();
                string current = item.GetProperty("current").GetString();
                bool threw = item.GetProperty("threw").GetBoolean();
                string error = item.GetProperty("error").GetString();
                bool member = item.GetProperty("member").GetBoolean();
                var provided = FromJson(item.GetProperty("provided"));
                bool setOk = item.GetProperty("setOk").GetBoolean();
                var a = PanelProviders.RegisterAppearance(rec, export, current, threw, error, member, provided, setOk);
                var s = PanelProviders.RegisterSources(rec, export, current, threw, error, member, provided, setOk);
                app.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["action"] = a.Action.ToString(), ["code"] = a.Code, ["detail"] = a.Detail,
                });
                src.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["action"] = s.Action.ToString(), ["code"] = s.Code, ["detail"] = s.Detail,
                });
            }
            var outs = new Dictionary<string, object>(StringComparer.Ordinal) { ["appearance"] = app, ["sources"] = src };
            CheckStr("panelproviders", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelproviders 对拍 " + n + " 项");
        return n;
    }
}
