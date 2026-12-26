// Stronghold.Sim / EnemyDrawer.cs
//
// 逐行移植自 public/js/ui/enemyDrawer.js 的纯助手：敌人行的标签 / 数量、领袖兜底、阵营名、排名样式、
// 回合标题与行内小标签。数据查询（bosses / enemies / factions）由宿主注入。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyDrawer
    {
        /// <summary>行尾的三种标记。</summary>
        public static readonly Dictionary<string, string> TAG = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["boss"] = "领袖", ["bounty"] = "悬赏", ["escort"] = "护卫",
        };

        const string FACTION_PREFIX = "特训敌人·";

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>
        /// 行里的敌人总数（`rows.reduce((s, r) => s + r.count, 0)`）。
        /// JS 的 `+` 遇字符串会拼接（`0 + '4'` 是 "04"），所以返回 object（数字或字符串）。
        /// </summary>
        public static object TotalCount(object rows)
        {
            if (!(rows is List<object> list)) return 0d;
            object acc = 0d;
            foreach (var r in list)
            {
                object count = r is Dictionary<string, object> d && d.ContainsKey("count")
                    ? d["count"] : JsJson.Undefined;
                bool str = acc is string || count is string;
                if (str) acc = PlusStr(acc) + PlusStr(count);
                else acc = PlusNum(acc) + PlusNum(count);
            }
            return acc;
        }

        static string PlusStr(object v)
            => ReferenceEquals(v, JsJson.Undefined) ? "undefined" : v == null ? "null" : DataUtils.JsString(v);

        static double PlusNum(object v)
            => ReferenceEquals(v, JsJson.Undefined) ? double.NaN : v == null ? 0 : TestDock.JsNumber(v);

        /// <summary>领袖行：bosses 表里的那一条；没有返回 null。</summary>
        public static object Boss(object pub, Func<string, Dictionary<string, object>> lookupBoss,
            Func<string, Dictionary<string, object>> lookupEnemy)
        {
            object bossIdObj = Get(pub, "bossId");
            string bossId = Truthy(bossIdObj) && bossIdObj is string s ? s : null;
            return bossId != null ? lookupBoss?.Invoke(bossId) : null;
        }

        /// <summary>行的标记文案：认识的 tag 翻成中文，其余原样（null / undefined → 空串）。</summary>
        public static string TagLabel(object tag)
        {
            if (tag == null) return I18n.T(null);
            string key = DataUtils.JsString(tag);
            return TAG.TryGetValue(key, out var label) ? I18n.T(label) : key;
        }

        /// <summary>阵营名：factions.types[ty].name 优先，去掉「特训敌人·」前缀。</summary>
        public static string FactionLabel(object ty, Func<string, Dictionary<string, object>> getFactionType)
        {
            string key = ty as string;
            if (key == null) return "";
            var rec = getFactionType?.Invoke(key);
            object name = Get(rec, "name");
            string text = Truthy(name) ? DataUtils.JsString(name) : key;
            int at = text.IndexOf(FACTION_PREFIX, StringComparison.Ordinal);
            return at >= 0 ? text.Remove(at, FACTION_PREFIX.Length) : text;
        }

        /// <summary>行的排名样式（`erow--${rank.toLowerCase()}`）。</summary>
        public static string RankClass(object rank) => "erow--" + (rank as string ?? "").ToLowerInvariant();

        /// <summary>回合号：没有就是 `-`。</summary>
        public static object RoundLabel(object pub)
        {
            object round = Get(pub, "round");
            return round ?? "-";
        }

        /// <summary>标题行：`第 {r} 回合 · 即将迎击 {n} 名敌人`。</summary>
        public static string HeaderLine(object pub, double total)
            => I18n.T("第 {r} 回合 · 即将迎击 {n} 名敌人",
                M("r", RoundLabel(pub), "n", total, "count", total));

        /// <summary>行内小标签（按渲染顺序）：tag / 精英 / 空中 / 阵营。</summary>
        public static List<object> RowChips(object row, Func<string, Dictionary<string, object>> getFactionType)
        {
            var chips = new List<object>();
            object tag = Get(row, "tag");
            if (Truthy(tag)) chips.Add(M("kind", "tag", "text", TagLabel(tag)));
            if (Get(row, "rank") as string == "ELITE") chips.Add(M("kind", "elite", "text", I18n.T("精英")));
            if (Truthy(Get(row, "fly"))) chips.Add(M("kind", "fly", "text", I18n.T("空中")));
            if (Get(row, "acTypes") is List<object> types)
                foreach (var ty in types)
                    chips.Add(M("kind", "faction", "text", FactionLabel(ty, getFactionType)));
            return chips;
        }
    }
}
