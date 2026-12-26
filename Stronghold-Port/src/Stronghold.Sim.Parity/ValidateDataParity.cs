// Stronghold.Sim.Parity / ValidateDataParity.cs
//
// shared/plugins/validate.js 运行期面的对拍：checkData / validateData。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareValidateData(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        var baseTables = LoadValidateRefTables(root);
        int n = 0;

        foreach (var c in spec.EnumerateArray())
        {
            var data = (Dictionary<string, object>)DataUtils.Clone(baseTables);
            foreach (var m in c.GetProperty("muts").EnumerateArray()) ApplyValidateMutation(data, m);
            var opts = new ValidateOptions();
            if (c.GetProperty("vanilla").GetBoolean()) opts.vanilla = baseTables;
            var got = Validate.ValidateData(data, opts);
            CheckStr("validatedata[" + c.GetProperty("name").GetString() + "]",
                Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("validate data pure: " + n + " 项");
        return n;
    }
}
