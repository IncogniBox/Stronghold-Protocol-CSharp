// Stronghold.Sim / PanelRegistry.cs
//
// 把前面几批的纯层装成注册点本身（`createPanelRegistry` 的可移植骨架）：
//   * `Apply(list)` —— `PanelApply` 的结果落到 `panels` / `screens`，拒绝进 `rejected`；
//   * 诊断面 —— `MountedKeys()`（排序后的挂载键）、`Refusals()`（拒绝表副本）；
//   * `Dispose(dom, host)` —— 先收当前整屏（`PanelScreenTeardown`），再逐个调 `mounted` 里的 `unmount`
//     （异常只记一行、不外溢），清空 `mounted` 与 `screens`，置 `disposed`。
// 异步的 import / mount 由宿主驱动（`PanelFlush` / `PanelMounts` / `PanelScreenMount` 提供判据）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed class PanelRegistry
    {
        public List<Dictionary<string, object>> Panels = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> Screens = new List<Dictionary<string, object>>();
        /// <summary>挂载键 → `{ rec, host, unmount, key, screenEntry? }`。</summary>
        public Dictionary<string, object> Mounted = new Dictionary<string, object>(StringComparer.Ordinal);
        public HashSet<string> Blocked = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> BlockedPanels = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> Styled = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, object> Hosts = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<object> Rejected = new List<object>();
        public ScreenEntry ActiveScreen;
        public List<object> StyleEls = new List<object>();
        public Dictionary<string, string> ThemePrevious = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>包通道的退订函数（`channelOffs`）。</summary>
        public List<object> ChannelOffs = new List<object>();
        public bool Disposed;

        /// <summary>`apply(list)`：复判 / 去重 / 排序 / 分流，结果留在本对象上。</summary>
        public PanelApply.Result Apply(object list)
        {
            var res = PanelApply.Apply(Disposed, list, Rejected);
            if (Disposed) return res;
            Panels = res.Panels;
            Screens = res.Screens;
            return res;
        }

        /// <summary>`mounted()`：当前挂载键（字典码元排序）。</summary>
        public List<object> MountedKeys()
        {
            var keys = new List<string>(Mounted.Keys);
            keys.Sort(StringComparer.Ordinal);
            var outp = new List<object>();
            foreach (var k in keys) outp.Add(k);
            return outp;
        }

        /// <summary>`refusals()`：逐条浅拷贝（调用方改不动注册点那份）。</summary>
        public List<object> Refusals()
        {
            var outp = new List<object>();
            foreach (var r in Rejected)
            {
                if (r is Dictionary<string, object> d)
                {
                    var copy = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in d) copy[kv.Key] = kv.Value;
                    outp.Add(copy);
                }
                else outp.Add(r);
            }
            return outp;
        }

        /// <summary>
        /// `dispose()`：收当前整屏 → 逐个 `unmount`（异常只记一行）→ 清 `mounted` 与 `screens` → 置 `disposed`；
        /// 传了 <paramref name="disposeHost"/> 时继续走后半段（整屏退订 → 提供者 → 宿主元素 → 主题 → 通道 →
        /// welcome → 样式表 → 改写链 → store → DOM 观察者，次序见 `IPanelDisposeHost`）。
        /// 返回真正调用过 `unmount` 的条数。
        /// </summary>
        public int Dispose(IPanelDom dom, IScreenTeardownHost screenHost, Action<string, Exception> logError = null,
            IPanelDisposeHost disposeHost = null)
        {
            if (Disposed) return 0;
            if (ActiveScreen != null)
            {
                PanelScreenTeardown.UnmountScreenEntry(dom, ActiveScreen, ActiveScreen, Mounted,
                    _ => ActiveScreen = null, screenHost);
            }
            Disposed = true;
            int called = 0;
            // JS 的 `for (const [key, entry] of mounted)`：被前一次 unmount 删掉的条目**不再访问**。
            var keys = new List<string>(Mounted.Keys);
            foreach (var key in keys)
            {
                if (!Mounted.TryGetValue(key, out var value)) continue;
                if (value is Dictionary<string, object> entry
                    && entry.TryGetValue("unmount", out var fn) && fn is Action action)
                {
                    try { action(); called++; }
                    catch (Exception err) { logError?.Invoke(key, err); }
                }
            }
            Mounted.Clear();
            Screens = new List<Dictionary<string, object>>();
            if (disposeHost != null) ReleaseTail(dom, disposeHost, logError);
            return called;
        }

        /// <summary>`dispose()` 后半段：顺序与守卫逐行照抄。</summary>
        void ReleaseTail(IPanelDom dom, IPanelDisposeHost host, Action<string, Exception> logError)
        {
            host.ReleaseScreenSubscriptions();
            host.ReleaseAppearance();
            host.ReleaseSources();
            foreach (var kv in new List<KeyValuePair<string, object>>(Hosts))
            {
                if (kv.Value != null && dom != null && dom.CanRemove(kv.Value)) dom.Remove(kv.Value);
            }
            Hosts.Clear();
            var surface = host.ThemeSurface;
            PanelTheme.RestoreTheme(
                surface != null && surface.Root != null && surface.HasStyle,
                surface != null ? new Action<string, string>(surface.SetProperty) : null,
                surface != null && surface.HasRemoveProperty ? new Action<string>(surface.RemoveProperty) : null,
                ThemePrevious, logError);
            foreach (var off in new List<object>(ChannelOffs))
            {
                if (!(off is Action action)) continue;
                try { action(); }
                catch (Exception err) { logError?.Invoke("channel", err); }
            }
            ChannelOffs.Clear();
            host.ReleaseWelcome();
            foreach (var el in new List<object>(StyleEls))
            {
                if (el != null && dom != null && dom.CanRemove(el)) dom.Remove(el);
            }
            StyleEls.Clear();
            host.ReleaseWraps();
            host.ReleaseStore();
            host.DisconnectDomObserver();
        }
    }
}
