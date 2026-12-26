// Stronghold.Sim.Parity / VfxSkillAttackParity.cs
//
// public/js/render/skillAttack.js 的 skillAttackMode 对拍。
using System;
using System.Collections.Generic;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxSkillAttack(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
            var outs = new List<object>();
            foreach (var caseEl in spec.GetProperty("cases").EnumerateArray())
            {
                var o = new VfxSkillAttack.Opts
                {
                    info = caseEl.TryGetProperty("info", out var infoEl) && infoEl.ValueKind == JsonValueKind.Object
                        ? FromJson(infoEl) as Dictionary<string, object> : null,
                    rec = caseEl.TryGetProperty("rec", out var recEl) && recEl.ValueKind == JsonValueKind.Object
                        ? FromJson(recEl) as Dictionary<string, object> : null,
                };
                if (caseEl.TryGetProperty("skillIndex", out var siEl))
                {
                    if (siEl.ValueKind == JsonValueKind.Number) o.skillIndex = siEl.GetDouble();
                    else if (siEl.ValueKind == JsonValueKind.Null) o.skillIndex = null;
                }
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["label"] = caseEl.GetProperty("label").GetString(),
                    ["ret"] = VfxSkillAttack.SkillAttackMode(idx, o),
                });
            }
            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["outs"] = outs };
            CheckStr("vxsa modes", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx skill attack: " + n + " 项");
        return n;
    }
}
