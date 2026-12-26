// Stronghold.Sim / Match/MatchBotLineup.cs
//
// 逐行移植自原工程 server/match/bot.js 的阵容评估（第 613 批）：
//   * `lineupScore`——一组上场棋子的分数（棋子价值 + 激活的盟约 + 组成）；
//   * `chooseLineup`——最多 deployCap 块：按价值贪心做种子，再做换人爬山。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`chooseLineup` 的结果：上场集、板凳、分数。</summary>
    public sealed class BotLineup
    {
        public List<Dictionary<string, object>> set = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> bench = new List<Dictionary<string, object>>();
        public double score;
    }

    public static partial class MatchBot
    {
        /// <summary>focus 盟约每位上场成员的价值（到下一个阈值也算数）。</summary>
        public const double FOCUS_MEMBER = 4;
        /// <summary>0.4 `CORE_TOP_TIER`：核心盟约到第二档以上的额外阵容价值。</summary>
        const double CORE_TOP_TIER = 30;
        /// <summary>0.4 `TOP_ABOVE_CAP`：顶层阈值超过部署上限的核心盟约（如炎 9）到顶时的额外价值。</summary>
        const double TOP_ABOVE_CAP = 60;
        /// <summary>0.4 §37.40 治疗下限：从第 5 回合起，单人阵容给第一个 / 第二个治疗加分。</summary>
        const int HEAL_FROM = 5;
        const double HEAL_FIRST = 16;
        const double HEAL_SECOND = 6;

        /// <summary>用一组临时的棋盘 / 手牌算盟约（`computeBonds(gd, { board, hand, layers, bondCountBonus })`）。</summary>
        static Dictionary<string, object> BondsOf(MatchPlayerState ps, IMatchGameData gd,
            List<Dictionary<string, object>> set, int handSlots)
        {
            var trial = new MatchPlayerState { m = ps.m, gd = gd };
            for (int i = 0; i < set.Count; i++) trial.board.Set("x" + i, set[i]);
            var inSet = new HashSet<double>(set.Select(p => Num(Get(p, "uid"), double.NaN)));
            var hand = new List<Dictionary<string, object>>();
            foreach (var p in ps.hand)
                if (p != null && !inSet.Contains(Num(Get(p, "uid"), double.NaN))) hand.Add(p);
            // arrangeSteps 在部署前把没选上的棋盘棋收回手牌（手牌没位置时卖掉）
            foreach (var p in ps.board.Values
                .Where(p => p != null && Equals(Get(p, "kind"), "chess")
                    && !inSet.Contains(Num(Get(p, "uid"), double.NaN)))
                .Take(handSlots))
                hand.Add(p);
            trial.hand = hand;
            trial.layers = ps.layers;
            trial.bondCountBonus = ps.bondCountBonus;
            return MatchBondsMeta.ComputeBonds(gd, trial);
        }

        /// <summary>一组上场棋子的分数：棋子价值 + 盟约（成员数 / 层数 / 阈值）+ 组成（阻挡 / 对空 / 治疗上限）。</summary>
        public static double LineupScore(IMatchBotBuyHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> set, BotBuyContext ctx, int? handSlots = null)
        {
            var gd = ps.gd ?? m.Gd;
            int slots = handSlots ?? MatchBoard.CountFree(ps.hand.Cast<object>().ToList());
            var bonds = BondsOf(ps, gd, set, slots);
            double v = 0;
            foreach (var p in set) v += UnitBase(m, p, ctx);
            foreach (var kv in bonds)
            {
                string id = kv.Key;
                var b = kv.Value as Dictionary<string, object>;
                double count = Num(Get(b, "count"));
                // 每位上场的 focus 成员都在往下一个阈值上算（只换一个人到不了 6 人档）
                if (id == ctx.focus)
                {
                    var bond = gd.Bond(id);
                    var th = Get(bond, "thresholds") as List<object>;
                    double top = th != null && th.Count > 0 ? Num(th[th.Count - 1]) : 3;
                    v += FOCUS_MEMBER * Math.Min(count, top);
                }
                double tier = Num(Get(b, "tier"));
                if (tier == 0) continue;
                var bond2 = gd.Bond(id);
                bool core = Truthy(Get(bond2, "isCore"));
                double w = core ? 14 : 9;
                v += tier * w + Math.Min(12, Num(Get(b, "layers")) * 0.1) + (id == ctx.focus ? 6 : 0)
                    + (core && tier >= 2 ? CORE_TOP_TIER : 0);
                // §37.43：顶层阈值超过部署上限的核心盟约（如炎 9）到顶时比多一档更值
                if (core && (Get(bond2, "thresholds") as List<object>) is List<object> ths && ths.Count > 0
                    && tier == ths.Count && Num(ths[ths.Count - 1]) > ps.DeployCap) v += TOP_ABOVE_CAP;
            }
            int blockers = 0, air = 0, healers = 0;
            foreach (var p in set)
            {
                var c = gd.Chess(Get(p, "id") as string);
                if (IsBlocker(c)) blockers++;
                if (HitsFly(c)) air++;
                if (IsHealer(c)) healers++;
            }
            // 最终攻势的伤害阵容不看阻挡 / 单人治疗项（很少漏怪）
            bool damage = ctx.faDps > 0;
            if (!damage) v -= Math.Max(0, Math.Min(2, ctx.roles.blockers) - blockers) * 15;
            if (ctx.fly > 0 && ctx.roles.antiAir > 0 && air == 0) v -= 12;
            v -= Math.Max(0, healers - 2) * 10;
            // §37.40：单人对局从第 5 回合起阵容给第一个治疗 / 第 9 回合起第二个治疗加分
            if (m.Round >= HEAL_FROM && m.IsSolo && !damage)
                v += Math.Min(healers, 1) * HEAL_FIRST + (healers >= 2 && m.Round >= 9 ? HEAL_SECOND : 0);
            return v;
        }

        /// <summary>最多 `deployCap` 块已拥有棋子的最优上场集：价值贪心做种子 + 换人爬山。</summary>
        public static BotLineup ChooseLineup(IMatchBotBuyHost m, MatchPlayerState ps, BotBuyContext ctx)
        {
            var gd = ps.gd ?? m.Gd;
            var all = ps.AllChess();
            int cap = Math.Min(ps.DeployCap, all.Count);
            var values = new Dictionary<Dictionary<string, object>, double>();
            foreach (var p in all) values[p] = PieceValue(m, ps, p, ctx);
            var seed = all.Select((p, i) => (p, i)).ToList();
            seed.Sort((x, y) =>
            {
                double d = values[y.p] - values[x.p];
                if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                double du = Num(Get(x.p, "uid")) - Num(Get(y.p, "uid"));
                if (!double.IsNaN(du) && du != 0) return Math.Sign(du);
                return x.i - y.i;
            });
            var best = ClimbLineup(m, ps, ctx, seed.Take(cap).Select(x => x.p).ToList(),
                seed.Skip(cap).Select(x => x.p).ToList());
            // §35.62：核心盟约整档做种子（一次换一个人到不了 6 人档）；§37.43 顶层超过部署上限时从调和 + 成员起步
            foreach (var id in gd.BondIds)
            {
                var bond = gd.Bond(id);
                if (bond == null || !Truthy(Get(bond, "isCore")) || BondUnavailable(gd, m.BondPlayable, id)
                    || !(Get(bond, "thresholds") is List<object> thresholds)) continue;
                var members = new List<Dictionary<string, object>>();
                var bases = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in seed.Select(x => x.p))
                {
                    string baseId = gd.BaseIdOf(Get(p, "id") as string);
                    if (baseId == null || !bases.Add(baseId)) continue;
                    var c = gd.Chess(Get(p, "id") as string);
                    if (!(Get(c, "bonds") as List<object> ?? new List<object>()).Contains(id)) continue;
                    members.Add(p);
                }
                double top = thresholds.Count > 0 ? Num(thresholds[thresholds.Count - 1]) : 0;
                var mani = top > cap
                    ? seed.Select(x => x.p).FirstOrDefault(p =>
                        (Get(gd.Chess(Get(p, "id") as string), "bonds") as List<object> ?? new List<object>())
                            .Any(b => b is string bb && Equals(Get(gd.Bond(bb), "activeType"), "MANI")))
                    : null;
                double need = mani != null
                    ? top - 1 - (MatchBondsMeta.PieceBonds(gd, mani, ps.m?.Rules).Contains(id) ? 1 : 0) : 0;
                if (mani != null && need >= 1 && need + 1 <= cap && members.Count >= need)
                {
                    var pick = new List<Dictionary<string, object>> { mani };
                    pick.AddRange(members.Take((int)need));
                    var inPick = new HashSet<double>(pick.Select(p => Num(Get(p, "uid"), double.NaN)));
                    var start = pick.Concat(seed.Select(x => x.p)
                        .Where(p => !inPick.Contains(Num(Get(p, "uid"), double.NaN)))).Take(cap).ToList();
                    var used = new HashSet<double>(start.Select(p => Num(Get(p, "uid"), double.NaN)));
                    var run = ClimbLineup(m, ps, ctx, start,
                        seed.Select(x => x.p).Where(p => !used.Contains(Num(Get(p, "uid"), double.NaN))).ToList());
                    if (run.score > best.score + 0.5) best = run;
                }
                var thresholdsAtCap = thresholds.Where(x => Num(x) > 3 && Num(x) <= Math.Min(cap, members.Count)).ToList();
                if (thresholdsAtCap.Count == 0) continue;
                int t = (int)Num(thresholdsAtCap[thresholdsAtCap.Count - 1]);
                var core = new HashSet<double>(members.Take(t).Select(p => Num(Get(p, "uid"), double.NaN)));
                var seedStart = members.Take(t).Concat(seed.Select(x => x.p)
                    .Where(p => !core.Contains(Num(Get(p, "uid"), double.NaN)))).Take(cap).ToList();
                var seedUsed = new HashSet<double>(seedStart.Select(p => Num(Get(p, "uid"), double.NaN)));
                var seedRun = ClimbLineup(m, ps, ctx, seedStart,
                    seed.Select(x => x.p).Where(p => !seedUsed.Contains(Num(Get(p, "uid"), double.NaN))).ToList());
                if (seedRun.score > best.score + 0.5) best = seedRun;
            }
            return best;
        }

        /// <summary>`climbLineup`：从给定上场集 / 板凳出发，一次换一个人爬山（最多 12 轮）。</summary>
        static BotLineup ClimbLineup(IMatchBotBuyHost m, MatchPlayerState ps, BotBuyContext ctx,
            List<Dictionary<string, object>> set0, List<Dictionary<string, object>> bench0)
        {
            var set = new List<Dictionary<string, object>>(set0);
            var bench = new List<Dictionary<string, object>>(bench0);
            double score = LineupScore(m, ps, set, ctx);
            // 完全相同的棋子（同干员同装备 —— 盟约可能挂在装备对上）分数一样：只试第一个
            string Sig(Dictionary<string, object> p)
                => (Get(p, "id") as string) + "|"
                    + string.Join("+", (Get(p, "items") as List<object> ?? new List<object>())
                        .Select(it => Get(it, "id") as string).OrderBy(x => x, StringComparer.Ordinal));
            for (int iter = 0; iter < 12 && bench.Count > 0; iter++)
            {
                (int i, int j, double s)? best = null;
                var tried = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < bench.Count; j++)
                {
                    string sj = Sig(bench[j]);
                    if (!tried.Add(sj)) continue;
                    for (int i = 0; i < set.Count; i++)
                    {
                        if (Sig(set[i]) == sj) continue;
                        var trial = new List<Dictionary<string, object>>(set);
                        trial[i] = bench[j];
                        double s = LineupScore(m, ps, trial, ctx);
                        bool better = s > score + 0.5;
                        if (better)
                        {
                            if (best == null) better = true;
                            else if (s > best.Value.s) better = true;
                            else if (s == best.Value.s
                                && (i < best.Value.i || (i == best.Value.i && j < best.Value.j))) better = true;
                            else better = false;
                        }
                        if (better) best = (i, j, s);
                    }
                }
                if (best == null) break;
                var outPiece = set[best.Value.i];
                set[best.Value.i] = bench[best.Value.j];
                bench[best.Value.j] = outPiece;
                score = best.Value.s;
            }
            return new BotLineup { set = set, bench = bench, score = score };
        }

        /// <summary>板凳上限：上场阵容之外最多留下的备用棋子数（对子优先；合作局 4，单人 6）。</summary>
        public const int BENCH_BUDGET = 6;
        public const int COOP_BENCH_BUDGET = 4;
        /// <summary>0.4 `CORE_KEEP_OWNED`：核心盟约已有这么多不同成员时，板凳成员不当废件卖。</summary>
        const int CORE_KEEP_OWNED = 4;

        /// <summary>
        /// 备战开始时卖掉既不进阵容也不为任何东西做铺垫的板凳棋（还能合成的对子 / focus 盟约 / 精锐 / ≤6 回合的两份）——
        /// 它们只挡合成；退回的钱能买更多。板凳保留至多 `BENCH_BUDGET` 块。
        /// </summary>
        public static void SellJunk(IMatchBotBuyHost m, MatchPlayerState ps, IBotPolicy policy = null)
        {
            var ctx = BuyContext(m, ps, policy);
            var lefts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in m.PoolLefts(ps) ?? Enumerable.Empty<KeyValuePair<string, int>>())
                lefts[kv.Key] = kv.Value;
            var lineup = ChooseLineup(m, ps, ctx);
            var keep = new List<(Dictionary<string, object> p, double v)>();
            var junk = new List<(Dictionary<string, object> p, double v)>();
            foreach (var p in lineup.bench)
            {
                // §37.69 杰西卡座位最后一份谢拉格不卖；§37.71 计划保护的不卖
                if (PagerKeeps(m, ps, p) || AiEconomy.PlanProtected(m.Gd, m.Round, ps, p)) continue;
                var c = m.Gd.Chess(Get(p, "id") as string);
                if (c == null) continue;
                string id = Get(p, "id") as string;
                string baseId = m.Gd.BaseIdOf(id);
                bool golden = Truthy(Get(c, "isGolden"));
                int copies = golden ? 0 : (ctx.copies.TryGetValue(baseId, out var cp) ? cp : 0);
                // 一对棋子的第三份还可能出现（合并的奖励对任何对子都值）
                bool pairLive = copies + 1 >= MergeNeed(m, baseId)
                    && ((lefts.TryGetValue(baseId, out var lf) ? lf : 0) > 0 || !m.PoolHas(ps, baseId));
                // [ASSUMED] §35.62：核心盟约已有 ≥4 名不同成员时，板凳成员不当废件卖
                bool coreReady = (Get(c, "bonds") as List<object> ?? new List<object>()).Any(b =>
                    b is string bid && Truthy(Get(m.Gd.Bond(bid), "isCore"))
                    && (ctx.owned.counts.TryGetValue(bid, out var on) ? on : 0) >= CORE_KEEP_OWNED);
                // §37.71：计划点名要卖的按废件处理
                bool sold = AiPlan.PlanSells(m.Round, ps, id);
                bool useful = !sold && (golden || pairLive || ctx.keep.Contains(baseId) || coreReady
                    || (copies >= 2 && m.Round <= 6));
                double v = PieceValue(m, ps, p, ctx) + (sold ? 0 : pairLive ? 150 : useful ? 100 : 0);
                (useful ? keep : junk).Add((p, v));
            }
            var all = keep.Concat(junk).Select((e, i) => (e.p, e.v, i)).ToList();
            all.Sort((a, b) =>
            {
                double d = b.v - a.v;
                if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                return a.i - b.i;
            });
            int budget = m.IsSolo ? BENCH_BUDGET : COOP_BENCH_BUDGET;
            for (int i = budget; i < all.Count; i++)
            {
                var p = all[i].p;
                TryDo(() => ps.Sell(Num(Get(p, "uid"), -1)));
            }
            for (int i = 0; i < junk.Count && i < 4; i++)
                if (m.Round >= 5 && ps.Find(Num(Get(junk[i].p, "uid"), -1)) != null)
                {
                    var p = junk[i].p;
                    TryDo(() => ps.Sell(Num(Get(p, "uid"), -1)));
                }
        }

        /// <summary>满阵容时多一份这条干员的上场增益：当前阵容里逐格换进去取最好的分数差。</summary>
        public static double LineupGain(IMatchBotBuyHost m, MatchPlayerState ps, string id,
            BotBuyContext ctx, BotLineup cur)
        {
            var probe = KitShared.M("uid", -1.0, "kind", "chess", "id", id, "items", new List<object>());
            double best = cur.score;
            int slots = Math.Max(0, MatchBoard.CountFree(ps.hand.Cast<object>().ToList()) - 1);
            for (int i = 0; i < cur.set.Count; i++)
            {
                var trial = new List<Dictionary<string, object>>(cur.set);
                trial[i] = probe;
                best = Math.Max(best, LineupScore(m, ps, trial, ctx, slots));
            }
            return best - cur.score;
        }

        // ---- 0.4 §37.62 / §37.63 / §37.37 的候选阵容 -----------------------------------------------------------

        /// <summary>一个与默认阵容不同的候选：阵容、换进来的棋子、以及（被换下 uid, 换入 uid）的交换表。</summary>
        public sealed class BotLineupDiff
        {
            public List<Dictionary<string, object>> set = new List<Dictionary<string, object>>();
            public List<Dictionary<string, object>> ins = new List<Dictionary<string, object>>();
            public List<(double outUid, double inUid)> swaps = new List<(double, double)>();
        }

        /// <summary>`context` 的副本，只改 `faDps` / `coopDps`。</summary>
        static BotBuyContext CloneContext(BotBuyContext src, double faDps, double coopDps)
            => new BotBuyContext
            {
                ps = src.ps, owned = src.owned, focus = src.focus, second = src.second, keep = src.keep,
                copies = src.copies, pairs = src.pairs, roles = src.roles, fly = src.fly, model = src.model,
                mateBonds = src.mateBonds, faDps = faDps, coopDps = coopDps, policy = src.policy,
            };

        /// <summary>`benchSwaps`：每块板凳（同 key 只取一块）换掉损失最小的上场棋，按分数从高到低。</summary>
        static List<(double s, List<Dictionary<string, object>> set, double outUid, Dictionary<string, object> inPiece)>
            BenchSwaps(IMatchBotBuyHost m, MatchPlayerState ps, BotBuyContext ctx,
                List<Dictionary<string, object>> chosen, List<Dictionary<string, object>> bench,
                Func<Dictionary<string, object>, string> key = null, bool skipSame = false)
        {
            key = key ?? (q => Get(q, "id") as string);
            var cands = new List<(double s, List<Dictionary<string, object>> set, double outUid, Dictionary<string, object> inPiece)>();
            var seenIn = new HashSet<string>(StringComparer.Ordinal);
            foreach (var q in bench)
            {
                if (!seenIn.Add(key(q))) continue;
                double? bestS = null;
                List<Dictionary<string, object>> bestSet = null;
                double bestOut = 0;
                for (int i = 0; i < chosen.Count; i++)
                {
                    if (!Equals(Get(chosen[i], "kind"), "chess")) continue;
                    if (skipSame && key(chosen[i]) == key(q)) continue;
                    var trial = new List<Dictionary<string, object>>(chosen);
                    trial[i] = q;
                    double sc = LineupScore(m, ps, trial, ctx);
                    if (bestS == null || sc > bestS.Value)
                    {
                        bestS = sc;
                        bestSet = trial;
                        bestOut = Num(Get(chosen[i], "uid"));
                    }
                }
                if (bestS != null) cands.Add((bestS.Value, bestSet, bestOut, q));
            }
            cands.Sort((a, b) =>
            {
                double d = b.s - a.s;
                if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                double du = Num(Get(a.inPiece, "uid")) - Num(Get(b.inPiece, "uid"));
                if (!double.IsNaN(du) && du != 0) return Math.Sign(du);
                return 0;
            });
            return cands;
        }

        /// <summary>`lineupDiffs`：与 `chosen` 及彼此都不同的阵容（含换进来的棋子与交换表）。</summary>
        static List<BotLineupDiff> LineupDiffs(List<Dictionary<string, object>> chosen,
            List<List<Dictionary<string, object>>> sets, Func<List<Dictionary<string, object>>, string> sig = null)
        {
            if (sig == null)
                sig = set => string.Join(",", set.Select(p => Num(Get(p, "uid")))
                    .OrderBy(x => x).Select(x => MatchBoard.JsStr(x)));
            var inSet = new HashSet<double>(chosen.Select(p => Num(Get(p, "uid"))));
            var seen = new HashSet<string>(StringComparer.Ordinal) { sig(chosen) };
            var outp = new List<BotLineupDiff>();
            foreach (var set in sets)
            {
                string s = sig(set);
                if (!seen.Add(s)) continue;
                var inNew = new HashSet<double>(set.Select(p => Num(Get(p, "uid"))));
                var outs = chosen.Where(p => !inNew.Contains(Num(Get(p, "uid")))).ToList();
                var ins = set.Where(p => !inSet.Contains(Num(Get(p, "uid")))).ToList();
                var diff = new BotLineupDiff { set = set, ins = ins };
                for (int i = 0; i < outs.Count && i < ins.Count; i++)
                    diff.swaps.Add((Num(Get(outs[i], "uid")), Num(Get(ins[i], "uid"))));
                outp.Add(diff);
            }
            return outp;
        }

        /// <summary>[ASSUMED] §37.37 最终攻势的换人阵容：4 阶以上的板凳 / 精锐最多换两块上场（最好的先）。</summary>
        public static List<BotLineupDiff> FaLineups(IMatchBotBuyHost m, int round, MatchPlayerState ps,
            BotBuyContext ctx, List<Dictionary<string, object>> chosen)
        {
            if (m.Wave != null || round != m.Gd.BossRound) return new List<BotLineupDiff>();
            var gd = ps.gd ?? m.Gd;
            var inSet = new HashSet<double>(chosen.Select(p => Num(Get(p, "uid"))));
            var bench = ps.AllChess().Where(p =>
            {
                if (inSet.Contains(Num(Get(p, "uid")))) return false;
                var loc = ps.Find(Num(Get(p, "uid")));
                if (loc != null && Equals(Get(loc, "area"), "board")) return false;
                string id = Get(p, "id") as string;
                return gd.TierOf(id) >= 4 || gd.IsGolden(id);
            }).ToList();
            var diffs = new List<BotLineupDiff>();
            foreach (var c in BenchSwaps(m, ps, ctx, chosen, bench).Take(2))
                diffs.Add(new BotLineupDiff
                {
                    set = c.set,
                    ins = c.set.Where(p => !inSet.Contains(Num(Get(p, "uid")))).ToList(),
                    swaps = new List<(double, double)> { (c.outUid, Num(Get(c.inPiece, "uid"))) },
                });
            return diffs;
        }

        /// <summary>[ASSUMED] §37.62 最终攻势按伤害重选的阵容（权重 1 / 3）。</summary>
        public static List<BotLineupDiff> FaDamageLineups(IMatchBotBuyHost m, int round, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, BotBuyContext ctx)
        {
            if (m.Wave != null || round != m.Gd.BossRound || m.BossGroupOf(ps) == null || ctx.model == null)
                return new List<BotLineupDiff>();
            var sets = new[] { 1.0, 3.0 }
                .Select(w => ChooseLineup(m, ps, CloneContext(ctx, w, 0)).set).ToList();
            return LineupDiffs(chosen, sets);
        }

        /// <summary>[ASSUMED] §37.63 合作局第 5–13 回合的备选阵容（按伤害重选 + 最好的两处换人）。</summary>
        public static List<BotLineupDiff> CoopAltLineups(IMatchBotBuyHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, BotBuyContext ctx)
        {
            if (m.IsSolo || m.Wave == null || m.Round < 5 || m.Round > 13 || ctx.model == null)
                return new List<BotLineupDiff>();
            var inSet = new HashSet<double>(chosen.Select(p => Num(Get(p, "uid"))));
            var bench = ps.AllChess()
                .Where(p => !inSet.Contains(Num(Get(p, "uid"))) && Equals(Get(p, "kind"), "chess")).ToList();
            string Kit(Dictionary<string, object> q) => (Get(q, "id") as string) + "|"
                + string.Join("+", (Get(q, "items") as List<object> ?? new List<object>())
                    .Select(it => Get(it, "id") as string).OrderBy(x => x, StringComparer.Ordinal));
            var sets = new[] { 1.0, 3.0 }
                .Select(w => ChooseLineup(m, ps, CloneContext(ctx, 0, w)).set).ToList();
            sets.AddRange(BenchSwaps(m, ps, ctx, chosen, bench, Kit, true).Take(2).Select(c => c.set));
            return LineupDiffs(chosen, sets, set => string.Join(",", set.Select(Kit).OrderBy(x => x, StringComparer.Ordinal)));
        }
    }
}
