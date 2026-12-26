// Stronghold.Sim.Parity / VfxSkillResolveParity.cs
//
// public/js/render/vfx/skills.js 解析切片：unitKeyOf / skillIdsOf / skillRecordOf / tokenSkillRecord / resolveSkill。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxSkillResolve(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object outp = null;
            switch (name)
            {
                case "vxsr.unitKey": {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var keys = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        keys.Add(VfxSkills.UnitKeyOf(idx, FromJson(cs.GetProperty("cands"))));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["keys"] = keys };
                    break;
                }
                case "vxsr.ids": {
                    var ids = new List<object>();
                    foreach (var r in spec.GetProperty("recs").EnumerateArray())
                        ids.Add(new List<object>(VfxSkills.SkillIdsOf(FromJson(r) as Dictionary<string, object>).Select(x => (object)x)));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["ids"] = ids };
                    break;
                }
                case "vxsr.records": {
                    var recs = new List<object>();
                    var toks = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var rec = FromJson(cs.GetProperty("rec")) as Dictionary<string, object>;
                        double? index = cs.TryGetProperty("index", out var ix) ? ix.GetDouble() : (double?)null;
                        recs.Add(VfxSkills.SkillRecordOf(rec, index));
                        toks.Add(VfxSkills.TokenSkillRecord(rec, index));
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["records"] = recs, ["tokens"] = toks.Take(3).ToList(),
                    };
                    break;
                }
                case "vxsr.resolve": {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var resolves = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var o = new VfxSkills.ResolveOpts
                        {
                            info = FromJson(cs.GetProperty("info")) as Dictionary<string, object>,
                            rec = FromJson(cs.GetProperty("rec")) as Dictionary<string, object>,
                        };
                        if (cs.TryGetProperty("unitKey", out var uk) && uk.ValueKind == JsonValueKind.String) o.unitKey = uk.GetString();
                        if (cs.TryGetProperty("skillIndex", out var si) && si.ValueKind == JsonValueKind.Number) o.skillIndex = si.GetDouble();
                        resolves.Add(VfxSkills.ResolveSkill(idx, o));
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["resolves"] = resolves };
                    break;
                }
                default:
                    Fail("vxsr: 未知场景 " + name);
                    continue;
            }
            CheckStr("vxsr " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx skill resolve: " + n + " 项");
        return n;
    }
}
