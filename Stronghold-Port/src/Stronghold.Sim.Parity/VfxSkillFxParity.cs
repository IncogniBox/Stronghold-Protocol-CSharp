// Stronghold.Sim.Parity / VfxSkillFxParity.cs
//
// public/js/render/vfx/skillfx.js 纯函数切片：常量 / formMode / uniq / later / fitsAttack / pickGroup / castPhase。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxSkillFx(string path)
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
                case "vxsf.consts":
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["cast"] = VfxSkillFx.SKILL_CAST_S,
                        ["cover"] = VfxSkillFx.COVER_AFTER_S,
                        ["aura"] = VfxSkillFx.AURA_HOLD_S,
                        ["flash"] = VfxSkillFx.FLASH.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                    };
                    break;
                case "vxsf.formMode":
                {
                    var modes = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        modes.Add(VfxSkillFx.FormMode(FromJson(cs.GetProperty("unit")) as Dictionary<string, object>,
                            FromJson(cs.GetProperty("form")),
                            cs.TryGetProperty("map", out var m) && m.ValueKind == JsonValueKind.Object
                                ? FromJson(m) as Dictionary<string, object> : null));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["modes"] = modes };
                    break;
                }
                case "vxsf.uniq":
                {
                    var lists = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        lists.Add(VfxSkillFx.Uniq(FromJson(cs) as List<object>));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["lists"] = lists };
                    break;
                }
                case "vxsf.later":
                {
                    var timersOut = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var timers = new List<TalentFxTimer>();
                        VfxSkillFx.Later(timers, cs.GetProperty("time").GetDouble(),
                            cs.GetProperty("s").GetDouble(), () => { });
                        timersOut.Add(timers.Select(t => (object)t.At).ToList());
                    }
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["timers"] = timersOut };
                    break;
                }
                case "vxsf.fitsAttack":
                {
                    var fits = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        fits.Add(VfxSkillFx.FitsAttack(FromJson(cs.GetProperty("ability")),
                            cs.TryGetProperty("heal", out var h) && h.ValueKind == JsonValueKind.True,
                            cs.TryGetProperty("ranged", out var r) && r.ValueKind == JsonValueKind.True));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["fits"] = fits };
                    break;
                }
                case "vxsf.pickGroup":
                {
                    var picks = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        picks.Add(VfxSkillFx.PickGroup(FromJson(cs.GetProperty("groups")) as List<object>,
                            FromJson(cs.GetProperty("k")),
                            FromJson(cs.GetProperty("opts")) as Dictionary<string, object>,
                            cs.TryGetProperty("seed", out var sd) ? sd.GetDouble() : 0));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["picks"] = picks };
                    break;
                }
                case "vxsf.castPhase":
                {
                    var phases = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        phases.Add(VfxSkillFx.CastPhase(FromJson(cs) as Dictionary<string, object>));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["phases"] = phases };
                    break;
                }
                default:
                    Fail("vxsf: 未知场景 " + name);
                    continue;
            }
            CheckStr("vxsf " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx skillfx: " + n + " 项");
        return n;
    }
}
