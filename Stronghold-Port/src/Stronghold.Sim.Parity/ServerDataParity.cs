// Stronghold.Sim.Parity / ServerDataParity.cs
//
// server/data.js 的索引读取面：lookup / getConfig / getMode 与三张表。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareServerData(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var data = BuildServerData();

            var lookupOut = new List<object>();
            foreach (var cs in spec.GetProperty("lookups").EnumerateArray())
            {
                string file = cs.GetProperty("file").GetString();
                object id = FromJson(cs.GetProperty("id"));
                Dictionary<string, object> use = data;
                if (cs.TryGetProperty("dataOverride", out var ov))
                    use = FromJson(ov) as Dictionary<string, object>;
                lookupOut.Add(ServerData.Lookup(use, file, id));
            }

            var modeOut = new List<object>();
            foreach (var cs in spec.GetProperty("modes").EnumerateArray())
                modeOut.Add(ServerData.GetMode(FromJson(cs.GetProperty("id")), data));

            var tables = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dataFiles"] = ToObjList(ServerData.DATA_FILES),
                ["unloaded"] = ToObjList(ServerData.UNLOADED_DATA),
                ["indexed"] = FlipKeys(ServerData.INDEXED_FILES),
                ["config"] = ServerData.GetConfig(data),
                ["configMissing"] = ServerData.GetConfig(new Dictionary<string, object>(StringComparer.Ordinal)),
            };

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["lookup"] = lookupOut, ["mode"] = modeOut, ["tables"] = tables,
            };
            CheckStr("serverdata", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("serverdata 对拍 " + n + " 项");
        return n;
    }

    static List<object> ToObjList(List<string> list)
    {
        var outp = new List<object>();
        foreach (var s in list) outp.Add(s);
        return outp;
    }

    /// <summary>JS 的 `INDEXED_FILES` 是 `{ file: getterName }`；C# 的字典同形。</summary>
    static Dictionary<string, object> FlipKeys(Dictionary<string, string> map)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in map) outp[kv.Key] = kv.Value;
        return outp;
    }

    static Dictionary<string, object> BuildServerData()
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["a"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "a" },
            },
            ["bonds"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["b"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "b" },
                ["bad"] = 5.0,
                ["nil"] = null,
                ["arr"] = new List<object> { 1.0, 2.0 },
            },
            ["config"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["modes"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["mode_multi_hard"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = "mode_multi_hard" },
                },
            },
            ["enemies"] = new Dictionary<string, object>(StringComparer.Ordinal),
        };
}
