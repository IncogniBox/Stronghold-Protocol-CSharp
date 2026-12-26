// Stronghold.Sim / PanelMountPlan.cs
//
// 逐行移植自 public/js/ui/extensions.js 的挂载计划纯层：
//   * `hostTargets(rec)` —— 一个面板这次挂进哪些容器（已渲染的组件槽 / 引擎按需创建的四个浮层 / 可重复宿主的全部）；
//   * `mountKeyOf(rec, key)` —— 只有可重复宿主才把容器自己的键算进挂载身份；
//   * `syncActiveScreen` 的选屏与换屏判定（`desired` 取第一个路由匹配且没被拒绝的整屏）。
// 宿主元素是不透明的，`appendChild` 能力以委托注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelMountPlan
    {
        static bool IsUndefined(object v) => ReferenceEquals(v, JsJson.Undefined);

        /// <summary>
        /// 这次要挂的容器：已渲染出来的槽位（可重复宿主返回全部）优先；一个都没有时，只有四个「引擎按需创建」的
        /// 浮层才让宿主自己造一个；别的槽位返回空（凭空虚造的位置比没挂上更难查）。
        /// </summary>
        public static List<object> HostTargets(Dictionary<string, object> rec, Func<string, List<object>> slotHosts,
            Func<string, object> slotHost, Func<object, bool> canAppend, Func<object, string> hostKeyOf)
        {
            string slot = rec != null && rec.TryGetValue("slot", out var s) && s is string ss ? ss : null;
            var found = slotHosts != null && slot != null ? slotHosts(slot) : null;
            var usable = new List<object>();
            if (found != null)
                foreach (var el in found)
                    if (el != null && canAppend != null && canAppend(el)) usable.Add(el);
            var targets = new List<object>();
            if (usable.Count > 0)
            {
                foreach (var el in usable)
                {
                    targets.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["el"] = el,
                        ["key"] = hostKeyOf != null ? hostKeyOf(el) : null,
                    });
                }
                return targets;
            }
            if (slot == null || !UiPanelDecls.MOD_PANEL_CREATED.Contains(slot)) return targets;
            var created = slotHost != null ? slotHost(slot) : null;
            if (created != null && canAppend != null && canAppend(created))
                targets.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["el"] = created, ["key"] = null });
            return targets;
        }

        /// <summary>可重复宿主按 `&lt;面板&gt;#&lt;宿主键&gt;` 区分；别的槽位一个面板只挂一份。</summary>
        public static string MountKeyOf(Dictionary<string, object> rec, object key)
        {
            string slot = rec != null && rec.TryGetValue("slot", out var s) && s is string ss ? ss : null;
            string recKey = rec != null && rec.TryGetValue("key", out var k) && k is string ks ? ks : null;
            if (slot == null || !UiPanelDecls.MOD_PANEL_REPEATABLE.Contains(slot)) return recKey;
            if (key == null || IsUndefined(key)) return recKey;
            return recKey + "#" + DataUtils.JsString(key);
        }

        /// <summary>当前路由下该显示哪一块整屏：第一个路由匹配且没被拒绝的声明，没有就是 null。</summary>
        public static Dictionary<string, object> DesiredScreen(List<object> screens, string route, HashSet<string> blockedPanels)
        {
            if (screens == null) return null;
            foreach (var raw in screens)
            {
                var rec = raw as Dictionary<string, object>;
                if (rec == null) continue;
                if (!(rec.TryGetValue("screenRoute", out var r) && r is string rs && rs == route)) continue;
                if (rec.TryGetValue("key", out var k) && k is string key && blockedPanels != null && blockedPanels.Contains(key)) continue;
                return rec;
            }
            return null;
        }

        /// <summary>
        /// 当前那块整屏要不要先拆掉再装：没有目标屏、键 / URL / 路由任何一个变了。
        /// </summary>
        public static bool ScreenNeedsRemount(Dictionary<string, object> active, Dictionary<string, object> desired, string route)
        {
            if (active == null) return false;
            if (desired == null) return true;
            var activeRec = active.TryGetValue("rec", out var r) ? r as Dictionary<string, object> : null;
            if (activeRec == null) return true;
            object activeKey = activeRec.TryGetValue("key", out var ak) ? ak : JsJson.Undefined;
            object desiredKey = desired.TryGetValue("key", out var dk) ? dk : JsJson.Undefined;
            if (!StrictEquals(activeKey, desiredKey)) return true;
            object activeUrl = activeRec.TryGetValue("url", out var au) ? au : JsJson.Undefined;
            object desiredUrl = desired.TryGetValue("url", out var du) ? du : JsJson.Undefined;
            if (!StrictEquals(activeUrl, desiredUrl)) return true;
            object activeRoute = activeRec.TryGetValue("screenRoute", out var ar) ? ar : JsJson.Undefined;
            return !StrictEquals(activeRoute, route);
        }

        static bool StrictEquals(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (IsUndefined(a) || IsUndefined(b)) return ReferenceEquals(a, b);
            if (a is string sa) return b is string sb && sa == sb;
            if (a is double da) return b is double db && da == db;
            if (a is bool ba) return b is bool bb && ba == bb;
            return ReferenceEquals(a, b);
        }
    }
}
