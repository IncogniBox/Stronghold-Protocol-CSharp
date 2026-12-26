// Stronghold.Sim.Parity / ModStoreParity.cs
//
// public/js/mods/store.js 的可移植那半对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareModStore(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var safe = new List<object>();
            foreach (var k in spec.GetProperty("keys").EnumerateArray()) safe.Add(UiModStore.SafeModKey(FromJson(k)));

            const string KEY_A = "mods/a/pack.json";
            const string KEY_B = "mods/a/b.txt";
            const string KEY_C = "mods/b/x";
            var s = new UiModStore.MemoryBackend();
            var log = new List<object>();
            log.Add(s.Has(KEY_A));
            s.Write(KEY_A, new byte[] { 1, 2, 3 });
            log.Add(s.Has(KEY_A));
            var r = s.Read(KEY_A);
            log.Add(r == null ? null : r.Select(b => (object)(double)b).ToList());
            if (r != null) r[0] = 9;
            var again = s.Read(KEY_A);
            log.Add(again == null ? null : again.Select(b => (object)(double)b).ToList());
            s.Write(KEY_B, "hello");
            s.Write(KEY_C, Array.Empty<byte>());
            log.Add(s.List());
            log.Add(s.List("mods/a/"));
            log.Add(s.Usage());
            s.Remove(KEY_A);
            log.Add(s.Has(KEY_A));
            log.Add(s.Read(KEY_A));
            log.Add(s.List());
            log.Add(s.Usage());
            log.Add(s.Name);

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["prefix"] = UiModStore.MOD_PREFIX, ["safe"] = safe, ["script"] = log,
            };
            CheckStr("modstore", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("modstore 对拍 " + n + " 项");
        return n;
    }
}
