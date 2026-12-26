// Stronghold.Sim.Parity / PluginErrorsParity.cs
//
// shared/plugins/errors.js（校验面）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginErrors(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var make = spec.GetProperty("make").EnumerateArray().ToList();
            var issuesOf = spec.GetProperty("issuesOf").EnumerateArray().Select(FromJson).ToList();
            var fill = spec.GetProperty("fill").EnumerateArray().ToList();
            var where = spec.GetProperty("where").EnumerateArray().Select(FromJson).ToList();

            var lists = new List<object>();
            {
                var l = PluginErrors.NewIssueList();
                lists.Add(l.ToDict());
            }
            {
                var l = PluginErrors.NewIssueList();
                l.Problem("PLUGIN_VERSION", "a");
                lists.Add(l.ToDict());
            }
            {
                var l = PluginErrors.NewIssueList();
                l.Problem("PLUGIN_VERSION", "a");
                l.Warning("PLUGIN_TEXT", "b");
                lists.Add(l.ToDict());
            }
            {
                var l = PluginErrors.NewIssueList();
                l.Take(KitShared.M("problems", new List<object> { "p1" }, "warnings", new List<object> { "w1" }));
                lists.Add(l.ToDict());
            }
            {
                var l = PluginErrors.NewIssueList();
                l.Take(KitShared.M(
                    "problems", new List<object> { "p1" }, "warnings", new List<object> { "w1" },
                    "issues", new List<object>
                    {
                        KitShared.M("level", "problem", "code", "PLUGIN_X", "text", "p1"),
                        KitShared.M("level", "warning", "code", "PLUGIN_Y", "text", "w1"),
                    }));
                lists.Add(l.ToDict());
            }
            {
                var l = PluginErrors.NewIssueList();
                l.Take(null);
                lists.Add(l.ToDict());
            }
            {
                var l = PluginErrors.NewIssueList();
                l.Take(KitShared.M("problems", new List<object> { "p1" }, "warnings", new List<object> { "w1" }), false);
                lists.Add(l.ToDict());
            }
            {
                var l = PluginErrors.NewIssueList();
                l.Problem("PLUGIN_VERSION", "bad version", KitShared.M("at", new List<object> { "version" }));
                l.Take(KitShared.M("problems", new List<object> { "p2" }, "warnings", new List<object> { "w2" }));
                lists.Add(l.ToDict());
            }

            var makeOut = new List<object>();
            foreach (var m in make)
                makeOut.Add(PluginErrors.MakeIssue(
                    m[0].ValueKind == JsonValueKind.Null ? null : m[0].GetString(), m[1].GetString(),
                    FromJson(m[2]), FromJson(m[3])));

            var fillOut = fill.Select(x => (object)PluginErrors.FillText(FromJson(x[0]), FromJson(x[1]))).ToList();
            var whereOut = where.Select(x => (object)PluginErrors.IssueWhere(x as Dictionary<string, object>)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["codes"] = PluginErrors.PLUGIN_ERROR_CODES,
                ["isCode"] = new List<object> { "PLUGIN_VERSION", "PLUGIN_INVALID", "NOPE", null, 5.0, "" }
                    .Select(x => (object)PluginErrors.IsPluginErrorCode(x)).ToList(),
                ["make"] = makeOut,
                ["lists"] = lists,
                ["issuesOf"] = issuesOf.Select(x => (object)PluginErrors.IssuesOf(x)).ToList(),
                ["errorLang"] = new List<object> { "zh", "zh-TW", "en", null, "ZH-cn", "fr", 5.0, "" }
                    .Select(x => (object)PluginErrors.ErrorLang(x)).ToList(),
                ["fillText"] = fillOut,
                ["where"] = whereOut,
            };
            CheckStr("pluginerrors", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("plugin errors pure: " + n + " 项");
        return n;
    }
}
