// Stronghold.Sim / Match/MatchPhaseFlow.cs
//
// 逐行移植自原工程 server/match/match/phases.js 的**阶段切换与回合前准备**部分（第 598 批）：
//   * `skipToBattle()`——开发者模式跳过信息确认 / 策略起草，逐座位分配默认策略并确认；
//   * `enterBattleCheck()` / `afterBattleCheck()`——BATTLE_CHECK 的计时与第 1 回合；
//   * `devWaveRound(r)`——「全量模拟」超出试验场绑定范围时沿用最后一个有绑定的回合；
//   * `grantDirectToHand(players)`——试玩时把「直接发到手上」的干员发进手牌；
//   * `_planBossWaves()`——回合开始时排定首领配对与每块场地的首领波次。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>阶段切换 / 回合前准备要读的一局。</summary>
    public interface IMatchPhaseFlowHost
    {
        IMatchGameData Gd { get; }
        string Phase { get; set; }
        List<MatchPlayerState> Order { get; }
        List<MatchPlayerState> AlivePlayers();
        bool SoloUntimed { get; }
        double Seed { get; }
        bool IsSolo { get; }
        int Round { get; }
        Rng RngWaves { get; }
        List<string> Factions { get; }
        /// <summary>`this.factions.schedule.picks`（JS 的阵营数组挂着排程；首领波次也按它取 pick）。</summary>
        MatchWaves.MatchWavesSetup WavesSetup { get; }
        string StageId { get; }
        string BossId { get; set; }
        string HiddenBossId { get; set; }
        List<List<string>> BossPairs { get; set; }
        /// <summary>`this.bossWaves`：`[{ players, wave }]`。</summary>
        object BossWaves { get; set; }
        void SetDeadline(double seconds, Action onExpire);
        /// <summary>`this.later(ms, fn)`。</summary>
        object Later(double ms, Action action);
        /// <summary>`!!this.setupVote`。</summary>
        bool SetupVoteActive { get; }
        void MarkPublic();
        void MarkPrivate(MatchPlayerState ps);
        /// <summary>`this.flush(full)`。</summary>
        void Flush(bool full = false);
        /// <summary>`this._infoAdvanceTimer`。</summary>
        object InfoAdvanceTimer { get; set; }
        /// <summary>`this.enterBandDraft()`。</summary>
        void EnterBandDraft();
        /// <summary>`this.pickBotBondGroup(ps)`（规程单人局的盟约分组；无分组时为空操作）。</summary>
        void PickBotBondGroup(MatchPlayerState ps) { }
        /// <summary>`this.preselectBondGroup()`（简报打开时点亮第一组）。</summary>
        void PreselectBondGroup() { }
        /// <summary>`this.defaultBand(playerId)`。</summary>
        string DefaultBand(string playerId);
        void EnterBattleCheck();
        void StartRound(int round);
        void ReportError(string label, Exception e);
        void Toast(MatchPlayerState ps, string kind, object message);
        IReadOnlyDictionary<string, string> Env { get; }
    }

    public static class MatchPhaseFlow
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>INFO_CHECK：机器人直接确认；单人房不计时，其余 25 秒后进策略起草。</summary>
        public static void EnterInfoCheck(IMatchPhaseFlowHost m)
        {
            m.Phase = Phase.INFO_CHECK;
            foreach (var ps in m.Order ?? new List<MatchPlayerState>())
            {
                if (ps == null) continue;
                if (ps.BotControlled)
                {
                    // 规程单人局：机器人先按策略核心盟约选好分组，再确认信息
                    m.PickBotBondGroup(ps);
                    ps.infoReady = true;
                }
            }
            // 规程：简报打开时点亮第一组（玩家可在准备就绪前反复切换）
            m.PreselectBondGroup();
            m.SetDeadline(m.SoloUntimed ? 0 : m.Gd.Timer("infoCheck"), () => m.EnterBandDraft());
            m.MarkPublic();
            foreach (var ps in m.Order ?? new List<MatchPlayerState>())
                if (ps != null) m.MarkPrivate(ps);
            m.Flush(true);
            MaybeEndInfo(m);
        }

        /// <summary>全员确认（且没有重抽投票 / 排队中的推进）⇒ 立刻起草。</summary>
        public static void MaybeEndInfo(IMatchPhaseFlowHost m)
        {
            if (m.Phase != Phase.INFO_CHECK || m.SetupVoteActive || m.InfoAdvanceTimer != null) return;
            var order = m.Order ?? new List<MatchPlayerState>();
            bool all = order.All(p => p == null || p.isBot || p.left || p.infoReady);
            if (!all) return;
            m.SetDeadline(0, null);
            m.InfoAdvanceTimer = m.Later(0, () =>
            {
                m.InfoAdvanceTimer = null;
                if (m.Phase == Phase.INFO_CHECK && !m.SetupVoteActive) m.EnterBandDraft();
            });
        }

        /// <summary>BATTLE_CHECK 阶段：挂计时，到点进第 1 回合。</summary>
        public static void EnterBattleCheck(IMatchPhaseFlowHost m)
        {
            m.Phase = Phase.BATTLE_CHECK;
            m.SetDeadline(m.Gd.Timer("battleCheck"), () => AfterBattleCheck(m));
            m.MarkPublic();
        }

        /// <summary>BATTLE_CHECK 结束：R1 开始（插件窗口由 `startRound` 自己处理）。</summary>
        public static void AfterBattleCheck(IMatchPhaseFlowHost m) => m.StartRound(1);

        /// <summary>回合开始时排定首领配对与每块场地的首领波次（配对用独立种子流）。</summary>
        public static void PlanBossWaves(IMatchPhaseFlowHost m)
        {
            int r = m.Round;
            string bossId = r == m.Gd.HiddenRound && r != m.Gd.BossRound ? m.HiddenBossId : m.BossId;
            var groups = MatchFinalAssault.PairPlayers(m.AlivePlayers() ?? new List<MatchPlayerState>(),
                Rng.Create(Rng.DeriveSeed(m.Seed, "boss-pairs")), m.BossPairs);
            m.BossPairs = groups.Select(g => g.Select(p => p.playerId).ToList()).ToList();
            var waves = new List<Dictionary<string, object>>();
            for (int gi = 0; gi < groups.Count; gi++)
            {
                var g = groups[gi];
                var wave = MatchWaves.BuildBossWave(m.Gd, m.RngWaves, m.WavesSetup, r, bossId,
                    m.IsSolo || g.Count == 1);
                waves.Add(KitShared.M(
                    "players", g.Select(p => (object)p.playerId).ToList(),
                    "wave", wave));
            }
            m.BossWaves = waves;
        }
    }
}
