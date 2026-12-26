// Stronghold.Sim / PanelScreenSync.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `syncActiveScreen()`（1814–1899 行）：整屏路由对账的装配链 ——
//   * `disposed` 立即返回；取当前路由，`desired` = 第一个路由匹配且没被点名的整屏；
//   * 当前屏与 `desired` 的键 / URL / 路由任一项变了（或没有 desired）→ 先收掉当前屏；
//   * 没有 desired、或当前屏还在 → 什么都不做；
//   * 宿主 / 根元素不可用 → `CLIENT_SCREEN_NO_HOST`（原生界面保留可见）；
//   * 建 entry、记根元素原属性 → 注入自带样式表（`styleEls.slice(styleStart)`）→ 基线样式 → 建并挂宿主；
//   * import 模块 → `mountScreen` / default 导出 → `await mountScreen(ctx)`，每一步失败都走 `PanelScreenMount.Fail`；
//   * 返回值 → cleanup；挂载返回后的 stale 判定（关闭 / dispose / 不再是当前那份 / 路由变了）→ 跑 cleanup 再收掉；
//   * 接管根元素两个属性、显示宿主、`mounted.set(key, {…, screenEntry})`。
// 异步 import / factory / DOM / 收屏（`PanelScreenTeardown`）都在 IPanelScreenSyncHost 之后。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public interface IPanelScreenSyncHost
    {
        /// <summary>`disposed`。</summary>
        bool Disposed { get; }

        /// <summary>`injectStylesOnce(rec)`：已经注入过也算成功。</summary>
        bool InjectStylesOnce(Dictionary<string, object> rec);

        /// <summary>`installScreenBaseStyle()`。</summary>
        bool InstallScreenBaseStyle();

        /// <summary>`screenHost()`。</summary>
        object ScreenHost { get; }

        /// <summary>`screenRoot()`。</summary>
        object ScreenRoot { get; }

        /// <summary>`typeof parent.appendChild === 'function'`。</summary>
        bool CanAppend(object el);

        /// <summary>`typeof root.setAttribute === 'function'`。</summary>
        bool CanSetAttribute(object el);

        /// <summary>`typeof root.getAttribute === 'function'`。</summary>
        bool RootHasGetAttribute { get; }

        /// <summary>`root.getAttribute(name)`（不可读时回 null）。</summary>
        object RootGetAttribute(string name);

        /// <summary>`root.setAttribute(name, value)`。</summary>
        void RootSetAttribute(string name, string value);

        /// <summary>`styleEls`（注入顺序的那一份）。</summary>
        List<object> StyleEls { get; }

        /// <summary>`createElement('div')` + 属性 + 固定样式 + `parent.appendChild`（见 `PanelScreenMount.CreateHost`）。</summary>
        object CreateHost(object parent, Dictionary<string, object> rec);

        /// <summary>`await importModule(url)`；失败时抛异常。</summary>
        object ImportModule(string url);

        /// <summary>`typeof module.mountScreen === 'function'`。</summary>
        bool HasMountScreen(object module);

        /// <summary>`typeof module.default === 'function'`。</summary>
        bool HasDefaultFunction(object module);

        /// <summary>`await mountScreen(panelContext(rec, host, null))`；抛错即挂载失败。</summary>
        object CallMountScreen(object module, Dictionary<string, object> rec, object host);

        /// <summary>`typeof result === 'function'`。</summary>
        bool IsFunction(object result);

        /// <summary>`typeof result.unmount === 'function'`。</summary>
        bool HasUnmountMember(object result);

        /// <summary>把函数结果包成 `Action`。</summary>
        Action AsAction(object result);

        /// <summary>调 `result.unmount()`。</summary>
        void InvokeUnmountMember(object result);

        /// <summary>`host.style.visibility = value`。</summary>
        void SetHostVisibility(object host, string value);

        /// <summary>`selectRoute(store.get())` —— 挂载返回后的路由复查。</summary>
        string CurrentRoute { get; }

        /// <summary>`unmountScreenEntry(entry)`（`PanelScreenTeardown`，并清掉它占的 active）。</summary>
        void UnmountScreen(ScreenEntry entry);
    }

    public static class PanelScreenSync
    {
        public sealed class Result
        {
            public ScreenEntry Active;
            public readonly List<object> Refusals = new List<object>();
            public readonly List<object> Ops = new List<object>();
        }

        /// <summary>`syncActiveScreen()`。返回新的 `activeScreen`（收掉后为 null）。</summary>
        public static Result Run(List<object> screens, string route, ScreenEntry activeScreen,
            HashSet<string> blockedPanels, Dictionary<string, object> mounted,
            IPanelScreenSyncHost host)
        {
            var res = new Result { Active = activeScreen };
            if (host == null || host.Disposed) return res;

            var desired = PanelMountPlan.DesiredScreen(screens, route, blockedPanels);
            if (activeScreen != null)
            {
                var activeRec = activeScreen.Rec;
                var activeShape = new Dictionary<string, object>(StringComparer.Ordinal) { ["rec"] = activeRec };
                if (PanelMountPlan.ScreenNeedsRemount(activeShape, desired, route))
                {
                    host.UnmountScreen(activeScreen);
                    res.Ops.Add("unmount:" + KeyOf(activeRec));
                    activeScreen = null;
                }
            }
            res.Active = activeScreen;
            if (desired == null || activeScreen != null) return res;

            object parent = host.ScreenHost;
            object root = host.ScreenRoot;
            if (parent == null || !host.CanAppend(parent) || root == null || !host.CanSetAttribute(root))
            {
                Fail(ref res, blockedPanels, host, desired, null, "noHost");
                return res;
            }

            string desiredKey = KeyOf(desired);
            var entry = new ScreenEntry
            {
                Rec = desired,
                Host = null,
                Root = root,
                Hidden = false,
                Closed = false,
                Cleanup = null,
                CleanupCalled = false,
                StyleEls = new List<object>(),
                RootBeforeActive = host.RootHasGetAttribute ? host.RootGetAttribute("data-mod-screen-active") : null,
                RootBeforeRoute = host.RootHasGetAttribute ? host.RootGetAttribute("data-mod-screen-route") : null,
            };
            activeScreen = entry;

            int styleStart = host.StyleEls != null ? host.StyleEls.Count : 0;
            if (!host.InjectStylesOnce(desired))
            {
                entry.StyleEls = Slice(host.StyleEls, styleStart);
                Fail(ref res, blockedPanels, host, desired, entry, "style");
                return res;
            }
            entry.StyleEls = Slice(host.StyleEls, styleStart);
            if (!host.InstallScreenBaseStyle())
            {
                Fail(ref res, blockedPanels, host, desired, entry, "styleHost");
                return res;
            }

            object hostEl = host.CreateHost(parent, desired);
            if (hostEl == null)
            {
                Fail(ref res, blockedPanels, host, desired, entry, "create");
                return res;
            }
            entry.Host = hostEl;

            object module;
            try { module = host.ImportModule(Str(desired, "url")); }
            catch (Exception err)
            {
                Fail(ref res, blockedPanels, host, desired, entry, "import", Str(desired, "url"), err.Message);
                return res;
            }

            var export = PanelScreenCommit.ResolveMountScreen(host.HasMountScreen(module), host.HasDefaultFunction(module));
            if (export == PanelScreenCommit.MountScreenExport.None)
            {
                Fail(ref res, blockedPanels, host, desired, entry, "noMount");
                return res;
            }

            object result;
            try { result = host.CallMountScreen(module, desired, hostEl); }
            catch (Exception err)
            {
                Fail(ref res, blockedPanels, host, desired, entry, "mount", null, err.Message);
                return res;
            }

            var kind = PanelScreenCommit.ResolveCleanup(host.IsFunction(result), host.HasUnmountMember(result));
            if (kind == PanelScreenCommit.CleanupKind.Function) entry.Cleanup = host.AsAction(result);
            else if (kind == PanelScreenCommit.CleanupKind.Unmount)
            {
                object captured = result;
                entry.Cleanup = () => host.InvokeUnmountMember(captured);
            }

            if (PanelScreenCommit.StaleAfterMount(entry.Closed, host.Disposed, ReferenceEquals(activeScreen, entry),
                host.CurrentRoute, Str(desired, "screenRoute")))
            {
                PanelScreenCommit.RunStaleCleanup(entry, kind, () => host.UnmountScreen(entry));
                res.Ops.Add("stale:" + desiredKey);
                res.Active = null;
                return res;
            }

            host.RootSetAttribute("data-mod-screen-active", "true");
            host.RootSetAttribute("data-mod-screen-route", Str(desired, "screenRoute"));
            entry.Hidden = true;
            host.SetHostVisibility(hostEl, "visible");
            mounted[desiredKey] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rec"] = desired,
                ["host"] = hostEl,
                ["unmount"] = (Action)(() => host.UnmountScreen(entry)),
                ["key"] = null,
                ["screenEntry"] = entry,
            };
            res.Ops.Add("claim:" + desiredKey);
            res.Active = activeScreen;
            return res;
        }

        static void Fail(ref Result res, HashSet<string> blockedPanels, IPanelScreenSyncHost host,
            Dictionary<string, object> rec, ScreenEntry entry, string stage, string url = null, string message = null)
        {
            string key = KeyOf(rec);
            blockedPanels?.Add(key);
            var f = PanelScreenMount.Fail(key, stage, url, message);
            if (f != null) res.Refusals.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["code"] = f.Code, ["detail"] = f.Detail,
            });
            res.Ops.Add("fail:" + (f != null ? f.Code : stage));
            if (entry != null)
            {
                host.UnmountScreen(entry);
                res.Active = null;
            }
        }

        static List<object> Slice(List<object> list, int start)
        {
            if (list == null) return new List<object>();
            if (start <= 0) return new List<object>(list);
            if (start >= list.Count) return new List<object>();
            return list.GetRange(start, list.Count - start);
        }

        static string KeyOf(Dictionary<string, object> d)
            => d != null && d.TryGetValue("key", out var v) && v is string s ? s : null;

        static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is string s ? s : null;
    }
}
