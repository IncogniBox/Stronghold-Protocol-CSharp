// Stronghold.Sim / PluginPanel.cs
//
// 逐行移植自 public/js/ui/pluginPanel.js 的纯逻辑：主机切换插件时要发的 id 列表（去掉自动装上与已下架的），
// 以及房间插件集合的一条告警文案。插件名 / 类别 / 版本由宿主注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PluginPanel
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static string T(Func<object, object, string> t, object id, object prms = null) => (t ?? I18n.T)(id, prms);

        /// <summary>`String(v || '')`。</summary>
        static string JsStrOrEmpty(object v) => Truthy(v) ? DataUtils.JsString(v) : "";

        /// <summary>
        /// room.setPlugins 要带的 id：主机选的（去掉自动装上的一项），`offered` 非空时只留目录里还在的；
        /// 打开 `on` 时把 `id` 追加到末尾。`offered` 为 null（目录未载入）时原样保留。
        /// </summary>
        public static List<object> NextChoice(List<object> chosen, object id, bool on, HashSet<object> offered = null)
        {
            var outp = new List<object>();
            foreach (var x in chosen ?? new List<object>())
                if (!Equals(x, id) && (offered == null || offered.Contains(x)))
                    outp.Add(x);
            if (on) outp.Add(id);
            return outp;
        }

        /// <summary>房间插件集合的一条告警（override / app），其他代码原样返回。</summary>
        public static object WarningText(Dictionary<string, object> w, Func<object, string> nameOf,
            Func<object, string> classOf, Func<object, object, string> t, string appVersion)
        {
            object code = Get(w, "code");
            var prms = Get(w, "params") as Dictionary<string, object>;
            if (Equals(code, "override") && Get(prms, "plugins") is List<object> list)
            {
                object a = list.Count > 0 ? list[0] : null;
                object b = list.Count > 1 ? list[1] : null;
                return T(t, "「{a}」和「{b}」都改了 {path}（后者生效）", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["a"] = nameOf?.Invoke(a), ["b"] = nameOf?.Invoke(b), ["path"] = JsStrOrEmpty(Get(prms, "path")),
                });
            }
            if (Equals(code, "app"))
            {
                object pid = Get(prms, "id");
                var d = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = nameOf?.Invoke(pid), ["app"] = JsStrOrEmpty(Get(prms, "app")), ["version"] = appVersion,
                };
                if (classOf != null && Equals(classOf(pid), "content"))
                    return T(t, "「{name}」适配 {app}，本服务器是 {version}（服主允许使用）", d);
                return T(t, "「{name}」适配 {app}，本服务器是 {version}（外观插件，仍可使用）", d);
            }
            return code;
        }
    }
}
