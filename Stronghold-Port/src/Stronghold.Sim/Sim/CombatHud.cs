// Stronghold.Sim / CombatHud.cs
//
// 逐行移植自 public/js/ui/combatHud.js 的纯助手：队友进度行、客户端 HUD 的层（联防 / 最终攻势）下标与翻页、
// 以及「等待队友 / 观战 / 观察某人」几块提示的显示条件。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class CombatHud
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>
        /// 队友进度行：打完显示 ✓（`done`）；没打完是 `resolved ?? killed` / `total`，任一缺失就是 `•••`。
        /// 返回 `{done, text}`（done 时 text 为 null，对应不画数字）。
        /// </summary>
        public static Dictionary<string, object> ProgressLine(object p)
        {
            if (Truthy(Get(p, "done"))) return M("done", true, "text", null);
            object x = Get(p, "resolved");
            if (x == null) x = Get(p, "killed");
            object total = Get(p, "total");
            string text = x != null && total != null
                ? DataUtils.JsString(x) + "/" + DataUtils.JsString(total)
                : "•••";
            return M("done", false, "text", text);
        }

        /// <summary>当前层下标：找不到（或默认 ALL）时 0。</summary>
        public static double LayerIndex(object layers, object layer)
        {
            var list = layers as List<object>;
            object want = Truthy(layer) ? layer : "ALL";
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (Equals(Get(list[i], "key"), want)) return i;
                }
            }
            return 0;
        }

        /// <summary>
        /// 层翻页（‹ ›）：没有层 / 没有回调不动；夹在两端，结果与当前相同也不动。
        /// 返回 `{changed, key}`。
        /// </summary>
        public static Dictionary<string, object> LayerStep(object layers, double idx, double d, bool hasCallback)
        {
            var list = layers as List<object>;
            if (list == null || list.Count == 0 || !hasCallback) return M("changed", false, "key", null);
            double n = Math.Min(list.Count - 1, Math.Max(0, idx + d));
            if (n == idx) return M("changed", false, "key", null);
            return M("changed", true, "key", Get(list[(int)n], "key"));
        }

        /// <summary>客户端 HUD 几块提示的显示条件（观察某人时把「等待 / 观战」让出去）。</summary>
        public static Dictionary<string, object> ClientFlags(bool myDone, bool observing, bool spectating, int layerCount)
            => M(
                "waiting", myDone && !observing,
                "spectatorNote", spectating && !observing,
                "observingPill", observing && layerCount == 0,
                "halves", layerCount > 0);
    }
}
