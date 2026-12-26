// Stronghold.Sim.Parity / WorkshopIdentityParity.cs
//
// server/workshop.js `identifyPack` + server/packFiles.js `listPackFiles` 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopIdentity(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var defaultTree = spec.GetProperty("tree");
            string dir = spec.GetProperty("dir").GetString();
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var pack = FromJson(cs.GetProperty("pack")) as Dictionary<string, object>
                           ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var files = cs.TryGetProperty("files", out var fl) ? FromJson(fl) as Dictionary<string, object> : null;
                string assetsDigest = cs.TryGetProperty("assetsDigest", out var ad) && ad.ValueKind == JsonValueKind.String
                    ? ad.GetString() : null;
                var fs = new TreeFs(cs.TryGetProperty("tree", out var tr) ? tr : defaultTree);

                var res = WorkshopIdentity.IdentifyPack(dir, pack, files, fs, assetsDigest);
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hash"] = res.Hash,
                    ["manifest"] = res.Manifest,
                    ["layer"] = res.Layer,
                    ["combat"] = res.Combat,
                    ["api"] = res.Api,
                    ["game"] = res.Game,
                });
            }

            CheckStr("workshopidentity", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshopidentity 对拍 " + n + " 项");
        return n;
    }

    /// <summary>目录树形式的假文件系统：`{ dir: [{name, kind}] }`，文件内容是 `"bytes:" + abs`。</summary>
    sealed class TreeFs : IWorkshopAssetsFs
    {
        readonly Dictionary<string, List<KeyValuePair<string, bool>>> _tree =
            new Dictionary<string, List<KeyValuePair<string, bool>>>(StringComparer.Ordinal);

        public TreeFs(JsonElement tree)
        {
            foreach (var prop in tree.EnumerateObject())
            {
                var entries = new List<KeyValuePair<string, bool>>();
                foreach (var e in prop.Value.EnumerateArray())
                    entries.Add(new KeyValuePair<string, bool>(
                        e.GetProperty("name").GetString(), e.GetProperty("kind").GetString() == "d"));
                _tree[prop.Name] = entries;
            }
        }

        public List<string> ListDirectory(string abs)
        {
            var names = new List<string>();
            if (_tree.TryGetValue(abs, out var entries))
                foreach (var e in entries) names.Add(e.Key);
            return names;
        }

        bool Find(string abs, out bool isDir)
        {
            isDir = false;
            int slash = abs.LastIndexOf('/');
            if (slash < 0) return false;
            string dir = abs.Substring(0, slash);
            string name = abs.Substring(slash + 1);
            if (!_tree.TryGetValue(dir, out var entries)) return false;
            foreach (var e in entries)
                if (e.Key == name) { isDir = e.Value; return true; }
            return false;
        }

        public bool IsFile(string abs) => Find(abs, out var d) && !d;

        public bool IsDirectory(string abs) => Find(abs, out var d) && d;

        public string ReadText(string abs) => null;

        public string HashFile(string abs)
        {
            if (!IsFile(abs)) throw new Exception("ENOENT");
            return ModIdentity.Sha256Hex("bytes:" + abs);
        }
    }
}
