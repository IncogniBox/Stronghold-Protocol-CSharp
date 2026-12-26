// Stronghold.Sim / Match/MatchBounty.cs
//
// 逐行移植自原工程 server/match/choices.js 的**悬赏文本小助手**（views.js 的效果栏与 m.private 的个人选择读它）：
// bountyBattles / isMultiRoundBounty / bountyText / bountyCard。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class MatchBounty
    {
        /// <summary>一张多轮悬赏卡持续几场战斗（与 official 的两场卡同口径）。</summary>
        public const int MULTI_ROUND_BOUNTY_BATTLES = 2;

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => MatchBoard.Truthy(v);

        /// <summary>多轮卡（`multiRound: true` 或数据 `rounds` ≥ 90）。</summary>
        public static bool IsMultiRoundBounty(Dictionary<string, object> c)
            => c != null && (Truthy(Get(c, "multiRound")) || MatchBoard.JsNumber(Get(c, "rounds")) >= 90);

        /// <summary>这张卡的敌人会来几场战斗（多轮卡 = 2，其余 1…99）。</summary>
        public static double BountyBattles(Dictionary<string, object> c)
        {
            if (IsMultiRoundBounty(c) && MULTI_ROUND_BOUNTY_BATTLES > 0) return MULTI_ROUND_BOUNTY_BATTLES;
            double r = MatchBoard.JsNumber(Get(c, "rounds"));
            return Math.Max(1, Math.Min(99, MatchBoard.IsInteger(r) ? r : 1));
        }

        static readonly string[] N_ZH = { "", "一", "两", "三", "四", "五" };

        static readonly Regex RICH_EVERY = new Regex(
            "(?:之后的|后续的?)<@ba\\.vdown>每场</>作战", RegexOptions.CultureInvariant);
        static readonly Regex PLAIN_EVERY = new Regex(
            "(?:之后的|后续的?)每场作战", RegexOptions.CultureInvariant);

        /// <summary>多轮卡的「之后 / 后续每场作战」改写成「接下来两场作战」；其它文本原样返回。</summary>
        public static string BountyText(string text, Dictionary<string, object> c)
        {
            if (string.IsNullOrEmpty(text) || !IsMultiRoundBounty(c)) return text;
            int n = MULTI_ROUND_BOUNTY_BATTLES;
            string battles = (n >= 0 && n < N_ZH.Length ? N_ZH[n] : n.ToString()) + "场作战";
            var outp = RICH_EVERY.Replace(text, "接下来<@ba.vup>" + battles + "</>");
            return PLAIN_EVERY.Replace(outp, "接下来" + battles);
        }

        /// <summary>悬赏卡的视图记录（个人选择的卡片）。</summary>
        public static Dictionary<string, object> BountyCard(IMatchGameData gd, Dictionary<string, object> c)
        {
            var eff = Get(c, "effectId") is string eid && gd != null ? gd.Effect(eid) : null;
            return KitShared.M(
                "kind", "bounty",
                "id", Get(c, "effectId"),
                "name", Get(c, "name"),
                "desc", BountyText((Get(c, "desc") as string) ?? "", c),
                "descRaw", BountyText((Get(eff, "descRaw") as string), c),
                "tier", Get(c, "tier"),
                "coin", Get(c, "coin"),
                "payout", Get(c, "payout"),
                "rounds", BountyBattles(c),
                "enemyKey", Get(c, "enemyKey"),
                "count", Get(c, "count"));
        }
    }
}
