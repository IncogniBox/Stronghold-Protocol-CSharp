// Stronghold.Sim / ProtocolBoot.cs
//
// 逐行移植自 public/js/ui/protocolBoot.js 的纯逻辑：退场时长与「协议启动！」里每名玩家的落位 / 连线端点。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ProtocolBoot
    {
        /// <summary>退场淡出时长（毫秒）。</summary>
        public const double BOOT_LEAVE_MS = 350;

        /// <summary>开战前要预载的官方美术（含「请选择策略」横幅那几张）。</summary>
        public static readonly List<string> BOOT_ART = new List<string>
        {
            "battleReady/rhodes", "battleReady/bg_terrain", "battleReady/bg_mountain1",
            "battleReady/bg_mountain2", "battleReady/bg_ring", "settle/common_logo",
            "battleReady/rhodes_outline", "roundStartDialog/round_emoji_head",
        };

        /// <summary>开战前美术的门。</summary>
        public static readonly ArtPreloadGate BootGate = new ArtPreloadGate();

        /// <summary>`bootArtReady`。</summary>
        public static bool BootArtReady => BootGate.Ready;

        /// <summary>`preloadBootArt`：没有 Image / 已取过时什么都不做；URL 缺席定「未就绪」。</summary>
        public static bool PreloadBootArt(IList<string> urls, bool hasImage = true)
            => BootGate.Preload(urls, hasImage);

        /// <summary>1 人居中，2–6 人左右两列交错；人数 5–6 时整列上移 83。</summary>
        public static List<object> BootLayout(object nRaw)
        {
            double n = nRaw is double d ? d : 0;
            if (n <= 1) return new List<object>
            {
                new Dictionary<string, object>(StringComparer.Ordinal)
                { ["x"] = 703.0, ["y"] = 645.0, ["side"] = "c" },
            };
            double[][] NODES =
            {
                new[] { 939.0, 497.0 }, new[] { 1008.0, 513.0 }, new[] { 905.0, 548.0 },
                new[] { 968.0, 575.0 }, new[] { 930.0, 610.0 }, new[] { 1000.0, 630.0 },
            };
            int count = double.IsNaN(n) ? 0 : (int)Math.Max(0, Math.Floor(Math.Min(n, 6)));
            var outp = new List<object>();
            for (int i = 0; i < count; i++)
            {
                bool right = i % 2 == 1;
                double row = Math.Floor(i / 2.0);
                double y = 414 + row * 166 - (n > 4 ? 83 : 0);
                double x = right ? 1233 : 172;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["x"] = x, ["y"] = y, ["side"] = right ? "r" : "l",
                    ["from"] = new List<object> { right ? x - 10 : x + 525, y + 63 },
                    ["to"] = new List<object> { NODES[i][0], NODES[i][1] },
                });
            }
            return outp;
        }
    }
}
