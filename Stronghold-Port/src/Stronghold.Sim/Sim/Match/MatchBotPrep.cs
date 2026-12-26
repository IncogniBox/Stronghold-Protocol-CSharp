// Stronghold.Sim / Match/MatchBotPrep.cs
//
// 逐行移植自原工程 server/match/bot.js 的备战动作（第 615 批）：
//   * `diyOpensAt`——这一级是否已开出玩家的自选槽位；
//   * `fundsReserve`——保留余钱的盟约要在手里留多少（利滚利）；
//   * `levelUp`——机器人的调度中心升级（含自选提前一级、备用资金）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class MatchBot
    {
        /// <summary>第 r 回合开局的目标商店等级（下标 = 回合）。</summary>
        public static readonly double[] LEVEL_TARGET = { 1, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 5, 5, 5, 5, 5 };

        /// <summary>这一级是否已开出玩家的自选槽位（有库存且还有剩余）。</summary>
        public static bool DiyOpensAt(MatchPlayerState ps, double lv)
        {
            var st = ps.diyStock;
            if (st == null || st.entries.Count == 0) return false;
            foreach (var kv in st.entries.Entries)
                if (kv.Value.shopLevel == lv && kv.Value.left > 0) return true;
            return false;
        }

        /// <summary>保留余钱的盟约要留住的本金（`coin_carry_over` 的 `capital`，缺省 5）；其它盟约 0。</summary>
        public static double FundsReserve(IMatchBotBuyHost m, MatchPlayerState ps)
        {
            if (!MatchBandCommands.KeepsFunds(ps)) return 0;
            var band = MatchBandCommands.CommandSkill(ps) ?? m.Gd.Band(ps.bandId);
            object buff = null;
            if (Get(band, "buffs") is List<object> buffs)
                buff = buffs.FirstOrDefault(b =>
                    b is Dictionary<string, object> d && (Get(d, "key") as string) == "coin_carry_over");
            var econ = Get(AiPlan.PlanOf(m.Round, ps, null), "economy") as Dictionary<string, object>;
            if (Get(econ, "reserve") != null) return KitShared.Num(Get(econ, "reserve"));
            if (Get(econ, "saveForInterest") is bool save && !save) return 0;
            double cap = Num(Get(Get(buff, "bb"), "capital"), double.NaN);
            return !double.IsNaN(cap) && !double.IsInfinity(cap) && cap > 0 ? cap : 5;
        }

        /// <summary>`arrange` 要读的一局（规划宿主 + 机器人演练开关）。</summary>
        public interface IMatchBotArrangeHost : IMatchBotPlanHost, IMatchBotBuyHost
        {
            new IMatchGameData Gd { get; }
            new int Round { get; }
            /// <summary>`m.botRehearsal`（0 = 不演练）。</summary>
            int BotRehearsal { get; }
            /// <summary>`rehearse(m, ps, chosen, plans)`：多个候选的演练胜负；未移植时返回 plans[0]。</summary>
            LayoutPlan Rehearse(MatchPlayerState ps, List<Dictionary<string, object>> chosen, List<LayoutPlan> plans);
        }

        static Dictionary<string, double> MergeLayoutParams(Dictionary<string, double> over)
        {
            if (over == null || over.Count == 0) return LAYOUT_PARAMS;
            var prms = new Dictionary<string, double>(LAYOUT_PARAMS, StringComparer.Ordinal);
            foreach (var kv in over) prms[kv.Key] = kv.Value;
            return prms;
        }

        /// <summary>§37.61 身体候选的参数：默认布阵的一套变体 + `body` 权重。</summary>
        static Dictionary<string, double> BodyParams(int variant)
        {
            var prms = new Dictionary<string, double>(
                MergeLayoutParams(REHEARSAL_VARIANTS[variant % REHEARSAL_VARIANTS.Count]), StringComparer.Ordinal);
            prms["body"] = FA_BODY_WEIGHT;
            return prms;
        }

        /// <summary>
        /// §37.71 [ASSUMED] 计划保护的棋子在没位置回手牌时，销毁一件计划不保留、价格 ≤ 2 的廉价手牌装备腾格
        /// （机器人自己的席位、非 AI 托管；C# 没有 `equipHand` 装备栏）。
        /// </summary>
        static bool PlanItemRoomFor(IMatchBotBuyHost m, MatchPlayerState ps)
        {
            // 规程的装备有自己的整备区行，不靠手牌格，自然也不需要这一步
            if (!ps.isBot || ps.autoplay || ps.EquipHand) return false;
            var gd = ps.gd ?? m.Gd;
            var kept = Get(Get(AiPlan.PlanOf(m.Round, ps, null), "items") as Dictionary<string, object>, "keep");
            Dictionary<string, object> junk = null;
            double price = double.PositiveInfinity;
            foreach (var q in ps.hand)
            {
                if (q == null || !Equals(Get(q, "kind"), "item")) continue;
                string id = Get(q, "id") as string;
                if (IsMutationCell(gd, id) || AiPlan.PlanContains(kept, id)) continue;
                double pr = Num(Get(gd.Item(id), "price"), double.PositiveInfinity);
                if (pr > 2) continue;
                if (junk == null || pr < price
                    || (pr == price && Num(Get(q, "uid")) < Num(Get(junk, "uid"))))
                {
                    junk = q;
                    price = pr;
                }
            }
            return junk != null && TryDo(() => ps.Destroy(Num(Get(junk, "uid"))));
        }

        /// <summary>
        /// 选出上场阵容并放到这回合敌人面前最好的格上（`arrangeSteps`）：`deploy` 时先落默认布阵并返回演练作业
        /// （`defer`；`delegateRehearsal` 时可能交给宿主浏览器）；否则同步演练完并返回 null。
        /// </summary>
        public static RehearsalJob Arrange(IMatchBotArrangeHost m, MatchPlayerState ps, bool final = false,
            bool deploy = false, bool delegateRehearsal = false, bool adaptive = false)
        {
            var ctx = BuyContext(m, ps);
            var chosen = ChooseLineup(m, ps, ctx).set;
            var chosenSet = new HashSet<double>(chosen.Select(p => Num(Get(p, "uid"))));
            // 没选上的棋盘棋先撤回手牌（腾出人数），手牌没位置就卖掉
            foreach (var kv in ps.board.Entries.ToList())
            {
                var p = kv.Value;
                double uid = Num(Get(p, "uid"));
                if (!Equals(Get(p, "kind"), "chess") || chosenSet.Contains(uid)) continue;
                int idx = MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList());
                // §37.69 / §37.71：杰西卡席位的最后一份成员、计划保护的棋子先回手牌——手牌满了卖掉最弱的未选单张；
                // 计划保护的棋子还可以靠 `planItemRoomFor` 销毁一件廉价手牌装备腾格
                if (idx < 0 && (PagerKeeps(m, ps, p) || AiEconomy.PlanProtected(m.Gd, m.Round, ps, p)))
                {
                    var cands = ps.hand
                        .Where(q => q != null && Equals(Get(q, "kind"), "chess")
                            && !chosenSet.Contains(Num(Get(q, "uid")))
                            && !PagerKeeps(m, ps, q)
                            && !AiEconomy.PlanProtected(m.Gd, m.Round, ps, q)
                            && !m.Gd.IsGolden(Get(q, "id") as string)
                            && (ctx.copies.TryGetValue(m.Gd.BaseIdOf(Get(q, "id") as string), out var cp) ? cp : 0) < 2)
                        .Select((q, i) => (q, v: PieceValue(m, ps, q, ctx), i)).ToList();
                    cands.Sort((a, b) =>
                    {
                        double d = a.v - b.v;
                        if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                        double du = Num(Get(a.q, "uid")) - Num(Get(b.q, "uid"));
                        return !double.IsNaN(du) && du != 0 ? Math.Sign(du) : a.i - b.i;
                    });
                    var cand = cands.Count > 0 ? cands[0].q : null;
                    if (cand != null && TryDo(() => ps.Sell(Num(Get(cand, "uid")))))
                        idx = MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList());
                    else if (AiEconomy.PlanProtected(m.Gd, m.Round, ps, p) && PlanItemRoomFor(m, ps))
                        idx = MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList());
                }
                if (idx >= 0) TryDo(() => ps.Move(uid, KitShared.M("area", "hand", "idx", (double)idx)));
                else TryDo(() => ps.Sell(uid));
            }
            var plans = new List<LayoutPlan>();
            var boss = m.Wave == null && m.BossGroupOf(ps) != null;
            if (final && (m.Wave != null || boss) && m.BotRehearsal > 0)
            {
                foreach (var v in REHEARSAL_VARIANTS)
                    plans.Add(PlanLayout(m, ps, chosen, MergeLayoutParams(v)));
                // §37.33 首领链条紧跟默认布阵，算在演练预算里
                var chainPlan = LeaderChainPlan(m, ps, chosen, plans[0]);
                if (chainPlan != null) plans.Insert(1, chainPlan);
                // §37.61 自缚首领的身体候选也插在默认布阵之后
                if (m.Wave == null && Field(m, ps, true).lead != null)
                {
                    var body = new List<LayoutPlan>();
                    for (int i = 0; i < FA_BODY_PLANS; i++) body.Add(PlanLayout(m, ps, chosen, BodyParams(i)));
                    plans.InsertRange(1, body);
                }
            }
            else
                plans.Add(PlanLayout(m, ps, chosen));
            var rehChosen = new List<Dictionary<string, object>>(chosen);
            var own = new HashSet<double>(chosen.Select(p => Num(Get(p, "uid"))));
            int extra = 0;
            // §37.37 最终攻势的换人阵容：强板凳换掉损失最小的一块，插在默认布阵之后
            if (final && m.Wave == null && boss && m.BotRehearsal > 0)
            {
                var alts = FaLineups(m, m.Round, ps, ctx, chosen);
                if (alts.Count > 0)
                {
                    foreach (var pl in plans) pl.lineup = pl.lineup ?? own;
                    var altPlans = alts.Select(a =>
                    {
                        var pl = PlanLayout(m, ps, a.set);
                        pl.lineup = new HashSet<double>(a.set.Select(p => Num(Get(p, "uid"))));
                        pl.swaps = new List<(double, double)>(a.swaps);
                        return pl;
                    }).ToList();
                    plans.InsertRange(1, altPlans);
                    var known = new HashSet<double>(rehChosen.Select(p => Num(Get(p, "uid"))));
                    foreach (var a in alts)
                        foreach (var q in a.ins)
                            if (known.Add(Num(Get(q, "uid")))) rehChosen.Add(q);
                    extra = altPlans.Count;
                }
            }
            // 自适应策略：在既有变体后追加接触修复候选（0.4 adaptiveCandidatePlansSteps）
            if (adaptive && final && m.Wave != null && m.BotRehearsal > 1)
                plans = AdaptiveCandidatePlans(m, ps, chosen, plans, Math.Min(8, m.BotRehearsal));
            // §37.37 位置特质重排排第一位（演练仍偏向漏得更少 / 杀得更多的候选）
            if (final && plans.Count > 0)
            {
                var pos = PositionPlanSteps(m, ps, chosen, plans[0], ctx);
                if (pos != null)
                {
                    if (plans[0].lineup != null) pos.lineup = plans[0].lineup;
                    plans.Insert(0, pos);
                }
            }
            int more = 0;
            // §37.62 最终攻势按伤害重选的阵容 / §37.63 合作局的备选阵容：排在其它候选之后（它们保留位置）
            if (final && (m.Wave != null || boss) && m.BotRehearsal > 0 && plans.Count > 0)
            {
                var lineups = boss
                    ? FaDamageLineups(m, m.Round, ps, chosen, ctx)
                    : CoopAltLineups(m, ps, chosen, ctx);
                if (lineups.Count > 0)
                {
                    foreach (var pl in plans) pl.lineup = pl.lineup ?? own;
                    bool bodyLead = boss && Field(m, ps, true).lead != null;
                    var add = new List<LayoutPlan>();
                    var known = new HashSet<double>(rehChosen.Select(p => Num(Get(p, "uid"))));
                    foreach (var d in lineups)
                    {
                        var lineup = new HashSet<double>(d.set.Select(p => Num(Get(p, "uid"))));
                        var first = PlanLayout(m, ps, d.set);
                        first.lineup = lineup;
                        first.swaps = new List<(double, double)>(d.swaps);
                        add.Add(first);
                        var second = !boss ? null
                            : bodyLead ? PlanLayout(m, ps, d.set, BodyParams(0))
                            : LeaderChainPlan(m, ps, d.set, first);
                        if (second != null)
                        {
                            second.lineup = lineup;
                            second.swaps = new List<(double, double)>(d.swaps);
                            add.Add(second);
                        }
                        foreach (var q in d.ins)
                            if (known.Add(Num(Get(q, "uid")))) rehChosen.Add(q);
                    }
                    var basePlans = DistinctPlans(plans)
                        .Take(Math.Min(8, (adaptive ? 8 : m.BotRehearsal) + extra)).ToList();
                    var fresh = DistinctPlans(basePlans.Concat(add).ToList()).Skip(basePlans.Count).ToList();
                    plans = basePlans.Concat(fresh).ToList();
                    more = fresh.Count;
                }
            }
            // §37.64 面对十字打击：默认阵容与每个伤害阵容的身体方案再排开一次
            var strike = final && m.Wave == null && boss && m.BotRehearsal > 0 && plans.Count > 0
                ? Field(m, ps, true).lead?.strike : null;
            if (strike != null)
            {
                foreach (var pl in plans) pl.lineup = pl.lineup ?? own;
                var spaced = new Dictionary<string, double>(LAYOUT_PARAMS, StringComparer.Ordinal)
                {
                    ["body"] = FA_BODY_WEIGHT, ["strike"] = FA_STRIKE_PAIR, ["strikeSafe"] = FA_STRIKE_SAFE,
                };
                var known = new HashSet<double>(rehChosen.Select(p => Num(Get(p, "uid"))));
                var first = PlanLayout(m, ps, chosen, spaced);
                first.lineup = own;
                var add = new List<LayoutPlan> { first };
                foreach (var d in FaDamageLineups(m, m.Round, ps, chosen, ctx))
                {
                    var pl = PlanLayout(m, ps, d.set, spaced);
                    pl.lineup = new HashSet<double>(d.set.Select(p => Num(Get(p, "uid"))));
                    pl.swaps = new List<(double, double)>(d.swaps);
                    add.Add(pl);
                    foreach (var q in d.ins)
                        if (known.Add(Num(Get(q, "uid")))) rehChosen.Add(q);
                }
                var basePlans = DistinctPlans(plans)
                    .Take(Math.Min(8, (adaptive ? 8 : m.BotRehearsal) + extra) + more).ToList();
                var fresh = DistinctPlans(basePlans.Concat(add).ToList()).Skip(basePlans.Count).ToList();
                plans = basePlans.Concat(fresh).ToList();
                more += fresh.Count;
            }
            // §37.74 闪烁首领的停手方案：默认阵容与每个伤害阵容各一套，排在其后
            if (final && boss && m.BotRehearsal > 0 && plans.Count > 0 && LeaderBlinks(m, ps))
            {
                foreach (var pl in plans) pl.lineup = pl.lineup ?? own;
                var known = new HashSet<double>(rehChosen.Select(p => Num(Get(p, "uid"))));
                var add = new List<LayoutPlan>();
                foreach (var pl in LeaderHoldPlans(m, ps, chosen)) { pl.lineup = own; add.Add(pl); }
                foreach (var d in FaDamageLineups(m, m.Round, ps, chosen, ctx))
                {
                    var lineup = new HashSet<double>(d.set.Select(p => Num(Get(p, "uid"))));
                    foreach (var pl in LeaderHoldPlans(m, ps, d.set))
                    {
                        pl.lineup = lineup;
                        pl.swaps = new List<(double, double)>(d.swaps);
                        add.Add(pl);
                    }
                    foreach (var q in d.ins)
                        if (known.Add(Num(Get(q, "uid")))) rehChosen.Add(q);
                }
                var basePlans = DistinctPlans(plans)
                    .Take(Math.Min(8, (adaptive ? 8 : m.BotRehearsal) + extra) + more).ToList();
                var fresh = DistinctPlans(basePlans.Concat(add).ToList()).Skip(basePlans.Count).ToList();
                plans = basePlans.Concat(fresh).ToList();
                more += fresh.Count;
            }
            // §37.70 吞噬双胞胎（普通回合）/ §37.77 喂食候选（最终攻势），同样排在其它候选之后
            if (final && (m.Wave != null || boss) && m.BotRehearsal > 0 && plans.Count > 0)
            {
                var basePlans = DistinctPlans(plans)
                    .Take(Math.Min(8, (adaptive ? 8 : m.BotRehearsal) + extra) + more).ToList();
                var variants = m.Wave != null
                    ? DevourTwinsSteps(m, ps, rehChosen, basePlans, ctx)
                    : DevourFeedSteps(m, ps, rehChosen, basePlans, ctx);
                if (variants.Count > 0)
                {
                    var fresh = DistinctPlans(basePlans.Concat(variants).ToList()).Skip(basePlans.Count).ToList();
                    plans = basePlans.Concat(fresh).ToList();
                }
            }
            if ((deploy || adaptive) && plans.Count > 1)
            {
                // 0.4 adaptive：给演练加预算（stage = 3，tickBudget = 6 × 每份上限），并把候选数放宽
                int stage = 0, tickBudget = 0;
                if (adaptive)
                {
                    stage = 3;
                    double cap = m.Wave == null && boss ? FaRehearsalTicks(m)
                        : Rehearsal.Cap(m.Wave != null ? m.Wave.timeLimit : (double?)null);
                    tickBudget = (int)(6 * cap);
                }
                var job = CreateArrangeRehearsal(m, ps, rehChosen, plans, delegateRehearsal, adaptive, extra, more,
                    stage, tickBudget);
                // `!defer && job`：同步跑完再落演练胜出的布阵（adaptive 的非 defer 路径）
                if (!deploy && job != null)
                {
                    job.Run();
                    ApplyPlan(m, ps, rehChosen, job.best);
                    return job;
                }
                ApplyPlan(m, ps, chosen, plans[0]);
                return job;
            }
            ApplyPlan(m, ps, rehChosen, plans.Count > 1 ? m.Rehearse(ps, rehChosen, plans) : plans[0]);
            return null;
        }

        /// <summary>`createRehearsalSteps`（布阵侧）：候选预览选项 + 委托 / 服务端作业；不能演练时 null。</summary>
        static RehearsalJob CreateArrangeRehearsal(IMatchBotArrangeHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans, bool delegateRehearsal,
            bool adaptive = false, int extra = 0, int more = 0, int stage = 0, int tickBudget = 0)
        {
            if (!(m is IMatchBotRehearsalHost rm)) return null;
            bool boss = m.Wave == null && m.BossGroupOf(ps) != null;
            if ((m.Wave == null && !boss) || !(m.BotRehearsal > 0)) return null;
            var distinct = DistinctPlans(plans);
            if (distinct.Count < 2) return null;
            // `candidateLimit: (adaptive ? 8 : m.botRehearsal) + extra + more`，`maxCandidates: min(16, 8 + more)`
            int candidateLimit = (adaptive ? 8 : m.BotRehearsal) + extra + more;
            int maxCandidates = Math.Min(ProtocolC2S.REHEARSAL_MAX_CANDIDATES, 8 + more);
            var cands = distinct.Take(Math.Min(maxCandidates, candidateLimit)).ToList();
            bool limits = stage != 0 || tickBudget != 0;
            var byUid = new Dictionary<double, Dictionary<string, object>>();
            foreach (var p in chosen) byUid[Num(Get(p, "uid"))] = p;
            var inputs = new List<Dictionary<string, object>>();
            var battles = new List<Battle>();
            foreach (var plan in cands)
            {
                try
                {
                    var opts = RehearsalCandidateOpts(rm, ps, byUid, plan, boss);
                    if (opts == null) break;
                    inputs.Add(opts);
                    // 带预算时不在生成阶段造战斗：作业的工厂在切片里逐份构建
                    if (!delegateRehearsal && !limits) battles.Add(rm.NewPreviewBattle(opts));
                }
                catch { break; }
            }
            // `if (limits) cands.length = inputs.length;`
            if (limits) cands = cands.Take(inputs.Count).ToList();
            if (delegateRehearsal && m is IMatchRehearsalHost rh)
            {
                var job = MatchRehearsal.DelegateRehearsal(rh, rh.RehearsalState, ps, chosen, cands, inputs,
                    stage, tickBudget);
                if (job != null) return job;
            }
            return CreateRehearsalJob(rm, ps, chosen, cands, inputs,
                delegateRehearsal || limits ? null : battles, stage, tickBudget);
        }

        /// <summary>面向主人的前排支援装置（凯瑟琳的爬行号·防护单元）：放在主人旁边朝回指。</summary>
        public static readonly HashSet<string> FRONT_SUPPORT_TOKENS = new HashSet<string>(StringComparer.Ordinal)
        {
            "token_10041_cathy_catsld",
        };
        /// <summary>装置相对主人的位置（身后 / 上 / 下 / 身前）与指向回主人的朝向。</summary>
        public static readonly (int dr, int dc, string dir)[] SUPPORT_SPOTS =
        {
            (0, -1, "RIGHT"), (1, 0, "DOWN"), (-1, 0, "UP"), (0, 1, "LEFT"),
        };
        /// <summary>一次召唤尝试多少个格（被拒绝就跳过换下一个）。</summary>
        public const int SUMMON_TRIES = 4;

        /// <summary>棋盘上的召唤物先收回手牌堆（同主同 id 的堆优先，否则任意空位）。</summary>
        public static void LiftTokens(MatchPlayerState ps)
        {
            foreach (var p in ps.board.Values.ToList())
            {
                if (!Equals(Get(p, "kind"), "token")) continue;
                object ownerUid = Get(p, "ownerUid");
                string id = Get(p, "id") as string;
                int stack = ps.hand.FindIndex(x => x != null && Equals(Get(x, "kind"), "token")
                    && Equals(Get(x, "ownerUid"), ownerUid) && (Get(x, "id") as string) == id);
                int idx = stack >= 0 ? stack : MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList());
                if (idx >= 0)
                {
                    double uid = Num(Get(p, "uid"));
                    TryDo(() => ps.Move(uid, KitShared.M("area", "hand", "idx", (double)idx)));
                }
            }
        }

        /// <summary>前排支援装置的落点：面向还没被装置指过的、最有价值的干员（阻挡者优先，其次 DPS）；没有 → null。</summary>
        public static object[] SupportSpot(IMatchBotPlanHost m, MatchPlayerState ps, Dictionary<string, object> p)
        {
            var gd = ps.gd ?? m.Gd;
            var rec = gd.Token(Get(p, "id") as string);
            if (rec == null) return null;
            var map = ps.DeployMap();
            string pos = MatchBoard.PositionClass(rec);
            var faced = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in ps.board.Entries)
            {
                var q = kv.Value;
                if (!Equals(Get(q, "kind"), "token")
                    || !FRONT_SUPPORT_TOKENS.Contains(Get(q, "id") as string)) continue;
                var rc0 = MatchBoard.ParseKey(kv.Key);
                var off = Dir.RotateOffset(0, 1, MatchBoard.PieceDir(q));
                faced.Add(MatchBoard.TileKey(rc0[0] + off.r, rc0[1] + off.c));
            }
            var ops = ps.board.Entries
                .Where(kv => Equals(Get(kv.Value, "kind"), "chess") && !faced.Contains(kv.Key))
                .Select(kv => (key: kv.Key, c: gd.Chess(Get(kv.Value, "id") as string)))
                .Where(t => t.c != null)
                .ToList();
            ops.Sort((a, b) =>
            {
                int d = (IsBlocker(b.c) ? 1 : 0) - (IsBlocker(a.c) ? 1 : 0);
                if (d != 0) return d;
                double dd = DpsOf(b.c) - DpsOf(a.c);
                if (!double.IsNaN(dd) && dd != 0) return Math.Sign(dd);
                return string.CompareOrdinal(a.key, b.key);
            });
            foreach (var (key, _) in ops)
            {
                var rc = MatchBoard.ParseKey(key);
                foreach (var spot in SUPPORT_SPOTS)
                {
                    double rr = rc[0] + spot.dr, cc = rc[1] + spot.dc;
                    string t = MatchBoard.TileKey(rr, cc);
                    if (!ps.board.Has(t) && MatchBoard.CanPlace(map, pos, rr, cc))
                        return new object[] { rr, cc, spot.dir };
                }
            }
            return null;
        }

        /// <summary>手牌 / 临时区的可放置召唤物逐个放到最好的空格（每份一次；被拒绝的格跳过再试）。</summary>
        public static void PlaceTokens(IMatchBotPlanHost m, MatchPlayerState ps)
        {
            var pool = ps.hand.Concat(ps.temp).ToList();
            foreach (var p in pool)
            {
                if (p == null || !Equals(Get(p, "kind"), "token")) continue;
                double count = Or(Get(p, "count"), 1);
                for (double n = count; n > 0; n--)
                {
                    if (FRONT_SUPPORT_TOKENS.Contains(Get(p, "id") as string))
                    {
                        var spot = SupportSpot(m, ps, p);
                        double uid = Num(Get(p, "uid"));
                        if (spot == null || !TryDo(() => ps.Move(uid,
                            KitShared.M("area", "board", "row", spot[0], "col", spot[1]), spot[2])))
                            break;
                        continue;
                    }
                    var refused = new HashSet<string>(StringComparer.Ordinal);
                    bool placed = false;
                    for (int t = 0; t < SUMMON_TRIES && !placed; t++)
                    {
                        var occupied = new HashSet<string>(ps.board.Keys, StringComparer.Ordinal);
                        occupied.UnionWith(refused);
                        var plan = PlanLayout(m, ps, new List<Dictionary<string, object>> { p },
                            LAYOUT_PARAMS, new PlanLayoutOpts { occupied = occupied });
                        double uid = Num(Get(p, "uid"));
                        string k = plan.Get(uid);
                        if (k == null) break;
                        var rc = MatchBoard.ParseKey(k);
                        if (TryDo(() => ps.Move(uid,
                            KitShared.M("area", "board", "row", rc[0], "col", rc[1]), PlanDir(plan, uid))))
                            placed = true;
                        else refused.Add(k);
                    }
                    if (!placed) break;
                }
            }
        }

        /// <summary>
        /// 把选中的棋子挪到规划格，再把还没上场的补到剩余最好的格，最后放召唤物。
        /// （召唤物先收回：它们会占住规划的格，让干员换位。）
        /// </summary>
        public static void ApplyPlan(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, LayoutPlan target)
        {
            // 换人阵容：换入的棋子先站到被换下那块棋的格上
            if (target != null && target.lineup != null)
            {
                foreach (var (o, i) in target.swaps)
                {
                    var outLoc = ps.Find(o);
                    var innLoc = ps.Find(i);
                    if (outLoc != null && innLoc != null && Equals(Get(outLoc, "area"), "board")
                        && !Equals(Get(innLoc, "area"), "board"))
                    {
                        MatchBoard.ParseKey(Get(outLoc, "key") as string, out var rr, out var cc);
                        string dir = MatchBoard.PieceDir(Get(outLoc, "piece") as Dictionary<string, object>);
                        TryDo(() => ps.Move(i,
                            KitShared.M("area", "board", "row", rr, "col", cc), dir));
                    }
                }
                chosen = chosen.Where(p => target.lineup.Contains(Num(Get(p, "uid")))).ToList();
            }
            LiftTokens(ps);
            // 棋子挪到目标格（棋盘↔棋盘是交换；手牌→棋盘可能把占位者换回手牌）
            for (int pass = 0; pass < 3; pass++)
            {
                bool moved = false;
                foreach (var p in chosen)
                {
                    double uid = Num(Get(p, "uid"));
                    string k = target.Get(uid);
                    if (k == null) continue;
                    var loc = ps.Find(uid);
                    string dir = PlanDir(target, uid);
                    if (loc == null || (Equals(Get(loc, "area"), "board")
                        && (Get(loc, "key") as string) == k
                        && MatchBoard.PieceDir(Get(loc, "piece") as Dictionary<string, object>) == dir)) continue;
                    var rc = MatchBoard.ParseKey(k);
                    // 落在自己那格 = 原地转向（不算移动）
                    bool ok = TryDo(() => ps.Move(uid,
                        KitShared.M("area", "board", "row", rc[0], "col", rc[1]), dir));
                    if (ok && (Get(loc, "key") as string) != k) moved = true;
                }
                if (!moved) break;
            }
            // 被换下那块棋的格拒绝换入（近战换到高台等）时它还在场上：它去换入棋的规划格，或回手牌
            if (target != null && target.lineup != null)
            {
                foreach (var (o, i) in target.swaps)
                {
                    var outLoc = ps.Find(o);
                    var innLoc = ps.Find(i);
                    string k = target.Get(i);
                    if (outLoc == null || innLoc == null || !Equals(Get(outLoc, "area"), "board")
                        || Equals(Get(innLoc, "area"), "board") || k == null) continue;
                    MatchBoard.ParseKey(k, out var rr, out var cc);
                    if ((Get(outLoc, "key") as string) != k
                        && !TryDo(() => ps.Move(o,
                            KitShared.M("area", "board", "row", rr, "col", cc),
                            MatchBoard.PieceDir(Get(outLoc, "piece") as Dictionary<string, object>))))
                    {
                        int idx = MatchBoard.FreeSlot(ps.hand.Cast<object>().ToList());
                        if (idx < 0 || !TryDo(() => ps.Move(o,
                            KitShared.M("area", "hand", "idx", (double)idx)))) continue;
                    }
                }
            }
            // 还没上场的选中棋子：剩余最好的空格（服务器的 g.move 判合法：被拒的格下一轮排除）
            var refused = new HashSet<string>(StringComparer.Ordinal);
            for (int pass = 0; pass < 2; pass++)
            {
                var off = chosen.Where(p =>
                {
                    var loc = ps.Find(Num(Get(p, "uid")));
                    return loc != null && (Get(loc, "area") as string) != "board";
                }).ToList();
                if (off.Count == 0 || ps.DeployCount >= ps.DeployCap) break;
                var occupied = new HashSet<string>(ps.board.Keys, StringComparer.Ordinal);
                occupied.UnionWith(refused);
                var again = PlanLayout(m, ps, off, LAYOUT_PARAMS, new PlanLayoutOpts { occupied = occupied });
                foreach (var p in off)
                {
                    if (ps.DeployCount >= ps.DeployCap) continue;
                    double uid = Num(Get(p, "uid"));
                    string k = again.Get(uid);
                    if (k == null) continue;
                    var rc = MatchBoard.ParseKey(k);
                    if (!TryDo(() => ps.Move(uid,
                        KitShared.M("area", "board", "row", rc[0], "col", rc[1]), PlanDir(again, uid))))
                        refused.Add(k);
                }
                if (refused.Count == 0) break;
            }
            PlaceTokens(m, ps);
        }

        /// <summary>`slotFree`：这块棋子的装备槽还能不能放下 `incoming`（房间规则 / 模块层形态档 + 本仓容量）。</summary>
        public static bool SlotFree(MatchPlayerState ps, Dictionary<string, object> p,
            Dictionary<string, object> incoming = null)
        {
            var policy = ps.SlotPolicy();
            var items = Get(p, "items") as List<object> ?? new List<object>();
            return policy.Accepts(items, incoming)
                && (!policy.Occupies(incoming)
                    || policy.SlotsUsed(items) < policy.SlotCap(ps.gd.EquipSlots(Get(p, "id") as string)));
        }

        /// <summary>
        /// 突变细胞给谁：低于 6 阶、有空格、不是精锐 / 对子、也没带细胞的普通干员里最弱的一块；没有 → null（细胞留在手牌）。
        /// </summary>
        public static Dictionary<string, object> CellTarget(IMatchBotBuyHost m, MatchPlayerState ps, BotBuyContext ctx)
        {
            var gd = ps.gd ?? m.Gd;
            Dictionary<string, object> best = null;
            double bestV = double.PositiveInfinity;
            foreach (var p in ps.AllChess())
            {
                string id = Get(p, "id") as string;
                if (gd.IsGolden(id) || gd.TierOf(id) >= 6 || !SlotFree(ps, p)) continue;
                if ((Get(p, "items") as List<object> ?? new List<object>())
                    .Any(it => IsMutationCell(gd, Get(it, "id") as string))) continue;
                string baseId = gd.BaseIdOf(id);
                if ((ctx.copies.TryGetValue(baseId, out var cp) ? cp : 0) >= 2) continue;
                double v = PieceValue(m, ps, p, ctx);
                double uid = Num(Get(p, "uid"));
                if (best == null || v < bestV
                    || (v == bestV && uid < Num(Get(best, "uid"))))
                {
                    bestV = v;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>`lastPerfect` 要读的一局（上一场的结果表）。</summary>
        public interface IMatchBotResultHost
        {
            Dictionary<string, object> LastResult(string playerId);
        }

        /// <summary>机器人自己上一场是否完美（没有计入的漏怪）。</summary>
        public static bool LastPerfect(IMatchBotResultHost m, MatchPlayerState ps)
        {
            var r = m.LastResult(ps.playerId);
            if (r == null) return false;
            if (Get(r, "perfect") is bool pf && !pf) return false;
            foreach (var raw in Get(r, "leaked") as List<object> ?? new List<object>())
                if (raw is Dictionary<string, object> l
                    && !(Get(l, "counted") is bool c && !c)) return false;
            return true;
        }

        /// <summary>
        /// 一件装备 / 法术给谁（null = 留在手上）。按 `itemEffect` 的键分派：
        ///   招募 → 板凳最高阶的单张（一对还能用），否则最弱的已上场普通干员；
        ///   棋子奖励 → 一对里最高阶的（池里没货的死对子跳过），否则盟约 / 价值最高的；
        ///   博士投影类 → 已上场最强的普通干员，否则拥有里最强的；
        ///   突变细胞 → `cellTarget`；盟约类 → `rel` 最高的；
        ///   默认：已上场按价值，消耗品优先有空位的（满格也能顶掉），签名装备找该盟约成员；
        ///   生存类先给阻挡者，其它先给输出。
        /// </summary>
        static readonly Dictionary<string, string> EFFECT_ALIAS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["use_equip_spe_goods_first_bond"] = "use_equip_reward_special_goods_char_chess",
            ["use_equip_reward_same_tier"] = "use_equip_reward_char_chess",
            ["use_equip_next_gold"] = "use_equip_gain_coin_when_next_round_start",
            ["equip_tier_recr_gift"] = "use_equip_recruit_new_char_and_give_char_to_player_most_bond",
            ["use_equip_bond_layer"] = "use_equip_reward_char_chess_bond_layer",
            ["equip_destory_first_bond_char"] = "use_equip_reward_char_chess_with_same_bond",
            ["equip_use_main_bond"] = "use_equip_reward_char_chess_with_same_bond",
            ["prep_end_act_bond"] = "use_equip_reward_char_chess_bond_layer",
        };
        static readonly HashSet<string> FIRST_BOND_KEYS = new HashSet<string>(StringComparer.Ordinal)
        { "equip_destory_first_bond_char", "use_equip_spe_goods_first_bond", "equip_use_main_bond" };

        public static string EffectKey(Dictionary<string, object> rec)
        {
            string raw = ItemEffect(rec);
            return raw != null && EFFECT_ALIAS.TryGetValue(raw, out var alias) ? alias : raw;
        }

        public static Dictionary<string, object> ItemTarget(IMatchBotBuyHost m, MatchPlayerState ps,
            Dictionary<string, object> item, BotBuyContext ctx, bool usePlan = true)
        {
            var gd = ps.gd ?? m.Gd;
            var rec = gd.Item(Get(item, "id") as string);
            if (rec == null) return null;
            var planned = usePlan ? Get(AiPlan.AdvisorPlan(m.Round, ps, null), "items") as Dictionary<string, object> : null;
            string itemId = Get(item, "id") as string;
            if (AiPlan.PlanContains(Get(planned, "keep"), itemId)) return null;
            var equip = (Get(planned, "equip") as List<object> ?? new List<object>())
                .OfType<Dictionary<string, object>>().FirstOrDefault(e => Equals(Get(e, "id"), itemId));
            bool forbidsDiy = ItemRules.ItemForbidsDiy(rec);
            bool DiyCarrier(Dictionary<string, object> p)
                => ItemRules.ChessIsDiy(gd.Chess(Get(p, "id") as string));
            var preferred = equip != null
                ? ps.AllChess().FirstOrDefault(p =>
                    gd.BaseIdOf(Get(equip, "target") as string) == gd.BaseIdOf(Get(p, "id") as string)
                    && SlotFree(ps, p, rec))
                : null;
            // 计划点名的自选携带者对「禁止自编」的装备不吃，回落到普通逻辑
            if (preferred != null && !(forbidsDiy && DiyCarrier(preferred))) return preferred;
            string raw = ItemEffect(rec);
            string key = EffectKey(rec);
            var value = new Dictionary<double, double>();
            double Val(Dictionary<string, object> p)
            {
                double uid = Num(Get(p, "uid"));
                if (!value.TryGetValue(uid, out var v)) { v = PieceValue(m, ps, p, ctx); value[uid] = v; }
                return v;
            }
            var deployed = ps.board.Values.Where(p => Equals(Get(p, "kind"), "chess")
                && !(forbidsDiy && DiyCarrier(p))).ToList();
            var owned = forbidsDiy ? ps.AllChess().Where(p => !DiyCarrier(p)).ToList() : ps.AllChess();
            bool Normal(Dictionary<string, object> p) => !gd.IsGolden(Get(p, "id") as string);
            List<Dictionary<string, object>> ByVal(List<Dictionary<string, object>> list, int dir = -1)
            {
                var arr = list.Select((p, i) => (p, i)).ToList();
                arr.Sort((a, b) =>
                {
                    double d = dir * (Val(a.p) - Val(b.p));
                    if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                    double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                    if (!double.IsNaN(du) && du != 0) return Math.Sign(du);
                    return a.i - b.i;
                });
                return arr.Select(x => x.p).ToList();
            }
            double Rel(Dictionary<string, object> p)
            {
                var bonds = Get(gd.Chess(Get(p, "id") as string), "bonds") as List<object> ?? new List<object>();
                if (FIRST_BOND_KEYS.Contains(raw))
                {
                    // [ASSUMED] 规程里只读 bonds[0] 的效果只算第一条盟约
                    string b0 = bonds.Count > 0 ? bonds[0] as string : null;
                    return b0 == ctx.focus ? 5 : b0 == ctx.second ? 3
                        : b0 != null && Truthy(Get(Get(ps.bonds, b0), "active")) ? 1 : 0;
                }
                double r = 0;
                foreach (var bo in bonds)
                    if (bo is string b)
                        r += b == ctx.focus ? 3 : b == ctx.second ? 2
                            : Truthy(Get(Get(ps.bonds, b), "active")) ? 1 : 0;
                return r;
            }
            switch (key)
            {
                case "use_equip_recruit_new_char_and_give_char_to_player_most_bond":
                {
                    // 板凳最高阶的单张（奖励是选两张同阶），否则最弱的已上场普通干员
                    var counts = CopyCounts(gd, ps);
                    var bench = owned.Where(p =>
                    {
                        string baseId = gd.BaseIdOf(Get(p, "id") as string);
                        var loc = ps.Find(Num(Get(p, "uid")));
                        return Normal(p) && (Get(loc, "area") as string) != "board"
                            && (counts.TryGetValue(baseId, out var n) ? n : 0) < 2;
                    }).Select((p, i) => (p, i)).ToList();
                    bench.Sort((a, b) =>
                    {
                        double ta = gd.TierOf(Get(a.p, "id") as string);
                        double tb = gd.TierOf(Get(b.p, "id") as string);
                        if (tb != ta) return Math.Sign(tb - ta);
                        double d = Val(a.p) - Val(b.p);
                        if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                        double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                        return double.IsNaN(du) || du == 0 ? a.i - b.i : Math.Sign(du);
                    });
                    return bench.Count > 0 ? bench[0].p
                        : ByVal(deployed.Where(Normal).ToList(), 1).FirstOrDefault();
                }
                case "use_equip_reward_char_chess":
                {
                    // 手上有两份且池里没货时这件装备什么也不给（GitHub #207）：这样的对子不算携带者
                    var counts = CopyCounts(gd, ps);
                    var lefts = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var kv in m.PoolLefts(ps) ?? Enumerable.Empty<KeyValuePair<string, int>>())
                        lefts[kv.Key] = kv.Value;
                    bool sameTier = raw == "use_equip_reward_same_tier";
                    bool Live(string baseId)
                        => (lefts.TryGetValue(baseId, out var l) ? l : 0) > 0 || !m.PoolHas(ps, baseId);
                    bool Dead(Dictionary<string, object> p)
                    {
                        string baseId = gd.BaseIdOf(Get(p, "id") as string);
                        return !sameTier && (counts.TryGetValue(baseId, out var n) ? n : 0) >= 2 && !Live(baseId);
                    }
                    var pair = owned.Where(p =>
                    {
                        string baseId = gd.BaseIdOf(Get(p, "id") as string);
                        return Normal(p) && !Dead(p)
                            && (counts.TryGetValue(baseId, out var n) ? n : 0) + 1 >= MergeNeed(m, baseId);
                    }).Select((p, i) => (p, i)).ToList();
                    pair.Sort((a, b) =>
                    {
                        double ta = gd.TierOf(Get(a.p, "id") as string);
                        double tb = gd.TierOf(Get(b.p, "id") as string);
                        if (tb != ta) return Math.Sign(tb - ta);
                        double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                        return double.IsNaN(du) || du == 0 ? a.i - b.i : Math.Sign(du);
                    });
                    if (pair.Count > 0) return pair[0].p;
                    var rest = owned.Where(p => !Dead(p)).Select((p, i) => (p, i)).ToList();
                    rest.Sort((a, b) =>
                    {
                        double d = Rel(b.p) - Rel(a.p);
                        if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                        double dv = Val(b.p) - Val(a.p);
                        if (!double.IsNaN(dv) && dv != 0) return Math.Sign(dv);
                        double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                        return double.IsNaN(du) || du == 0 ? a.i - b.i : Math.Sign(du);
                    });
                    return rest.Count > 0 ? rest[0].p : null;
                }
                // 博士投影：普通的下回合开始晋升，精锐的（缪尔赛思 R1 装备 / 装备合成）立刻晋升；两者都拒绝精锐
                case "equip_round_start_upgrade_char":
                case "use_equip_upgrade_char":
                    return ByVal(deployed.Where(Normal).ToList()).FirstOrDefault()
                        ?? ByVal(owned.Where(Normal).ToList()).FirstOrDefault();
                case "char_chess_transformation_equip":
                    return CellTarget(m, ps, ctx);
                case "use_equip_reward_special_goods_char_chess":
                {
                    // §37.69：杰西卡席位的寻呼模块给最可能带来缺失成员的人（没有就等）
                    var h = PagerPlan(m, ps);
                    if (h != null) return PagerCarrier(m, ps, h);
                }
                goto case "use_equip_reward_char_chess_bond_layer";
                case "use_equip_reward_char_chess_bond_layer":
                case "use_equip_reward_char_chess_with_same_bond":
                {
                    var list = owned.Select((p, i) => (p, i)).ToList();
                    list.Sort((a, b) =>
                    {
                        double d = Rel(b.p) - Rel(a.p);
                        if (!double.IsNaN(d) && d != 0) return Math.Sign(d);
                        double dv = Val(b.p) - Val(a.p);
                        if (!double.IsNaN(dv) && dv != 0) return Math.Sign(dv);
                        double du = Num(Get(a.p, "uid")) - Num(Get(b.p, "uid"));
                        return double.IsNaN(du) || du == 0 ? a.i - b.i : Math.Sign(du);
                    });
                    // 卫戍推荐信留在携带者身上：满格的会顶掉一件装备
                    if (raw == "prep_end_act_bond")
                        return list.Select(x => x.p).FirstOrDefault(p => SlotFree(ps, p, rec));
                    return list.Count > 0 ? list[0].p : null;
                }
                default:
                    break;
            }
            bool consume = Get(rec, "kind") is string kind && kind.StartsWith("consume_on_equip", StringComparison.Ordinal);
            var byVal = ByVal(deployed);
            bool Free(Dictionary<string, object> p) => SlotFree(ps, p, rec);
            // 消耗品放在满格携带者身上会顶掉它的一件装备（顶替规则，GitHub #263）：先找有空位的
            if (consume)
                return byVal.FirstOrDefault(Free) ?? owned.FirstOrDefault(Free)
                    ?? byVal.FirstOrDefault() ?? owned.FirstOrDefault();
            if (Get(rec, "requiresBondId") is string needBond)
            {
                var member = byVal.FirstOrDefault(p => Free(p)
                    && (Get(gd.Chess(Get(p, "id") as string), "bonds") as List<object>
                        ?? new List<object>()).Contains(needBond));
                if (member != null) return member;
            }
            // §37.37：技能点先给「开技能时给已激活盟约加层」的干员（每次施放的层数，focus 翻倍，一次到顶则减半）
            if ((Get(rec, "category") as string) == "SP")
            {
                double CastValue(Dictionary<string, object> p)
                {
                    double v = 0;
                    foreach (var rawGid in Get(gd.Chess(Get(p, "id") as string), "garrisonIds") as List<object> ?? new List<object>())
                    {
                        var g = gd.Garrison(rawGid as string);
                        var bb = Get(g, "bb") as Dictionary<string, object>;
                        var bbStr = Get(g, "bbStr") as Dictionary<string, object>;
                        if (!Equals(Get(g, "eventType"), "IN_BATTLE")
                            || !Equals(Get(bbStr, "key"), "act1autochess_gar_event_useskill")) continue;
                        double add = Num(Get(bb, "bond_add_count"));
                        if (add == 0) add = Num(Get(bb, "bond_add_count_multi"));
                        if (add == 0) add = 1;
                        double cap = Num(Get(bb, "max_add_count_per_battle"));
                        if (cap == 0) cap = double.PositiveInfinity;
                        var bonds = Equals(Get(bbStr, "bond_type"), "bond_by_id")
                            ? SplitBonds(Get(bbStr, "bond_id") as string) : new List<string> { ctx.focus };
                        foreach (var b in bonds)
                            if (b != null && Truthy(Get(Get(ps.bonds, b), "active")))
                                v += add * (b == ctx.focus ? 2 : 1) * (cap <= add ? 0.5 : 1);
                    }
                    return v;
                }
                var caster = byVal.Where(Free).Select((p, i) => (p, v: CastValue(p), uid: Num(Get(p, "uid")), i))
                    .Where(x => x.v > 0)
                    .OrderByDescending(x => x.v).ThenBy(x => x.uid).FirstOrDefault();
                if (caster.p != null) return caster.p;
            }
            // 输出先拿装备（治疗 / 不攻击最后）；生存类先给阻挡者
            bool Dealer(Dictionary<string, object> p)
            {
                var c = gd.Chess(Get(p, "id") as string);
                return c != null && !IsHealer(c) && (Get(c, "attackKind") as string) != "none";
            }
            bool Blocker(Dictionary<string, object> p) => IsBlocker(gd.Chess(Get(p, "id") as string));
            var order = (Get(rec, "category") as string) == "SURVIVAL"
                ? byVal.Where(Blocker)
                    .Concat(byVal.Where(p => !Blocker(p) && Dealer(p)))
                    .Concat(byVal.Where(p => !Blocker(p) && !Dealer(p))).ToList()
                : byVal.Where(Dealer).Concat(byVal.Where(p => !Dealer(p))).ToList();
            // §37.44：借装备的策略——focus 成员先拿
            if (LendsEquipment(gd, ps, ctx.focus) > 0)
            {
                bool Mem(Dictionary<string, object> p)
                    => (Get(gd.Chess(Get(p, "id") as string), "bonds") as List<object> ?? new List<object>()).Contains(ctx.focus);
                order = order.Where(Mem).Concat(order.Where(p => !Mem(p))).ToList();
            }
            // §37.37：维多利亚让携带装备的成员伤害提升——除生存装备外先给维多利亚成员
            if (ctx.focus == "victoriaShip" && Truthy(Get(Get(ps.bonds, "victoriaShip"), "active"))
                && (Get(rec, "category") as string) != "SURVIVAL")
            {
                bool Vic(Dictionary<string, object> p)
                    => (Get(gd.Chess(Get(p, "id") as string), "bonds") as List<object> ?? new List<object>())
                        .Contains("victoriaShip");
                order = order.Where(Vic).Concat(order.Where(p => !Vic(p))).ToList();
            }
            return order.FirstOrDefault(Free);
        }

        /// <summary>`lendsEquipment(m, ps, bond)`：这条策略把 focus 顶层成员的装备借给相邻干员的档位；0 = 不借。</summary>
        static double LendsEquipment(IMatchGameData gd, MatchPlayerState ps, string bond)
        {
            var rec = bond != null ? gd.Bond(bond) : null;
            foreach (var raw in Get(rec, "buffs") as List<object> ?? new List<object>())
            {
                var x = raw as Dictionary<string, object>;
                var bbStr = Get(x, "bbStr") as Dictionary<string, object>;
                if (!Equals(Get(bbStr, "valid_in_band"), ps.bandId)) continue;
                double tier = Num(Get(Get(x, "bb"), "filter_item_level"));
                if (tier > 0) return tier;
            }
            return 0;
        }

        /// <summary>`bondList(s)`：逗号分隔的盟约 id 列表。</summary>
        static List<string> SplitBonds(string s)
            => (s ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        /// <summary>`planLevel(m, ps)`：计划点名的调度中心下限（封顶 BOT_MAX_LEVEL），null = 没点名。</summary>
        static double? PlanLevel(Dictionary<string, object> plan)
        {
            var econ = Get(plan, "economy") as Dictionary<string, object>;
            var lv = Get(econ, "level");
            if (lv == null) return null;
            return Math.Min(KitShared.Num(lv), BOT_MAX_LEVEL);
        }

        /// <summary>机器人的调度中心升级（最多 6 次；早期要等阵容满，后期 6 人核心就够）。</summary>
        public static void LevelUp(IMatchBotBuyHost m, MatchPlayerState ps, bool spare = false, IBotPolicy policy = null)
        {
            var gd = ps.gd ?? m.Gd;
            if (policy != null)
            {
                // 0.4：自定义策略只在允许时升级一次；买得起的核心合成优先
                if (!policy.CanLevel(m, ps) || ps.offers.Count > 0) return;
                var slots0 = Get(ps.shop, "slots") as List<object> ?? new List<object>();
                foreach (var raw in slots0)
                {
                    var s = raw as Dictionary<string, object>;
                    if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) continue;
                    if (ps.PriceOf(s) <= ps.funds && ps.CompletesChessMerge(Get(s, "id") as string)
                        && policy.Core(m, ps, Get(s, "id") as string)) return;
                }
                TryDo(() => ps.LevelUp());
                return;
            }
            for (int guard = 0; guard < 6; guard++)
            {
                double level = Num(Get(ps.shop, "level"));
                if (level >= gd.MaxShopLevel) return;
                double price = Math.Max(0, Num(Get(ps.shop, "upgradePrice")));
                if (ps.funds < price) return;
                int r = m.Round;
                // 0.4：计划的 economy.holdLevel / level 下限先于回合目标
                var plan = AiPlan.PlanOf(r, ps, null);
                var econ = Get(plan, "economy") as Dictionary<string, object>;
                if (Truthy(Get(econ, "holdLevel")) && level >= Num(Get(econ, "level"))) return;
                var floor = PlanLevel(plan);
                if (floor != null && level < floor.Value)
                {
                    if (ps.funds - price < FundsReserve(m, ps) || !TryDo(() => ps.LevelUp())) return;
                    continue;
                }
                // §37.38：不超过 BOT_MAX_LEVEL —— 除非下一级开出真人的自选槽位（AI 托管）
                if (level >= BOT_MAX_LEVEL && !DiyOpensAt(ps, level + 1)) return;
                double target = LEVEL_TARGET[Math.Min(LEVEL_TARGET.Length - 1, r)];
                double nextTarget = LEVEL_TARGET[Math.Min(LEVEL_TARGET.Length - 1, r + 1)];
                // 早期要等阵容满（先买人）；后期 6 人核心就够
                bool boardReady = ps.AllChess().Count >= (r <= 4 ? ps.DeployCap : Math.Min(ps.DeployCap, 6));
                bool want = price == 0;
                if (!want && level < target && (boardReady || r >= 6)) want = true;
                // 真人下一级的自选槽位（AI 托管）：提前一回合（DIY_PIECE_BONUS）
                if (!want && boardReady && level < nextTarget && DiyOpensAt(ps, level + 1)) want = true;
                if (!want && level < nextTarget && price <= 2 && boardReady) want = true;
                if (!want && spare && ps.funds >= price + 1 + FundsReserve(m, ps)
                    && level < nextTarget + 1 && boardReady) want = true;
                if (!want && ps.funds >= price + 14) want = true;
                if (!want || !TryDo(() => ps.LevelUp())) return;
            }
        }
    }
}
