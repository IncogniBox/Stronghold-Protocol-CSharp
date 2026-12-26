// Stronghold.Sim.Parity / EmoteViewParity.cs
//
// ui/emotes.js 的视图纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareEmoteView(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        const int themes = 6;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var css = spec.GetProperty("css").EnumerateArray().Select(d =>
            {
                bool hasHead = d.GetProperty("hasHead").GetBoolean();
                bool hasQuery = d.GetProperty("hasQuery").GetBoolean();
                bool existing = d.GetProperty("existing").GetBoolean();
                var appended = new List<object>();
                bool created = EmoteView.EnsureEmoteCss(hasHead,
                    hasQuery ? (Func<string, bool>)(_ => existing) : null,
                    (rel, href) => { appended.Add(rel); appended.Add(href); });
                return (object)KitShared.M("created", created,
                    "appended", appended.Count == 0 ? null : appended);
            }).ToList();

            var arts = spec.GetProperty("arts").EnumerateArray().Select(a =>
            {
                string src = a[0].ValueKind == JsonValueKind.String ? a[0].GetString() : null;
                bool info = EmoteCatalog.EmoteInfo(FromJson(a[1])) != null;
                return (object)EmoteView.ArtDisplay(src, info, a[2].GetBoolean());
            }).ToList();

            var lives = spec.GetProperty("lives").EnumerateArray()
                .Select(x => (object)EmoteView.BubbleLife(FromJson(x))).ToList();

            var styles = spec.GetProperty("styles").EnumerateArray().Select(s =>
                (object)EmoteView.BubbleStyle(s[0].GetDouble(), s[1].GetDouble(),
                    s[2].ValueKind == JsonValueKind.String ? s[2].GetString() : null)).ToList();

            var a11y = spec.GetProperty("a11y").EnumerateArray()
                .Select(x => (object)EmoteView.BubbleA11y(FromJson(x))).ToList();

            var gos = spec.GetProperty("gos").EnumerateArray()
                .Select(x => (object)EmoteView.GoPage(FromJson(x[0]), FromJson(x[1]), themes)).ToList();

            var gates = spec.GetProperty("gates").EnumerateArray().Select(g =>
                (object)EmoteView.SendGate(g[0].GetBoolean(), g[1].GetBoolean(), g[2].GetBoolean(),
                    g[3].GetDouble(), g[4].GetBoolean())).ToList();

            var keys = spec.GetProperty("keys").EnumerateArray().Select(k =>
            {
                var mods = k[1];
                bool ctrl = mods.TryGetProperty("ctrl", out var cc) && cc.ValueKind == JsonValueKind.True;
                bool meta = mods.TryGetProperty("meta", out var mm) && mm.ValueKind == JsonValueKind.True;
                bool alt = mods.TryGetProperty("alt", out var aa) && aa.ValueKind == JsonValueKind.True;
                return (object)EmoteView.WheelKey(FromJson(k[0]), ctrl, meta, alt,
                    k[2].GetBoolean(), FromJson(k[3]), themes);
            }).ToList();

            var drags = spec.GetProperty("drags").EnumerateArray()
                .Select(d => (object)EmoteView.DragDx(d[0].GetDouble(), d[1].GetDouble(), themes - 1)).ToList();

            var offs = spec.GetProperty("offs").EnumerateArray().Select(o => o.GetDouble()).ToList();
            var moved = offs.Select(o => (object)EmoteView.DragMoved(o)).ToList();
            var ends = offs.Select(o => (object)EmoteView.EndDragStep(o, false))
                .Concat(offs.Select(o => (object)EmoteView.EndDragStep(o, true))).ToList();

            var sprites = spec.GetProperty("sprites").EnumerateArray()
                .Select(s => (object)EmoteView.ButtonSprite(s[0].GetBoolean(), s[1].GetBoolean())).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["css"] = css, ["arts"] = arts, ["lives"] = lives, ["styles"] = styles, ["a11y"] = a11y,
                ["gos"] = gos, ["gates"] = gates, ["keys"] = keys, ["drags"] = drags,
                ["moved"] = moved, ["ends"] = ends, ["sprites"] = sprites,
            };
            CheckStr("emoteview", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("emoteview 对拍 " + n + " 项");
        return n;
    }
}
