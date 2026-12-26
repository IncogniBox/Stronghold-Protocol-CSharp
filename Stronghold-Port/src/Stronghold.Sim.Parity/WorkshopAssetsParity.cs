// Stronghold.Sim.Parity / WorkshopAssetsParity.cs
//
// server/workshop.js 的资源声明校验：assetsIssues / assetsMirrorIssues。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopAssets(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var defaultFiles = spec.GetProperty("files");

            object got;
            if (name == "workshopassets")
            {
                var outs = new List<object>();
                foreach (var cs in spec.GetProperty("assets").EnumerateArray())
                {
                    var pack = FromJson(cs.GetProperty("pack")) as Dictionary<string, object>
                               ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    string dir = cs.GetProperty("packDir").GetString();
                    var fs = new FakeAssetsFs(cs.TryGetProperty("files", out var fl) ? fl : defaultFiles);
                    var res = WorkshopAssets.AssetsIssues(pack, dir, fs);
                    outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["issues"] = res.Issues,
                        ["digest"] = res.Digest,
                        ["containerAbs"] = res.ContainerAbs,
                        ["manifestAbs"] = res.ManifestAbs,
                    });
                }
                got = outs;
            }
            else if (name == "workshopmirrors")
            {
                var outs = new List<object>();
                foreach (var cs in spec.GetProperty("mirrors").EnumerateArray())
                {
                    var pack = FromJson(cs.GetProperty("pack")) as Dictionary<string, object>
                               ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var digest = FromJson(cs.GetProperty("digest")) as string;
                    outs.Add(WorkshopAssets.AssetsMirrorIssues(pack, digest));
                }
                got = outs;
            }
            else { Fail("workshopassets: unknown check " + name); got = null; }

            CheckStr(name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshopassets 对拍 " + n + " 项");
        return n;
    }

    sealed class FakeAssetsFs : IWorkshopAssetsFs
    {
        readonly JsonElement _files;
        public FakeAssetsFs(JsonElement files) { _files = files; }

        bool TryGet(string abs, out JsonElement file)
        {
            file = default;
            if (!_files.TryGetProperty(abs, out var f)) return false;
            file = f;
            return true;
        }

        public bool IsFile(string abs)
            => TryGet(abs, out var f) && f.TryGetProperty("isFile", out var v) && v.ValueKind == JsonValueKind.True;

        public string ReadText(string abs)
            => TryGet(abs, out var f) && f.TryGetProperty("text", out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() : null;

        public string HashFile(string abs)
        {
            if (!TryGet(abs, out var f)) throw new Exception("ENOENT");
            if (f.TryGetProperty("hashThrows", out var t) && t.ValueKind == JsonValueKind.String)
                throw new Exception(t.GetString());
            if (f.TryGetProperty("hash", out var h) && h.ValueKind == JsonValueKind.String) return h.GetString();
            throw new Exception("ENOENT");
        }

        /// <summary>`readdirSync(dir)`：从文件表里推导出**直接子项**的名字。</summary>
        public List<string> ListDirectory(string abs)
        {
            var names = new List<string>();
            string prefix = abs.EndsWith("/", StringComparison.Ordinal) ? abs : abs + "/";
            foreach (var prop in _files.EnumerateObject())
            {
                if (!prop.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string rest = prop.Name.Substring(prefix.Length);
                int slash = rest.IndexOf('/');
                string name = slash >= 0 ? rest.Substring(0, slash) : rest;
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
            return names;
        }

        public bool IsDirectory(string abs)
        {
            string prefix = abs.EndsWith("/", StringComparison.Ordinal) ? abs : abs + "/";
            foreach (var prop in _files.EnumerateObject())
                if (prop.Name.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
