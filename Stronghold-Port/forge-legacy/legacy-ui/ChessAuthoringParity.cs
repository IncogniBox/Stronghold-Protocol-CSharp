// Stronghold.Sim.Parity / ChessAuthoringParity.cs
//
// shared/chessAuthoring.js 的对拍：词表 / 黑板键 / 分类 / id 对 / derive / specFrom / validate / 文本；外加
// morph.traitGrantIssues。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> ChessObjList(IEnumerable<string> xs) => xs.Select(x => (object)x).ToList();

    static int CompareChessAuthoring(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PROFESSIONS"] = ChessObjList(ChessAuthoring.PROFESSIONS),
            ["PROFESSION_NAMES"] = ChessAuthoring.PROFESSION_NAMES,
            ["POSITION_NAMES"] = ChessAuthoring.POSITION_NAMES,
            ["DMG_TYPES"] = ChessObjList(ChessAuthoring.DMG_TYPES),
            ["ATTACK_KINDS"] = ChessObjList(ChessAuthoring.ATTACK_KINDS),
            ["PROJECTILES"] = ChessObjList(ChessAuthoring.PROJECTILES),
            ["MODULE_ATTR_KEYS"] = ChessObjList(ChessAuthoring.MODULE_ATTR_KEYS),
            ["SUBPROF_ATTACK_KIND"] = ChessAuthoring.SUBPROF_ATTACK_KIND,
            ["NO_HIT_FLY"] = ChessObjList(ChessAuthoring.NO_HIT_FLY),
            ["GENERIC_BB_KEYS"] = ChessObjList(ChessAuthoring.GENERIC_BB_KEYS),
            ["BB_ATTACK_ONLY_KEYS"] = ChessObjList(ChessAuthoring.BB_ATTACK_ONLY_KEYS),
            ["BB_PLAIN_ONLY_KEYS"] = ChessObjList(ChessAuthoring.BB_PLAIN_ONLY_KEYS),
            ["SKILL_TYPES"] = ChessObjList(ChessAuthoring.SKILL_TYPES),
            ["DURATION_TYPES"] = ChessObjList(ChessAuthoring.DURATION_TYPES),
            ["SP_TYPES"] = ChessObjList(ChessAuthoring.SP_TYPES),
            ["TRIGGER_RULES"] = ChessObjList(ChessAuthoring.TRIGGER_RULES),
            ["KNOWN_CUSTOM_TRIGGER_RULES"] = ChessObjList(ChessAuthoring.KNOWN_CUSTOM_TRIGGER_RULES),
            ["TRIGGER_RULE_RE"] = KitShared.M("__re", ChessAuthoring.TRIGGER_RULE_RE.ToString() + "/"),
            ["DEFAULT_MELEE_RANGE"] = ChessAuthoring.DEFAULT_MELEE_RANGE,
            ["DEFAULT_RANGED_RANGE"] = ChessAuthoring.DEFAULT_RANGED_RANGE,
            ["TIER7"] = ChessAuthoring.TIER7,
        };
        CheckStr("chessauthoring.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var bbKeys = new List<object>();
        foreach (var c in spec.GetProperty("bbKeys").EnumerateArray())
        {
            var k = FromJson(c.GetProperty("k"));
            bbKeys.Add(KitShared.M("k", k, "base", ChessAuthoring.BbKeyBase(k),
                "known", ChessAuthoring.IsKnownBbKey(k), "problem", ChessAuthoring.BbKeyProblem(k)));
        }
        CheckStr("chessauthoring.bbKeys", Canon(bbKeys), outs.GetProperty("bbKeys").GetString());
        n++;

        var classify = new List<object>();
        foreach (var c in spec.GetProperty("classify").EnumerateArray())
        {
            var input = FromJson(c.GetProperty("input"));
            classify.Add(KitShared.M("input", input, "out", ChessAuthoring.Classify(input)));
        }
        CheckStr("chessauthoring.classify", Canon(classify), outs.GetProperty("classify").GetString());
        n++;

        var ids = new List<object>();
        foreach (var c in spec.GetProperty("ids").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            ids.Add(KitShared.M("v", v, "out", ChessAuthoring.ChessIds(v)));
        }
        CheckStr("chessauthoring.ids", Canon(ids), outs.GetProperty("ids").GetString());
        n++;

        var overrides = new List<object>();
        foreach (var c in spec.GetProperty("overrides").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            overrides.Add(KitShared.M("v", v, "out", ChessAuthoring.OverrideChessIds(v)));
        }
        CheckStr("chessauthoring.overrides", Canon(overrides), outs.GetProperty("overrides").GetString());
        n++;

        var derive = new List<object>();
        foreach (var c in spec.GetProperty("derive").EnumerateArray())
        {
            var sp = FromJson(c.GetProperty("spec"));
            var ov = FromJson(c.GetProperty("overrideIds"));
            derive.Add(KitShared.M("name", c.GetProperty("name").GetString(), "spec", sp, "overrideIds", ov,
                "out", ScenarioRun(() => ChessAuthoring.DeriveChessRecord(sp, ov))));
        }
        CheckStr("chessauthoring.derive", Canon(derive), outs.GetProperty("derive").GetString());
        n++;

        var specFrom = new List<object>();
        foreach (var c in spec.GetProperty("specFrom").EnumerateArray())
        {
            var b = FromJson(c.GetProperty("b"));
            var g = FromJson(c.GetProperty("g"));
            specFrom.Add(KitShared.M("name", c.GetProperty("name").GetString(), "b", b, "g", g,
                "out", ScenarioRun(() => ChessAuthoring.SpecFromChessRecord(b, g))));
        }
        CheckStr("chessauthoring.specFrom", Canon(specFrom), outs.GetProperty("specFrom").GetString());
        n++;

        var validate = new List<object>();
        foreach (var c in spec.GetProperty("validate").EnumerateArray())
        {
            var rec = FromJson(c.GetProperty("rec"));
            var opts = FromJson(c.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>();
            validate.Add(KitShared.M("name", c.GetProperty("name").GetString(), "rec", rec, "opts", opts,
                "out", ScenarioRun(() => ChessAuthoring.ValidateChessRecord(rec, opts))));
        }
        CheckStr("chessauthoring.validate", Canon(validate), outs.GetProperty("validate").GetString());
        n++;

        var errorsCases = new List<object>();
        foreach (var c in spec.GetProperty("errorsCases").EnumerateArray())
        {
            var issues = FromJson(c.GetProperty("issues"));
            errorsCases.Add(KitShared.M("issues", issues,
                "out", ScenarioRun(() => ChessAuthoring.AuthoringErrors(issues))));
        }
        CheckStr("chessauthoring.errorsCases", Canon(errorsCases), outs.GetProperty("errorsCases").GetString());
        n++;

        var format = new List<object>();
        foreach (var c in spec.GetProperty("errorsFormat").EnumerateArray())
        {
            var issues = FromJson(c.GetProperty("issues"));
            format.Add(ScenarioRun(() => ChessAuthoring.FormatIssues(issues)));
        }
        CheckStr("chessauthoring.errorsFormat", Canon(format), outs.GetProperty("errorsFormat").GetString());
        n++;

        Console.WriteLine("chessAuthoring 对拍 " + n + " 组");
        return n;
    }
}
