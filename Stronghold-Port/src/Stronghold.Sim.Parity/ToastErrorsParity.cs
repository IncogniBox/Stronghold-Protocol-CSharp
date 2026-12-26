// Stronghold.Sim.Parity / ToastErrorsParity.cs
//
// public/js/ui/toasts.js 的 describeError 对拍：错误值分支（字符串码 / code / detail / message / msg / 未知）。
// t 用与 dump 相同的 {name} 插值，插件名表只认 acme-pack。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Stronghold.Sim;

static partial class Program
{
    static int CompareToastErrors(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var outs = new List<object>();
            foreach (var e in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                object err = e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                outs.Add(ToastErrors.DescribeError(err, ToastPluginName, ToastT));
            }
            CheckStr("toasterrors", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("toast errors 对拍 " + n + " 项");
        return n;
    }

    static string ToastPluginName(string id) => id == "acme-pack" ? "Acme" : null;

    static string ToastT(object id, object prms)
    {
        string s = id as string ?? DataUtils.JsString(id);
        if (prms is List<object>) return I18n.Format(s, prms);
        if (prms is Dictionary<string, object> d)
            s = Regex.Replace(s, @"\{(\w+)\}", m =>
                d.TryGetValue(m.Groups[1].Value, out var v) ? (v as string ?? DataUtils.JsString(v)) : m.Value);
        return s;
    }
}
