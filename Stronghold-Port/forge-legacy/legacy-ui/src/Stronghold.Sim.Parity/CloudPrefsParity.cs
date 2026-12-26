// Stronghold.Sim.Parity / CloudPrefsParity.cs
//
// public/js/ui/cloudPrefs.js 的 `readCloudPrefs` / `applyCloudPrefs` 对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object BuildPatch(object v)
    {
        if (v is List<object> list) return list.Select(BuildPatch).ToList();
        if (v is Dictionary<string, object> d)
        {
            if (d.TryGetValue("$nan", out var nan) && Json.Truthy(nan)) return double.NaN;
            if (d.TryGetValue("$inf", out var inf) && inf is double i1 && i1 == 1) return double.PositiveInfinity;
            if (d.TryGetValue("$ninf", out var ninf) && ninf is double i2 && i2 == 1) return double.NegativeInfinity;
            if (d.TryGetValue("$deep", out var deep) && deep is double dn)
            {
                object x = 0.0;
                for (int i = 0; i < (int)dn; i++) x = KitShared.M("a", x);
                return x;
            }
            if (d.TryGetValue("$str", out var str) && str is double sn) return new string('x', (int)sn);
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in d) o[kv.Key] = BuildPatch(kv.Value);
            return o;
        }
        return v;
    }

    static int CompareCloudPrefs(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var expected = check.GetProperty("expected");
        int n = 0;

        var constants = KitShared.M(
            "CLOUD_PREF_KEYS", CloudPrefs.CLOUD_PREF_KEYS,
            "CLOUD_PATCH_MAX_BYTES", (double)CloudPrefs.CLOUD_PATCH_MAX_BYTES,
            "CLOUD_PATCH_MAX_DEPTH", (double)CloudPrefs.CLOUD_PATCH_MAX_DEPTH,
            "CLOUD_BAD_KEYS", CloudPrefs.CLOUD_BAD_KEYS,
            "CLIENT_CLOUD_UNKNOWN_CATEGORY", CloudPrefs.CLIENT_CLOUD_UNKNOWN_CATEGORY,
            "CLIENT_CLOUD_BAD_KEY", CloudPrefs.CLIENT_CLOUD_BAD_KEY,
            "CLIENT_CLOUD_BAD_VALUE", CloudPrefs.CLIENT_CLOUD_BAD_VALUE);
        CheckStr("cloudprefs.constants", Canon(constants), Canon(FromJson(spec.GetProperty("constants"))));
        n++;

        int i = 0;
        foreach (var c in spec.GetProperty("reads").EnumerateArray())
        {
            var table = FromJson(c.GetProperty("table")) as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var throwing = FromJson(c.GetProperty("throwing")) as List<object> ?? new List<object>();
            var got = CloudPrefs.ReadCloudPrefs((k, fb) =>
            {
                if (throwing.Any(x => Equals(x, k))) throw new Exception("boom " + k);
                return table.TryGetValue(k, out var v) ? v : RecordDiff.Undefined;
            });
            var want = FromJson(expected.GetProperty("reads")[i]);
            if (Canon(got) != Canon(want))
                Fail("cloudprefs.reads[" + i + "] got=" + Canon(got) + " want=" + Canon(want));
            i++;
            n++;
        }

        i = 0;
        foreach (var c in spec.GetProperty("applies").EnumerateArray())
        {
            var patch = BuildPatch(FromJson(c.GetProperty("patch")));
            var saveThrows = c.GetProperty("saveThrows").GetString();
            bool reloadThrows = c.GetProperty("reloadThrows").GetBoolean();
            var calls = new List<object>();
            var refusals = new List<object>();
            int reloads = 0;
            var outp = CloudPrefs.ApplyCloudPrefs(patch,
                (k, v) =>
                {
                    if (saveThrows == k) throw new Exception("save failed " + k);
                    calls.Add(KitShared.M("key", k, "value", v));
                    return true;
                },
                () =>
                {
                    reloads++;
                    if (reloadThrows) throw new Exception("reload failed");
                },
                (code, detail) => refusals.Add(KitShared.M("code", code, "detail", detail)));
            var row = KitShared.M("saveThrows", saveThrows, "reloadThrows", reloadThrows,
                "out", outp, "calls", calls, "refusals", refusals, "reloads", (double)reloads);
            var want = FromJson(expected.GetProperty("applies")[i]);
            if (Canon(row) != Canon(want))
                Fail("cloudprefs.applies[" + i + "] got=" + Canon(row) + " want=" + Canon(want));
            i++;
            n++;
        }

        Console.WriteLine("cloudPrefs 对拍 " + n + " 组");
        return n;
    }
}
