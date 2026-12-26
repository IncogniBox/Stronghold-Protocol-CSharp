// Stronghold.Sim / Match/MatchClientCombatHost.cs
//
// 第 646 批：把 `clientCombat.js`（`MatchClientCombat`，已对拍的记录 / 时钟 / 授权 / 开场消息）接到一局上 ——
// `MatchSession` 实现 `IMatchClientCombatHost` / `IMatchClientCombatSchedHost` / `IMatchClientCombatStopHost` /
// `IMatchClientCombatLostHost` / `IMatchClientCombatRunHost`：
//   * 场地表就是 `fields`（`Dictionary` 记录，`MatchFieldView` 是它的三张强类型视图）；
//   * 战斗 id 序号 / 内容模式 / 工坊模块 / 墙钟分片 / 暂停与场地时钟（`ClockNow`）；
//   * `_stopClientCombat` 与 `_authorityLost` 全接通（无场地时与 JS 一样什么都不做）。
//
// 第 648 批：服务端跑战与开战接线 ——
//   * `_runOnServer` 接通（普通 / 联防场地用 `HeadlessJob` 一口气跑完或按墙钟分片，战果在场地时钟上释放）；
//   * `_armDeadline` / `_armRelease` 由 `IMatchPauseHost` 转发（客户端截止 / 服务端战果释放）；
//   * `combat.js` 的 `startCombat` / `startCombatClient` / `combatDone` 宿主（`IMatchCombatHost` /
//     `IMatchCombatStartHost` / `IMatchCombatClientStartHost` / `IMatchFieldRunnerHost`）；
//   * `battleOptsFromMatch(this)` 的 owner：`ds`（本局数据源）/ `battleContent` / 工坊 kits / `bossHitLimit`。
// `_finishCombat` / `_bossServerRun` / `_bossHandover` 仍属于战斗收尾与首领轮批次。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchClientCombatHost, IMatchClientCombatSchedHost,
        IMatchClientCombatStopHost, IMatchClientCombatLostHost, IMatchClientCombatRunHost,
        IMatchCombatHost, IMatchCombatStartHost, IMatchCombatClientStartHost, IMatchFieldRunnerHost,
        IMatchCombatFinishHost, MatchTestTrace.ITestSliceHost
    {
        /// <summary>`this._takeovers`（诊断：服务端从客户端接管的次数）。</summary>
        public int takeoverCount;
        /// <summary>`this.simErrors` + `this.simErrorLog`（战斗内容 / 引擎错误诊断）。</summary>
        public readonly MatchSimErrorState simErrors = new MatchSimErrorState();

        /// <summary>
        /// `combat.js` 的 `this.fields[i]` 视图：客户端场地读 `fields` 的字典记录，服务端场地读 `runtimeFields`。
        /// `live` 写回原记录（`_finishCombat` 会把它全部置 false）。
        /// </summary>
        sealed class CombatFieldRef : MatchCombatField
        {
            public readonly Dictionary<string, object> raw;
            public readonly RunnerField runtime;
            public CombatFieldRef(Dictionary<string, object> raw, RunnerField runtime = null)
            {
                this.raw = raw;
                this.runtime = runtime;
                if (runtime != null)
                {
                    fieldId = runtime.fieldId;
                    kind = runtime.kind;
                    players = runtime.players;
                    battle = runtime.battle as IMatchCombatBattleLike;
                }
                else
                {
                    fieldId = KitShared.Get(raw, "fieldId") as string;
                    kind = KitShared.Get(raw, "kind") as string ?? "normal";
                    players = (KitShared.Get(raw, "players") as List<object>)?.OfType<string>().ToList()
                        ?? new List<string>();
                    battle = KitShared.Get(raw, "battle") as IMatchCombatBattleLike;
                }
            }
            public override bool live
            {
                get => runtime != null ? runtime.live : Json.Truthy(KitShared.Get(raw, "live"));
                set { if (runtime != null) runtime.live = value; else raw["live"] = value; }
            }
        }

        // ---- IMatchClientCombatHost ----------------------------------------------------------------------------------
        public string BattleContent => battleContent;
        public List<object> WorkshopKitModules => workshopKitModules;
        public List<object> WorkshopBattleModules => workshopBattleModules;
        public Dictionary<string, object> Mods => boot.mods;
        public string Cs => cs;
        public string Vs => vs;
        public string BattlePrefix => battlePrefix;
        public double GameSpeed => gameSpeed;
        Dictionary<string, MatchPlayerState> IMatchClientCombatHost.Players => players;
        public int NextBattleSeq() => ++battleSeq;
        public bool IsSpectator(string pid) => pid != null && spectators.ContainsKey(pid);
        public Dictionary<string, object> SpectatorSpec(Dictionary<string, object> f)
            => Watch.SpectatorSpec(new MatchFieldView(f));

        // ---- IMatchClientCombatSchedHost -----------------------------------------------------------------------------
        public List<Dictionary<string, object>> Fields { get => fields; set => fields = value; }
        public bool InstantScheduler => sched.Instant;
        public object ProgressTimer { get => progressTimer; set => progressTimer = value; }

        /// <summary>`_runOnServer(f, reason)`：接管一块场地（普通 / 联防无头跑，Boss 走首领轮批次）。</summary>
        public void RunOnServer(Dictionary<string, object> f, string reason)
            => MatchClientCombat.RunOnServer(this, f, reason);

        public void FinishCombat(Func<Dictionary<string, object>, Dictionary<string, object>> resultOf)
            => MatchCombat.FinishCombat(this, f => resultOf(((CombatFieldRef)f).raw));
        public void FinishUniteClient()
            => MatchUnitePhase.FinishUniteClient(this);
        public void FinishFinal(bool hidden, Func<Dictionary<string, object>, Dictionary<string, object>> resultOf)
            => MatchBossRounds.FinishFinal(this, hidden, f => resultOf(f));

        // ---- IMatchClientCombatStopHost ------------------------------------------------------------------------------
        public object BossClock { get => bossClock; set => bossClock = value; }
        public bool BossClockOn { get => bossClockOn; set => bossClockOn = value; }
        public object BossPubTimer { get => bossPubTimer; set => bossPubTimer = value; }
        public object PoolTimer { get => poolTimer; set => poolTimer = value; }
        public void StopPacer()
        {
            if (pacer is IMatchPlatformRunner r) { try { r.Stop(); } catch { /* ignore */ } }
            pacer = null;
        }

        // ---- IMatchClientCombatLostHost ------------------------------------------------------------------------------
        public void BossHandover(Dictionary<string, object> f, string why)
            => MatchBossRounds.BossHandover(this, f, why);

        // ---- IMatchClientCombatRunHost -------------------------------------------------------------------------------
        /// <summary>`battleOptsFromMatch(this)` 的 owner（`this.ds` / 内容模式 / 工坊 kits / 限伤）。</summary>
        Dictionary<string, object> _battleOptsOwner;
        public Dictionary<string, object> BattleOptsOwner
        {
            get
            {
                if (_battleOptsOwner != null) return _battleOptsOwner;
                _battleOptsOwner = new Dictionary<string, object>(opts, StringComparer.Ordinal)
                {
                    ["ds"] = SimData.ToDataSource(data),
                    ["battleContent"] = battleContent,
                };
                return _battleOptsOwner;
            }
        }
        Dictionary<string, MatchPlayerState> IMatchClientCombatRunHost.Spectators => spectators;
        public double HeadlessSliceMs => headlessSliceMs;
        public int? SliceBudget => _testSliceBudget;
        public int SliceCount { get => _testSliceCount; set => _testSliceCount = value; }
        int? _testSliceBudget;
        int _testSliceCount;
        public MatchTestTrace.Slice TestSliceControl => MatchTestTrace.TestSlice(this);
        public void CountTakeover() { takeoverCount++; verifyStats.takeovers++; }
        public bool SendMessage(string playerId, Dictionary<string, object> payload) => TrySendTo(playerId, payload);
        public void BossServerRun(Dictionary<string, object> f)
            => MatchBossRounds.BossServerRun(this, f);

        /// <summary>`_startMsg(f, pid, { watch })`。</summary>
        public Dictionary<string, object> StartMsg(Dictionary<string, object> f, string pid, bool watch = false)
            => MatchClientCombat.StartMsg(this, f, pid, watch);
        /// <summary>`_sendStart(pid, f, { watch })`。</summary>
        public bool SendStart(string pid, Dictionary<string, object> f, bool watch = false)
            => MatchClientCombat.SendStart(this, pid, f, watch);
        /// <summary>`_fieldElapsed(f)`。</summary>
        public double FieldElapsed(Dictionary<string, object> f) => MatchClientCombat.FieldElapsed(this, f);
        /// <summary>`_authorityFor(f, exclude)`。</summary>
        public string AuthorityFor(Dictionary<string, object> f, string exclude = null)
            => MatchClientCombat.AuthorityFor(this, f, exclude);

        // ---- IMatchCombatHost（combat.js 的选项装配） -----------------------------------------------------------------
        public MatchWaves.WaveBuild Wave => wave;
        public List<object> DevExtraEnemies => devExtraEnemies;
        public Dictionary<string, object> DevEnemyOverrides => devEnemyOverrides;
        Dictionary<string, object> IMatchCombatHost.BattleInput(MatchPlayerState ps, string side, double colOffset)
            => ps.BattleInput(side, colOffset);
        void IMatchCombatHost.Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => DispatchResult(ps, hook, ev);
        MatchPlayerState IMatchCombatHost.PreviewPlayer(MatchPlayerState ps, object board)
            => ps.PreviewPlayer(board);
        void IMatchCombatHost.PreviewDispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => dispatcher.Dispatch(ps, hook, ev);

        // ---- IMatchCombatStartHost（服务端跑战 / 开战） ---------------------------------------------------------------
        public Dictionary<string, Dictionary<string, object>> LastResults
        {
            get => lastResults;
            set => lastResults = value ?? new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        }
        public List<RunnerField> RuntimeFields { get => runtimeFields; set => runtimeFields = value; }
        object IMatchCombatStartHost.RuntimeRunner { get => runner; set => runner = value; }
        public IMatchFieldRunnerHost RunnerHost => this;
        List<MatchPlayerState> IMatchCombatStartHost.AlivePlayers() => AlivePlayerList();
        List<MatchPlayerState> IMatchCombatClientStartHost.AlivePlayers() => AlivePlayerList();
        public void DefaultWatch() => Watch.DefaultWatch();
        public void CombatDone(MatchFieldRunner runner)
            => MatchCombat.CombatDone(this, f => runner.ResultOf(((CombatFieldRef)f).runtime));

        // ---- IMatchCombatFinishHost（combat.js 的收尾：lastResults / 层数 / 标记 / COMBAT_END） ------------------------
        MatchSimErrorState IMatchCombatFinishHost.SimErrors => simErrors;
        Dictionary<string, MatchPlayerState> IMatchCombatFinishHost.Players => players;
        List<MatchCombatField> IMatchCombatFinishHost.Fields
            => runtimeFields != null && runtimeFields.Count > 0
                ? runtimeFields.Select(r => (MatchCombatField)new CombatFieldRef(null, r)).ToList()
                : fields.Select(f => (MatchCombatField)new CombatFieldRef(f)).ToList();
        void IMatchCombatFinishHost.Later(double delayMs, Action action) => Later(delayMs, action);
        List<MatchPlayerState> IMatchCombatFinishHost.AlivePlayers() => AlivePlayerList();
        void IMatchCombatFinishHost.StartUnite(object plan)
            => StartUnite(plan as MatchUnite.UnitePlan);
        void IMatchCombatFinishHost.Settle(object boss, object extra)
            => MatchSettle.Settle(this, boss as MatchUnite.UnitePlan, extra as Dictionary<string, object>);

        /// <summary>`startCombat()`：客户端跑战（默认）或服务端 `FieldRunner`。</summary>
        public void StartCombat()
        {
            if (clientCombat) { MatchCombat.StartCombatClient(this); }
            else { MatchCombat.StartCombat(this); }
            audit?.CheckStartCombat();
        }

        // ---- IMatchCombatClientStartHost（客户端开战的观战分配） ------------------------------------------------------
        public void ClearWatchers() => watchers.Clear();
        public void SetWatcher(string playerId, string fieldId)
        {
            if (playerId != null && fieldId != null) watchers.Set(playerId, fieldId);
        }
        public bool HasWatcher(string playerId) => playerId != null && watchers.Has(playerId);
        public string WatchTargetFieldId(MatchPlayerState ps, List<Dictionary<string, object>> fs)
            => Watch.WatchTargetField(ps, (fs ?? new List<Dictionary<string, object>>())
                .Select(f => (IMatchWatchField)new MatchFieldView(f)).ToList())?.FieldId;

        // ---- IMatchFieldRunnerHost（fields.js 的实时节拍） -----------------------------------------------------------
        public object SetInterval(Action action, double ms) => sched.SetInterval(action, ms);
        public void ClearInterval(object handle) => sched.ClearInterval(handle);
        public object Later0(Action action) => Later(0, action);
        public List<string> WatchersOf(string fieldId) => Watch.WatchersOf(fieldId);
    }
}
