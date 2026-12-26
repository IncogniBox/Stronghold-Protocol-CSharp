// Stronghold.Sim.Parity / WorkshopParsersParity.cs
//
// shared/workshop.js 的形状解析器对拍（经 normalizePackManifest 取基线）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopParsers(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec").GetProperty("groups");
        var expected = check.GetProperty("expected");
        int n = 0;

        foreach (var group in spec.EnumerateObject())
        {
            var name = group.Name;
            var rows = group.Value.EnumerateArray().ToList();
            var exp = expected.GetProperty(name);
            for (int i = 0; i < rows.Count; i++)
            {
                var input = FromJson(rows[i].GetProperty("input"));
                object result = name switch
                {
                    "routes" => WorkshopParsers.ParseRoutesDecl(input),
                    "i18n" => WorkshopParsers.ParseI18nDecl(input),
                    "notices" => WorkshopParsers.ParseNoticesDecl(input),
                    "deps" => WorkshopParsers.ParseModRefsDecl(input, "dependencies"),
                    "conflicts" => WorkshopParsers.ParseModRefsDecl(input, "conflicts"),
                    "matchKinds" => WorkshopParsers.ParseMatchKindsDecl(input),
                    "forms" => WorkshopParsers.ParseFormsDecl(input),
                    "fx" => WorkshopParsers.ParseFxDecl(input),
                    "art" => WorkshopParsers.ParseArtDecl(input, true),
                    "callBudget" => CallBudgetDecl.ParseCallBudgetDecl(input),
                    "operators" => WorkshopParsers.ParseOperatorsDecl(input),
                    _ => throw new InvalidOperationException("unknown group " + name),
                };
                var row = KitShared.M("input", input, "out", result);
                var want = FromJson(exp[i]);
                if (Canon(row) != Canon(want))
                    Fail("workshopparsers." + name + "[" + i + "] got=" + Canon(row) + " want=" + Canon(want));
                n++;
            }
        }

        Console.WriteLine("workshopParsers 对拍 " + n + " 项");
        return n;
    }
}
