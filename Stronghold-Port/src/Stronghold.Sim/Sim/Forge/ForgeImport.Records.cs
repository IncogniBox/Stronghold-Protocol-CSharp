// Stronghold.Sim / Forge/ForgeImport.Records.cs
//
// 逐行移植自原工程 server/plugins/forgeRecords.js（第 668 批，forge 第二批之一）：
//   * `rewriteForgeIds(value, ids, field)` —— 只在精确 id 字面量上改名（文件 / 名字 / 描述类字段跳过，
//     逗号分隔的黑板串逐段查表，`variants` 的**键**也改名）；
//   * `planForgeRecords({ read, table, allocate, skip, assume })` —— 先声明 bonds / items / bands / effects /
//     garrisons / tokens / traits 里的新记录，再把它们逐个映射成插件记录；不认识的字段按原版理由跳过。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>导入报告的 `skip` / `assume` 回调（原版 `skip(path, zh, en, code, kind, extra)`）。</summary>
    public sealed class ForgePlanCtx
    {
        public Action<string, string, string, string, string, Dictionary<string, object>> SkipFn;
        public Action<string, string, string> AssumeFn;

        public void Skip(string path, string zh, string en, string code = null, string kind = null,
            Dictionary<string, object> extra = null)
            => SkipFn?.Invoke(path, zh, en, code, kind, extra);

        public void Assume(string what, string zh, string en) => AssumeFn?.Invoke(what, zh, en);
    }

    /// <summary>`planForgeRecords` 的返回值：`{ records, ids, handled, additions }`。</summary>
    public sealed class ForgeRecordsPlan
    {
        /// <summary>`[{ file, id, value, base? }]`（写入顺序）。</summary>
        public List<Dictionary<string, object>> records = new List<Dictionary<string, object>>();
        public Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
        public HashSet<string> handled = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>表名 → `{ 原 id: 记录 }`（原版 `Map&lt;file, {[id]: r}&gt;`）。</summary>
        public Dictionary<string, Dictionary<string, object>> additions =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
    }

    public static partial class ForgeImport
    {
        static readonly Dictionary<string, string> RECORD_PREFIX = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["bonds"] = "bond_x", ["items"] = "item_x", ["bands"] = "band_x", ["effects"] = "effect_x",
            ["garrisons"] = "garrison_x", ["tokens"] = "token_x", ["traits"] = "garrison_x",
        };
        static readonly Dictionary<string, string> RECORD_KEY = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["bonds"] = "bondId", ["items"] = "id", ["bands"] = "bandId", ["effects"] = "effectId",
            ["garrisons"] = "garrisonId", ["tokens"] = "tokenId", ["traits"] = "garrisonId",
        };
        static readonly HashSet<string> REWRITE_SKIP_FIELDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "file", "name", "desc", "descRaw", "effectDesc", "effectDescRaw", "note", "flavor", "key",
            "effectKey", "effectType",
        };
        static readonly HashSet<string> BOND_DROP_KINDS = new HashSet<string>(StringComparer.Ordinal)
        { "garrisons", "traits", "bonds", "bands", "items", "tokens" };
        static readonly HashSet<string> GRANT_EFFECTS = new HashSet<string>(StringComparer.Ordinal)
        { "custom_grant_item_on_acquire", "custom_grant_item_on_sell" };
        static readonly HashSet<string> GRANT_EVENTS = new HashSet<string>(StringComparer.Ordinal)
        { "SERVER_GAIN", "SERVER_CHESS_SOLD" };

        static bool IsInteger(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);

        /// <summary>JS 对象属性键的字符串化（`r[key]` / `Object.keys` 用的那个）。</summary>
        static string PropKey(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            if (v == null) return "null";
            if (v is List<object>) return "[object Array]";
            return "[object Object]";
        }

        /// <summary>`rewriteForgeIds(value, ids, field)`：字符串里的**精确 id**改名；`variants` 的键也改名。</summary>
        public static object RewriteForgeIds(object value, Dictionary<string, string> ids, string field = "")
        {
            if (value is string s)
            {
                if (REWRITE_SKIP_FIELDS.Contains(field)) return s;
                if (ids.TryGetValue(s, out var to)) return to;
                if (!s.Contains(',')) return s;
                return string.Join(",", s.Split(',').Select(id =>
                {
                    string t = id.Trim();
                    return ids.TryGetValue(t, out var mapped) ? mapped : id;
                }));
            }
            if (value is List<object> list) return list.Select(v => RewriteForgeIds(v, ids, field)).ToList();
            if (IsObj(value))
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)value)
                {
                    string key = field == "variants" && ids.TryGetValue(kv.Key, out var renamed) ? renamed : kv.Key;
                    outp[key] = RewriteForgeIds(kv.Value, ids, kv.Key);
                }
                return outp;
            }
            return value;
        }

        /// <summary>`planForgeRecords({ read, table, allocate, skip, assume })`。</summary>
        public static ForgeRecordsPlan PlanForgeRecords(
            Func<string, Dictionary<string, object>> read,
            Func<string, Dictionary<string, object>> table,
            Func<string, string, string> allocate,
            ForgePlanCtx ctx)
        {
            var plan = new ForgeRecordsPlan();
            var records = plan.records;
            var ids = plan.ids;
            var handled = plan.handled;
            var additions = plan.additions;

            var maps = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var file in RECORD_PREFIX.Keys) maps[file] = read(file) ?? new Dictionary<string, object>(StringComparer.Ordinal);

            var knownBuffs = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in (table("effects") ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                foreach (var b in Get(e, "buffs") as List<object> ?? new List<object>())
                    knownBuffs.Add(KeyOf(b, "key"));
            var knownGarrisons = new HashSet<string>(StringComparer.Ordinal);
            foreach (var g in (table("garrisons") ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                knownGarrisons.Add(KeyOf(g, "effectKey"));
            var itemBuffs = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in (table("items") ?? new Dictionary<string, object>(StringComparer.Ordinal)).Values)
                foreach (var b in Get(e, "buffs") as List<object> ?? new List<object>())
                    itemBuffs.Add(TemplateKey(Get(b, "key")) + ":" + (Get(Get(b, "bbStr"), "key") is string bbk ? bbk : ""));

            void Reject(string file, string id, string field, string reason)
            {
                string kind = BOND_DROP_KINDS.Contains(file)
                    ? (file == "garrisons" || file == "traits" ? "traits" : file)
                    : null;
                ctx.Skip(file + ":" + id + "#" + field, reason, reason, null, kind);
            }

            foreach (var kvFile in maps)
            {
                string file = kvFile.Key;
                var map = kvFile.Value;
                var tableForFile = table(file);
                foreach (var kv in map)
                {
                    string id = kv.Key;
                    object raw = kv.Value;
                    if (tableForFile != null && tableForFile.ContainsKey(id)) continue;
                    handled.Add(file + ":" + id);
                    if (!IsObj(raw))
                    {
                        Reject(file, id, "record", "Record must be an object.");
                        continue;
                    }
                    var r = (Dictionary<string, object>)BattleUtil.Clone(raw);
                    string target = file == "traits" ? "garrisons" : file;
                    object baseVal = Get(r, "base") ?? Get(r, "effectRef");

                    var bb = Get(r, "bb");
                    var bbStr = Get(r, "bbStr");
                    if (target == "garrisons" && GRANT_EFFECTS.Contains(Get(r, "effectKey") as string)
                        && GRANT_EVENTS.Contains(Get(r, "eventType") as string)
                        && IsInteger(Get(bb, "count"))
                        && (double)Get(bb, "count") >= 1 && (double)Get(bb, "count") <= 10
                        && Get(bbStr, "item") is string)
                    {
                        r["effectKey"] = "SERVER_GAIN_EQUIP";
                        r["effectType"] = "SERVER_GAIN_EQUIP";
                        var nextBbStr = new Dictionary<string, object>(
                            bbStr as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal)
                        { ["chess"] = Get(bbStr, "item") };
                        nextBbStr.Remove("item");
                        r["bbStr"] = nextBbStr;
                    }

                    if (target == "garrisons")
                    {
                        string effectKey = !r.ContainsKey("effectKey") || r["effectKey"] == null ? null : PropKey(r["effectKey"]);
                        if (effectKey == null)
                        {
                            var targetTable = table(target);
                            object fallbackRec = baseVal != null && targetTable != null ? Get(targetTable, PropKey(baseVal)) : null;
                            effectKey = IsObj(fallbackRec) ? KeyOf(fallbackRec, "effectKey") : "\0undefined";
                        }
                        if (!knownGarrisons.Contains(effectKey))
                        {
                            string shown = Get(r, "effectKey") == null ? "(missing effectKey)" : JsStr(Get(r, "effectKey"));
                            Reject(file, id, "effectKey", "No faithful mapping for " + shown + "; requires a DSL talent or sandbox script kit.");
                            continue;
                        }
                    }
                    if (file == "bands")
                    {
                        var bandsTable = table("bands");
                        if (!Truthy(baseVal) || bandsTable == null || !Truthy(Get(bandsTable, PropKey(baseVal))))
                        {
                            var keys = (Get(r, "buffs") as List<object> ?? new List<object>())
                                .Select(b => JsStr(Get(b, "key")));
                            Reject(file, id, "base/effectRef",
                                "Band requires an official behavior base; unsupported buffs: " + string.Join(", ", keys) + ".");
                            continue;
                        }
                    }
                    if (file == "items" && !Truthy(baseVal))
                    {
                        var buffs = Get(r, "buffs") as List<object>;
                        bool bad = buffs == null || buffs.Count == 0
                            || buffs.Any(b => !itemBuffs.Contains(TemplateKey(Get(b, "key")) + ":" + (Get(Get(b, "bbStr"), "key") is string k ? k : "")));
                        if (bad)
                        {
                            var shown = (buffs ?? new List<object>())
                                .Where(b => !itemBuffs.Contains(TemplateKey(Get(b, "key")) + ":" + (Get(Get(b, "bbStr"), "key") is string k ? k : "")))
                                .Select(b => TemplateKey(Get(b, "key")) + "/" + (Get(Get(b, "bbStr"), "key") is string k ? k : ""));
                            string list = string.Join(", ", shown);
                            Reject(file, id, "buffs",
                                "Unsupported item buffs: " + (list.Length > 0 ? list : "(missing buffs)") + "; needs an official effectRef.");
                            continue;
                        }
                    }
                    if (file == "effects")
                    {
                        var bad = (Get(r, "buffs") as List<object> ?? new List<object>())
                            .Where(b => !knownBuffs.Contains(KeyOf(b, "key"))).ToList();
                        if (bad.Count > 0)
                        {
                            Reject(file, id, "buffs", "Unsupported effect keys: "
                                + string.Join(", ", bad.Select(b => JsStr(Get(b, "key")))) + ".");
                            continue;
                        }
                    }
                    if (file == "tokens" && (!IsObj(Get(r, "stats")) || !(Get(r, "rangeGrid") is List<object>)))
                    {
                        Reject(file, id, "stats/rangeGrid", "Complete token stats and rangeGrid required.");
                        continue;
                    }
                    if (file == "bonds")
                    {
                        if (!(Get(r, "thresholds") is List<object> thresholds) || thresholds.Count == 0)
                        {
                            Reject(file, id, "thresholds", "Bond thresholds are required.");
                            continue;
                        }
                        var buffs = Get(r, "buffs") as List<object>;
                        var rbb = Get(r, "bb");
                        bool bbNonEmpty = Truthy(rbb) && rbb is Dictionary<string, object> rb && rb.Count > 0;
                        if ((buffs != null && buffs.Count > 0) || bbNonEmpty)
                        {
                            ctx.Skip("bonds:" + id + "#behavior",
                                "Bond metadata imported; custom behavior requires DSL or a script kit.",
                                "Bond metadata imported; unmapped behavior fields: buffs ("
                                + string.Join(", ", (buffs ?? new List<object>()).Select(b =>
                                    Get(b, "bbStr") is Dictionary<string, object> bs && bs.ContainsKey("key") ? JsStr(bs["key"]) : JsStr(Get(b, "key"))))
                                + "), bb (" + string.Join(", ", (rbb as Dictionary<string, object> ?? new Dictionary<string, object>()).Keys)
                                + "). Supply DSL or a script kit.");
                        }
                        r.Remove("buffs");
                        r["members"] = new List<object>();
                        r["visibleMembers"] = new List<object>();
                        string effectId = allocate("effect_x", "bond_" + id);
                        r["effectId"] = effectId;
                        records.Add(KitShared.M("file", "effects", "id", effectId, "value", KitShared.M(
                            "effectId", effectId, "name", Get(r, "name"), "desc", Get(r, "desc") ?? "",
                            "buffs", new List<object>(), "params", new Dictionary<string, object>(StringComparer.Ordinal))));
                        if (Get(r, "desc") == null) r["desc"] = "";
                        if (Get(r, "countMode") == null) r["countMode"] = "BOARD";
                    }

                    string mapped = allocate(RECORD_PREFIX[file], id);
                    ids[id] = mapped;
                    r[RECORD_KEY[file]] = mapped;
                    r.Remove("base");

                    if (file == "items")
                    {
                        var effectsTable = table("effects");
                        var rEffectId = Get(r, "effectId");
                        bool official = effectsTable != null && rEffectId != null
                            && Truthy(Get(effectsTable, PropKey(rEffectId)));
                        bool inPack = rEffectId != null && maps["effects"].ContainsKey(PropKey(rEffectId));
                        if (!official && !inPack)
                        {
                            ctx.Assume("item-effect", "缺少的物品效果由该物品已有的受支持 buff 构成。",
                                "Missing item effects are built only from the item’s supported buffs.");
                            string eid = allocate("effect_x", "item_" + id);
                            r["effectId"] = eid;
                            records.Add(KitShared.M("file", "effects", "id", eid, "value", KitShared.M(
                                "effectId", eid, "name", Get(r, "name"), "desc", Get(r, "desc") ?? "",
                                "buffs", Get(r, "buffs"),
                                "params", Get(r, "params") ?? new Dictionary<string, object>(StringComparer.Ordinal))));
                        }
                    }
                    if (file == "tokens")
                    {
                        ctx.Skip("tokens:" + id + "#behavior", "Token data imported; spawning and custom behavior require a kit.",
                            "Token data imported; spawning and custom behavior require a kit.");
                    }
                    var rec = KitShared.M("file", target, "id", mapped, "value", r);
                    if (Truthy(baseVal)) rec["base"] = baseVal;
                    records.Add(rec);
                    if (!additions.TryGetValue(target, out var add)) additions[target] = add = new Dictionary<string, object>(StringComparer.Ordinal);
                    add[id] = r;
                }
            }
            return plan;
        }

        /// <summary>Set 里的值：属性缺失按 JS 的 `undefined`，显式 null 记成 null。</summary>
        static string KeyOf(object obj, string key)
        {
            if (obj is Dictionary<string, object> d)
            {
                if (!d.ContainsKey(key)) return "\0undefined";
                var v = d[key];
                return v == null ? "\0null" : PropKey(v);
            }
            return "\0undefined";
        }

        /// <summary>模板串 `${v}`：缺失（undefined）/ null / 值三种。</summary>
        static string TemplateKey(object v)
        {
            if (v is string s) return s;
            if (v == null) return "undefined";
            return PropKey(v);
        }
    }
}
