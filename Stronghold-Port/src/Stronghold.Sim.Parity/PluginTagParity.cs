// Stronghold.Sim.Parity / PluginTagParity.cs
//
// public/js/ui/pluginTag.js 的纯助手对拍：sizeText / roomPluginFacts / isModdedRoom / ruleLine /
// pluginTagText / pluginMicro（t 用 dump 同款 {name} 插值，规则短句走已移植的 Rules.RulePhrases）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginTag(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var cases = c.GetProperty("spec").GetProperty("cases");
            var outs = new List<object>();
            foreach (var e in cases.EnumerateArray())
            {
                object val = e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                switch (name)
                {
                    case "size": outs.Add(PluginTag.SizeText(val)); break;
                    case "facts":
                    {
                        var o = val as Dictionary<string, object>;
                        outs.Add(PluginTag.RoomPluginFacts(o.TryGetValue("room", out var r) ? r as Dictionary<string, object> : null,
                            o.TryGetValue("myId", out var m) ? m : null));
                        break;
                    }
                    case "modded": outs.Add(PluginTag.IsModdedRoom(val as Dictionary<string, object>)); break;
                    case "ruleline": outs.Add(PluginTag.RuleLine(val, ToastT)); break;
                    case "tagtext": outs.Add(PluginTag.PluginTagText(val as Dictionary<string, object>, ToastT)); break;
                    case "micro": outs.Add(PluginTag.PluginMicro(val)); break;
                }
            }
            CheckStr("plugintag " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("plugin tag 对拍 " + n + " 项");
        return n;
    }
}
