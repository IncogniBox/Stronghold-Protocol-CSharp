// Stronghold.Sim.Parity / ValidateRefsParity.cs
//
// shared/plugins/validate.js 参考面的对拍：validateReferences。
// 原版表从 reference/app/data 读取；用例用「变异指令」在两侧构造同样的 data。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static readonly string[] VALIDATE_REF_TABLES =
    {
        "config", "chess", "bonds", "garrisons", "items", "bands", "effects", "choices", "enemies",
        "factions", "waves", "stages", "bosses", "tokens", "backups",
    };

    static Dictionary<string, object> LoadValidateRefTables(string root)
    {
        var dir = Path.Combine(root, "reference", "app", "data");
        var tables = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var name in VALIDATE_REF_TABLES)
            tables[name] = Json.Parse(File.ReadAllText(Path.Combine(dir, name + ".json")));
        return tables;
    }

    static void ApplyValidateMutation(Dictionary<string, object> root, JsonElement m)
    {
        var path = m.GetProperty("path").EnumerateArray().Select(FromJson).ToList();
        bool del = m.TryGetProperty("del", out var dv) && dv.GetBoolean();
        object cur = root;
        for (int i = 0; i < path.Count - 1; i++)
        {
            var key = DataUtils.JsString(path[i]);
            var d = (Dictionary<string, object>)cur;
            if (!(d.TryGetValue(key, out var next) && next is Dictionary<string, object>))
            {
                if (del) return;
                var made = new Dictionary<string, object>(StringComparer.Ordinal);
                d[key] = made;
                next = made;
            }
            cur = next;
        }
        var last = DataUtils.JsString(path[path.Count - 1]);
        var parent = (Dictionary<string, object>)cur;
        if (del) parent.Remove(last);
        else parent[last] = FromJson(m.GetProperty("value"));
    }

    static int CompareValidateRefs(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        var baseTables = LoadValidateRefTables(root);
        int n = 0;

        foreach (var c in spec.EnumerateArray())
        {
            var data = (Dictionary<string, object>)DataUtils.Clone(baseTables);
            foreach (var m in c.GetProperty("muts").EnumerateArray()) ApplyValidateMutation(data, m);
            var opts = c.GetProperty("opts");
            bool officialOwnedSkills = !opts.TryGetProperty("officialOwnedSkills", out var oos) || oos.GetBoolean();
            var got = Validate.ValidateReferences(data, officialOwnedSkills);
            CheckStr("validaterefs[" + c.GetProperty("name").GetString() + "]",
                Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("validate refs pure: " + n + " 项");
        return n;
    }
}
