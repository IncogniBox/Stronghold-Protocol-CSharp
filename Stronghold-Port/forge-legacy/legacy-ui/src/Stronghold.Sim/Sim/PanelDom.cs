// Stronghold.Sim / PanelDom.cs
//
// 面板注册点的 DOM 边界：`ui/extensions.js` 里那些 `document.createElement` / `appendChild` / `setAttribute` /
// `remove` 的调用，在移植层只认这一个小接口 —— 浏览器壳、Node 用例与 Unity 宿主各自实现它，注册点的判据本身
// 不直接碰 DOM（与 JS 的「纯逻辑 + 注入的 dom」同一条边界）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public interface IPanelDom
    {
        /// <summary>`document.createElement(tag)`；宿主不支持时返回 null（与 JS 里那个 `null` 分支一致）。</summary>
        object CreateElement(string tag);

        /// <summary>`typeof host.appendChild === 'function'`。</summary>
        bool CanAppend(object host);

        /// <summary>`typeof el.remove === 'function'`。</summary>
        bool CanRemove(object el);

        /// <summary>`el.parentNode`（没有时返回 null）。</summary>
        object ParentNode(object el);

        /// <summary>`typeof parent.removeChild === 'function'`（`remove()` 不存在时的回退路径）。</summary>
        bool CanRemoveChild(object parent);

        void AppendChild(object host, object child);

        /// <summary>`parent.removeChild(child)`。</summary>
        void RemoveChild(object parent, object child);

        /// <summary>`el.setAttribute(name, value)`（宿主没有这个方法时应当静默）。</summary>
        void SetAttribute(object el, string name, string value);

        /// <summary>`typeof el.setAttribute === 'function'`。</summary>
        bool CanSetAttribute(object el);

        /// <summary>`el.getAttribute(name)`（没有这个方法或属性不存在时返回 null）。</summary>
        string GetAttribute(object el, string name);

        /// <summary>`typeof el.removeAttribute === 'function'`。</summary>
        bool CanRemoveAttribute(object el);

        /// <summary>`el.removeAttribute(name)`。</summary>
        void RemoveAttribute(object el, string name);

        /// <summary>`el.rel = value` / `el.href = value` 这类属性赋值。</summary>
        void SetProperty(object el, string name, object value);

        /// <summary>`el.textContent = value`。</summary>
        void SetText(object el, string text);

        /// <summary>`el.style[name] = value`（宿主没有 style 时应当先建一个，与 JS 的 `if (!host.style) host.style = {}` 同义）。</summary>
        void SetStyle(object el, string name, string value);

        /// <summary>`el.remove()`（宿主没有这个方法时不应被调用，见 <see cref="CanRemove"/>）。</summary>
        void Remove(object el);
    }
}
