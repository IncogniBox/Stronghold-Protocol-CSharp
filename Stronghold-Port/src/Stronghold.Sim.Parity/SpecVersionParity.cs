// Stronghold.Sim.Parity / SpecVersionParity.cs
//
// 上游 0.4 `server/sim/spec.js` 的 `createBattleFromSpec` 版本守卫对拍：
//   spec.version 未登记、或与载入数据不是同一版本 ⇒ 抛错；匹配时正常建场。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareSpecVersion(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = Load("chess.json"),
            ["enemies"] = Load("enemies.json"),
            ["tokens"] = Load("tokens.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["backups"] = Load("backups.json"),
            ["effects"] = Load("effects.json"),
            ["choices"] = Load("choices.json"),
            ["items"] = Load("items.json"),
            ["bonds"] = Load("bonds.json"),
            ["garrisons"] = Load("garrisons.json"),
            ["bands"] = Load("bands.json"),
            ["config"] = Load("config.json"),
        };
        var ds = new SimData.DataSource(data, null);
        string stageId = ((Dictionary<string, object>)data["stages"]).Keys
            .OrderBy(k => k, StringComparer.Ordinal).First();

        Dictionary<string, object> Run(string version)
        {
            var spec = KitShared.M("version", version, "kind", "normal", "seed", 1.0, "stageId", stageId,
                "players", new List<object>(), "spawns", new List<object>(), "routes", new List<object>(),
                "timeLimit", 45.0);
            try
            {
                var battle = Spec.CreateBattleFromSpec(spec, ds);
                return KitShared.M("ok", true, "stageId", battle.stageId);
            }
            catch (Exception e)
            {
                return KitShared.M("ok", false, "error", e.Message);
            }
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["unknown"] = Run("nope"),
            ["mismatch"] = Run("act1autochess"),
            ["match"] = Run("act2autochess"),
        };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("specversion." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("specversion." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("specversion 对拍 " + count + " 项");
    }
}
