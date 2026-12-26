// Stronghold.Sim / PanelFlushScheduler.cs
//
// 逐行移植自 public/js/ui/extensions.js 的**「什么时候再跑一轮」**三处判据：
//   * `flush()` 的再入闸（2008–2012 / 2085–2088）：dispose 后不进；已经在跑就把 `dirty` 置真、本轮结束再跑一次；
//   * `subscribe()`（2168–2173）：只订阅一次，dispose 后不再订阅；
//   * `onDomChanged(records)` 的门（2139–2154）：排队中 / 已 dispose / 没有面板 / 这批变更与槽位宿主无关 —— 一律不排，
//     其余置 `domFlushQueued` 并交给宿主按一帧一次调度（`rAF`，缺席时退宏任务）。
//   * `subtreeHasSlot(node)` / `hasSlotSignal(records)`（2120–2138）：DOM 观察器只认「宿主本身 / 子树里含宿主」与
//     「宿主自己的身份键变了」两类信号 —— 别的一切变化连回调都不该触发 flush。
// DOM 节点与变更记录是不透明的，只经 ISlotNode / ISlotMutation 观察。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelDomSignals
    {
        /// <summary>任意槽位容器（`[data-mod-slot]`）。</summary>
        public const string SLOT_SELECTOR = "[data-mod-slot]";

        /// <summary>宿主自己的身份键（`data-mod-slot-key`）—— 观察器的 `attributeFilter` 只收这一个名字。</summary>
        public const string SLOT_KEY_ATTR = "data-mod-slot-key";

        /// <summary>`subtreeHasSlot(node)`：只有元素节点可能匹配（文本节点直接跳过）。</summary>
        public static bool SubtreeHasSlot(ISlotNode node)
        {
            if (node == null || node.NodeType != 1) return false;
            if (node.HasMatches && node.Matches(SLOT_SELECTOR)) return true;
            return node.HasQuerySelector && node.QuerySelector(SLOT_SELECTOR);
        }

        /// <summary>
        /// `hasSlotSignal(records)`：属性变更只有「目标本身就是宿主」才算（`attributeFilter` 已把它限成
        /// `data-mod-slot-key`）；子节点变更看新增 / 移除的每个节点的子树里有没有宿主。
        /// </summary>
        public static bool HasSlotSignal(List<ISlotMutation> records)
        {
            if (records == null) return false;
            foreach (var rec in records)
            {
                if (rec == null) continue;
                if (rec.Type == "attributes")
                {
                    var el = rec.Target;
                    if (el != null && el.HasMatches && el.Matches(SLOT_SELECTOR)) return true;
                    continue;
                }
                if (rec.AddedNodes != null)
                    foreach (var node in rec.AddedNodes)
                        if (SubtreeHasSlot(node)) return true;
                if (rec.RemovedNodes != null)
                    foreach (var node in rec.RemovedNodes)
                        if (SubtreeHasSlot(node)) return true;
            }
            return false;
        }
    }

    /// <summary>DOM 节点在观察面上只需回答这三件事。</summary>
    public interface ISlotNode
    {
        /// <summary>`nodeType`（元素是 1）。</summary>
        int NodeType { get; }
        /// <summary>`typeof node.matches === 'function'`。</summary>
        bool HasMatches { get; }
        bool Matches(string selector);
        /// <summary>`typeof node.querySelector === 'function'`。</summary>
        bool HasQuerySelector { get; }
        /// <summary>`!!node.querySelector(selector)`。</summary>
        bool QuerySelector(string selector);
    }

    /// <summary>一条 `MutationRecord` 的观察面。</summary>
    public interface ISlotMutation
    {
        string Type { get; }
        ISlotNode Target { get; }
        List<ISlotNode> AddedNodes { get; }
        List<ISlotNode> RemovedNodes { get; }
    }

    /// <summary>flush 的再入 / 重跑 / 订阅 / DOM 排队状态。</summary>
    public sealed class PanelFlushScheduler
    {
        public bool Disposed;
        public bool Flushing;
        public bool Dirty;
        public bool Subscribed;
        public bool DomFlushQueued;

        public enum BeginAction
        {
            /// <summary>这一轮真的跑。</summary>
            Run,
            /// <summary>已经在跑：把 `dirty` 置真，本轮结束后再跑一次。</summary>
            MarkDirty,
            /// <summary>已 dispose：什么都不做。</summary>
            Skip,
        }

        /// <summary>`flush()` 的前三行。</summary>
        public BeginAction Begin()
        {
            if (Disposed) return BeginAction.Skip;
            if (Flushing) { Dirty = true; return BeginAction.MarkDirty; }
            Flushing = true;
            return BeginAction.Run;
        }

        /// <summary>`finally { flushing = false; if (dirty &amp;&amp; !disposed) { dirty = false; void flush(); } }`。
        /// 返回 true 表示调用方要再跑一轮。</summary>
        public bool End()
        {
            Flushing = false;
            if (Dirty && !Disposed) { Dirty = false; return true; }
            return false;
        }

        /// <summary>`subscribe()`：只订阅一次、dispose 后不订阅。返回 true = 这一次真的订阅了。</summary>
        public bool Subscribe()
        {
            if (Subscribed || Disposed) return false;
            Subscribed = true;
            return true;
        }

        public enum DomAction
        {
            Ignore,
            /// <summary>交给宿主按一帧一次调度（`rAF`，缺席时退宏任务）。</summary>
            Queue,
        }

        /// <summary>`onDomChanged(records)` 的门。<paramref name="hasSlotSignal"/> = `hasSlotSignal(records)`。</summary>
        public DomAction OnDomChanged(bool hasSlotSignal, bool panelsEmpty)
        {
            if (DomFlushQueued || Disposed || panelsEmpty) return DomAction.Ignore;
            if (!hasSlotSignal) return DomAction.Ignore;
            DomFlushQueued = true;
            return DomAction.Queue;
        }

        /// <summary>那一帧到了：`domFlushQueued = false; void flush();`。</summary>
        public void DomFlushRan() => DomFlushQueued = false;
    }
}
