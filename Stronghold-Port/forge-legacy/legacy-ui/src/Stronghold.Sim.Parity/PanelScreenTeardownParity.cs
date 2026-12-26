// Stronghold.Sim.Parity / PanelScreenTeardownParity.cs
//
// ui/extensions.js 的 unmountScreenEntry 对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class TeardownDom : IPanelDom
    {
        public object CreateElement(string tag) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tag"] = tag, ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal), ["removed"] = false,
        };
        public bool CanAppend(object host) => false;
        public bool CanRemove(object el) => el is Dictionary<string, object>;
        public object ParentNode(object el) => null;
        public bool CanRemoveChild(object parent) => false;
        public void RemoveChild(object parent, object child) { }
        public void AppendChild(object host, object child) { }
        public void SetAttribute(object el, string name, string value)
            => ((Dictionary<string, object>)((Dictionary<string, object>)el)["attrs"])[name] = value;
        public bool CanSetAttribute(object el) => el is Dictionary<string, object>;
        public string GetAttribute(object el, string name)
            => el is Dictionary<string, object> d && d.TryGetValue("attrs", out var a)
                && a is Dictionary<string, object> attrs && attrs.TryGetValue(name, out var v) ? v as string : null;
        public bool CanRemoveAttribute(object el) => el is Dictionary<string, object>;
        public void RemoveAttribute(object el, string name)
            => ((Dictionary<string, object>)((Dictionary<string, object>)el)["attrs"]).Remove(name);
        public void SetProperty(object el, string name, object value) { }
        public void SetText(object el, string text) { }

        public void SetStyle(object el, string name, string value)
        {
            var d = (Dictionary<string, object>)el;
            if (!d.TryGetValue("style", out var s) || !(s is Dictionary<string, object> st))
            {
                st = new Dictionary<string, object>(StringComparer.Ordinal);
                d["style"] = st;
            }
            st[name] = value;
        }
        public void Remove(object el) => ((Dictionary<string, object>)el)["removed"] = true;
    }

    sealed class TeardownHost : IScreenTeardownHost
    {
        public ScreenEntry Active;
        public Dictionary<string, object> Mounted = new Dictionary<string, object>(StringComparer.Ordinal);
        public HashSet<string> Styled = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, List<object>> Subs = new Dictionary<string, List<object>>(StringComparer.Ordinal);
        public List<object> StyleEls = new List<object>();
        public object BaseEl;
        public List<object> Log = new List<object>();
        public List<object> Offs = new List<object>();
        public bool RenderThrows;

        public void Render(object host, object vnode)
        {
            if (RenderThrows) throw new Exception("boom");
        }

        public void Off(object subscription)
        {
            if (subscription is Action a) a();
        }

        public List<object> SubscriptionsOf(string key)
            => Subs.TryGetValue(key, out var l) ? l : null;

        public void ForgetSubscriptions(string key) => Subs.Remove(key);

        public void RemoveStyles(List<object> els)
        {
            foreach (var el in els)
            {
                if (el is Dictionary<string, object> d) d["removed"] = true;
                StyleEls.Remove(el);
            }
        }

        public void StyledRemove(string key) => Styled.Remove(key);

        public void ClearBaseStyle()
        {
            if (BaseEl is Dictionary<string, object> d) d["removed"] = true;
            BaseEl = null;
        }

        public void LogError(string key, Exception err) => Log.Add(new List<object> { "error", key, err.Message });
        public void LogWarn(string key, Exception err) => Log.Add(new List<object> { "warn", key, err.Message });
    }

    static int ComparePanelScreenTeardown(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var names = new List<string>();
            foreach (var name in c.GetProperty("spec").GetProperty("cases").EnumerateArray()) names.Add(name.GetString());

            var results = new List<object>();
            for (int i = 0; i < names.Count; i++)
            {
                var dom = new TeardownDom();
                var host = new TeardownHost();

                var rootAttrs = new Dictionary<string, object>(StringComparer.Ordinal);
                if (i == 5 || i == 6)
                {
                    rootAttrs[PanelScreenAttrs.ATTR_ACTIVE] = "true";
                    rootAttrs[PanelScreenAttrs.ATTR_ROUTE] = i == 5 ? "room" : "game";
                }
                var root = new Dictionary<string, object>(StringComparer.Ordinal) { ["attrs"] = rootAttrs };
                var hostEl = new Dictionary<string, object>(StringComparer.Ordinal) { ["tag"] = "host", ["removed"] = false };
                var styleEl = new Dictionary<string, object>(StringComparer.Ordinal) { ["tag"] = "style", ["removed"] = false };
                var baseEl = new Dictionary<string, object>(StringComparer.Ordinal) { ["tag"] = "base", ["removed"] = false };

                var entry = new ScreenEntry
                {
                    Rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "p/a", ["screenRoute"] = "room" },
                    Host = hostEl,
                    Root = root,
                    Hidden = i == 5 || i == 6,
                    Closed = i == 1,
                    StyleEls = i == 9 ? new List<object>() : new List<object> { styleEl },
                    RootBeforeActive = "oldA",
                    RootBeforeRoute = "oldR",
                };
                if (i == 2) entry.Cleanup = () => entry.CleanupCalled = true;
                if (i == 3) entry.Cleanup = () => throw new Exception("boom");

                var otherEntry = new ScreenEntry { Rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "p/a" } };
                host.Mounted["p/a"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["screenEntry"] = i == 7 ? otherEntry : entry,
                };
                host.Styled.Add("p/a");
                if (i != 9)
                {
                    host.Subs["p/a"] = new List<object>
                    {
                        (Action)(() => host.Offs.Add("off1")),
                        (Action)(() => host.Offs.Add("off2")),
                    };
                }
                host.StyleEls = new List<object>(entry.StyleEls);
                host.BaseEl = i == 8 ? null : baseEl;
                host.RenderThrows = i == 4;
                host.Active = i == 8 ? null : entry;

                PanelScreenTeardown.UnmountScreenEntry(dom, i == 0 ? null : entry, host.Active, host.Mounted,
                    _ => host.Active = null, host);

                var styledLeft = new List<object>();
                foreach (var s in host.Styled) styledLeft.Add(s);
                var mountedLeft = new List<object>();
                foreach (var k in host.Mounted.Keys) mountedLeft.Add(k);
                var styleLeft = new List<object>();
                foreach (var e in host.StyleEls) styleLeft.Add(((Dictionary<string, object>)e)["tag"]);

                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["closed"] = entry.Closed,
                    ["cleanupCalled"] = entry.CleanupCalled,
                    ["cleaned"] = i == 2 && entry.CleanupCalled,
                    ["log"] = host.Log,
                    ["offs"] = host.Offs,
                    ["forgotSubs"] = !host.Subs.ContainsKey("p/a"),
                    ["attrs"] = rootAttrs,
                    ["hostRemoved"] = (bool)hostEl["removed"],
                    ["styleRemovedFlag"] = (bool)styleEl["removed"],
                    ["styleElsLeft"] = styleLeft,
                    ["styledLeft"] = styledLeft,
                    ["mountedLeft"] = mountedLeft,
                    ["activeLeft"] = host.Active != null ? "entry" : null,
                    ["baseRemoved"] = (bool)baseEl["removed"],
                    ["baseLeft"] = host.BaseEl != null,
                });
            }

            CheckStr("panelscreenteardown", Canon(results), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelscreenteardown 对拍 " + n + " 项");
        return n;
    }
}
