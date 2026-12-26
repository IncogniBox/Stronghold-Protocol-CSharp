// Stronghold.Sim / Match/MatchSpDraftHost.cs
//
// 第 656 批：把机变草稿（`spDraft.js` 的 enterSpDraft / startSpTurn / scheduleSpBot / _applyCard / finishSpDraft，
// 608 批的助手已对拍）接到一局上 —— `MatchSession : IMatchSpDraftFlowHost`：
//   * 草稿状态（`this.sp`：family / name / desc / eventId / cards / order / idx / picks / taken / untimed）；
//   * 一轮计时（首个 `spFirst`、此后 `spTurn`）、AI 席位 `scaled(BOT_ACTION)` 后挑牌、收尾进休整期；
//   * 落地侧：`applyCard`（choices.js 的注册表 → 家族默认）、悬赏 / 教鞭 / 重构决策、`rollItemId` / `rollPool`。
// 生产侧不再需要 SpDraftHost 替身：本局自己就是 `IMatchSpDraftHost` / `IMatchSpRollHost` / `IChoiceApplyHost`。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>机变草稿的**编排**（进入、轮次计时、AI 席位、收尾）要读的一局。</summary>
    public interface IMatchSpDraftFlowHost : IMatchSpDraftHost
    {
        new string Phase { get; set; }
        new MatchSpState Sp { get; set; }
        List<MatchPlayerState> Order { get; }
        MatchPlayerState PlayerById(string playerId);
        bool IsSolo { get; }
        bool AiPicksLast { get; }
        bool SoloUntimed { get; }
        Rng RngDraft { get; }
        double Deadline { get; set; }
        double Scaled(double ms);
        void SetDeadline(double seconds);
        void SetDeadline(double seconds, Action onExpire);
        object Later(double ms, Action fn);
        void Cancel(object handle);
        object TurnTimer { get; set; }
        int TurnToken { get; set; }
        bool BotControlled(string playerId);
        bool IsBot(string playerId);
        int Round { get; }
        string StageId { get; }
        bool BondLive(string bondId);
        /// <summary>`this.beforePrepOffers()`（没有草稿时直接进休整期窗口）。</summary>
        void BeforePrepOffers();
    }

    public static class MatchSpDraftFlow
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static List<int> Available(IMatchSpDraftFlowHost m, MatchSpState s)
            => s.cards.Where(c => MatchSpDraft.SpCardAvailable(m, c))
                .Select(c => (int)Json.Num(Get(c, "idx"))).ToList();

        /// <summary>`SP_DRAFT`：生成一桌卡，洗牌（非单人）+「AI 最后」分组，建起草状态并开第一轮。</summary>
        public static void EnterSpDraft(IMatchSpDraftFlowHost m)
        {
            var alive = m.Order?.Where(p => p != null && p.alive).ToList() ?? new List<MatchPlayerState>();
            var draft = MatchChoices.GenerateDraft(m.Gd, m.RngDraft, m.Round, new ChoiceDraftOpts
            {
                stageId = m.StageId,
                bondAvailable = m.BondLive,
                itemAvailable = m.ItemCanGain,
            });
            if (draft == null || alive.Count == 0) { m.BeforePrepOffers(); return; }
            m.Phase = Phase.SP_DRAFT;
            var order = alive.Select(p => p.playerId).ToList();
            if (!m.IsSolo) m.RngDraft.Shuffle(order);
            order = HumansFirst(m, order);
            var cards = (Get(draft, "cards") as List<object> ?? new List<object>())
                .OfType<Dictionary<string, object>>().ToList();
            m.Sp = new MatchSpState
            {
                family = Get(draft, "family"), name = Get(draft, "name"),
                desc = Get(draft, "desc"), eventId = Get(draft, "eventId"),
                cards = cards, order = order, idx = 0, untimed = m.SoloUntimed, turnDeadline = 0,
            };
            m.SetDeadline(0);
            StartSpTurn(m);
            m.MarkPublic();
        }

        /// <summary>「AI 队友最后选择」：真人全在前、AI 全在后（两组内部保持原序）。</summary>
        public static List<string> HumansFirst(IMatchSpDraftFlowHost m, List<string> order)
        {
            if (!m.AiPicksLast) return order;
            var humans = order.Where(pid => !m.IsBot(pid)).ToList();
            humans.AddRange(order.Where(m.IsBot));
            return humans;
        }

        /// <summary>起草的下一轮：跳过已挑 / 离席的，排本轮计时（超时随机拿一张），AI 席位立刻挑。</summary>
        public static void StartSpTurn(IMatchSpDraftFlowHost m)
        {
            var s = m.Sp;
            if (s == null) return;
            m.Cancel(m.TurnTimer);
            m.TurnTimer = null;
            while (s.idx < s.order.Count)
            {
                var p = m.PlayerById(s.order[s.idx]);
                if (p != null && p.alive && !s.picks.ContainsKey(p.playerId)) break;
                s.idx++;
            }
            var available = Available(m, s);
            if (s.idx >= s.order.Count || available.Count == 0)
            {
                m.SetDeadline(0);
                m.Later(0, () => FinishSpDraft(m));
                return;
            }
            int token = m.TurnToken + 1;
            m.TurnToken = token;
            if (!s.untimed)
            {
                bool first = s.idx == 0;
                double secs = first ? m.Gd.Timer("spFirst") : m.Gd.Timer("spTurn");
                m.SetDeadline(secs, () =>
                {
                    if (m.Phase != Phase.SP_DRAFT || token != m.TurnToken) return;
                    var p = m.PlayerById(MatchSpDraft.SpTurn(m.Sp));
                    if (p == null) return;
                    var avail = Available(m, m.Sp);
                    if (avail.Count == 0) { FinishSpDraft(m); return; }
                    MatchSpDraft.ApplyCard(m, p, avail[(int)Math.Floor(m.RngDraft.Next() * avail.Count)]);
                });
                s.turnDeadline = m.Deadline;
            }
            else m.SetDeadline(0);
            var cur = m.PlayerById(MatchSpDraft.SpTurn(s));
            if (cur != null && m.BotControlled(cur.playerId)) ScheduleSpBot(m);
            m.MarkPublic();
        }

        /// <summary>AI 席位（或 AI 托管）的回合：`scaled(BOT_ACTION)` 后挑（`botPickCard` 的评分）。</summary>
        public static void ScheduleSpBot(IMatchSpDraftFlowHost m)
        {
            int token = m.TurnToken;
            m.Later(m.Scaled(KitShared.Num(MatchCommon.DELAYS["BOT_ACTION"])), () =>
            {
                if (m.Phase != Phase.SP_DRAFT || token != m.TurnToken || m.Sp == null) return;
                var p = m.PlayerById(MatchSpDraft.SpTurn(m.Sp));
                if (p == null || !m.BotControlled(p.playerId)) return;
                var avail = Available(m, m.Sp);
                if (avail.Count == 0) return;
                MatchSpDraft.ApplyCard(m, p, m.BotPickCard(p, m.Sp.cards, avail));
            });
        }

        /// <summary>收尾：清本轮计时，进休整期的窗口排队（`beforePrepOffers`）。</summary>
        public static void FinishSpDraft(IMatchSpDraftFlowHost m)
        {
            (m as IMatchAuditHost)?.Audit?.CheckBeforeFinishSpDraft();
            if (m.Phase != Phase.SP_DRAFT) return;
            m.Cancel(m.TurnTimer);
            m.TurnTimer = null;
            m.BeforePrepOffers();
        }
    }

    public sealed partial class MatchSession : IMatchSpDraftFlowHost, IMatchSpRollHost, IChoiceApplyHost
    {
        // ---- IMatchSpDraftFlowHost -------------------------------------------------------------------------------------
        object IMatchSpDraftFlowHost.TurnTimer
        {
            get => _turnTimer;
            set => _turnTimer = value;
        }
        int IMatchSpDraftFlowHost.TurnToken
        {
            get => _turnToken;
            set => _turnToken = value;
        }
        void IMatchSpDraftFlowHost.SetDeadline(double seconds) => SetDeadline(seconds, null, false);
        void IMatchSpDraftFlowHost.SetDeadline(double seconds, Action onExpire) => SetDeadline(seconds, onExpire, false);
        public void BeforePrepOffers() => MatchRoundStart.BeforePrepOffers(this);

        // ---- IMatchSpDraftHost -----------------------------------------------------------------------------------------
        public void ApplyCardEffects(MatchPlayerState ps, Dictionary<string, object> card)
            => MatchChoices.ApplyCard(this, new ChoicePlayerAdapter(ps), card);
        public void OnPickCard(MatchPlayerState ps, Dictionary<string, object> card)
            => MatchBotEmotes.OnPickCard(this, ps, card);
        public void ScheduleSpBot() => MatchSpDraftFlow.ScheduleSpBot(this);
        public void Dirty(MatchPlayerState ps) => ps.Dirty();
        public int BotPickCard(MatchPlayerState ps, List<Dictionary<string, object>> cards, List<int> indices)
            => (int)KitShared.Num((BotFor(ps)?.PickCard ?? ((m, p, c, ix) => MatchBot.BotPickCard(m, p, c, ix)))
                (this, ps, cards, indices));

        // ---- IMatchSpRollHost ------------------------------------------------------------------------------------------
        IMatchChessDrawPool IMatchSpRollHost.Pool => _drawPool ??= new SessionDrawPool(pool);
        bool IMatchSpRollHost.ChessExcluded(Dictionary<string, object> rec) => ChessExcluded(rec);

        // ---- IChoiceApplyHost ------------------------------------------------------------------------------------------
        static MatchPlayerState PsOf(IChoicePlayer p) => p is ChoicePlayerAdapter a ? a.Ps : null;
        IEnumerable<IChoicePlayer> IChoiceApplyHost.AlivePlayers()
            => order.Where(p => p.alive).Select(p => (IChoicePlayer)new ChoicePlayerAdapter(p));
        public bool RunKey(IChoicePlayer ps, string key, string hook, Dictionary<string, object> ctx,
            Dictionary<string, object> ev)
            => dispatcher.RunKey(PsOf(ps), key, hook, ctx, ev);
        public void Dispatch(IChoicePlayer ps, string hook, Dictionary<string, object> ev, string skipKey)
            => DispatchResult(PsOf(ps), hook, ev, false, skipKey);
        public void AddBounty(IChoicePlayer ps, Dictionary<string, object> src)
            => MatchSpDraft.AddBounty(this, PsOf(ps), src);
        public string RollItemId(Dictionary<string, object> opts)
        {
            var o = new RollItemOptions();
            if (opts != null)
            {
                if (Get(opts, "pool") is string poolId) o.pool = poolId;
                if (Get(opts, "tier") is double tier) o.tier = tier;
                if (Get(opts, "minTier") is double minTier) o.minTier = minTier;
                if (Get(opts, "maxTier") is double maxTier) o.maxTier = maxTier;
                if (Get(opts, "shopLevel") is double shopLevel) o.shopLevel = shopLevel;
                if (Get(opts, "exclude") is List<object> excl) o.exclude = excl.OfType<string>().ToList();
            }
            return MatchSpDraft.RollItemId(this, o);
        }

        /// <summary>`this.sp` 的公开投影（publicView 的 sp 块按 JS 形状读）。</summary>
        Dictionary<string, object> SpView()
        {
            if (sp == null) return null;
            var picks = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in sp.picks) picks[kv.Key] = (double)kv.Value;
            var taken = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in sp.taken) taken[kv.Key.ToString()] = kv.Value;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["family"] = sp.family, ["name"] = sp.name, ["desc"] = sp.desc, ["eventId"] = sp.eventId,
                ["cards"] = sp.cards.Cast<object>().ToList(),
                ["order"] = sp.order.Cast<object>().ToList(),
                ["picks"] = picks, ["taken"] = taken,
                ["untimed"] = sp.untimed,
            };
        }
    }
}
