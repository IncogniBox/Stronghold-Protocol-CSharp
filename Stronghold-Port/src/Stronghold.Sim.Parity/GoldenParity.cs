// Stronghold.Sim.Parity / GoldenParity.cs
//
// tools/golden.mjs 的 `scenariosOf(family)`（第 677 批）：工坊试玩 golden:<family>:<id> 的场景生成。
// roster / bonds / standins 三族逐场景对拍（fields / diy 尚未移植）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareGolden(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        // golden 套件是 Forge 期产物（0.4 没有 tools/golden.mjs）：基线由外部 Forge 0.3.0 app 生成，
        // 数据必须冻结在 0.3.1 快照，否则 0.4 默认数据会让 roster 的随机抽取与 uniequip 分配整体漂移。
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;   // 服务端从不读的表现清单
            data[name] = Json.Parse(File.ReadAllText(file));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            string family = spec.GetProperty("family").GetString();
            string id = spec.GetProperty("id").GetString();
            var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
            if (sc == null)
            {
                Fail("golden." + family + "." + id + " missing");
                continue;
            }
            string got = Canon(sc), want = c.GetProperty("out").GetString();
            if (got != want)
            {
                int i = 0;
                int m = Math.Min(got.Length, want.Length);
                while (i < m && got[i] == want[i]) i++;
                int s = Math.Max(0, i - 200);
                Fail("golden." + family + "." + id + "\n  @" + i
                    + "\n  got=" + got.Substring(s, Math.Min(420, got.Length - s))
                    + "\n want=" + want.Substring(s, Math.Min(420, want.Length - s)));
            }
            n++;
        }
        Console.WriteLine("golden 场景: " + n + " 项");
        return n;
    }
}
