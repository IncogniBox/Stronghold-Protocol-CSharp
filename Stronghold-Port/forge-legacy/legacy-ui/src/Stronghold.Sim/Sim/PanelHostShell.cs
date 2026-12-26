// Stronghold.Sim / PanelHostShell.cs
//
// 逐行移植自 public/js/ui/extensions.js 的宿主外壳三处（apply 尾部 / subscribe / observeDom）：
//   * `apply(list)` 的尾巴（2204–2206）：有面板或整屏才订阅；**无论有没有**都 `void flush()`；
//   * `subscribe()`（2168–2173）：只订阅一次、dispose 后不订阅；先置 `subscribed = true`，再 `store.subscribe(flush)`，
//     最后 `observeDom()`；
//   * `observeDom()`（2156–2166）：已有观察者 / 已 dispose / 没有 `document` 目标 / 没有 `MutationObserver` 都不建；
//     建出来之后只观察 `{ childList, subtree, attributes, attributeFilter: ['data-mod-slot-key'] }`。
// 订阅函数、观察者与 document 目标都由宿主提供；这里固定次序与守卫。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public interface IPanelShellHost
    {
        /// <summary>`store.subscribe(() => { void flush(); })`。</summary>
        void StoreSubscribe();

        /// <summary>`doc && (doc.body || doc.documentElement)` 存在。</summary>
        bool HasDomTarget { get; }

        /// <summary>`typeof MutationObserver === 'function'`。</summary>
        bool HasMutationObserver { get; }

        /// <summary>`domObserver = new MutationObserver(onDomChanged); domObserver.observe(target, options);`。</summary>
        void CreateAndObserveDom(Dictionary<string, object> options);

        /// <summary>`void flush()`。</summary>
        void Flush();
    }

    public sealed class PanelHostShell
    {
        /// <summary>观察器的选项（顺序与源码字面量一致）。</summary>
        public static Dictionary<string, object> DomObserveOptions()
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["childList"] = true,
                ["subtree"] = true,
                ["attributes"] = true,
                ["attributeFilter"] = new List<object> { PanelDomSignals.SLOT_KEY_ATTR },
            };

        public PanelFlushScheduler Scheduler = new PanelFlushScheduler();
        /// <summary>`domObserver !== null`。</summary>
        public bool DomObserverCreated;

        /// <summary>`apply()` 的尾巴：<paramref name="accepted"/> = panels + screens 的条数。</summary>
        public void AfterApply(int accepted, IPanelShellHost host)
        {
            if (Scheduler.Disposed || host == null) return;
            if (accepted > 0) Subscribe(host);
            host.Flush();
        }

        /// <summary>`subscribe()`：返回 true = 这一次真的订阅了。</summary>
        public bool Subscribe(IPanelShellHost host)
        {
            if (host == null) return false;
            if (!Scheduler.Subscribe()) return false;
            host.StoreSubscribe();
            ObserveDom(host);
            return true;
        }

        /// <summary>`observeDom()`。</summary>
        public void ObserveDom(IPanelShellHost host)
        {
            if (DomObserverCreated || Scheduler.Disposed || host == null) return;
            if (!host.HasDomTarget || !host.HasMutationObserver) return;
            host.CreateAndObserveDom(DomObserveOptions());
            DomObserverCreated = true;
        }
    }
}
