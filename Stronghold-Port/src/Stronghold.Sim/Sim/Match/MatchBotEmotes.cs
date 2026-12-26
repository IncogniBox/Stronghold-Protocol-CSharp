// Stronghold.Sim / Match/MatchBotEmotes.cs
//
// 逐行移植自原工程 server/match/botEmotes.js：AI 队友的表情反应（社交启发式，不是官方玩法规则）。
// 只有人机混合局会触发；不改随机数、决策、定时器或战斗。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>表情反应需要的对局读数（JS 的 `m`）。</summary>
    public interface IEmoteMatch
    {
        /// <summary>`m.order`（按座位顺序的棋手）。</summary>
        List<MatchPlayerState> Order { get; }
        /// <summary>`m.alivePlayers()`。</summary>
        List<MatchPlayerState> AlivePlayers();
        /// <summary>`m.sched.now()`。</summary>
        double Now { get; }
        /// <summary>`m.broadcast(payload)`。</summary>
        void Broadcast(Dictionary<string, object> payload);
        /// <summary>`m.lastResults`（没有这位棋手的条目时为 null）。</summary>
        Dictionary<string, object> LastResultOf(string playerId);
        /// <summary>`m.round`。</summary>
        int Round { get; }
        /// <summary>`m._botEmotesSettledRound`（未设置 = null）。</summary>
        int? SettledRound { get; set; }
        /// <summary>`m._botEmotesMerges`（每位棋手本回合的合成次数）。</summary>
        Dictionary<string, int> MergeCounts { get; set; }
    }

    public static class MatchBotEmotes
    {
        /// <summary>SP_BOT_EMOTES=0 关掉全部入口（调用方把环境读成这个开关）。</summary>
        public static bool BOT_EMOTES_ON = true;

        /// <summary>shared/constants.js EMOTE_COOLDOWN_MS（聊天冷却 1000 ms）。</summary>
        public const double EMOTE_COOLDOWN_MS = 1000;

        public static string E(string name) => "autochess_battle_" + name;

        /// <summary>局里同时有人类与 AI 队友。</summary>
        public static bool HasHumans(IEmoteMatch m)
        {
            var order = m?.Order;
            if (order == null) return false;
            return order.Any(p => p != null && !p.isBot) && order.Any(p => p != null && p.isBot);
        }

        /// <summary>AI 发一条表情（冷却中 / 非 AI / 已淘汰 / 不在目录里都拒绝）。</summary>
        public static bool SendEmote(IEmoteMatch m, MatchPlayerState p, string id)
        {
            if (!BOT_EMOTES_ON || !HasHumans(m) || p == null || !p.isBot || !p.alive) return false;
            if (id == null || !EmoteCatalog.EMOTES.Contains(id)) return false;
            double now = m.Now;
            if (!double.IsNaN(p.lastEmoteAt) && !double.IsInfinity(p.lastEmoteAt)
                && now - p.lastEmoteAt < EMOTE_COOLDOWN_MS) return false;
            p.lastEmoteAt = now;
            m.Broadcast(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "m.emote", ["playerId"] = p.playerId, ["id"] = id,
            });
            return true;
        }

        /// <summary>人类发了表情 → 至多一位不在冷却中的 AI 回一句。</summary>
        public static bool OnHumanEmote(IEmoteMatch m, string senderId, string id)
        {
            if (!BOT_EMOTES_ON || !HasHumans(m)) return false;
            if (!m.Order.Any(p => p.playerId == senderId && !p.isBot)) return false;
            var replies = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [E("thanks")] = E("noproblem"),
                [E("sorry")] = E("noproblem"),
                [E("nice_cooperate")] = E("thanks"),
                [E("happy")] = E("happy"),
                [E("call")] = E("playingcool"),
                [E("playingcool")] = E("happy"),
                [E("sad")] = E("sad"),
            };
            if (!replies.TryGetValue(id ?? "", out var reply)) return false;
            foreach (var p in m.Order)
                if (p.isBot && SendEmote(m, p, reply)) return true;
            return false;
        }

        /// <summary>AI 抽到悬赏卡 → 思考表情。</summary>
        public static bool OnPickCard(IEmoteMatch m, MatchPlayerState p, Dictionary<string, object> card)
            => (card?.GetValueOrDefault("kind") as string) == "bounty" && SendEmote(m, p, E("thinking"));

        /// <summary>联防开始 → 参战的 AI helper 说「合作愉快」。</summary>
        public static bool OnStartUnite(IEmoteMatch m, MatchUnite.UnitePlan plan)
        {
            bool sent = false;
            foreach (var p in plan?.helpers ?? new List<MatchPlayerState>())
                if (p.isBot && SendEmote(m, p, E("nice_cooperate"))) sent = true;
            return sent;
        }

        /// <summary>结算时这位棋手该说哪一句（伤害第一 / 漏怪 / 完美 / 有金币）。</summary>
        public static string PickSettleEmote(IEmoteMatch m, MatchPlayerState p)
        {
            var r = m.LastResultOf(p.playerId);
            if (r == null) return null;
            var ranked = m.AlivePlayers()
                .Where(q => m.LastResultOf(q.playerId) != null)
                .OrderByDescending(q => KitShared.Num(KitShared.Get(m.LastResultOf(q.playerId), "killed")))
                .ThenByDescending(q => KitShared.Num(KitShared.Get(m.LastResultOf(q.playerId), "damageDealt")))
                .ToList();
            if (ranked.Count > 1 && ReferenceEquals(ranked[0], p) && KitShared.Num(KitShared.Get(r, "killed")) > 0)
                return E("call");
            var leaks = (KitShared.Get(r, "leaked") as List<object> ?? new List<object>())
                .Count(l => l is Dictionary<string, object> d && !(KitShared.Get(d, "counted") is bool b && !b));
            if (leaks > 0) return E("scared");
            if (!(KitShared.Get(r, "perfect") is bool pf && !pf)) return E("playingcool");
            if (KitShared.Num(KitShared.Get(r, "coins")) > 0) return E("thanks");
            return null;
        }

        /// <summary>结算回合：每位还活着的 AI 发一句（同一回合只发一次）。</summary>
        public static bool OnSettle(IEmoteMatch m)
        {
            if (!BOT_EMOTES_ON || !HasHumans(m) || m.SettledRound == m.Round) return false;
            m.SettledRound = m.Round;
            bool sent = false;
            foreach (var p in m.AlivePlayers())
                if (p.isBot)
                {
                    if (SendEmote(m, p, PickSettleEmote(m, p))) sent = true;
                }
            return sent;
        }

        /// <summary>同一棋手本回合第 3 次合成 → 惊讶。</summary>
        public static bool OnMerge(IEmoteMatch m, MatchPlayerState p, Dictionary<string, object> info)
        {
            if (!BOT_EMOTES_ON || !HasHumans(m) || p == null || !p.isBot || !p.alive) return false;
            if ((info?.GetValueOrDefault("kind") as string) != "chess") return false;
            var counts = m.MergeCounts ?? (m.MergeCounts = new Dictionary<string, int>(StringComparer.Ordinal));
            int n = (counts.TryGetValue(p.playerId, out var cur) ? cur : 0) + 1;
            counts[p.playerId] = n;
            return n == 3 && SendEmote(m, p, E("scared"));
        }

        /// <summary>人类送礼物 → 收到礼物的 AI 道谢（按可信的来源 id 判定）。</summary>
        public static bool OnGiftTicker(IEmoteMatch m, MatchPlayerState recipient, string fromPlayerId)
            => m.Order.Any(p => p.playerId == fromPlayerId && !p.isBot && !ReferenceEquals(p, recipient))
               && SendEmote(m, recipient, E("thanks"));

        /// <summary>新回合清空合成计数。</summary>
        public static void ResetRoundCounters(IEmoteMatch m)
        {
            if (m.MergeCounts != null) m.MergeCounts.Clear();
        }
    }
}
