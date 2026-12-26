// Stronghold.Sim.Parity / WorkshopLoadChecksParity.cs
//
// server/workshop.js 的三道装载期判据：panelModuleIssues / preDispatchIssues / validateHookPolicy。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopLoadChecks(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            switch (name)
            {
                case "panelmoduleissues": got = RunPanelModuleCases(spec); break;
                case "predispatchissues": got = RunPreDispatchCases(spec); break;
                case "hookpolicy": got = RunHookPolicyCases(spec); break;
                default: Fail("workshoploadchecks: unknown check " + name); got = null; break;
            }
            CheckStr(name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshoploadchecks 对拍 " + n + " 项");
        return n;
    }

    static List<object> RunPanelModuleCases(JsonElement spec)
    {
        var files = spec.GetProperty("files");
        var outs = new List<object>();
        foreach (var cs in spec.GetProperty("cases").EnumerateArray())
        {
            var pack = FromJson(cs.GetProperty("pack")) as Dictionary<string, object>
                       ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string dir = cs.GetProperty("packDir").GetString();
            outs.Add(WorkshopLoadChecks.PanelModuleIssues(pack, dir, new FakeAssetsFs(files)));
        }
        return outs;
    }

    static List<object> RunPreDispatchCases(JsonElement spec)
    {
        var files = spec.GetProperty("files");
        var c2sJson = spec.GetProperty("c2s");
        var types = new HashSet<string>(StringComparer.Ordinal);
        foreach (var prop in c2sJson.EnumerateObject()) types.Add(prop.Name);
        Func<string, object> parser = text =>
        {
            if (text == "{ nope") throw new Exception("parse failed");
            using var d = JsonDocument.Parse(text);
            return FromJson(d.RootElement);
        };
        var outs = new List<object>();
        foreach (var cs in spec.GetProperty("cases").EnumerateArray())
        {
            var pack = FromJson(cs.GetProperty("pack")) as Dictionary<string, object>
                       ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string dir = cs.TryGetProperty("dir", out var d) ? d.GetString() : spec.GetProperty("dir").GetString();
            outs.Add(WorkshopLoadChecks.PreDispatchIssues(pack, dir, new FakeAssetsFs(files),
                t => types.Contains(t), parser));
        }
        return outs;
    }

    static List<object> RunHookPolicyCases(JsonElement spec)
    {
        var outs = new List<object>();
        foreach (var cs in spec.GetProperty("cases").EnumerateArray())
        {
            string kind = cs.GetProperty("kind").GetString();
            Func<object, object> fn;
            switch (kind)
            {
                case "none": fn = null; break;
                case "undefined": fn = _ => JsJson.Undefined; break;
                case "null": fn = _ => null; break;
                case "true": fn = _ => true; break;
                case "false": fn = _ => false; break;
                case "string": fn = _ => cs.GetProperty("value").GetString(); break;
                case "object": fn = _ => FromJson(cs.GetProperty("value")); break;
                case "array": fn = _ => new List<object>(); break;
                case "number": fn = _ => 5.0; break;
                case "throw":
                    string msg = cs.TryGetProperty("msg", out var m) ? m.GetString() : "boom";
                    fn = _ => throw new Exception(msg);
                    break;
                default:
                    Fail("hookpolicy: unknown kind " + kind);
                    fn = null;
                    break;
            }
            outs.Add(WorkshopLoadChecks.ValidateHookPolicy(fn, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["version"] = 1.0,
            }));
        }
        return outs;
    }
}
