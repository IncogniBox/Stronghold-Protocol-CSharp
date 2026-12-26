// Stronghold.Sim.Parity / KitAuthoringParity.cs
//
// shared/kitAuthoring.js 的对拍：词表 / stripComments / mentionsIdentifier / 钩子扫描 / nearestEvent /
// validateKit / 一行摘要。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> KitObjList(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();

    static int CompareKitAuthoring(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var hookBus = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in KitAuthoring.HOOK_BUS) hookBus[kv.Key] = kv.Value;
        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["HOOK_BUS"] = hookBus,
            ["HOOK_EVENTS"] = KitObjList(KitAuthoring.HOOK_EVENTS),
            ["KIT_FORBIDDEN_GLOBALS"] = KitAuthoring.KIT_FORBIDDEN_GLOBALS,
            ["SERVER_CODE_FORBIDDEN_GLOBALS"] = KitAuthoring.SERVER_CODE_FORBIDDEN_GLOBALS,
        };
        CheckStr("kitauthoring.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var strip = new List<object>();
        foreach (var c in spec.GetProperty("strip").EnumerateArray())
        {
            var src = c.GetProperty("src").GetString();
            strip.Add(KitShared.M("src", src, "out", KitAuthoring.StripComments(src)));
        }
        CheckStr("kitauthoring.strip", Canon(strip), outs.GetProperty("strip").GetString());
        n++;

        var mentions = new List<object>();
        foreach (var c in spec.GetProperty("mentions").EnumerateArray())
        {
            var code = c.GetProperty("code").GetString();
            var needle = c.GetProperty("needle").GetString();
            mentions.Add(KitShared.M("code", code, "needle", needle, "out", KitAuthoring.MentionsIdentifier(code, needle)));
        }
        CheckStr("kitauthoring.mentions", Canon(mentions), outs.GetProperty("mentions").GetString());
        n++;

        var hooks = new List<object>();
        foreach (var c in spec.GetProperty("hooks").EnumerateArray())
        {
            var src = c.GetProperty("src").GetString();
            hooks.Add(KitShared.M("src", src, "out", KitAuthoring.HookNamesInSource(src)));
        }
        CheckStr("kitauthoring.hooks", Canon(hooks), outs.GetProperty("hooks").GetString());
        n++;

        var nearest = new List<object>();
        foreach (var c in spec.GetProperty("nearest").EnumerateArray())
        {
            var name = c.GetProperty("name").GetString();
            List<string> known = null;
            if (c.TryGetProperty("known", out var kv) && kv.ValueKind == JsonValueKind.Array)
                known = kv.EnumerateArray().Select(x => x.GetString()).ToList();
            nearest.Add(KitShared.M("name", name, "known", known == null ? null : KitObjList(known),
                "out", KitAuthoring.NearestEvent(name, known)));
        }
        CheckStr("kitauthoring.nearest", Canon(nearest), outs.GetProperty("nearest").GetString());
        n++;

        var validate = new List<object>();
        foreach (var c in spec.GetProperty("validate").EnumerateArray())
        {
            var source = FromJson(c.GetProperty("source"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            validate.Add(KitShared.M("name", c.GetProperty("name").GetString(), "source", source, "opts", opts,
                "out", KitAuthoring.ValidateKit(source, opts)));
        }
        CheckStr("kitauthoring.validate", Canon(validate), outs.GetProperty("validate").GetString());
        n++;

        var errorsCases = new List<object>();
        foreach (var c in spec.GetProperty("errorsCases").EnumerateArray())
        {
            var issues = FromJson(c.GetProperty("issues"));
            errorsCases.Add(KitShared.M("issues", issues, "out", KitAuthoring.KitErrors(issues)));
        }
        CheckStr("kitauthoring.errorsCases", Canon(errorsCases), outs.GetProperty("errorsCases").GetString());
        n++;

        var summary = new List<object>();
        foreach (var c in spec.GetProperty("summary").EnumerateArray())
        {
            var source = c.GetProperty("source").GetString();
            summary.Add(KitShared.M("source", source, "out", KitAuthoring.KitSummaryLine(source)));
        }
        CheckStr("kitauthoring.summary", Canon(summary), outs.GetProperty("summary").GetString());
        n++;

        Console.WriteLine("kitAuthoring 对拍 " + n + " 组");
        return n;
    }
}
