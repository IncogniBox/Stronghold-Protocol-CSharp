// Stronghold.Sim / UiLoadoutWrites.cs
//
// 逐行移植自 public/js/ui/loadoutSync.js 的写入口（导入 / 编辑后的状态变更那一半）：
// `setEntries` / `setOpsMap` / `applyLoadoutEntries` / `setNotOwned` / `applyOwnershipImport` /
// `setDiyPicks` / `applyDiyImport`。清洗器都在各自的模型里，这里只做计数、判据与落盘形状。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class UiLoadoutWrites
    {
        public const string LOADOUT_PREF = "loadout";
        public const string OWNERSHIP_PREF = "ownership";
        public const string DIY_PREF = "diy";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        static bool IsObjish(object v) => v is Dictionary<string, object> || v is List<object>;

        static object ObjOrEmpty(object v) => IsObjish(v) ? v : new Dictionary<string, object>(StringComparer.Ordinal);

        static int KeysCount(object v) => v is Dictionary<string, object> d ? d.Count : v is List<object> l ? l.Count : 0;

        static Dictionary<string, object> Pref(string key, object value) => M("key", key, "value", value);

        /// <summary>0.4：store 已按干员（byChar）时写 v2，否则仍是等待迁移的 v1 形状。</summary>
        static object StoredLoadout(Dictionary<string, object> state, object entries, object ops)
            => Get(state, "byChar") is Dictionary<string, object> byChar
                ? LoadoutModel.ToStored(byChar, ops)
                : LoadoutModel.ToStoredV1(entries, ops);

        /// <summary>`setEntries(entries)`：存进 store + 立刻落盘（带着当前的 ops）。</summary>
        public static Dictionary<string, object> SetEntries(Dictionary<string, object> state, object entries)
        {
            object next = ObjOrEmpty(entries);
            return M("patch", M("entries", next), "pref", Pref(LOADOUT_PREF, StoredLoadout(state, next, Get(state, "ops"))));
        }

        /// <summary>`setOpsMap(ops)`：替换逐干员的潜能 / 练度并立刻落盘。</summary>
        public static Dictionary<string, object> SetOpsMap(Dictionary<string, object> state, object ops)
        {
            object next = ObjOrEmpty(ops);
            return M("patch", M("ops", next), "pref", Pref(LOADOUT_PREF, StoredLoadout(state, Get(state, "entries"), next)));
        }

        /// <summary>
        /// `applyLoadoutEntries(entries, lookup, { ops, isOperator })`：清洗后写入并落盘；清洗后什么都不剩
        /// （或只有缺省值）时**一个字都不改**。返回 `{ result, patch, pref }`（`result` 即 JS 的返回值）。
        /// </summary>
        public static Dictionary<string, object> ApplyLoadoutEntries(Dictionary<string, object> state, object entries,
            Func<object, Dictionary<string, object>> lookup, object ops = null, Func<object, bool> isOperator = null)
        {
            int asked = KeysCount(entries ?? new Dictionary<string, object>(StringComparer.Ordinal));
            var clean = LoadoutModel.SanitizeEntries(entries, lookup);
            int applied = clean.Count;
            bool hasOps = ops != null && !ReferenceEquals(ops, JsJson.Undefined) && isOperator != null;
            var cleanOps = hasOps ? LoadoutModel.SanitizeOps(ops, isOperator) : null;
            int nOps = cleanOps?.Count ?? 0;
            int askedOps = ops != null && !ReferenceEquals(ops, JsJson.Undefined) ? KeysCount(ops) : 0;
            int dropped = Math.Max(0, asked - applied) + Math.Max(0, askedOps - nOps);

            var result = M("applied", (double)applied, "dropped", (double)dropped);
            if (cleanOps != null) result["ops"] = (double)nOps;

            var patch = new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, object> pref = null;
            if (applied != 0 || nOps != 0)
            {
                object finalEntries = applied != 0 ? clean : Get(state, "entries");
                object finalOps = cleanOps != null ? (object)cleanOps : Get(state, "ops");
                if (cleanOps != null) patch["ops"] = cleanOps;
                patch["entries"] = finalEntries;
                pref = Pref(LOADOUT_PREF, StoredLoadout(state, finalEntries, finalOps));
            }
            var outp = M("result", result);
            if (patch.Count != 0) outp["patch"] = patch;
            if (pref != null) outp["pref"] = pref;
            return outp;
        }

        /// <summary>`setNotOwned(list)`：清洗成 id 清单后写入并落盘。</summary>
        public static Dictionary<string, object> SetNotOwned(object list)
        {
            var next = OwnershipModel.CleanIds(list);
            return M("patch", M("notOwned", next), "pref", Pref(OWNERSHIP_PREF, OwnershipModel.ToStoredOwnershipV1(next)));
        }

        /// <summary>`applyOwnershipImport(list, lookup)`：清洗后写入；空清单是合法导入（= 全部拥有）。</summary>
        public static Dictionary<string, object> ApplyOwnershipImport(object list, Func<object, Dictionary<string, object>> lookup)
        {
            int asked = OwnershipModel.CleanIds(list).Count;
            var clean = OwnershipModel.SanitizeNotOwned(list, lookup);
            var write = SetNotOwned(clean);
            return M("result", M("applied", (double)clean.Count, "dropped", (double)Math.Max(0, asked - clean.Count)),
                "patch", write["patch"], "pref", write["pref"]);
        }

        /// <summary>`setDiyPicks(picks)`：清洗槽位后写入并落盘。</summary>
        public static Dictionary<string, object> SetDiyPicks(object picks)
        {
            var next = UiDiyModel.CleanPicks(picks);
            return M("patch", M("diy", next), "pref", Pref(DIY_PREF, UiDiyModel.ToStoredDiy(next)));
        }

        /// <summary>`applyDiyImport(picks, data, kitted)`：按 kit 清单清洗后写入；空名单是合法导入。</summary>
        public static Dictionary<string, object> ApplyDiyImport(object picks, Dictionary<string, object> data, IEnumerable<string> kitted)
        {
            int asked = UiDiyModel.CleanPicks(picks).Count;
            var clean = UiDiyModel.SanitizeDiyPicks(picks, data, kitted);
            var write = SetDiyPicks(clean);
            return M("result", M("applied", (double)clean.Count, "dropped", (double)Math.Max(0, asked - clean.Count)),
                "patch", write["patch"], "pref", write["pref"]);
        }
    }
}
