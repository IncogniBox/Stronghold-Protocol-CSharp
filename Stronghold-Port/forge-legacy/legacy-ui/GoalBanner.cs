// Stronghold.Sim / GoalBanner.cs
//
// 逐行移植自 public/js/ui/goalBanner.js 的纯判定 `goalOf`（与 GOAL_MS）：本局有最终强袭
//（`bossRound` 是有限数且 > 0）才显示「消灭敌方领袖！」，否则没有可显示的目标。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class GoalBanner
    {
        /// <summary>横幅停留时长（淡出由 css 动画负责）。</summary>
        public const double GOAL_MS = 2300;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>本局的目标行；没有最终强袭时 null。</summary>
        public static string GoalOf(Dictionary<string, object> pub)
        {
            double n = TestDock.JsNumber(Get(pub, "bossRound"));
            return !double.IsNaN(n) && !double.IsInfinity(n) && n > 0 ? I18n.T("消灭敌方领袖！") : null;
        }
    }
}
