// Stronghold.Sim.Parity / AssetPathsParity.cs
//
// shared/assetPaths.js 与 shared/media.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSharedAssetPaths(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var split = spec.GetProperty("split").EnumerateArray()
                .Select(p => (object)AssetPaths.SplitHashedPath(FromJson(p))).ToList();
            var hashed = spec.GetProperty("hashed").EnumerateArray()
                .Select(p => (object)AssetPaths.HashedPath(FromJson(p[0]), FromJson(p[1]))).ToList();
            var unhashed = spec.GetProperty("unhashed").EnumerateArray()
                .Select(u => AssetPaths.UnhashedUrl(FromJson(u))).ToList();
            var traffic = spec.GetProperty("traffic").EnumerateArray()
                .Select(p => (object)AssetPaths.TrafficCategory(FromJson(p))).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hashHex"] = (double)AssetPaths.ASSET_HASH_HEX,
                ["roots"] = AssetPaths.HASHED_ROOTS.Cast<object>().ToList(),
                ["cats"] = AssetPaths.TRAFFIC_CATEGORIES.Cast<object>().ToList(),
                ["split"] = split, ["hashed"] = hashed, ["unhashed"] = unhashed, ["traffic"] = traffic,
                ["media"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["prefix"] = Media.MEDIA_PREFIX, ["exts"] = Media.AUDIO_EXTS.Cast<object>().ToList(),
                },
            };
            CheckStr("sharedassetpaths", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shared assetpaths pure: " + n + " 项");
        return n;
    }
}
