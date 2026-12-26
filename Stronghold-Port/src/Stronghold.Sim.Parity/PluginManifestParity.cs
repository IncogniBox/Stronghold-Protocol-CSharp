// Stronghold.Sim.Parity / PluginManifestParity.cs
//
// shared/plugins/manifest.js readPluginManifest（manifest 2）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePluginManifest(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var cases = c.GetProperty("spec").GetProperty("cases").EnumerateArray()
                .Select(x => (raw: FromJson(x[0]), ctx: FromJson(x[1]) as Dictionary<string, object>)).ToList();
            var outs = cases.Select(x => (object)Manifests.ReadPluginManifest(x.raw, x.ctx)).ToList();
            var root = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outs };
            string got = Canon(root);
            string want = c.GetProperty("out").GetString();
            if (got != want)
            {
                int i = 0;
                while (i < got.Length && i < want.Length && got[i] == want[i]) i++;
                int from = Math.Max(0, i - 160);
                Fail("pluginmanifest\n  @" + i
                    + "\n  got=" + got.Substring(from, Math.Min(400, got.Length - from))
                    + "\n want=" + want.Substring(from, Math.Min(400, want.Length - from)));
            }
            n++;
        }
        Console.WriteLine("plugin manifest pure: " + n + " 项");
        return n;
    }
}
