// Stronghold.Sim / PluginTraitRecords.cs
//
// 逐行移植自原工程 server/plugins/operatorTraits.js 的 `expandTraitRecords`（#671 的声明式干员特质装载）：
// 一条干员记录可以只声明 trait / forms / overrides，展开后变成既有的 garrison 记录 + chess.garrisonIds，
// 运行期仍由 public/js/battle/operatorTraits.js 那份实现读。没有任何新字段的记录保持原哈希。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    public static class PluginTraitRecords
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static bool HasKey(object o, string k) => o is Dictionary<string, object> d && d.ContainsKey(k);
        static IEnumerable<KeyValuePair<string, object>> Obj(object o)
            => o as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);

        static PluginSpecError Fail(string path, string message, string code = "PLUGIN_DSL_SHAPE")
            => throw new PluginSpecError(code, path, message);

        static readonly string[] SUPPORTED_TRANSLATIONS = { "en", "ja", "ko", "zh-TW" };

        public static Dictionary<string, object> ExpandTraitRecords(Dictionary<string, object> data, List<object> records,
            Dictionary<string, object> options, RecordExpander expand, string runtimeDigest)
        {
            Dictionary<string, object> Plain(object d, List<object> rs, Dictionary<string, object> opts)
            {
                var result = expand(d, rs, opts);
                var problems = (List<object>)result["problems"];
                problems.AddRange(PluginTraits.OperatorTraitPatchProblems(d, result["data"]));
                return result;
            }

            if (records == null || !records.Any(PluginTraits.HasOperatorTrait)) return Plain(data, records, options);
            string pluginId = options.TryGetValue("pluginId", out var pid) ? pid as string : null;
            var permissions = options.TryGetValue("permissions", out var perm) ? perm as List<object> : new List<object>();
            try
            {
                var outData = (Dictionary<string, object>)DataUtils.Clone(data);
                foreach (var original in records)
                {
                    if (!PluginTraits.HasOperatorTrait(original))
                    {
                        var plain = Plain(outData, new List<object> { original }, options);
                        if (((List<object>)plain["problems"]).Count > 0) return plain;
                        outData = (Dictionary<string, object>)plain["data"];
                        continue;
                    }
                    var r = (Dictionary<string, object>)DataUtils.Clone(original);
                    string charId = Get(r, "charId") as string;
                    if (!permissions.Contains("dsl")) Fail("trait", "dsl permission required", "PLUGIN_CONTENT_PERMISSION");
                    bool official = !(charId != null && charId.StartsWith("char_x_", StringComparison.Ordinal));
                    bool charExists = (Get(outData, "chess") as Dictionary<string, object> ?? new())
                            .Values.Any(c => Equals(Get(c, "charId"), Get(r, "charId")))
                        || Get(Get(Get(outData, "backups"), "units"), charId) != null;
                    if (official && (!permissions.Contains("data.patch")
                        || !(Get(r, "op") is double opv && opv == 1) || !charExists))
                        Fail("charId", "existing operator and data.patch permission required", "PLUGIN_DATA_REFERENCE");
                    if (official && r.Keys.Any(k => k != "op" && k != "charId" && k != "trait" && k != "forms" && k != "overrides"))
                        Fail("operator", "official trait record may only declare trait, forms and overrides");
                    if (Get(r, "forms") != null && !IsObj(Get(r, "forms")))
                        Fail("forms", "forms must be an object");
                    var overrides = Get(r, "overrides") ?? new List<object>();
                    bool overridesOk = overrides is List<object> ov && ov.Count <= 1
                        && ov.All(x => Equals(x, "trait:" + charId)) && (ov.Count == 0 || official);
                    if (!overridesOk)
                        Fail("overrides", "only trait:<this official charId> is allowed", "PLUGIN_SCRIPT_OVERRIDE");
                    var overrideList = (List<object>)overrides;
                    r.Remove("overrides");

                    // 内联写法：kit.dsl.trait.on。它与 trait.dsl 二选一。
                    var kitDsl = Get(Get(r, "kit"), "dsl") as Dictionary<string, object>;
                    var inlineTrait = Get(kitDsl, "trait") as Dictionary<string, object>;
                    bool hasInline = inlineTrait != null && inlineTrait.ContainsKey("on");
                    if (hasInline)
                    {
                        if (inlineTrait.Keys.Any(k => k != "on" && k != "meta" && k != "desc"))
                            Fail("kit.dsl.trait", "unknown operator trait field");
                        if (HasKey(Get(r, "trait"), "dsl")) Fail("trait", "choose trait.dsl or kit.dsl.trait.on");
                        kitDsl.Remove("trait");
                    }

                    var traits = new Dictionary<string, (object spec, object desc, object translations)>(StringComparer.Ordinal);
                    foreach (var which in new[] { "normal", "elite" })
                    {
                        var formTrait = Get(Get(Get(original, "forms"), which), "trait") ?? Get(original, "trait");
                        var tr = formTrait as Dictionary<string, object>;
                        if (tr != null && tr.ContainsKey("dsl") && tr.Keys.Any(k => k != "dsl" && k != "desc" && k != "text" && k != "translations"))
                            Fail("trait", "unknown operator trait field");
                        if (tr != null && tr.ContainsKey("text"))
                        {
                            var text = tr["text"] as Dictionary<string, object>;
                            if (text == null || text.Keys.Any(k => k != "zh") || !(Get(text, "zh") is string))
                                Fail("trait.text", "text must contain only zh");
                        }
                        object spec = tr != null && tr.ContainsKey("dsl")
                            ? tr["dsl"]
                            : hasInline ? InlineSpec(Get(kitDsl, "budget"), inlineTrait) : null;
                        if (spec == null) Fail("trait.dsl", "both forms need a trait DSL");
                        object desc = Get(Get(tr, "text"), "zh") ?? Get(tr, "desc") ?? Get(inlineTrait, "desc");
                        if (!(desc is string descText) || descText.Length == 0 || descText.Length > 8192)
                            Fail("trait.desc", "Chinese trait text required, at most 8192 characters");
                        var translations = Get(tr, "translations") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                        if (!(translations is Dictionary<string, object> translationMap)
                            || translationMap.Any(kv => !SUPPORTED_TRANSLATIONS.Contains(kv.Key)
                                || !(kv.Value is string s) || s.Length > 8192))
                            Fail("trait.translations", "supported language to text map required");
                        PluginTraits.ValidateTraitSpec(spec as Dictionary<string, object>, pluginId, outData);
                        traits[which] = (spec, desc, translations);
                        // 干员玩法特质与通用职业读取的职业特质是两回事。
                        var formRec = Get(Get(r, "forms"), which) as Dictionary<string, object>;
                        if (formRec != null && HasKey(Get(formRec, "trait"), "dsl")) formRec.Remove("trait");
                    }
                    if (HasKey(Get(r, "trait"), "dsl")) r.Remove("trait");

                    if (!official)
                    {
                        var expanded = Plain(outData, new List<object> { r }, options);
                        if (((List<object>)expanded["problems"]).Count > 0) return expanded;
                        outData = (Dictionary<string, object>)expanded["data"];
                    }
                    else if (Get(r, "forms") is Dictionary<string, object> formsOut
                        && (formsOut.Keys.Any(k => k != "normal" && k != "elite")
                            || formsOut.Values.Any(f => !IsObj(f) || ((Dictionary<string, object>)f).Keys.Any(k => k != "trait"))))
                        Fail("forms", "official forms may only supply trait");

                    foreach (var kv in traits)
                    {
                        bool elite = kv.Key == "elite";
                        string garrisonId = "garrison_x_" + (pluginId ?? "").Replace('-', '_') + "_"
                            + Sha256.Sha256Hex(Encoding.UTF8.GetBytes((charId ?? "") + kv.Key)).Substring(0, 16);
                        var garrisons = (Dictionary<string, object>)Get(outData, "garrisons");
                        if (garrisons.ContainsKey(garrisonId))
                            Fail("trait", "duplicate operator trait", "PLUGIN_RECORD_EXISTS");
                        bool onGain = (Get(Get(kv.Value.spec, "meta"), "on") as List<object> ?? new List<object>())
                            .Any(e => Equals(Get(e, "when"), "gain"));
                        garrisons[garrisonId] = KitShared.M(
                            "garrisonId", garrisonId, "effectKey", "NONE",
                            "eventType", onGain ? "SERVER_GAIN" : "NONE",
                            "bb", new Dictionary<string, object>(StringComparer.Ordinal),
                            "bbStr", new Dictionary<string, object>(StringComparer.Ordinal),
                            "desc", kv.Value.desc, "descRaw", kv.Value.desc,
                            "operatorTrait", KitShared.M(
                                "pluginId", pluginId, "charId", charId, "elite", elite,
                                "spec", kv.Value.spec, "translations", kv.Value.translations,
                                "runtime", runtimeDigest));
                        foreach (var c in (Get(outData, "chess") as Dictionary<string, object> ?? new()).Values)
                        {
                            if (!(c is Dictionary<string, object> chess) || !Equals(Get(chess, "charId"), charId)
                                || !Equals(Get(chess, "isGolden"), elite)) continue;
                            var current = Get(chess, "garrisonIds") as List<object> ?? new List<object>();
                            // [ASSUMED] 只替换模式驻防，绝不替换职业 / 模组特质或战斗天赋。
                            if (overrideList.Count > 0)
                                current = current.Where(gid => Get(Get(garrisons, gid as string), "operatorTrait") != null).ToList();
                            else current = new List<object>(current);
                            current.Add(garrisonId);
                            chess["garrisonIds"] = current;
                        }
                    }
                }
                return KitShared.M("data", outData, "problems", new List<object>());
            }
            catch (PluginSpecError e) { return KitShared.M("data", data, "problems", new List<object> { e.Problem }); }
            catch (Exception e)
            {
                return KitShared.M("data", data,
                    "problems", new List<object> { DataUtils.Problem("PLUGIN_DSL_SHAPE", "trait", e.Message) });
            }
        }

        static Dictionary<string, object> InlineSpec(object budget, Dictionary<string, object> inline)
        {
            var spec = new Dictionary<string, object>(StringComparer.Ordinal) { ["dsl"] = 1.0 };
            if (budget != null) spec["budget"] = budget;
            spec["talents"] = Get(inline, "on") ?? new List<object>();
            if (Truthy(Get(inline, "meta"))) spec["meta"] = Get(inline, "meta");
            return spec;
        }
    }
}
