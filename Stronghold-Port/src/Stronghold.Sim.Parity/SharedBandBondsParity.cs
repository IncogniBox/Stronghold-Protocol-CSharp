// Stronghold.Sim.Parity / SharedBandBondsParity.cs
//
// shared/bandBonds.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSharedBandBonds(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var bondMap = (Dictionary<string, object>)FromJson(spec.GetProperty("bondMap"));
            var bondList = FromJson(spec.GetProperty("bondList")) as List<object>;
            var pools = FromJson(spec.GetProperty("pools")) as Dictionary<string, object>;
            var bands = spec.GetProperty("bands").EnumerateArray().ToList();

            var map = bands.Select(b => (object)BandBonds.BandBondIds(
                b.ValueKind == JsonValueKind.Null ? null : FromJson(b) as Dictionary<string, object>, bondMap, pools)
                .Cast<object>().ToList()).ToList();
            var list = bands.Select(b => (object)BandBonds.BandBondIds(
                b.ValueKind == JsonValueKind.Null ? null : FromJson(b) as Dictionary<string, object>, bondList, pools)
                .Cast<object>().ToList()).ToList();
            var first = FromJson(bands[0]) as Dictionary<string, object>;

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["map"] = map, ["list"] = list,
                ["noBonds"] = BandBonds.BandBondIds(first, new Dictionary<string, object>()).Cast<object>().ToList(),
                ["emptyBonds"] = BandBonds.BandBondIds(first, new List<object>()).Cast<object>().ToList(),
                ["nullCtx"] = BandBonds.BandBondIds(first, null).Cast<object>().ToList(),
            };
            CheckStr("sharedbandbonds", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shared bandbonds pure: " + n + " 项");
        return n;
    }
}
