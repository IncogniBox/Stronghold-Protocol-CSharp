// Stronghold.Sim.Parity / PanelDisposeParity.cs
//
// ui/extensions.js `dispose()` 后半段的收回次序与守卫：退订 / 提供者 / 宿主元素 / 主题 / 通道 / welcome / 样式 /
// 改写链 / store / DOM 观察者。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelDispose(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var ops = new List<object>();
                var errors = new List<string>();
                var reg = new PanelRegistry
                {
                    Disposed = cs.TryGetProperty("disposed", out var dp) && dp.ValueKind == JsonValueKind.True,
                };

                if (cs.TryGetProperty("mounted", out var mt))
                {
                    foreach (var m in mt.EnumerateArray())
                    {
                        string key = m.GetProperty("key").GetString();
                        string kind = m.GetProperty("kind").GetString();
                        string target = m.TryGetProperty("target", out var tg) ? tg.GetString() : null;
                        var entry = new Dictionary<string, object>(StringComparer.Ordinal);
                        switch (kind)
                        {
                            case "ok":
                                entry["unmount"] = new Action(() => ops.Add("unmount:" + key));
                                break;
                            case "throw":
                                entry["unmount"] = new Action(() =>
                                {
                                    ops.Add("unmount:" + key);
                                    throw new Exception("boom");
                                });
                                break;
                            case "delete":
                                entry["unmount"] = new Action(() =>
                                {
                                    ops.Add("unmount:" + key);
                                    reg.Mounted.Remove(target);
                                });
                                break;
                        }
                        reg.Mounted[key] = entry;
                    }
                }

                if (cs.TryGetProperty("screens", out var scr))
                    foreach (var s in scr.EnumerateArray())
                        reg.Screens.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = s.GetString() });

                if (cs.TryGetProperty("hosts", out var hs))
                    foreach (var h in hs.EnumerateArray())
                        reg.Hosts[h.GetString()] = h.GetString();

                if (cs.TryGetProperty("theme", out var th))
                    foreach (var pair in th.EnumerateArray())
                        reg.ThemePrevious[pair[0].GetString()] = pair[1].GetString();

                if (cs.TryGetProperty("channels", out var ch))
                {
                    foreach (var kind in ch.EnumerateArray())
                    {
                        string k = kind.GetString();
                        if (k == "ok") reg.ChannelOffs.Add(new Action(() => ops.Add("channel")));
                        else if (k == "throw") reg.ChannelOffs.Add(new Action(() =>
                        {
                            ops.Add("channel");
                            throw new Exception("boom");
                        }));
                        else reg.ChannelOffs.Add("not-a-function");
                    }
                }

                if (cs.TryGetProperty("styles", out var st))
                    foreach (var s in st.EnumerateArray()) reg.StyleEls.Add(s.GetString());

                bool hasTail = !(cs.TryGetProperty("tail", out var tl) && tl.ValueKind == JsonValueKind.False);
                bool themeRoot = !(cs.TryGetProperty("themeRoot", out var tr) && tr.ValueKind == JsonValueKind.False);

                var dom = new FakeDisposeDom(ops);
                var host = hasTail ? new FakeDisposeHost(ops, themeRoot) : null;
                int called = reg.Dispose(dom, null,
                    (key, err) =>
                    {
                        if (key == "channel") { ops.Add("log:channel"); return; }
                        errors.Add(key);
                        ops.Add("log:" + key);
                    }, host);

                var mounted = new List<object>();
                foreach (var k in reg.Mounted.Keys) mounted.Add(k);
                mounted.Sort((a, b) => string.CompareOrdinal(a as string, b as string));

                var theme = new List<object>();
                foreach (var k in reg.ThemePrevious.Keys) theme.Add(k);
                theme.Sort((a, b) => string.CompareOrdinal(a as string, b as string));

                var screens = new List<object>();
                foreach (var s in reg.Screens)
                    if (s.TryGetValue("key", out var k)) screens.Add(k);

                var styles = new List<object>();
                foreach (var s in reg.StyleEls) styles.Add(s);

                errors.Sort(StringComparer.Ordinal);

                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["disposed"] = reg.Disposed,
                    ["mounted"] = mounted,
                    ["screens"] = screens,
                    ["called"] = (double)called,
                    ["theme"] = theme,
                    ["channels"] = (double)reg.ChannelOffs.Count,
                    ["styles"] = styles,
                    ["ops"] = ops,
                    ["errors"] = new List<object>(errors.ToArray()),
                });
            }

            CheckStr("paneldispose", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("paneldispose 对拍 " + n + " 项");
        return n;
    }

    sealed class FakeDisposeDom : IPanelDom
    {
        readonly List<object> _ops;
        public FakeDisposeDom(List<object> ops) { _ops = ops; }
        public object CreateElement(string tag) => null;
        public bool CanAppend(object host) => host != null;
        public bool CanRemove(object el) => el != null;
        public object ParentNode(object el) => null;
        public bool CanRemoveChild(object parent) => false;
        public void AppendChild(object host, object child) { }
        public void RemoveChild(object parent, object child) { }
        public void SetAttribute(object el, string name, string value) { }
        public bool CanSetAttribute(object el) => false;
        public string GetAttribute(object el, string name) => null;
        public bool CanRemoveAttribute(object el) => false;
        public void RemoveAttribute(object el, string name) { }
        public void SetProperty(object el, string name, object value) { }
        public void SetText(object el, string text) { }
        public void SetStyle(object el, string name, string value) { }
        public void Remove(object el) => _ops.Add("remove:" + el);
    }

    sealed class FakeDisposeHost : IPanelDisposeHost, IThemeRestoreSurface
    {
        readonly List<object> _ops;
        readonly bool _themeRoot;
        public FakeDisposeHost(List<object> ops, bool themeRoot) { _ops = ops; _themeRoot = themeRoot; }

        public void ReleaseScreenSubscriptions() => _ops.Add("subs");
        public void ReleaseAppearance() => _ops.Add("appearance");
        public void ReleaseSources() => _ops.Add("sources");
        public void ReleaseWelcome() => _ops.Add("welcome");
        public void ReleaseWraps() => _ops.Add("wraps");
        public void ReleaseStore() => _ops.Add("store");
        public void DisconnectDomObserver() => _ops.Add("dom");

        public IThemeRestoreSurface ThemeSurface => this;
        public object Root => _themeRoot ? this : null;
        public bool HasStyle => true;
        public void SetProperty(string name, string value) => _ops.Add("theme:" + name + "=" + value);
        public bool HasRemoveProperty => true;
        public void RemoveProperty(string name) => _ops.Add("theme:" + name + "=");
    }
}
