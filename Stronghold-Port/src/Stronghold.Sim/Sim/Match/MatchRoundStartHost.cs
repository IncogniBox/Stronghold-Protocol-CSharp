// Stronghold.Sim / Match/MatchRoundStartHost.cs
//
// 第 652 批：把 `phases.js` 的回合开始（`startRound` / `_startRoundAfterOffers` / `afterRoundStart`，
// 599 批已对拍）与 `prep.js` 的进入休整期（572 批已对拍）接到一局上 ——
// `MatchSession : IMatchRoundStartHost, IMatchPrepHost`：
//   * `startRound`：关旧窗口 → `battleCheck` 窗口 → 清回合状态 → 出怪（首领 / 普通）→
//     逐座位 `startRound` → R1 助战复核 / 直发手牌 → `onRoundStart` 派发（含已淘汰）→ 重算 → 2 秒后
//     `afterRoundStart`（机变起草或休整期）；
//   * `enterPrep`：清 `sp`、逐座位复位就绪并补合成 / 重算、`onPrepStart`、休整期时限、机器人整备排队；
//   * 机器人整备（`scheduleBotPrep`）与最终攻势仍是桩（各自批次接上）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchRoundStartHost, IMatchPrepHost
    {
        /// <summary>`this.hiddenLayerSum`（隐秘核心回合的总层数）。</summary>
        public double hiddenLayerSum;

        // ---- IMatchRoundStartHost ------------------------------------------------------------------------------------
        void IMatchRoundStartHost.EnterSpDraft() => MatchSpDraftFlow.EnterSpDraft(this);
        void IMatchRoundStartHost.EnterPrep()
        {
            MatchPrep.EnterPrep(this);
            audit?.CheckEnterPrep();
        }
        void IMatchRoundStartHost.ResetRoundState()
        {
            fields = new List<Dictionary<string, object>>();
            runtimeFields = null;
            watchers.Clear();
            unitePlanObj = null;
            uniteResultView = null;
            sp = null;
            wave = null;
            bossWaves = null;
            devExtraEnemies = new List<object>();
            devEnemyOverrides = new Dictionary<string, object>(StringComparer.Ordinal);
        }
        object IMatchRoundStartHost.Wave
        {
            get => wave;
            set => wave = value as MatchWaves.WaveBuild;
        }
        MatchWaves.MatchWavesSetup IMatchRoundStartHost.WavesSetup => WavesSetup;
        object IMatchRoundStartHost.Sp
        {
            get => sp;
            set => sp = value as MatchSpState;
        }
        void IMatchRoundStartHost.StartPlayerRound(MatchPlayerState ps, int round) => ps.StartRound(round);
        void IMatchRoundStartHost.Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => DispatchResult(ps, hook, ev);
        void IMatchRoundStartHost.DispatchEliminated(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => dispatcher.DispatchEliminated(ps, hook, ev);
        void IMatchRoundStartHost.RecomputePlayer(MatchPlayerState ps) => ps.Recompute();
        void IMatchRoundStartHost.SetDeadline(double seconds, Action onExpire, bool silent)
            => SetDeadline(seconds, onExpire, silent);
        List<MatchPlayerState> IMatchRoundStartHost.AlivePlayers() => AlivePlayerList();
        List<MatchPlayerState> IMatchRoundStartHost.Viewers() => Viewers();
        void IMatchRoundStartHost.FollowScout(MatchPlayerState ps) => Watch.FollowScout(ps);
        void IMatchRoundStartHost.CloseOfferWindows() => offersMgr.CloseOfferWindows();
        void IMatchRoundStartHost.SetOfferResume(Action resume) => offersMgr.OfferResume = resume;
        void IMatchRoundStartHost.AfterRoundStart() => MatchRoundStart.AfterRoundStart(this);

        // ---- IMatchPrepHost ------------------------------------------------------------------------------------------
        object IMatchPrepHost.Sp
        {
            get => sp;
            set => sp = value as MatchSpState;
        }
        bool IMatchPrepHost.PrepEndQueued { get => prepEndQueued; set => prepEndQueued = value; }
        double IMatchPrepHost.HiddenLayerSum { get => hiddenLayerSum; set => hiddenLayerSum = value; }
        void IMatchPrepHost.SetDeadline(double? seconds, Action onExpire) => SetDeadline(seconds ?? 0, onExpire);
        void IMatchPrepHost.LaterZero(Action action) => Later(0, action);
        bool IMatchPrepHost.SoloUntimed => SoloUntimed;
        void IMatchPrepHost.AutoPickPersonalChoice(MatchPlayerState ps, string mode)
            => MatchSpDraft.AutoPickPersonalChoice(this, ps, mode);
        void IMatchPrepHost.AutoPickCommands(MatchPlayerState ps) => ps.AutoPickCommands();
        void IMatchPrepHost.ResolveTemp(MatchPlayerState ps) => ps.ResolveTemp();
        void IMatchPrepHost.SetReadyRaw(MatchPlayerState ps, bool ready)
        {
            ps.ready = ready;
            ps.Dirty();
        }
        void IMatchPrepHost.EndPrepPlayer(MatchPlayerState ps) => ps.EndPrep();
        double IMatchPrepHost.ActivatedLayers(MatchPlayerState ps) => ps.ActivatedLayersNow();
        void IMatchPrepHost.Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => DispatchResult(ps, hook, ev);
        void IMatchPrepHost.CheckItemMerges(MatchPlayerState ps) => ps.CheckItemMerges();
        void IMatchPrepHost.Recompute(MatchPlayerState ps) => ps.Recompute();
        void IMatchPrepHost.ScheduleBotPrep(MatchPlayerState ps, int index)
        {
            int roundAt = round;
            int token = ps._botPrepToken = ps._botPrepToken + 1;
            double delay = KitShared.Num(MatchCommon.DELAYS["BOT_ACTION"])
                + index * KitShared.Num(MatchCommon.DELAYS["BOT_STAGGER"]);
            bool Valid() => phase == "PREP" && round == roundAt && ps.alive && !ps.ready
                && ps.BotControlled && ps._botPrepToken == token;
            Later(Scaled(delay), () =>
            {
                if (!Valid()) return;
                MatchBot.RehearsalJob job;
                try { job = BotFor(ps).PrepBegin(this, ps, botRehearsalDelegate) as MatchBot.RehearsalJob; }
                catch (Exception e) { ReportError("bot " + ps.playerId, e); job = null; }
                if (job == null) { BotFor(ps).PrepEnd(this, ps, null); return; }
                if (job.done) { BotFor(ps).PrepEnd(this, ps, job); return; }
                if (job.pending)
                {
                    // 委托给宿主：回答 / 超时 / 接管后由 onSettled 接着跑（服务端复算或直接用选中的布阵）
                    job.onSettled = () =>
                    {
                        if (!Valid()) return;
                        if (!job.done)
                        {
                            job.TakeOver();
                            try { job.Run(double.PositiveInfinity); }
                            catch (Exception e) { ReportError("bot " + ps.playerId + " rehearsal", e); }
                        }
                        BotFor(ps).PrepEnd(this, ps, job);
                    };
                    return;
                }
                try { job.Run(double.PositiveInfinity); }
                catch (Exception e) { ReportError("bot " + ps.playerId + " rehearsal", e); }
                BotFor(ps).PrepEnd(this, ps, job);
            });
        }
        void IMatchPrepHost.StartFinalAssault(bool hidden)
        {
            var alive = AlivePlayerList();
            var before = bossPairs?.Select(g => new List<string>(g)).ToList();
            double lpSum = alive.Sum(p => Math.Max(0, p.lp));
            double? teamLp0 = teamLp;
            MatchBossRounds.StartFinalAssault(this, hidden);
            audit?.CheckStartFinalAssault(hidden, alive, before, lpSum, teamLp0);
        }
        void IMatchPrepHost.StartCombat() => StartCombat();
        List<MatchPlayerState> IMatchPrepHost.AlivePlayers() => AlivePlayerList();
    }
}
