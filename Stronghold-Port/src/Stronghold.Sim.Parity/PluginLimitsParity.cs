// Stronghold.Sim.Parity / PluginLimitsParity.cs
//
// shared/plugins/manifest.js 的字节上限与版本面：PLUGIN_MAX_BYTES、pluginByteLimit(cls)、
// checkPluginFiles 按 class 取上限（cosmetic 512 MiB、其余 200 MiB、未知 class 回落 200 MiB）、
// appCompatible（含 APP_ALSO_RUNS）、validPluginVersions、pluginSupportsVersion。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginLimits(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var classes = spec.GetProperty("classes").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : (object)x.GetString()).ToList();
            var limits = classes.Select(x => (object)Manifests.PluginByteLimit(x)).ToList();
            var files = spec.GetProperty("fileCases").EnumerateArray().Select(x =>
            {
                string cls = x.GetProperty("class").GetString();
                var list = (List<object>)FromJson(x.GetProperty("files"));
                var manifest = new Dictionary<string, object>(StringComparer.Ordinal) { ["class"] = cls };
                return (object)Manifests.CheckPluginFiles(manifest, list);
            }).ToList();

            var compat = spec.GetProperty("compat").EnumerateArray().Select(x =>
            {
                object range = FromJson(x[0]);
                object version = FromJson(x[1]);
                return (object)Manifests.AppCompatible(range, version);
            }).ToList();
            var versions = spec.GetProperty("versions").EnumerateArray()
                .Select(x => (object)Manifests.ValidPluginVersions(FromJson(x))).ToList();
            var supports = spec.GetProperty("supports").EnumerateArray().Select(x =>
            {
                var manifest = FromJson(x[0]) as Dictionary<string, object>;
                object version = FromJson(x[1]);
                return (object)Manifests.PluginSupportsVersion(manifest, version as string);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pluginMaxBytes"] = Manifests.PLUGIN_MAX_BYTES,
                ["limits"] = limits,
                ["files"] = files,
                ["compat"] = compat,
                ["versions"] = versions,
                ["supports"] = supports,
            };
            CheckStr("pluginlimits", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("plugin limits pure: " + n + " 项");
        return n;
    }
}
