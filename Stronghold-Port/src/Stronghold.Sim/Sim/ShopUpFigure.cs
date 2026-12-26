// Stronghold.Sim / ShopUpFigure.cs
//
// 逐行移植自 ui/shopUpFigure.js 的画布适配：按 162 px 的盒子宽等比缩放、镜像、把骨架原点放到面板下方。
using System;

namespace Stronghold.Sim
{
    public static class ShopUpFigure
    {
        /// <summary>1280 px 下畫布盒子（面板内侧）的宽。</summary>
        public const double BOX_W = 162;
        /// <summary>骨架原点在盒子里的位置。</summary>
        public const double ORIGIN_X = 123, ORIGIN_Y = 229;
        /// <summary>每个骨架单位多少 px。</summary>
        public const double SCALE = 0.43;

        /// <summary>JS Math.round = floor(x + 0.5)。</summary>
        static double JsRound(double v) => Math.Floor(v + 0.5);

        /// <summary>
        /// `fit()`：画布像素尺寸（CSS 尺寸 × dpr，至少 1）、缩放（镜像的 x 为负）与骨架位置。
        /// </summary>
        public static System.Collections.Generic.Dictionary<string, object> Fit(double width, double height, double dpr)
        {
            double w = Math.Max(1, JsRound(width * dpr));
            double h = Math.Max(1, JsRound(height * dpr));
            double k = w / BOX_W;
            return KitShared.M(
                "w", w, "h", h,
                "scaleX", -SCALE * k, "scaleY", SCALE * k,
                "x", ORIGIN_X * k, "y", ORIGIN_Y * k);
        }
    }
}
