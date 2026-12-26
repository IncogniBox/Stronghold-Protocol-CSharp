// Stronghold.Sim / Accounts.cs
//
// 逐行移植自 public/js/ui/accounts.js 的展示面换算：服务端的账号行 → 界面形状（名片背景 id 有默认推导），
// 以及批量查询结果的去重写入（只有真的变了才通知）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Accounts
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string PadStart(string s, int len)
            => s.Length >= len ? s : new string('0', len - s.Length) + s;

        /// <summary>服务端展示面 → `{ id, name, tag, avatar, card }`；没有字符串 name 的 row 给 null。</summary>
        public static Dictionary<string, object> ViewOf(object row)
        {
            if (!(row is Dictionary<string, object> r) || !(Get(r, "name") is string name)) return null;
            object tagRaw = Get(r, "tag");
            bool hasTag = tagRaw is double td && !double.IsNaN(td) && !double.IsInfinity(td);
            double tag = hasTag ? (double)tagRaw : 0;
            string avatar = Get(r, "avatar") is string a && a.Length > 0 ? a : null;
            string card;
            object nc = Get(r, "namecard");
            if (nc is string ncs && Namecards.NAMECARD_IDS.Contains(ncs)) card = ncs;
            else if (hasTag) card = "nc" + PadStart(GameLogicShared.JsNum(tag % Namecards.NAMECARD_IDS.Count), 2);
            else card = null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = Get(r, "accountId") is string aid ? aid : null,
                ["name"] = name,
                ["tag"] = hasTag ? (object)tag : null,
                ["avatar"] = avatar,
                ["card"] = card,
            };
        }

        static bool SameView(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (!(a is Dictionary<string, object> da) || !(b is Dictionary<string, object> db)) return false;
            foreach (var k in new[] { "id", "name", "tag", "avatar", "card" })
                if (!Equals(Get(da, k), Get(db, k))) return false;
            return true;
        }

        /// <summary>把一批查询结果写进 cache，返回展示面真的变了的 id（顺序按 `ids`）。</summary>
        public static List<object> StoreRows(Dictionary<string, object> cache, List<object> ids, object rows)
        {
            var found = new Dictionary<string, object>(StringComparer.Ordinal);
            if (rows is List<object> arr)
                foreach (var rRaw in arr)
                    if (rRaw is Dictionary<string, object> r && Get(r, "playerId") is string pid)
                        found[pid] = ViewOf(r);
            var changed = new List<object>();
            foreach (var idRaw in ids ?? new List<object>())
            {
                if (!(idRaw is string id)) continue;
                object next = found.TryGetValue(id, out var n) ? n : null;
                bool had = cache.TryGetValue(id, out var prev);
                cache[id] = next;
                if (!had || !SameView(prev, next)) changed.Add(id);
            }
            return changed;
        }
    }
}
