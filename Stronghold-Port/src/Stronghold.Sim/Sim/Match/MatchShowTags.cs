// Stronghold.Sim / Match/MatchShowTags.cs
//
// 逐行移植自上游 0.4 `server/match/showTags.js`：官方卡面 `{showtag_value_N}` 占位符背后的实时数值。
// 仅属展示：只读计数器，绝不推进任何计数；没有该占位符的记录不添键（其它版本的视图因此逐字节不变）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class MatchShowTags
    {
        static readonly Regex SHOW_TAG = new Regex(@"\{showtag_value_\d+\}", RegexOptions.Compiled);

        /// <summary>`hasShowTag(text)`：这段官方文案里有实时数值占位符吗？</summary>
        public static bool HasShowTag(string text) => text != null && SHOW_TAG.IsMatch(text);

        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>`int(v)`：有限数取整，否则 0。</summary>
        static double IntOf(object v)
        {
            double d = Json.Num(v, double.NaN);
            return double.IsNaN(d) || double.IsInfinity(d) ? 0 : Math.Truncate(d);
        }

        static string DescOf(Dictionary<string, object> rec)
            => Get(rec, "descRaw") as string ?? Get(rec, "desc") as string;

        /// <summary>
        /// `itemShowTags(ps, item)`：定期存折的「装备时销毁，获得 N 资金」—— 记录里的 `value` 加持有期间长出来的份数
        /// （计数键 `passbook:&lt;uid&gt;`）。没有这条 buff / 没有占位符时 null。
        /// </summary>
        public static List<double> ItemShowTags(MatchPlayerState ps, Dictionary<string, object> item)
        {
            var rec = ps.gd?.Item(Get(item, "id") as string);
            if (rec == null || !HasShowTag(DescOf(rec))) return null;
            bool passbook = (Get(rec, "buffs") as List<object> ?? new List<object>())
                .Any(b => b is Dictionary<string, object> bd && Equals(Get(bd, "key"), "equip_destory_gain_coin"));
            if (!passbook) return null;
            string key = "passbook:" + MatchBoard.JsStr(Get(item, "uid"));
            double grown = ps.counters != null && ps.counters.TryGetValue(key, out var cv) ? IntOf(cv) : 0;
            return new List<double> { IntOf(Get(Get(rec, "params"), "value")) + grown };
        }

        /// <summary>
        /// 一条特质的实时值（与 `server/sim/content/garrisons/meta.js` 的计数方式一致）：
        /// 本回合获得干员数 / 刷新数 / 花掉的资金，或升级特质下一次触发给多少。null = 这条效果没有可算的值。
        /// </summary>
        static double? GarrisonValue(MatchPlayerState ps, Dictionary<string, object> piece, Dictionary<string, object> g)
        {
            var r = ps.roundStats ?? new Dictionary<string, object>(StringComparer.Ordinal);
            switch (Get(g, "effectKey") as string)
            {
                case "SERVER_ADD_BOND_METHOD":
                    return Equals(Get(Get(g, "bbStr"), "add_method"), "round_gain_char")
                        ? IntOf(Get(r, "gainedChess")) : (double?)null;
                case "SERVER_ADD_REFRESH_CNT_MULTIPLIER_BOND_LAYER":
                    return IntOf(Get(r, "refreshes"));
                case "SERVER_ADD_BOND_ROUND_COIN_COST":
                    return IntOf(Get(r, "spent"));
                case "SERVER_ADD_BOND_UPGRADE_LAYER":
                case "SERVER_GAIN_FREE_REFRESH_UPGRADE_COUNT":
                    {
                        string key = ContentGarrisonsMeta.UpgradeKeyOf(g, ps.gd.BaseIdOf(Get(piece, "id") as string));
                        double fired = key != null && ps.counters != null && ps.counters.TryGetValue(key, out var c) ? IntOf(c) : 0;
                        return ContentGarrisonsMeta.UpgradeGive(g, fired);
                    }
                default:
                    return null;
            }
        }

        /// <summary>`garrisonShowTags(ps, piece)`：一枚干员的特质实时值（按 garrison id）；没有时 null。</summary>
        public static Dictionary<string, object> GarrisonShowTags(MatchPlayerState ps, Dictionary<string, object> piece)
        {
            var rec = ps.gd?.Chess(Get(piece, "id") as string);
            var gids = Get(rec, "garrisonIds") as List<object>;
            if (rec == null || gids == null) return null;
            Dictionary<string, object> outp = null;
            foreach (var raw in gids)
            {
                if (!(raw is string gid)) continue;
                var g = ps.gd.Garrison(gid);
                if (g == null || !HasShowTag(DescOf(g))) continue;
                var value = GarrisonValue(ps, piece, g);
                if (value == null) continue;
                (outp ??= new Dictionary<string, object>(StringComparer.Ordinal))[gid] =
                    new List<object> { value.Value };
            }
            return outp;
        }
    }
}
