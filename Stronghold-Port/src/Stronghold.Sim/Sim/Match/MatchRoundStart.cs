// Stronghold.Sim / Match/MatchRoundStart.cs
//
// 逐行移植自原工程 server/match/match/phases.js 的**回合开始**部分（第 599 批）：
//   * `startRound(r, afterStart)`——先关掉上一回合还开着的插件窗口、丢弃旧的续跑，再开本回合的
//     `battleCheck` 窗口；没有窗口（或窗口已结案）就直接进 `_startRoundAfterOffers`；
//   * `_startRoundAfterOffers(r)`——清回合状态、按开发者强制 / 模式的 boss·hidden 回合生成出怪
//     （首领配对或普通波次）、重构试炼追加、逐座位 `startRound`、R1 的助战复核与试玩直发手牌、
//     `onRoundStart` 分派（含已淘汰座位）、重算、2 秒后 `afterRoundStart`、公开快照与观战席侦察。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>回合开始要读 / 要转交的一局。</summary>
    public interface IMatchRoundStartHost
    {
        IMatchGameData Gd { get; }
        string Phase { get; set; }
        int Round { get; set; }
        bool SoloUntimed { get; }
        Rng RngWaves { get; }
        /// <summary>`this.factions` 背后那份排程（JS 的非枚举 `schedule`）：有它时回合 pick 用排好的，不再现抽。</summary>
        MatchWaves.MatchWavesSetup WavesSetup { get; }
        List<string> Factions { get; }
        string StageId { get; }
        List<MatchPlayerState> Order { get; }
        List<MatchPlayerState> AlivePlayers();
        /// <summary>`this.wave`（普通回合的出怪表）。</summary>
        object Wave { get; set; }
        /// <summary>「全量模拟」：本回合不自动出怪，出怪只来自开发者面板。</summary>
        bool Dev { get; }
        /// <summary>`this.sp`（机变草稿状态；进 prep 前清空）。</summary>
        object Sp { get; set; }
        /// <summary>`this.enterSpDraft()`。</summary>
        void EnterSpDraft();
        /// <summary>`this.enterPrep()`。</summary>
        void EnterPrep();
        /// <summary>`fields = []`、`watchers.clear()`、`unitePlan` / `uniteResultView` / `sp` / `wave` /
        /// `bossWaves` 置空、`devExtraEnemies = []`、`devEnemyOverrides = {}`。</summary>
        void ResetRoundState();
        /// <summary>`this._planBossWaves()`。</summary>
        void PlanBossWaves();
        void StartPlayerRound(MatchPlayerState ps, int round);
        void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
        void DispatchEliminated(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
        void RecomputePlayer(MatchPlayerState ps);
        void SetDeadline(double seconds, Action onExpire, bool silent);
        void MarkPublic();
        /// <summary>`this._viewers()`。</summary>
        List<MatchPlayerState> Viewers();
        /// <summary>`this._followScout(ps)`。</summary>
        void FollowScout(MatchPlayerState ps);
        /// <summary>`for (const w of this.offerWin) this._closeOffer(w)`。</summary>
        void CloseOfferWindows();
        void OffersDispose();
        /// <summary>`this.openOfferWindow('battleCheck', r)` → `open` / `settled` / `none`。</summary>
        string OpenOfferWindow(string at, int round);
        /// <summary>`this._offerResume = step`。</summary>
        void SetOfferResume(Action resume);
        void AfterRoundStart();
        void ReportError(string label, Exception e);
    }

    public static class MatchRoundStart
    {
        /// <summary>新回合：关旧窗口 → 开 `battleCheck` 窗口（挡住回合开始）→ 续跑 / 直接开始。</summary>
        public static void StartRound(IMatchRoundStartHost m, int r, Action afterStart = null)
        {
            // Every round, including boss rounds. [ASSUMED] Expire nonblocking windows at the next round.
            m.CloseOfferWindows();
            m.OffersDispose(); // 测试台跳回合也必须丢掉旧的续跑
            Action step = () => { StartRoundAfterOffers(m, r); afterStart?.Invoke(); };
            if (m.OpenOfferWindow("battleCheck", r) != "open") { step(); return; }
            m.SetOfferResume(step);
        }

        /// <summary>回合的真正开场（窗口放行之后）。</summary>
        public static void StartRoundAfterOffers(IMatchRoundStartHost m, int r)
        {
            m.Phase = Phase.ROUND_START;
            m.Round = r;
            m.ResetRoundState();
            var alive = m.AlivePlayers() ?? new List<MatchPlayerState>();
            // 0.4：只按模式的首领 / 隐秘核心回合生成不同出怪（没有强制的开发回合）
            bool isBoss = r == m.Gd.BossRound || r == m.Gd.HiddenRound;
            if (isBoss)
            {
                m.PlanBossWaves();
            }
            else
            {
                // 试验场可能把自己的波次表绑到回合上；超出绑定范围的回合沿用最后一个有绑定的回合
                int waveRound = r;
                m.Wave = m.WavesSetup != null
                    ? MatchWaves.BuildNormalWave(m.Gd, m.RngWaves, m.WavesSetup, waveRound)
                    : MatchWaves.BuildNormalWave(m.Gd, m.RngWaves, m.Factions, waveRound);
                // 「全量模拟」：试验场是空波次 —— 本回合的敌人全部由面板现场添加。
                if (m.Dev && m.Wave is MatchWaves.WaveBuild devWave) devWave.spawns.Clear();
            }
            // 重构模拟的试炼首领：只作为普通回合的追加出怪（自带一口流，不碰既有随机流）
            foreach (var ps in alive) m.StartPlayerRound(ps, r);
            foreach (var ps in alive) m.Dispatch(ps, "onRoundStart", KitShared.M("round", (double)r));
            // 已淘汰座位的待发信标赠礼仍然要走（effects 的 afterElimination；GitHub #86）
            foreach (var ps in m.Order ?? new List<MatchPlayerState>())
            {
                if (ps == null || ps.alive) continue;
                try { m.DispatchEliminated(ps, "onRoundStart", KitShared.M("round", (double)r)); }
                catch (Exception e) { m.ReportError("dispatch onRoundStart (eliminated)", e); }
            }
            foreach (var ps in alive) m.RecomputePlayer(ps);
            m.SetDeadline(Json.Num(MatchCommon.DELAYS["ROUND_START"], 0) / 1000.0,
                () => m.AfterRoundStart(), m.SoloUntimed);
            m.MarkPublic();
            // 淘汰的真人 / 观战席在本回合的准备期侦察所跟随玩家的棋盘
            foreach (var ps in m.Viewers() ?? new List<MatchPlayerState>()) m.FollowScout(ps);
        }

        /// <summary>回合开始的 2 秒过去：机变回合进机变起草，其余进休整期（先过 `prep` 插件窗口）。</summary>
        public static void AfterRoundStart(IMatchRoundStartHost m)
        {
            if (m.Gd.SpRounds().Contains((double)m.Round)) m.EnterSpDraft();
            else BeforePrepOffers(m);
        }

        /// <summary>官方回合开始与抽卡 / 起草先跑完，只有「进入休整期」这一步等 `prep` 窗口。</summary>
        public static void BeforePrepOffers(IMatchRoundStartHost m)
        {
            m.Sp = null;
            Action step = () => m.EnterPrep();
            if (m.OpenOfferWindow("prep", m.Round) != "open") { step(); return; }
            m.SetOfferResume(step);
        }
    }
}
