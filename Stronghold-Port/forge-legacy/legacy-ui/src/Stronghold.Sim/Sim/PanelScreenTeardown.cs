// Stronghold.Sim / PanelScreenTeardown.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `unmountScreenEntry(entry)`：
//   关闭标记 → 归属判定 → `cleanup()`（只调一次、异常不外溢）→ 宿主渲染清理 → 按屏退订 →
//   根元素属性恢复（只在「还是我的」时）→ 移除宿主元素 → 撤回自己的样式表 → `styled` 摘除 →
//   `mounted` 里那条（仅当它还指向这一次）→ 若是当前屏：清空 active、撤基线样式。
// DOM 走 IPanelDom，注册点的其余状态（退订表 / 样式表 / mounted / 基线样式 / 日志）走 IScreenTeardownHost。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一块整屏挂载的完整状态（与 JS 里那个 `entry` 对象一一对应）。</summary>
    public sealed class ScreenEntry
    {
        public Dictionary<string, object> Rec;
        public object Host;
        public object Root;
        public bool Hidden;
        public bool Closed;
        public bool CleanupCalled;
        public Action Cleanup;
        public List<object> StyleEls = new List<object>();
        public object RootBeforeActive;
        public object RootBeforeRoute;

        public string Key => Rec != null && Rec.TryGetValue("key", out var k) ? k as string : null;
        public string ScreenRoute => Rec != null && Rec.TryGetValue("screenRoute", out var r) ? r as string : null;
    }

    public interface IScreenTeardownHost
    {
        /// <summary>`renderView(null, entry.host)`。</summary>
        void Render(object host, object vnode);

        /// <summary>`off()`（每一条退订函数）。</summary>
        void Off(object subscription);

        /// <summary>`screenSubscriptions.get(key)`。</summary>
        List<object> SubscriptionsOf(string key);

        /// <summary>`screenSubscriptions.delete(key)`。</summary>
        void ForgetSubscriptions(string key);

        /// <summary>`removeStyleList(entry.styleEls)`（同时从注册点的全局样式表里摘除）。</summary>
        void RemoveStyles(List<object> els);

        /// <summary>`styled.delete(key)`。</summary>
        void StyledRemove(string key);

        /// <summary>撤掉整屏基线样式元素（`screenBaseStyleEl`）。</summary>
        void ClearBaseStyle();

        void LogError(string key, Exception err);
        void LogWarn(string key, Exception err);
    }

    public static class PanelScreenTeardown
    {
        /// <summary>收掉一次整屏挂载。<paramref name="mounted"/> 里那条只有仍指向 <paramref name="entry"/> 时才删。</summary>
        public static void UnmountScreenEntry(IPanelDom dom, ScreenEntry entry, ScreenEntry activeScreen,
            Dictionary<string, object> mounted, Action<ScreenEntry> setActiveNull, IScreenTeardownHost host)
        {
            if (entry == null || entry.Closed) return;
            entry.Closed = true;
            string key = entry.Key;
            bool ownsActive = ReferenceEquals(activeScreen, entry);

            if (entry.Cleanup != null && !entry.CleanupCalled)
            {
                entry.CleanupCalled = true;
                try { entry.Cleanup(); }
                catch (Exception err) { host?.LogError(key, err); }
            }
            if (entry.Host != null)
            {
                try { host?.Render(entry.Host, null); }
                catch (Exception err) { host?.LogWarn(key, err); }
            }
            var subscriptions = host != null ? host.SubscriptionsOf(key) : null;
            if (subscriptions != null)
                foreach (var off in new List<object>(subscriptions))
                    if (off is Action a) a();
            host?.ForgetSubscriptions(key);
            if (entry.Hidden)
            {
                if (PanelScreenAttrs.StillOwns(dom, entry.Root, entry.ScreenRoute))
                {
                    PanelScreenAttrs.RestoreRootAttr(dom, entry.Root, PanelScreenAttrs.ATTR_ACTIVE, entry.RootBeforeActive);
                    PanelScreenAttrs.RestoreRootAttr(dom, entry.Root, PanelScreenAttrs.ATTR_ROUTE, entry.RootBeforeRoute);
                }
            }
            if (entry.Host != null && dom != null && dom.CanRemove(entry.Host))
            {
                try { dom.Remove(entry.Host); } catch { /* best effort */ }
            }
            host?.RemoveStyles(entry.StyleEls);
            host?.StyledRemove(key);
            if (mounted != null && mounted.TryGetValue(key, out var current)
                && current is Dictionary<string, object> cur && ReferenceEquals(cur.TryGetValue("screenEntry", out var se) ? se : null, entry))
            {
                mounted.Remove(key);
            }
            if (ownsActive)
            {
                setActiveNull?.Invoke(entry);
                host?.ClearBaseStyle();
            }
        }
    }
}
