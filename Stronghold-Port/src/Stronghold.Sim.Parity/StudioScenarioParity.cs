// Stronghold.Sim.Parity / StudioScenarioParity.cs
//
// shared/studio/scenario.js 的对拍：常量 / 克隆 / 空玩家 / 设备筛选 / 形状原语 / 整图校验 / 受限 JSON 解析。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object ScenarioRun(Func<object> fn)
    {
        try { return KitShared.M("ok", true, "value", fn()); }
        catch (ScenarioError e)
        {
            return KitShared.M("ok", false, "path", e.path, "reason", e.reason, "message", e.Message);
        }
    }

    static List<object> ScenarioObjList(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();

    static int CompareScenario(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["SCENARIO_VERSION"] = (double)StudioScenario.SCENARIO_VERSION,
            ["SCENARIO_BYTES"] = (double)StudioScenario.SCENARIO_BYTES,
            ["LAST_SCENARIO"] = StudioScenario.LAST_SCENARIO,
            ["SPEEDS"] = StudioScenario.SPEEDS,
        };
        CheckStr("scenario.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        CheckStr("scenario.emptyPlayer", Canon(StudioScenario.EmptyPlayer()), outs.GetProperty("EMPTY_PLAYER").GetString());
        n++;
        CheckStr("scenario.newScenario", Canon(StudioScenario.NewScenario()), outs.GetProperty("NEW_SCENARIO").GetString());
        n++;

        var clones = new List<object>();
        foreach (var c in spec.GetProperty("clones").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            clones.Add(KitShared.M("v", v, "out", ScenarioRun(() => StudioScenario.CloneScenario(v))));
        }
        CheckStr("scenario.clones", Canon(clones), outs.GetProperty("clones").GetString());
        n++;

        var devices = new List<object>();
        foreach (var c in spec.GetProperty("devices").EnumerateArray())
        {
            var stage = FromJson(c.GetProperty("stage"));
            var scenario = FromJson(c.GetProperty("scenario"));
            var side = FromJson(c.GetProperty("side"));
            devices.Add(KitShared.M("name", c.GetProperty("name").GetString(), "stage", stage,
                "scenario", scenario, "side", side,
                "out", ScenarioRun(() => StudioScenario.ScenarioDevices(stage, scenario, side))));
        }
        CheckStr("scenario.devices", Canon(devices), outs.GetProperty("devices").GetString());
        n++;

        var helpers = new List<object>();
        foreach (var c in spec.GetProperty("helpers").EnumerateArray())
        {
            var fn = c.GetProperty("fn").GetString();
            var args = FromJson(c.GetProperty("args"));
            object RunHelper()
            {
                var arr = args as List<object>;
                switch (fn)
                {
                    case "object": return StudioScenario.Object(args, "p");
                    case "keys": StudioScenario.Keys(arr[0], ((List<object>)arr[1]).Select(x => (string)x).ToList(), "p"); return null;
                    case "number": return StudioScenario.Number(arr[0], (double)arr[1], (double)arr[2], "p");
                    case "array": return StudioScenario.Array(arr[0], (double)arr[1], "p");
                    case "oneOf": return StudioScenario.OneOf(arr[0], (List<object>)arr[1], "p");
                    case "identifier": return StudioScenario.Identifier(args, "p");
                    default: return StudioScenario.Bool(args, "p");
                }
            }
            helpers.Add(KitShared.M("fn", fn, "args", args, "out", ScenarioRun(RunHelper)));
        }
        CheckStr("scenario.helpers", Canon(helpers), outs.GetProperty("helpers").GetString());
        n++;

        var shapes = new List<object>();
        foreach (var c in spec.GetProperty("shapes").EnumerateArray())
        {
            var s = FromJson(c.GetProperty("s"));
            shapes.Add(KitShared.M("name", c.GetProperty("name").GetString(), "s", s,
                "out", ScenarioRun(() => StudioScenario.ValidateShape(s))));
        }
        CheckStr("scenario.shapes", Canon(shapes), outs.GetProperty("shapes").GetString());
        n++;

        var parse = new List<object>();
        foreach (var c in spec.GetProperty("parse").EnumerateArray())
        {
            var text = FromJson(c.GetProperty("text"));
            parse.Add(KitShared.M("text", text, "out", ScenarioRun(() => StudioScenario.ParseScenario(text))));
        }
        CheckStr("scenario.parse", Canon(parse), outs.GetProperty("parse").GetString());
        n++;

        Console.WriteLine("studioScenario 对拍 " + n + " 组");
        return n;
    }
}
