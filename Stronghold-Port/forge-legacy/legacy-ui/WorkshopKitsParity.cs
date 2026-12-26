// Stronghold.Sim.Parity / WorkshopKitsParity.cs
//
// server/workshop.js `loadWorkshopKits` 的桩前判据（发现 / 空间 / 撞车 / 目标 / import 白名单 / 预算）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopKits(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var tree = spec.GetProperty("tree");
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var loaded = FromJson(cs.GetProperty("loaded")) as Dictionary<string, object>
                             ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var known = cs.TryGetProperty("known", out var kv) ? ToSet(kv) : null;
                var knownToken = cs.TryGetProperty("knownToken", out var tv) ? ToSet(tv) : null;
                var sources = cs.TryGetProperty("sources", out var sv) ? sv : default;

                var fs = new KitFs(tree, sources);
                var res = WorkshopKits.PlanKits(loaded, "/w", fs, known, knownToken);

                var accepted = new List<object>();
                foreach (var k in res.Accepted)
                    accepted.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = k.Id, ["pack"] = k.Pack, ["name"] = k.Name,
                        ["space"] = k.Space, ["budget"] = k.Budget,
                    });

                var owners = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv2 in res.Owners) owners[kv2.Key] = kv2.Value;
                var tokenOwners = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv2 in res.TokenOwners) tokenOwners[kv2.Key] = kv2.Value;
                var budgets = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv2 in res.Budgets) budgets[kv2.Key] = kv2.Value;

                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["accepted"] = accepted,
                    ["errors"] = res.Errors,
                    ["owners"] = owners,
                    ["tokenOwners"] = tokenOwners,
                    ["budgets"] = budgets,
                });
            }
            CheckStr("workshopkits", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshopkits 对拍 " + n + " 项");
        return n;
    }

    static HashSet<string> ToSet(JsonElement arr)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in arr.EnumerateArray()) if (e.ValueKind == JsonValueKind.String) set.Add(e.GetString());
        return set;
    }

    /// <summary>目录树 + 每个 kit 的源码（没给就是一句最简 default export）。</summary>
    sealed class KitFs : IWorkshopAssetsFs
    {
        readonly JsonElement _tree;
        readonly JsonElement _sources;
        public KitFs(JsonElement tree, JsonElement sources) { _tree = tree; _sources = sources; }

        public List<string> ListDirectory(string abs)
        {
            var names = new List<string>();
            if (_tree.ValueKind == JsonValueKind.Object && _tree.TryGetProperty(abs, out var entries))
                foreach (var e in entries.EnumerateArray()) names.Add(e.GetProperty("name").GetString());
            return names;
        }

        bool Find(string abs, out bool isDir)
        {
            isDir = false;
            if (_tree.ValueKind != JsonValueKind.Object) return false;
            foreach (var prop in _tree.EnumerateObject())
            {
                foreach (var e in prop.Value.EnumerateArray())
                {
                    if (prop.Name + "/" + e.GetProperty("name").GetString() != abs) continue;
                    isDir = e.GetProperty("kind").GetString() == "d";
                    return true;
                }
            }
            return false;
        }

        public bool IsFile(string abs) => Find(abs, out var d) && !d;

        public bool IsDirectory(string abs)
        {
            if (_tree.ValueKind == JsonValueKind.Object && _tree.TryGetProperty(abs, out _)) return true;
            return Find(abs, out var d) && d;
        }

        public string ReadText(string abs)
        {
            if (_sources.ValueKind == JsonValueKind.Object && _sources.TryGetProperty(abs, out var s)
                && s.ValueKind == JsonValueKind.String) return s.GetString();
            return "export default () => ({});";
        }

        public string HashFile(string abs) => throw new Exception("ENOENT");
    }
}
