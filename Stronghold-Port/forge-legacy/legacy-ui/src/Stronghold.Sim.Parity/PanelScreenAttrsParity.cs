// Stronghold.Sim.Parity / PanelScreenAttrsParity.cs
//
// ui/extensions.js 的整屏根元素属性对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class AttrDom : IPanelDom
    {
        public bool WithGet = true;
        public bool WithRemove = true;

        public object CreateElement(string tag) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tag"] = tag,
            ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal),
        };

        public bool CanAppend(object host) => false;
        public bool CanRemove(object el) => false;
        public object ParentNode(object el) => null;
        public bool CanRemoveChild(object parent) => false;
        public void RemoveChild(object parent, object child) { }
        public void AppendChild(object host, object child) { }

        public void SetAttribute(object el, string name, string value)
            => ((Dictionary<string, object>)((Dictionary<string, object>)el)["attrs"])[name] = value;

        public bool CanSetAttribute(object el) => el is Dictionary<string, object>;

        public string GetAttribute(object el, string name)
        {
            if (!WithGet) return null;
            var d = el as Dictionary<string, object>;
            if (d != null && d.TryGetValue("attrs", out var a) && a is Dictionary<string, object> attrs
                && attrs.TryGetValue(name, out var v)) return v as string;
            return null;
        }

        public bool CanRemoveAttribute(object el) => WithRemove && el is Dictionary<string, object>;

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
        public void Remove(object el) { }
    }

    static int ComparePanelScreenAttrs(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var markDom = new AttrDom();
            var markRoot = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            PanelScreenAttrs.MarkActive(markDom, markRoot, "game");

            var owns = new List<object>();
            foreach (var item in spec.GetProperty("ownCases").EnumerateArray())
            {
                var dom = new AttrDom { WithGet = item.GetProperty("withGet").GetBoolean() };
                var attrs = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var prop in item.GetProperty("attrs").EnumerateObject()) attrs[prop.Name] = prop.Value.GetString();
                var root = new Dictionary<string, object>(StringComparer.Ordinal) { ["attrs"] = attrs };
                owns.Add(PanelScreenAttrs.StillOwns(dom, root, item.GetProperty("route").GetString()));
            }

            var restore = new List<object>();
            foreach (var item in spec.GetProperty("restoreCases").EnumerateArray())
            {
                var dom = new AttrDom { WithRemove = item.GetProperty("withRemove").GetBoolean() };
                var attrs = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var prop in item.GetProperty("attrs").EnumerateObject()) attrs[prop.Name] = prop.Value.GetString();
                var root = new Dictionary<string, object>(StringComparer.Ordinal) { ["attrs"] = attrs };
                PanelScreenAttrs.RestoreRootAttr(dom, root, PanelScreenAttrs.ATTR_ACTIVE, FromJson(item.GetProperty("before")));
                restore.Add(attrs);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["mark"] = ((Dictionary<string, object>)markRoot["attrs"]),
                ["owns"] = owns,
                ["restore"] = restore,
            };
            CheckStr("panelscreenattrs", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelscreenattrs 对拍 " + n + " 项");
        return n;
    }
}
