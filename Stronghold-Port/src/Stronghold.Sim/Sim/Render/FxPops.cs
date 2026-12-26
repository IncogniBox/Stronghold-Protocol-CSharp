// Stronghold.Sim / Render/FxPops.cs
//
// 逐行移植自 public/js/render/fx/arrivals.js 的**屏幕弹出**：羁绊层数 / 赏金金币的 pop（横向错位、上浮 40px、
// 出生放大 / 尾段淡出、最多 12 个）。deploy/promote/death/crate 只有粒子，不在此列。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一个屏幕弹出（pops 表项，去掉 PIXI 容器）。</summary>
    public sealed class PopRec
    {
        public string label;
        public double tint;
        /// <summary>图标（`fx.pop(icon, …)` 的 texture）：羁绊是 `assets.bonds[bondId]` 的 URL，赏金是 `fx:coin`。</summary>
        public string icon;
        public double t, dur, y0, x, y, alpha = 1, scale = 1;
    }

    public sealed class FxPops
    {
        public const int MAX_POPS = 12;
        public const double POP_DUR = 1.4;

        public readonly List<PopRec> Pops = new List<PopRec>();

        /// <summary>弹出一个屏幕标签：第 i 个横排位置（宽度/2 + (i%5−2)·70），从场地顶部升起。</summary>
        public PopRec Pop(string label, double tint, int i, double screenWidth, double screenHeight,
            double? fieldTop = null, string icon = null)
        {
            double top = fieldTop ?? screenHeight * 0.2;
            double x = screenWidth / 2 + (i % 5 - 2) * 70;
            var p = new PopRec { label = label, tint = tint, icon = icon, t = 0, dur = POP_DUR, y0 = top, x = x, y = top };
            Pops.Add(p);
            if (Pops.Count > MAX_POPS) Pops.RemoveAt(0);
            return p;
        }

        /// <summary>推进弹出：40px 上浮（easeOut）、出生 15% 淡入/放大、最后 30% 淡出。</summary>
        public void UpdatePops(double dt)
        {
            for (int i = Pops.Count - 1; i >= 0; i--)
            {
                var p = Pops[i];
                p.t += dt;
                if (p.t >= p.dur) { Pops.RemoveAt(i); continue; }
                double k = p.t / p.dur;
                p.y = p.y0 - 40 * FxLimits.EaseOut(k);
                p.alpha = k < 0.15 ? k / 0.15 : k > 0.7 ? 1 - (k - 0.7) / 0.3 : 1;
                p.scale = k < 0.15 ? 0.6 + (k / 0.15) * 0.5 : 1.1 - Math.Min(0.1, (k - 0.15));
            }
        }
    }
}
