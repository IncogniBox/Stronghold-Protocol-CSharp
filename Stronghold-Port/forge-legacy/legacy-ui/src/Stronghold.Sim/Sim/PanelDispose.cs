// Stronghold.Sim / PanelDispose.cs
//
// 逐行移植自 public/js/ui/extensions.js `dispose()`（2276–2339 行）的后半段：整屏与挂载收完之后，
// 注册点还要把「注入过一次的东西」一件一件收回来 —— 顺序是这一段的全部内容：
//   整屏退订 → 外观提供者 → 加载源提供者 → 宿主元素 → 主题变量（按名字恢复原值）→ 包通道退订 →
//   welcome 快照退订 → 样式表元素 → 组件级改写链 → store 退订 → DOM 观察者。
// 每一步都由宿主完成（它握着那边的表），这里只固定**次序**与几条守卫（已 dispose 直接返回、主题宿主不可用就停、
// 非函数的退订项跳过、单个退订抛错只记一行）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>`dispose()` 后半段里必须由宿主完成的那几步（顺序即调用顺序）。</summary>
    public interface IPanelDisposeHost
    {
        /// <summary>`screenSubscriptions` 的每一条退订，然后清空这张表。</summary>
        void ReleaseScreenSubscriptions();

        /// <summary>`clearAppearanceLookup(); appearanceProvider = null;`。</summary>
        void ReleaseAppearance();

        /// <summary>`clearSourceOrder(); sourcesProvider = null;`。</summary>
        void ReleaseSources();

        /// <summary>`unsubscribeWelcome()` + `welcomeSnapshot = null`。</summary>
        void ReleaseWelcome();

        /// <summary>`clearComponentWraps(); wrapLinks / wrapMounts / wrapModules 清空`。</summary>
        void ReleaseWraps();

        /// <summary>`unsubscribe()` + `unsubscribe = null` + `subscribed = false`。</summary>
        void ReleaseStore();

        /// <summary>`domObserver.disconnect()` + `domObserver = null` + `domFlushQueued = false`。</summary>
        void DisconnectDomObserver();

        /// <summary>主题变量恢复要写到哪里（`themeHost()`）；宿主不支持时返回 null。</summary>
        IThemeRestoreSurface ThemeSurface { get; }
    }

    /// <summary>`themeHost()` 的写面：`:root` 的 `style.setProperty` / `removeProperty`。</summary>
    public interface IThemeRestoreSurface
    {
        /// <summary>`root`（不可用时 null ⇒ 主题恢复整段停住）。</summary>
        object Root { get; }

        /// <summary>`!!root.style`。</summary>
        bool HasStyle { get; }

        /// <summary>`root.style.setProperty(name, value)`。</summary>
        void SetProperty(string name, string value);

        /// <summary>`typeof root.style.removeProperty === 'function'`。</summary>
        bool HasRemoveProperty { get; }

        /// <summary>`root.style.removeProperty(name)`。</summary>
        void RemoveProperty(string name);
    }
}
