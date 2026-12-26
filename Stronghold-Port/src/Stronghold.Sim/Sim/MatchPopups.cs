// Stronghold.Sim / MatchPopups.cs
//
// 逐行移植自 public/js/ui/matchPopups.js 的纯判定：回合停留时长、回合数字（两位）、距离最终攻势还有几回合、
// 该阶段要不要出画板（只有联防出）。画板本体与 blob 图缓存留在宿主。（0.4 删掉了作战结束画板的时长。）
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class MatchPopups
    {
        /// <summary>回合画板停留多久再折起。</summary>
        public const double ROUND_POPUP_MS = 1700;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>回合数字按两位显示（第一回合之前是 00，超过 99 取模）。</summary>
        public static string RoundDigits(object n)
        {
            double v = TestDock.JsNumber(n);
            v = double.IsNaN(v) ? 0 : Math.Truncate(v);
            v = Math.Max(0, v) % 100;
            return ((long)v).ToString("00");
        }

        /// <summary>距离最终攻势还有 1–3 回合时给这个数，否则 null（隐秘核心没有红条）。</summary>
        public static double? RoundsToBoss(Dictionary<string, object> pub)
        {
            double r = Math.Truncate(TestDock.JsNumber(Get(pub, "round")));
            double b = Math.Truncate(TestDock.JsNumber(Get(pub, "bossRound")));
            bool fin = !double.IsNaN(r) && !double.IsInfinity(r) && !double.IsNaN(b) && !double.IsInfinity(b);
            if (!fin || r <= 0) return null;
            double left = b - r;
            return left >= 1 && left <= 3 ? left : (double?)null;
        }

        /// <summary>该阶段出的画板；只有 UNITE（联防）出，其余留在横幅。</summary>
        public static Dictionary<string, object> PhasePopupOf(string phase, Dictionary<string, object> banner)
        {
            if (banner == null) return null;
            if (phase == "UNITE")
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tone"] = "orange", ["faces"] = true, ["chev"] = true, ["duration"] = 2600d,
                    ["title"] = Get(banner, "title"),
                    ["sub"] = TruthyOrNull(Get(banner, "sub")),
                };
            return null;
        }

        static object TruthyOrNull(object v) => Json.Truthy(v) ? v : null;
    }
}
