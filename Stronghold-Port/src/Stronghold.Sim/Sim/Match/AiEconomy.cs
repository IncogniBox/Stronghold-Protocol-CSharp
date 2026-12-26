// Stronghold.Sim / Match/AiEconomy.cs
//
// 逐行移植自上游 0.4 `server/match/aiEconomy.js`：计划保护（§37.71）——计划点名买入 / keep / 盟约成员在
// 出售、放弃、临时区处理时不被 legacy 执行器卖掉。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class AiEconomy
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => MatchBoard.Truthy(v);

        /// <summary>
        /// `planProtected(m, ps, piece)`：这枚棋子受计划保护 —— 本备战显式买的目标、keep 里的精确 id，或移除它会
        /// 降一条已激活 `bonds` 的档（按真实计数规则：普通/精锐去重、手牌计数、变形与数量加成）。
        /// </summary>
        public static bool PlanProtected(IMatchGameData gd, int round, MatchPlayerState ps,
            Dictionary<string, object> piece, Dictionary<string, object> ext = null)
        {
            if (!Equals(Get(piece, "kind"), "chess")) return false;
            var plan = AiPlan.AdvisorPlan(round, ps, ext);
            if (plan == null) return false;
            double uid = KitShared.Num(Get(piece, "uid"), double.NaN);
            if (ps.AdvisorBoughtRound == round && ps.AdvisorBoughtUids != null && ps.AdvisorBoughtUids.Contains(uid))
                return true;
            string id = Get(piece, "id") as string;
            if (AiPlan.PlanContains(Get(plan, "keep"), id))
            {
                bool crowded = round >= 9 && MatchBoard.CountFree(ps.hand.Cast<object>().ToList()) <= 1
                    && !ps.board.Values.Any(p => KitShared.Num(Get(p, "uid"), double.NaN) == uid);
                bool keep = !(crowded && !gd.IsGolden(id) && gd.TierOf(id) <= 4 && !ps.CompletesChessMerge(id));
                if (keep) return true;
            }
            var planBonds = Get(plan, "bonds") as List<object>;
            if (planBonds == null || planBonds.Count == 0) return false;
            var own = MatchBondsMeta.PieceBonds(gd, piece, ps.m?.Rules);
            bool member = planBonds.OfType<Dictionary<string, object>>()
                .Any(b => own.Contains(Get(b, "id") as string));
            if (!member) return false;
            var before = MatchBondsMeta.ComputeBonds(gd, ps);
            var after = MatchBondsMeta.ComputeBondsWithout(gd, ps, uid);
            return planBonds.OfType<Dictionary<string, object>>().Any(b =>
            {
                string bid = Get(b, "id") as string;
                if (!own.Contains(bid)) return false;
                var b0 = KitShared.Get(before, bid) as Dictionary<string, object>;
                var b1 = KitShared.Get(after, bid) as Dictionary<string, object>;
                return b0 != null && Truthy(Get(b0, "active"))
                    && KitShared.Num(Get(b1, "tier")) < KitShared.Num(Get(b0, "tier"));
            });
        }
    }
}
