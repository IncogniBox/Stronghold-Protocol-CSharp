// Stronghold.Sim.Parity / VfxTalentsParity.cs
//
// public/js/render/vfx/talents.js 的对拍：nodeUses / activeTalentKeys / talentBindings / triggerKinds / formModes /
// toggleOn / bindingKeys / bindable。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxTalents(string path)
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
                case "vxt.active":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var lists = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var set = VfxTalents.ActiveTalentKeys(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("rec")) as Dictionary<string, object>);
                        lists.Add(set == null ? null : set.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());
                    }
                    outp = Dict("lists", lists);
                    break;
                }
                case "vxt.nodeUses":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var unitKey = FromJson(spec.GetProperty("unitKey")) as string;
                    var unit = GetD(GetD(idx, "units"), unitKey);
                    var talents = GetD(unit, "talents");
                    var uses = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var t = talents != null && talents.TryGetValue(cs.GetProperty("t").GetString(), out var tv)
                            ? tv as Dictionary<string, object> : null;
                        uses.Add(VfxTalents.NodeUses(t, cs.GetProperty("i").GetInt32()));
                    }
                    outp = Dict("uses", uses);
                    break;
                }
                case "vxt.bindings":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var lists = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        lists.Add(VfxTalents.TalentBindings(idx, FromJson(cs.GetProperty("unitKey")),
                            FromJson(cs.GetProperty("info")) as Dictionary<string, object>,
                            FromJson(cs.GetProperty("rec")) as Dictionary<string, object>));
                    outp = Dict("lists", lists);
                    break;
                }
                case "vxt.triggerKinds":
                {
                    var kinds = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        kinds.Add(VfxTalents.TriggerKinds(FromJson(cs) as Dictionary<string, object>));
                    outp = Dict("kinds", kinds);
                    break;
                }
                case "vxt.formModes":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var forms = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                        forms.Add(VfxTalents.FormModes(idx, FromJson(cs)));
                    outp = Dict("forms", forms);
                    break;
                }
                case "vxt.toggle":
                {
                    var toggles = new List<object>();
                    foreach (var cs in spec.GetProperty("cases").EnumerateArray())
                    {
                        var b = FromJson(cs.GetProperty("b")) as Dictionary<string, object>;
                        var v = FromJson(cs.GetProperty("v")) as Dictionary<string, object>;
                        var mem = FromJson(cs.GetProperty("mem")) as Dictionary<string, object>;
                        var bbs = cs.TryGetProperty("bbs", out var bbsEl) && bbsEl.ValueKind == JsonValueKind.Object
                            ? FromJson(bbsEl) as Dictionary<string, object> : null;
                        var r = VfxTalents.ToggleOn(b, v, mem, FromJson(cs.GetProperty("now")), bbs);
                        toggles.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["r"] = r, ["mem"] = mem });
                    }
                    outp = Dict("toggles", toggles);
                    break;
                }
                case "vxt.bindingKeys":
                {
                    var idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
                    var unitKey = FromJson(spec.GetProperty("unitKey"));
                    var info = FromJson(spec.GetProperty("info")) as Dictionary<string, object>;
                    var rec = FromJson(spec.GetProperty("rec")) as Dictionary<string, object>;
                    var binds = VfxTalents.TalentBindings(idx, unitKey, info, rec);
                    var keys = binds.Select(b => (object)VfxTalents.BindingKeys(b as Dictionary<string, object>)).ToList();
                    var bindable = binds.Select(b => (object)VfxTalents.Bindable(b as Dictionary<string, object>)).ToList();
                    var extra = new List<object>();
                    foreach (var cs in spec.GetProperty("extras").EnumerateArray())
                        extra.Add(VfxTalents.Bindable(FromJson(cs) as Dictionary<string, object>));
                    extra.Add(VfxTalents.BindingKeys(null));
                    outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["keys"] = keys, ["bindable"] = bindable, ["extra"] = extra,
                    };
                    break;
                }
                default:
                    Fail("vxt: 未知场景 " + name);
                    continue;
            }
            CheckStr("vxt " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx talents: " + n + " 项");
        return n;
    }
}
