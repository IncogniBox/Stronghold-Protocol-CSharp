// Stronghold.Sim.Parity / PanelThemeParity.cs
//
// ui/extensions.js 的主题变量对拍：applyTheme 与 dispose 里的恢复。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelTheme(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var applyOut = new List<object>();
            foreach (var item in spec.GetProperty("applyCases").EnumerateArray())
            {
                var vars = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["--a"] = "old",
                    ["--keep"] = "k",
                };
                var previous = new Dictionary<string, string>(StringComparer.Ordinal);
                var res = PanelTheme.ApplyTheme(
                    item.GetProperty("disposed").GetBoolean(),
                    item.TryGetProperty("theme", out var t) ? FromJson(t) : null,
                    true,
                    name => vars.TryGetValue(name, out var v) ? (string)v : "",
                    (name, value) => vars[name] = value,
                    previous);
                var prevOut = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in previous) prevOut[kv.Key] = kv.Value;
                applyOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["applied"] = res["applied"],
                    ["vars"] = new Dictionary<string, object>(vars, StringComparer.Ordinal),
                    ["previous"] = prevOut,
                });
            }

            var restoreOut = new List<object>();
            foreach (var item in spec.GetProperty("restoreCases").EnumerateArray())
            {
                var vars = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["--a"] = "now",
                    ["--b"] = "now",
                };
                var previous = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var pair in item.GetProperty("previous").EnumerateArray())
                    previous[pair[0].GetString()] = pair[1].GetString();
                var log = new List<object>();
                PanelTheme.RestoreTheme(true,
                    (name, value) => vars[name] = value,
                    name => vars.Remove(name),
                    previous,
                    (name, err) => log.Add(name + ":" + err.Message));
                var keys = new List<object>();
                foreach (var k in previous.Keys) keys.Add(k);
                restoreOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["vars"] = new Dictionary<string, object>(vars, StringComparer.Ordinal),
                    ["previous"] = keys,
                    ["log"] = log,
                });
            }

            var noHostPrev = new Dictionary<string, string>(StringComparer.Ordinal) { ["--a"] = "1" };
            var noHostLog = new List<object>();
            PanelTheme.RestoreTheme(false, null, null, noHostPrev, (name, err) => noHostLog.Add(name));
            var noHostKeys = new List<object>();
            foreach (var k in noHostPrev.Keys) noHostKeys.Add(k);

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["apply"] = applyOut,
                ["restore"] = restoreOut,
                ["restoreNoHost"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["previous"] = noHostKeys, ["log"] = noHostLog,
                },
            };
            CheckStr("paneltheme", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("paneltheme 对拍 " + n + " 项");
        return n;
    }
}
