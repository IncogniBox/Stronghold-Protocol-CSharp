// Stronghold.Sim / Trophies.cs
//
// 逐行移植自 public/js/ui/trophies.js 的纯逻辑：累计奖杯 → 奖杯等级（1..5）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Trophies
    {
        /// <summary>没有官方配置时的内置分档。</summary>
        public static readonly double[] MEDAL_STEPS = { 0, 10, 30, 60, 100 };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>JS 的 Number(v)（null → 0）。</summary>
        static double Num(object v)
        {
            if (v == null) return 0;
            if (v is bool b) return b ? 1 : 0;
            if (v is double d) return d;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>累计奖杯数的等级（1..5）；`medals` 是官方配置的奖牌行（缺省用内置分档）。</summary>
        public static double TrophyLevel(object count, object medals = null)
        {
            var steps = new List<double>();
            if (medals is List<object> list && list.Count > 0)
            {
                foreach (var m in list)
                {
                    object c = m is Dictionary<string, object> d ? Get(d, "count") : null;
                    double cn = Num(c);
                    steps.Add(double.IsNaN(cn) || double.IsInfinity(cn) ? 0 : cn);
                }
            }
            else steps.AddRange(MEDAL_STEPS);
            double n = count is double cd && !double.IsNaN(cd) && !double.IsInfinity(cd) ? cd : 0;
            double lv = 1;
            for (int i = 0; i < steps.Count; i++)
                if (n >= steps[i]) lv = i + 1;
            return lv;
        }
    }
}
