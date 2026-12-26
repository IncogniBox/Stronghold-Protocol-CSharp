// Stronghold.Sim / Match/MatchBotAdaptive.cs
//
// 逐行移植自上游 0.4 `bot.js` 的布阵候选（`contactCandidatePlansSteps` / `adaptiveCandidatePlansSteps`）：
// 在默认布阵与既有变体之外，追加一份「接触修复」候选；只在 `botRehearsal > 1` 的最终布阵里参与演练。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        static LayoutPlan ClonePlan(LayoutPlan src)
        {
            var outp = new LayoutPlan();
            foreach (var kv in src.positions) outp.Set(kv.Key, kv.Value);
            foreach (var kv in src.DirEntries) outp.SetDir(kv.Key, kv.Value);
            return outp;
        }

        /// <summary>
        /// `contactCandidatePlansSteps`：把默认布阵与既有变体保留下来，最后的名额用来放一份不同的接触修复候选。
        /// </summary>
        public static List<LayoutPlan> ContactCandidatePlans(IMatchBotArrangeHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans, int budget = 3)
        {
            if (!(budget > 1) || m.Wave == null || m.Round < 1
                || m.Round == m.Gd.BossRound || m.Round == m.Gd.HiddenRound || plans.Count == 0) return plans;
            var model = Field(m, ps);
            if (model.routes.Count == 0) return plans;
            var basePlan = plans[0];
            var pgd = ps.gd ?? m.Gd;
            var deployMap = ps.DeployMap();
            var units = new List<BotUnit>();
            foreach (var piece in chosen)
            {
                double uid = Num(Get(piece, "uid"));
                string key = basePlan.Get(uid);
                var rec = RangeRec(ps, pgd.Chess(Get(piece, "id") as string));
                if (!Equals(Get(piece, "kind"), "chess") || key == null || rec == null) return plans;
                double r = 0, c = 0;
                MatchBoard.ParseKey(key, out r, out c);
                var u = UnitOf(rec, key, r, c, basePlan.DirOf(uid), model);
                u.uid = uid;
                u.kind = Get(piece, "kind") as string;
                units.Add(u);
            }
            string classOf(Dictionary<string, object> id) => MatchBoard.PlaceClass(ps, id);
            var classes = chosen.ToDictionary(
                p => Num(Get(p, "uid")),
                p => classOf(pgd.Chess(Get(p, "id") as string)));
            var repaired = BotFormationCandidates.Refine(model, units, unit =>
            {
                var outp = new List<BotUnit>();
                string cls = classes.TryGetValue(unit.uid, out var cc) ? cc : null;
                foreach (var pos in MatchBoard.LegalTiles(deployMap, cls))
                {
                    string key = MatchBoard.TileKey(pos[0], pos[1]);
                    foreach (var dir in PLAN_DIRS)
                    {
                        var cand = UnitOf(unit.rec, key, pos[0], pos[1], dir, model);
                        cand.uid = unit.uid;
                        cand.kind = unit.kind;
                        outp.Add(cand);
                    }
                }
                return outp;
            });
            if (ReferenceEquals(repaired, units)) return plans;
            var candidate = ClonePlan(basePlan);
            foreach (var unit in repaired)
            {
                candidate.Set(unit.uid, unit.key);
                candidate.SetDir(unit.uid, unit.dir);
            }
            var distinct = DistinctPlans(plans);
            if (DistinctPlans(distinct.Concat(new[] { candidate }).ToList()).Count == distinct.Count) return plans;
            var outp2 = distinct.Take(budget - 1).ToList();
            outp2.Add(candidate);
            return outp2;
        }

        /// <summary>`adaptiveCandidatePlansSteps`：前三份接触候选 + 既有变体，最多 8 份。</summary>
        public static List<LayoutPlan> AdaptiveCandidatePlans(IMatchBotArrangeHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans, int budget)
        {
            var fixedPlans = ContactCandidatePlans(m, ps, chosen, plans, 3).Take(3).ToList();
            var pool = DistinctPlans(fixedPlans.Concat(plans).ToList());
            foreach (var basePlan in plans.Skip(1))
            {
                if (pool.Count >= 8) break;
                var repaired = ContactCandidatePlans(m, ps, chosen, new List<LayoutPlan> { basePlan }, 2);
                pool = DistinctPlans(pool.Concat(repaired).ToList());
            }
            return pool.Take(8).ToList();
        }
    }
}
