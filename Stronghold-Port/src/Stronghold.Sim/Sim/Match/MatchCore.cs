// Stronghold.Sim / Match/MatchCore.cs
//
// 逐行移植自原工程 server/match/Match.js 的**纯前置**（不依赖 Match 实例的那几项）：
//   * `parseVerify(v)`：SP_VERIFY → 'off' | 'sample' | 'all'；
// 以及 effectsMeta.js 的 `offerLabel(gd, source)`（效果来源在报价 / toast 上的名字）、
// `investRepeat`（获得时重复次数）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchCore
    {
        /// <summary>SP_VERIFY 的取值：只认 all / sample，其余（含缺省 / 空）都是 off。</summary>
        public static string ParseVerify(object v)
        {
            var s = v == null ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            s = s.Trim().ToLowerInvariant();
            return s == "all" || s == "sample" ? s : "off";
        }
    }

    public static class MatchEffectsMeta
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>派发来源在报价 / toast 上显示的名字（策略 / 装备 / 特质）。</summary>
        public static string OfferLabel(IMatchGameData gd, Dictionary<string, object> source)
        {
            if (source == null || gd == null) return null;
            var kind = Get(source, "kind") as string;
            if (kind == "band")
            {
                var b = Obj(source, "band") ?? gd.Band(Get(source, "bandId") as string);
                object name = b != null && Truthy(Get(b, "effectName")) ? Get(b, "effectName") : Get(b, "name");
                return name as string;
            }
            if (kind == "item")
            {
                var it = Obj(source, "item")
                    ?? (Get(source, "piece") is Dictionary<string, object> piece
                        ? gd.Item(Get(piece, "id") as string) : null);
                return Get(it, "name") as string;
            }
            if (kind == "garrison" && Get(source, "piece") is Dictionary<string, object> gp)
                return Get(gd.Chess(Get(gp, "id") as string), "name") as string;
            return null;
        }

        static double Num(object v, double dflt = 0) => KitShared.Num(v, dflt);

        /// <summary>
        /// 获得时的重复次数（投资人 `investShip`）：激活时 ×2，达到层数里程碑（默认 100）时 ×3。
        /// </summary>
        public static double InvestRepeat(IMatchGameData gd, MatchPlayerState ps)
        {
            if (!(ps?.bonds != null && ps.bonds.TryGetValue("investShip", out var raw)
                && raw is Dictionary<string, object> b && Truthy(Get(b, "active"))))
                return 1;
            var bond = gd.Bond("investShip");
            var bb = Obj(bond, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double count = Num(Get(bb, "count"), double.NaN);
            double baseN = MatchBoard.IsInteger(count) && count > 1 ? count : 2;
            object ms = null;
            if (Get(bond, "layerMilestones") is List<object> list)
                ms = list.FirstOrDefault(x => x is Dictionary<string, object> d && Num(Get(d, "layer")) > 0);
            double hi;
            if (ms != null) hi = Num(Get(ms, "layer"));
            else
            {
                double bl = Num(Get(bb, "layer"), double.NaN);
                hi = !double.IsNaN(bl) && !double.IsInfinity(bl) && bl > 0 ? bl : 100;
            }
            return Num(Get(b, "layers")) >= hi ? baseN + 1 : baseN;
        }

        /// <summary>调度员（traderShip）：售出时类特质每次触发的次数（2 / 达到 100 层后 3）。</summary>
        public static double TraderRepeat(IMatchGameData gd, MatchPlayerState ps)
        {
            if (gd == null || ps?.bonds == null || !ps.bonds.TryGetValue("traderShip", out var raw)
                || !(raw is Dictionary<string, object> b) || !Truthy(Get(b, "active"))) return 1;
            var bond = gd.Bond("traderShip");
            var bb = Obj(bond, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double baseN = Num(Get(bb, "repeat"), 2);
            double hiLayer = Num(Get(bb, "high_layer"), 100);
            double hiN = Num(Get(bb, "repeat_high"), 3);
            double layers = Num(Get(b, "layers"));
            return layers >= hiLayer ? Math.Max(1, hiN) : Math.Max(1, baseN);
        }
    }
}
