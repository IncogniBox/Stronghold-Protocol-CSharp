// Stronghold.Sim.Parity / PanelScreenSyncParity.cs
//
// ui/extensions.js `syncActiveScreen()` 整屏路由对账装配链的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelScreenSync(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var fake = new FakeScreenSyncHost(cs);
                var screens = new List<object>();
                if (cs.TryGetProperty("screens", out var scr))
                {
                    foreach (var s in scr.EnumerateArray())
                    {
                        screens.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["key"] = s.GetProperty("key").GetString(),
                            ["url"] = s.GetProperty("url").GetString(),
                            ["screenRoute"] = s.GetProperty("screenRoute").GetString(),
                            ["pack"] = s.GetProperty("pack").GetString(),
                            ["id"] = s.GetProperty("id").GetString(),
                            ["styles"] = FromJson(s.GetProperty("styles")),
                        });
                    }
                }

                var res = PanelScreenSync.Run(screens, cs.GetProperty("route").GetString(),
                    fake.Active, fake.BlockedPanels, fake.Mounted, fake);

                var refusals = new List<object>();
                foreach (var r in res.Refusals)
                {
                    var d = (Dictionary<string, object>)r;
                    refusals.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = d.TryGetValue("code", out var code) ? code : null,
                        ["detail"] = d.TryGetValue("detail", out var detail) ? detail : null,
                    });
                }

                var mounted = new List<object>();
                foreach (var k in fake.Mounted.Keys) mounted.Add(k);
                mounted.Sort((a, b) => string.CompareOrdinal(a as string, b as string));

                var blocked = new List<object>();
                foreach (var k in fake.BlockedPanels) blocked.Add(k);
                blocked.Sort((a, b) => string.CompareOrdinal(a as string, b as string));

                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["active"] = res.Active != null ? res.Active.Key : null,
                    ["blockedPanels"] = blocked,
                    ["refusals"] = refusals,
                    ["ops"] = res.Ops,
                    ["mounted"] = mounted,
                    ["rootActive"] = fake.Attr("data-mod-screen-active"),
                    ["rootRoute"] = fake.Attr("data-mod-screen-route"),
                    ["visibility"] = fake.Visibility,
                    ["hidden"] = res.Active != null ? (object)res.Active.Hidden : null,
                    ["styleCount"] = (object)(double)(res.Active != null ? res.Active.StyleEls.Count : 0),
                });
            }

            CheckStr("panelscreensync", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelscreensync 对拍 " + n + " 项");
        return n;
    }

    /// <summary>逐用例的假宿主：宿主 / 根元素 / 样式 / 模块 / 挂载返回都按脚本给。</summary>
    sealed class FakeScreenSyncHost : IPanelScreenSyncHost
    {
        readonly Dictionary<string, object> _rootAttrs = new Dictionary<string, object>(StringComparer.Ordinal);
        readonly List<object> _styleEls = new List<object>();
        readonly HashSet<string> _styled = new HashSet<string>(StringComparer.Ordinal);
        readonly bool _hasHostParent;
        readonly bool _hasRoot;
        readonly bool _stylesFail;
        readonly bool _baseStyleFail;
        readonly bool _createFail;
        readonly bool _importFail;
        readonly string _importError;
        readonly string _exports;
        readonly bool _mountThrows;
        readonly string _mountError;
        readonly string _result;
        readonly bool _disposeOnMount;
        readonly string _route;
        readonly string _routeAfterMount;
        bool _disposed;
        string _visibility;

        public readonly HashSet<string> BlockedPanels = new HashSet<string>(StringComparer.Ordinal);
        public readonly Dictionary<string, object> Mounted = new Dictionary<string, object>(StringComparer.Ordinal);
        public ScreenEntry Active;

        public FakeScreenSyncHost(JsonElement cs)
        {
            _hasHostParent = !(cs.TryGetProperty("hostParent", out var hp) && hp.ValueKind == JsonValueKind.False);
            _hasRoot = !(cs.TryGetProperty("root", out var rt) && rt.ValueKind == JsonValueKind.False);
            _stylesFail = Flag(cs, "stylesFail");
            _baseStyleFail = Flag(cs, "baseStyleFail");
            _createFail = Flag(cs, "createFail");
            _importFail = Flag(cs, "importFail");
            _importError = Str(cs, "importError");
            _exports = Str(cs, "exports") ?? "none";
            _mountThrows = Flag(cs, "mountThrows");
            _mountError = Str(cs, "mountError");
            _result = Str(cs, "result") ?? "none";
            _disposeOnMount = Flag(cs, "disposeOnMount");
            _route = cs.GetProperty("route").GetString();
            _routeAfterMount = Str(cs, "routeAfterMount");

            if (cs.TryGetProperty("blockedPanels", out var bp))
                foreach (var e in bp.EnumerateArray()) BlockedPanels.Add(e.GetString());

            if (cs.TryGetProperty("rootActive", out var ra) && ra.ValueKind != JsonValueKind.Null)
                _rootAttrs["data-mod-screen-active"] = ra.GetString();
            if (cs.TryGetProperty("rootRoute", out var rr) && rr.ValueKind != JsonValueKind.Null)
                _rootAttrs["data-mod-screen-route"] = rr.GetString();

            if (cs.TryGetProperty("active", out var ac) && ac.ValueKind == JsonValueKind.Object)
            {
                var rec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = ac.GetProperty("key").GetString(),
                    ["url"] = ac.GetProperty("url").GetString(),
                    ["screenRoute"] = ac.GetProperty("screenRoute").GetString(),
                    ["pack"] = "p",
                    ["id"] = ac.GetProperty("key").GetString(),
                };
                Active = new ScreenEntry
                {
                    Rec = rec,
                    Hidden = !(ac.TryGetProperty("hidden", out var hd) && hd.ValueKind == JsonValueKind.False),
                    StyleEls = new List<object>(),
                };
            }
        }

        static bool Flag(JsonElement cs, string name)
            => cs.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

        static string Str(JsonElement cs, string name)
            => cs.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        public object Attr(string name)
            => _rootAttrs.TryGetValue(name, out var v) ? v : null;

        public string Visibility => _visibility;

        public bool Disposed => _disposed;

        public bool InjectStylesOnce(Dictionary<string, object> rec)
        {
            string key = rec.TryGetValue("key", out var k) ? k as string : null;
            if (key != null && _styled.Contains(key)) return true;
            if (_stylesFail) return false;
            if (key != null) _styled.Add(key);
            if (rec.TryGetValue("styles", out var st) && st is List<object> list)
                foreach (var s in list) _styleEls.Add(s);
            return true;
        }

        public bool InstallScreenBaseStyle() => !_baseStyleFail;

        public object ScreenHost => _hasHostParent ? _hostParent : null;

        public object ScreenRoot => _hasRoot ? _root : null;

        readonly Dictionary<string, object> _hostParent = new Dictionary<string, object>(StringComparer.Ordinal);
        readonly Dictionary<string, object> _root = new Dictionary<string, object>(StringComparer.Ordinal);

        public bool CanAppend(object el) => el != null;

        public bool CanSetAttribute(object el) => el != null;

        public bool RootHasGetAttribute => _hasRoot;

        public object RootGetAttribute(string name) => Attr(name);

        public void RootSetAttribute(string name, string value) => _rootAttrs[name] = value;

        public List<object> StyleEls => _styleEls;

        public object CreateHost(object parent, Dictionary<string, object> rec)
            => _createFail ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = "host:" + (rec.TryGetValue("key", out var k) ? k as string : null),
            };

        public object ImportModule(string url)
        {
            if (_importFail) throw new Exception(_importError ?? "boom");
            var mod = new Dictionary<string, object>(StringComparer.Ordinal);
            if (_exports == "mountScreen" || _exports == "both") mod["mountScreen"] = new Action(() => { });
            if (_exports == "default" || _exports == "both") mod["default"] = new Action(() => { });
            return mod;
        }

        public bool HasMountScreen(object module)
            => module is Dictionary<string, object> d && d.TryGetValue("mountScreen", out var v) && v is Action;

        public bool HasDefaultFunction(object module)
            => module is Dictionary<string, object> d && d.TryGetValue("default", out var v) && v is Action;

        public object CallMountScreen(object module, Dictionary<string, object> rec, object host)
        {
            if (_mountThrows) throw new Exception(_mountError ?? "boom");
            if (_disposeOnMount) _disposed = true;
            if (_result == "function") return new Action(() => { });
            if (_result == "unmount") return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["unmount"] = new Action(() => { }),
            };
            return null;
        }

        public bool IsFunction(object result) => result is Action;

        public bool HasUnmountMember(object result)
            => result is Dictionary<string, object> d && d.TryGetValue("unmount", out var v) && v is Action;

        public Action AsAction(object result) => result as Action;

        public void InvokeUnmountMember(object result)
        {
            if (result is Dictionary<string, object> d && d.TryGetValue("unmount", out var v) && v is Action a) a();
        }

        public void SetHostVisibility(object host, string value) => _visibility = value;

        public string CurrentRoute => _routeAfterMount ?? _route;

        public void UnmountScreen(ScreenEntry entry) => Active = null;
    }
}
