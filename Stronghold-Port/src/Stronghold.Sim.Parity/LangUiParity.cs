// Stronghold.Sim.Parity / LangUiParity.cs
//
// public/js/ui/lang.js（+ translateWire）的纯逻辑对拍：htmlLang / langMenuModel / translateWire / tickerText。
// t 用 dump 同款 {name} 插值，tName 加 N(...) 前缀，广播模板只含下标占位符。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLangUi(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var outs = new List<object>();
            foreach (var e in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                object val = e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                switch (name)
                {
                    case "htmllang": outs.Add(LangUi.HtmlLang(val)); break;
                    case "menu":
                    {
                        var o = val as Dictionary<string, object>;
                        object langs = o.TryGetValue("langs", out var l) ? l : null;
                        object current = o.TryGetValue("current", out var cur) ? cur : null;
                        outs.Add(LangUi.LangMenuModel(langs, current));
                        break;
                    }
                    case "wire": outs.Add(LangUi.TranslateWire(val, ToastT)); break;
                    case "ticker":
                    {
                        var o = val as Dictionary<string, object>;
                        var msg = o.TryGetValue("msg", out var m) ? m as Dictionary<string, object> : null;
                        string lang = o.TryGetValue("lang", out var lg) ? lg as string : null;
                        var broadcasts = o.TryGetValue("broadcasts", out var b) ? b as List<object> : null;
                        outs.Add(LangUi.TickerText(msg, lang, broadcasts, ToastT, s => "N(" + s + ")"));
                        break;
                    }
                }
            }
            CheckStr("langui " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("lang ui 对拍 " + n + " 项");
        return n;
    }
}
