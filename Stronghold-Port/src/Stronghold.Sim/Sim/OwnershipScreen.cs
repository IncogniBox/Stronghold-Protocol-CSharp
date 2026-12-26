// Stronghold.Sim / OwnershipScreen.cs
//
// 逐行移植自 screens/ownership.js 的纯判定：只看未持有的过滤、层级罗马数字、空文案、卡片两侧（本人 / 替补）
// 的文案与占位字。名单与替补组合在 OwnershipModel.cs。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class OwnershipScreen
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>`t(PROF_NAME[rec.profession] || '')`：0.4 只认官方职业表，职业名不再回退记录字段。</summary>
        static string ProfLabel(Dictionary<string, object> rec)
        {
            string key = Get(rec, "profession") as string;
            if (key != null && LoadoutModel.PROF_NAME.TryGetValue(key, out var v) && v is string s) return LoadoutModel.T(s);
            return "";
        }

        static readonly string[] ROMAN = { "", "I", "II", "III", "IV", "V", "VI" };

        /// <summary>`offOnly` 时只留未持有的棋子。</summary>
        public static List<object> VisibleList(List<object> roster, List<object> notOwned, bool offOnly)
        {
            if (roster == null) return new List<object>();
            if (!offOnly) return roster;
            var outp = new List<object>();
            foreach (var c in roster)
                if (!OwnershipModel.IsOwned(notOwned, Get(c, "chessId"))) outp.Add(c);
            return outp;
        }

        /// <summary>层级头里的罗马数字（`ROMAN[tier]`；越界 / 非整数时没有）。</summary>
        public static object RomanLabel(object tier)
        {
            if (!IsInt(tier)) return null;
            int i = (int)(double)tier;
            return i >= 0 && i < ROMAN.Length ? ROMAN[i] : (object)null;
        }

        /// <summary>列表为空时的文案。</summary>
        public static string EmptyText(bool offOnly)
            => offOnly ? "全部持有：没有由替补干员上场的棋子" : "没有可下掉的干员";

        /// <summary>
        /// 一张持有卡：层级样式、替补名字与技能槽、两侧的职业行、无障碍文案、开关状态、两处占位字。
        /// </summary>
        public static Dictionary<string, object> CardFacts(Dictionary<string, object> chess,
            Dictionary<string, object> backups, bool owned)
        {
            var si = OwnershipModel.StandInSummary(chess, backups);
            object skill = Get(si, "skill");
            object skillIndex = Get(skill, "index");
            string slot = skill != null && IsInt(skillIndex)
                ? "S" + GameLogicShared.JsNum((double)skillIndex + 1) : "";
            string standInName = Truthy(Get(si, "name")) ? DataUtils.JsString(Get(si, "name")) : "替补干员";
            string name = Truthy(Get(chess, "name")) ? DataUtils.JsString(Get(chess, "name")) : "";
            string label = owned
                ? name + "：持有"
                : name + "：未持有，由 " + standInName + " 上场";
            string title = owned
                ? "点击标记为未持有：由 " + standInName + " 上场"
                : "点击恢复为持有";

            string profText = ProfLabel(chess);
            object sub = Get(chess, "subProfessionName");
            if (Truthy(sub)) profText += " · " + DataUtils.JsString(sub);

            string subText;
            string skillName = "";
            if (si != null)
            {
                string p2 = ProfLabel(si);
                skillName = Truthy(Get(skill, "name")) ? DataUtils.JsString(Get(skill, "name")) : "";
                subText = p2 + (slot.Length > 0 ? " · " + slot + " " + skillName : "");
            }
            else subText = "无替补数据";

            return KitShared.M(
                "name", name,
                "tierClass", "own-card--t" + DataUtils.JsString(Get(chess, "tier")),
                "standInName", standInName,
                "slot", slot,
                "skillName", skillName,
                "profText", profText,
                "subText", subText,
                "label", label,
                "title", title,
                "stateText", owned ? "持有" : "未持有",
                "placeholder", GameComponents.FirstGlyph(name.Length > 0 ? name : null),
                "subPlaceholder", si != null ? GameComponents.FirstGlyph(Get(si, "name")) : null,
                "standInCharId", si != null && Truthy(Get(si, "charId")) ? Get(si, "charId") : "",
                "hasStandIn", si != null);
        }
    }
}
