// Stronghold.Sim.Parity / BondAuthoringParity.cs
//
// shared/bondAuthoring.js 的对拍：词表 / id 判定 / spec → 记录 / 记录 → spec / 校验 / 摘要与裁决文本。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> BondObjList(IEnumerable<string> xs)
    {
        var l = new List<object>();
        foreach (var x in xs) l.Add(x);
        return l;
    }

    static int CompareBondAuthoring(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["BOND_COUNT_MODES"] = BondObjList(BondAuthoring.BOND_COUNT_MODES),
            ["BOND_THRESHOLD_TEMPLATES"] = BondObjList(BondAuthoring.BOND_THRESHOLD_TEMPLATES),
            ["BOND_ACTIVE_TYPES"] = BondObjList(BondAuthoring.BOND_ACTIVE_TYPES),
            ["BOND_TYPES"] = BondObjList(BondAuthoring.BOND_TYPES),
            ["GENERIC_BB_KEYS"] = BondObjList(BondAuthoring.GENERIC_BB_KEYS),
            ["OFFICIAL_ONLY_BB_KEYS"] = BondObjList(BondAuthoring.OFFICIAL_ONLY_BB_KEYS),
        };
        CheckStr("bondauthoring.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var looksLike = new List<object>();
        foreach (var c in spec.GetProperty("looksLike").EnumerateArray())
        {
            var id = FromJson(c.GetProperty("id"));
            looksLike.Add(KitShared.M("id", id, "out", BondAuthoring.LooksLikeBondId(id)));
        }
        CheckStr("bondauthoring.looksLike", Canon(looksLike), outs.GetProperty("looksLike").GetString());
        n++;

        var derive = new List<object>();
        foreach (var c in spec.GetProperty("derive").EnumerateArray())
        {
            var sp = FromJson(c.GetProperty("spec"));
            var ctx = FromJson(c.GetProperty("ctx")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            derive.Add(KitShared.M("name", c.GetProperty("name").GetString(), "spec", sp, "ctx", ctx,
                "out", BondAuthoring.DeriveBondRecord(sp, ctx)));
        }
        CheckStr("bondauthoring.derive", Canon(derive), outs.GetProperty("derive").GetString());
        n++;

        var specFrom = new List<object>();
        foreach (var c in spec.GetProperty("specFrom").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            specFrom.Add(KitShared.M("rec", rec, "out", BondAuthoring.SpecFromBondRecord(rec)));
        }
        CheckStr("bondauthoring.specFrom", Canon(specFrom), outs.GetProperty("specFrom").GetString());
        n++;

        var validate = new List<object>();
        foreach (var c in spec.GetProperty("validate").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            validate.Add(KitShared.M("name", c.GetProperty("name").GetString(), "rec", rec, "opts", opts,
                "out", BondAuthoring.ValidateBondRecord(rec, opts)));
        }
        CheckStr("bondauthoring.validate", Canon(validate), outs.GetProperty("validate").GetString());
        n++;

        var errorsCases = new List<object>();
        foreach (var c in spec.GetProperty("errorsCases").EnumerateArray())
        {
            var issues = FromJson(c.GetProperty("issues"));
            errorsCases.Add(KitShared.M("issues", issues, "out", BondAuthoring.BondErrors(issues)));
        }
        CheckStr("bondauthoring.errorsCases", Canon(errorsCases), outs.GetProperty("errorsCases").GetString());
        n++;

        var format = new List<object>();
        foreach (var c in spec.GetProperty("format").EnumerateArray())
        {
            var issues = FromJson(c.GetProperty("issues"));
            format.Add(KitShared.M("issues", issues, "out", BondAuthoring.FormatBondIssues(issues)));
        }
        CheckStr("bondauthoring.format", Canon(format), outs.GetProperty("format").GetString());
        n++;

        var threshold = new List<object>();
        foreach (var c in spec.GetProperty("threshold").EnumerateArray())
        {
            var input = FromJson(c.GetProperty("input"));
            threshold.Add(KitShared.M("input", input, "out", BondAuthoring.ThresholdLine(input)));
        }
        CheckStr("bondauthoring.threshold", Canon(threshold), outs.GetProperty("threshold").GetString());
        n++;

        var bonus = new List<object>();
        foreach (var c in spec.GetProperty("bonus").EnumerateArray())
        {
            var bb = FromJson(c.GetProperty("bb"));
            bonus.Add(KitShared.M("bb", bb, "out", BondAuthoring.GenericBonusLine(bb)));
        }
        CheckStr("bondauthoring.bonus", Canon(bonus), outs.GetProperty("bonus").GetString());
        n++;

        var verdict = new List<object>();
        foreach (var c in spec.GetProperty("verdict").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            verdict.Add(KitShared.M("rec", rec, "opts", opts, "out", BondAuthoring.BattleEffectVerdict(rec, opts)));
        }
        CheckStr("bondauthoring.verdict", Canon(verdict), outs.GetProperty("verdict").GetString());
        n++;

        Console.WriteLine("bondAuthoring 对拍 " + n + " 组");
        return n;
    }
}
