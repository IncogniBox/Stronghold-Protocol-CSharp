// Stronghold.Sim.Parity / PanelStylesParity.cs
//
// ui/extensions.js 的样式注入 / 撤回对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakePanelDom : IPanelDom
    {
        public int Created;
        public int CreateNullAt = -1;

        public object CreateElement(string tag)
        {
            int idx = Created++;
            if (idx == CreateNullAt) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tag"] = tag,
                ["rel"] = null,
                ["href"] = null,
                ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["text"] = null,
                ["removed"] = false,
            };
        }

        public bool CanAppend(object host)
            => host is Dictionary<string, object> d && d.TryGetValue("append", out var a) && a is bool b && b;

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

        public void SetProperty(object el, string name, object value)
            => ((Dictionary<string, object>)el)[name] = value;

        public void SetText(object el, string text) => ((Dictionary<string, object>)el)["text"] = text;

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

    static Dictionary<string, object> ElementShape(object el)
    {
        var d = (Dictionary<string, object>)el;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tag"] = d["tag"],
            ["rel"] = d["rel"],
            ["href"] = d["href"],
            ["attrs"] = d["attrs"],
            ["text"] = d["text"],
            ["removed"] = d["removed"],
        };
    }

    static object HostOf(string kind)
    {
        if (kind == "ok") return new Dictionary<string, object>(StringComparer.Ordinal) { ["append"] = true };
        if (kind == "noappend") return new Dictionary<string, object>(StringComparer.Ordinal) { ["append"] = false };
        return null;
    }

    static int ComparePanelStyles(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var stylesOut = new List<object>();
            foreach (var item in spec.GetProperty("styleCases").EnumerateArray())
            {
                var dom = new FakePanelDom { CreateNullAt = item.GetProperty("createNullAt").GetInt32() };
                var refused = new List<object>();
                var styleEls = new List<object>();
                var recKey = item.GetProperty("key").GetString();
                var styles = new List<object>();
                foreach (var s in item.GetProperty("styles").EnumerateArray()) styles.Add(FromJson(s));
                bool ok = PanelStyles.InjectStyles(dom, recKey, styles, HostOf(item.GetProperty("host").GetString()), styleEls, refused);
                var els = new List<object>();
                foreach (var el in styleEls) els.Add(ElementShape(el));
                stylesOut.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = ok, ["refused"] = refused, ["els"] = els });
            }

            var onceDom = new FakePanelDom();
            var onceRefused = new List<object>();
            var onceEls = new List<object>();
            var styled = new HashSet<string>(StringComparer.Ordinal);
            var host = HostOf("ok");
            var stylesA = new List<object> { new Dictionary<string, object>(StringComparer.Ordinal) { ["url"] = "/w/a.css", ["path"] = "a.css" } };
            var stylesB = new List<object> { new Dictionary<string, object>(StringComparer.Ordinal) { ["url"] = "/w/b.css", ["path"] = "b.css" } };
            bool first = PanelStyles.InjectStylesOnce(onceDom, "p/a", stylesA, host, styled, onceEls, onceRefused);
            bool second = PanelStyles.InjectStylesOnce(onceDom, "p/a", stylesA, host, styled, onceEls, onceRefused);
            bool third = PanelStyles.InjectStylesOnce(onceDom, "p/b", stylesB, host, styled, onceEls, onceRefused);
            var onceShaped = new List<object>();
            foreach (var el in onceEls) onceShaped.Add(ElementShape(el));
            var styledList = new List<object>();
            foreach (var s in styled) styledList.Add(s);

            var installOut = new List<object>();
            foreach (var item in spec.GetProperty("installCases").EnumerateArray())
            {
                var dom = new FakePanelDom();
                bool createNull = item.GetProperty("createNull").GetBoolean();
                if (createNull) dom.CreateNullAt = 0;
                object current = item.GetProperty("current").GetBoolean()
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["tag"] = "style", ["rel"] = null, ["href"] = null,
                        ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal),
                        ["text"] = null, ["removed"] = false,
                    }
                    : null;
                object el = PanelStyles.InstallScreenBaseStyle(dom, HostOf(item.GetProperty("host").GetString()), current);
                installOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["el"] = el != null ? ElementShape(el) : null,
                    ["reused"] = el != null && ReferenceEquals(el, current),
                });
            }

            var removeOut = new List<object>();
            foreach (var item in spec.GetProperty("removeCases").EnumerateArray())
            {
                int count = item[0].GetInt32();
                var els = new List<object>();
                for (int i = 0; i < count; i++)
                {
                    els.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["tag"] = "e" + i, ["rel"] = null, ["href"] = null,
                        ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal),
                        ["text"] = null, ["removed"] = false,
                    });
                }
                var styleEls = new List<object>();
                foreach (var idxEl in item[1].EnumerateArray()) styleEls.Add(els[idxEl.GetInt32()]);
                PanelStyles.RemoveStyleList(new FakePanelDom(), els, styleEls);
                var shapes = new List<object>();
                foreach (var el in els) shapes.Add(ElementShape(el));
                var left = new List<object>();
                foreach (var el in styleEls) left.Add(((Dictionary<string, object>)el)["tag"]);
                removeOut.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["els"] = shapes, ["styleEls"] = left });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["styles"] = stylesOut,
                ["once"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["first"] = first, ["second"] = second, ["third"] = third,
                    ["refused"] = onceRefused, ["els"] = onceShaped, ["styled"] = styledList,
                },
                ["install"] = installOut,
                ["remove"] = removeOut,
            };
            CheckStr("panelstyles", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelstyles 对拍 " + n + " 项");
        return n;
    }
}
