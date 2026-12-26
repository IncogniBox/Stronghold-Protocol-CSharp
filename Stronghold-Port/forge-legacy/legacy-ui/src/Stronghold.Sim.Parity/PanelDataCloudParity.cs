// Stronghold.Sim.Parity / PanelDataCloudParity.cs
//
// ui/extensions.js 的 ctx.data / ctx.cloud 两格门面对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelData(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var dataOut = new List<object>();
            foreach (var item in spec.GetProperty("dataCases").EnumerateArray())
            {
                var rejected = new List<object>();
                var declared = new List<object>();
                foreach (var d in item.GetProperty("declared").EnumerateArray()) declared.Add(d.GetString());
                string kind = item.GetProperty("kind").GetString();
                bool isScreen = item.TryGetProperty("screen", out var sc) && sc.GetBoolean();
                Func<string, object> get = table =>
                {
                    switch (kind)
                    {
                        case "dict":
                            return new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["a"] = 1.0,
                                ["nested"] = new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["b"] = new List<object> { 1.0, 2.0 },
                                },
                            };
                        case "list":
                            return new List<object> { 1.0, new Dictionary<string, object>(StringComparer.Ordinal) { ["c"] = 2.0 } };
                        case "null": return null;
                        case "undef": return JsJson.Undefined;
                        case "throw": throw new Exception("boom");
                        default: return 5.0;
                    }
                };
                var cache = new Dictionary<string, object>(StringComparer.Ordinal);
                var results = new List<object>();
                foreach (var nameEl in item.GetProperty("names").EnumerateArray())
                {
                    results.Add(PanelDataCloud.DataGet("p/a", "a", isScreen, declared, FromJson(nameEl), get, cache, rejected));
                }
                dataOut.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["results"] = results,
                    ["refused"] = rejected,
                    ["tables"] = PanelDataCloud.DataTables(declared),
                });
            }

            var reads = new List<object>();
            foreach (var modeEl in spec.GetProperty("readCases").EnumerateArray())
            {
                string mode = modeEl.GetString();
                var rejected = new List<object>();
                bool hasSurface = mode != "absent";
                Func<object> read = () =>
                {
                    switch (mode)
                    {
                        case "ok": return new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["settings"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = 1.0 },
                        };
                        case "throw": throw new Exception("boom");
                        case "null": return null;
                        case "scalar": return 5.0;
                        case "array": return new List<object> { 1.0, 2.0 };
                        default: return "x";
                    }
                };
                reads.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["value"] = PanelDataCloud.CloudRead("p/a", hasSurface, read, rejected),
                    ["refused"] = rejected,
                });
            }

            var applies = new List<object>();
            foreach (var modeEl in spec.GetProperty("applyCases").EnumerateArray())
            {
                string mode = modeEl.GetString();
                var rejected = new List<object>();
                bool hasSurface = mode != "absent";
                var patch = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["settings"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = 1.0 },
                };
                Func<object, Action<string, string>, object> apply = (p, refuse) =>
                {
                    switch (mode)
                    {
                        case "throw": throw new Exception("boom");
                        case "false": return false;
                        case "null": return null;
                        case "scalar": return 5.0;
                        default:
                            refuse("FROM_APPLY", "rejected inside");
                            return new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["applied"] = new List<object> { "settings" },
                                ["reload"] = true,
                                ["patch"] = p,
                            };
                    }
                };
                applies.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["value"] = PanelDataCloud.CloudApply("p/a", hasSurface, apply, patch, rejected),
                    ["refused"] = rejected,
                });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["data"] = dataOut,
                ["cloud"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["reads"] = reads, ["applies"] = applies,
                },
            };
            CheckStr("paneldata", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("paneldata 对拍 " + n + " 项");
        return n;
    }
}
