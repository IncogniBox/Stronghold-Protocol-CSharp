// Stronghold.Sim / Match/MatchPlatformHost.cs
//
// 第 643 批：把 `platform.js`（553 / 554 批已对拍的 `MatchPlatformFlow`）接到一局上 —— `MatchSession` 成为
// `IMatchPlatformHost`，`MatchPlayerState` 成为 `IMatchPlatformPlayer`（见 MatchPlayerState.cs）：
//   * 读面：座位 / 观战席 / 池 / 阶段 / 草稿 / 首领波次 / 战果；
//   * 写面：`setLoadout` / `setSupport` / `setSkins` 的接受者（PlayerState 的判据只有那一份）；
//   * 发送面：整帧 / 私有 / 战场重发 / 成员变化（消息面 636 / 639 批）；
//   * 断线 / 重连 / 整帧重发 / dispose：setupVote（待投票批）、pause（待暂停批）、clientCombat（待场地批）、
//     rehearsal（待排练批）在**没有状态时**与 JS 一样提前返回；有状态时本批还不能接管，抛 `NotSupportedException`
//     ——这些路径要到对应子系统接线后才可达；
//   * 观战面（watch.js）：`MatchWatch` 的宿主即本局，`fields` 本批恒空（场地子系统未接）；
//   * 终局面（settle.js）：`finish` 走 `MatchFinish.Finish`，结算帧由 `MatchResults.BuildResult` 组装。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        static NotSupportedException Missing(string what) => new NotSupportedException(what);

        /// <summary>`draft.picks` 缺省时的空表（JS 里起草必有 picks；这里只在无草稿时兜底）。</summary>
        readonly Dictionary<string, string> _emptyDraftPicks = new Dictionary<string, string>(StringComparer.Ordinal);

        // ---- IMatchPlatformHost：读面 --------------------------------------------------------------------------------
        public bool HasVisibleChess => boot.gd.VisibleChess.Count > 0;
        public int PoolSize => pool.Entries.Count();
        public List<IMatchPlatformPlayer> Players => order.Cast<IMatchPlatformPlayer>().ToList();
        List<IMatchPlatformPlayer> IMatchPlatformHost.Order => order.Cast<IMatchPlatformPlayer>().ToList();
        public IEnumerable<IMatchPlatformPlayer> Spectators => spectators.Values.Cast<IMatchPlatformPlayer>();
        public IMatchPlatformPlayer Player(string playerId)
            => playerId != null && players.TryGetValue(playerId, out var ps) ? ps : null;
        public IMatchPlatformPlayer SpectatorPlayer(string playerId)
            => playerId != null && spectators.TryGetValue(playerId, out var ps) ? ps : null;
        public IMatchPlatformPlayer AnySeat(string playerId)
            => Player(playerId) ?? SpectatorPlayer(playerId);

        public void LogError(string line) { if (line != null) warnings.Add(line); }
        public void MarkPublic() => MatchMessaging.MarkPublic(msg);
        public void MarkPrivate(IMatchPlatformPlayer ps) => MarkPrivate((MatchPlayerState)ps);
        public void MarkMembershipChanged() => MatchMessaging.MarkMembershipChanged(msg);

        // ---- IMatchPlatformHost：发送面 ------------------------------------------------------------------------------
        public void SendPrivate(IMatchPlatformPlayer ps, bool full)
            => MatchMessaging.SendPrivate(this, (MatchPlayerState)ps, full);
        public void ResendBattle(IMatchPlatformPlayer ps) => Watch.ResendBattle((MatchPlayerState)ps);
        public Dictionary<string, object> LastResultMsg => lastResultMsg;

        // ---- IMatchPlatformHost：开局 / 终局 -------------------------------------------------------------------------
        public void EnterInfoCheck()
        {
            MatchPhaseFlow.EnterInfoCheck(this);
            audit?.CheckEnterInfoCheck();
        }
        public void Finish(Dictionary<string, object> outcome)
        {
            MatchFinish.Finish(this, Truthy(Get(outcome, "victory")), Truthy(Get(outcome, "hiddenCleared")),
                Get(outcome, "reason") as string ?? "defeat");
            audit?.CheckFinish();
        }

        // ---- IMatchPlatformHost：意图 / 测试 / 投票 / 暂停 / 断线 ------------------------------------------------------
        public Dictionary<string, object> HandleIntent(IMatchPlatformPlayer ps, Dictionary<string, object> message)
            => MatchIntents.Handle(this, (MatchPlayerState)ps, message);
        public Dictionary<string, object> ApplyTestCommand(IMatchPlatformPlayer ps, Dictionary<string, object> message)
            => MatchTestCommands.ApplyTestCommand(this, new MatchTestPlayerRef(this, (MatchPlayerState)ps), message);
        public void Resume() => MatchPause.Resume(this);
        public void AuthorityLost(IMatchPlatformPlayer ps, string reason)
            => MatchClientCombat.AuthorityLost(this, (MatchPlayerState)ps, reason);
        public void RehearsalHostChanged() => MatchRehearsal.RehearsalHostChanged(this, rehearsalState);
        public void ForgetRerollStart(string playerId) => rerollStartAt.Remove(playerId);

        // ---- IMatchPlatformHost：中途退出辅助 ------------------------------------------------------------------------
        List<IMatchPlatformPlayer> IMatchPlatformHost.AlivePlayers()
            => order.Where(p => p.alive).Cast<IMatchPlatformPlayer>().ToList();
        List<MatchPlayerState> IMatchPhaseFlowHost.AlivePlayers() => AlivePlayerList();
        public List<IMatchPlatformField> BattleFields
            => fields.Select(f => (IMatchPlatformField)new MatchFieldView(f)).ToList();
        public Dictionary<string, string> DraftPicks => draft?.picks ?? _emptyDraftPicks;
        /// <summary>`defaultBand(playerId)`（phases.js 的那一份）。</summary>
        public string DefaultBand(string playerId) => MatchBandDraft.DefaultBand(this, playerId);
        public bool HasBossWaves => bossWaves != null;
        public void PlanBossWaves() => MatchPhaseFlow.PlanBossWaves(this);
        public void MaybeEndInfo() => MatchPhaseFlow.MaybeEndInfo(this);
        /// <summary>`maybeEndPrep()`：全员准备就绪 ⇒ 排一次 0ms 的收尾（到点再确认一次）。</summary>
        public void MaybeEndPrep() => MatchPrep.MaybeEndPrep(this);

        /// <summary>`onReadyChanged(ps)`：就绪状态变化后广播并看整备是否收尾。</summary>
        public void OnReadyChanged(MatchPlayerState ps)
        {
            MarkPublic();
            MaybeEndPrep();
        }
        public void StartSpTurn()
        {
            MatchSpDraftFlow.StartSpTurn(this);
            audit?.CheckStartSpTurn();
        }
        public void OffersChanged() => offersMgr.OffersChanged();
        public void TickerText(Dictionary<string, object> message, int priority)
            => MatchMessaging.TickerText(this, message, priority);
        public Dictionary<string, object> SyntheticResult(List<string> playersIn)
            => MatchFields.SyntheticResult(playersIn ?? new List<string>());
        public void FieldDone(IMatchPlatformField f)
        {
            if (f is MatchFieldView view) MatchClientCombat.FieldDone(this, view.raw);
            else throw Missing("_fieldDone: 需要场地记录");
        }
        public void SyncTeamLp() => MatchBossRounds.SyncTeamLp(this);

        // ---- IMatchPlatformHost：清理 --------------------------------------------------------------------------------
        public IMatchPlatformRunner Runner => runner as IMatchPlatformRunner;
        IMatchPlatformRunner IMatchPlatformHost.Runner => runner as IMatchPlatformRunner;
        public void StopClientCombat() => MatchClientCombat.StopClientCombat(this);
        public void CancelRehearsal() => MatchRehearsal.CancelRehearsal(this, rehearsalState);
        public void OffersDispose() => offersMgr.OffersDispose();
        public HashSet<object> Timers => _timers;
        public object PubTimer { get => msg.pubTimer; set => msg.pubTimer = value; }
        public void SchedClear(object handle) => sched.ClearTimeout(handle);
        public void SchedDispose() { if (ownsScheduler) sched.Dispose(); }
        public bool OwnsScheduler => ownsScheduler;

        // ---- IMatchPhaseFlowHost：阶段流转 ---------------------------------------------------------------------------
        public double Seed => seed;
        public Rng RngWaves => rngWaves;
        public bool SetupVoteActive => setupVote != null;
        object IMatchPhaseFlowHost.InfoAdvanceTimer { get => _infoAdvanceTimer; set => _infoAdvanceTimer = value; }
        public IReadOnlyDictionary<string, string> Env => null;
        void IMatchPhaseFlowHost.SetDeadline(double seconds, Action onExpire) => SetDeadline(seconds, onExpire, false);
        public void EnterBandDraft()
        {
            MatchBandDraft.EnterBandDraft(this);
            audit?.CheckEnterBandDraft();
        }
        public void EnterBattleCheck()
        {
            MatchPhaseFlow.EnterBattleCheck(this);
            audit?.CheckEnterBattleCheck();
        }
        public void StartRound(int round)
        {
            MatchRoundStart.StartRound(this, round);
            audit?.CheckStartRoundPhase(round);
        }

        string IMatchPhaseFlowHost.BossId { get => bossId; set => bossId = value; }
        string IMatchPhaseFlowHost.HiddenBossId { get => hiddenBossId; set => hiddenBossId = value; }
        List<List<string>> IMatchPhaseFlowHost.BossPairs { get => bossPairs; set => bossPairs = value; }
        object IMatchPhaseFlowHost.BossWaves
        {
            get => bossWaves;
            set
            {
                if (value is List<MatchBossWaveGroup> typed) { bossWaves = typed; return; }
                if (!(value is System.Collections.IEnumerable seq)) { bossWaves = null; return; }
                var list = new List<MatchBossWaveGroup>();
                foreach (var raw in seq)
                {
                    if (!(raw is Dictionary<string, object> w)) continue;
                    list.Add(new MatchBossWaveGroup
                    {
                        Players = (Get(w, "players") as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                        Wave = Get(w, "wave") as MatchWaves.WaveBuild,
                    });
                }
                bossWaves = list;
            }
        }
        // ---- IMatchWatchHost：观战面（客户端战斗读 dict 记录；服务端战斗读 RunnerField） -------------------------------
        List<IMatchWatchField> WatchFieldList()
            => runtimeFields != null && runtimeFields.Count > 0
                ? runtimeFields.Where(f => f != null).Select(f => (IMatchWatchField)new RunnerFieldView(f)).ToList()
                : fields.Select(f => (IMatchWatchField)new MatchFieldView(f)).ToList();
        IEnumerable<IMatchWatchPlayer> IMatchWatchHost.Order
            => order.Cast<IMatchWatchPlayer>();
        public bool HasPlayer(string playerId) => playerId != null && players.ContainsKey(playerId);
        IMatchWatchPlayer IMatchWatchHost.Player(string playerId) => Player(playerId) as IMatchWatchPlayer;
        IMatchWatchPlayer IMatchWatchHost.Spectator(string playerId) => SpectatorPlayer(playerId) as IMatchWatchPlayer;
        public IMatchWatchPlayer CreateSpectator(string playerId) => new MatchPlayerState
        {
            m = this, gd = boot.gd, playerId = playerId, seat = -1, isBot = false,
            connected = true, left = false, alive = false, spectator = true,
        };
        IEnumerable<IMatchWatchPlayer> IMatchWatchHost.Spectators
            => spectators.Values.Cast<IMatchWatchPlayer>();
        public void AddSpectator(IMatchWatchPlayer spectator)
        {
            if (spectator == null) return;
            spectators[spectator.PlayerId] = (MatchPlayerState)spectator;
        }
        public bool RemoveSpectator(string playerId) => playerId != null && spectators.Remove(playerId);
        List<IMatchWatchField> IMatchWatchHost.Fields => WatchFieldList();
        public WatchMap Watchers => watchers;
        public WatchMap WatchPref => watchPref;
        public void Resync(IMatchWatchPlayer spectator) => Platform.Resync((IMatchPlatformPlayer)spectator);
        public string FieldOf(IMatchWatchPlayer ps)
            => WatchFieldList().FirstOrDefault(f => f.Players.Contains(ps.PlayerId))?.FieldId;
        public Dictionary<string, object> PrepFieldMeta(IMatchWatchPlayer ps)
            => MatchViewPrep.PrepFieldMeta(this, (MatchPlayerState)ps);
        public Dictionary<string, object> StartMsg(IMatchWatchField f, string playerId, bool watch)
            => MatchClientCombat.StartMsg(this, ((MatchFieldView)f).raw, playerId, watch);
        public void SendStart(string playerId, IMatchWatchField f, bool watch)
            => MatchClientCombat.SendStart(this, playerId, ((MatchFieldView)f).raw, watch);

        // ---- IMatchPlatformHost：观战读面 ----------------------------------------------------------------------------
        public bool Follows(IMatchPlatformPlayer ps) => Watch.Follows((MatchPlayerState)ps);
        public void FollowScout(IMatchPlatformPlayer ps, bool keep) => Watch.FollowScout((MatchPlayerState)ps, keep);
        public List<IMatchWatchField> WatchFields => WatchFieldList();
        public IMatchWatchField WatchTargetField(IMatchPlatformPlayer ps)
        {
            var views = WatchFields;
            return Watch.WatchTargetField((MatchPlayerState)ps, views) ?? (views.Count > 0 ? views[0] : null);
        }
        public void WatchSendField(string playerId, string fieldId) => Watch.SendField(playerId, fieldId);

        // ---- IMatchFinishHost：终局（settle.js） ---------------------------------------------------------------------
        public bool TestApplying => testApplying;
        public Dictionary<string, object> TestOutcome { get => testOutcome; set => testOutcome = value; }
        public object RunnerBoxed => runner;
        object IMatchFinishHost.Runner => runner;
        public void StopRunner()
        {
            if (runner is IMatchPlatformRunner r)
            {
                try { r.Stop(); } catch { /* ignore */ }
            }
            runner = null;
        }
        public object PhaseTimer => _phaseTimer;
        public object TurnTimer => _turnTimer;
        public void ClearTimeout(object handle) => sched.ClearTimeout(handle);
        public void ClearTimers() => _timers.Clear();
        public void SetFieldsNotLive()
        {
            foreach (var f in fields) f["live"] = false;
        }
        public bool HiddenReached { get => hiddenReached; set => hiddenReached = value; }
        public MatchResults.MatchOutcome Outcome { get => outcome; set => outcome = value; }
        object IMatchFinishHost.TestActions => (double)testActions;
        public bool? TestReplayable => testReplayable;
        public void SetLastResult(object result) => lastResultMsg = result as Dictionary<string, object>;
        public List<MatchPlayerState> Viewers()
        {
            var outp = order.Where(p => !p.isBot && !p.left && !p.spectator).ToList();
            outp.AddRange(spectators.Values);
            return outp;
        }
        public int ErrorCount => errorCount;
        public void OnEnd(Dictionary<string, object> summary) => onEndFn?.Invoke(summary);
        public Dictionary<string, object> BuildResult(MatchResults.MatchOutcome o)
            => MatchResults.BuildResult(boot.gd, order.ToList(), o, new MatchResults.MatchResultMeta
            {
                round = round,
                bossRound = boot.gd.BossRound,
                isSolo = isSolo,
                modeId = modeId,
                difficulty = difficulty,
                stageId = stageId,
                bossId = bossId,
                hiddenBossId = hiddenBossId,
                seed = seed,
                variant = false,
                test = test,
                testActions = testActions,
                testReplayable = testReplayable ?? true,
                teamLp = teamLp,
                durationMs = sched.Now() - startedAt,
            });
        List<object> IMatchFinishHost.Timers => _timers.ToList();
    }
}
