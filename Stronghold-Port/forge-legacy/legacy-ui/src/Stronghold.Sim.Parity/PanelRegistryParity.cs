// Stronghold.Sim.Parity / PanelRegistryParity.cs
//
// createPanelRegistry 骨架对拍：apply / mountedKeys / refusals / dispose。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class RegistryScreenHost : IScreenTeardownHost
    {
        public List<object> Log;
        public void Render(object host, object vnode) { }
        public void Off(object subscription) { }
        public List<object> SubscriptionsOf(string key) => null;
        public void ForgetSubscriptions(string key) { }
        public void RemoveStyles(List<object> els) { }
        public void StyledRemove(string key) { }
        public void ClearBaseStyle() { }
        public void LogError(string key, Exception err) => Log?.Add(new List<object> { "error", key, err.Message });
        public void LogWarn(string key, Exception err) => Log?.Add(new List<object> { "warn", key, err.Message });
    }

    static int ComparePanelRegistry(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var results = new List<object>();
            foreach (var item in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                var log = new List<object>();
                var registry = new PanelRegistry { Disposed = item.TryGetProperty("disposedFirst", out var df) && df.GetBoolean() };
                var first = registry.Apply(FromJson(item.GetProperty("applyList")));
                int accepted = first.Accepted;
                foreach (var m in item.GetProperty("mounted").EnumerateArray())
                {
                    string[] parts = m.GetString().Split(':');
                    string key = parts[0];
                    bool throwing = parts.Length > 1 && parts[1] == "throw";
                    registry.Mounted[key] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["unmount"] = throwing
                            ? (Action)(() => throw new Exception("boom"))
                            : (Action)(() => log.Add(new List<object> { "unmount", key })),
                    };
                }
                if (item.TryGetProperty("active", out var act) && act.GetBoolean())
                    registry.ActiveScreen = new ScreenEntry
                    {
                        Rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "p/s", ["screenRoute"] = "room" },
                    };

                var host = new RegistryScreenHost { Log = log };
                int called1 = registry.Dispose(new TeardownDom(), host, (k, e) => log.Add(new List<object> { "error", k, e.Message }));
                int? called2 = null;
                if (item.TryGetProperty("twice", out var tw) && tw.GetBoolean())
                    called2 = registry.Dispose(new TeardownDom(), host);

                int? afterAccepted = null;
                if (item.TryGetProperty("disposedFirst", out var df2) && df2.GetBoolean())
                {
                    var raw2 = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = "b", ["pack"] = "p", ["slot"] = "screen.game.hud",
                        ["url"] = "/workshop-panels/p/b.js",
                    };
                    afterAccepted = registry.Apply(new List<object> { raw2 }).Accepted;
                }

                var panelKeys = new List<object>();
                foreach (var p in registry.Panels) panelKeys.Add(p.TryGetValue("key", out var k) ? k : null);
                var screenKeys = new List<object>();
                foreach (var s in registry.Screens) screenKeys.Add(s.TryGetValue("key", out var k) ? k : null);
                var mountedKeys = registry.MountedKeys();

                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["accepted"] = (double)accepted,
                    ["panelKeys"] = panelKeys,
                    ["screenKeys"] = screenKeys,
                    ["mountedKeys"] = mountedKeys,
                    ["disposed"] = registry.Disposed,
                    ["called1"] = (double)called1,
                    ["called2"] = called2.HasValue ? (object)(double)called2.Value : null,
                    ["afterAccepted"] = afterAccepted.HasValue ? (object)(double)afterAccepted.Value : null,
                    ["refusals"] = (double)registry.Rejected.Count,
                    ["log"] = log,
                    ["activeLeft"] = registry.ActiveScreen != null ? "entry" : null,
                });
            }
            CheckStr("panelregistry", Canon(results), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelregistry 对拍 " + n + " 项");
        return n;
    }
}
