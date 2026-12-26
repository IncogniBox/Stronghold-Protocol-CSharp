// Stronghold.Sim.Parity / SandboxParity.cs
//
// shared/plugins/sandbox.js 的纯逻辑面对拍：SANDBOX_LIMITS / localPath / resolveSandboxImport。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object SandboxAttempt(Func<object> fn)
    {
        try { return KitShared.M("ok", fn()); }
        catch (Sandbox.SandboxError e) { return KitShared.M("err", e.Message, "code", e.Code); }
    }

    static int CompareSandbox(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        CheckStr("sandbox.constants", Canon(Sandbox.SANDBOX_LIMITS), spec.GetProperty("constants").GetString());
        n++;
        foreach (var c in spec.GetProperty("resolves").EnumerateArray())
        {
            var got = SandboxAttempt(() => Sandbox.ResolveSandboxImport(
                FromJson(c.GetProperty("specifier")), FromJson(c.GetProperty("referrer"))));
            CheckStr("sandbox.resolve", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("sandbox pure: " + n + " 项");
        return n;
    }
}
