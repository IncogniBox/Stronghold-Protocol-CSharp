// Stronghold.Sim / PanelMounts.cs
//
// 逐行移植自 public/js/ui/extensions.js 的挂载元素生命周期：
//   * `ensureHost(rec, container, mk)` —— 每个挂载键在容器里独占一个 `<div class="mod-panel">`；
//   * `unmountMount(mk, entry)` —— 先叫 `unmount`（坏 mod 的异常不外溢），再把那个 `div` 从页面上拿走，
//     最后把 `hosts` / `mounted` 两条都删掉；
//   * 宿主脱离文档 / 换了身份时的判定（`hostGone` 与「不可重复槽位换了身份」两处都要重挂）。
// DOM 通过 IPanelDom 注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelMounts
    {
        public enum HostAction
        {
            /// <summary>没有旧挂载（或已经收掉）：这一帧装一份。</summary>
            Mount,
            /// <summary>旧挂载还连着、身份也没变：什么都不做。</summary>
            Keep,
            /// <summary>先收掉旧挂载，再重装一份。</summary>
            Unmount,
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>
        /// 容器里那个属于这次挂载的 `div`（一个容器一次，缓存在 <paramref name="hosts"/>）。
        /// 造不出元素时返回 null（与 JS 的 `if (!el) return null` 一致）。
        /// </summary>
        public static object EnsureHost(IPanelDom dom, string mountKey, object container, Dictionary<string, object> hosts)
        {
            if (hosts != null && hosts.TryGetValue(mountKey, out var had)) return had;
            object el = dom != null ? dom.CreateElement("div") : null;
            if (el == null) return null;
            dom.SetProperty(el, "className", "mod-panel");
            dom.SetAttribute(el, "data-mod-panel", mountKey);
            dom.AppendChild(container, el);
            if (hosts != null) hosts[mountKey] = el;
            return el;
        }

        /// <summary>
        /// 收掉一次挂载：`unmount` 抛错只记一行（不外溢），随后移除宿主元素并清掉两张表。
        /// </summary>
        public static void UnmountMount(IPanelDom dom, string mountKey, Dictionary<string, object> entry,
            Dictionary<string, object> hosts, Dictionary<string, object> mounted, Action<string, Exception> logError)
        {
            object unmount = Get(entry, "unmount");
            if (unmount is Action action)
            {
                try { action(); }
                catch (Exception err) { logError?.Invoke(mountKey, err); }
            }
            object el = Get(entry, "host");
            if (el != null && dom != null)
            {
                if (dom.CanRemove(el))
                {
                    dom.Remove(el);
                }
                else
                {
                    object parent = dom.ParentNode(el);
                    if (parent != null && dom.CanRemoveChild(parent)) dom.RemoveChild(parent, el);
                }
            }
            hosts?.Remove(mountKey);
            mounted?.Remove(mountKey);
        }

        /// <summary>
        /// 已经挂上过的那一份这一帧该怎么办：宿主脱离文档（`!host` / `isConnected === false` /
        /// 真 DOM 的父子关系变了）→ 收掉重挂；可重复宿主或身份没变 → 保留；不可重复槽位换了身份 → 收掉重挂。
        /// </summary>
        public static HostAction DecideHost(Dictionary<string, object> entry, object hostEl, bool repeatable, object key)
        {
            if (entry == null) return HostAction.Mount;
            object hadHost = Get(entry, "host");
            bool hostGone = hadHost == null || IsConnectedFalse(hadHost)
                || (IsConnectedTrue(hostEl) && !ReferenceEquals(ParentOf(hadHost), hostEl));
            if (hostGone) return HostAction.Unmount;
            if (repeatable || StrictEquals(Get(entry, "key"), key)) return HostAction.Keep;
            return HostAction.Unmount;
        }

        static bool IsConnectedFalse(object el)
            => el is Dictionary<string, object> d && d.TryGetValue("isConnected", out var v) && v is bool b && !b;

        static bool IsConnectedTrue(object el)
            => el is Dictionary<string, object> d && d.TryGetValue("isConnected", out var v) && v is bool b && b;

        static object ParentOf(object el)
            => el is Dictionary<string, object> d && d.TryGetValue("parentNode", out var v) ? v : null;

        static bool StrictEquals(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (ReferenceEquals(a, JsJson.Undefined) || ReferenceEquals(b, JsJson.Undefined)) return ReferenceEquals(a, b);
            if (a is string sa) return b is string sb && sa == sb;
            if (a is double da) return b is double db && da == db;
            return ReferenceEquals(a, b);
        }
    }
}
