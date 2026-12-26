// Stronghold.Sim / WorkshopI18nVoice.cs
//
// 逐行移植自原工程 shared/workshop.js 的第二组纯函数：包 i18n 声明的解析与合并、语音索引、试玩直送索引、
// 包 id 仲裁序。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopI18nVoice
    {
        /// <summary>`undefined` 的哨兵（entries 缺省与显式 null 的文案不同）。</summary>
        public static readonly object Undefined = new object();

        static readonly List<string> VOICE_LANGS = new List<string> { "cn", "jp", "en", "kr" };
        const string DEFAULT_VOICE_LANG = "jp";
        public const string WORKSHOP_MEDIA_PREFIX = "/workshop-assets/";

        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static string JsTypeof(object v)
        {
            if (v == null) return "object";
            if (v is double) return "number";
            if (v is string) return "string";
            if (v is bool) return "boolean";
            if (v is List<object>) return "array";
            return "object";
        }

        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

        /// <summary>叠加层唯一的仲裁序：包 id 字典序最小者赢。</summary>
        public static int ByPackId(object a, object b)
        {
            var c = string.CompareOrdinal(JsStr(Get(a, "id")), JsStr(Get(b, "id")));
            return c < 0 ? -1 : c > 0 ? 1 : 0;
        }

        // ---- i18n ----

        /// <summary>包 i18n 声明摊平成 `lang → { pack, file }`，撞车的进 overridden。</summary>
        public static Dictionary<string, object> ParsePackI18n(object packs)
        {
            var langs = new Dictionary<string, object>(StringComparer.Ordinal);
            var overridden = new List<object>();
            var list = (packs as List<object> ?? new List<object>())
                .Where(p => p is Dictionary<string, object> && Json.Truthy(Get(p, "id")))
                .OrderBy(p => JsStr(Get(p, "id")), StringComparer.Ordinal)
                .ToList();
            foreach (var pack in list)
            {
                var packId = Get(pack, "id");
                var decl = Get(pack, "i18n") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var lang in decl.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    var file = decl[lang];
                    if (!(file is string fs) || fs.Length == 0) continue;
                    if (langs.TryGetValue(lang, out var holderObj))
                    {
                        var holder = (Dictionary<string, object>)holderObj;
                        var holderId = holder["pack"];
                        overridden.Add(KitShared.M("pack", packId, "lang", lang, "definedBy", holderId,
                            "reason", "i18n[\"" + lang + "\"] is already contributed by pack \"" + JsStr(holderId)
                                + "\" — the pack with the smaller id keeps it (DESIGN §28.3). Drop this file, or let \""
                                + JsStr(holderId) + "\" drop it"));
                        continue;
                    }
                    langs[lang] = KitShared.M("pack", packId, "file", fs);
                }
            }
            return KitShared.M("langs", langs, "overridden", overridden);
        }

        /// <summary>把包词条并进已有语言文件：已有键绝不覆盖，冲突逐条报告。</summary>
        public static Dictionary<string, object> MergeWorkshopI18n(object baseObj, object entries, string pack = "", string lang = "")
        {
            if (!ReferenceEquals(entries, Undefined) && !IsPlainObj(entries))
                return Fail("I18N_BAD_FILE", "i18n[\"" + lang + "\"] must be a JSON object of { \"<msgid>\": \"<translation>\" } (got "
                    + (entries is List<object> ? "an array" : JsTypeof(entries)) + ")");
            var clean = entries is Dictionary<string, object> cd ? cd : new Dictionary<string, object>(StringComparer.Ordinal);
            var added = new List<object>();
            var conflicts = new List<object>();
            int skippedSame = 0;
            foreach (var key in clean.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var value = clean[key];
                if (key.Length == 0 || key.StartsWith("_", StringComparison.Ordinal))
                    return Fail("I18N_BAD_KEY", "i18n[\"" + lang + "\"]: \"" + key
                        + "\" is not a valid msgid (a non-empty key that does not start with \"_\" — the \"_\"-prefixed keys are a language file's metadata block)");
                if (!(value is string vs))
                    return Fail("I18N_BAD_VALUE", "i18n[\"" + lang + "\"]: \"" + key + "\" must map to a string (got "
                        + (value is List<object> ? "an array" : JsTypeof(value))
                        + ") — t() would print the raw value, and the broken interface could never be traced back to this pack");
                var official = Get(baseObj, key);
                if (official is string os)
                {
                    if (os == vs) skippedSame++;
                    else conflicts.Add(KitShared.M("pack", pack, "lang", lang, "key", key, "official", os, "packValue", vs));
                    continue;
                }
                added.Add(key);
            }
            var merged = new Dictionary<string, object>(StringComparer.Ordinal);
            if (baseObj is Dictionary<string, object> bd) foreach (var kv in bd) merged[kv.Key] = kv.Value;
            foreach (var k in added) merged[(string)k] = clean[(string)k];
            return KitShared.M("ok", true, "merged", merged, "added", added, "conflicts", conflicts, "skippedSame", (double)skippedSame);
        }

        /// <summary>遍历每个声明的语种，读包文件并合并（读盘由调用方注入）。</summary>
        public static Dictionary<string, object> WorkshopI18nFiles(object packs,
            Func<string, string, object> readFile, Func<string, object> readBase)
        {
            var parsed = ParsePackI18n(packs);
            var langs = (Dictionary<string, object>)parsed["langs"];
            var files = new Dictionary<string, object>(StringComparer.Ordinal);
            var added = new Dictionary<string, object>(StringComparer.Ordinal);
            var conflicts = new List<object>(parsed["overridden"] as List<object> ?? new List<object>());
            var skippedSame = new Dictionary<string, object>(StringComparer.Ordinal);
            var errors = new List<object>();
            foreach (var lang in langs.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
            {
                var holder = (Dictionary<string, object>)langs[lang];
                var packId = JsStr(holder["pack"]);
                var file = (string)holder["file"];
                var entries = readFile(packId, file);
                if (entries == null)
                {
                    errors.Add(KitShared.M("pack", holder["pack"], "lang", lang, "code", "I18N_BAD_FILE",
                        "reason", "i18n[\"" + lang + "\"] names \"" + file + "\", which is not a readable JSON object inside the pack"));
                    continue;
                }
                var merged = MergeWorkshopI18n(readBase(lang), entries, packId, lang);
                if (!(merged["ok"] is bool ok && ok))
                {
                    errors.Add(KitShared.M("pack", holder["pack"], "lang", lang, "code", merged["error"], "reason", merged["detail"]));
                    continue;
                }
                files[lang] = merged["merged"];
                var addedKeys = merged["added"] as List<object> ?? new List<object>();
                if (addedKeys.Count > 0)
                {
                    if (!added.TryGetValue(packId, out var listObj))
                    {
                        listObj = new List<object>();
                        added[packId] = listObj;
                    }
                    var list = (List<object>)listObj;
                    foreach (var k in addedKeys) list.Add(lang + ":" + (string)k);
                }
                foreach (var c in (List<object>)merged["conflicts"]) conflicts.Add(c);
                if (merged["skippedSame"] is double n && n != 0) skippedSame[lang] = n;
            }
            foreach (var listObj in added.Values)
                ((List<object>)listObj).Sort((a, b) => string.CompareOrdinal((string)a, (string)b));
            return KitShared.M("files", files, "added", added, "conflicts", conflicts, "skippedSame", skippedSame, "errors", errors);
        }

        // ---- 语音 ----

        /// <summary>包贡献的语音：`{ charId: { slot: [url, …] } }`（按包 id 排序后合并）。</summary>
        public static Dictionary<string, object> WorkshopVoiceIndex(object packs, string prefix = WORKSHOP_MEDIA_PREFIX, string lang = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var list = (packs as List<object> ?? new List<object>())
                .Where(p => Json.Truthy(Get(p, "id")) && Get(p, "id") is string)
                .OrderBy(p => (string)Get(p, "id"), StringComparer.Ordinal)
                .ToList();
            foreach (var pack in list)
            {
                var packId = (string)Get(pack, "id");
                Dictionary<string, object> table;
                if (lang == null) table = Get(pack, "voices") as Dictionary<string, object>;
                else table = Get(Get(pack, "voiceLangs"), lang) as Dictionary<string, object>;
                if (table == null) continue;
                foreach (var charKv in table)
                {
                    if (!(charKv.Value is Dictionary<string, object> slots)) continue;
                    foreach (var slotKv in slots)
                    {
                        if (!(slotKv.Value is List<object> files) || files.Count == 0) continue;
                        if (!outp.TryGetValue(charKv.Key, out var bySlotObj))
                        {
                            bySlotObj = new Dictionary<string, object>(StringComparer.Ordinal);
                            outp[charKv.Key] = bySlotObj;
                        }
                        var bySlot = (Dictionary<string, object>)bySlotObj;
                        if (!bySlot.TryGetValue(slotKv.Key, out var urlsObj))
                        {
                            urlsObj = new List<object>();
                            bySlot[slotKv.Key] = urlsObj;
                        }
                        var urls = (List<object>)urlsObj;
                        foreach (var f in files)
                        {
                            if (!(f is string fs) || fs.Length == 0) continue;
                            urls.Add(prefix + packId + "/" + string.Join("/", fs.Split('/').Select(WorkshopExtras.EncodeUriComponent)));
                        }
                    }
                }
            }
            return outp;
        }

        /// <summary>每个非默认配音一份索引（键序按 VOICE_LANGS）。</summary>
        public static Dictionary<string, object> WorkshopVoiceLangIndex(object packs, string prefix = WORKSHOP_MEDIA_PREFIX)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pack in packs as List<object> ?? new List<object>())
            {
                if (!(Get(pack, "voiceLangs") is Dictionary<string, object> vl)) continue;
                foreach (var lang in vl.Keys)
                {
                    if (outp.ContainsKey(lang) || !VOICE_LANGS.Contains(lang) || lang == DEFAULT_VOICE_LANG) continue;
                    var index = WorkshopVoiceIndex(packs, prefix, lang);
                    if (index.Count > 0) outp[lang] = index;
                }
            }
            var ordered = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var l in VOICE_LANGS) if (outp.TryGetValue(l, out var v)) ordered[l] = v;
            return ordered;
        }

        /// <summary>试玩「直接发到手上」名单的声明侧（撞车按包 id 仲裁）。</summary>
        public static Dictionary<string, object> WorkshopPlaytestIndex(object packs)
        {
            var ids = new List<object>();
            var owner = new Dictionary<string, string>(StringComparer.Ordinal);
            var errors = new List<object>();
            var list = (packs as List<object> ?? new List<object>())
                .Where(p => p is Dictionary<string, object> && Get(p, "id") is string sid && sid.Length > 0)
                .OrderBy(p => (string)Get(p, "id"), StringComparer.Ordinal)
                .ToList();
            foreach (var pack in list)
            {
                var packId = (string)Get(pack, "id");
                var declared = Get(Get(pack, "playtest"), "directToHand") as List<object> ?? new List<object>();
                foreach (var idObj in declared)
                {
                    if (!(idObj is string id) || id.Length == 0) continue;
                    if (owner.TryGetValue(id, out var holder))
                    {
                        if (holder == packId) continue;
                        errors.Add(KitShared.M("pack", packId, "id", id, "code", "PLAYTEST_ID_COLLISION", "definedBy", holder,
                            "reason", "\"" + id + "\" is already declared by pack \"" + holder
                                + "\" — the pack with the smaller id keeps it (DESIGN §28.3). Remove it from this pack, or rename the record; an \"overrides\" entry does not win against another pack"));
                        continue;
                    }
                    owner[id] = packId;
                    ids.Add(id);
                }
            }
            return KitShared.M("ids", ids, "errors", errors);
        }
    }
}
