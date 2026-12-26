// Stronghold.Sim / PluginLimits.cs
//
// 逐行移植自原工程 shared/plugins/limits.js：数据插件的共享数值上限与三个纯函数。
// [ASSUMED] 每个上限都高于所有官方表，且远低于 ±1e9。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class PluginLimits
    {
        /// <summary>一波或一个分支阶段里的刷怪行数。官方波次不超过 28。</summary>
        public const double PLUGIN_SPAWN_ENTRIES = 64;
        /// <summary>一波或分支阶段可以要求的存活敌人数与每行数量。必须等于 MAX_ALIVE_ENEMIES。</summary>
        public const double PLUGIN_SPAWN_TOTAL = 600;
        /// <summary>一个波次动作最多投入的单位数（官方值 1 与 5）。</summary>
        public const double PLUGIN_ACTION_UNITS = 50;
        /// <summary>一个 pick-one offer 最多显示几个槽位（官方 count 3）。</summary>
        public const double PLUGIN_OFFER_SLOTS = 6;
        /// <summary>插件可以要求宿主打开的最长交互窗口（秒），以及一个插件最多声明多少个。</summary>
        public const double PLUGIN_OFFERS_MAX_WINDOW_SEC = 300;
        public const double PLUGIN_OFFERS_PER_PLUGIN = 32;
        /// <summary>敌人黑板 `times` / 以 `times` 结尾的键。</summary>
        public const double PLUGIN_TIMES_MAX = 100;
        /// <summary>按数量发放的卡。</summary>
        public const double PLUGIN_GAIN_COUNT_MAX = 32;
        public static readonly List<object> PLUGIN_GAIN_COUNT_KEYS = new List<object>
        {
            "global_special_choice_gain_equip",
            "single_special_choice_gain_bond_chess",
        };
        /// <summary>其余数值黑板键与循环字段的系统性上限：max(10 × 官方绝对值, 64)。</summary>
        public const double PLUGIN_BOUND_FACTOR = 10;
        public const double PLUGIN_BOUND_FLOOR = 64;

        static readonly Regex STEP_KEY_A = new Regex("(?:^|[.@])(?:interval|period)\\z", RegexOptions.CultureInvariant);
        static readonly Regex STEP_KEY_COST = new Regex("(?:^|\\.)cost\\z", RegexOptions.CultureInvariant);

        /// <summary>JS 的 Number()（只用于上限计算里出现的值）。</summary>
        static double ToNumber(object v)
        {
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var r) ? r : double.NaN;
            }
            if (v is List<object> l)
            {
                if (l.Count == 0) return 0;
                if (l.Count == 1) return ToNumber(l[0]);
                return double.NaN;
            }
            return double.NaN;
        }

        /// <summary>一个官方绝对值的上限。缺失或负的上限用下限。</summary>
        public static double DataBound(object officialMax)
        {
            double m = ToNumber(officialMax);
            if (double.IsNaN(m) || double.IsInfinity(m) || m < 0) return PLUGIN_BOUND_FLOOR;
            return Math.Max(PLUGIN_BOUND_FACTOR * m, PLUGIN_BOUND_FLOOR);
        }

        /// <summary>有限计数钳到 [0, max]，不取整：2.5 的循环仍然跑三次。非有限值用 fallback。</summary>
        public static double BoundedCount(object value, double max, double fallback)
        {
            double n = ToNumber(value);
            if (double.IsNaN(n) || double.IsInfinity(n)) return fallback;
            return Math.Min(max, Math.Max(0, n));
        }

        /// <summary>用作区间、周期或每步代价的黑板键。</summary>
        public static bool IsStepKey(object key)
        {
            if (!(key is string s)) return false;
            return STEP_KEY_A.IsMatch(s) || STEP_KEY_COST.IsMatch(s) || s == "coin_cnt";
        }
    }
}
