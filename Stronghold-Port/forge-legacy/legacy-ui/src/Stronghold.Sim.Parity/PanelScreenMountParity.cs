// Stronghold.Sim.Parity / PanelScreenMountParity.cs
//
// ui/extensions.js 的整屏宿主创建与失败出口对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class ScreenMountDom : IPanelDom
    {
        public bool CreateNull;
        public List<object> Appended = new List<object>();

        public object CreateElement(string tag)
        {
            if (CreateNull) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tag"] = tag, ["className"] = null,
                ["attrs"] = new Dictionary<string, object>(StringComparer.Ordinal), ["style"] = null,
            };
        }

        public bool CanAppend(object host) => host is Dictionary<string, object>;
        public bool CanRemove(object el) => false;
        public object ParentNode(object el) => null;
        public bool CanRemoveChild(object parent) => false;
        public void RemoveChild(object parent, object child) { }
        public void AppendChild(object host, object child) => Appended.Add(((Dictionary<string, object>)child)["tag"]);
        public void SetAttribute(object el, string name, string value)
            => ((Dictionary<string, object>)((Dictionary<string, object>)el)["attrs"])[name] = value;
        public bool CanSetAttribute(object el) => true;
        public string GetAttribute(object el, string name) => null;
        public bool CanRemoveAttribute(object el) => false;
        public void RemoveAttribute(object el, string name) { }
        public void SetProperty(object el, string name, object value)
            => ((Dictionary<string, object>)el)[name] = value;
        public void SetText(object el, string text) { }
        public void SetStyle(object el, string name, string value)
        {
            var d = (Dictionary<string, object>)el;
            if (!(d["style"] is Dictionary<string, object> st))
            {
                st = new Dictionary<string, object>(StringComparer.Ordinal);
                d["style"] = st;
            }
            st[name] = value;
        }
        public void Remove(object el) { }
    }

    static int ComparePanelScreenMount(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var rec = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = "p/a", ["screenRoute"] = "game", ["pack"] = "p", ["id"] = "a",
            };

            var hostOut = new List<object>();
            foreach (var item in spec.GetProperty("hostCases").EnumerateArray())
            {
                var dom = new ScreenMountDom { CreateNull = item.GetProperty("createNull").GetBoolean() };
                var parent = new Dictionary<string, object>(StringComparer.Ordinal);
                object host = PanelScreenMount.CreateHost(dom, parent, rec);
                Dictionary<string, object> shape = null;
                if (host is Dictionary<string, object> hd)
                {
                    shape = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["className"] = hd["className"],
                        ["attrs"] = hd["attrs"],
                        ["style"] = hd["style"],
                    };
                }
                hostOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["created"] = host != null,
                    ["appended"] = dom.Appended,
                    ["shape"] = shape,
                });
            }

            var failOut = new List<object>();
            foreach (var stageEl in spec.GetProperty("failCases").EnumerateArray())
            {
                var f = PanelScreenMount.Fail("p/a", stageEl.GetString(), "/w/a.js", "boom");
                failOut.Add(f == null
                    ? (object)null
                    : new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = f.Code, ["detail"] = f.Detail,
                    });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal) { ["host"] = hostOut, ["fail"] = failOut };
            CheckStr("panelscreenmount", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelscreenmount 对拍 " + n + " 项");
        return n;
    }
}
