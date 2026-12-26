// Stronghold.Sim / SeatArt.cs
//
// 逐行移植自 public/js/ui/seatArt.js 的纯逻辑：名片干员的候选（按 charId 去重、精锐优先、6★ 在前、
// 同名按 zh 排序）、座位卡的立绘（本人的选择优先 → 座位卡的选择 → 按 playerId 的稳定哈希从候选池里挑）。
// 立绘本身走唯一的解析链 PortraitChain（宿主注册外观提供者），这里只做选择。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class SeatArt
    {
        public const string CARD_PREF = "room.card";

        static readonly CompareInfo ZH = CultureInfo.GetCultureInfo("zh-CN").CompareInfo;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的 `String(v)`（null 是 "null"；缺失属性才是 "undefined"）。</summary>
        static string JsText(object v) => v == null ? "null" : v is string s ? s : DataUtils.JsString(v);

        /// <summary>字符串的 FNV-1a（按码点迭代，32 位溢出取无符号）。</summary>
        public static double Hash32(object s)
        {
            uint h = 0x811c9dc5;
            string str = JsText(s);
            for (int i = 0; i < str.Length; i++)
            {
                int cp = str[i];
                if (char.IsHighSurrogate(str[i]) && i + 1 < str.Length && char.IsLowSurrogate(str[i + 1]))
                {
                    cp = char.ConvertToUtf32(str[i], str[i + 1]);
                    i++;
                }
                h ^= (uint)cp;
                h = unchecked(h * 0x01000193);
            }
            return h;
        }

        /// <summary>每个 charId 留一条（精锐优先）+ 自选编队池，稀有度降序，同稀有度按名字的 zh 排序。</summary>
        public static List<object> CardOperators(List<object> chessList, Dictionary<string, object> backups = null)
        {
            var by = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var order = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var item in chessList ?? new List<object>())
            {
                if (!(item is Dictionary<string, object> c)) continue;
                if (Truthy(Get(c, "isDiy"))) continue;
                if (Get(c, "visible") is bool vis && !vis) continue;
                if (!(Get(c, "charId") is string charId)) continue;
                by.TryGetValue(charId, out var prev);
                if (prev == null)
                {
                    order[charId] = order.Count;
                    by[charId] = c;
                }
                else if (Truthy(Get(c, "isGolden")) && !Truthy(Get(prev, "isGolden"))) by[charId] = c;
            }
            var diy = Get(backups, "diy") as Dictionary<string, object>;
            var poolIds = diy != null && Get(diy, "ownedPool") is List<object> op ? op : new List<object>();
            var ops = diy != null ? Get(diy, "operators") as Dictionary<string, object> : null;
            foreach (var idRaw in poolIds)
            {
                if (!(idRaw is string id) || id.Length == 0 || by.ContainsKey(id)) continue;
                var rec = Get(ops, id) as Dictionary<string, object>;
                var name = Get(rec, "name") is string nm ? nm : id;
                var rarity = Get(rec, "rarity") is double r && !double.IsNaN(r) && !double.IsInfinity(r) ? r : 0;
                order[id] = order.Count;
                by[id] = KitShared.M("charId", id, "name", name, "rarity", rarity);
            }
            var list = new List<Dictionary<string, object>>(by.Values);
            var at = new Dictionary<Dictionary<string, object>, int>();
            for (int i = 0; i < list.Count; i++) at[list[i]] = i;
            list.Sort((a, b) =>
            {
                double d = Rarity(b) - Rarity(a);
                if (!double.IsNaN(d) && d != 0) return d < 0 ? -1 : 1;
                int nh = ZH.Compare(JsText(Get(a, "name")), JsText(Get(b, "name")),
                    CompareOptions.None);
                if (nh != 0) return nh;
                return at[a].CompareTo(at[b]);
            });
            return list.Cast<object>().ToList();
        }

        static double Rarity(Dictionary<string, object> c)
        {
            object v = Get(c, "rarity");
            return v == null ? 0 : TestDock.JsNumber(v);
        }

        /// <summary>
        /// 座位卡上的干员：本人的选择（`myCard`）→ 座位卡自己的选择 → 按 playerId 的哈希从默认池里挑同一张。
        /// 空座 / bot / 数据未到 → null。
        /// </summary>
        public static Dictionary<string, object> SeatOperator(Dictionary<string, object> seat,
            IDictionary<string, object> byChar, List<object> pool, bool pending, object myId, object myCard)
        {
            if (seat == null || Get(seat, "playerId") == null || Truthy(Get(seat, "isBot"))) return null;
            object pid = Get(seat, "playerId");
            string pick = SamePlayer(pid, myId) ? myCard as string ?? "" : Get(seat, "card") as string ?? "";
            if (pick.Length > 0 && byChar != null && byChar.TryGetValue(pick, out var got) && got is Dictionary<string, object> rec)
                return KitShared.M("chess", rec, "picked", true);
            if (pick.Length > 0 && pending) return null;
            if (pool == null || pool.Count == 0) return null;
            int i = (int)(Hash32(pid) % (uint)pool.Count);
            return KitShared.M("chess", pool[i], "picked", false);
        }

        /// <summary>名片立绘：`srcs` 里第一张还没加载失败的（都没有 → null，退回头像框）。</summary>
        public static object SeatArtSrc(List<object> srcs, List<object> failed = null)
        {
            foreach (var src in srcs ?? new List<object>())
                if (src is string s && s.Length > 0 && (failed == null || !failed.Contains(s))) return s;
            return null;
        }

        static bool SamePlayer(object a, object b)
        {
            if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is double da && b is double db) return da == db;
            if (a is bool ba && b is bool bb) return ba == bb;
            return false;
        }
    }
}
