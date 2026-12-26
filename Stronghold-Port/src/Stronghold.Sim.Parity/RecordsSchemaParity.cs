// Stronghold.Sim.Parity / RecordsSchemaParity.cs
//
// shared/plugins/recordsSchema.js 的对拍：四个 schema 常量。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareRecordsSchema(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["art"] = RecordsSchema.OPERATOR_ART_SCHEMA,
                ["origin"] = RecordsSchema.OPERATOR_ORIGIN_SCHEMA,
                ["record"] = RecordsSchema.RECORD_SCHEMA,
                ["records"] = RecordsSchema.RECORDS_SCHEMA,
            };
            CheckStr("recordsSchema", Canon(root), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("records schema pure: " + n + " 项");
        return n;
    }
}
