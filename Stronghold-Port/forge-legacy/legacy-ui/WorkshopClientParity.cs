// Stronghold.Sim.Parity / WorkshopClientParity.cs
//
// shared/workshop.js 的 parseClientDecl（经 normalizePackManifest）对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopClient(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var cases = new List<object>();
        foreach (var c in spec.GetProperty("cases").EnumerateArray())
        {
            var client = FromJson(c.GetProperty("client"));
            cases.Add(KitShared.M("client", client, "out", WorkshopClient.ParseClientDecl(client)));
        }
        CheckStr("workshopclient.cases", Canon(cases), outs.GetProperty("cases").GetString());
        n++;

        Console.WriteLine("workshopClient 对拍 " + n + " 组");
        return n;
    }
}
