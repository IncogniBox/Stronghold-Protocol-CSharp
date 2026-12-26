// Stronghold.Sim / Match/BotFormationCandidates.cs
//
// 逐行移植自上游 0.4 `server/match/botFormationCandidates.js`：整场布阵的接触启发式
// （formationRelations / preservesFormation / refineFormationSteps）。只看路线、合法落点与攻击范围，
// 不读地图 id、不掷骰、不演练；调用方负责在真实演练里比较候选项。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`formationRelations(model, units)` 的读数。</summary>
    public sealed class BotFormationRelations
    {
        /// <summary>`contacts[i][ri]`：第 i 个单位在第 ri 条路线上是否被支援。</summary>
        public List<List<bool?>> contacts = new List<List<bool?>>();
        public List<bool> active = new List<bool>();
        public List<bool> held = new List<bool>();
        public List<double> air = new List<double>();
        public List<bool> healed = new List<bool>();
        public double[] rank;
    }

    public static class BotFormationCandidates
    {
        static bool Attacks(BotUnit u)
            => !u.heal && !Equals(KitShared.Get(u.rec, "attackKind"), "none") && u.dps > 0;

        static double Blocks(BotUnit u)
        {
            double block = u.rec != null && u.rec.TryGetValue("stats", out var st)
                ? KitShared.Num(KitShared.Get(st, "blockCnt"), double.NaN) : double.NaN;
            return !double.IsNaN(block) ? block : u.block;
        }

        /// <summary>`formationRelations(model, units)`。</summary>
        public static BotFormationRelations Relations(MatchBotModel model, List<BotUnit> units)
        {
            var rel = new BotFormationRelations();
            if (model == null) { rel.rank = new[] { 0.0, 0.0, 0.0 }; return rel; }
            foreach (var _ in units) rel.contacts.Add(model.routes.Select(_ => (bool?)null).ToList());
            foreach (var _ in units) rel.active.Add(false);
            bool[] healed = units.Select(u => units.Any(h => !ReferenceEquals(h, u) && h.heal
                && h.cover.Contains(u.key))).ToArray();
            rel.healed = healed.ToList();
            double missing = 0, exposure = 0;
            for (int ri = 0; ri < model.routes.Count; ri++)
            {
                var route = model.routes[ri];
                var fronts = new List<(BotUnit u, int i, int at)>();
                if (!route.fly)
                {
                    for (int i = 0; i < units.Count; i++)
                    {
                        int at = route.tiles.IndexOf(units[i].key);
                        if (at >= 0 && Blocks(units[i]) > 0) fronts.Add((units[i], i, at));
                    }
                }
                rel.held.Add(fronts.Count > 0);
                foreach (var front in fronts)
                {
                    string previous = route.tiles[Math.Max(0, front.at - 1)];
                    bool supported = units.Any(a => !ReferenceEquals(a, front.u) && Attacks(a) && a.ground
                        && a.cover.Contains(front.u.key) && a.cover.Contains(previous));
                    rel.contacts[front.i][ri] = supported;
                    if (!supported) missing++;
                }
                int first = fronts.Count > 0 ? fronts.Min(f => f.at) : route.tiles.Count - 1;
                var approach = route.tiles.Take(first + 1).ToList();
                string contact = fronts.Count > 0 ? route.tiles[Math.Max(0, first - 1)] : null;
                double airDps = 0;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!Attacks(u) || (route.fly ? !u.air : !u.ground)) continue;
                    int tiles = approach.Count(key => u.cover.Contains(key));
                    // [ASSUMED] 被阻挡的敌人会在接触格多停留一会儿（比路过更久）。
                    if (contact != null && u.cover.Contains(contact)) tiles += 3;
                    if (tiles > 0) rel.active[i] = true;
                    exposure += (route.n == 0 ? 1 : route.n) * u.dps * tiles;
                    if (route.fly) airDps += u.dps * tiles;
                }
                rel.air.Add(airDps);
            }
            rel.rank = new[] { -missing, -units.Where((u, i) => Attacks(u) && !rel.active[i]).Count(), exposure };
            return rel;
        }

        /// <summary>`preservesFormation(before, after)`。</summary>
        public static bool Preserves(BotFormationRelations before, BotFormationRelations after)
        {
            for (int i = 0; i < before.contacts.Count; i++)
                for (int ri = 0; ri < before.contacts[i].Count; ri++)
                    if (before.contacts[i][ri] == true && after.contacts[i][ri] == false) return false;
            for (int i = 0; i < before.active.Count; i++)
                if (before.active[i] && !after.active[i]) return false;
            for (int i = 0; i < before.held.Count; i++)
                if (before.held[i] && !after.held[i]) return false;
            for (int i = 0; i < before.air.Count; i++)
                if (after.air[i] < before.air[i]) return false;
            for (int i = 0; i < before.healed.Count; i++)
                if (before.healed[i] && !after.healed[i]) return false;
            return true;
        }

        static bool Better(BotFormationRelations a, BotFormationRelations b)
        {
            for (int i = 0; i < a.rank.Length; i++)
                if (Math.Abs(a.rank[i] - b.rank[i]) > 1e-9) return a.rank[i] > b.rank[i];
            return false;
        }

        /// <summary>
        /// `refineFormationSteps`：用生产规划给出的合法落点改进一份布阵；保持输入顺序以稳定打平，
        /// 没有改进时返回原数组。纯医疗与召唤物不动；不在这里做演练。
        /// </summary>
        public static List<BotUnit> Refine(MatchBotModel model, List<BotUnit> original,
            Func<BotUnit, IEnumerable<BotUnit>> placements, int passes = 2)
        {
            if (passes < 0 || passes > 2) throw new RangeException("Formation passes must be 0..2");
            if (model == null || model.routes.Count == 0 || original.Count == 0 || passes == 0) return original;
            var units = new List<BotUnit>(original);
            bool changed = false;
            for (int pass = 0; pass < passes; pass++)
            {
                bool improved = false;
                for (int i = 0; i < units.Count; i++)
                {
                    var unit = units[i];
                    if (unit.kind == "token" || unit.heal || !Attacks(unit)) continue;
                    var occupied = new HashSet<string>(units.Where((_, j) => j != i).Select(u => u.key));
                    var before = Relations(model, units);
                    var best = unit;
                    BotFormationRelations bestScore = before;
                    foreach (var candidate in placements(unit) ?? Enumerable.Empty<BotUnit>())
                    {
                        if (candidate.uid != unit.uid || occupied.Contains(candidate.key)) continue;
                        units[i] = candidate;
                        var score = Relations(model, units);
                        units[i] = unit;
                        if (Preserves(before, score) && Better(score, bestScore)) { best = candidate; bestScore = score; }
                    }
                    if (!ReferenceEquals(best, unit)) { units[i] = best; improved = true; changed = true; }
                }
                if (!improved) break;
            }
            return changed ? units : original;
        }
    }

    /// <summary>`RangeError`（非法 passes）。</summary>
    public sealed class RangeException : Exception
    {
        public RangeException(string message) : base(message) { }
    }
}
