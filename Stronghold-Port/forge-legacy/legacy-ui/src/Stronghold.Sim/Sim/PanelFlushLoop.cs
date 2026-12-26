// Stronghold.Sim / PanelFlushLoop.cs
//
// 逐行移植自 public/js/ui/extensions.js `flush()` 的主循环本体（2013–2079 行）：
//   * 逐声明：`blockedPanels` 已点名 → 跳过；预检（requires / gate）→ 点名或「还没到时候」；
//   * 声明了 `wraps`：`registerWraps` 失败 ⇒ 整个面板不落地；自带样式表在**改写生效之前**注入；只改写的模块不建空容器；
//   * `hostTargets` 为空就是「宿主还没渲染出来」，不记任何东西；样式装不上 ⇒ 每个挂载键进 `blocked`；
//   * 逐宿主：旧挂载脱离文档 / 换了身份 ⇒ 先收后挂；可重复宿主或身份没变 ⇒ 保留；`blocked` 里的键不再重试；
//     `ensureHost` 造不出元素 ⇒ 跳过；否则 `mounted.set(mk, {rec, host, unmount:null, key})` 后交宿主 `mountOne`。
// 异步 import / factory 调用 / DOM 都在 IPanelFlushLoopHost 之后，这里只做判据与记账。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>flush 循环里必须由宿主完成的那几件事（异步 import、样式注入、DOM、factory 调用）。</summary>
    public interface IPanelFlushLoopHost
    {
        /// <summary>`disposed`：一旦为真，循环立刻停下（不再碰任何宿主）。</summary>
        bool Disposed { get; }

        /// <summary>`registerWraps(rec)` 的结果（失败时它自己已把面板记进 `blockedPanels` 并点名）。</summary>
        bool RegisterWraps(Dictionary<string, object> rec);

        /// <summary>`injectStylesOnce(rec)`：已经注入过也算成功。</summary>
        bool InjectStylesOnce(Dictionary<string, object> rec);

        /// <summary>`wrapMounts.get(rec.key)`：`false` 表示「只改写、不挂载」。没有该键时回 null。</summary>
        object WrapMountValue(Dictionary<string, object> rec);

        /// <summary>`hostTargets(rec)`：这一次要挂的容器（`{el,key}`）。</summary>
        List<object> HostTargets(Dictionary<string, object> rec);

        /// <summary>`unmountMount(mk, entry)`：收掉旧挂载（`unmount` 异常不外溢）。</summary>
        void UnmountMount(string mountKey, Dictionary<string, object> entry);

        /// <summary>`ensureHost(rec, container, mk)`：造不出元素时回 null。</summary>
        object EnsureHost(Dictionary<string, object> rec, object container, string mountKey);

        /// <summary>`await mountOne(rec, host, mk, key)`：import / factory / 失败记账都在这里。</summary>
        void MountOne(Dictionary<string, object> rec, object host, string mountKey, object key);
    }

    public static class PanelFlushLoop
    {
        /// <summary>循环跑完之后的产出（点名、玩家提示、以及给对拍看的动作序列）。</summary>
        public sealed class Result
        {
            public readonly List<object> Refusals = new List<object>();
            public readonly List<object> Notifies = new List<object>();
            public readonly List<object> Ops = new List<object>();
            public bool Aborted;
        }

        /// <summary>`flush()` 的逐声明主循环。状态表（<paramref name="blockedPanels"/> / <paramref name="blocked"/> /
        /// <paramref name="mounted"/>）由调用方持有，这里只按源码的次序读写。</summary>
        public static Result Run(List<object> panels, Dictionary<string, object> env, object storeState,
            Func<object, object, Dictionary<string, object>> readGate,
            HashSet<string> blockedPanels, HashSet<string> blocked,
            Dictionary<string, object> mounted, IPanelFlushLoopHost host)
        {
            var res = new Result();
            if (host == null) return res;
            if (host.Disposed) { res.Aborted = true; return res; }
            if (panels == null) return res;

            foreach (var raw in panels)
            {
                if (host.Disposed) { res.Aborted = true; res.Ops.Add("abort"); return res; }
                var rec = raw as Dictionary<string, object>;
                if (rec == null) continue;
                string recKey = Str(rec, "key");
                if (recKey != null && blockedPanels != null && blockedPanels.Contains(recKey)) continue;

                var pre = PanelFlush.Precheck(rec, env, storeState, readGate);
                if (pre.Action == PanelFlush.PrecheckAction.Blocked)
                {
                    blockedPanels?.Add(recKey);
                    res.Refusals.Add(Refusal(pre.Code, pre.Detail));
                    if (pre.NotifyText != null) res.Notifies.Add(pre.NotifyText);
                    res.Ops.Add("precheck-blocked:" + recKey);
                    continue;
                }
                if (pre.Action == PanelFlush.PrecheckAction.SkipForNow)
                {
                    res.Ops.Add("gate-skip:" + recKey);
                    continue;
                }

                // 组件级改写与槽位挂载互相独立；声明用不了 ⇒ 整个面板不落地。
                if (WrapsCount(rec) > 0)
                {
                    if (!host.RegisterWraps(rec)) { res.Ops.Add("wrap-blocked:" + recKey); continue; }
                    if (!host.InjectStylesOnce(rec))
                    {
                        blockedPanels?.Add(recKey);
                        res.Ops.Add("wrap-styles-blocked:" + recKey);
                        continue;
                    }
                    if (IsFalse(host.WrapMountValue(rec))) { res.Ops.Add("wrap-only:" + recKey); continue; }
                }

                var targets = host.HostTargets(rec);
                if (targets == null || targets.Count == 0) { res.Ops.Add("no-targets:" + recKey); continue; }

                if (!host.InjectStylesOnce(rec))
                {
                    foreach (var t in targets)
                    {
                        var td = t as Dictionary<string, object>;
                        object key = td != null && td.TryGetValue("key", out var kv) ? kv : null;
                        blocked?.Add(PanelMountPlan.MountKeyOf(rec, key));
                    }
                    res.Ops.Add("styles-blocked:" + recKey);
                    continue;
                }

                bool repeatable = IsRepeatable(rec);
                foreach (var t in targets)
                {
                    if (host.Disposed) { res.Aborted = true; res.Ops.Add("abort"); return res; }
                    var td = t as Dictionary<string, object>;
                    object el = td != null && td.TryGetValue("el", out var ev) ? ev : null;
                    object key = td != null && td.TryGetValue("key", out var kv) ? kv : null;
                    string mk = PanelMountPlan.MountKeyOf(rec, key);

                    if (mounted != null && mounted.TryGetValue(mk, out var hadRaw))
                    {
                        var had = hadRaw as Dictionary<string, object>;
                        if (PanelMounts.DecideHost(had, el, repeatable, key) == PanelMounts.HostAction.Keep)
                        {
                            res.Ops.Add("keep:" + mk);
                            continue;
                        }
                        host.UnmountMount(mk, had);
                        res.Ops.Add("unmount:" + mk);
                    }
                    if (blocked != null && blocked.Contains(mk)) { res.Ops.Add("blocked-key:" + mk); continue; }
                    object hostEl = host.EnsureHost(rec, el, mk);
                    if (hostEl == null) { res.Ops.Add("no-host:" + mk); continue; }
                    mounted[mk] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["rec"] = rec,
                        ["host"] = hostEl,
                        ["unmount"] = null,
                        ["key"] = key,
                    };
                    res.Ops.Add("mount:" + mk);
                    host.MountOne(rec, hostEl, mk, key);
                }
            }
            return res;
        }

        /// <summary>对拍用的终态快照：点名 / 提示 / 动作 + 三张表的排序视图。</summary>
        public static Dictionary<string, object> Snapshot(Result res, IEnumerable<string> blockedPanels,
            IEnumerable<string> blocked, IEnumerable<string> mountedKeys)
        {
            var bp = new List<object>();
            if (blockedPanels != null) foreach (var k in blockedPanels) bp.Add(k);
            bp.Sort((a, b) => string.CompareOrdinal(a as string, b as string));
            var bl = new List<object>();
            if (blocked != null) foreach (var k in blocked) bl.Add(k);
            bl.Sort((a, b) => string.CompareOrdinal(a as string, b as string));
            var mk = new List<object>();
            if (mountedKeys != null) foreach (var k in mountedKeys) mk.Add(k);
            mk.Sort((a, b) => string.CompareOrdinal(a as string, b as string));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refusals"] = res.Refusals,
                ["notifies"] = res.Notifies,
                ["ops"] = res.Ops,
                ["aborted"] = res.Aborted,
                ["blockedPanels"] = bp,
                ["blocked"] = bl,
                ["mounted"] = mk,
            };
        }

        static Dictionary<string, object> Refusal(string code, string detail)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["detail"] = detail };

        static int WrapsCount(Dictionary<string, object> rec)
        {
            if (rec != null && rec.TryGetValue("wraps", out var w))
            {
                if (w is List<object> list) return list.Count;
                if (w is object[] arr) return arr.Length;
            }
            return 0;
        }

        static bool IsRepeatable(Dictionary<string, object> rec)
        {
            string slot = Str(rec, "slot");
            return slot != null && UiPanelDecls.MOD_PANEL_REPEATABLE.Contains(slot);
        }

        static bool IsFalse(object v) => v is bool b && !b;

        static string Str(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is string s ? s : null;
    }
}
