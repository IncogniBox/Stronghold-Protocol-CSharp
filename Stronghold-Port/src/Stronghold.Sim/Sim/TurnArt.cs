// Stronghold.Sim / TurnArt.cs
//
// 逐行移植自 ui/turnBanner.js 与 ui/turnPopup.js 的常量与美术就绪门：
// 横幅/圆盘各播多久、要哪些官方贴图，以及「轮到你选」五张贴图全部加载完成后才允许显示。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class TurnArt
    {
        /// <summary>「请选择策略」横幅的时长（动画长度）。</summary>
        public const double TURN_BANNER_MS = 1700;
        /// <summary>「轮到你选」圆盘的时长。</summary>
        public const double TURN_POPUP_MS = 1200;

        /// <summary>横幅用到的官方贴图（settle/common_logo、battleReady/*、roundStartDialog/*）。</summary>
        public static readonly string[] BANNER_KEYS =
        {
            "battleReady/bg_terrain", "battleReady/rhodes_outline", "settle/common_logo",
            "battleReady/bg_ring", "roundStartDialog/round_emoji_head",
        };

        /// <summary>圆盘用到的官方贴图（effectChoose/*）。</summary>
        public static readonly string[] POPUP_KEYS =
        {
            "effectChoose/bg_circle", "effectChoose/square_1", "effectChoose/square_2",
            "effectChoose/plus", "effectChoose/bottom",
        };

        /// <summary>
        /// `turnArt` 的三态门：null（还没取过）/ false（缺图或还在加载）/ true（全部到齐）。
        /// 与源码一致：只有第一次 `Begin` 有效；缺任何一张 URL 就停在 false；任一张加载失败置为 −1（永不就绪）。
        /// </summary>
        public sealed class Gate
        {
            /// <summary>true = 全部到齐；false = 缺图 / 加载中 / 失败。</summary>
            public bool? State { get; private set; }
            /// <summary>还没加载完的张数；失败后是 −1。</summary>
            public double Left { get; private set; }

            /// <summary>`preloadTurnPopupArt()`：所有 URL 都在时开始加载；返回是否真的发起了加载。</summary>
            public bool Begin(bool allUrlsPresent, int count)
            {
                if (State != null) return false;
                State = false;
                if (!allUrlsPresent) return false;
                Left = count;
                return true;
            }

            /// <summary>一张贴图加载完成。</summary>
            public void OnLoad()
            {
                Left -= 1;
                if (Left == 0) State = true;
            }

            /// <summary>一张贴图加载失败（源码把剩余数置为 −1，之后永不就绪）。</summary>
            public void OnError() => Left = -1;
        }
    }
}
