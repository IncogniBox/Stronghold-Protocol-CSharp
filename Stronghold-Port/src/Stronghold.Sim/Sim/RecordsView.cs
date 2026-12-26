// Stronghold.Sim / RecordsView.cs
//
// 逐行移植自 public/js/screens/records.js 与 screens/stats.js 的两条展示面：
// 本机记录里最近的一场已结算对局、以及历史列表每页的条数。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class RecordsView
    {
        /// <summary>历史记录每页的条数（screens/stats.js HISTORY_PAGE）。</summary>
        public const double HISTORY_PAGE = 50;

        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>
        /// 本机记录里最近的一场（`end === 'settled'`，`t` 最大；`t` 不可数时按到达顺序先到先得）。
        /// </summary>
        public static Dictionary<string, object> LastLocalRecord(object records)
        {
            if (!(records is List<object> list)) return null;
            Dictionary<string, object> best = null;
            foreach (var rRaw in list)
            {
                if (!(rRaw is Dictionary<string, object> r)) continue;
                if (!Equals(Get(r, "end"), "settled")) continue;
                if (best == null || TestDock.JsNumber(Get(r, "t")) > TestDock.JsNumber(Get(best, "t"))) best = r;
            }
            return best;
        }
    }
}
