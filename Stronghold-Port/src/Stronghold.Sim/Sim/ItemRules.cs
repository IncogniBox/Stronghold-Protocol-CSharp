// Stronghold.Sim / ItemRules.cs
//
// 逐行移植自上游 0.4 `shared/itemRules.js`：装备文字 / 构建标记里的「无法装备给自编干员」限制，
// 以及「这枚棋子是不是自选 / 自编件」的判定（装备门与内置装备效果共用）。
using System;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ItemRules
    {
        /// <summary>官方句子「无法装备给自编干员」（新赛季）与「无法装备给自选干员」（act1）。</summary>
        static readonly Regex NoDiy = new Regex("无法装备给自[编选]干员", RegexOptions.Compiled);

        static object Get(object o, string k)
            => o is System.Collections.Generic.Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>装备的中文效果文字是否写了这条限制。</summary>
        public static bool ItemTextForbidsDiy(object desc, object descRaw)
            => (desc is string a && NoDiy.IsMatch(a)) || (descRaw is string b && NoDiy.IsMatch(b));

        /// <summary>
        /// 这件装备不能装在自选干员上：`noDiy` 是构建期标记（换语言也不丢），文字检查覆盖旧数据和把官方句子
        /// 抄进中文描述的插件装备。
        /// </summary>
        public static bool ItemForbidsDiy(object item)
        {
            if (item == null) return false;
            if (Get(item, "noDiy") is bool flag && flag) return true;
            return ItemTextForbidsDiy(Get(item, "desc"), Get(item, "descRaw"));
        }

        /// <summary>自选槽或合成出来的自选件（`diyFor` 是槽位）。</summary>
        public static bool ChessIsDiy(object rec)
        {
            if (rec == null) return false;
            if (Get(rec, "isDiy") is bool isDiy && isDiy) return true;
            return Get(rec, "diyFor") is string;
        }

        /// <summary>
        /// `equipmentCapacity(rec, fallback = 2)`：官方每形态装备容量。记录自带整数 `equipSlotNum`（&gt; 0）就用它，
        /// 否则用调用方的缺省（也是整数且 &gt; 0），再不行落 2。
        /// </summary>
        public static double EquipmentCapacity(object rec, object fallback = null)
        {
            object slots = Get(rec, "equipSlotNum");
            if (slots is double s && !double.IsNaN(s) && !double.IsInfinity(s) && Math.Floor(s) == s && s > 0)
                return s;
            return fallback is double f && !double.IsNaN(f) && !double.IsInfinity(f) && Math.Floor(f) == f && f > 0
                ? f : 2;
        }
    }
}
