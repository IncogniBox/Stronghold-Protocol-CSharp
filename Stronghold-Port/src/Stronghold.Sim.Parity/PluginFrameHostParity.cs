// Stronghold.Sim.Parity / PluginFrameHostParity.cs
//
// ui/pluginFrame.js 的宿主纯助手对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginFrameHost(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var bools = spec.GetProperty("bools").EnumerateArray().Select(x => x.GetBoolean()).ToList();
            var loads = spec.GetProperty("loads").EnumerateArray().Select(x => FromJson(x)).ToList();

            var feeding = new List<object>();
            foreach (bool closed in bools)
            {
                var closedRow = new List<object>();
                foreach (bool current in bools)
                {
                    var currentRow = new List<object>();
                    foreach (bool ready in bools)
                    {
                        var row = new List<object>();
                        foreach (var l in loads) row.Add(PluginFrameHost.Feeding(closed, current, ready, l));
                        currentRow.Add(row);
                    }
                    closedRow.Add(currentRow);
                }
                feeding.Add(closedRow);
            }

            var declaredList = new List<List<object>>();
            foreach (var d in spec.GetProperty("declared").EnumerateArray())
                declaredList.Add(new List<object>(d.EnumerateArray().Select(FromJson)));
            var hasSets = new List<HashSet<string>>();
            foreach (var h in spec.GetProperty("has").EnumerateArray())
                hasSets.Add(new HashSet<string>(h.EnumerateArray().Select(x => x.GetString()), StringComparer.Ordinal));
            var heldSets = new List<HashSet<string>>();
            foreach (var h in spec.GetProperty("held").EnumerateArray())
                heldSets.Add(new HashSet<string>(h.EnumerateArray().Select(x => x.GetString()), StringComparer.Ordinal));

            var preferred = new List<object>();
            foreach (var d in declaredList)
            {
                var row = new List<object>();
                foreach (var hs in hasSets) row.Add(PluginFrameHost.PreferredSlot(d, s => hs.Contains(s)));
                preferred.Add(row);
            }

            var auto = new List<object>();
            foreach (var d in declaredList)
            {
                var row = new List<object>();
                foreach (var hs in hasSets)
                {
                    var cell = new List<object>();
                    foreach (var hd in heldSets)
                        cell.Add(PluginFrameHost.AutoGrantPick(d, s => hs.Contains(s), s => hd.Contains(s)));
                    row.Add(cell);
                }
                auto.Add(row);
            }

            var compares = new List<object>();
            foreach (var row in spec.GetProperty("compares").EnumerateArray())
                compares.Add((double)PluginFrameHost.CompareByPluginName(FromJson(row[0]), FromJson(row[1]),
                    FromJson(row[2]), FromJson(row[3])));

            var loaded = new List<object>();
            foreach (var pair in spec.GetProperty("loadPairs").EnumerateArray())
            {
                string full = pair[0].ValueKind == JsonValueKind.String ? pair[0].GetString() : null;
                string raw = pair[1].ValueKind == JsonValueKind.String ? pair[1].GetString() : null;
                var storage = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(full, raw) };
                loaded.Add(PluginFrameHost.LoadEntries("p1", storage));
            }

            var welcome = new List<object>();
            foreach (var w in spec.GetProperty("welcome").EnumerateArray())
                welcome.Add(PluginFrameHost.WelcomePrefs(FromJson(w) as Dictionary<string, object>));

            var limits = new List<object>();
            foreach (var row in spec.GetProperty("limits").EnumerateArray())
                limits.Add(PluginFrameHost.LimitElapsed(row[0].GetDouble(), row[1].GetDouble()));

            var idsList = new List<List<object>>();
            foreach (var ids in spec.GetProperty("ids").EnumerateArray())
                idsList.Add(new List<object>(ids.EnumerateArray().Select(FromJson)));
            var blockedSets = new List<HashSet<string>>();
            foreach (var b in spec.GetProperty("blocked").EnumerateArray())
                blockedSets.Add(new HashSet<string>(b.EnumerateArray().Select(x => x.GetString()), StringComparer.Ordinal));
            var entryIdSets = new List<List<object>>();
            foreach (var e in spec.GetProperty("entryIds").EnumerateArray())
                entryIdSets.Add(new List<object>(e.EnumerateArray().Select(FromJson)));

            var syncs = new List<object>();
            foreach (var ids in idsList)
            {
                var row = new List<object>();
                foreach (var bl in blockedSets)
                {
                    var cell = new List<object>();
                    foreach (var en in entryIdSets) cell.Add(PluginFrameHost.SyncWant(ids, bl, en));
                    row.Add(cell);
                }
                syncs.Add(row);
            }

            var mounted = spec.GetProperty("mounted").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var mounts = new List<object>();
            foreach (var entryEl in spec.GetProperty("entries").EnumerateArray())
            {
                var entry = FromJson(entryEl) as Dictionary<string, object>;
                var row = new List<object>();
                foreach (bool already in bools)
                {
                    var cell = new List<object>();
                    foreach (int m in mounted) cell.Add(PluginFrameHost.MountPlan(entry, m, already));
                    row.Add(cell);
                }
                mounts.Add(row);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["feeding"] = feeding, ["preferred"] = preferred, ["auto"] = auto, ["compares"] = compares,
                ["loaded"] = loaded, ["welcome"] = welcome, ["limits"] = limits, ["syncs"] = syncs, ["mounts"] = mounts,
            };
            CheckStr("pluginframehost", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("pluginframehost 对拍 " + n + " 项");
        return n;
    }
}
