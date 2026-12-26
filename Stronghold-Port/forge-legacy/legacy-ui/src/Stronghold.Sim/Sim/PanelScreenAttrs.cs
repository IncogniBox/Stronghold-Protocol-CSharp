// Stronghold.Sim / PanelScreenAttrs.cs
//
// 逐行移植自 public/js/ui/extensions.js 的整屏根元素属性：`syncActiveScreen` 成功挂上后打的两个标记
// （`data-mod-screen-active` / `data-mod-screen-route`）、卸载时的「这一格还是我的吗」判定，以及按名字恢复原值
// （原本没有这个属性 → `removeAttribute`，宿主没有就写空串）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelScreenAttrs
    {
        public const string ATTR_ACTIVE = "data-mod-screen-active";
        public const string ATTR_ROUTE = "data-mod-screen-route";

        static bool IsUndefined(object v) => ReferenceEquals(v, JsJson.Undefined);

        /// <summary>挂载成功后把根元素标成「这一屏由包接管」。</summary>
        public static void MarkActive(IPanelDom dom, object root, string screenRoute)
        {
            if (dom == null || root == null) return;
            dom.SetAttribute(root, ATTR_ACTIVE, "true");
            dom.SetAttribute(root, ATTR_ROUTE, screenRoute);
        }

        /// <summary>
        /// 卸载时：根元素现在是不是还属于这一屏（active 仍是 `true` 且路由仍是这一条）—— 只有还属于它才恢复属性，
        /// 否则会把后来那一屏的标记一起抹掉。
        /// </summary>
        public static bool StillOwns(IPanelDom dom, object root, string screenRoute)
        {
            if (dom == null || root == null || !dom.CanSetAttribute(root)) return false;
            return dom.GetAttribute(root, ATTR_ACTIVE) == "true" && dom.GetAttribute(root, ATTR_ROUTE) == screenRoute;
        }

        /// <summary>
        /// `restoreRootAttr(root, name, before)`：原值是 null / undefined → 有 `removeAttribute` 就删，没有就写空串；
        /// 否则写回原值。根元素没有 `setAttribute` 时什么都不做。
        /// </summary>
        public static void RestoreRootAttr(IPanelDom dom, object root, string name, object before)
        {
            if (dom == null || root == null || !dom.CanSetAttribute(root)) return;
            if (before == null || IsUndefined(before))
            {
                if (dom.CanRemoveAttribute(root)) dom.RemoveAttribute(root, name);
                else dom.SetAttribute(root, name, "");
                return;
            }
            dom.SetAttribute(root, name, DataUtils.JsString(before));
        }
    }
}
