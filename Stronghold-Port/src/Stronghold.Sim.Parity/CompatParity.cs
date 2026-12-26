// Stronghold.Sim.Parity / CompatParity.cs
//
// ui/compat.js 的 cloneValue 对拍：纯数据 / 嵌套对象 / 数组 / null 的深拷贝结果。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareCompat(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var outs = new List<object>();
            foreach (var e in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                object val = e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                outs.Add(Compat.CloneValue(val));
            }
            CheckStr("compat clone", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("compat 对拍 " + n + " 项");
        return n;
    }
}
