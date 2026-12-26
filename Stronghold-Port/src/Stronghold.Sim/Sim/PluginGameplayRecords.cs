// Stronghold.Sim / PluginGameplayRecords.cs
//
// 逐行移植自原工程 server/plugins/gameplayRecords.js（DESIGN §34.5 的服务器侧紧凑记录扩展）：
//   * `expandGameplayRecords`：新的盟约（bond_x）与完整物品（item_x）记录，以及干员形态的 tags / tokens；
//   * `reconcilePluginBonds`：盟约成员以 chess 上的 bonds 为准重建；
//   * `validateGameplayData`：官方上限用完以后，新干员的普通黑板标量走 ±1e9 的系统上限；
//   * `reconcilePluginTokens`：DIY 单位的召唤物按训练状态复制到 backups.tokens。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    /// <summary>记录扩展器（`expandRecords` 那一层）：返回 `{ data, problems }`。</summary>
    public delegate Dictionary<string, object> RecordExpander(object data, List<object> records, Dictionary<string, object> options);

    public static class PluginGameplayRecords
    {
        /// <summary>`GAMEPLAY_RECORDS`：可新增的完整记录表与它们的 id 前缀。</summary>
        public static readonly Dictionary<string, string> GAMEPLAY_RECORDS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["bonds"] = "bond_x",
            ["items"] = "item_x",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);
        static bool IsNum(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        static bool FormExtras(object r)
            => Get(r, "op") is double op && op == 1
               && Get(r, "forms") is Dictionary<string, object> forms
               && forms.Values.Any(f => Get(f, "tags") != null || Get(f, "tokens") != null);

        static bool IsCompleteItem(object r)
            => Equals(Get(r, "file"), "items") && !Truthy(Get(r, "base"))
               && Get(Get(r, "set"), "effectRef") == null && Get(Get(r, "value"), "effectRef") == null;

        /// <summary>新盟约 / 完整物品 / 形态扩展；其余记录原样交给 `expandRecords`（保持原哈希）。</summary>
        public static Dictionary<string, object> ExpandGameplayRecords(object data, object records, Dictionary<string, object> opts)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var recList = records as List<object>;
            if (recList == null || !recList.Any(r => FormExtras(r) || Equals(Get(r, "file"), "bonds") || IsCompleteItem(r)))
                return ExpandPlain(data, records, opts);

            var problems = DataUtils.JsonProblems(records, "records");
            if (problems.Count > 0) return KitShared.M("data", data, "problems", problems);
            var outData = (Dictionary<string, object>)DataUtils.Clone(data);
            string pluginId = opts.TryGetValue("pluginId", out var pid) ? pid as string : null;
            var validateDsl = opts.TryGetValue("validateDsl", out var dslValidator)
                ? dslValidator as Func<object, Dictionary<string, object>, Dictionary<string, object>> : null;

            foreach (var rObj in recList)
            {
                var r = rObj as Dictionary<string, object>;
                if (r == null) continue;
                if (!Equals(Get(r, "file"), "bonds") && !IsCompleteItem(r))
                {
                    var expanded = ExpandPlain(outData, new List<object> { r }, opts);
                    problems.AddRange((List<object>)expanded["problems"]);
                    outData = (Dictionary<string, object>)expanded["data"];
                    if (problems.Count == 0 && FormExtras(r))
                    {
                        foreach (var which in new[] { "normal", "elite" })
                        {
                            foreach (var field in new[] { "tags", "tokens" })
                            {
                                var forms = Get(r, "forms") as Dictionary<string, object>;
                                var form = Get(forms, which) as Dictionary<string, object>;
                                if (form == null || !form.ContainsKey(field)) continue;
                                var value = form[field];
                                bool ok = value is List<object> values && values.Count <= 64
                                    && values.All(id => id is string sid
                                        && (field != "tokens" || Get(Get(outData, "tokens"), sid) != null));
                                if (!ok)
                                {
                                    problems.Add(DataUtils.Problem("PLUGIN_DATA_REFERENCE", "forms." + which + "." + field,
                                        "bounded string list with existing token ids required"));
                                    continue;
                                }
                                foreach (var c in (Get(outData, "chess") as Dictionary<string, object> ?? new()).Values)
                                {
                                    if (c is Dictionary<string, object> rec && Equals(Get(rec, "charId"), Get(r, "charId"))
                                        && Equals(Get(rec, "isGolden"), which == "elite"))
                                        rec[field] = DataUtils.Clone(value);
                                }
                                // DIY 形态可以有多个经济状态：按 equipLevel 对上 normal / elite。
                                var units = Get(Get(outData, "backups"), "units") as Dictionary<string, object>;
                                var formsOut = Get(Get(units, WireStr(Get(r, "charId"))), "forms") as Dictionary<string, object>;
                                if (formsOut != null)
                                    foreach (var f in formsOut.Values)
                                    {
                                        if (!(f is Dictionary<string, object> formRec)) continue;
                                        double equip = Get(Get(formRec, "status"), "equipLevel") is double eq ? eq : 0;
                                        if ((equip > 0) == (which == "elite")) formRec[field] = DataUtils.Clone(value);
                                    }
                            }
                        }
                    }
                    continue;
                }

                string file = WireStr(Get(r, "file"));
                string id = WireStr(Get(r, "id"));
                void Bad(string message, string code = "PLUGIN_RECORD_TYPE")
                    => problems.Add(DataUtils.Problem(code, file + "." + id, message));

                if (!DataUtils.RecordId(Get(r, "id"), pluginId, GAMEPLAY_RECORDS[file]))
                {
                    Bad("record outside plugin namespace", "PLUGIN_RECORD_ID");
                    continue;
                }
                var table = Get(outData, file) as Dictionary<string, object>;
                if (table != null && table.ContainsKey(id))
                {
                    Bad("record already exists", "PLUGIN_RECORD_EXISTS");
                    continue;
                }
                if (r.Keys.Any(k => k != "file" && k != "id" && k != "value" && k != "set" && k != "base")
                    || !IsObj(Get(r, "value") ?? Get(r, "set")))
                {
                    Bad("value/set object required");
                    continue;
                }
                var baseRec = Truthy(Get(r, "base")) ? Get(table, WireStr(Get(r, "base"))) ?? new Dictionary<string, object>() : new Dictionary<string, object>();
                var v = DataUtils.MergeData(baseRec, Get(r, "value") ?? Get(r, "set"));
                var valueDoc = v as Dictionary<string, object>;
                if (valueDoc == null) { Bad("value/set object required"); continue; }

                if (file == "bonds")
                {
                    if (Truthy(Get(r, "base")) && Get(Get(outData, "bonds"), WireStr(Get(r, "base"))) == null)
                    {
                        Bad("bond base missing", "PLUGIN_DATA_REFERENCE");
                        continue;
                    }
                    // [ASSUMED] 紧凑元数据上限：最多 16 个 1..100 的升序阈值，展示顺序有限。
                    var thresholds = Get(valueDoc, "thresholds") as List<object>;
                    bool thresholdsOk = thresholds != null && thresholds.Count > 0 && thresholds.Count <= 16;
                    if (thresholdsOk)
                        for (int i = 0; i < thresholds.Count; i++)
                        {
                            var n = thresholds[i];
                            if (!IsInt(n) || (double)n < 1 || (double)n > 100 || (i > 0 && (double)n <= Convert.ToDouble(thresholds[i - 1])))
                            { thresholdsOk = false; break; }
                        }
                    string countMode = Get(valueDoc, "countMode") as string ?? "BOARD";
                    bool isCoreOk = !valueDoc.ContainsKey("isCore") || Get(valueDoc, "isCore") is bool;
                    bool orderOk = !valueDoc.ContainsKey("identifier") || Get(valueDoc, "identifier") == null || IsNum(Get(valueDoc, "identifier"));
                    orderOk = orderOk && (!valueDoc.ContainsKey("bondOrder") || Get(valueDoc, "bondOrder") == null || IsNum(Get(valueDoc, "bondOrder")));
                    if (!(Get(valueDoc, "name") is string name && name.Length > 0)
                        || !(Get(valueDoc, "desc") is string)
                        || !thresholdsOk
                        || (countMode != "BOARD" && countMode != "BOARD_AND_DECK" && countMode != "BOARD_ALL_CHESS")
                        || !isCoreOk || !orderOk)
                    {
                        Bad("name, desc, ascending positive thresholds, countMode, isCore and numeric order required");
                        continue;
                    }
                    // [ASSUMED] 光有数据没有行为；行为来自 DSL 备战规格与成员天赋 / 脚本套件。
                    string effectId = Get(valueDoc, "effectId") as string ?? (id.StartsWith("bond_x_", StringComparison.Ordinal)
                        ? "effect_x_" + id.Substring("bond_x_".Length)
                        : id);
                    var effects = (Dictionary<string, object>)Get(outData, "effects");
                    if (effects != null && !effects.ContainsKey(effectId))
                    {
                        if (!DataUtils.RecordId(effectId, pluginId, "effect_x"))
                        {
                            Bad("effect outside plugin namespace", "PLUGIN_RECORD_ID");
                            continue;
                        }
                        effects[effectId] = KitShared.M("effectId", effectId, "name", name, "desc", Get(valueDoc, "desc"),
                            "buffs", new List<object>(), "params", new Dictionary<string, object>(StringComparer.Ordinal));
                    }
                    var rec = KitShared.M(
                        "identifier", 10000.0, "bondOrder", 10000.0, "isCore", false,
                        "bondType", Equals(Get(valueDoc, "isCore"), true) ? "SEASON" : "REGULAR", "iconId", id,
                        "countMode", "BOARD", "thresholdTemplate", "count_threshold_upward", "maxCount", null,
                        "bb", new Dictionary<string, object>(StringComparer.Ordinal),
                        "bbStr", new Dictionary<string, object>(StringComparer.Ordinal),
                        "layerMilestones", new List<object>(), "effectDescParams", new List<object>(),
                        "members", new List<object>(), "visibleMembers", new List<object>());
                    foreach (var kv in valueDoc) rec[kv.Key] = kv.Value;
                    rec["bondId"] = id;
                    rec["effectId"] = effectId;
                    rec["activeCount"] = ((List<object>)Get(valueDoc, "thresholds"))[0];
                    rec["countsHand"] = Equals(Get(valueDoc, "countMode"), "BOARD_AND_DECK");
                    rec["countsGoldenOnly"] = Equals(Get(valueDoc, "countMode"), "BOARD_ALL_CHESS");
                    if (table != null) table[id] = rec;
                }
                else
                {
                    // 完整物品只用既有的 buff 解释器，绝不隐藏一种新的行为名。
                    var known = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var itRaw in (Get(data, "items") as Dictionary<string, object> ?? new()).Values)
                        foreach (var b in Get(itRaw, "buffs") as List<object> ?? new List<object>())
                            known.Add(WireStr(Get(b, "key")) + ":" + WireStr(Get(Get(b, "bbStr"), "key")));
                    var buffs = Get(valueDoc, "buffs") as List<object>;
                    string itemType = Get(valueDoc, "itemType") as string;
                    bool ok = Truthy(Get(valueDoc, "name"))
                        && (itemType == "EQUIP" || itemType == "TRAP")
                        && IsInt(Get(valueDoc, "tier")) && (double)Get(valueDoc, "tier") >= 1 && (double)Get(valueDoc, "tier") <= 6
                        && IsNum(Get(valueDoc, "price")) && (double)Get(valueDoc, "price") >= 0
                        && buffs != null && buffs.Count > 0
                        && buffs.All(b => known.Contains(WireStr(Get(b, "key")) + ":" + WireStr(Get(Get(b, "bbStr"), "key"))));
                    if (!ok) { Bad("complete item needs name, type, tier, price and supported buffs"); continue; }
                    var rec = new Dictionary<string, object>(valueDoc, StringComparer.Ordinal) { ["id"] = id };
                    var items = Get(outData, "items") as Dictionary<string, object>;
                    if (items != null) items[id] = rec;
                }
            }
            return KitShared.M("data", problems.Count > 0 ? data : outData, "problems", problems);
        }

        static Dictionary<string, object> ExpandPlain(object data, object records, Dictionary<string, object> opts)
        {
            string pluginId = opts.TryGetValue("pluginId", out var pid) ? pid as string : null;
            var validateDsl = opts.TryGetValue("validateDsl", out var dslValidator)
                ? dslValidator as Func<object, Dictionary<string, object>, Dictionary<string, object>> : null;
            return Records.ExpandRecords(data, records, pluginId, validateDsl);
        }

        /// <summary>成员以 chess 为准（包括对官方棋子的补丁）。</summary>
        public static Dictionary<string, object> ReconcilePluginBonds(Dictionary<string, object> data)
        {
            var bonds = Get(data, "bonds") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var ids = bonds.Keys.Where(id => id.StartsWith("bond_x_", StringComparison.Ordinal)).ToList();
            if (ids.Count == 0) return data;
            var outData = new Dictionary<string, object>(data, StringComparer.Ordinal);
            var outBonds = new Dictionary<string, object>(bonds, StringComparer.Ordinal);
            outData["bonds"] = outBonds;
            foreach (var id in ids)
            {
                var members = new List<object>();
                var visible = new List<object>();
                foreach (var cRaw in (Get(data, "chess") as Dictionary<string, object> ?? new()).Values)
                {
                    if (!(cRaw is Dictionary<string, object> c) || Truthy(Get(c, "isGolden"))) continue;
                    if (!(Get(c, "bonds") is List<object> cBonds) || !cBonds.Contains(id)) continue;
                    members.Add(Get(c, "chessId"));
                    if (Truthy(Get(c, "visible"))) visible.Add(Get(c, "chessId"));
                }
                var rec = new Dictionary<string, object>(bonds[id] as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal)
                {
                    ["members"] = members,
                    ["visibleMembers"] = visible,
                };
                outBonds[id] = rec;
            }
            return outData;
        }

        /// <summary>
        /// 服务器侧的准入扩展：官方上限用完以后，新干员的有限、非步进技能标量走 ±1e9 的系统上限。
        /// 传入的 `options` 是 `ValidateOptions`（kitExists / vanilla / owners / validateDsl）。
        /// </summary>
        public static List<object> ValidateGameplayData(Dictionary<string, object> data, ValidateOptions options)
        {
            var problems = Validate.ValidateData(data, options);
            if (options?.vanilla == null || !problems.Any(p => Equals(Get(p, "code"), "PLUGIN_DATA_BOUND"))) return problems;
            OfficialBounds.Remember(options.vanilla);
            var checkedData = (Dictionary<string, object>)DataUtils.Clone(data);
            var boundedPaths = new HashSet<string>(problems.Where(p => Equals(Get(p, "code"), "PLUGIN_DATA_BOUND"))
                .Select(p => WireStr(Get(p, "path"))), StringComparer.Ordinal);
            var admitted = new HashSet<string>(StringComparer.Ordinal);

            void Skill(object sObj, string path)
            {
                if (!(sObj is Dictionary<string, object> s) || !(Get(s, "bb") is Dictionary<string, object> bb)) return;
                foreach (var key in bb.Keys.ToList())
                {
                    var value = bb[key];
                    if (OfficialBounds.BbMax(key) != null || PluginLimits.IsStepKey(key)
                        || !(value is double dv) || double.IsNaN(dv) || double.IsInfinity(dv)
                        || Math.Abs(dv) > 1e9 || !boundedPaths.Contains(path + ".bb." + key)) continue;
                    bb[key] = 0.0;
                    admitted.Add(path + ".bb." + key);
                }
            }

            void Form(object f, string path)
            {
                if (!(f is Dictionary<string, object> fd)) return;
                Skill(Get(fd, "skill"), path + ".skill");
                if (Get(fd, "skills") is List<object> skills)
                    for (int i = 0; i < skills.Count; i++) Skill(skills[i], path + ".skills[" + i + "]");
            }

            foreach (var kv in Get(checkedData, "chess") as Dictionary<string, object> ?? new Dictionary<string, object>())
                if (Get(kv.Value, "charId") is string charId && charId.StartsWith("char_x_", StringComparison.Ordinal))
                    Form(kv.Value, "chess." + kv.Key);
            foreach (var kv in Get(Get(checkedData, "backups"), "units") as Dictionary<string, object> ?? new Dictionary<string, object>())
                if (kv.Key.StartsWith("char_x_", StringComparison.Ordinal))
                    foreach (var fkv in Get(kv.Value, "forms") as Dictionary<string, object> ?? new Dictionary<string, object>())
                        Form(fkv.Value, "backups.units." + kv.Key + ".forms." + fkv.Key);

            if (admitted.Count == 0) return problems;
            var remaining = problems.Where(p => !Equals(Get(p, "code"), "PLUGIN_DATA_BOUND")
                || !admitted.Contains(WireStr(Get(p, "path")))).ToList();
            return remaining.Count > 0 ? remaining : Validate.ValidateData(checkedData, options);
        }

        /// <summary>DIY 召唤物住在 backups.tokens 的按训练状态变体里（DATA §18），不是商店 token 表。</summary>
        public static Dictionary<string, object> ReconcilePluginTokens(Dictionary<string, object> data)
        {
            var unitsTable = Get(Get(data, "backups"), "units") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var units = unitsTable.Values.Where(u => Get(u, "charId") is string cid && cid.StartsWith("char_x_", StringComparison.Ordinal)
                && (Get(u, "forms") as Dictionary<string, object> ?? new()).Values.Any(f => (Get(f, "tokens") as List<object> ?? new()).Count > 0)).ToList();
            if (units.Count == 0) return data;
            var outData = (Dictionary<string, object>)DataUtils.Clone(data);
            foreach (var uRaw in units)
            {
                var u = (Dictionary<string, object>)uRaw;
                string charId = WireStr(Get(u, "charId"));
                foreach (var fkv in (Get(u, "forms") as Dictionary<string, object> ?? new()))
                {
                    string status = fkv.Key;
                    var original = fkv.Value as Dictionary<string, object>;
                    var tokens = Get(original, "tokens") as List<object> ?? new List<object>();
                    foreach (var idObj in tokens)
                    {
                        string id = WireStr(idObj);
                        var token = Get(Get(outData, "tokens"), id) as Dictionary<string, object>;
                        if (token == null) continue;
                        // [ASSUMED] 不同的 id 让一个 token 同时服务商店棋子和 DIY 单位；完整 id 保留在变体里。
                        string prefix = charId.StartsWith("char_x_", StringComparison.Ordinal)
                            ? "token_x_" + charId.Substring("char_x_".Length)
                            : "token_x_" + charId;
                        prefix = prefix.Substring(0, Math.Min(35, prefix.Length));
                        string alias = prefix + "_diy_" + Sha256.Sha256Hex(
                            Encoding.UTF8.GetBytes(charId + "\0" + id)).Substring(0, 24);
                        var backups = (Dictionary<string, object>)Get(outData, "backups");
                        var backupTokens = Get(backups, "tokens") as Dictionary<string, object>;
                        if (backupTokens == null)
                        {
                            backupTokens = new Dictionary<string, object>(StringComparer.Ordinal);
                            backups["tokens"] = backupTokens;
                        }
                        if (!backupTokens.ContainsKey(alias))
                        {
                            var clone = (Dictionary<string, object>)DataUtils.Clone(token);
                            clone["tokenId"] = alias;
                            clone["variants"] = new Dictionary<string, object>(StringComparer.Ordinal);
                            backupTokens[alias] = clone;
                        }
                        var variants = Get(token, "variants") as Dictionary<string, object> ?? new Dictionary<string, object>();
                        var candidates = variants.Where(kv => kv.Key.EndsWith("@" + status, StringComparison.Ordinal)).ToList();
                        string chessId = Get(original, "chessId") as string;
                        if (chessId == null)
                        {
                            double equip = Get(Get(original, "status"), "equipLevel") is double eq ? eq : 0;
                            foreach (var cRaw in (Get(outData, "chess") as Dictionary<string, object> ?? new()).Values)
                                if (cRaw is Dictionary<string, object> c && Equals(Get(c, "charId"), charId)
                                    && Equals(Get(c, "isGolden"), equip > 0))
                                { chessId = Get(c, "chessId") as string; break; }
                        }
                        // [ASSUMED] 唯一的状态变体胜出；没有状态匹配时用这个形态的 chess 变体，再回落到完整 base。
                        object variant;
                        if (candidates.Count == 1) variant = candidates[0].Value;
                        else if (candidates.Count == 0) variant = Get(Get(token, "variants"), chessId) ?? token;
                        else variant = token;
                        var aliasVariants = (Dictionary<string, object>)Get(backupTokens[alias], "variants");
                        var variantClone = (Dictionary<string, object>)DataUtils.Clone(variant);
                        variantClone["tokenId"] = alias;
                        if (variantClone.TryGetValue("sources", out var sources) && sources != null) { /* 保留 */ }
                        else variantClone["sources"] = new List<object> { "skill" };
                        aliasVariants[charId + "@" + status] = variantClone;

                        var form = (Dictionary<string, object>)Get(Get(Get(Get(outData, "backups"), "units"), charId), "forms");
                        var formRec = (Dictionary<string, object>)Get(form, status);
                        formRec["tokens"] = Replaced(Get(formRec, "tokens") as List<object>, id, alias);
                        formRec["displayTokens"] = Replaced(Get(formRec, "displayTokens") as List<object>, id, alias);
                        foreach (var s in Get(formRec, "skills") as List<object> ?? new List<object>())
                            if (s is Dictionary<string, object> sd && Equals(Get(sd, "overrideTokenKey"), id))
                                sd["overrideTokenKey"] = alias;
                        foreach (var t in Get(formRec, "talents") as List<object> ?? new List<object>())
                            if (t is Dictionary<string, object> td && Equals(Get(td, "tokenKey"), id))
                                td["tokenKey"] = alias;
                    }
                }
            }
            return outData;
        }

        static List<object> Replaced(List<object> list, string from, string to)
            => (list ?? new List<object>()).Select(x => Equals(x, from) ? (object)to : x).ToList();

        static string WireStr(object v) => v as string ?? (v == null ? "" : DataUtils.JsString(v));
    }
}
