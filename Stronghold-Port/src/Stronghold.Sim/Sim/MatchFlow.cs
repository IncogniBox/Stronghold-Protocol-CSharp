// Stronghold.Sim / MatchFlow.cs
//
// 逐行移植自 public/js/ui/matchFlow.js 的纯逻辑：`searchClock`（秒 → '12s' / '1:05'）与
// `tipList`（config 的 tips，空则用内置提示；config 由宿主注入）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchFlow
    {
        /// <summary>config.json 没有 tips 时的内置加载提示（N_ 的源文案）。</summary>
        public static readonly string[] FALLBACK_TIPS =
        {
            "联合模拟在选择策略时可以进行一次跳过",
            "调度中心即使冻结，依然可以主动刷新",
            "两件同名装备可以合成一件更强力的装备",
            "只有达成完美作战的队友可以进行联防",
        };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>
        /// 加载提示：只用 config.tips 里的非空字符串（对象取 `.tip`），一条都没有才用内置提示并翻译。
        /// </summary>
        public static List<string> TipList(Dictionary<string, object> cfg)
        {
            var list = new List<string>();
            if (Get(cfg, "tips") is List<object> arr)
            {
                foreach (var x in arr)
                {
                    string s = x is string str ? str : Get(x as Dictionary<string, object>, "tip") as string;
                    if (!string.IsNullOrEmpty(s)) list.Add(s);
                }
            }
            if (list.Count > 0) return list;
            return FALLBACK_TIPS.Select(x => I18n.T(x)).ToList();
        }

        /// <summary>加载提示里的计时：不足一分钟 'Ns'，其上是 'M:SS'（向下取整、负数归零）。</summary>
        public static string SearchClock(object s)
        {
            double n = Math.Max(0, Math.Floor(Num(s)));
            if (double.IsNaN(n)) n = 0; // Number(s)||0
            return n < 60 ? GameLogicShared.JsNum(n) + "s"
                : GameLogicShared.JsNum(Math.Floor(n / 60)) + ":" + ((long)(n % 60)).ToString("00");
        }

        static double Num(object v)
        {
            if (v == null) return 0;
            if (v is bool b) return b ? 1 : 0;
            if (v is double d) return d;
            if (v is string str)
            {
                if (str.Trim().Length == 0) return 0;
                return double.TryParse(str.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            return double.NaN;
        }
    }
}
