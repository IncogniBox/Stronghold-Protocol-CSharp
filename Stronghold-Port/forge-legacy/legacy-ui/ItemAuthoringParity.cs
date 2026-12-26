// Stronghold.Sim.Parity / ItemAuthoringParity.cs
//
// shared/itemAuthoring.js 的对拍：词表 / id 对 / 黑板扁平化 / mergeable / 派生 / 校验 / 一行读数。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> ItemObjList(IEnumerable<string> xs)
    {
        var l = new List<object>();
        foreach (var x in xs) l.Add(x);
        return l;
    }

    static int CompareItemAuthoring(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ITEM_TYPES"] = ItemObjList(ItemAuthoring.ITEM_TYPES),
            ["ITEM_CATEGORIES"] = ItemObjList(ItemAuthoring.ITEM_CATEGORIES),
            ["COUNT_TYPES"] = ItemObjList(ItemAuthoring.COUNT_TYPES),
            ["ITEM_DURATIONS"] = ItemAuthoring.ITEM_DURATIONS,
            ["UPGRADE_NUMS"] = ItemAuthoring.UPGRADE_NUMS,
        };
        CheckStr("itemauthoring.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var ids = new List<object>();
        foreach (var c in spec.GetProperty("ids").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            ids.Add(KitShared.M("v", v, "out", ItemAuthoring.ItemIds(v)));
        }
        CheckStr("itemauthoring.ids", Canon(ids), outs.GetProperty("ids").GetString());
        n++;

        var paramsOut = new List<object>();
        foreach (var c in spec.GetProperty("params").EnumerateArray())
        {
            var buffs = FromJson(c.GetProperty("buffs"));
            paramsOut.Add(KitShared.M("buffs", buffs, "out", ItemAuthoring.EffectParams(buffs)));
        }
        CheckStr("itemauthoring.params", Canon(paramsOut), outs.GetProperty("params").GetString());
        n++;

        var merge = new List<object>();
        foreach (var c in spec.GetProperty("merge").EnumerateArray())
        {
            var g = FromJson(c.GetProperty("g"));
            var num = FromJson(c.GetProperty("n"));
            var id = FromJson(c.GetProperty("id"));
            merge.Add(KitShared.M("g", g, "n", num, "id", id, "out", ItemAuthoring.IsMergeable(g, num, id)));
        }
        CheckStr("itemauthoring.merge", Canon(merge), outs.GetProperty("merge").GetString());
        n++;

        var derive = new List<object>();
        foreach (var c in spec.GetProperty("derive").EnumerateArray())
        {
            var sp = FromJson(c.GetProperty("spec"));
            derive.Add(KitShared.M("name", c.GetProperty("name").GetString(), "spec", sp,
                "out", ItemAuthoring.DeriveItem(sp)));
        }
        CheckStr("itemauthoring.derive", Canon(derive), outs.GetProperty("derive").GetString());
        n++;

        var validate = new List<object>();
        foreach (var c in spec.GetProperty("validate").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            validate.Add(KitShared.M("name", c.GetProperty("name").GetString(), "rec", rec, "opts", opts,
                "out", ItemAuthoring.ValidateItem(rec, opts)));
        }
        CheckStr("itemauthoring.validate", Canon(validate), outs.GetProperty("validate").GetString());
        n++;

        var errorsCases = new List<object>();
        foreach (var c in spec.GetProperty("errorsCases").EnumerateArray())
        {
            var issues = FromJson(c.GetProperty("issues"));
            errorsCases.Add(KitShared.M("issues", issues, "out", ItemAuthoring.ItemErrors(issues)));
        }
        CheckStr("itemauthoring.errorsCases", Canon(errorsCases), outs.GetProperty("errorsCases").GetString());
        n++;

        var summary = new List<object>();
        foreach (var c in spec.GetProperty("summary").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            summary.Add(KitShared.M("rec", rec, "out", ItemAuthoring.ItemSummaryLine(rec)));
        }
        CheckStr("itemauthoring.summary", Canon(summary), outs.GetProperty("summary").GetString());
        n++;

        Console.WriteLine("itemAuthoring 对拍 " + n + " 组");
        return n;
    }
}
