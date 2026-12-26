// Stronghold.Sim / RecordsLocal.cs
//
// 逐行移植自 screens/records.js 的纯逻辑：本机最近一条已结算记录、本机记录 → 展示对象、
// 数字分组、单格统计文案、玩家块（盟约 / 购入 / 有无统计）与总览行。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class RecordsLocal
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>JS 的 Number(v)。</summary>
        public static double JsNumber(object v)
        {
            if (ReferenceEquals(v, JsJson.Undefined)) return double.NaN;
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s) return GameLogicShared.JsNumberText(s);
            if (v is List<object> l) return GameLogicShared.JsNumberText(DataUtils.JsString(l));
            if (v is Dictionary<string, object>) return double.NaN;
            return double.NaN;
        }

        /// <summary>`Number(v) || 0`（NaN / -0 都是 0）。</summary>
        static double NumOr0(object v)
        {
            double d = JsNumber(v);
            return double.IsNaN(d) || d == 0 ? 0 : d;
        }

        /// <summary>`Math.round` = floor(x + 0.5)。</summary>
        static double JsRound(double d) => Math.Floor(d + 0.5);

        /// <summary>`Math.round(Number(value) || 0).toLocaleString()`（en-US 的千位逗号）。</summary>
        public static string Fmt(object value)
        {
            double r = JsRound(NumOr0(value));
            if (double.IsInfinity(r)) return r > 0 ? "∞" : "-∞";
            bool neg = r < 0;
            long n = (long)Math.Abs(r);
            string digits = n.ToString(CultureInfo.InvariantCulture);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) sb.Append(',');
                sb.Append(digits[i]);
            }
            return (neg ? "-" : "") + sb;
        }

        /// <summary>本机最近一条已结算记录（`end === 'settled'` 里 `t` 最大的一条）。</summary>
        public static Dictionary<string, object> LastLocalRecord(object records)
        {
            if (!(records is List<object> list)) return null;
            Dictionary<string, object> best = null;
            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object> record)) continue;
                if (!Equals(Get(record, "end"), "settled")) continue;
                if (best == null || JsNumber(Get(record, "t")) > JsNumber(Get(best, "t"))) best = record;
            }
            return best;
        }

        static bool HasStats(Dictionary<string, object> player)
        {
            object stats = Get(player, "stats");
            foreach (var key in new[] { "dmgDealt", "damageSharePct", "bossDamage", "activatedLayers", "buys", "refreshes",
                         "merges", "itemsEquipped", "gold" })
            {
                if (Get(stats, key) != null) return true;
                if (key == "damageSharePct" && Get(player, "damageSharePct") != null) return true;
            }
            return false;
        }

        /// <summary>本机记录 → 与服务端 `records.latest` 同形的展示对象；没有可显示的行时 null。</summary>
        public static Dictionary<string, object> FromLocal(Dictionary<string, object> record)
        {
            if (record == null) return null;
            if (!(Get(record, "players") is List<object> players) || players.Count == 0) return null;

            double totalDamage = 0;
            foreach (var p in players)
            {
                double dmg = JsNumber(Get(Get(p, "stats"), "dmgDealt"));
                totalDamage += Math.Max(0, double.IsNaN(dmg) ? 0 : dmg);
            }
            object selfId = Get(record, "selfId");
            Dictionary<string, object> selfRow = null;
            foreach (var p in players)
            {
                if (p is Dictionary<string, object> pd && Equals(Get(pd, "playerId"), selfId)) { selfRow = pd; break; }
            }
            object finishedAt = Get(record, "t");
            double fin = JsNumber(finishedAt);
            object roundsPassed = NumOr0(Get(record, "roundsPassed"));

            var rows = new List<object>();
            foreach (var p in players)
            {
                var player = p as Dictionary<string, object>;
                double dmg = JsNumber(Get(Get(player, "stats"), "dmgDealt"));
                double dmgNum = Math.Max(0, double.IsNaN(dmg) ? 0 : dmg);
                double share = totalDamage != 0 ? JsRound(dmgNum / totalDamage * 1000) / 10 : 0;
                double seat = NumOr0(Get(player, "seat"));
                double rounds = JsNumber(Get(player, "roundsPassed"));
                if (double.IsNaN(rounds) || rounds == 0) rounds = (double)roundsPassed;
                if (double.IsNaN(rounds) || rounds == 0) rounds = 0;
                object stats = Get(player, "stats");
                object bonds = Get(player, "bonds") is List<object> bl ? bl : new List<object>();
                rows.Add(KitShared.M(
                    "seat", seat,
                    "name", Truthy(Get(player, "name")) ? Get(player, "name") : "博士",
                    "isBot", Truthy(Get(player, "isBot")),
                    "victory", Truthy(Get(record, "victory")),
                    "roundsPassed", rounds,
                    "damageSharePct", share,
                    "stats", stats is Dictionary<string, object> || stats is List<object>
                        ? stats : new Dictionary<string, object>(StringComparer.Ordinal),
                    "bonds", bonds,
                    "purchases", null));
            }

            return KitShared.M(
                "source", "local",
                "code", null,
                "finishedAt", double.IsNaN(fin) || fin == 0 ? null : fin,
                "victory", Truthy(Get(record, "victory")),
                "roundsPassed", roundsPassed,
                "ownSeat", selfRow != null ? NumOr0(Get(selfRow, "seat")) : null,
                "players", rows);
        }

        /// <summary>一行统计的文案：输出占比直接取整加 `%`，其余走分组数字。</summary>
        public static string StatValue(Dictionary<string, object> player, string key)
        {
            object stats = Get(player, "stats");
            if (key == "damageSharePct")
            {
                object share = Get(player, "damageSharePct");
                if (share == null) share = Get(stats, "damageSharePct");
                double n = NumOr0(share);
                return GameLogicShared.JsNum(JsRound(n)) + "%";
            }
            object raw;
            if (key == "buys")
            {
                object buys = Get(stats, "buys");
                if (buys != null) raw = buys;
                else if (Get(player, "purchases") is List<object> purchases)
                {
                    double sum = 0;
                    foreach (var p in purchases)
                    {
                        double c = JsNumber(Get(p, "count"));
                        sum += double.IsNaN(c) ? 0 : c;
                    }
                    raw = sum;
                }
                else raw = 0.0;
            }
            else raw = Get(stats, key);
            return Fmt(raw);
        }

        /// <summary>玩家块：高亮、统计行、盟约（只留 `layers > 0 || active`）与购卡明细。</summary>
        public static Dictionary<string, object> PlayerBlock(Dictionary<string, object> player, bool own)
        {
            var bondRows = new List<object>();
            if (Get(player, "bonds") is List<object> bonds)
            {
                foreach (var b in bonds)
                {
                    if (!Truthy(b)) continue;
                    object layers = Get(b, "layers");
                    bool keep = (layers is double ld && ld > 0)
                        || (layers is string ls && GameLogicShared.JsNumberText(ls) > 0)
                        || Truthy(Get(b, "active"));
                    if (!keep) continue;
                    bondRows.Add(KitShared.M(
                        "bondId", Get(b, "bondId"),
                        "name", Truthy(Get(b, "name")) ? Get(b, "name") : Get(b, "bondId"),
                        "layers", layers));
                }
            }

            object purchasesObj = Get(player, "purchases");
            List<object> purchaseRows = null;
            if (purchasesObj is List<object> purchases)
            {
                purchaseRows = new List<object>();
                foreach (var p in purchases)
                {
                    purchaseRows.Add(KitShared.M(
                        "key", (Get(p, "kind") is string k ? k : "") + ":" + (Get(p, "id") is string id ? id : ""),
                        "name", Truthy(Get(p, "name")) ? Get(p, "name") : Get(p, "id"),
                        "kindLabel", Equals(Get(p, "kind"), "item") ? "装备" : "干员",
                        "count", Get(p, "count"),
                        "spent", Truthy(Get(p, "spent")) ? Get(p, "spent") : 0.0));
                }
            }

            return KitShared.M(
                "name", Get(player, "name"),
                "isBot", Truthy(Get(player, "isBot")),
                "own", own,
                "hasStats", HasStats(player),
                "bonds", bondRows,
                "purchases", purchaseRows);
        }

        /// <summary>总览行的各部分：结果 / 通过回合 / 房间码 / 是否有结束时间（日期格式化交给表现层）。</summary>
        public static List<object> MetaParts(Dictionary<string, object> record)
        {
            var parts = new List<object>
            {
                Truthy(Get(record, "victory")) ? "模拟完成" : "模拟失败",
                "通过回合 " + GameLogicShared.JsNum(NumOr0(Get(record, "roundsPassed"))),
            };
            if (Truthy(Get(record, "code"))) parts.Add(DataUtils.JsString(Get(record, "code")));
            object finishedAt = Get(record, "finishedAt");
            parts.Add(finishedAt is double fd && !double.IsNaN(fd) && !double.IsInfinity(fd) && fd != 0);
            return parts;
        }
    }
}
