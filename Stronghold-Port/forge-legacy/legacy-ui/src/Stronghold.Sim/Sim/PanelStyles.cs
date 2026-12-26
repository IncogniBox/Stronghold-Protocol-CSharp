// Stronghold.Sim / PanelStyles.cs
//
// 逐行移植自 public/js/ui/extensions.js 的样式注入与撤回：
//   * `injectStyles(rec)` —— 面板自带的样式表按声明顺序做成 `<link>` 追加到 `<head>` 末尾（排在引擎样式之后）；
//     没有可注入的宿主 / 造不出元素都点名拒绝**整个面板**（不允许「挂了但没样式」）；
//   * `injectStylesOnce(rec)` —— 样式按**面板**注入一次（可重复宿主挂 N 份，样式只该出现一份）；
//   * `installScreenBaseStyle()` —— 整屏激活时那条「藏掉原生屏」的基线样式；
//   * `removeStyleList(els)` —— `dispose` 时按元素撤回，并从全局列表里摘掉。
// DOM 通过 IPanelDom 注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelStyles
    {
        /// <summary>整屏激活时藏掉原生屏的基线样式（逐字来自 `installScreenBaseStyle`）。</summary>
        public const string SCREEN_BASE_STYLE =
            "html[data-mod-screen-active=\"true\"] .app-root > .screen:not(.crash) { display: none !important; }";

        static void Refuse(List<object> rejected, string code, string detail)
        {
            rejected?.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["detail"] = detail });
        }

        static string StrOf(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is string s ? s : "";

        /// <summary>
        /// 注入一个面板自带的样式表。返回是否全部注入；`styleEls` 按注入顺序收元素（`dispose` 用）。
        /// </summary>
        public static bool InjectStyles(IPanelDom dom, string recKey, List<object> styles, object styleHost,
            List<object> styleEls, List<object> rejected)
        {
            if (styles == null || styles.Count == 0) return true;
            if (styleHost == null || dom == null || !dom.CanAppend(styleHost))
            {
                Refuse(rejected, "CLIENT_PANEL_NO_STYLE_HOST",
                    "panel \"" + recKey + "\" declares " + styles.Count + " stylesheet(s) but this page has no <head> to inject them into");
                return false;
            }
            foreach (var raw in styles)
            {
                var style = raw as Dictionary<string, object>;
                string url = StrOf(style, "url");
                string path = StrOf(style, "path");
                object el = dom.CreateElement("link");
                if (el == null)
                {
                    Refuse(rejected, "CLIENT_PANEL_STYLE_FAILED",
                        "panel \"" + recKey + "\": could not create the element for stylesheet " + url);
                    return false;
                }
                dom.SetProperty(el, "rel", "stylesheet");
                dom.SetProperty(el, "href", url);
                dom.SetAttribute(el, "data-mod-style", recKey + ":" + path);
                dom.AppendChild(styleHost, el);
                styleEls?.Add(el);
            }
            return true;
        }

        /// <summary>样式表按**面板**注入一次：同一个面板的多个宿主共用一份注入。</summary>
        public static bool InjectStylesOnce(IPanelDom dom, string recKey, List<object> styles, object styleHost,
            HashSet<string> styled, List<object> styleEls, List<object> rejected)
        {
            if (styled != null && styled.Contains(recKey)) return true;
            if (!InjectStyles(dom, recKey, styles, styleHost, styleEls, rejected)) return false;
            styled?.Add(recKey);
            return true;
        }

        /// <summary>
        /// 整屏的基线样式：已经装过就复用；没有 `<head>` / 造不出元素都只返回 null（调用方点名
        /// `CLIENT_SCREEN_STYLE_HOST`）。
        /// </summary>
        public static object InstallScreenBaseStyle(IPanelDom dom, object styleHost, object current)
        {
            if (current != null) return current;
            if (dom == null || styleHost == null || !dom.CanAppend(styleHost)) return null;
            object el = dom.CreateElement("style");
            if (el == null) return null;
            dom.SetAttribute(el, "data-mod-screen-compat", "true");
            dom.SetText(el, SCREEN_BASE_STYLE);
            dom.AppendChild(styleHost, el);
            return el;
        }

        /// <summary>把一批样式元素从页面上撤掉，并从全局列表里摘除（`dispose` / 整屏卸载）。</summary>
        public static void RemoveStyleList(IPanelDom dom, List<object> els, List<object> styleEls)
        {
            if (els == null) return;
            foreach (var el in els)
            {
                if (el != null && dom != null && dom.CanRemove(el))
                {
                    try { dom.Remove(el); } catch { /* best effort */ }
                }
                int at = styleEls != null ? styleEls.IndexOf(el) : -1;
                if (at >= 0) styleEls.RemoveAt(at);
            }
        }
    }
}
