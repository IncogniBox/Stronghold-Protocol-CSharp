// Stronghold.Sim / PluginOrder.cs
//
// 逐行移植自原工程 shared/plugins/order.js：一组插件（含它们的 requires 闭包）的冲突检查与稳定加载顺序。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class PluginOrder
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的 String(v)（对象 → [object Object]，数组 → 逗号连接）。</summary>
        static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            if (v is List<object> l) return string.Join(",", l.Select(x => x == null ? "" : JsString(x)));
            if (v is Dictionary<string, object>) return "[object Object]";
            return v == null ? "null" : v.ToString();
        }

        static List<string> KeysOf(object o) => o is Dictionary<string, object> d ? d.Keys.ToList() : new List<string>();

        static double Prio(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 0;

        /// <summary>wanted 要的插件集合：补齐 requires 闭包、拒绝冲突与缺失、按 priority / id 排序。</summary>
        public static Dictionary<string, object> ResolvePluginOrder(List<object> wanted,
            Func<string, Dictionary<string, object>> lookup)
        {
            var set = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var auto = new List<object>();
            var queue = new Queue<Dictionary<string, object>>();
            foreach (var idRaw in wanted ?? new List<object>())
            {
                var id = JsString(idRaw);
                if (set.ContainsKey(id)) continue;
                var p = lookup(id);
                if (p == null)
                    return KitShared.M("error", "PLUGIN_UNKNOWN", "detail",
                        (id.Length > 40 ? id.Substring(0, 40) : id) + " is not a plugin this set may hold");
                set[id] = p;
                queue.Enqueue(p);
            }
            // 1. 闭包
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                var pid = JsString(Get(p, "id"));
                foreach (var dep in KeysOf(Get(p, "requires")))
                {
                    var range = Get(Get(p, "requires"), dep);
                    var have = set.TryGetValue(dep, out var held) ? held : lookup(dep);
                    if (have == null)
                        return KitShared.M("error", "PLUGIN_DEPENDENCY", "detail",
                            pid + " requires " + dep + " " + JsString(range) + ", which is not available");
                    if (!Manifests.AppVersionMatches(range, Get(have, "version")))
                        return KitShared.M("error", "PLUGIN_DEPENDENCY", "detail",
                            pid + " requires " + dep + " " + JsString(range) + "; the installed one is "
                            + JsString(Get(have, "version")));
                    if (!set.ContainsKey(dep))
                    {
                        set[dep] = have;
                        auto.Add(dep);
                        queue.Enqueue(have);
                    }
                }
            }
            // 2. 冲突
            foreach (var p in set.Values)
                foreach (var other in KeysOf(Get(p, "conflicts")))
                    if (set.TryGetValue(other, out var o)
                        && Manifests.AppVersionMatches(Get(Get(p, "conflicts"), other), Get(o, "version")))
                        return KitShared.M("error", "PLUGIN_CONFLICT", "detail",
                            JsString(Get(p, "id")) + " conflicts with " + other);
            // 3. 顺序：a → b（a 在 b 前），Kahn + priority / id
            var after = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var id in set.Keys) after[id] = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in set.Values)
            {
                var pid = JsString(Get(p, "id"));
                var before = KeysOf(Get(p, "requires")).Concat(KeysOf(Get(p, "optional")))
                    .Concat((Get(p, "loadAfter") as List<object> ?? new List<object>()).Select(JsString));
                foreach (var dep in before)
                    if (dep != pid && set.ContainsKey(dep)) after[pid].Add(dep);
                foreach (var next in (Get(p, "loadBefore") as List<object> ?? new List<object>()).Select(JsString))
                    if (next != pid && set.ContainsKey(next)) after[next].Add(pid);
            }
            var order = new List<object>();
            var placed = new HashSet<string>(StringComparer.Ordinal);
            while (order.Count < set.Count)
            {
                var ready = set.Values
                    .Where(p => !placed.Contains(JsString(Get(p, "id")))
                        && after[JsString(Get(p, "id"))].All(d => placed.Contains(d)))
                    .ToList();
                if (ready.Count == 0)
                {
                    var left = set.Keys.Where(id => !placed.Contains(id))
                        .OrderBy(x => x, StringComparer.Ordinal).ToList();
                    return KitShared.M("error", "PLUGIN_DEPENDENCY", "detail",
                        "the load order of " + string.Join(", ", left) + " is a cycle");
                }
                ready.Sort((a, b) =>
                {
                    double pa = Prio(Get(a, "priority")), pb = Prio(Get(b, "priority"));
                    if (pb != pa) return pb > pa ? 1 : -1;
                    return string.CompareOrdinal(JsString(Get(a, "id")), JsString(Get(b, "id")));
                });
                order.Add(Get(ready[0], "id"));
                placed.Add(JsString(Get(ready[0], "id")));
            }
            var wantedIds = new HashSet<string>(wanted == null ? new List<string>() : wanted.Select(JsString),
                StringComparer.Ordinal);
            return KitShared.M("order", order, "auto", auto.Where(a => !wantedIds.Contains(JsString(a))).ToList());
        }
    }
}
