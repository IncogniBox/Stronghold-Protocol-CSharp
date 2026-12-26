// Stronghold.Sim.Parity / IdentityParity.cs
//
// shared/plugins/identity.js（canonicalJson / simHashOf / 内容哈希）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareIdentity(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var canonSpec = spec.GetProperty("canon").EnumerateArray().Select(FromJson).ToList();
            var simSpec = spec.GetProperty("sim").EnumerateArray().Select(FromJson).ToList();
            var partsSpec = spec.GetProperty("parts").EnumerateArray()
                .Select(x => FromJson(x) as Dictionary<string, object>).ToList();

            object Attempt(Func<object> fn)
            {
                try { return KitShared.M("ok", fn()); }
                catch (Exception e) { return KitShared.M("error", e.Message); }
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["version"] = Identity.CONTENT_HASH_VERSION,
                ["urlDigits"] = Identity.CS_URL_DIGITS,
                ["shortDigits"] = Identity.CS_SHORT_DIGITS,
                ["isHash"] = new List<object> { new string('a', 64), new string('A', 64), new string('a', 63), null, 5.0 }
                    .Select(x => (object)Identity.IsContentHash(x)).ToList(),
                ["urlPart"] = new List<object> { new string('a', 64), "short", null }
                    .Select(x => (object)Identity.CsUrlPart(x)).ToList(),
                ["canon"] = canonSpec.Select(x => Attempt(() => (object)Identity.CanonicalJson(x))).ToList(),
                ["sim"] = simSpec.Select(x => Attempt(() => (object)Identity.SimHashOf(x))).ToList(),
                ["input"] = partsSpec.Select(p => (object)Identity.ContentHashInput(p)).ToList(),
                ["hash"] = partsSpec.Select(p => (object)Identity.ContentHashOf(p)).ToList(),
            };
            CheckStr("identity", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("identity pure: " + n + " 项");
        return n;
    }
}
