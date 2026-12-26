// Stronghold.Sim / Match/MatchSetupVoteHost.cs
//
// 第 644 批：把 `setupVote.js`（`MatchSetupVote`，已对拍的纯逻辑）接到一局上 ——
// `MatchSession : IMatchSetupVoteHost`，`MatchPlayerState : IMatchVotePlayer`（见 MatchPlayerState.cs）：
//   * 阶段 / 玩家表 / 定时器（`phaseTimer` / `infoAdvanceTimer`）；
//   * 重抽成功后整局字段的落点：图 / 阵营 / 首领 / 禁用与摘除盟约 / 池 / 自选库存 / 版本号；
//   * `buildDiyStock` 转交 `PlayerState.BuildDiyStock`。
// 平台面的 `cancelSetupVote()`（断线 / 离席）改走这里的同一份判据。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        // ---- IMatchSetupVoteHost -------------------------------------------------------------------------------------
        IMatchVotePlayer IMatchSetupVoteHost.Player(string playerId) => Player(playerId) as IMatchVotePlayer;
        List<IMatchVotePlayer> IMatchSetupVoteHost.Humans()
            => order.Where(p => !p.isBot && !p.left).Cast<IMatchVotePlayer>().ToList();
        List<IMatchVotePlayer> IMatchSetupVoteHost.Order => order.Cast<IMatchVotePlayer>().ToList();
        double IMatchSetupVoteHost.Now => sched.Now();
        object IMatchSetupVoteHost.InfoAdvanceTimer { get => _infoAdvanceTimer; set => _infoAdvanceTimer = value; }
        object IMatchSetupVoteHost.PhaseTimer { get => _phaseTimer; set => _phaseTimer = value; }
        Dictionary<string, double> IMatchSetupVoteHost.RerollStartAt => rerollStartAt;
        int IMatchSetupVoteHost.SetupVoteSeq { get => setupVoteSeq; set => setupVoteSeq = value; }
        int IMatchSetupVoteHost.SetupRevision { get => (int)setupRevision; set => setupRevision = value; }
        void IMatchSetupVoteHost.SetDeadline(double seconds) => SetDeadline(seconds, null, false);
        (object stock, List<string> banned) IMatchSetupVoteHost.BuildDiyStock(IMatchVotePlayer ps, HashSet<string> off)
        {
            var (stock, banned) = ((MatchPlayerState)ps).BuildDiyStock(off);
            return (stock, banned);
        }

        // 重抽成功后整局字段的落点（读面走公开属性，写面只在这里）
        string IMatchSetupVoteHost.StageId { get => stageId; set => stageId = value; }
        Dictionary<string, object> IMatchSetupVoteHost.Stage { get => stage; set => stage = value; }
        List<string> IMatchSetupVoteHost.Factions { get => factions; set => factions = value; }
        string IMatchSetupVoteHost.BossId { get => bossId; set => bossId = value; }
        string IMatchSetupVoteHost.HiddenBossId { get => hiddenBossId; set => hiddenBossId = value; }
        List<string> IMatchSetupVoteHost.DisabledBonds { get => disabledBonds; set => disabledBonds = value; }
        List<string> IMatchSetupVoteHost.StaticInactiveBonds { get => staticInactiveBonds; set => staticInactiveBonds = value; }
        List<string> IMatchSetupVoteHost.BannedChess { get => bannedChess; set => bannedChess = value; }
        object IMatchSetupVoteHost.BondChoice { get => bondChoice; set => bondChoice = value as BondChoice; }
        object IMatchSetupVoteHost.Pool { get => pool; set => pool = value as MatchPool.SharedPool; }
        object IMatchSetupVoteHost.BotPath { get => botPath; set => botPath = value; }

        /// <summary>`cancelSetupVote()`：撤掉整局重抽投票，倒计时按剩余时间重新挂上。</summary>
        public void CancelSetupVote() => MatchSetupVote.CancelSetupVote(this);

        /// <summary>`match.requestSetupReroll(playerId, setupRevision)` —— 大厅 `room.rerollSetup` 的入口。</summary>
        public Dictionary<string, object> RequestSetupReroll(string playerId, int revision)
            => MatchSetupVote.RequestSetupReroll(this, playerId, revision);

        /// <summary>`match.cancelSetupReroll(playerId, voteId)` —— 大厅 `room.cancelReroll` 的入口。</summary>
        public Dictionary<string, object> CancelSetupReroll(string playerId, int voteId)
            => MatchSetupVote.CancelSetupReroll(this, playerId, voteId);
    }
}
