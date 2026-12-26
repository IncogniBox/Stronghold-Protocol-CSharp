// Stronghold.Sim.Parity / WorkshopServerParity.cs
//
// shared/workshop.js 的 parseServerDecl（经 normalizePackManifest）对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopServer(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var expected = check.GetProperty("expected");
        int n = 0;

        var cases = new List<object>();
        int i = 0;
        foreach (var c in spec.GetProperty("cases").EnumerateArray())
        {
            var server = FromJson(c.GetProperty("server"));
            var row = KitShared.M("server", server, "out", WorkshopServer.ParseServerDecl(server));
            var want = FromJson(expected[i]);
            if (Canon(row) != Canon(want))
                Fail("workshopserver.cases[" + i + "] got=" + Canon(row) + " want=" + Canon(want));
            cases.Add(row);
            i++;
        }
        n++;

        Console.WriteLine("workshopServer 对拍 " + n + " 组");
        return n;
    }
}
