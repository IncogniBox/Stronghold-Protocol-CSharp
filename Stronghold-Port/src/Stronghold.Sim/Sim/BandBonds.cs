// Stronghold.Sim / BandBonds.cs
//
// 逐行移植自 shared/bandBonds.js：一条策略（band）围绕哪些盟约，按它的文本与效果黑板推导。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class BandBonds
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        static bool Truthy(object v) => Json.Truthy(v);

        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return v == null ? "null" : v.ToString();
        }

        /// <summary>band 关联的盟约 id，按 bonds 的顺序。</summary>
        public static List<string> BandBondIds(Dictionary<string, object> band, object bonds,
            Dictionary<string, object> pools = null)
        {
            // bonds 可以是 id → 记录的表，也可以是带 bondId 的记录数组
            var list = new List<KeyValuePair<string, object>>();
            if (bonds is List<object> bl)
            {
                foreach (var b in bl)
                {
                    var d = b as Dictionary<string, object>;
                    if (d == null) continue;
                    if (Get(d, "bondId") is string id) list.Add(new KeyValuePair<string, object>(id, d));
                }
            }
            else if (bonds is Dictionary<string, object> bd)
            {
                foreach (var kv in bd) list.Add(new KeyValuePair<string, object>(kv.Key, kv.Value));
            }
            var ids = list.Select(kv => kv.Key).Where(id => id != null).ToList();
            if (band == null || ids.Count == 0) return new List<string>();
            var known = new HashSet<string>(ids, StringComparer.Ordinal);
            var byName = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in list)
                if (kv.Value is Dictionary<string, object> rec && Get(rec, "name") is string nm)
                    byName[nm] = kv.Key;
            var found = new HashSet<string>(StringComparer.Ordinal);
            var desc = JsStr(Get(band, "desc") ?? "");
            foreach (Match m in Regex.Matches(desc, "<([^<>]+)>"))
            {
                var name = m.Groups[1].Value.Trim();
                if (byName.TryGetValue(name, out var id)) found.Add(id);
            }
            Dictionary<string, object> PoolOf(string k)
                => pools != null && pools.TryGetValue(k, out var p) && IsObj(p) ? p as Dictionary<string, object> : null;
            foreach (var buffRaw in Get(band, "buffs") as List<object> ?? new List<object>())
            {
                var buff = buffRaw as Dictionary<string, object>;
                foreach (var boardRaw in new[] { Get(buff, "bb"), Get(buff, "bbStr") })
                {
                    if (!(boardRaw is Dictionary<string, object> board)) continue;
                    foreach (var v in board.Values)
                    {
                        if (!(v is string vs)) continue;
                        foreach (var partRaw in vs.Split(','))
                        {
                            var part = partRaw.Trim();
                            if (known.Contains(part)) found.Add(part);
                            var pool = PoolOf(part);
                            if (pool != null && Get(pool, "bond") is string pb && known.Contains(pb)) found.Add(pb);
                        }
                    }
                }
            }
            return ids.Where(id => found.Contains(id)).ToList();
        }
    }
}
