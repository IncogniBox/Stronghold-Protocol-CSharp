// Stronghold.Sim / PluginTraits.cs
//
// 逐行移植自原工程 server/plugins/operatorTraits.js 里**装载期**的那一半（不是 public/js/battle/operatorTraits.js
// 的战斗运行时）：`hasOperatorTrait` / `operatorTraitPermissions` / `operatorTraitPatchProblems` / `validateTraitSpec`。
// 声明式干员特质在这里被校验并改写成既有 DSL 语法（talents + meta.on），运行期仍由 OperatorTraits 那份实现读。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>校验期抛出的问题（原工程 `fail(path, message, code)` 抛的就是 problem 对象）。</summary>
    public sealed class PluginSpecError : Exception
    {
        public readonly string Code;
        public readonly object Path;

        public PluginSpecError(string code, object path, string message) : base(message)
        {
            Code = code;
            Path = path;
        }

        public Dictionary<string, object> Problem
            => DataUtils.Problem(Code, Path as string ?? (Path == null ? "null" : Convert.ToString(Path)), Message);
    }

    public static class PluginTraits
    {
        public static readonly string[] TRAIT_EVENTS =
        {
            "gain", "deploy", "roundStart", "buy", "sell", "merge", "levelUp", "battleResult",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        static bool HasKey(object o, string k) => o is Dictionary<string, object> d && d.ContainsKey(k);

        /// <summary>`hasOperatorTrait`：记录自带 trait.dsl、kit.dsl.trait.on 或任一形态的 trait.dsl。</summary>
        public static bool HasOperatorTrait(object rObj)
        {
            if (!(rObj is Dictionary<string, object> r)) return false;
            if (HasKey(Get(r, "trait"), "dsl")) return true;
            if (HasKey(Get(Get(r, "kit"), "dsl"), "trait") && HasKey(Get(Get(Get(r, "kit"), "dsl"), "trait"), "on")) return true;
            if (Get(r, "forms") is Dictionary<string, object> forms)
                foreach (var f in forms.Values)
                    if (HasKey(Get(f, "trait"), "dsl")) return true;
            return false;
        }

        /// <summary>`operatorTraitPermissions`：记录 JSON 实际消耗的权限（清单本身看不到的那部分）。</summary>
        public static HashSet<string> OperatorTraitPermissions(Dictionary<string, object> content, Dictionary<string, object> manifest)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in new[] { "operators", "data" })
            {
                var rels = Get(Get(Get(manifest, "parts"), part), "files") as List<object>;
                if (rels == null) continue;
                foreach (var relObj in rels)
                {
                    string rel = relObj as string;
                    if (rel == null) continue;
                    var doc = Get(Get(content, "documents"), rel);
                    var entries = doc is List<object> list
                        ? list
                        : Get(doc, "entries") is List<object> entriesList ? entriesList : new List<object> { doc };
                    foreach (var r in entries)
                    {
                        if (Get(Get(r, "kit"), "dsl") != null) used.Add("dsl");
                        if (HasOperatorTrait(r))
                        {
                            used.Add("dsl");
                            if (!(Get(r, "charId") is string charId && charId.StartsWith("char_x_", StringComparison.Ordinal)))
                                used.Add("data.patch");
                        }
                    }
                }
            }
            return used;
        }

        /// <summary>`operatorTraitPatchProblems`：补丁不能改写已编译的 operatorTrait（依赖或父记录替换也不行）。</summary>
        public static List<object> OperatorTraitPatchProblems(object beforeObj, object afterObj)
        {
            var before = Get(beforeObj, "garrisons") as Dictionary<string, object>;
            var after = Get(afterObj, "garrisons") as Dictionary<string, object>;
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in new[] { before, after })
                if (d != null) foreach (var k in d.Keys) if (seen.Add(k)) ids.Add(k);
            var outp = new List<object>();
            foreach (var id in ids)
            {
                object B(object table) => table is Dictionary<string, object> t && t.TryGetValue(id, out var rec)
                    ? Get(rec, "operatorTrait") ?? null : null;
                if (Identity.CanonicalJson(B(before)) != Identity.CanonicalJson(B(after)))
                    outp.Add(DataUtils.Problem("PLUGIN_DSL_PLUGIN_ID", "garrisons." + id + ".operatorTrait",
                        "compiled traits may only be written by trait declarations"));
            }
            return outp;
        }

        static PluginSpecError Fail(string path, string message, string code = "PLUGIN_DSL_SHAPE")
            => throw new PluginSpecError(code, path, message);

        static bool IsInteger(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);

        static double Num(object v) => Convert.ToDouble(v);

        /// <summary>
        /// `validateTraitSpec`：先校验扩展字段，再把剩下的封闭语法交给未改动的 DSL 校验器。
        /// 返回传入的那份 spec（原工程同样返回原对象）。
        /// </summary>
        public static Dictionary<string, object> ValidateTraitSpec(Dictionary<string, object> spec, string pluginId,
            Dictionary<string, object> data = null)
        {
            if (spec == null) Fail("trait.dsl", "trait DSL must be an object");
            var clean = (Dictionary<string, object>)DataUtils.Clone(spec);
            if (clean.TryGetValue("pluginId", out var pid) && !Equals(pid, pluginId))
                Fail("trait.dsl.pluginId", "host plugin id differs", "PLUGIN_DSL_PLUGIN_ID");
            var extra = clean.Keys.Where(k => k != "dsl" && k != "pluginId" && k != "budget" && k != "talents" && k != "meta").ToList();
            if (extra.Count > 0) Fail("trait.dsl", "traits accept talents and meta, not skills or class traits");

            void Walk(object v, int depth = 0)
            {
                if (depth > 64) Fail("trait.dsl", "nesting exceeds 64", "PLUGIN_DSL_LOOP");
                if (!(v is Dictionary<string, object> obj)) return;
                if (data != null && obj.ContainsKey("bondActive"))
                {
                    var bondActive = obj["bondActive"];
                    var bondId = bondActive is Dictionary<string, object> bd ? Get(bd, "id") : bondActive;
                    if (!Own(Get(data, "bonds"), bondId)) Fail("if.bondActive", "unknown bond", "PLUGIN_DATA_REFERENCE");
                }
                if (obj.TryGetValue("layers", out var layersRaw))
                {
                    if (!(layersRaw is Dictionary<string, object> b)
                        || !(Get(b, "bond") is string bond && bond.Length > 0)
                        || !b.ContainsKey("amount"))
                        Fail("layers", "bond and amount required", "PLUGIN_DSL_ACTION");
                    var layers = (Dictionary<string, object>)layersRaw;
                    string bondName = (string)Get(layers, "bond");
                    if (data != null && bondName != "selfActive" && !Own(Get(data, "bonds"), bondName))
                        Fail("layers.bond", "unknown bond", "PLUGIN_DATA_REFERENCE");
                    bool capped = layers.ContainsKey("maxPerBattle") || bondName == "selfActive";
                    if (capped)
                    {
                        var amount = Get(layers, "amount");
                        if (!IsInteger(amount) || Num(amount) < 1 || Num(amount) > 1000000)
                            Fail("layers.amount", "capped/selfActive amount must be an integer 1..1000000", "PLUGIN_DSL_NUMBER");
                    }
                    if (layers.ContainsKey("maxPerBattle"))
                    {
                        // [ASSUMED] 上限是字面整数 1..1000000，按持有者 / 动作 / 盟约计，重新部署不重置。
                        var max = layers["maxPerBattle"];
                        if (!IsInteger(max) || Num(max) < 1 || Num(max) > 1000000)
                            Fail("layers.maxPerBattle", "integer 1..1000000 required", "PLUGIN_DSL_NUMBER");
                        layers.Remove("maxPerBattle");
                    }
                }
                foreach (var x in obj.Values.ToList()) Walk(x, depth + 1);
            }

            if (clean.TryGetValue("talents", out var talentsRaw) && talentsRaw is List<object> talents)
            {
                foreach (var entryRaw in talents)
                {
                    if (!(entryRaw is Dictionary<string, object> entry)) continue;
                    bool burst = Equals(Get(entry, "when"), "elementBurst");
                    if (burst) entry["when"] = "battleStart";
                    if (Get(entry, "if") is Dictionary<string, object> cond)
                    {
                        // [ASSUMED] 封闭词表：只接受 damage.js 真正实现的五种元素。
                        if (cond.ContainsKey("element") && Array.IndexOf(Constants.ELEMENTS, cond["element"] as string) < 0)
                            Fail("if.element", "unknown element", "PLUGIN_DSL_CONDITION");
                        foreach (var key in new[] { "targetOnField", "selfOnField" })
                            if (cond.ContainsKey(key) && !(cond[key] is bool))
                                Fail("if." + key, "boolean required", "PLUGIN_DSL_CONDITION");
                        // 装在活着的单位上时，always 上的场地条件会绕过回调。
                        if (!burst && new[] { "element", "targetOnField", "selfOnField" }.Any(cond.ContainsKey))
                            Fail("if", "field/element conditions require elementBurst", "PLUGIN_DSL_CONDITION");
                        cond.Remove("element");
                        cond.Remove("targetOnField");
                        cond.Remove("selfOnField");
                    }
                    Walk(entry);
                }
            }
            if (clean.TryGetValue("meta", out var metaRaw))
            {
                if (!(metaRaw is Dictionary<string, object> meta)
                    || meta.Keys.Any(k => k != "on")
                    || !(Get(meta, "on") is List<object>))
                    Fail("trait.meta", "operator meta needs on, without a registry key", "PLUGIN_DSL_META");
                var metaObj = (Dictionary<string, object>)metaRaw;
                foreach (var entryRaw in (List<object>)Get(metaObj, "on"))
                {
                    var entry = entryRaw as Dictionary<string, object>;
                    if (entry == null || !TRAIT_EVENTS.Contains(Get(entry, "when") as string))
                        Fail("trait.meta.when", "unknown operator event", "PLUGIN_DSL_TRIGGER");
                    Walk(Get(entry, "if"));
                    entry["when"] = "roundStart";
                    foreach (var actionRaw in Get(entry, "do") as List<object> ?? new List<object>())
                    {
                        if (!(actionRaw is Dictionary<string, object> action)) { Walk(actionRaw); continue; }
                        var actionLayers = Get(action, "layers") as Dictionary<string, object>;
                        if ((actionLayers != null && actionLayers.ContainsKey("maxPerBattle"))
                            || (actionLayers != null && Equals(Get(actionLayers, "bond"), "selfActive")))
                            Fail("meta.layers", "battle-only layers fields", "PLUGIN_DSL_ACTION");
                        if (Get(action, "gainItem") is Dictionary<string, object> gain)
                        {
                            if (!(Get(gain, "item") is string item && item.Length > 0)
                                || (data != null && !Own(Get(data, "items"), item)))
                                Fail("gainItem.item", "existing item required", "PLUGIN_DATA_REFERENCE");
                            // [ASSUMED] 有界授予，库存 / 池 / 合成规则与官方物品获取一致。
                            if (gain.ContainsKey("count"))
                            {
                                var count = gain["count"];
                                if (!IsInteger(count) || Num(count) < 1 || Num(count) > 64)
                                    Fail("gainItem.count", "integer 1..64 required", "PLUGIN_DSL_NUMBER");
                                gain.Remove("count");
                            }
                        }
                        Walk(action);
                    }
                }
            }
            var (ok, problems) = DslValidate.Validate(clean, data != null);
            if (!ok)
            {
                var p = problems[0];
                Fail(p.path, p.zh, p.code);
            }
            return spec;
        }

        static bool Own(object table, object key)
            => table is Dictionary<string, object> d && key is string s && d.ContainsKey(s);
    }
}
