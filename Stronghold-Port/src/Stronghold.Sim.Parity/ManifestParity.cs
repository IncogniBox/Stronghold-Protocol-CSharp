// Stronghold.Sim.Parity / ManifestParity.cs
//
// shared/plugins/manifest.js 基础面（常量 / id / 路径 / 版本范围 / 文件规则 / JSON 限制）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareManifest(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var packIds = spec.GetProperty("packIds").EnumerateArray().Select(FromJson).ToList();
            var pluginIds = spec.GetProperty("pluginIds").EnumerateArray().Select(FromJson).ToList();
            var paths = spec.GetProperty("paths").EnumerateArray().Select(FromJson).ToList();
            var exts = spec.GetProperty("exts").EnumerateArray().Select(FromJson).ToList();
            var semvers = spec.GetProperty("semvers").EnumerateArray().Select(FromJson).ToList();
            var ranges = spec.GetProperty("ranges").EnumerateArray().Select(FromJson).ToList();
            var matches = spec.GetProperty("matches").EnumerateArray().ToList();
            var declared = spec.GetProperty("declared").EnumerateArray().Select(FromJson).ToList();
            var fileManifests = spec.GetProperty("fileManifests").EnumerateArray()
                .Select(x => FromJson(x) as Dictionary<string, object>).ToList();
            var fileLists = spec.GetProperty("fileLists").EnumerateArray().Select(FromJson).ToList();
            var jsons = spec.GetProperty("jsons").EnumerateArray().Select(FromJson).ToList();

            var files = new List<object>();
            foreach (var pair in new[] { (0, 0), (0, 1), (0, 2), (0, 3), (0, 4), (1, 5), (2, 6), (0, 7), (2, 1) })
                files.Add(Manifests.CheckPluginFiles(fileManifests[pair.Item1], fileLists[pair.Item2] as List<object>));

            var constants = KitShared.M(
                "manifestFile", Manifests.PLUGIN_MANIFEST, "packManifest", Manifests.PACK_MANIFEST,
                "indexVersion", Manifests.PLUGIN_INDEX_VERSION, "url", Manifests.PLUGINS_URL,
                "limits", Manifests.PLUGIN_LIMITS, "image", Manifests.PLUGIN_IMAGE_EXTS,
                "audio", Manifests.PLUGIN_AUDIO_EXTS, "assetExt", Manifests.ASSET_EXT,
                "classes", Manifests.PLUGIN_CLASSES, "packTypes", Manifests.PACK_TYPES,
                "permissions", Manifests.PERMISSIONS, "fields", Manifests.MANIFEST_FIELDS,
                "slots", Manifests.UI_SLOT_IDS);

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["constants"] = constants,
                ["isPackId"] = packIds.Select(x => (object)Manifests.IsPackId(x)).ToList(),
                ["isPluginId"] = pluginIds.Select(x => (object)Manifests.IsPluginId(x)).ToList(),
                ["isPackPath"] = paths.Select(x => (object)Manifests.IsPackPath(x)).ToList(),
                ["ext"] = exts.Select(x => (object)Manifests.ExtOf(x)).ToList(),
                ["semver"] = semvers.Select(x => (object)Manifests.IsSemver(x)).ToList(),
                ["isRange"] = ranges.Select(x => (object)Manifests.IsVersionRange(x)).ToList(),
                ["matches"] = matches.Select(x => (object)Manifests.AppVersionMatches(FromJson(x[0]), FromJson(x[1]))).ToList(),
                ["matchesDefault"] = new List<object> { ">=0.3.0", ">=0.4.0", "*", "" }
                    .Select(r => (object)Manifests.AppVersionMatches(r)).ToList(),
                ["declared"] = declared.Select(x => (object)Manifests.DeclaredPaths(x as Dictionary<string, object>)).ToList(),
                ["files"] = files,
                ["limitsJson"] = jsons.Select(x => (object)Manifests.CheckJsonLimits(x)).ToList(),
                ["limitsSafe"] = jsons.Select(x => (object)Manifests.CheckJsonLimits(x, "safe")).ToList(),
                ["status"] = new List<object> { "lang", "cosmetic", "content", "script", "ui", "trusted", "nope", null }
                    .Select(x => (object)Manifests.ClassStatus(x as string)).ToList(),
            };
            CheckStr("manifest", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("manifest base pure: " + n + " 项");
        return n;
    }
}
