// Stronghold.Sim / Match/MatchSettle.cs
//
// 逐行移植自原工程 server/match/match/settle.js 的**回合结算**部分（第 602 批）：
//   * `settle(plan, uniteResult)`——每回合的生命扣减（联防漏怪者按存活数、其余按自家漏怪，封顶
//     `lpCapPerRound`）、战果统计与逐单位合计（MVP 用的 unitStats）、赏金金币、IN_BATTLE 层数增益、
//     `CHAR_DAMAGE` 播报、`onBattleResult` 分派、淘汰判定、清场地与观战、AI 表情、SETTLE 计时；
//   * `_charDamageTickers(ps, r)`——每位上场单位按最高伤害档播一次；
//   * `eliminateBroken()`——生命归零者淘汰；
//   * `afterSettle()`——没人活着就结算终局，否则下一回合。
// `finish()`（RESULT 终局帧）另批移植。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>回合结算要读 / 要转交的一局。</summary>
    public interface IMatchSettleHost
    {
        string Phase { get; set; }
        /// <summary>`this.runner`（结算时置空）。</summary>
        object Runner { get; set; }
        void StopClientCombat();
        List<MatchPlayerState> Order { get; }
        List<MatchPlayerState> AlivePlayers();
        IMatchGameData Gd { get; }
        Dictionary<string, Dictionary<string, object>> LastResults { get; }
        /// <summary>`this.uniteResultView`（结算视图的联防结果；没有为 null）。</summary>
        object UniteResultView { get; set; }
        void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
        /// <summary>`this.tickerFor(kind, params, extra)`。</summary>
        void TickerFor(string kind, List<object> parameters, Dictionary<string, object> extra);
        /// <summary>`ps.eliminate(round)`。</summary>
        void Eliminate(MatchPlayerState ps, int round);
        void Toast(MatchPlayerState ps, string kind, string text);
        /// <summary>`this.tickerText(msg(...), priority)`（msg 是 `{msgid, params}` 对象）。</summary>
        void TickerText(object text, int priority);
        /// <summary>`this.fields = []`。</summary>
        void ResetFields();
        void ClearWatchers();
        void MarkPublic();
        /// <summary>`onSettle(this)`（botEmotes.js）。</summary>
        void OnSettleEmotes();
        void ResetRoundCounters();
        void SetDeadline(double seconds, Action onExpire, bool silent);
        void AfterSettle();
        void StartRound(int round);
        void Finish(bool victory, string reason);
        int Round { get; }
        bool SoloUntimed { get; }
    }

    public static class MatchSettle
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static List<object> Arr(object o) => o as List<object>;

        static double N(object v) => KitShared.Num(v);

        /// <summary>`ps.stats[key] += v`（缺键按 0）。</summary>
        static void AddStat(MatchPlayerState ps, string key, double v)
        {
            ps.stats.TryGetValue(key, out var cur);
            ps.stats[key] = N(cur) + v;
        }

        /// <summary>SETTLE：扣生命、记战果、发赏金、加层数、播报、淘汰、清场，然后 3 秒后进下一步。</summary>
        public static void Settle(IMatchSettleHost m, MatchUnite.UnitePlan plan, Dictionary<string, object> uniteResult)
        {
            m.Phase = Phase.SETTLE;
            m.Runner = null;
            m.StopClientCombat();
            // 战斗里挂着的层数增益：活着的下面落成永久，其余的作废
            foreach (var ps in m.Order)
                if (ps.pendingLayerGains != null) { ps.pendingLayerGains = null; ps.Dirty(); }
            double cap = m.Gd.LpCapPerRound;
            // 完全没跑起来的联防（合成结果）不能白抹掉漏怪者的损失：仍按自家漏怪计
            bool uniteRan = plan != null && uniteResult != null && !Json.Truthy(Get(uniteResult, "synthetic"));
            Dictionary<string, int> survivors = uniteRan ? MatchUnite.UniteSurvivors(plan, uniteResult) : null;
            // 给 SETTLE 视图的联防结果（客户端据此弹官方结果框）
            Dictionary<string, object> view = null;
            if (uniteRan && plan.leakers.Count > 0)
            {
                double through = 0;
                foreach (var lk in plan.leakers)
                    through += Math.Max(0, survivors.TryGetValue(lk.playerId, out var sv) ? sv : 0);
                view = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["through"] = through,
                    ["helpers"] = plan.helpers.Select(p => (object)p.playerId).ToList(),
                    ["leakers"] = plan.leakers.Select(p => (object)p.playerId).ToList(),
                    ["losses"] = new Dictionary<string, object>(StringComparer.Ordinal),
                };
            }
            m.UniteResultView = view;
            var alive = m.AlivePlayers();
            foreach (var ps in alive)
            {
                var r = m.LastResults != null && m.LastResults.TryGetValue(ps.playerId, out var rr) && rr != null
                    ? rr
                    : new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["leaked"] = new List<object>(), ["perfect"] = true, ["coins"] = 0.0,
                        ["layerGains"] = new Dictionary<string, object>(StringComparer.Ordinal),
                        ["killed"] = 0.0, ["damageDealt"] = 0.0,
                    };
                int counted = (Arr(Get(r, "leaked")) ?? new List<object>())
                    .Count(l => l != null && !Equals(Get(l as Dictionary<string, object>, "counted"), false));
                bool isLeaker = uniteRan && plan.leakers.Any(p => p.playerId == ps.playerId);
                double loss = isLeaker
                    ? Math.Min(cap, survivors.TryGetValue(ps.playerId, out var sv) ? sv : 0)
                    : Math.Min(cap, counted);
                if (view != null) ((Dictionary<string, object>)view["losses"])[ps.playerId] = loss;
                ps.lp -= loss;
                AddStat(ps, "lpLost", loss);
                AddStat(ps, "leaks", counted);
                AddStat(ps, "kills", N(Get(r, "killed")));
                AddStat(ps, "dmgDealt", N(Get(r, "damageDealt")));
                AddStat(ps, "healing", N(Get(r, "healingDone")));
                if (!Equals(Get(r, "perfect"), false) && counted == 0)
                    AddStat(ps, "perfectRounds", 1);
                // 赏金金币（自家战斗 + 联防击杀）进下一次休整期
                double coins = Math.Max(0, Math.Truncate(N(Get(r, "coins"))));
                var perPlayer = Get(uniteResult, "perPlayer") as Dictionary<string, object>;
                var up = Get(perPlayer, ps.playerId) as Dictionary<string, object>;
                if (up != null)
                {
                    coins += Math.Max(0, Math.Truncate(N(Get(up, "coins"))));
                    AddStat(ps, "dmgDealt", N(Get(up, "damageDealt")));
                    AddStat(ps, "kills", N(Get(up, "killed")));
                }
                ps.creditedKills += Spec.CreditedKillsOf(r) + Spec.CreditedKillsOf(up);
                // 完美结算的赏金（战术特训）
                foreach (var b in ps.bounties)
                {
                    var card = Get(b, "card") as Dictionary<string, object>;
                    if ((Get(card, "payout") as string) == "perfect" && counted == 0
                        && !Equals(Get(r, "perfect"), false))
                        coins += N(Get(card, "coin"));
                }
                if (coins > 0)
                {
                    ps.pendingFunds += coins;
                    AddStat(ps, "fundsGained", coins);
                }
                foreach (var b in ps.bounties)
                    b["roundsLeft"] = N(Get(b, "roundsLeft")) - 1;
                ps.bounties = ps.bounties.Where(b => N(Get(b, "roundsLeft")) > 0).ToList();
                // IN_BATTLE 的层数增益（只普通战斗），最多到 BOND_LAYER_CAP
                MatchCommon.CommitBattleLayerGains(m.Gd, ps, Get(r, "layerGains") as Dictionary<string, object>,
                    (p, ev, ctx) => m.Dispatch(p, ev, ctx));
                CharDamageTickers(m, ps, r);
                // 规程：临时层数保留过 SETTLE，进入下一休整期时才转换。
                MatchCommon.ApplyTempLayers(m.Gd, ps, r);
                m.Dispatch(ps, "onBattleResult", KitShared.M(
                    "result", r, "lpLoss", loss,
                    "perfect", counted == 0 && !Equals(Get(r, "perfect"), false),
                    "unite", uniteResult));
                ps.Recompute();
            }
            EliminateBroken(m);
            m.ResetFields();
            m.ClearWatchers();
            m.MarkPublic();
            m.OnSettleEmotes();
            m.SetDeadline(Json.Num(MatchCommon.DELAYS["SETTLE"], 0) / 1000.0,
                () => AfterSettle(m), m.SoloUntimed);
        }

        /// <summary>
        /// `CHAR_DAMAGE` 播报：场上每个单位一次（它自己的最高档）；战斗中造出来的（召唤物，没有棋盘 uid）
        /// 按单位种类各算一次（取这一类里最高的）—— 一次战果通报的单位数不会超过编成里的种类数。
        /// </summary>
        public static void CharDamageTickers(IMatchSettleHost m, MatchPlayerState ps, Dictionary<string, object> r)
        {
            var broadcasts = (Arr(Get(m.Gd.Config, "broadcasts")) ?? new List<object>())
                .OfType<Dictionary<string, object>>()
                .Where(b => (Get(b, "type") as string) == "CHAR_DAMAGE" && Arr(Get(b, "params")) != null)
                .ToList();
            var steps = broadcasts
                .Select(b => N((Arr(Get(b, "params")) ?? new List<object>()).FirstOrDefault()))
                .Where(n => n > 0)
                .OrderByDescending(n => n)
                .ToList();
            if (steps.Count == 0) return;
            var board = new HashSet<object>(ps.board.Values.Select(p => Get(p, "uid")));
            var order = new List<string>();
            var best = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var u in (Arr(Get(r, "unitStats")) ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                object uid = Get(u, "uid");
                bool isUid = uid is double d && Math.Floor(d) == d && board.Contains(uid);
                string key = isUid
                    ? "uid:" + ((double)uid).ToString("0", CultureInfo.InvariantCulture)
                    : "def:" + (Get(u, "defId") as string ?? "");
                if (!best.TryGetValue(key, out var cur))
                {
                    order.Add(key);
                    best[key] = u;
                }
                else if (N(Get(u, "dmg")) > N(Get(cur, "dmg")))
                {
                    best[key] = u;
                }
            }
            foreach (var key in order)
            {
                var u = best[key];
                double dmg = N(Get(u, "dmg"));
                var hit = steps.FirstOrDefault(s => dmg >= s);
                if (hit <= 0) continue;
                string name = Get(u, "name") as string ?? Get(u, "defId") as string;
                m.TickerFor("CHAR_DAMAGE", new List<object>
                {
                    ps.name, name, hit.ToString("0", CultureInfo.InvariantCulture),
                }, KitShared.M("playerId", ps.playerId,
                    "param", hit.ToString("0", CultureInfo.InvariantCulture)));
            }
        }

        /// <summary>生命已经没了的活人淘汰掉（结算扣完生命后调用；测试台跳回合前也走同一份）。</summary>
        public static void EliminateBroken(IMatchSettleHost m)
        {
            foreach (var ps in m.AlivePlayers())
            {
                if (!(ps.lp <= 0)) continue;
                ps.lp = 0;
                m.Eliminate(ps, m.Round);
                m.Toast(ps, "error", "你的目标生命值耗尽，已被淘汰");
                m.TickerText(KitShared.M(
                        "msgid", "{name}博士的目标生命值已耗尽",
                        "params", KitShared.M("name", ps.name)),
                    MatchCommon.FLOW_TICKER_PRIORITY);
            }
        }

        /// <summary>SETTLE 的 3 秒过去：没人活着就终局，否则重置 AI 合成计数并开下一回合。</summary>
        public static void AfterSettle(IMatchSettleHost m)
        {
            if (m.AlivePlayers().Count == 0) { m.Finish(false, "eliminated"); return; }
            m.ResetRoundCounters();
            m.StartRound(m.Round + 1);
        }
    }
}
