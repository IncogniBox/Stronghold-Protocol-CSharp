// Stronghold.Sim / Render/FxLimits.cs
//
// 逐行移植自 public/js/render/fx/limits.js：多个特效模块共用的小常量与缓动。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class FxLimits
    {
        /// <summary>粒子数上限（画质档）。</summary>
        public static readonly Dictionary<string, double> MAX_PARTICLES = new Dictionary<string, double>
        {
            ["high"] = 1400, ["medium"] = 800, ["low"] = 360,
        };

        /// <summary>技能金色。</summary>
        public const double SKILL_GOLD = 0xffd45a;

        /// <summary>共用的空选项对象（对应原工程的 Object.freeze({})）。</summary>
        public static readonly Dictionary<string, object> NO_OPTS = new Dictionary<string, object>();

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        public static double EaseOut(double t) => 1 - (1 - t) * (1 - t);
    }
}
