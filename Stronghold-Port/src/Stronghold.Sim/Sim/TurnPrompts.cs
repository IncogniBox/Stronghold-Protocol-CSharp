// Stronghold.Sim / TurnPrompts.cs
//
// 逐行移植自 public/js/ui/turnBanner.js 与 ui/turnPopup.js 的纯逻辑：两条回合提示的时长、
// 回合弹窗要预载的美术清单，以及「美术到齐才算就绪」的状态门（preloadTurnPopupArt / turnPopupArtReady）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class TurnPrompts
    {
        /// <summary>「请选择策略」横幅停留时长（动画长度）。</summary>
        public const double TURN_BANNER_MS = 1700;

        /// <summary>「轮到你选」圆盘停留时长（动画长度）。</summary>
        public const double TURN_POPUP_MS = 1200;

        /// <summary>回合弹窗预载的官方美术（effectChoose/*）。</summary>
        public static readonly List<string> TURN_POPUP_ART = new List<string>
        {
            "effectChoose/bg_circle", "effectChoose/square_1", "effectChoose/square_2",
            "effectChoose/plus", "effectChoose/bottom",
        };
    }

    /// <summary>
    /// `turnArt` 的三态：未取过（null）/ 取过但不齐或仍在载入（false）/ 全部到齐（true）。
    /// 宿主负责真正加载图片：<see cref="ArtPreloadGate.Preload"/> 之后每张图成功调 Loaded、失败调 Failed。
    /// </summary>
    public sealed class TurnPopupArtGate : ArtPreloadGate
    {
    }
}
