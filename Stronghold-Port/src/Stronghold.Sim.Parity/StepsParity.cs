// Stronghold.Sim.Parity / StepsParity.cs
//
// shared/plugins/steps.js 的对拍：常量 / isStepKey / stepOf / burstLimit（安装同一份最小官方上限快照）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSteps(string path)
    {
        // 与 dump-steps.mjs 安装的同一份快照（只含 PositiveMin 用到的表）。
        var snap = new OfficialBounds.Snapshot();
        snap.bbMin["interval"] = 0.03;
        snap.bbMin["atk_interval"] = 0.025;
        snap.bbMin["cost"] = 0.5;
        OfficialBounds.Install(snap);

        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["STEP_TICK"] = Steps.STEP_TICK,
            ["STEP_PER_TICK"] = Steps.STEP_PER_TICK,
        };
        CheckStr("steps.constants", Canon(constants), spec.GetProperty("constants").GetString());
        n++;

        foreach (var c in spec.GetProperty("stepKeys").EnumerateArray())
        {
            var got = Steps.IsStepKey(FromJson(c.GetProperty("key")));
            CheckStr("steps.isStepKey", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("steps").EnumerateArray())
        {
            var hasFallback = c.GetProperty("hasFallback").GetBoolean();
            var got = Steps.StepOf(c.GetProperty("key").GetString(), FromJson(c.GetProperty("value")),
                FromJson(c.GetProperty("fallback")), hasFallback);
            CheckStr("steps.stepOf", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("bursts").EnumerateArray())
        {
            var got = Steps.BurstLimit(FromJson(c.GetProperty("value")));
            CheckStr("steps.burstLimit", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("steps pure: " + n + " 项");
        return n;
    }
}
