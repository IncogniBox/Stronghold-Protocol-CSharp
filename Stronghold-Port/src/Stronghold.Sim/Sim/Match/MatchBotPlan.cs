// Stronghold.Sim / Match/MatchBotPlan.cs
//
// 逐行移植自原工程 server/match/bot.js 的布阵规划（第 610 批）：
//   * `class Layout`——一处布阵的暴露模型价值；
//   * `supportedContact`——每一条来袭地面路线在接触点上都有队友火力支援；
//   * `planLayout` / `planLayoutSteps`——先阻挡、再按 DPS、最后治疗与其余，逐个挑最优（格, 朝向）；
//   * `planDir` / `REHEARSAL_VARIANTS` 常量。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`planLayout` 要读的一局（战场模型 + 机器人抽签）。</summary>
    public interface IMatchBotPlanHost : IMatchBotFieldHost
    {
        /// <summary>`m.rngBots()`（0..1）。</summary>
        double RngBots();
    }

    /// <summary>`planLayout` 的可选项（JS 的 `{ occupied, recOf }`）。</summary>
    public sealed class PlanLayoutOpts
    {
        public HashSet<string> occupied = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>`recOf(piece)`：这块棋子 / 召唤物按哪条记录取范围与位置类别。</summary>
        public Func<Dictionary<string, object>, Dictionary<string, object>> recOf;
        /// <summary>`holdTiles`（§37.74 停手方案的持有格；给了就替代身体格）。</summary>
        public HashSet<string> holdTiles;
    }

    /// <summary>`LayoutPlan`：uid → 格，另带 uid → 朝向（未规划时 RIGHT）。</summary>
    public sealed class LayoutPlan
    {
        public readonly Dictionary<double, string> positions = new Dictionary<double, string>();
        public readonly Dictionary<double, string> dirs = new Dictionary<double, string>();
        readonly List<double> dirOrder = new List<double>();
        /// <summary>`plan.lineup`（这份候选实际用的阵容；null = 默认阵容）。</summary>
        public HashSet<double> lineup;
        /// <summary>`plan.swaps`（被换下 uid, 换入 uid）。</summary>
        public List<(double outUid, double inUid)> swaps = new List<(double, double)>();

        public string Get(double uid) => positions.TryGetValue(uid, out var v) ? v : null;
        public void Set(double uid, string key) => positions[uid] = key;
        public void SetDir(double uid, string dir)
        {
            if (!dirs.ContainsKey(uid)) dirOrder.Add(uid);
            dirs[uid] = dir;
        }
        public string DirOf(double uid) => dirs.TryGetValue(uid, out var d) ? d : "RIGHT";
        /// <summary>按插入顺序（JS Map 的迭代顺序）。</summary>
        public IEnumerable<KeyValuePair<double, string>> DirEntries
            => dirOrder.Select(k => new KeyValuePair<double, string>(k, dirs[k]));
    }

    /// <summary>
    /// 一处布阵的暴露模型：每条来袭路线在每格停留 tileTime，加上阻挡者按住的时间；每格吃所有覆盖它的 DPS
    /// （飞行只吃对空）。价值 = Σρ n × (1 − e^(−暴露 / (kill × hp)))。
    /// </summary>
    public sealed class MatchBotLayout
    {
        public readonly MatchBotModel model;
        public readonly Dictionary<string, double> p;
        public List<BotUnit> units = new List<BotUnit>();
        /// <summary>§37.74：停手方案的持有格（替代首领身体）。</summary>
        public HashSet<string> holdTiles;

        public MatchBotLayout(MatchBotModel model, Dictionary<string, double> prms = null)
        {
            this.model = model;
            p = prms ?? MatchBot.LAYOUT_PARAMS;
        }

        // JS 里缺键是 undefined（算出来是 NaN），不是默认值
        double P(string k) => p.TryGetValue(k, out var v) ? v : double.NaN;

        public double Value()
        {
            var cover = new Dictionary<string, (double g, double a)>(StringComparer.Ordinal);
            var healCover = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var u in units)
            {
                foreach (var k in u.cover)
                {
                    cover.TryGetValue(k, out var e);
                    if (u.ground) e.g += u.dps;
                    if (u.air) e.a += u.dps;
                    cover[k] = e;
                    if (u.heal) healCover[k] = (healCover.TryGetValue(k, out var hc) ? hc : 0) + 1;
                }
            }
            var blockAt = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var u in units)
                if (u.block > 0 && model.ground.ContainsKey(u.key))
                    blockAt[u.key] = (blockAt.TryGetValue(u.key, out var b) ? b : 0) + u.block;
            double total = 0;
            foreach (var rt in model.routes)
            {
                double exp = 0, lastBlock = double.NegativeInfinity;
                for (int i = 0; i < rt.tiles.Count; i++)
                {
                    string k = rt.tiles[i];
                    double t = rt.tileTime + (i < 2 && rt.dwell != 0 ? rt.dwell : 0);
                    if (!rt.fly && blockAt.TryGetValue(k, out var blocks))
                    {
                        // 紧跟在另一个阻挡者后面只按住漏过去的；独立的一段再按住一次
                        bool fresh = i - lastBlock >= P("spread");
                        t += P("hold") * blocks * (fresh ? 1 : P("secondHold"))
                            * (1 + P("healHold") * Math.Min(2, healCover.TryGetValue(k, out var hc) ? hc : 0));
                        lastBlock = i;
                    }
                    if (cover.TryGetValue(k, out var c)) exp += t * (rt.fly ? c.a : c.g);
                }
                total += rt.n * (1 - DetMath.Exp(-exp / (P("kill") * rt.hp)));
            }
            // 站在路线上的远程单位会被打：每个这样的格一点惩罚
            foreach (var u in units)
                if (!(u.block > 0) && model.ground.TryGetValue(u.key, out var g))
                    total -= P("roadPenalty") * g.flow;
            // §37.61 身体模型：每名地面输出只要覆盖到首领身体就加 body × DPS（不饱和）
            var lead = model.lead;
            var bodyTiles = holdTiles ?? lead?.tiles;
            if (bodyTiles != null && P("body") > 0)
            {
                foreach (var u in units)
                {
                    if (!u.ground || !(u.dps > 0)) continue;
                    foreach (var k in u.cover)
                        if (bodyTiles.Contains(k)) { total += P("body") * u.dps; break; }
                }
            }
            // §37.64 十字打击：范围内相邻两名各扣一半，非阻挡者站那里再扣
            var strike = lead?.strike;
            if (strike != null && P("strike") > 0)
            {
                double Dps(BotUnit u) => Math.Max(u.dps, MatchBot.STRIKE_DPS_FLOOR);
                for (int i = 0; i < units.Count; i++)
                {
                    MatchBoard.ParseKey(units[i].key, out var ri, out var ci);
                    for (int j = i + 1; j < units.Count; j++)
                    {
                        if (!strike.Contains(units[i].key) && !strike.Contains(units[j].key)) continue;
                        MatchBoard.ParseKey(units[j].key, out var rj, out var cj);
                        if (Math.Abs(ri - rj) + Math.Abs(ci - cj) == 1)
                            total -= P("strike") * MatchBot.FA_BODY_WEIGHT * (Dps(units[i]) + Dps(units[j])) / 2;
                    }
                    if (P("strikeSafe") > 0 && !(units[i].block > 0) && strike.Contains(units[i].key))
                        total -= P("strikeSafe") * MatchBot.FA_BODY_WEIGHT * Dps(units[i]);
                }
            }
            return total;
        }
    }

    public static partial class MatchBot
    {
        // ---- §37.61 身体模型 / §37.64 十字打击 ----------------------------------------------------------------
        /// <summary>§37.61 每名打到首领身体的输出按 DPS 的多少计（身体模型）。</summary>
        public const double FA_BODY_WEIGHT = 0.005;
        /// <summary>§37.61 身体候选的数量。</summary>
        public const int FA_BODY_PLANS = 1;
        /// <summary>§37.64 十字打击范围内相邻两名的惩罚系数。</summary>
        public const double FA_STRIKE_PAIR = 1;
        public const double FA_STRIKE_SAFE = 0.5;
        /// <summary>§37.64 计入打击的 DPS 下限。</summary>
        public const double STRIKE_DPS_FLOOR = 150;

        /// <summary>排练比较的几个模型变体（第一个是默认规划）。</summary>
        public static readonly List<Dictionary<string, double>> REHEARSAL_VARIANTS =            new List<Dictionary<string, double>>
        {
            new Dictionary<string, double>(StringComparer.Ordinal),
            new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["spread"] = 3, ["secondHold"] = 0.2,
            },
            new Dictionary<string, double>(StringComparer.Ordinal) { ["hold"] = 2 },
            new Dictionary<string, double>(StringComparer.Ordinal) { ["hold"] = 8 },
            new Dictionary<string, double>(StringComparer.Ordinal) { ["kill"] = 3 },
        };

        /// <summary>一条规划里的朝向（没有方向的规划 ⇒ RIGHT）。</summary>
        public static string PlanDir(LayoutPlan plan, double uid) => plan?.DirOf(uid) ?? "RIGHT";

        /// <summary>每一条来袭地面路线在接触点上都有另一名地面输出覆盖（治疗不算）。</summary>
        static bool SupportedContact(MatchBotModel model, List<BotUnit> units, string key, BotUnit self = null)
        {
            if (!model.index.TryGetValue(key, out var list)) return true;
            foreach (var ri in list)
            {
                var rt = model.routes[ri[0]];
                if (rt.fly) continue;
                int prev = Math.Max(0, ri[1] - 1);
                bool ok = false;
                foreach (var ally in units)
                    if (!ReferenceEquals(ally, self) && ally.ground && ally.dps > 0
                        && ally.cover.Contains(key) && ally.cover.Contains(rt.tiles[prev]))
                    {
                        ok = true;
                        break;
                    }
                if (!ok) return false;
            }
            return true;
        }

        static bool AllZero(object raw)
        {
            if (raw is List<object> lo) return lo.All(v => Num(v) == 0);
            if (raw is double[] da) return da.All(v => v == 0);
            return false;
        }

        /// <summary>给 `pieces` 规划格与朝向：先阻挡、再按 DPS、最后治疗与其余。</summary>
        public static LayoutPlan PlanLayout(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> pieces, Dictionary<string, double> prms = null,
            PlanLayoutOpts opts = null)
        {
            opts = opts ?? new PlanLayoutOpts();
            var plan = new LayoutPlan();
            PlanLayoutSteps(m, ps, pieces, prms, opts, plan, null);
            return plan;
        }

        /// <summary>`planLayoutSteps` 的同步形态：每落下一块调用一次 `onPlaced`，最后填满 `plan`。</summary>
        public static void PlanLayoutSteps(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> pieces, Dictionary<string, double> prms,
            PlanLayoutOpts opts, LayoutPlan plan, Action onPlaced)
        {
            var model = Field(m, ps, prms != null && prms.TryGetValue("body", out var bodyW) && bodyW > 0);
            var map = ps.DeployMap();
            var pgd = ps.gd ?? m.Gd;
            var rec = opts.recOf ?? (p => Equals(Get(p, "kind"), "token")
                ? pgd.Token(Get(p, "id") as string)
                : RangeRec(ps, pgd.Chess(Get(p, "id") as string)));
            var layout = new MatchBotLayout(model, prms);
            layout.holdTiles = opts.holdTiles;
            int Rank(Dictionary<string, object> p)
            {
                var r = rec(p);
                return IsBlocker(r) ? 0 : IsHealer(r) ? 2 : 1;
            }
            int Cmp(Dictionary<string, object> a, Dictionary<string, object> b)
            {
                int d = Rank(a) - Rank(b);
                if (d != 0) return d;
                double dd = DpsOf(rec(b)) - DpsOf(rec(a));
                if (!double.IsNaN(dd) && dd != 0) return Math.Sign(dd);
                int dz = 0;
                if (m.Wave == null && IsHealer(rec(a)))
                    dz = ((Get(rec(b), "rangeGrid") as List<object>)?.Count ?? 0)
                        - ((Get(rec(a), "rangeGrid") as List<object>)?.Count ?? 0);
                if (dz != 0) return Math.Sign(dz);
                double du = Num(Get(a, "uid")) - Num(Get(b, "uid"));
                return double.IsNaN(du) ? 0 : Math.Sign(du);
            }
            var order = pieces.Select((p, i) => (p, i)).ToList();
            order.Sort((x, y) =>
            {
                int c = Cmp(x.p, y.p);
                return c != 0 ? c : x.i - y.i;
            });
            var taken = new HashSet<string>(opts.occupied ?? new HashSet<string>(StringComparer.Ordinal),
                StringComparer.Ordinal);
            foreach (var (p, _) in order)
            {
                var r0 = rec(p);
                if (r0 == null) continue;
                (string key, int r, int c, string dir)? best = null;
                double bestV = double.NegativeInfinity;
                bool isToken = Equals(Get(p, "kind"), "token");
                var within = isToken ? ps.SummonRange(p) : null;
                var without = isToken ? ps.SummonExcluded(p) : null;
                // 'all' 的近战记录（特性写着「可以放置于远程位」）：高台覆盖到路线时优先高台
                string cls = isToken
                    ? MatchBoard.PositionClass(r0)
                    : MatchBoard.PlaceClass(ps, pgd.Chess(Get(p, "id") as string) ?? r0);
                bool preferHigh = cls == "all" && MatchBoard.BasePositionClass(r0) == "melee";
                // 范围只有自己一格的阻挡者：先要路线上的格（满布阵时击杀估计会饱和，分不出格）
                var rg = Get(r0, "rangeGrid") as List<object>;
                bool preferRoad = IsBlocker(r0) && rg != null && rg.Count == 1 && AllZero(rg[0]);
                (string key, int r, int c, string dir)? bestHigh = null, bestRoad = null, bestSafe = null;
                double bestHighV = double.NegativeInfinity, bestRoadV = double.NegativeInfinity;
                double bestSafety = 0, bestSafeV = double.NegativeInfinity;
                double bestHealing = double.NegativeInfinity, bestNoise = double.NegativeInfinity;
                bool needsSupport = IsHealer(r0) && Or(Get(Get(r0, "stats"), "blockCnt"), 1) > 0;
                var healed = new HashSet<string>(layout.units.Where(u => u.heal).SelectMany(u => u.cover),
                    StringComparer.Ordinal);
                foreach (var pos in MatchBoard.LegalTiles(map, cls))
                {
                    int r = pos[0], c = pos[1];
                    string k = MatchBoard.TileKey(r, c);
                    if (taken.Contains(k) || (within != null && !within.Contains(k))
                        || (without != null && without.Contains(k))) continue;
                    double noise = m.RngBots() * 1e-6;
                    int safety = !needsSupport ? 0
                        : !model.ground.ContainsKey(k) ? 2
                        : SupportedContact(model, layout.units, k) ? 1 : 0;
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var dir in PLAN_DIRS)
                    {
                        var u = UnitOf(r0, k, r, c, dir, model);
                        // 同一组覆盖格在不同气流 ATK 系数下是不同的候选
                        string sig = MatchBoard.JsStr(u.atkMul) + "|"
                            + string.Join(" ", u.cover.OrderBy(x => x, StringComparer.Ordinal));
                        if (!seen.Add(sig)) continue;
                        layout.units.Add(u);
                        double value = layout.Value();
                        double v = value + noise
                            + AiPlan.PlanPlacementWeight(m.Round, ps, Get(p, "id") as string, r, c, dir, null, m.Gd);
                        layout.units.RemoveAt(layout.units.Count - 1);
                        if (v > bestV) { bestV = v; best = (k, r, c, dir); }
                        // Boss 回合：治疗优先补还没有被治疗覆盖的伤害
                        double healing = m.Wave != null ? 0
                            : layout.units.Sum(ally =>
                                u.cover.Contains(ally.key) && !healed.Contains(ally.key) ? ally.dps : 0);
                        double safeV = m.Wave != null ? v : value;
                        if (safety > 0 && (safety > bestSafety || (safety == bestSafety
                            && (safeV > bestSafeV || (safeV == bestSafeV && (healing > bestHealing
                                || (healing == bestHealing && noise > bestNoise)))))))
                        {
                            bestSafety = safety; bestSafeV = safeV; bestHealing = healing; bestNoise = noise;
                            bestSafe = (k, r, c, dir);
                        }
                        if (preferRoad && model.ground.ContainsKey(k) && v > bestRoadV)
                        {
                            bestRoadV = v; bestRoad = (k, r, c, dir);
                        }
                        if (preferHigh && map.TryGetValue(k, out var mcls) && mcls == "ranged"
                            && u.cover.Any(ck => model.ground.ContainsKey(ck)) && v > bestHighV)
                        {
                            bestHighV = v; bestHigh = (k, r, c, dir);
                        }
                    }
                }
                var pick = bestSafe ?? bestHigh ?? bestRoad ?? best;
                if (pick == null) continue;
                taken.Add(pick.Value.key);
                layout.units.Add(UnitOf(r0, pick.Value.key, pick.Value.r, pick.Value.c, pick.Value.dir, model));
                double uid = Num(Get(p, "uid"));
                plan.Set(uid, pick.Value.key);
                plan.SetDir(uid, pick.Value.dir);
                onPlaced?.Invoke();
            }
            // 伤害单位落完后，修掉「范围只有自己一格」的孤立守卫：满布阵的估计会饱和，看不出它把敌人挡在射程外
            foreach (var (p, _) in order)
            {
                double uid = Num(Get(p, "uid"));
                string key = plan.Get(uid);
                var r0 = rec(p);
                if (Equals(Get(p, "kind"), "token") || key == null || !IsBlocker(r0)) continue;
                var rg = Get(r0, "rangeGrid") as List<object>;
                if (rg == null || rg.Count != 1 || !AllZero(rg[0]) || !model.ground.ContainsKey(key)) continue;
                int index = layout.units.FindIndex(u => u.key == key);
                if (index < 0) continue;
                var unit = layout.units[index];
                bool Support(string k) => SupportedContact(model, layout.units, k, unit);
                if (Support(key)) continue;
                var bestUnit = unit;
                double bestV = layout.Value();
                var cls2 = MatchBoard.PlaceClass(ps, pgd.Chess(Get(p, "id") as string) ?? r0);
                foreach (var pos in MatchBoard.LegalTiles(map, cls2))
                {
                    string k = MatchBoard.TileKey(pos[0], pos[1]);
                    if (taken.Contains(k) || !model.ground.ContainsKey(k) || !Support(k)) continue;
                    var cand = UnitOf(r0, k, pos[0], pos[1], unit.dir, model);
                    layout.units[index] = cand;
                    double v = layout.Value();
                    layout.units[index] = unit;
                    if (v >= bestV) { bestUnit = cand; bestV = v; }
                }
                if (!ReferenceEquals(bestUnit, unit))
                {
                    taken.Remove(key);
                    taken.Add(bestUnit.key);
                    layout.units[index] = bestUnit;
                    plan.Set(uid, bestUnit.key);
                }
                onPlaced?.Invoke();
            }
        }

        // ---- §37.33 首领链条 / §37.74 闪烁首领的停手方案 ------------------------------------------------------

        /// <summary>§37.74 首领的数据里有闪现技能（卢西恩：「被阻挡时可以快速移动至其身后」）。</summary>
        public static bool LeaderBlinks(IMatchBotFieldHost m, MatchPlayerState ps)
        {
            var g = m.BossGroupOf(ps);
            var wave = g?.wave;
            var sp = (wave?.spawns ?? new List<object>()).OfType<Dictionary<string, object>>()
                .FirstOrDefault(s => (Get(s, "tag") as string) == "boss");
            var er = sp != null ? m.Gd.Enemy(Get(sp, "enemyKey") as string) : null;
            return er != null && (Get(er, "skills") as List<object> ?? new List<object>())
                .Any(s => Equals(Get(s, "prefabKey"), "blink"));
        }

        /// <summary>首领走的那条地面路线上，从 `key` 往回看它来的方向。</summary>
        static string FacingOn(List<string> tiles, string key)
        {
            int i = tiles.IndexOf(key);
            string prev = tiles[Math.Max(0, i - 1)];
            MatchBoard.ParseKey(key, out var r, out var c);
            MatchBoard.ParseKey(prev, out var pr, out var pc);
            return pr > r ? "UP" : pr < r ? "DOWN" : pc < c ? "LEFT" : "RIGHT";
        }

        /// <summary>
        /// §37.33 [ASSUMED] 首领链条：阻挡者放在首领路线经过最多的连续格上、迎着它来的方向，其余单位重新瞄准这些格。
        /// 只有首领场、且没有更合适的默认布阵时用；演练按首领伤害取舍。
        /// </summary>
        public static LayoutPlan LeaderChainPlan(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, LayoutPlan basePlan)
        {
            if (m.Wave != null || m.Round != m.Gd.BossRound || m.BossGroupOf(ps) == null || basePlan == null)
                return null;
            var model = Field(m, ps);
            var lead = model.routes.FirstOrDefault(rt => !rt.fly && rt.dwell > 0);
            if (lead == null || lead.tiles.Count < 2) return null;
            var pgd = ps.gd ?? m.Gd;
            var deployMap = ps.DeployMap();
            var recs = new Dictionary<double, Dictionary<string, object>>();
            foreach (var p in chosen)
            {
                double uid = Num(Get(p, "uid"));
                recs[uid] = Equals(Get(p, "kind"), "chess")
                    ? RangeRec(ps, pgd.Chess(Get(p, "id") as string))
                    : Equals(Get(p, "kind"), "token") ? pgd.Token(Get(p, "id") as string) : null;
            }
            string ClassOf(Dictionary<string, object> p)
                => Equals(Get(p, "kind"), "chess")
                    ? MatchBoard.PlaceClass(ps, pgd.Chess(Get(p, "id") as string))
                    : MatchBoard.PositionClass(recs[Num(Get(p, "uid"))]);
            var melee = new HashSet<string>(MatchBoard.LegalTiles(deployMap, "melee")
                .Select(rc => MatchBoard.TileKey(rc[0], rc[1])), StringComparer.Ordinal);
            var visits = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var k in lead.tiles) visits[k] = (visits.TryGetValue(k, out var v) ? v : 0) + 1;
            var order = new List<string>();
            foreach (var k in lead.tiles)
                if (melee.Contains(k) && !order.Contains(k)) order.Add(k);
            var blockers = chosen.Where(p => Equals(Get(p, "kind"), "chess")
                && IsBlocker(recs[Num(Get(p, "uid"))]) && ClassOf(p) != "ranged").ToList();
            int n = Math.Min(blockers.Count, order.Count);
            if (n == 0) return null;
            int bestAt = 0;
            double best = -1;
            for (int i = 0; i + n <= order.Count; i++)
            {
                double v = 0;
                for (int j = i; j < i + n; j++) v += visits[order[j]];
                if (v > best) { best = v; bestAt = i; }
            }
            var chain = order.Skip(bestAt).Take(n).ToList();
            var plan = new LayoutPlan();
            var taken = new HashSet<string>(StringComparer.Ordinal);
            void Put(Dictionary<string, object> p, string key, string dir)
            {
                double uid = Num(Get(p, "uid"));
                plan.Set(uid, key);
                plan.SetDir(uid, dir);
                taken.Add(key);
            }
            for (int i = 0; i < n; i++) Put(blockers[i], chain[i], FacingOn(lead.tiles, chain[i]));
            var want = new HashSet<string>(chain, StringComparer.Ordinal);
            foreach (var p in chosen)
            {
                double uid = Num(Get(p, "uid"));
                if (plan.positions.ContainsKey(uid)) continue;
                var rec = recs[uid];
                (string key, string dir)? pick = null;
                double score = -1;
                if (rec != null)
                    foreach (var pos in MatchBoard.LegalTiles(deployMap, ClassOf(p)))
                    {
                        string key = MatchBoard.TileKey(pos[0], pos[1]);
                        if (taken.Contains(key)) continue;
                        foreach (var dir in PLAN_DIRS)
                        {
                            var u = UnitOf(rec, key, pos[0], pos[1], dir, model);
                            double hit = u.cover.Count(k => want.Contains(k));
                            // 平局保留默认布阵的格与朝向
                            double v = hit * 2 + (basePlan.Get(uid) == key && PlanDir(basePlan, uid) == dir ? 1 : 0);
                            if (v > score) { score = v; pick = (key, dir); }
                        }
                    }
                if (pick == null)
                {
                    string key = basePlan.Get(uid);
                    if (key == null || taken.Contains(key)) return null;
                    pick = (key, PlanDir(basePlan, uid));
                }
                Put(p, pick.Value.key, pick.Value.dir);
            }
            return plan;
        }

        /// <summary>
        /// §37.74 [ASSUMED] 闪烁首领的停手方案：阻挡者放在最靠近死路的近战路径格上（密排 / 隔一格），
        /// 其余单位用身体项规划在这些格与相邻路径格上（首领会在约 0.7 格处被截住），不吃路线惩罚。
        /// </summary>
        public static List<LayoutPlan> LeaderHoldPlans(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen)
        {
            var outp = new List<LayoutPlan>();
            if (m.Wave != null || m.Round != m.Gd.BossRound || !LeaderBlinks(m, ps)) return outp;
            var pgd = ps.gd ?? m.Gd;
            var model = Field(m, ps);
            var lead = model.routes.FirstOrDefault(rt => !rt.fly && rt.lead);
            if (lead == null || lead.tiles.Count < 3) return outp;
            var T = lead.tiles;
            var ends = new List<string>();
            for (int i = 1; i + 1 < T.Count; i++)
                if (T[i - 1] == T[i + 1] && !ends.Contains(T[i])) ends.Add(T[i]);
            if (ends.Count == 0) return outp;
            var deployMap = ps.DeployMap();
            var melee = new HashSet<string>(MatchBoard.LegalTiles(deployMap, "melee")
                .Select(rc => MatchBoard.TileKey(rc[0], rc[1])), StringComparer.Ordinal);
            var recs = new Dictionary<double, Dictionary<string, object>>();
            foreach (var p in chosen)
            {
                double uid = Num(Get(p, "uid"));
                recs[uid] = Equals(Get(p, "kind"), "chess")
                    ? RangeRec(ps, pgd.Chess(Get(p, "id") as string))
                    : Equals(Get(p, "kind"), "token") ? pgd.Token(Get(p, "id") as string) : null;
            }
            string ClassOf(Dictionary<string, object> p)
                => Equals(Get(p, "kind"), "chess")
                    ? MatchBoard.PlaceClass(ps, pgd.Chess(Get(p, "id") as string))
                    : MatchBoard.PositionClass(recs[Num(Get(p, "uid"))]);
            double BlockCnt(Dictionary<string, object> p)
                => Or(Get(Get(recs[Num(Get(p, "uid"))], "stats"), "blockCnt"), 1);
            var blockers = chosen.Where(p => Equals(Get(p, "kind"), "chess")
                    && IsBlocker(recs[Num(Get(p, "uid"))]) && ClassOf(p) != "ranged")
                .Select((p, i) => (p, i)).ToList();
            blockers.Sort((a, b) =>
            {
                double d = BlockCnt(b.p) - BlockCnt(a.p);
                if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                return !double.IsNaN(du) && du != 0 ? Math.Sign(du) : a.i - b.i;
            });
            if (blockers.Count == 0) return outp;
            // 路径当图：相邻路线格相连；从第一个死路做 BFS 距离
            var adj = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < T.Count; i++)
            {
                if (T[i] == T[i + 1]) continue;
                if (!adj.ContainsKey(T[i])) adj[T[i]] = new List<string>();
                if (!adj.ContainsKey(T[i + 1])) adj[T[i + 1]] = new List<string>();
                adj[T[i]].Add(T[i + 1]);
                adj[T[i + 1]].Add(T[i]);
            }
            var dist = new Dictionary<string, double>(StringComparer.Ordinal) { [ends[0]] = 0 };
            var queue = new List<string> { ends[0] };
            while (queue.Count > 0)
            {
                string k = queue[0];
                queue.RemoveAt(0);
                foreach (var nb in adj.TryGetValue(k, out var list) ? list : new List<string>())
                    if (!dist.ContainsKey(nb)) { dist[nb] = dist[k] + 1; queue.Add(nb); }
            }
            var near = dist.Keys.Where(melee.Contains).Select((k, i) => (k, i)).ToList();
            near.Sort((a, b) =>
            {
                double d = dist[a.k] - dist[b.k];
                if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                int ia = T.IndexOf(a.k), ib = T.IndexOf(b.k);
                return ia != ib ? ia - ib : a.i - b.i;
            });
            foreach (var spaced in new[] { false, true })
            {
                var chain = (spaced ? near.Where(x => dist[x.k] % 2 == 0) : near)
                    .Select(x => x.k).Take(blockers.Count).ToList();
                if (chain.Count == 0) continue;
                var plan = new LayoutPlan();
                for (int i = 0; i < chain.Count; i++)
                {
                    double uid = Num(Get(blockers[i].p, "uid"));
                    plan.Set(uid, chain[i]);
                    plan.SetDir(uid, FacingOn(T, chain[i]));
                }
                var hold = new HashSet<string>(chain, StringComparer.Ordinal);
                foreach (var k in chain)
                    foreach (var nb in adj.TryGetValue(k, out var list) ? list : new List<string>()) hold.Add(nb);
                var rest = chosen.Where(p => !plan.positions.ContainsKey(Num(Get(p, "uid")))).ToList();
                var prms = new Dictionary<string, double>(LAYOUT_PARAMS, StringComparer.Ordinal)
                {
                    ["roadPenalty"] = 0, ["body"] = FA_BODY_WEIGHT,
                };
                var sub = PlanLayout(m, ps, rest, prms, new PlanLayoutOpts
                {
                    occupied = new HashSet<string>(chain, StringComparer.Ordinal),
                    holdTiles = hold,
                });
                foreach (var kv in sub.positions)
                {
                    plan.Set(kv.Key, kv.Value);
                    plan.SetDir(kv.Key, PlanDir(sub, kv.Key));
                }
                outp.Add(plan);
            }
            return outp;
        }
    }
}
