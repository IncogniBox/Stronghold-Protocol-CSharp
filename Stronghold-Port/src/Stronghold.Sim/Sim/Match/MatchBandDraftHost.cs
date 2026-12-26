// Stronghold.Sim / Match/MatchBandDraftHost.cs
//
// 第 654 批：把策略起草（`phases.js` 的 enterBandDraft / startDraftTurn / scheduleBandBot / _applyBand /
// finishBandDraft，597 批已对拍）接到一局上 —— `MatchSession : IMatchBandDraftFlowHost`：
//   * 起草状态（`this.draft`：order / idx / picks / skipsLeft / focus / untimed / turnDeadline）；
//   * 「AI 队友最后选择」、AI 席位 / AI 托管的上手（`botPickBand`）；
//   * 本轮计时（`_turnTimer` / `_turnToken`）与公开倒计时（deadline = 本轮截止）；
//   * 收尾：没挑的按座位顺序补默认策略，再进预重构 / 战斗确认（预重构的宿主属下一批）。
// `MatchPlayerState.BotControlled` 是「AI 席位或托管」的唯一判据；`DefaultBand` / `PickBand` / `SkipBand` /
// `BandFocus` 走 `MatchBandDraft` 的那一份（`g.band` / `g.bandSkip` / `g.bandFocus` 的意图路由建于其上）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchBandDraftFlowHost, IMatchBotPickHost
    {
        // ---- IMatchBandDraftHost --------------------------------------------------------------------------------------
        public bool AiPicksLast => aiPicksLast;
        public Rng RngDraft => rngDraft;
        public double TimerScale => timerScale;
        /// <summary>`this.players.get(pid)?.isBot`（AI 席位；托管 / 离席不算）。</summary>
        public bool IsBot(string playerId) => PlayerById(playerId)?.isBot == true;

        // ---- IMatchBandDraftFlowHost ----------------------------------------------------------------------------------
        /// <summary>`!!this.setupVote`（整局重抽投票期间不推进起草）。</summary>
        bool IMatchBandDraftFlowHost.SetupVote => setupVote != null;
        /// <summary>`ps.botControlled`（AI 席位与 AI 托管 / 离席）。</summary>
        public bool BotControlled(string playerId) => PlayerById(playerId)?.BotControlled == true;
        object IMatchBandDraftFlowHost.InfoAdvanceTimer
        {
            get => _infoAdvanceTimer;
            set => _infoAdvanceTimer = value;
        }
        object IMatchBandDraftFlowHost.TurnTimer
        {
            get => _turnTimer;
            set => _turnTimer = value;
        }
        int IMatchBandDraftFlowHost.TurnToken
        {
            get => _turnToken;
            set => _turnToken = value;
        }
        double IMatchBandDraftFlowHost.Now => sched.Now();
        void IMatchBandDraftFlowHost.SetDeadline(double seconds) => SetDeadline(seconds, null, false);
        void IMatchBandDraftFlowHost.SetDeadline(double seconds, Action onExpire) => SetDeadline(seconds, onExpire, false);

        public void StartDraftTurn() => MatchBandDraft.StartDraftTurn(this);
        public void ScheduleBandBot() => MatchBandDraft.ScheduleBandBot(this);
        /// <summary>`botPickBand`（bot.js）：合作局里已离席的座位一律按 legacy 起草（0.4 phases.js）。</summary>
        public string BotPickBand(MatchPlayerState ps)
        {
            var strategy = !isSolo && ps != null && !ps.alive ? BotStrategies.Legacy : BotFor(ps);
            return (strategy?.PickBand ?? MatchBot.PickBand)(this, ps);
        }

        // ---- IMatchBotPickHost ----------------------------------------------------------------------------------------
        string IMatchBotPickHost.Difficulty => difficulty;
        IEnumerable<MatchPlayerState> IMatchBotPickHost.OrderPlayers => Order;
        bool IMatchBotPickHost.BandPicked(string playerId) => draft != null && draft.picks.ContainsKey(playerId);
        List<MatchPlayerState> IMatchBotPickHost.AlivePlayers() => AlivePlayerList();
        bool IMatchBotPickHost.BandTaken(string bandId, string playerId)
            => MatchBandDraft.BandTaken(this, bandId, playerId);
        double IMatchBotPickHost.RngBots() => rngBots.Next();
        IEnumerable<KeyValuePair<string, int>> IMatchBotPickHost.PoolLefts(MatchPlayerState ps)
            => pool.Entries.Select(kv => new KeyValuePair<string, int>(kv.Key, Math.Max(0, kv.Value.left)));

        /// <summary>`this.draft` 的公开投影（publicView 的 draft 块按 JS 形状读）。</summary>
        Dictionary<string, object> DraftView()
        {
            if (draft == null) return null;
            var picks = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in draft.picks) picks[kv.Key] = kv.Value;
            var skips = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in draft.skipsLeft) skips[kv.Key] = (double)kv.Value;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["order"] = draft.order.Cast<object>().ToList(),
                ["idx"] = (double)draft.idx,
                ["picks"] = picks,
                ["skipsLeft"] = skips,
                ["turnDeadline"] = draft.turnDeadline,
                ["untimed"] = draft.untimed,
            };
        }
    }
}
