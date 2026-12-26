// Stronghold.Sim.Parity / TestModeParity.cs
//
// shared/testMode.js 的对拍：常量 / isTestCommand / guardTestMessage / parseTestArgs。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> TestObjList(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();

    static int CompareTestMode(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 64 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["TEST_FUNDS_MAX"] = TestMode.TEST_FUNDS_MAX,
            ["TEST_LP_MAX"] = TestMode.TEST_LP_MAX,
            ["TEST_TEAM_LP_MAX"] = TestMode.TEST_TEAM_LP_MAX,
            ["TEST_LAYERS_MAX"] = TestMode.TEST_LAYERS_MAX,
            ["TEST_SHOP_SLOTS_MAX"] = TestMode.TEST_SHOP_SLOTS_MAX,
            ["TEST_ROUND_MAX"] = TestMode.TEST_ROUND_MAX,
            ["TEST_RATE_COUNT"] = TestMode.TEST_RATE_COUNT,
            ["TEST_RATE_WINDOW_MS"] = TestMode.TEST_RATE_WINDOW_MS,
            ["TEST_LOG_CAP"] = TestMode.TEST_LOG_CAP,
            ["TEST_PUBLIC_LOG"] = TestMode.TEST_PUBLIC_LOG,
            ["TEST_COMMANDS"] = TestObjList(TestMode.TEST_COMMANDS),
            ["TEST_PHASES"] = TestObjList(TestMode.TEST_PHASES),
        };
        CheckStr("testmode.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var isCmd = new List<object>();
        foreach (var c in spec.GetProperty("isCmd").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            isCmd.Add(KitShared.M("v", v, "out", TestMode.IsTestCommand(v)));
        }
        CheckStr("testmode.isCmd", Canon(isCmd), outs.GetProperty("isCmd").GetString());
        n++;

        var guard = new List<object>();
        foreach (var c in spec.GetProperty("guard").EnumerateArray())
        {
            var msg = FromJson(c.GetProperty("msg"));
            guard.Add(KitShared.M("msg", msg, "out", TestMode.GuardTestMessage(msg)));
        }
        CheckStr("testmode.guard", Canon(guard), outs.GetProperty("guard").GetString());
        n++;

        var parse = new List<object>();
        foreach (var c in spec.GetProperty("parse").EnumerateArray())
        {
            var cmd = FromJson(c.GetProperty("cmd"));
            var argsEl = c.GetProperty("args");
            bool hasArgs = c.GetProperty("hasArgs").GetBoolean();
            object args = hasArgs ? FromJson(argsEl) : TestMode.Undefined;
            parse.Add(KitShared.M("cmd", cmd, "args", FromJson(argsEl), "hasArgs", hasArgs,
                "out", TestMode.ParseTestArgs(cmd, args)));
        }
        CheckStr("testmode.parse", Canon(parse), outs.GetProperty("parse").GetString());
        n++;

        Console.WriteLine("testMode 对拍 " + n + " 组");
        return n;
    }
}
