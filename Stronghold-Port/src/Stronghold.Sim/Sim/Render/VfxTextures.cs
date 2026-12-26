// Stronghold.Sim / Sim/Render/VfxTextures.cs
//
// 逐行移植自 public/js/render/textures.js 的纯数据：图集单元/材质顺序、状态图标键、元素环配色、
// HUD 圆盘比例、环帧索引与重部署标签样式。画布绘制（材质 recipe / 图标 path）留在渲染层。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class VfxTextures
    {
        public const int CELL = 256;
        public const int GUTTER = 8;
        public const int ATLAS_W = 2048, ATLAS_H = 2048;
        public const int PROC_UNIT = 112;

        /// <summary>图集材质顺序（格索引 = 位置；最多 64 格）。</summary>
        public static readonly string[] MATERIALS =
        {
            "road", "road2", "road3", "roadN", "roadN2", "floor", "floor2", "preview", "wall", "wallSide",
            "forbid", "forbid2", "forbidSide", "sep", "sepSide", "fence", "fenceSide", "start", "end", "telin",
            "telout", "hand", "temp", "benchSide", "benchSideTemp", "mire", "smog", "deepsea", "infection",
            "infection2", "cliff", "blank", "lowSide", "margin",
            "wallL", "wallM", "wallR", "wallB", "wallVM", "wallT",
            "crateSide", "crateTop", "blowerTop", "sealed", "turretTop", "platformTop", "penGlass", "duelGrass",
        };

        public static readonly string[] STATUS_KEYS =
        {
            "stun", "freeze", "cold", "stealth", "shield", "fragile", "sleep", "invuln", "silence", "slow",
            "bind", "fear", "weaken", "levitate", "taunt", "burn", "neural", "necrosis", "blocked", "skill",
            "doll", "healFree", "refraction",
        };

        public const int RING_STEPS = 48;

        /// <summary>元素圆盘配色（官方图标）；tint = 元素亮色。</summary>
        public static readonly Dictionary<string, object> ELEMENT_RING = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["neural"] = D("disc", "#13806c", "glyph", "#bfe6df", "tint", (double)0x1fae93),
            ["erosion"] = D("disc", "#2d5d86", "glyph", "#cfdcea", "tint", (double)0x4a8cc4),
            ["burn"] = D("disc", "#8f3512", "glyph", "#f0cdbd", "tint", (double)0xe0632c),
            ["apoptosis"] = D("disc", "#363338", "glyph", "#bdb8c2", "tint", (double)0x9c8fb0),
            ["necrosis"] = D("disc", "#363338", "glyph", "#bdb8c2", "tint", (double)0x9c8fb0),
        };

        public static readonly string[] RING_KEYS = { "neural", "erosion", "burn", "apoptosis", "necrosis" };

        /// <summary>元素圆盘直径占图集单元的比例。</summary>
        public const double HUD_DISC = (2 * 21.5) / 64;

        /// <summary>重部署环标签样式（秒数 / "DP" / "!"）；fill 每个标签单独设。</summary>
        public static readonly Dictionary<string, object> DOWN_LABEL_STYLE = D(
            "fontFamily", "Bender, Oxanium, \"Noto Sans SC\", sans-serif", "fontSize", 32.0, "fontWeight", "700",
            "fill", "#ffffff", "stroke", "#0b0f0e", "strokeThickness", 6.0);

        /// <summary>进度 0..1 对应的环帧索引（四舍五入到最近帧；非零进度永不显示空环）。</summary>
        public static int RingArcIndex(double frac)
        {
            double f = frac > 1 ? 1 : frac > 0 ? frac : 0;
            int k = (int)JsRound(f * RING_STEPS);
            if (k == 0 && f > 0) k = 1;
            return k;
        }

        static double JsRound(double x)
        {
            var r = Math.Floor(x + 0.5);
            return r == 0 && x < 0 ? -0.0 : r;
        }

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
    }
}
