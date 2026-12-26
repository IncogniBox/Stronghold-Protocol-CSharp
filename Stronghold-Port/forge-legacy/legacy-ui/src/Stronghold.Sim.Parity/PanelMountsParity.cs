// Stronghold.Sim.Parity / PanelMountsParity.cs
//
// ui/extensions.js 的挂载元素生命周期对拍：ensureHost / unmountMount / 宿主判定。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class MountDom : IPanelDom
    {
        public int Created;
        public bool CreateNull;

        public object CreateElement(string tag)
        {
            Created++;
            if (CreateNull) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tag"] = tag,
                ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["className"] = null,
                ["removed"] = false,
                ["withRemove"] = true,
            };
        }

        public bool CanAppend(object host)
            => host is Dictionary<string, object> d && d.TryGetValue("append", out var a) && a is bool b && b;

        public bool CanRemove(object el)
            => el is Dictionary<string, object> d && d.TryGetValue("withRemove", out var r) && r is bool b && b;

        public object ParentNode(object el)
            => el is Dictionary<string, object> d && d.TryGetValue("parentNode", out var p) ? p : null;

        public bool CanRemoveChild(object parent)
            => parent is Dictionary<string, object> d && d.TryGetValue("removeChild", out var r) && r is bool b && b;

        public void AppendChild(object host, object child) { }

        public void RemoveChild(object parent, object child)
            => ((Dictionary<string, object>)child)["removed"] = "child";

        public void SetAttribute(object el, string name, string value)
            => ((Dictionary<string, object>)((Dictionary<string, object>)el)["attrs"])[name] = value;

        public bool CanSetAttribute(object el) => el is Dictionary<string, object>;

        public string GetAttribute(object el, string name)
            => el is Dictionary<string, object> d && d.TryGetValue("attrs", out var a)
                && a is Dictionary<string, object> attrs && attrs.TryGetValue(name, out var v) ? v as string : null;

        public bool CanRemoveAttribute(object el) => el is Dictionary<string, object>;

        public void RemoveAttribute(object el, string name)
            => ((Dictionary<string, object>)((Dictionary<string, object>)el)["attrs"]).Remove(name);

        public void SetProperty(object el, string name, object value)
            => ((Dictionary<string, object>)el)[name] = value;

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

    static Dictionary<string, object> MountEl(string tag, bool? connected = null, bool withRemove = true)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tag"] = tag,
            ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal),
            ["className"] = null,
            ["removed"] = false,
            ["withRemove"] = withRemove,
        };
        if (connected.HasValue) d["isConnected"] = connected.Value;
        return d;
    }

    static int ComparePanelMounts(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var ensureOut = new List<object>();
            foreach (var item in spec.GetProperty("ensureCases").EnumerateArray())
            {
                var dom = new MountDom { CreateNull = item.GetProperty("createNull").GetBoolean() };
                var hosts = new Dictionary<string, object>(StringComparer.Ordinal);
                object existing = null;
                if (item.GetProperty("exists").GetBoolean())
                {
                    existing = MountEl("old");
                    hosts["p/a"] = existing;
                }
                var container = new Dictionary<string, object>(StringComparer.Ordinal) { ["append"] = true };
                object el = PanelMounts.EnsureHost(dom, "p/a", container, hosts);
                var keys = new List<object>();
                foreach (var k in hosts.Keys) keys.Add(k);
                ensureOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["reused"] = el != null && ReferenceEquals(el, existing),
                    ["created"] = (double)dom.Created,
                    ["el"] = el == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["tag"] = ((Dictionary<string, object>)el)["tag"],
                        ["className"] = ((Dictionary<string, object>)el)["className"],
                        ["attrs"] = ((Dictionary<string, object>)el)["attrs"],
                    },
                    ["hosts"] = keys,
                });
            }

            var unmountOut = new List<object>();
            foreach (var item in spec.GetProperty("unmountCases").EnumerateArray())
            {
                var dom = new MountDom();
                var el = MountEl("h", null, item.TryGetProperty("withRemove", out var wr) ? wr.GetBoolean() : false);
                bool hasHost = !item.TryGetProperty("hasHost", out var hh) || hh.GetBoolean();
                bool hasParent = item.TryGetProperty("hasParent", out var hp) && hp.GetBoolean();
                if (hasParent)
                {
                    var parent = new Dictionary<string, object>(StringComparer.Ordinal) { ["removeChild"] = true };
                    el["parentNode"] = parent;
                }
                var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["host"] = hasHost ? el : null,
                    ["unmount"] = null,
                };
                string unmountMode = item.GetProperty("unmount").GetString();
                bool called = false;
                if (unmountMode == "ok") entry["unmount"] = (Action)(() => called = true);
                else if (unmountMode == "throw") entry["unmount"] = (Action)(() => throw new Exception("boom"));
                var hosts = new Dictionary<string, object>(StringComparer.Ordinal) { ["p/a"] = el };
                var mounted = new Dictionary<string, object>(StringComparer.Ordinal) { ["p/a"] = entry };
                var logged = new List<object>();
                PanelMounts.UnmountMount(dom, "p/a", entry, hosts, mounted, (mk, err) => logged.Add(new List<object> { mk, "boom" }));
                var hostKeys = new List<object>();
                foreach (var k in hosts.Keys) hostKeys.Add(k);
                var mountedKeys = new List<object>();
                foreach (var k in mounted.Keys) mountedKeys.Add(k);
                unmountOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["called"] = called,
                    ["removed"] = el["removed"],
                    ["logged"] = logged,
                    ["hosts"] = hostKeys,
                    ["mounted"] = mountedKeys,
                });
            }

            var decideOut = new List<object>();
            foreach (var item in spec.GetProperty("decideCases").EnumerateArray())
            {
                string action;
                if (!item.GetProperty("had").GetBoolean())
                {
                    action = PanelMounts.DecideHost(null, MountEl("n"), false, "k").ToString();
                }
                else
                {
                    bool? conn = ConnOf(item, "connected");
                    bool? elConn = ConnOf(item, "elConnected");
                    var el = MountEl("n", elConn);
                    Dictionary<string, object> host = item.TryGetProperty("hostNull", out var hn) && hn.GetBoolean()
                        ? null
                        : MountEl("h", conn);
                    if (host != null)
                    {
                        string parent = item.TryGetProperty("parent", out var p) ? p.GetString() : null;
                        if (parent == "same") host["parentNode"] = el;
                        else if (parent == "other") host["parentNode"] = MountEl("x");
                    }
                    var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["host"] = host,
                        ["key"] = item.TryGetProperty("entryKey", out var ek) ? FromJson(ek) : JsJson.Undefined,
                    };
                    action = PanelMounts.DecideHost(entry, el,
                        item.TryGetProperty("repeatable", out var rp) && rp.GetBoolean(),
                        item.TryGetProperty("key", out var k) ? FromJson(k) : JsJson.Undefined).ToString();
                }
                decideOut.Add(action);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ensure"] = ensureOut, ["unmount"] = unmountOut, ["decide"] = decideOut,
            };
            CheckStr("panelmounts", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelmounts 对拍 " + n + " 项");
        return n;
    }

    static bool? ConnOf(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var v)) return null;
        string s = v.GetString();
        if (s == "true") return true;
        if (s == "false") return false;
        return null;
    }
}
