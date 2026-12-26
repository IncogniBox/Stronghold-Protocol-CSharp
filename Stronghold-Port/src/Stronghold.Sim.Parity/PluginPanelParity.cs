// Stronghold.Sim.Parity / PluginPanelParity.cs
//
// ui/pluginPanel.js 的 nextChoice / warningText 对拍（插件名表 / 类别表 / 版本由用例提供）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginPanel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            if (name == "choice")
            {
                foreach (var e in spec.GetProperty("cases").EnumerateArray())
                {
                    var o = FromJson(e) as Dictionary<string, object>;
                    var chosen = o.TryGetValue("chosen", out var ch) ? ch as List<object> : null;
                    object id = o.TryGetValue("id", out var i) ? i : null;
                    bool on = o.TryGetValue("on", out var onRaw) && onRaw is bool b && b;
                    HashSet<object> offered = null;
                    if (o.TryGetValue("offered", out var off) && off is List<object> offList)
                    {
                        offered = new HashSet<object>();
                        foreach (var x in offList) offered.Add(x);
                    }
                    outs.Add(PluginPanel.NextChoice(chosen, id, on, offered));
                }
            }
            else
            {
                var names = spec.GetProperty("names");
                var classes = spec.GetProperty("classes");
                string NameOf(object id)
                {
                    if (id is string s && names.TryGetProperty(s, out var nv)) return nv.GetString();
                    return "N:" + DataUtils.JsString(id);
                }
                string ClassOf(object id)
                    => id is string s && classes.TryGetProperty(s, out var cv) ? cv.GetString() : "cosmetic";
                foreach (var e in spec.GetProperty("cases").EnumerateArray())
                {
                    var w = e.ValueKind == JsonValueKind.Null ? null : FromJson(e) as Dictionary<string, object>;
                    outs.Add(PluginPanel.WarningText(w, NameOf, ClassOf, ToastT, "0.4.0"));
                }
            }
            CheckStr("pluginpanel " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("plugin panel 对拍 " + n + " 项");
        return n;
    }
}
