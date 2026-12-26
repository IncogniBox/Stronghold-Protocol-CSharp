// Stronghold.Sim / ModComponents.cs
//
// 逐行移植自 public/js/ui/modComponents.js 的纯逻辑：引擎**具名组件**的注册表、包裹链的依次求值、
// 以及某一环坏掉时退回链条下方那一份（最内层就是引擎自己的实现）并只点名一次。
//
// 组件 / wrapper 的渲染结果在本层用标记对象表示（引擎的宿主各自解释）：
//   { __impl: true, name: "impl", props }   —— 引擎自己那份（JS 里的 `h(impl, props)`）
//   { __wrap: tag, orig, props }            —— 某一环 wrapper 的产物，orig 是它下方那一份
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class ModComponents
    {
        /// <summary>引擎具名组件的闭枚举（每个 id 在渲染树里有一处 `ModComponent(id, impl)`）。</summary>
        public static readonly List<string> MOD_COMPONENT_IDS = new List<string>
        {
            "game.bondStrip", "game.hud.topBar", "game.shopCard", "loadout.detail",
            "lobby.modPicker", "lobby.modManager", "room.modManager",
            "briefing.bonds", "briefing.banned", "sweep.bonds",
        };

        /// <summary>改写方式：`wrap` 包一层（内层结果作为 `orig` 交给它）；`replace` 整段换掉（`orig` 是 `null`）。</summary>
        public static readonly List<string> MOD_WRAP_MODES = new List<string> { "wrap", "replace" };

        /// <summary>链上的一环（C 层注册点造好后交给 <see cref="SetComponentWraps"/>）。</summary>
        public sealed class Link
        {
            /// <summary>组件 id（报告文案用）。</summary>
            public string Component;
            /// <summary>包 id / 面板 id。</summary>
            public string Pack;
            public string Panel;
            /// <summary>MOD_WRAP_MODES 之一。</summary>
            public string Mode;
            /// <summary>这一帧的只读快照：props → ctx。</summary>
            public Func<object, object> MakeCtx;
            /// <summary>`wrap(ctx)` → `(orig) => vnode`（返回不是函数就是坏的一环，按原样交给 TypeOf 描述）。</summary>
            public Func<object, object> Wrap;
            /// <summary>失败点名：(code, message)。</summary>
            public Action<string, string> Report;
            /// <summary>已经点名过的 code（同一个 code 只报第一次）。</summary>
            public HashSet<string> Reported;
        }

        /// <summary>component id → 链（内层在前）。空 = 没有任何包声明 wraps。</summary>
        static readonly Dictionary<string, List<Link>> chains = new Dictionary<string, List<Link>>(StringComparer.Ordinal);
        /// <summary>有链的组件 id。</summary>
        static readonly HashSet<string> wrapped = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>链表的签名：只有变了才让页面重画。</summary>
        static string signature = "";

        /// <summary>
        /// 定义一个引擎组件：没有链时直接 `impl(props)`；有链时按次序求值。
        /// id 不在名单里是引擎自己的编程错误（直接抛）。
        /// </summary>
        public static Func<object, object> ModComponent(string id, object impl)
        {
            if (!(impl is Func<object, object> fn))
                throw new Exception("[mod-components] \"" + id + "\" has no implementation (modComponent(id, impl))");
            if (!MOD_COMPONENT_IDS.Contains(id))
                throw new Exception("[mod-components] \"" + id + "\" is not a declared engine component (one of: "
                    + string.Join(", ", MOD_COMPONENT_IDS) + ")");
            return props => wrapped.Contains(id) ? RenderChain(id, fn, props) : fn(props);
        }

        /// <summary>换掉整个链表（传进来的是已经排好序的链；空数组 / 非数组的项被忽略）。返回链表是否真的变了。</summary>
        public static bool SetComponentWraps(Dictionary<string, List<Link>> table)
        {
            chains.Clear();
            wrapped.Clear();
            if (table != null)
            {
                foreach (var kv in table)
                {
                    if (kv.Value == null || kv.Value.Count == 0) continue;
                    chains[kv.Key] = new List<Link>(kv.Value);
                    wrapped.Add(kv.Key);
                }
            }
            string next = string.Join(",", MOD_COMPONENT_IDS
                .Where(id => chains.ContainsKey(id))
                .Select(id => id + ":" + chains[id].Count));
            bool changed = next != signature;
            signature = next;
            return changed;
        }

        /// <summary>撤掉所有链（dispose）：注册表不再改写任何组件。</summary>
        public static void ClearComponentWraps()
        {
            chains.Clear();
            wrapped.Clear();
            signature = "";
        }

        /// <summary>现在被改写的组件 id（按 MOD_COMPONENT_IDS 的次序）。</summary>
        public static List<object> WrappedComponentIds()
            => MOD_COMPONENT_IDS.Where(id => wrapped.Contains(id)).Cast<object>().ToList();

        /// <summary>某个组件的链（只读视图：包、面板、方式）。</summary>
        public static List<object> ComponentWrapLinks(string id)
        {
            var outp = new List<object>();
            if (!chains.TryGetValue(id, out var links)) return outp;
            foreach (var link in links)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pack"] = link.Pack, ["panel"] = link.Panel, ["mode"] = link.Mode,
                });
            return outp;
        }

        /// <summary>引擎自己那份的 vnode 标记（JS 的 `h(impl, props)`）。</summary>
        public static object ImplVNode(object props) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["__impl"] = true, ["name"] = "impl", ["props"] = props,
        };

        /// <summary>wrapper 产物的 vnode 标记。</summary>
        public static object WrapVNode(object tag, object orig, object props)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["__wrap"] = tag, ["orig"] = orig, ["props"] = props,
            };

        /// <summary>求值一环：`wrap(ctx)` 返回 `(orig) => vnode`；坏了返回 null（调用方退回 orig）。</summary>
        static object ApplyLink(Link link, object orig, object props)
        {
            object render;
            try
            {
                render = link.Wrap(link.MakeCtx(props));
            }
            catch (Exception err)
            {
                Fail(link, "CLIENT_WRAP_THREW", "its wrap(ctx) threw: " + Describe(err));
                return null;
            }
            if (!(render is Func<object, object> fn))
            {
                Fail(link, "CLIENT_WRAP_NO_RENDER",
                    "its wrap(ctx) returned " + TypeOf(render) + " instead of a function (orig) => vnode");
                return null;
            }
            object outp;
            try
            {
                outp = fn(orig);
            }
            catch (Exception err)
            {
                Fail(link, "CLIENT_WRAP_THREW", "rendering the wrapper threw: " + Describe(err));
                return null;
            }
            if (outp == null)
            {
                Fail(link, "CLIENT_WRAP_NO_RENDER", "the wrapper rendered nothing (null / undefined)");
                return null;
            }
            return outp;
        }

        /// <summary>
        /// 依次求值一条链：最内层是引擎自己的组件，每一环拿链条下方那一份当 `orig`
        /// （`replace` 档拿到 null）。任何一环坏了就退回它下面那一份。
        /// </summary>
        static object RenderChain(string id, Func<object, object> impl, object props)
        {
            var links = chains[id];
            object rendered = ImplVNode(props);
            foreach (var link in links)
            {
                object below = rendered;
                object outp = ApplyLink(link, link.Mode == "replace" ? null : below, props);
                rendered = outp == null ? below : outp;
            }
            return rendered;
        }

        /// <summary>一条链上的一环坏了：同一个 code 只点名一次。</summary>
        static void Fail(Link link, string code, string why)
        {
            if (link.Reported == null) link.Reported = new HashSet<string>(StringComparer.Ordinal);
            if (!link.Reported.Add(code)) return;
            link.Report?.Invoke(code, "panel \"" + link.Pack + "/" + link.Panel + "\" "
                + (link.Mode == "replace" ? "replaces" : "wraps") + " \"" + link.Component + "\" and " + why
                + " — this render falls back to the chain below it (for the innermost link: the engine's own component)");
        }

        static string Describe(Exception err) => err.Message;

        static string TypeOf(object v)
        {
            if (v == null) return "null";
            if (v is List<object>) return "an array";
            if (v is string) return "string";
            if (v is bool) return "boolean";
            if (v is double || v is int || v is long) return "number";
            if (v is Delegate) return "function";
            return "object";
        }
    }
}
