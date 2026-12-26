// Stronghold.Sim.Parity / ScriptCheckParity.cs
//
// shared/plugins/scriptCheck.js 的对拍：scriptTokens / checkScript / linkScript。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareScriptCheck(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var sources = spec.GetProperty("sources").EnumerateArray().Select(x => x.GetString()).ToList();
            var checks = spec.GetProperty("checks").EnumerateArray().Select(x => x.GetString()).ToList();
            var links = spec.GetProperty("links").EnumerateArray()
                .Select(x => (src: x[0].GetString(), url: x[1].GetString())).ToList();
            static object Tok(ScriptToken t) => KitShared.M("value", t.value, "start", (double)t.start,
                "end", (double)t.end, "string", t.isString);
            var linkOut = links.Select(x =>
            {
                try { return (object)KitShared.M("ok", ScriptCheck.LinkScript(x.src, x.url)); }
                catch (ScriptCheckError e) { return KitShared.M("err", e.code, "message", e.Message); }
            }).ToList();
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tokens"] = sources.Select(s => (object)ScriptCheck.ScriptTokens(s).Select(Tok).ToList()).ToList(),
                ["checks"] = checks.Select(s => (object)ScriptCheck.CheckScript(s)).ToList(),
                ["links"] = linkOut,
            };
            CheckStr("scriptcheck", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("script check pure: " + n + " 项");
        return n;
    }
}
