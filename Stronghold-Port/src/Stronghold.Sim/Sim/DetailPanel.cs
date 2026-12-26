// Stronghold.Sim / DetailPanel.cs
//
// 逐行移植自 public/js/ui/detailPanel.js 的**纯逻辑**部分：攻击范围小地图（RANGE_FIT / rangeGridStyle /
// cardRangeGrid）、实时数值对照（STAT_EPS / statTone / liveStat）、特性文本（traitText）与天赋列表（chessTalents）。
// 卡片本身的 html 结构不在移植范围内。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class DetailPanel
    {
        /// <summary>小地图的基准格子数（6 列 × 7 行），超过时缩格。</summary>
        public const double RANGE_FIT_COLS = 6;
        public const double RANGE_FIT_ROWS = 7;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static double Num(Dictionary<string, object> d, string k)
            => Get(d, k) is double v ? v : 0;

        static bool Finite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>小地图的内联样式：列数；超过基准时把格子缩到框内。</summary>
        public static string RangeGridStyle(Dictionary<string, object> box)
        {
            double cols = Num(box, "cols");
            double rows = Num(box, "rows");
            string head = "grid-template-columns:repeat(" + GameLogicShared.JsNum(cols) + ", var(--rg))";
            if (cols <= RANGE_FIT_COLS && rows <= RANGE_FIT_ROWS) return head;
            string Fit(double n, double k)
                => "calc((" + GameLogicShared.JsNum(k) + " * .14rem + "
                   + GameLogicShared.JsNum((k - 1) * 2) + "px) / " + GameLogicShared.JsNum(n) + ")";
            return head + ";gap:0;--rg:max(1px, min(.14rem, " + Fit(cols, RANGE_FIT_COLS) + ", "
                   + Fit(rows, RANGE_FIT_ROWS) + "))";
        }

        /// <summary>卡片攻击范围：实时条目的 range 优先，其次配置记录 / 棋子自己的网格。</summary>
        public static List<object> CardRangeGrid(object live, Dictionary<string, object> rec,
            Dictionary<string, object> chess)
        {
            if (live is Dictionary<string, object> l && Get(l, "range") is List<object> range && range.Count > 0)
                return range;
            var g = LoadoutRecord.AttackRangeGrid(rec);
            if (g != null)
                return g.Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList();
            return Get(chess, "rangeGrid") as List<object>;
        }

        /// <summary>实时数值与基础值的对照：'up'（更好）/ 'down'（更差）/ null（相等或未知）。</summary>
        public static string StatTone(string key, object cur, object baseVal)
        {
            if (!Finite(cur) || !Finite(baseVal)) return null;
            double d = (double)cur - (double)baseVal;
            double eps = key == "interval" ? 0.005 : key == "res" ? 0.05 : key == "moveSpeed" ? 0.005 : 0.5;
            if (Math.Abs(d) < eps) return null;
            return (key == "interval" ? d < 0 : d > 0) ? "up" : "down";
        }

        /// <summary>一项数值：实时条目有就用它并按基础值着色，差值作小字；否则用记录值。</summary>
        public static Dictionary<string, object> LiveStat(object live, string key, object fallback,
            Func<object, string> fmt = null)
        {
            fmt = fmt ?? (v => Format.FmtNum(v));
            var l = live as Dictionary<string, object>;
            object cur = l != null && Finite(Get(l, key)) ? Get(l, key) : null;
            if (cur == null)
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["v"] = fallback == null ? "—" : fmt(fallback),
                    ["tone"] = null, ["sub"] = null, ["title"] = null,
                };
            object baseVal = Get(l, "base") is Dictionary<string, object> b && Finite(Get(b, key)) ? Get(b, key) : null;
            string tone = StatTone(key, cur, baseVal);
            string sub = null;
            if (tone != null)
            {
                double d = (double)cur - (double)baseVal;
                string sign = d > 0 ? "+" : "−";
                sub = key == "interval"
                    ? sign + Format.JsToFixed(Math.Abs(d), 2)
                    : sign + (key == "res" || key == "moveSpeed"
                        ? GameLogicShared.JsNum(Math.Floor(Math.Abs(d) * 10 + 0.5) / 10)
                        : Format.FmtNum(Math.Abs(d)));
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = fmt(cur), ["tone"] = tone, ["sub"] = sub,
                ["title"] = baseVal != null ? I18n.T("基础 {v}", new Dictionary<string, object>(StringComparer.Ordinal)
                { ["v"] = fmt(baseVal) }) : null,
            };
        }

        /// <summary>
        /// 单位实际战斗记录的特性文本：普通棋子读 `trait.descRaw || desc`；精锐走 `fullTraitText`
        /// （职业特性 / 模组改写 + 记录自己的模组行）。`lo.record` 是配置解析后的记录。
        /// </summary>
        public static string TraitText(Dictionary<string, object> c, bool golden, Dictionary<string, object> lo)
        {
            var rec = (lo != null ? Get(lo, "record") as Dictionary<string, object> : null) ?? c;
            var t = Get(rec, "trait") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (!golden)
            {
                if (Get(t, "descRaw") is string raw && raw.Length > 0) return raw;
                return Get(t, "desc") as string ?? "";
            }
            return LoadoutModel.FullTraitText(t);
        }

        /// <summary>卡片列出的天赋：记录里有名字、且没有被隐藏的。</summary>
        public static List<object> ChessTalents(Dictionary<string, object> rec)
        {
            var list = Get(rec, "talents") as List<object> ?? new List<object>();
            return list.Where(x => x is Dictionary<string, object> t
                                   && Json.Truthy(Get(t, "name")) && !Json.Truthy(Get(t, "hidden"))).ToList();
        }
    }
}
