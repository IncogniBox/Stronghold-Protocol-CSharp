// Stronghold.Sim / CombatMetricsLayout.cs
//
// 逐行移植自 public/js/ui/combatMetricsLayout.js：作战统计面板的角落停靠 / 视口内浮动判定。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class CombatMetricsLayout
    {
        public static Dictionary<string, object> Layout(double cornerTop, double cornerBottom, double viewportHeight,
            double viewportTop = 0, double rem = 40, double safeTop = 0, double safeBottom = 0)
        {
            double gap = Math.Max(0.1 * rem, 8);
            double viewportSpace = Math.Max(0, viewportHeight - safeTop - safeBottom - 12);
            double availableHeight = Math.Max(0, Math.Min(viewportSpace, cornerTop - viewportTop - safeTop - gap));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["availableHeight"] = availableHeight,
                ["viewportSpace"] = viewportSpace,
                ["viewportPanelTop"] = viewportTop + safeTop + 6,
                ["viewportDocked"] = availableHeight < 128
                    || cornerBottom > viewportTop + viewportHeight - safeBottom
                    || cornerTop < viewportTop + safeTop + gap,
            };
        }
    }
}
