// Stronghold.Sim.Parity / ModIdentityParity.cs
//
// shared/modIdentity.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSharedModIdentity(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var ids = spec.GetProperty("ids").EnumerateArray().Select(v => (object)ModIdentity.IsModId(FromJson(v))).ToList();
            var entries = spec.GetProperty("entries").EnumerateArray().Select(v => (object)ModIdentity.IsModEntry(FromJson(v))).ToList();
            var lists = spec.GetProperty("lists").EnumerateArray().Select(v => (object)ModIdentity.IsModList(FromJson(v))).ToList();
            var digestable = new List<object>();
            foreach (var v in new object[] { new string('a', 64), "x", 5.0, null })
                digestable.Add(ModIdentity.IsModDigest(v));

            var sha = spec.GetProperty("strings").EnumerateArray()
                .Select(v => (object)ModIdentity.Sha256Hex(v.GetString())).ToList();
            var canonical = spec.GetProperty("canon").EnumerateArray()
                .Select(v => (object)ModIdentity.CanonicalJson(FromJson(v))).ToList();
            var manifestDigest = spec.GetProperty("manifests").EnumerateArray()
                .Select(v => (object)ModIdentity.ModManifestDigest(FromJson(v))).ToList();
            var digest = spec.GetProperty("digests").EnumerateArray()
                .Select(v => (object)ModIdentity.ModDigest(FromJson(v))).ToList();
            var set = new List<object>
            {
                ModIdentity.ModSetOf(new List<object>()),
                ModIdentity.ModSetOf(new List<object> { FromJson(spec.GetProperty("entries")[0]) }),
                ModIdentity.ModSetOf(new List<object>
                {
                    FromJson(spec.GetProperty("entries")[1]), FromJson(spec.GetProperty("entries")[0]),
                }),
                ModIdentity.ModSetOf(new List<object>
                {
                    FromJson(spec.GetProperty("entries")[0]), null,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = "-bad", ["hash"] = new string('a', 64), ["layer"] = "A", ["combat"] = false,
                    },
                }),
            };
            var drift = spec.GetProperty("pins").EnumerateArray()
                .Select(p => (object)ModIdentity.ModSetDrift(
                    p[0].ValueKind == JsonValueKind.Null ? null : FromJson(p[0]) as Dictionary<string, object>,
                    FromJson(p[1]) as List<object>)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["limits"] = ModIdentity.MOD_LIMITS,
                ["layers"] = ModIdentity.MOD_LAYERS.Cast<object>().ToList(),
                ["ids"] = ids, ["entries"] = entries, ["lists"] = lists, ["digestable"] = digestable,
                ["sha"] = sha, ["canonical"] = canonical, ["manifestDigest"] = manifestDigest,
                ["digest"] = digest, ["set"] = set, ["drift"] = drift,
            };
            CheckStr("sharedmodidentity", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shared modidentity pure: " + n + " 项");
        return n;
    }
}
