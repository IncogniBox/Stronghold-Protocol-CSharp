// Stronghold.Sim / PanelWraps.cs
//
// 逐行移植自 public/js/ui/extensions.js 的组件级改写（`client.panels[].wraps`）纯层：
//   * 是否要走注册（没声明 / 已经注册过 → 直接返回）；
//   * `registerWraps` 的三条判定 —— import 失败、没有 `wrap` 导出（整个面板不落地）、导出过 `mount` 没有；
//   * `syncWrapChains` 的建链：`panels` 的次序**就是**链的次序（order → 包 → 面板，调用方已排好），
//     每个组件一条链，返回链的数量。
// 模块 import 与组件链注册由宿主完成。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelWraps
    {
        /// <summary>没声明 `wraps` 或这个面板的链已经注册过 → 不用再走。</summary>
        public static bool ShouldRegister(Dictionary<string, object> rec, bool alreadyLinked)
        {
            var wraps = rec != null && rec.TryGetValue("wraps", out var w) ? w as List<object> : null;
            return wraps != null && wraps.Count > 0 && !alreadyLinked;
        }

        public enum WrapAction
        {
            /// <summary>链注册成功（`mountExport` 告诉调用方这个模块有没有挂载导出）。</summary>
            Register,
            /// <summary>import 失败：点名 + 记进 `blockedPanels`。</summary>
            RefuseImport,
            /// <summary>声明了 wraps 却没有 `wrap(ctx)` 导出：点名 + 整个面板不落地。</summary>
            RefuseNoExport,
        }

        public sealed class WrapResult
        {
            public WrapAction Action;
            public string Code;
            public string Detail;
            /// <summary>这个模块导出过 `mount` / `default` 吗（只改写的模块没有，槽位也不建）。</summary>
            public bool MountExport;
        }

        /// <summary>`registerWraps` 的三条判定（import 的结果与导出面由宿主告知）。</summary>
        public static WrapResult Decide(Dictionary<string, object> rec, bool importFailed, string importError,
            bool hasWrap, bool hasMountExport, bool hasDefaultExport)
        {
            string recKey = rec != null && rec.TryGetValue("key", out var k) && k is string ks ? ks : null;
            string url = rec != null && rec.TryGetValue("url", out var u) && u is string us ? us : null;
            if (importFailed)
            {
                return new WrapResult
                {
                    Action = WrapAction.RefuseImport,
                    Code = "CLIENT_PANEL_IMPORT_FAILED",
                    Detail = "panel \"" + recKey + "\" failed to import " + url + ": " + (importError ?? ""),
                };
            }
            if (!hasWrap)
            {
                return new WrapResult
                {
                    Action = WrapAction.RefuseNoExport,
                    Code = "CLIENT_WRAP_NO_EXPORT",
                    Detail = "panel \"" + recKey + "\" declares wraps but " + url +
                             " exports no wrap(ctx) — a rewrite that cannot be used drops the whole panel (its slot is not mounted either)",
                };
            }
            return new WrapResult
            {
                Action = WrapAction.Register,
                MountExport = hasMountExport || hasDefaultExport,
            };
        }

        /// <summary>
        /// `syncWrapChains`：按 `panels` 的次序把每个面板的链挂到对应组件上（最先的那一条贴着引擎组件）。
        /// `linksFor` 返回该面板已注册的链（每条至少带 `component`）。返回 `{ byComponent, links }`。
        /// </summary>
        public static Dictionary<string, object> BuildChains(List<object> panels,
            Func<Dictionary<string, object>, List<object>> linksFor)
        {
            var byComponent = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            double links = 0;
            if (panels != null)
            {
                foreach (var raw in panels)
                {
                    var rec = raw as Dictionary<string, object>;
                    if (rec == null) continue;
                    var list = linksFor != null ? linksFor(rec) : null;
                    if (list == null) continue;
                    foreach (var linkRaw in list)
                    {
                        var link = linkRaw as Dictionary<string, object>;
                        string component = link != null && link.TryGetValue("component", out var c) ? c as string : null;
                        if (component == null) continue;
                        if (!byComponent.TryGetValue(component, out var bucket))
                        {
                            bucket = new List<object>();
                            byComponent[component] = bucket;
                        }
                        bucket.Add(link);
                        links++;
                    }
                }
            }
            var shaped = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in byComponent) shaped[kv.Key] = kv.Value;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["byComponent"] = shaped,
                ["links"] = links,
            };
        }

        public sealed class SyncResult
        {
            public Dictionary<string, object> Chains;
            public double Links;
            /// <summary>`setComponentWraps(byComponent)` 回了 true ⇒ 宿主调一次 `onWrapsChanged(links)` 重画。</summary>
            public bool Notify;
        }

        /// <summary>
        /// `syncWrapChains()`：建链之后交给引擎的具名组件注册表，只有它真的变了才通知页面重画一次。
        /// </summary>
        public static SyncResult Sync(List<object> panels, Func<Dictionary<string, object>, List<object>> linksFor,
            Func<Dictionary<string, List<object>>, bool> setComponentWraps)
        {
            var built = BuildChains(panels, linksFor);
            var shaped = built["byComponent"] as Dictionary<string, object>;
            var table = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            if (shaped != null)
                foreach (var kv in shaped)
                    if (kv.Value is List<object> list) table[kv.Key] = list;
            double links = built["links"] is double d ? d : 0;
            bool changed = setComponentWraps != null && setComponentWraps(table);
            return new SyncResult { Chains = built, Links = links, Notify = changed };
        }
    }
}
