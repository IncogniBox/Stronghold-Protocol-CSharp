// Stronghold.Sim / UiPlugins.cs
//
// 逐行移植自原工程 public/js/ui/uiPlugins.js 的**纯**部分（本浏览器的界面插件开关与「推荐」标记）。
// 原模块把 id 列表存在 store / localStorage；这里把当前列表作为参数传入并返回新列表（判定不变）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class UiPlugins
    {
        public const string UI_PREF = "ui-plugins";
        public const string UI_RECOMMEND_PREF = "ui-recommend";

        /// <summary>shared/plugins/ui.js 的 UI_ERRORS。</summary>
        public static readonly Dictionary<string, object> UI_ERRORS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PLUGIN_SLOT"] = "PLUGIN_SLOT", ["PLUGIN_RATE"] = "PLUGIN_RATE", ["PLUGIN_STORAGE"] = "PLUGIN_STORAGE",
            ["PLUGIN_INTENT"] = "PLUGIN_INTENT", ["PLUGIN_SHAPE"] = "PLUGIN_SHAPE", ["PLUGIN_LIMIT"] = "PLUGIN_LIMIT",
        };

        /// <summary>UI_LIMITS.maxPlugins。</summary>
        public const double MAX_PLUGINS = 8;

        static readonly Regex PLUGIN_ID = new Regex("^[a-z0-9][a-z0-9-]{1,31}$", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static bool IsPluginId(object v) => v is string s && PLUGIN_ID.IsMatch(s);

        static List<string> StrList(object v)
            => v is List<object> l ? l.Where(x => x is string).Select(x => (string)x).ToList() : new List<string>();

        /// <summary>目录里 scope 含 personal 的已加载界面插件。</summary>
        public static List<object> UiPluginEntries(object plugins)
        {
            var outp = new List<object>();
            if (!(plugins is List<object> list)) return outp;
            foreach (var pRaw in list)
            {
                var p = pRaw as Dictionary<string, object>;
                if (p == null || !Equals(Get(p, "class"), "ui") || !Equals(Get(p, "status"), "loaded")) continue;
                if (!(Get(p, "scope") is List<object> scope) || !scope.Contains("personal")) continue;
                if (!IsPluginId(Get(p, "id"))) continue;
                outp.Add(p);
            }
            return outp;
        }

        /// <summary>开关一件界面插件（超过上限拒绝；非法 id 拒绝）。</summary>
        public static Dictionary<string, object> SetUiPlugin(object ids, string id, bool on)
        {
            var cur = StrList(ids);
            if (!IsPluginId(id))
                return M("result", M("error", (string)UI_ERRORS["PLUGIN_SHAPE"]), "ids", StrList(ids).Cast<object>().ToList());
            var next = cur.Where(x => x != id).ToList();
            if (on)
            {
                if (next.Count >= MAX_PLUGINS)
                    return M("result", M("error", (string)UI_ERRORS["PLUGIN_LIMIT"]), "ids", StrList(ids).Cast<object>().ToList());
                next.Add(id);
            }
            next.Sort(StringComparer.Ordinal);
            return M("result", M("ok", true), "ids", next.Cast<object>().ToList());
        }

        /// <summary>标记 / 清除一件插件的「推荐」（仅本浏览器）。</summary>
        public static Dictionary<string, object> ToggleRecommend(object ids, string id, bool on)
        {
            var cur = StrList(ids);
            if (!IsPluginId(id))
                return M("result", M("error", (string)UI_ERRORS["PLUGIN_SHAPE"]), "ids", StrList(ids).Cast<object>().ToList());
            var next = cur.Where(x => x != id).ToList();
            if (on) next.Add(id);
            next.Sort(StringComparer.Ordinal);
            return M("result", M("ok", true), "ids", next.Cast<object>().ToList());
        }

        /// <summary>服务器已经带上的推荐 id（四个可能的位置，按序去重）。</summary>
        public static List<object> ServerRecommend(object room)
        {
            var outp = new List<object>();
            if (!IsObj(room)) return outp;
            var bags = new List<object>
            {
                Get(room, "uiRecommend"),
                Get(Get(room, "content") as Dictionary<string, object>, "uiRecommend"),
                Get(Get(room, "state") as Dictionary<string, object>, "uiRecommend"),
                Get(Get(Get(room, "state") as Dictionary<string, object>, "content") as Dictionary<string, object>, "uiRecommend"),
            };
            foreach (var bag in bags)
            {
                if (!(bag is List<object> list)) continue;
                foreach (var id in list)
                {
                    if (IsPluginId(id) && !outp.Contains(id)) outp.Add(id);
                }
            }
            return outp;
        }

        /// <summary>面板上标「房主推荐」的 id：本地（仅房主）在前，服务器给的在后。</summary>
        public static List<object> VisibleRecommend(object room, bool isHost, object localIds)
        {
            var outp = new List<object>();
            if (isHost)
                foreach (var id in StrList(localIds))
                    if (IsPluginId(id) && !outp.Contains(id)) outp.Add(id);
            foreach (var id in ServerRecommend(room))
                if (!outp.Contains(id)) outp.Add(id);
            return outp;
        }
    }
}

