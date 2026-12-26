// Stronghold.Sim / PanelScreenCommit.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `syncActiveScreen` 在 `await mountScreen(ctx)` 之后的判据：
//   * `mountScreen` 导出的解析：具名 `mountScreen` 优先，其次 default 函数，都没有 → 点名 `CLIENT_SCREEN_NO_MOUNT`；
//   * 返回值 → cleanup：函数本身就是 cleanup；带 `unmount` 成员 → 调它；否则没有；
//   * 挂载返回后的 stale 判定：面板已关闭 / 注册点已 dispose / 已经不是当前那一份 / 路由变了 —— 任一条成立就
//     「跑一次 cleanup（若还没跑过）+ 收掉这一次挂载」，不再接管根元素。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelScreenCommit
    {
        public enum MountScreenExport
        {
            None,
            /// <summary>具名导出 `mountScreen(ctx)`。</summary>
            MountScreen,
            /// <summary>default 导出一个函数。</summary>
            Default,
        }

        /// <summary>`module.mountScreen` ?? `module.default`（后者须是函数）。</summary>
        public static MountScreenExport ResolveMountScreen(bool hasMountScreen, bool hasDefaultFunction)
        {
            if (hasMountScreen) return MountScreenExport.MountScreen;
            if (hasDefaultFunction) return MountScreenExport.Default;
            return MountScreenExport.None;
        }

        public enum CleanupKind
        {
            None,
            /// <summary>返回值本身就是 cleanup 函数。</summary>
            Function,
            /// <summary>返回值有 `unmount` 成员：调它。</summary>
            Unmount,
        }

        /// <summary>`entry.cleanup = typeof result === 'function' ? result : result?.unmount ...`。</summary>
        public static CleanupKind ResolveCleanup(bool resultIsFunction, bool hasUnmountMember)
        {
            if (resultIsFunction) return CleanupKind.Function;
            if (hasUnmountMember) return CleanupKind.Unmount;
            return CleanupKind.None;
        }

        /// <summary>
        /// 挂载返回后的 stale 判定。成立时调用方先跑一次 cleanup（若 `CleanupKind != None` 且还没跑过），
        /// 再走 `UnmountScreenEntry`，**不**接管根元素。
        /// </summary>
        public static bool StaleAfterMount(bool entryClosed, bool disposed, bool isActiveEntry, string currentRoute, string desiredRoute)
        {
            if (entryClosed || disposed || !isActiveEntry) return true;
            return currentRoute != desiredRoute;
        }

        /// <summary>stale 分支里要不要真的调 cleanup（模块返回值没有 cleanup 时不用）。</summary>
        public static bool ShouldRunStaleCleanup(CleanupKind kind, bool cleanupCalled)
            => kind != CleanupKind.None && !cleanupCalled;

        /// <summary>stale 分支的收尾：调用清理后走卸载（返回是否执行了 cleanup）。</summary>
        public static bool RunStaleCleanup(ScreenEntry entry, CleanupKind kind, Action unmount)
        {
            bool ran = false;
            if (kind != CleanupKind.None && !entry.CleanupCalled)
            {
                entry.CleanupCalled = true;
                try
                {
                    entry.Cleanup?.Invoke();
                    ran = true;
                }
                catch
                {
                    ran = true; // 抛错也算「跑过一次」，与 JS 的 cleanupCalled 先置真一致
                }
            }
            unmount?.Invoke();
            return ran;
        }
    }
}
