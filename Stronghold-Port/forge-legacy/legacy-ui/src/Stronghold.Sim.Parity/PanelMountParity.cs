// Stronghold.Sim.Parity / PanelMountParity.cs
//
// ui/extensions.js 的挂载计划纯层对拍：hostTargets / mountKeyOf / 选屏 / 换屏判定。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelMount(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            Func<object, bool> canAppend = el =>
                el is Dictionary<string, object> d && d.TryGetValue("append", out var a) && a is bool b && b;
            Func<object, string> hostKey = el =>
                el is Dictionary<string, object> d && d.TryGetValue("key", out var k) && k is string s && s.Length > 0 ? s : null;

            var hosts = new List<object>();
            foreach (var item in spec.GetProperty("hostCases").EnumerateArray())
            {
                var found = new List<object>();
                foreach (var el in item.GetProperty("found").EnumerateArray()) found.Add(FromJson(el));
                var created = item.GetProperty("created").ValueKind == JsonValueKind.Null
                    ? null
                    : FromJson(item.GetProperty("created"));
                var rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["slot"] = item.GetProperty("slot").GetString() };
                var targets = PanelMountPlan.HostTargets(rec, _ => found, _ => created, canAppend, hostKey);
                var shaped = new List<object>();
                foreach (var t in targets)
                {
                    var td = (Dictionary<string, object>)t;
                    var el = (Dictionary<string, object>)td["el"];
                    shaped.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["tag"] = el.TryGetValue("tag", out var tag) ? tag : null,
                        ["key"] = td["key"],
                    });
                }
                hosts.Add(shaped);
            }

            var mountKeys = new List<object>();
            foreach (var item in spec.GetProperty("mountKeyCases").EnumerateArray())
            {
                var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "p/a",
                    ["slot"] = item[0].GetString(),
                };
                mountKeys.Add(PanelMountPlan.MountKeyOf(rec, FromJson(item[1])));
            }

            var screens = new List<object>();
            foreach (var s in spec.GetProperty("screens").EnumerateArray()) screens.Add(FromJson(s));
            var screenOut = new List<object>();
            foreach (var item in spec.GetProperty("screenCases").EnumerateArray())
            {
                string route = item.GetProperty("route").GetString();
                var blocked = new HashSet<string>(StringComparer.Ordinal);
                foreach (var b in item.GetProperty("blocked").EnumerateArray()) blocked.Add(b.GetString());
                var desired = PanelMountPlan.DesiredScreen(screens, route, blocked);
                Dictionary<string, object> active = null;
                if (item.GetProperty("active").ValueKind != JsonValueKind.Null)
                    active = new Dictionary<string, object>(StringComparer.Ordinal) { ["rec"] = FromJson(item.GetProperty("active")) };
                screenOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["desired"] = desired != null && desired.TryGetValue("id", out var id) ? id : null,
                    ["remount"] = PanelMountPlan.ScreenNeedsRemount(active, desired, route),
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hosts"] = hosts, ["mountKeys"] = mountKeys, ["screens"] = screenOut,
            };
            CheckStr("panelmount", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelmount 对拍 " + n + " 项");
        return n;
    }
}
