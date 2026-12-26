// Stronghold.Sim / ResultView.cs
//
// 逐行移植自 public/js/screens/result.js 的纯逻辑：结算卡上的盟约（最多 6 条、不可叠层的隐藏层数）、
// 统计行表与「前七项有值的统计」。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class ResultView
    {
        /// <summary>结算卡的统计行（顺序即展示顺序）。</summary>
        public static readonly List<object> STAT_ROWS = new List<object>
        {
            Row("dmgDealt", "造成伤害"), Row("kills", "击倒敌人"), Row("bossDamage", "领袖伤害"),
            Row("activatedLayers", "盟约层数"), Row("merges", "晋升次数"), Row("itemsEquipped", "配发装备"),
            Row("gold", "消耗资金"), Row("perfectRounds", "完美作战"), Row("refreshes", "刷新次数"),
            Row("leaks", "未击倒"), Row("lpLost", "损失生命"),
        };

        static List<object> Row(string key, string label) => new List<object> { key, label };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static double Shown(Dictionary<string, object> b)
        {
            if (Truthy(Get(b, "hideLayers"))) return 0;
            object layers = Get(b, "layers");
            if (!Truthy(layers)) return 0;
            double n = TestDock.JsNumber(layers);
            return double.IsNaN(n) ? 0 : n;
        }

        /// <summary>
        /// 结算卡列出的盟约：激活的与有层数的，层数多的在前，最多 6 条；`noStack` 的盟约不显示层数也不参与层数排序。
        /// </summary>
        public static List<object> ResultBonds(object bonds, Func<string, Dictionary<string, object>> bondRec)
        {
            var list = new List<Dictionary<string, object>>();
            if (bonds is List<object> arr)
                foreach (var bRaw in arr)
                {
                    if (!(bRaw is Dictionary<string, object> b)) continue;
                    if (!(Get(b, "bondId") is string id)) continue;
                    var rec = bondRec?.Invoke(id);
                    if (rec != null && Truthy(Get(rec, "noStack")))
                    {
                        var copy = new Dictionary<string, object>(b, StringComparer.Ordinal) { ["hideLayers"] = true };
                        list.Add(copy);
                    }
                    else list.Add(b);
                }
            return list
                .Where(b => Truthy(Get(b, "active")) || Shown(b) > 0)
                .Select((b, i) => (b, i, s: Shown(b)))
                .OrderByDescending(x => x.s).ThenBy(x => x.i)
                .Take(6)
                .Select(x => (object)x.b)
                .ToList();
        }

        /// <summary>统计行里前七项「有值」的（值必须是有限数）。</summary>
        public static List<object> StatRowsOf(Dictionary<string, object> stats)
        {
            var outp = new List<object>();
            foreach (var raw in STAT_ROWS)
            {
                var row = (List<object>)raw;
                object v = Get(stats, (string)row[0]);
                if (!(v is double d) || double.IsNaN(d) || double.IsInfinity(d)) continue;
                outp.Add(row);
                if (outp.Count == 7) break;
            }
            return outp;
        }
    }
}
