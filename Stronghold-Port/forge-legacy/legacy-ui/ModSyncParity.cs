// Stronghold.Sim.Parity / ModSyncParity.cs
//
// public/js/mods/sync.js 的纯判据对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareModSync(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var catalog = FromJson(spec.GetProperty("catalog"));

            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("files").EnumerateObject()) files[p.Name] = Convert.FromHexString(p.Value.GetString());

            Func<string[], string[], (Func<string, bool> has, Func<string, byte[]> read)> makeStore = (present, corrupt) =>
            {
                var have = new HashSet<string>(present, StringComparer.Ordinal);
                var bad = new HashSet<string>(corrupt, StringComparer.Ordinal);
                return (
                    k => have.Contains(k),
                    k => have.Contains(k) ? (bad.Contains(k) ? new byte[] { 9, 9, 9 } : files[k]) : null
                );
            };

            var urls = new List<object>();
            foreach (var u in spec.GetProperty("urls").EnumerateArray())
                urls.Add(UiModSync.FileUrl(u[0].GetString(), u[1].GetString()));

            var packs = (List<object>)((Dictionary<string, object>)catalog)["packs"];
            var filesOfPack = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["aaa"] = UiModSync.FilesOfPack(packs[0], "aaa"),
                ["none"] = UiModSync.FilesOfPack(null, "x"),
            };

            var cases = new List<object>();
            var storeCases = new List<(string[] present, string[] corrupt)>();
            foreach (var sc in spec.GetProperty("storeCases").EnumerateArray())
            {
                var present = new List<string>();
                foreach (var v in sc.GetProperty("present").EnumerateArray()) present.Add(v.GetString());
                var corrupt = new List<string>();
                foreach (var v in sc.GetProperty("corrupt").EnumerateArray()) corrupt.Add(v.GetString());
                storeCases.Add((present.ToArray(), corrupt.ToArray()));
                var (has, read) = makeStore(present.ToArray(), corrupt.ToArray());
                cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["missingAll"] = UiModSync.Missing(catalog, null, has),
                    ["missingAaa"] = UiModSync.Missing(catalog, new[] { "aaa" }, has),
                    ["missingBbb"] = UiModSync.Missing(catalog, new[] { "bbb" }, has),
                    ["hashAaa"] = UiModSync.LocalPackHash("aaa", read, catalog),
                    ["hashAaaVerify"] = UiModSync.LocalPackHash("aaa", read, catalog, true),
                    ["hashBbb"] = UiModSync.LocalPackHash("bbb", read, catalog),
                    ["hashUnknown"] = UiModSync.LocalPackHash("ccc", read, catalog),
                    ["hashNoCatalog"] = UiModSync.LocalPackHash("aaa", read, null),
                    ["setDigest"] = UiModSync.LocalSetDigest(FromJson(spec.GetProperty("entries")[0]), read, catalog),
                    ["setDigestBbb"] = UiModSync.LocalSetDigest(FromJson(spec.GetProperty("entries")[2]), read, catalog),
                });
            }

            var emptySet = new List<object>();
            var badEntry = new List<object>();
            foreach (var (present, corrupt) in storeCases)
            {
                var (_, read) = makeStore(present, corrupt);
                emptySet.Add(UiModSync.LocalSetDigest(new List<object>(), read, catalog));
                badEntry.Add(UiModSync.LocalSetDigest(FromJson(spec.GetProperty("entries")[5]), read, catalog));
            }

            var allFiles = new List<string>(files.Keys);
            var (_, allRead) = makeStore(allFiles.ToArray(), Array.Empty<string>());
            var digests = new List<object>
            {
                UiModSync.LocalSetDigest(FromJson(spec.GetProperty("entries")[0]), allRead, catalog),
                UiModSync.LocalSetDigest(FromJson(spec.GetProperty("entries")[1]), allRead, catalog),
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["urls"] = urls,
                ["filesOfPack"] = filesOfPack,
                ["cases"] = cases,
                ["emptySet"] = emptySet,
                ["badEntry"] = badEntry,
                ["digests"] = digests,
                ["missingNoCatalog"] = UiModSync.Missing(null, null, _ => false),
            };
            CheckStr("modsync", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("modsync 对拍 " + n + " 项");
        return n;
    }
}
