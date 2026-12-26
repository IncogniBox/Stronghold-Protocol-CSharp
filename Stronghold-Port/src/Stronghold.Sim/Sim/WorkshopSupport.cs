// Stronghold.Sim / WorkshopSupport.cs
//
// 逐行移植自原工程 shared/workshop.js 的 `workshopSupportEntries`：把一个包的 `pack.json.support` 解析成助战池条目
// （只允许本包自己新增的干员；档位由记录推导，绝不写进清单），每条拒绝都点名。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopSupport
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

        static string JsonTier(object rec)
        {
            if (!(rec is Dictionary<string, object> d)) return "undefined";
            if (!d.ContainsKey("tier")) return "undefined";
            return RecordDiff.Stringify(d["tier"]);
        }

        /// <summary>`isSupportTier`：整数 1–6（助战的合法档位）。</summary>
        static bool IsSupportTier(object v)
            => v is double n && !double.IsNaN(n) && !double.IsInfinity(n)
                && Math.Floor(n) == n && n >= 1 && n <= 6;

        /// <summary>返回 `{ entries: [{ pack, id, tier }], errors: [...] }`。</summary>
        public static Dictionary<string, object> WorkshopSupportEntries(object data, object packs)
        {
            var entries = new List<object>();
            var errors = new List<object>();
            var dataDict = data as Dictionary<string, object>;
            var chess = Get(dataDict, "chess") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var list = (packs as List<object> ?? new List<object>())
                .Where(p => p is Dictionary<string, object> && Get(p, "id") is string sid && sid.Length > 0)
                .OrderBy(p => (string)Get(p, "id"), StringComparer.Ordinal)
                .ToList();
            foreach (var packObj in list)
            {
                var pack = (Dictionary<string, object>)packObj;
                var packId = (string)Get(pack, "id");
                var own = Get(Get(pack, "files"), "chess") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var idObj in Get(pack, "support") as List<object> ?? new List<object>())
                {
                    var key = JsStr(idObj);
                    if (!own.ContainsKey(key))
                    {
                        errors.Add(KitShared.M("pack", packId, "id", idObj, "code", "SUPPORT_FOREIGN_OPERATOR",
                            "reason", "\"" + key + "\" is not an operator this pack adds — only a pack's OWN operators may enter the 助战 pool"));
                        continue;
                    }
                    var rec = Get(chess, key) is Dictionary<string, object> merged ? merged : Get(own, key);
                    var tier = IsPlainObj(rec) ? Get(rec, "tier") : null;
                    if (!IsSupportTier(tier))
                    {
                        var shown = rec == null ? "null" : IsPlainObj(rec) ? JsonTier(rec) : "undefined";
                        errors.Add(KitShared.M("pack", packId, "id", idObj, "code", "SUPPORT_TIER_UNKNOWN",
                            "reason", "\"" + key + "\" has no integer tier 1–6 (got " + shown
                                + "), so it can never be a 助战"));
                        continue;
                    }
                    entries.Add(KitShared.M("pack", packId, "id", idObj, "tier", tier));
                }
            }
            return KitShared.M("entries", entries, "errors", errors);
        }
    }
}
