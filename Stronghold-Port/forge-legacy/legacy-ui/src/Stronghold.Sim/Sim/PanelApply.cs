// Stronghold.Sim / PanelApply.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `apply(list)` 纯部分：
//   已 dispose → 什么都不收；逐条复判（normalize）并按 `key` 去重（先到的赢）；按既有比较器排序；
//   普通面板与整屏分流；同一个路由只留排序最靠前的那一块整屏（后来者点名 `CLIENT_SCREEN_ROUTE_CONFLICT`）；
//   有任何一条落地就要求订阅 store；返回 `accepted`（= 普通面板 + 整屏）。
// 真正的 mount / flush 由宿主在拿到结果后执行。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelApply
    {
        public sealed class Result
        {
            public int Accepted;
            public List<Dictionary<string, object>> Panels = new List<Dictionary<string, object>>();
            public List<Dictionary<string, object>> Screens = new List<Dictionary<string, object>>();
            public List<object> Refusals;
            /// <summary>`panels.length || screens.length` —— 调用方据此决定要不要订阅 store。</summary>
            public bool ShouldSubscribe;
        }

        public static Result Apply(bool disposed, object list, List<object> rejected)
        {
            var result = new Result { Refusals = rejected ?? new List<object>() };
            if (disposed) return result;

            var incoming = new List<Dictionary<string, object>>();
            if (list is List<object> raws)
            {
                foreach (var raw in raws)
                {
                    var rec = PanelNormalize.Normalize(raw, rejected);
                    if (rec == null) continue;
                    bool dup = false;
                    foreach (var p in incoming)
                        if (p.TryGetValue("key", out var k1) && rec.TryGetValue("key", out var k2)
                            && k1 is string s1 && k2 is string s2 && s1 == s2) { dup = true; break; }
                    if (!dup) incoming.Add(rec);
                }
            }
            Comparison<Dictionary<string, object>> cmp = (a, b) => UiPanelDecls.ComparePanels(a, b);
            incoming.Sort(cmp);

            var screenRecs = new List<Dictionary<string, object>>();
            foreach (var rec in incoming)
            {
                object kind = rec.TryGetValue("kind", out var kv) ? kv : null;
                if (kind is string ks && ks == "screen") screenRecs.Add(rec);
                else result.Panels.Add(rec);
            }
            var routeOwners = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var rec in screenRecs)
            {
                string route = rec.TryGetValue("screenRoute", out var r) ? r as string : null;
                if (route != null && routeOwners.TryGetValue(route, out var owner))
                {
                    string ownerKey = owner.TryGetValue("key", out var ok) ? ok as string : null;
                    string recKey = rec.TryGetValue("key", out var rk) ? rk as string : null;
                    rejected?.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = "CLIENT_SCREEN_ROUTE_CONFLICT",
                        ["detail"] = "screen route \"" + route + "\" is already owned by \"" + ownerKey + "\"; \"" + recKey +
                                     "\" lost the deterministic order/pack-id/id tie-break",
                    });
                    continue;
                }
                if (route != null) routeOwners[route] = rec;
                result.Screens.Add(rec);
            }
            result.Accepted = result.Panels.Count + result.Screens.Count;
            result.ShouldSubscribe = result.Accepted > 0;
            return result;
        }
    }
}
