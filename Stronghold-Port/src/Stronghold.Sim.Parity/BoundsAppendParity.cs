// Stronghold.Sim.Parity / BoundsAppendParity.cs
//
// shared/plugins/officialBounds.js 写入面的对拍：appendOfficialBounds / officialBbRange。
// 原版表从 reference/app/data 读取；用例用「变异指令」在两侧构造同样的 data。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static readonly string[] BOUND_APPEND_TABLES =
    {
        "chess", "backups", "enemies", "bands", "bonds", "effects", "items", "waves", "choices", "garrisons", "tokens",
        "factions", "config",
    };

    static Dictionary<string, object> LoadBoundsAppendTables(string root)
    {
        var dir = Path.Combine(root, "reference", "app", "data");
        var tables = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var name in BOUND_APPEND_TABLES)
            tables[name] = Json.Parse(File.ReadAllText(Path.Combine(dir, name + ".json")));
        return tables;
    }

    static void SetBoundPath(Dictionary<string, object> root, List<object> path, object value)
    {
        object cur = root;
        for (int i = 0; i < path.Count - 1; i++)
        {
            var key = DataUtils.JsString(path[i]);
            var d = (Dictionary<string, object>)cur;
            if (!(d.TryGetValue(key, out var next) && next is Dictionary<string, object>))
            {
                var made = new Dictionary<string, object>(StringComparer.Ordinal);
                d[key] = made;
                next = made;
            }
            cur = next;
        }
        ((Dictionary<string, object>)cur)[DataUtils.JsString(path[path.Count - 1])] = value;
    }

    static int CompareBoundsAppend(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        var vanilla = LoadBoundsAppendTables(root);
        int n = 0;

        foreach (var c in spec.GetProperty("cases").EnumerateArray())
        {
            var drop = c.GetProperty("drop").GetBoolean();
            var data = drop
                ? new Dictionary<string, object>(StringComparer.Ordinal)
                : (Dictionary<string, object>)DataUtils.Clone(vanilla);
            foreach (var m in c.GetProperty("muts").EnumerateArray())
            {
                var p = m.GetProperty("path").EnumerateArray().Select(FromJson).ToList();
                SetBoundPath(data, p, FromJson(m.GetProperty("value")));
            }
            var bad = new List<object>();
            OfficialBounds.AppendOfficialBounds(data, vanilla,
                (p, message, code) => bad.Add(KitShared.L(p, message, code)));
            CheckStr("boundsappend[" + c.GetProperty("name").GetString() + "]",
                Canon(bad), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("ranges").EnumerateArray())
        {
            var got = OfficialBounds.OfficialBbRange(FromJson(c.GetProperty("key")));
            CheckStr("boundsappend.range", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("official bounds append: " + n + " 项");
        return n;
    }
}
