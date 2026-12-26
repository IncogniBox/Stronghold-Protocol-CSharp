// Stronghold.Sim.Parity / RenderInfoParity.cs
//
// public/js/render/app/info.js 的对拍：`renderInfo` 清洗 + `showsDeathFx` 死亡粒子门。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareRenderInfo(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var infos = new List<object>();
            foreach (var cs in spec.GetProperty("infos").EnumerateArray())
            {
                var u = cs.GetProperty("u").ValueKind == JsonValueKind.Null
                    ? null : FromJson(cs.GetProperty("u")) as Dictionary<string, object>;
                infos.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(),
                    ["got"] = RenderInfo.Render(u),
                });
            }

            var deaths = new List<object>();
            foreach (var cs in spec.GetProperty("deaths").EnumerateArray())
            {
                var info = cs.GetProperty("info").ValueKind == JsonValueKind.Null
                    ? null : FromJson(cs.GetProperty("info")) as Dictionary<string, object>;
                object reason = cs.TryGetProperty("reason", out var r) ? FromJson(r) : null;
                deaths.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(),
                    ["got"] = RenderInfo.ShowsDeathFx(info, cs.GetProperty("consumed").GetBoolean(), reason),
                });
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["infos"] = infos, ["deaths"] = deaths,
            };
            CheckStr("renderinfo", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("renderinfo 对拍 " + n + " 项");
        return n;
    }
}
