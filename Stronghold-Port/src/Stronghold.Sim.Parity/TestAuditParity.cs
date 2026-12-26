// Stronghold.Sim.Parity / TestAuditParity.cs
//
// public/js/ui/testAudit.js 的纯逻辑对拍：matchClock / newestFirst / explainTestDetail /
// testRefusalText / formatAuditLine。脚本顺序与 tools/dump-testaudit.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareTestAudit(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var clock = spec.GetProperty("clocks").EnumerateArray()
                .Select(x => (object)TestAudit.MatchClock(FromJson(x))).ToList();

            var newest = spec.GetProperty("logs").EnumerateArray()
                .Select(x => (object)TestAudit.NewestFirst(x.ValueKind == JsonValueKind.Null ? null : FromJson(x))).ToList();

            var detail = spec.GetProperty("details").EnumerateArray()
                .Select(x => (object)TestAudit.ExplainTestDetail(x.ValueKind == JsonValueKind.Null ? null : x.GetString())).ToList();

            var refusal = spec.GetProperty("refusals").EnumerateArray()
                .Select(x => (object)TestAudit.TestRefusalText(x.ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(x))).ToList();

            var line = spec.GetProperty("lines").EnumerateArray().Select(pair =>
            {
                var entry = pair[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(pair[0]);
                string name = pair[1].ValueKind == JsonValueKind.Null ? null : pair[1].GetString();
                return (object)TestAudit.FormatAuditLine(entry, name);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["clock"] = clock, ["newest"] = newest, ["detail"] = detail,
                ["refusal"] = refusal, ["line"] = line,
            };
            CheckStr("testaudit", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("test audit pure: " + n + " 项");
        return n;
    }
}
