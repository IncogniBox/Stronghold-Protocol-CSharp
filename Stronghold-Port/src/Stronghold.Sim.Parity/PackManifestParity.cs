// Stronghold.Sim.Parity / PackManifestParity.cs
//
// shared/plugins/manifest.js readPackManifest（manifest 1）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePackManifest(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var cases = c.GetProperty("spec").GetProperty("cases").EnumerateArray()
                .Select(x => (present: x[0].GetBoolean(), raw: FromJson(x[1]),
                    ctx: FromJson(x[2]) as Dictionary<string, object>)).ToList();
            var outs = cases.Select(x => (object)Manifests.ReadPackManifest(x.raw, x.present, x.ctx)).ToList();
            var root = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outs };
            CheckStr("packmanifest", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("pack manifest pure: " + n + " 项");
        return n;
    }
}
