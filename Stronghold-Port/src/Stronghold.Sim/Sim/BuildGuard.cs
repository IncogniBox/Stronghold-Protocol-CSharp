// Stronghold.Sim / BuildGuard.cs
//
// 逐行移植自 public/js/ui/buildGuard.js 的「这页在跑旧构建」守卫：`checkBuildOnce` 的状态判定与
// `startBuildGuard` 的循环体（首次记录 / 相同即为当前 / 新 tag 要连续两次才动作、比赛中的旧构建只报 stale、
// 读不到构建永远不刷新）。取构建、是否在比赛中、刷新、onStale 全部由宿主注入；计时器在宿主侧。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class BuildGuardConstants
    {
        public const double BUILD_CHECK_MS = 60000;
        public const double BUILD_FETCH_TIMEOUT_MS = 5000;
        public const int BUILD_CONFIRMATIONS = 2;
    }

    public sealed class BuildGuard
    {
        readonly Func<string> fetch;
        readonly Func<bool> inMatch;
        readonly Action<string, string, bool> onStale;
        readonly Action reload;

        string known;       // 这一页在跑的构建（只在内存里）
        string candidate;   // 最近看到的新构建
        double seen;        // 连续报同一个 candidate 的次数
        bool stale;
        bool stopped;

        /// <summary>`fetch` 返回 null = 这次读不到构建（服务器重启 / 没字段 / 超时）。</summary>
        public BuildGuard(Func<string> fetch, Func<bool> inMatch = null,
            Action<string, string, bool> onStale = null, Action reload = null)
        {
            this.fetch = fetch;
            this.inMatch = inMatch ?? (() => false);
            this.onStale = onStale;
            this.reload = reload;
        }

        /// <summary>一次检查（对已经知道的构建）。status：first / current / new / unknown / stale / stopped。</summary>
        public Dictionary<string, object> Check()
        {
            if (stopped) return M("status", "stopped", "build", null);
            string build = fetch == null ? null : fetch();
            if (string.IsNullOrEmpty(build))
            {
                // 读不到构建：既不算新也不算旧，也永远不刷新
                var unknown = M("status", "unknown", "build", null);
                return unknown;
            }
            Dictionary<string, object> r;
            if (string.IsNullOrEmpty(known))
            {
                known = build;
                r = M("status", "first", "build", build);
                return r;
            }
            if (known == build)
            {
                candidate = null;
                seen = 0;
                return M("status", "current", "build", build);
            }
            // 换了构建：只有连续 BUILD_CONFIRMATIONS 次报同一个 tag 才动作
            if (candidate != build)
            {
                candidate = build;
                seen = 1;
            }
            else seen++;
            if (seen < BuildGuardConstants.BUILD_CONFIRMATIONS) return M("status", "new", "build", build);
            bool first = !stale;
            stale = true;
            bool waiting = inMatch();
            if (first && onStale != null)
            {
                try { onStale(build, known, waiting); } catch { /* 监听者自己的问题 */ }
            }
            if (!waiting)
            {
                stopped = true;
                if (reload != null) reload();
            }
            return M("status", "stale", "build", build, "known", known);
        }

        public bool Stale() => stale;
        public string Known() => known;
        public void Stop() => stopped = true;

        static Dictionary<string, object> M(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
    }
}
