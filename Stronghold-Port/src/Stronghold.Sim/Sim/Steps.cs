// Stronghold.Sim / Steps.cs
//
// 逐行移植自原工程 shared/plugins/steps.js：插件可控制的扣减循环的最小步长与每 tick 迭代上限。
// 共享代码不引用服务端；STEP_TICK 是 1/30，与 server/sim/constants.js 的 TICK 相同。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Steps
    {
        /// <summary>一个模拟 tick，按游戏秒。与 TICK 相等（由回归测试锁定）。</summary>
        public const double STEP_TICK = 1.0 / 30.0;
        /// <summary>一次调用里每 tick 的扣减循环最多跑几次。与 battle.every 同一预算。</summary>
        public const double STEP_PER_TICK = 8;

        /// <summary>用作区间、周期或每步代价的黑板键（limits.js 的 isStepKey，本模块再导出）。</summary>
        public static bool IsStepKey(object key) => PluginLimits.IsStepKey(key);

        static bool IsJsWs(char c)
            => c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f' || c == '\v'
               || c == '\u00a0' || c == '\u1680' || (c >= '\u2000' && c <= '\u200a')
               || c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length - 1;
            while (a <= b && IsJsWs(s[a])) a++;
            while (b >= a && IsJsWs(s[b])) b--;
            return s.Substring(a, b - a + 1);
        }

        /// <summary>JS 的 Number()（关系与算术需要的那部分）。</summary>
        static double ToNumber(object v)
        {
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            if (v is string s) return StringToNumber(s);
            if (v is List<object> l)
            {
                if (l.Count == 0) return 0;
                if (l.Count == 1) return ToNumber(l[0]);
                return double.NaN;
            }
            return double.NaN;
        }

        static double StringToNumber(string raw)
        {
            var s = JsTrim(raw);
            if (s.Length == 0) return 0;
            if (s == "Infinity" || s == "+Infinity") return double.PositiveInfinity;
            if (s == "-Infinity") return double.NegativeInfinity;
            if (s.Length > 2 && s[0] == '0' && (s[1] == 'x' || s[1] == 'X'))
                return ParseBase(s.Substring(2), 16);
            if (s.Length > 2 && s[0] == '0' && (s[1] == 'b' || s[1] == 'B'))
                return ParseBase(s.Substring(2), 2);
            if (s.Length > 2 && s[0] == '0' && (s[1] == 'o' || s[1] == 'O'))
                return ParseBase(s.Substring(2), 8);
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : double.NaN;
        }

        static double ParseBase(string digits, int radix)
        {
            try { return Convert.ToInt64(digits, radix); }
            catch (FormatException) { return double.NaN; }
            catch (OverflowException) { return double.NaN; }
        }

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>
        /// 扣减循环的步长。非正值原样返回（0 间隔仍表示「关闭」）。大于等于该键官方最小正值的正值原样返回，
        /// 即使短于一个 tick（官方 interval 0.03、atk_interval 0.025）。更小的抬到 max(一个 tick, 官方最小值/10)。
        /// 官方最小值未安装时，只抬低于十分之一 tick 的步长，冷缓存不会移动官方的 0.03。
        /// </summary>
        public static double StepOf(string key, object value, object fallback = null, bool hasFallback = false)
        {
            double n = ToNumber(value);
            if (!Finite(n))
            {
                double fb = hasFallback ? ToNumber(fallback) : double.NaN;
                return Finite(fb) ? fb : STEP_TICK;
            }
            if (!(n > 0)) return n;
            double officialMin = OfficialBounds.PositiveMin(key);
            if (officialMin > 0 && n + 1e-12 >= officialMin) return n;
            // [ASSUMED] 缺表时不能把官方的亚 tick 间隔（0.03、0.025）抬到一个 tick。
            if (!(officialMin > 0)) return n < STEP_TICK / 10 ? STEP_TICK : n;
            double minStep = Math.Max(STEP_TICK, officialMin / 10);
            return n < minStep ? minStep : n;
        }

        /// <summary>不是一个 tick 累积起来的爆发（技能结束追帧、一次花费）的迭代上限。</summary>
        public static double BurstLimit(object officialIterations)
        {
            double m = ToNumber(officialIterations);
            if (!Finite(m) || m < 0) return Limits.PLUGIN_BOUND_FLOOR;
            return Math.Max(Limits.PLUGIN_BOUND_FACTOR * m, Limits.PLUGIN_BOUND_FLOOR);
        }
    }
}
