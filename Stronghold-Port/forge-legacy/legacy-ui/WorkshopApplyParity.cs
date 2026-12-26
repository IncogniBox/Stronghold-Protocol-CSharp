// Stronghold.Sim.Parity / WorkshopApplyParity.cs
//
// shared/workshop.js 的 applyWorkshop 对拍（整趟叠加：内容、口径补丁、阶段联动、语音、图标、外观、扁平表、
// 时装、形态、相位、助战、自选池、重构名册、试玩冲突、只读点名、摘除与 lostRecords）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopApply(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var cases = check.GetProperty("spec").GetProperty("cases");
        var expected = check.GetProperty("expected");
        int n = 0;
        int i = 0;
        foreach (var c in cases.EnumerateArray())
        {
            var baseObj = FromJson(c.GetProperty("base"));
            var packs = FromJson(c.GetProperty("packs"));
            var got = WorkshopApply.ApplyWorkshop(baseObj, packs);
            var want = FromJson(expected[i]);
            if (Canon(got) != Canon(want))
                Fail("workshopapply.cases[" + i + "] got=" + Canon(got) + " want=" + Canon(want));
            i++;
            n++;
        }
        Console.WriteLine("workshopApply 对拍 " + n + " 组");
        return n;
    }
}
