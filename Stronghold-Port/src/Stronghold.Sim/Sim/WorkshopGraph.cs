// Stronghold.Sim / WorkshopGraph.cs
//
// 逐行移植自原工程 shared/workshop.js 的 `adjudicatePackGraph`：对一份已加载的包集合按 `dependencies` / `conflicts`
// 声明做跨包裁决（缺失依赖 / 版本不合 / 互斥 / 级联 / 循环），五条规则全部确定性、具名。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopGraph
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

        static string JsStrKey(Dictionary<string, object> d, string k)
            => d == null ? "undefined" : !d.ContainsKey(k) ? "undefined" : d[k] == null ? "null" : DataUtils.JsString(d[k]);

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && JsSpace(s[a])) a++;
            while (b > a && JsSpace(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }
        static bool JsSpace(char ch)
            => ch == ' ' || ch == '\t' || ch == '\n' || ch == '\v' || ch == '\f' || ch == '\r'
               || ch == '\u00A0' || ch == '\u1680' || (ch >= '\u2000' && ch <= '\u200A')
               || ch == '\u2028' || ch == '\u2029' || ch == '\u202F' || ch == '\u205F' || ch == '\u3000' || ch == '\uFEFF';

        /// <summary>`for…of` 的可迭代值：数组原样；字符串按字符展开（JS 里字符串可迭代）；其余当空表。</summary>
        static List<object> Iter(object v)
        {
            if (v is List<object> l) return l;
            if (v is string s) return s.Select(ch => (object)ch.ToString()).ToList();
            return new List<object>();
        }

        /// <summary>加载期裁决：返回 `{ kept, refused: [{ id, reason }] }`（纯函数，不改输入）。</summary>
        public static Dictionary<string, object> AdjudicatePackGraph(object packs)
        {
            var list = (packs as List<object> ?? new List<object>())
                .OrderBy(p => IsPlainObj(p) ? JsStr(Get(p, "id")) : "", StringComparer.Ordinal)
                .ToList();
            var byId = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in list)
            {
                var id = JsStr(Get(p, "id"));
                if (!byId.ContainsKey(id)) byId[id] = p;
            }
            var refused = new Dictionary<string, string>(StringComparer.Ordinal);

            string DeclaredVersion(object p)
            {
                var v = Get(p, "version");
                if (!(v is string s)) return null;
                var t = JsTrim(s);
                return t.Length > 0 && t != "0.0.0" ? t : null;
            }
            bool Satisfied(object range, object target)
            {
                if (range == null) return true;
                if (range is string rs && rs.Length == 0) return true;
                var v = DeclaredVersion(target);
                if (v == null) return true;
                return Manifests.AppVersionMatches(range, v);
            }

            // 第一层：缺失 / 版本不合 / 互斥（互斥按 id 大者败）
            foreach (var p in list)
            {
                var pid = JsStr(Get(p, "id"));
                foreach (var depObj in Iter(Get(p, "dependencies")))
                {
                    if (!IsPlainObj(depObj)) continue;
                    var dep = (Dictionary<string, object>)depObj;
                    var depId = JsStrKey(dep, "id");
                    if (!byId.TryGetValue(depId, out var target))
                    {
                        refused[pid] = "missing dependency \"" + depId + "\"";
                    }
                    else if (dep.ContainsKey("range") && !Satisfied(dep["range"], target))
                    {
                        var tv = Get(target, "version");
                        var shown = tv == null ? "(undeclared)" : JsStr(tv);
                        refused[pid] = "dependency \"" + depId + "\" version " + shown
                            + " does not satisfy \"" + JsStr(dep["range"]) + "\"";
                    }
                }
                foreach (var cObj in Iter(Get(p, "conflicts")))
                {
                    if (!IsPlainObj(cObj)) continue;
                    var c = (Dictionary<string, object>)cObj;
                    var cid = JsStrKey(c, "id");
                    if (!byId.TryGetValue(cid, out var target)) continue;
                    if (c.ContainsKey("range") && !Satisfied(c["range"], target)) continue;
                    var loser = string.CompareOrdinal(pid, cid) > 0 ? pid : cid;
                    var winner = string.CompareOrdinal(pid, cid) > 0 ? cid : pid;
                    if (loser == winner) continue;
                    refused[loser] = "conflicts with \"" + winner + "\" (declared by \"" + pid + "\")";
                }
            }

            // 级联：依赖链上任何一个被拒，依赖方跟着拒（迭代到不动点）
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var p in list)
                {
                    var pid = JsStr(Get(p, "id"));
                    if (refused.ContainsKey(pid)) continue;
                    foreach (var depObj in Iter(Get(p, "dependencies")))
                    {
                        if (!IsPlainObj(depObj)) continue;
                        var depId = JsStrKey((Dictionary<string, object>)depObj, "id");
                        if (refused.ContainsKey(depId) && !byId.ContainsKey(depId)) continue;
                        if (refused.ContainsKey(depId))
                        {
                            refused[pid] = "depends on \"" + depId + "\", which was refused";
                            changed = true;
                            break;
                        }
                    }
                }
            }

            // 循环：幸存集合里的依赖边成环 ⇒ 环上全体被拒
            var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var p in list)
            {
                var pid = JsStr(Get(p, "id"));
                if (refused.ContainsKey(pid)) continue;
                var targets = new List<string>();
                foreach (var depObj in Iter(Get(p, "dependencies")))
                {
                    if (!IsPlainObj(depObj)) continue;
                    var depId = JsStrKey((Dictionary<string, object>)depObj, "id");
                    if (byId.ContainsKey(depId) && !refused.ContainsKey(depId)) targets.Add(depId);
                }
                edges[pid] = targets;
            }
            var state = new Dictionary<string, int>(StringComparer.Ordinal);
            var stack = new List<string>();

            bool Visit(string id)
            {
                state[id] = 1;
                stack.Add(id);
                if (edges.TryGetValue(id, out var targets))
                {
                    foreach (var t in targets)
                    {
                        state.TryGetValue(t, out var s);
                        if (s == 1)
                        {
                            var cycle = stack.Skip(stack.IndexOf(t)).ToList();
                            var chain = string.Join(" → ", cycle.Concat(new[] { cycle[0] }));
                            var msg = "dependency cycle: " + chain;
                            foreach (var m in cycle) refused[m] = msg;
                            return true;
                        }
                        if (s == 0 && Visit(t)) return true;
                    }
                }
                stack.RemoveAt(stack.Count - 1);
                state[id] = 2;
                return false;
            }
            foreach (var p in list)
            {
                var pid = JsStr(Get(p, "id"));
                if (!refused.ContainsKey(pid) && !state.ContainsKey(pid))
                {
                    if (Visit(pid)) break;
                }
            }

            var kept = list.Where(p => !refused.ContainsKey(JsStr(Get(p, "id")))).ToList();
            var refusedList = refused.Keys
                .OrderBy(k => k, StringComparer.Ordinal)
                .Select(k => (object)KitShared.M("id", k, "reason", refused[k]))
                .ToList();
            return KitShared.M("kept", kept, "refused", refusedList);
        }
    }
}
