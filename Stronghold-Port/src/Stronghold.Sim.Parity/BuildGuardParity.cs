// Stronghold.Sim.Parity / BuildGuardParity.cs
//
// public/js/ui/buildGuard.js 的对拍：按 spec 的脚本顺序驱动 BuildGuard（构造时的首次检查 + 逐次 Check），
// 记录 status / build / known / stale 与 reload / onStale 次数。脚本顺序与 tools/dump-buildguard.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBuildGuard(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var runs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var script = cs[0].EnumerateArray().Select(x => x.GetString()).ToList();
                var matches = new Queue<bool>(cs[1].EnumerateArray().Select(x => x.GetBoolean()));
                int i = 0;
                int reloads = 0;
                var staleCalls = new List<object>();
                var guard = new BuildGuard(
                    () =>
                    {
                        string v = i < script.Count ? script[i++] : null;
                        // '#throw' / '#bad' / '#nofield' / '#num' 都读不到字符串构建
                        return v == null || v.StartsWith("#") ? null : v;
                    },
                    () => matches.Count > 0 && matches.Dequeue(),
                    (build, known, waiting) => staleCalls.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["build"] = build, ["known"] = known, ["waiting"] = waiting,
                    }),
                    () => reloads++);

                var steps = new List<object>();
                guard.Check();                                   // startBuildGuard 构造时的首次检查
                for (int k = 0; k < script.Count - 1; k++)
                {
                    var r = guard.Check();
                    steps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["status"] = r["status"], ["build"] = r["build"], ["known"] = guard.Known(),
                        ["stale"] = guard.Stale(),
                    });
                    if ((string)r["status"] == "stopped") break;
                }
                runs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["steps"] = steps, ["reloads"] = (double)reloads, ["staleCalls"] = staleCalls,
                    ["stale"] = guard.Stale(), ["known"] = guard.Known(),
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["constants"] = new List<object>
                {
                    BuildGuardConstants.BUILD_CHECK_MS, BuildGuardConstants.BUILD_FETCH_TIMEOUT_MS,
                    (double)BuildGuardConstants.BUILD_CONFIRMATIONS,
                },
                ["runs"] = runs,
            };
            CheckStr("buildguard", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("build guard pure: " + n + " 项");
        return n;
    }
}
