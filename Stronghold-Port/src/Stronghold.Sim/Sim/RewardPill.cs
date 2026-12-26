// Stronghold.Sim / RewardPill.cs
//
// 逐行移植自 ui/rewardOverlay.js 的纯判定：延后选择时奖励条上方的小胶囊要不要画、画什么。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class RewardPill
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>
        /// 胶囊：`priv.shop.rewardOffer` 有槽、且玩家把选择延后（minimized）时才画。
        /// 返回 `{ icon, pill, showTier, tier, queued, more, showQueued }`，否则 null。
        /// </summary>
        public static Dictionary<string, object> Pill(object priv, bool minimized)
        {
            var offer = Get(Get(priv, "shop"), "rewardOffer") as Dictionary<string, object>;
            if (offer == null) return null;
            if (!(Get(offer, "slots") is List<object> slots) || slots.Count == 0 || !minimized) return null;
            var head = Shop.OfferHeader(offer);
            object tier = Get(offer, "tier");
            bool showTier = IsInt(tier);
            object queued = head["queued"];
            return KitShared.M(
                "icon", head["icon"],
                "pill", head["pill"],
                "showTier", showTier,
                "tier", showTier ? tier : null,
                "queued", queued,
                "more", head["more"],
                "showQueued", Truthy(queued));
        }
    }
}
