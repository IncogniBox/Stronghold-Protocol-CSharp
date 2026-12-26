// Stronghold.Sim.Parity / SkillSpecParity.cs
//
// shared/plugins/skillSpec.js 的对拍：MOD_KEYS / FLAG_KEYS / TRIGGER_RULES / GRID_SCHEMA / MODS_SCHEMA /
// SKILL_SPEC_SCHEMA 的整份形状，以及 matchesSchema（含解释器自身分支）/ validateSkillSpec（含 jsonProblems）
// 的边界矩阵。
// 0.4 shared/plugins 下只有这个模块没有直接基线（其余由各自夹具覆盖）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> SkillSchemaOf(string name)
    {
        if (name == "grid") return PluginSkillSpec.GRID_SCHEMA;
        if (name == "mods") return PluginSkillSpec.MODS_SCHEMA;
        if (name == "skillSpec") return PluginSkillSpec.SKILL_SPEC_SCHEMA;
        var props = (Dictionary<string, object>)PluginSkillSpec.SKILL_SPEC_SCHEMA["properties"];
        return props.TryGetValue(name, out var s) ? s as Dictionary<string, object> : null;
    }

    static List<object> SkillTriggerRules()
    {
        var props = (Dictionary<string, object>)PluginSkillSpec.SKILL_SPEC_SCHEMA["properties"];
        var trig = (Dictionary<string, object>)props["trigger"];
        var first = (Dictionary<string, object>)((List<object>)trig["anyOf"])[0];
        return (List<object>)first["enum"];
    }

    static object SkillProblems(List<PluginProblem> ps)
        => ps.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["code"] = p.code, ["path"] = p.path, ["message"] = p.message,
        }).ToList();

    static int CompareSkillSpec(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var consts = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["modKeys"] = PluginSkillSpec.MOD_KEYS.Cast<object>().ToList(),
                ["flagKeys"] = PluginSkillSpec.FLAG_KEYS.Cast<object>().ToList(),
                ["triggerRules"] = SkillTriggerRules(),
                ["gridSchema"] = PluginSkillSpec.GRID_SCHEMA,
                ["modsSchema"] = PluginSkillSpec.MODS_SCHEMA,
                ["skillSpecSchema"] = PluginSkillSpec.SKILL_SPEC_SCHEMA,
            };

            var cases = spec.GetProperty("cases").EnumerateArray().Select(x =>
            {
                string schema = x.GetProperty("schema").GetString();
                object val = FromJson(x.GetProperty("val"));
                return (object)PluginSkillSpec.MatchesSchema(val, SkillSchemaOf(schema));
            }).ToList();

            var synthetic = spec.GetProperty("synthetic").EnumerateArray().Select(x =>
            {
                var schema = FromJson(x.GetProperty("schema")) as Dictionary<string, object>;
                object val = FromJson(x.GetProperty("val"));
                return (object)PluginSkillSpec.MatchesSchema(val, schema);
            }).ToList();

            var validates = spec.GetProperty("validates").EnumerateArray().Select(x =>
            {
                object val = FromJson(x.GetProperty("val"));
                string p = x.GetProperty("path").GetString();
                return SkillProblems(PluginSkillSpec.ValidateSkillSpec(val, p));
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["modKeys"] = consts["modKeys"], ["flagKeys"] = consts["flagKeys"],
                ["triggerRules"] = consts["triggerRules"], ["gridSchema"] = consts["gridSchema"],
                ["modsSchema"] = consts["modsSchema"], ["skillSpecSchema"] = consts["skillSpecSchema"],
                ["cases"] = cases, ["synthetic"] = synthetic, ["validates"] = validates,
            };
            CheckStr("skillspec", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("skill spec: " + n + " 项");
        return n;
    }
}
