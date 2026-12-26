// Stronghold.Sim / ShopBar.cs
//
// 逐行移植自 public/js/ui/shopBar.js 的纯助手：合成提示（mergeHint，再买一张就精锐时精锐落在哪）、积分卡是否结霜
//（slotFrozen：槽位自己的 frozen 或整条的冻结开关）、已选中卡片的键（armKey）与从键还原槽位（armedSlotOf）。
// 商店条本体留在宿主；棋子查询由宿主注入。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ShopBar
    {
        static readonly Regex ARM_RE = new Regex(@"^([cir]):([0-9]+):(.*)$", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>
        /// 再买一张就合成时精锐落在哪：作战区原位置 / 整备区；不合成给 null。
        /// </summary>
        public static string MergeHint(Dictionary<string, object> priv, string chessId, Func<object, object> getChess = null)
        {
            var (copies, need) = Shop.MergeProgress(priv, chessId, getChess);
            if (!(copies > 0 && copies + 1 >= need)) return null;
            return Shop.MergeTarget(priv, chessId, getChess) != null
                ? I18n.T("精锐干员将出现在作战区原位置")
                : I18n.T("精锐干员将进入整备区");
        }

        /// <summary>这张商店卡是否显示结霜：槽位自己的 frozen，或整条的冻结开关。</summary>
        public static bool SlotFrozen(Dictionary<string, object> slot, bool toggle = false)
            => Truthy(Get(slot, "frozen")) || toggle;

        /// <summary>已选中卡片的键：种类 + 槽位下标 + 当时显示的 id（换货 / 卖掉会变，于是自动取消选中）。</summary>
        public static string ArmKey(object kind, object idx, Dictionary<string, object> slot)
        {
            string id = Get(slot, "id") == null ? "" : DataUtils.JsString(Get(slot, "id"));
            return DataUtils.JsString(kind) + ":" + DataUtils.JsString(idx) + ":" + id;
        }

        /// <summary>键指的那个槽位（c / i 是商店槽，r 是奖励槽）；不匹配 / 已卖 / id 变了给 null。</summary>
        public static Dictionary<string, object> ArmedSlotOf(object key, List<object> slots, List<object> rewardSlots = null)
        {
            if (!(key is string s)) return null;
            var m = ARM_RE.Match(s);
            if (!m.Success) return null;
            var list = m.Groups[1].Value == "r" ? rewardSlots : slots;
            if (list == null) return null;
            double idx = double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            var slot = idx < list.Count ? list[(int)idx] as Dictionary<string, object> : null;
            if (slot == null || Truthy(Get(slot, "sold"))) return null;
            return Equals(Get(slot, "id"), m.Groups[3].Value) ? slot : null;
        }
    }
}
