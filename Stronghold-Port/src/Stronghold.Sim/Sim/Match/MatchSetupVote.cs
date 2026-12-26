// Stronghold.Sim / Match/MatchSetupVote.cs
//
// 逐行移植自原工程 server/match/match/setupVote.js —— INFO_CHECK 的整局重抽投票：
// 全体真人一致同意（保留房间与玩家设置），暂停 / 恢复倒计时，独立的抽签流与 300 ms 请求节流。
// [ASSUMED] 重制版的便利功能（DESIGN §28.21），不是官方模式规则。
// 对局面按最小接口 `IMatchSetupVoteHost` 承接（阶段 / 玩家表 / 定时器 / 重抽后的整局字段与入场）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>投票要碰的一名棋手（JS 的 `ps`）。</summary>
    public interface IMatchVotePlayer
    {
        string PlayerId { get; }
        bool IsBot { get; }
        bool Left { get; }
        bool Connected { get; }
        bool BotControlled { get; }
        object DiyStock { get; set; }
        List<string> DiyBanned { get; set; }
        bool InfoReady { get; set; }
        void InvalidateDeployMap();
    }

    /// <summary>一票重抽（JS 的 `this.setupVote`）。</summary>
    public sealed class MatchSetupVoteView
    {
        public double id;
        public string proposerId;
        public List<string> voters = new List<string>();
        /// <summary>`agreed`（JS 的 Set：插入序；公开帧按这个顺序列出）。</summary>
        public List<string> agreed = new List<string>();
        public double remainingMs;
    }

    /// <summary>整局重抽需要的一局（JS 的 `m`）。</summary>
    public interface IMatchSetupVoteHost
    {
        bool Disposed { get; }
        bool Ended { get; }
        string Phase { get; }
        IMatchGameData GData { get; }
        double Seed { get; }
        double Now { get; }
        IMatchVotePlayer Player(string playerId);
        /// <summary>`this.order.filter(p => !p.isBot && !p.left)`。</summary>
        List<IMatchVotePlayer> Humans();
        List<IMatchVotePlayer> Order { get; }
        double Deadline { get; set; }
        object InfoAdvanceTimer { get; set; }
        object PhaseTimer { get; set; }
        /// <summary>`this._rerollStartAt`（座位 → 上次发起重抽的时刻；30 s 冷却，成功重抽后清空）。</summary>
        Dictionary<string, double> RerollStartAt { get; }
        int SetupVoteSeq { get; set; }
        int SetupRevision { get; set; }
        MatchSetupVoteView SetupVote { get; set; }
        void Cancel(object handle);
        object Later(double ms, Action fn);
        void SetDeadline(double seconds);
        void MarkPublic();
        void Flush(bool full);
        void ReportError(string label, Exception e);
        void EnterInfoCheck();
        void EnterBandDraft();
        void MaybeEndInfo();
        /// <summary>`ps.buildDiyStock(off)` → `{ stock, banned }`。</summary>
        (object stock, List<string> banned) BuildDiyStock(IMatchVotePlayer ps, HashSet<string> off);

        // 重抽成功后整局字段的落点
        string StageId { get; set; }
        Dictionary<string, object> Stage { get; set; }
        List<string> Factions { get; set; }
        /// <summary>`setupMatchWaves` 的整份排程（重抽后跟着换）。</summary>
        MatchWaves.MatchWavesSetup WavesSetup { get; set; }
        string BossId { get; set; }
        string HiddenBossId { get; set; }
        List<string> DisabledBonds { get; set; }
        List<string> StaticInactiveBonds { get; set; }
        List<string> BannedChess { get; set; }
        /// <summary>`this.bondChoice = bans.choice ?? null`（规程单人局的分组）。</summary>
        object BondChoice { get; set; }
        object Pool { get; set; }
        object BotPath { get; set; }
    }

    public static class MatchSetupVote
    {
        public static Dictionary<string, object> RequestSetupReroll(IMatchSetupVoteHost m, string playerId, int revision)
        {
            if (m.Disposed || m.Ended || m.Phase != "INFO_CHECK") return MatchCommon.Fail("WRONG_PHASE");
            var ps = m.Player(playerId);
            if (ps == null || ps.IsBot || ps.Left || !ps.Connected) return MatchCommon.Fail("NOT_IN_ROOM");
            if (revision != m.SetupRevision) return MatchCommon.Fail("BAD_TARGET", "setup revision changed");
            if (m.SetupVote != null) return MatchCommon.Fail("WRONG_PHASE", "setup reroll vote in progress");
            var humans = m.Humans();
            if (humans.Any(p => !p.Connected)) return MatchCommon.Fail("NOT_READY", "all humans must be connected to vote");
            double now = m.Now;
            // 每个座位每 30 s 只能发起一次（0.4 SETUP_REROLL_COOLDOWN_MS）
            if (m.RerollStartAt.TryGetValue(playerId, out var last) && now - last < 30000)
                return MatchCommon.Fail("RATE", "setup reroll cooldown");
            m.RerollStartAt[playerId] = now;
            var vote = new MatchSetupVoteView
            {
                id = ++m.SetupVoteSeq,
                proposerId = playerId,
                voters = humans.Select(p => p.PlayerId).ToList(),
                remainingMs = m.Deadline > 0 ? Math.Max(1, m.Deadline - now) : 0,
            };
            vote.agreed.Add(playerId);
            m.SetupVote = vote;
            m.Cancel(m.InfoAdvanceTimer);
            m.InfoAdvanceTimer = null;
            m.SetDeadline(0);
            if (humans.Count == 1) return CompleteSetupReroll(m);
            m.MarkPublic();
            m.Flush(true);
            return MatchCommon.Ok();
        }

        public static Dictionary<string, object> VoteSetupReroll(IMatchSetupVoteHost m, IMatchVotePlayer ps, int voteId, bool agree)
        {
            if (m.Phase != "INFO_CHECK" || m.SetupVote == null) return MatchCommon.Fail("WRONG_PHASE");
            var vote = m.SetupVote;
            if (vote.id != voteId) return MatchCommon.Fail("BAD_TARGET", "setup vote changed");
            if (ps == null || !ps.Connected || !vote.voters.Contains(ps.PlayerId)) return MatchCommon.Fail("NOT_IN_ROOM");
            if (!agree) { CancelSetupVote(m); return MatchCommon.Ok(); }
            vote.agreed.Add(ps.PlayerId);
            if (vote.voters.All(id => vote.agreed.Contains(id))) return CompleteSetupReroll(m);
            m.MarkPublic();
            m.Flush(true);
            return MatchCommon.Ok();
        }

        public static Dictionary<string, object> CancelSetupReroll(IMatchSetupVoteHost m, string playerId, int voteId)
        {
            if (m.Disposed || m.Ended || m.Phase != "INFO_CHECK" || m.SetupVote == null) return MatchCommon.Fail("WRONG_PHASE");
            if (m.SetupVote.id != voteId) return MatchCommon.Fail("BAD_TARGET", "setup vote changed");
            var ps = m.Player(playerId);
            if (ps == null || ps.Left || !ps.Connected) return MatchCommon.Fail("NOT_IN_ROOM");
            CancelSetupVote(m);
            return MatchCommon.Ok();
        }

        public static void CancelSetupVote(IMatchSetupVoteHost m)
        {
            var vote = m.SetupVote;
            if (vote == null) return;
            m.SetupVote = null;
            if (m.Phase != "INFO_CHECK" || m.Disposed || m.Ended) return;
            if (vote.remainingMs > 0)
            {
                m.Deadline = m.Now + vote.remainingMs;
                m.PhaseTimer = m.Later(vote.remainingMs, () =>
                {
                    m.PhaseTimer = null;
                    m.EnterBandDraft();
                });
            }
            m.MaybeEndInfo();
            m.MarkPublic();
            m.Flush(true);
        }

        public static Dictionary<string, object> CompleteSetupReroll(IMatchSetupVoteHost m)
        {
            MatchWaves.MatchWavesSetup setup;
            Dictionary<string, object> stage;
            DisabledBonds bans;
            MatchPool.SharedPool pool;
            List<(object stock, List<string> banned)> stocks;
            try
            {
                var rng = Rng.Create(Rng.DeriveSeed(m.Seed, "reroll-setup:" + GameLogicShared.JsNum(m.SetupRevision + 1)));
                setup = MatchWaves.SetupMatchWaves(m.GData, rng);
                stage = string.IsNullOrEmpty(setup.stageId) ? null : m.GData.Stage(setup.stageId);
                bans = MatchPool.DrawDisabledBonds(m.GData, rng);
                pool = new MatchPool.SharedPool(m.GData, bans.banned);
                if (!pool.Entries.Any()) throw new Exception("rerolled chess pool is empty");
                var off = new HashSet<string>(bans.drawn, StringComparer.Ordinal);
                foreach (var b in bans.staticOff) off.Add(b);
                stocks = m.Order.Select(ps => m.BuildDiyStock(ps, off)).ToList();
            }
            catch (Exception e)
            {
                m.ReportError("reroll setup", e);
                CancelSetupVote(m);
                return MatchCommon.Fail("INTERNAL");
            }
            // 所有依赖数据的活儿都在改动任何开局 / 玩家状态之前做完。
            m.StageId = setup.stageId;
            m.Stage = stage;
            m.Factions = setup.factions;
            m.WavesSetup = setup;
            m.BossId = setup.bossId;
            m.HiddenBossId = setup.hiddenBossId;
            m.DisabledBonds = bans.drawn;
            m.StaticInactiveBonds = bans.staticOff;
            m.BannedChess = bans.banned;
            m.BondChoice = bans.choice;
            m.Pool = pool;
            m.BotPath = null;
            for (int i = 0; i < m.Order.Count; i++)
            {
                var ps = m.Order[i];
                ps.DiyStock = stocks[i].stock;
                ps.DiyBanned = stocks[i].banned;
                ps.InvalidateDeployMap();
                ps.InfoReady = ps.BotControlled;
            }
            m.SetupRevision++;
            m.SetupVote = null;
            // 成功重抽是一次新的开局：每个座位重新拿到一次发起机会
            m.RerollStartAt.Clear();
            m.EnterInfoCheck();
            return MatchCommon.Ok();
        }
    }
}
