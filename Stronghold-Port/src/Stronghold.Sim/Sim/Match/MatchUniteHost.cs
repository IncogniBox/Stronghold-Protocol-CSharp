// Stronghold.Sim / Match/MatchUniteHost.cs
//
// 第 651 批：把 `unitePhase.js` 的开场部分（`startUnite` / `_startUniteClient` / `_finishUniteClient`）
// 接到一局上 —— `MatchSession : IMatchUniteStartHost`：
//   * 服务端跑：一块 `u` 场地 + `FieldRunner`（`_uniteTick` 每拍推公开帧）；
//   * 客户端跑：一块 cc 场地（`CcField` + `Launch`）、全员 `b.start`、`UNITE` 公开帧；
//   * 结束：`finishUniteClient` 收战果，`COMBAT_END` 后结算。
// 0.4 已删除 100 席变体 / 接力（`unitePlans` / `_uniteRound` / `_relayToken` 等都不在了）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchUniteStartHost
    {
        /// <summary>`this._uniteLeftKey`（上一拍的联防剩余签名）。</summary>
        public string uniteLeftKey;
        /// <summary>`this.unitePlan`（`{ helpers, leakers, leaked }`）。</summary>
        public MatchUnite.UnitePlan unitePlanObj;

        // ---- IMatchUniteTickHost / IMatchUniteStartHost 的状态 --------------------------------------------------------
        string IMatchUniteTickHost.UniteLeftKey { get => uniteLeftKey; set => uniteLeftKey = value; }
        MatchUnite.UnitePlan IMatchUniteStartHost.UnitePlan
        {
            get => unitePlanObj;
            set => unitePlanObj = value;
        }
        bool IMatchUniteStartHost.SchedulerInstant => sched.Instant;
        object IMatchUniteStartHost.Runner { get => runner; set => runner = value; }

        // ---- 通告 / 派发 ---------------------------------------------------------------------------------------------
        void IMatchUniteStartHost.TickerText(object message, int priority)
            => MatchMessaging.TickerText(this, message, priority);
        void IMatchUniteStartHost.OnStartUnite(MatchUnite.UnitePlan plan)
            => MatchBotEmotes.OnStartUnite(this, plan);
        void IMatchUniteOptsHost.Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => DispatchResult(ps, hook, ev);
        Dictionary<string, object> IMatchUniteOptsHost.BattleInput(MatchPlayerState ps, string side,
            double colOffset, Dictionary<double, object> carry, bool reached)
            => ps.BattleInput(side, colOffset, carry, reached);

        // ---- 服务端跑 -------------------------------------------------------------------------------------------------
        IMatchSimBattle IMatchUniteStartHost.NewUniteBattle(Dictionary<string, object> opts)
            => MatchCombat.NewBattle(BattleOptsOwner, opts, rules, false, ReportError);
        object IMatchUniteStartHost.MakeRunner(List<RunnerField> fields,
            Action<MatchFieldRunner> onTick, Action<MatchFieldRunner> onDone)
            => new MatchFieldRunner(this, fields, onTick, onDone);
        void IMatchUniteStartHost.StartRunner(object runnerObj)
        {
            if (runnerObj is MatchFieldRunner r) r.Start();
        }
        void IMatchUniteStartHost.CollectSimErrors(Dictionary<string, object> f, Dictionary<string, object> res)
            => MatchCombat.CollectSimErrors(simErrors, new CombatFieldRef(f), res);
        object IMatchUniteStartHost.Later(double ms, Action action) => Later(ms, action);
        void IMatchUniteStartHost.Settle(MatchUnite.UnitePlan plan, Dictionary<string, object> result)
            => MatchSettle.Settle(this, plan, result);

        // ---- 客户端跑 -------------------------------------------------------------------------------------------------
        void IMatchUniteStartHost.StartUniteClient(MatchUnite.UnitePlan plan)
            => MatchUnitePhase.StartUniteClient(this, plan);
        Dictionary<string, object> IMatchUniteStartHost.CcField(string fieldId, string kind, List<string> players,
            Dictionary<string, object> opts)
            => MatchClientCombat.CcField(this, fieldId, kind, players, opts);
        void IMatchUniteStartHost.SendStart(string playerId, Dictionary<string, object> f, bool watch)
            => SendStart(playerId, f, watch);
        void IMatchUniteStartHost.Launch(List<Dictionary<string, object>> fs)
            => MatchClientCombat.Launch(this, fs);
        IMatchSimBattle IMatchUniteStartHost.SpecBattle(Dictionary<string, object> spec)
            => MatchClientCombat.SpecBattle(this, spec, null);
        MatchTestTrace.Slice IMatchUniteStartHost.TestSlice() => MatchTestTrace.TestSlice(this);

        /// <summary>`startUnite(plan)`（服务端 / 客户端两条路由已对拍）。</summary>
        public void StartUnite(MatchUnite.UnitePlan plan, int round = 1)
        {
            audit?.CheckBeforeStartUnite(plan);
            MatchUnitePhase.StartUnite(this, plan, round);
            audit?.RunInvariants();
        }
    }
}
