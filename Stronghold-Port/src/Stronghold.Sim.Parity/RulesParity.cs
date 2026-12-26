// Stronghold.Sim.Parity / RulesParity.cs
//
// shared/plugins/rules.js（玩法规则开关 / 变形配对策略）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareRules(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var ruleCases = spec.GetProperty("ruleCases").EnumerateArray().Select(FromJson).ToList();
            var names = spec.GetProperty("names").EnumerateArray().Select(x => x.GetString()).ToList();
            var declared = spec.GetProperty("declared").EnumerateArray().ToList();
            var forge = spec.GetProperty("forge").EnumerateArray().Select(FromJson).ToList();
            var entries = spec.GetProperty("entries").EnumerateArray().Select(FromJson).ToList();
            var itemLists = spec.GetProperty("itemLists").EnumerateArray().Select(FromJson).ToList();
            var policyItems = spec.GetProperty("policyItems").EnumerateArray().Select(FromJson).ToList();

            var switches = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in Rules.RULE_SWITCHES)
            {
                var s = (Dictionary<string, object>)kv.Value;
                switches[kv.Key] = KitShared.M("options", s["options"], "phrase", s["phrase"]);
            }

            var declaredOut = new List<object>();
            foreach (var d in declared)
            {
                var list = PluginErrors.NewIssueList();
                var r = Rules.ReadDeclaredRules(FromJson(d[0]), d[1].GetBoolean(), list, d[2].GetString());
                declaredOut.Add(KitShared.M("r", r, "problems", list.problems, "issues", list.issues));
            }

            var itemMap = KitShared.M(
                "m", KitShared.M("canGiveBond", true),
                "a", KitShared.M("giveBondId", "bondA"),
                "b", KitShared.M("giveBondId", "bondB"),
                "c", KitShared.M("giveBondId", ""),
                "d", KitShared.M("giveBondId", null));
            Func<string, object> GetItem = id => KitShared.Get(itemMap, id);

            var bonds = itemLists.Select(l => (object)new List<object>
            {
                Rules.GrantedBondsByMorph(l, GetItem),
                Rules.GrantedBondsByMorph(l, GetItem, "plus"),
                Rules.GrantedBondsByMorph(l, GetItem, "official", id => id != "bondB"),
            }).ToList();

            var official = Rules.OFFICIAL_SLOT_POLICY;
            var officialOut = KitShared.M(
                "slotsUsed", policyItems.Select(i => (object)official.slotsUsed(i)).ToList(),
                "slotCap", new List<object> { 1.0, 2.0, 3.0 }.Select(c => (object)official.slotCap(c)).ToList(),
                "occupies", new List<object> { "a", "m", null }.Select(x => (object)official.occupies(x)).ToList(),
                "accepts", policyItems.Select(i => (object)official.accepts(i, "m")).ToList(),
                "replacedIndex", new List<object>
                {
                    official.replacedIndex(null, null),
                    official.replacedIndex(new List<object> { "a" }, null),
                    official.replacedIndex(new List<object> { "a", "b" }, "nope"),
                    official.replacedIndex(new List<object> { "a", KitShared.M("uid", "u2") }, "u2"),
                    official.replacedIndex(new List<object> { "a", "b" }, null),
                }.Select(x => (object)(double)(int)x).ToList());

            Func<object, bool> isMorphPlus = it => (it is Dictionary<string, object> dd && Json.Truthy(KitShared.Get(dd, "canGiveBond")))
                || Equals(it, "m");
            var plus = Rules.MorphSlotPolicy("plus", isMorphPlus);
            var plusOut = KitShared.M(
                "slotsUsed", policyItems.Select(i => (object)plus.slotsUsed(i)).ToList(),
                "slotCap", new List<object> { 1.0, 2.0 }.Select(x => (object)plus.slotCap(x)).ToList(),
                "occupies", new List<object> { "a", "m", null, KitShared.M("canGiveBond", true) }
                    .Select(x => (object)plus.occupies(x)).ToList(),
                "accepts", policyItems.Select(i => (object)plus.accepts(i, "m")).ToList(),
                "acceptsReal", policyItems.Select(i => (object)plus.accepts(i, KitShared.M("uid", "z"))).ToList(),
                "replacedIndex", new List<object>
                {
                    plus.replacedIndex(null, null),
                    plus.replacedIndex(new List<object> { "a" }, null),
                    plus.replacedIndex(new List<object> { "m", "a" }, null),
                    plus.replacedIndex(new List<object> { "a", "b" }, null),
                    plus.replacedIndex(new List<object> { "m", "a", "b" }, "u9"),
                    plus.replacedIndex(new List<object> { KitShared.M("uid", "u1"), KitShared.M("uid", "u2") }, "u2"),
                }.Select(x => (object)(double)(int)x).ToList());

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["switches"] = switches, ["names"] = Rules.RULE_NAMES, ["gameplay"] = Rules.GAMEPLAY_RULE_CLASSES,
                ["option"] = ruleCases.Select(r => (object)names.Select(nm => (object)Rules.RuleOption(r, nm)).ToList()).ToList(),
                ["phrases"] = ruleCases.Select(r => (object)Rules.RulePhrases(r)).ToList(),
                ["declared"] = declaredOut,
                ["forge"] = forge.Select(x => (object)Rules.ReadForgeBehaviour(x)).ToList(),
                ["compose"] = entries.Select(x => (object)Rules.ComposeRules(x as List<object>)).ToList(),
                ["bonds"] = bonds,
                ["official"] = officialOut, ["plus"] = plusOut,
                ["morphOpt"] = new List<object> { null, new Dictionary<string, object>(StringComparer.Ordinal),
                    KitShared.M("morphPairing", "plus"), KitShared.M("morphPairing", "official") }
                    .Select(x => (object)Rules.MorphBattleOpt(x)).ToList(),
            };
            CheckStr("rules", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("rules pure: " + n + " 项");
        return n;
    }
}
