// Stronghold.Sim.Parity / PanelScreenCommitParity.cs
//
// ui/extensions.js 的整屏挂载返回判据对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelScreenCommit(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var resolve = new List<object>();
            foreach (var item in spec.GetProperty("resolveCases").EnumerateArray())
                resolve.Add(PanelScreenCommit.ResolveMountScreen(item[0].GetBoolean(), item[1].GetBoolean()).ToString());

            var cleanup = new List<object>();
            foreach (var item in spec.GetProperty("cleanupCases").EnumerateArray())
                cleanup.Add(PanelScreenCommit.ResolveCleanup(item[0].GetBoolean(), item[1].GetBoolean()).ToString());

            var stale = new List<object>();
            foreach (var item in spec.GetProperty("staleCases").EnumerateArray())
                stale.Add(PanelScreenCommit.StaleAfterMount(item[0].GetBoolean(), item[1].GetBoolean(),
                    item[2].GetBoolean(), item[3].GetString(), item[4].GetString()));

            var should = new List<object>();
            foreach (var item in spec.GetProperty("shouldCases").EnumerateArray())
                should.Add(PanelScreenCommit.ShouldRunStaleCleanup(ParseCleanupKind(item[0].GetString()), item[1].GetBoolean()));

            var run = new List<object>();
            foreach (var item in spec.GetProperty("runCases").EnumerateArray())
            {
                int cleanupRuns = 0;
                int unmountRuns = 0;
                var entry = new ScreenEntry
                {
                    CleanupCalled = item[1].GetBoolean(),
                    Cleanup = () => cleanupRuns++,
                };
                bool ran = PanelScreenCommit.RunStaleCleanup(entry, ParseCleanupKind(item[0].GetString()),
                    item[2].GetBoolean() ? (Action)(() => unmountRuns++) : null);
                run.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ran"] = ran, ["cleanupRuns"] = (double)cleanupRuns,
                    ["unmountRuns"] = (double)unmountRuns, ["cleanupCalled"] = entry.CleanupCalled,
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["resolve"] = resolve, ["cleanup"] = cleanup, ["stale"] = stale, ["should"] = should, ["run"] = run,
            };
            CheckStr("panelscreencommit", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelscreencommit 对拍 " + n + " 项");
        return n;
    }

    static PanelScreenCommit.CleanupKind ParseCleanupKind(string s)
    {
        if (s == "Function") return PanelScreenCommit.CleanupKind.Function;
        if (s == "Unmount") return PanelScreenCommit.CleanupKind.Unmount;
        return PanelScreenCommit.CleanupKind.None;
    }
}
