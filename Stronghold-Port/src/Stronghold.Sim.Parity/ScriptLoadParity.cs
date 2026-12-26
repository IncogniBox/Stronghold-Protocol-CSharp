// Stronghold.Sim.Parity / ScriptLoadParity.cs
//
// shared/plugins/scriptLoad.js 的纯逻辑面对拍：scriptExecution / browserScriptSources / scriptUrl / verifyScripts。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object Attempt(Func<object> fn)
    {
        try { return KitShared.M("ok", fn()); }
        catch (ScriptLoad.ScriptLoadError e) { return KitShared.M("err", e.Message); }
    }

    static int CompareScriptLoad(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        foreach (var c in spec.GetProperty("execution").EnumerateArray())
        {
            var scripts = (List<object>)FromJson(c.GetProperty("scripts"));
            CheckStr("scriptload.execution[" + c.GetProperty("name").GetString() + "]",
                Canon(Attempt(() => ScriptLoad.ScriptExecution(scripts))), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("browser").EnumerateArray())
        {
            var p = (Dictionary<string, object>)FromJson(c.GetProperty("p"));
            CheckStr("scriptload.browser[" + c.GetProperty("name").GetString() + "]",
                Canon(Attempt(() => ScriptLoad.BrowserScriptSources(p))), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("urls").EnumerateArray())
        {
            var got = ScriptLoad.ScriptUrl(FromJson(c.GetProperty("cs")), FromJson(c.GetProperty("id")),
                FromJson(c.GetProperty("rel")));
            CheckStr("scriptload.urls", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("verify").EnumerateArray())
        {
            var scripts = (List<object>)FromJson(c.GetProperty("scripts"));
            var input = (Dictionary<string, object>)FromJson(c.GetProperty("input"));
            CheckStr("scriptload.verify[" + c.GetProperty("name").GetString() + "]",
                Canon(Attempt(() => { ScriptLoad.VerifyScripts(scripts, input); return null; })),
                c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("script load pure: " + n + " 项");
        return n;
    }
}
