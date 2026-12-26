// Stronghold.Sim.Parity / UiResultParity.cs
//
// public/js/ui/gameLogic/result.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiResult(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var outs = new List<object>();
            foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
                outs.Add(Result.NormalizeResult(
                    FromJson(cs[0]) as Dictionary<string, object>,
                    FromJson(cs[1]) as Dictionary<string, object>));
            CheckStr("uiresult", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui result pure: " + n + " 项");
        return n;
    }
}
