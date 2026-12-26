// Stronghold.Sim / Match/MatchBossHost.cs
//
// 第 658 批：把最终攻势 / 隐秘核心（`bossRounds.js` 的开场与运行时，590 批起的 `MatchBossRounds` /
// `MatchBossStart` 已对拍）接到一局上 —— `MatchSession : IMatchBossStartHost` / `IMatchBossTickHost`：
//   * 共享血池、BOSS_HIT 播报、逐块首领场地（客户端 `_ccField` / 服务端 FieldRunner）、队伍 LP 与加时抽血；
//   * `b.pool` 节流广播、首领时钟（`_bossClockTick`）、接管（`_bossHandover` / `_bossServerRun`）、
//     收尾（池空 → 胜利 / 队伍 LP 0 → 失败）与隐秘核心资格判断；
//   * 观战面（`_defaultWatch` / `_watchBossFields` / `_humansShowing`）走已接通的 `MatchWatch`。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchBossStartHost, IMatchBossTickHost
    {
        // ---- IMatchBossRoundsHost --------------------------------------------------------------------------------------
        public IMatchBossPool BossPool { get => bossPool; set => bossPool = value; }
        public string FinalEnding { get => finalEnding; set => finalEnding = value; }
        double IMatchBossRoundsHost.BossPubAt { get => bossPubAt; set => bossPubAt = value; }
        public double OvertimeApplied { get => overtimeApplied; set => overtimeApplied = value; }
        public double OvertimeStartReal { get => bossOvertimeStartReal; set => bossOvertimeStartReal = value; }
        List<MatchPlayerState> IMatchBossRoundsHost.AlivePlayers() => AlivePlayerList();
        public void BossPublic() => MatchBossRounds.BossPublic(this);

        // ---- IMatchBossRunHost -----------------------------------------------------------------------------------------
        bool IMatchBossRunHost.VirtualScheduler => sched.Virtual;
        MatchHeadlessPacer IMatchBossRunHost.Pacer
        {
            get => pacer as MatchHeadlessPacer;
            set => pacer = value;
        }
        public void SendStart(string playerId, Dictionary<string, object> f)
            => MatchClientCombat.SendStart(this, playerId, f);
        void IMatchBossRunHost.RunOnServer(Dictionary<string, object> f, string why)
            => MatchClientCombat.RunOnServer(this, f, why);
        public IMatchSimBattle SpecBattle(Dictionary<string, object> spec, object sharedBoss)
            => MatchClientCombat.SpecBattle(this, spec, sharedBoss);
        public void HookBossLeaks(Dictionary<string, object> f, IMatchSimBattle battle)
            => HookBossFieldLeaks(battle);
        public void FieldDone(Dictionary<string, object> f) => MatchClientCombat.FieldDone(this, f);
        public void CheckFinalEnd() => MatchBossRounds.CheckFinalEnd(this);

        // ---- IMatchPoolBroadcastHost -----------------------------------------------------------------------------------
        double IMatchPoolBroadcastHost.LastPoolAt { get => lastPoolAt; set => lastPoolAt = value; }
        string IMatchPoolBroadcastHost.LastPoolKey { get => lastPoolKey; set => lastPoolKey = value; }
        public void Broadcast(Dictionary<string, object> msg) => MatchMessaging.Broadcast(this, msg);

        // ---- IMatchBossFinalEndHost ------------------------------------------------------------------------------------
        double IMatchBossFinalEndHost.BossStartAt { get => bossStartAt ?? 0; set => bossStartAt = value; }
        public List<string> HumansShowing(Dictionary<string, object> f)
            => Watch.HumansShowing(new MatchFieldView(f));

        // ---- IMatchBossFinishHost --------------------------------------------------------------------------------------
        Dictionary<string, MatchPlayerState> IMatchBossFinishHost.Players => players;
        double IMatchBossFinishHost.HiddenLayerSum => hiddenLayerSum;
        object IMatchBossFinishHost.Runner { get => runner; set => runner = value; }
        object IMatchBossFinishHost.BossWaves { get => bossWaves; set => bossWaves = value as List<MatchBossWaveGroup>; }
        object IMatchBossFinishHost.BossPairs { get => bossPairs; set => bossPairs = value as List<List<string>>; }
        double IMatchBossFinishHost.OvertimeAt { get => overtimeAt; set => overtimeAt = value; }
        public void CollectSimErrors(Dictionary<string, object> f, Dictionary<string, object> res)
            => MatchCombat.CollectSimErrors(simErrors, new MatchCombatField
            {
                fieldId = Get(f, "fieldId") as string,
                kind = Get(f, "kind") as string,
                players = (Get(f, "players") as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                battle = Get(f, "battle") as IMatchCombatBattleLike,
            }, res);
        public void CharDamageTickers(MatchPlayerState ps, Dictionary<string, object> pp)
            => MatchSettle.CharDamageTickers(this, ps, pp);
        void IMatchBossFinishHost.Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => DispatchResult(ps, hook, ev);
        void IMatchBossFinishHost.TickerText(string text, int priority)
            => MatchMessaging.TickerText(this, text, priority);

        // ---- IMatchBossStartHost ---------------------------------------------------------------------------------------
        bool IMatchBossStartHost.SchedulerInstant => sched.Virtual;
        double IMatchBossStartHost.CombatTimeScale => boot.gd.CombatTimeScale;
        double IMatchBossStartHost.BossOvertimeAfterReal => boot.gd.BossOvertimeAfterReal;
        public void TickerFor(string kind, List<string> names, Dictionary<string, object> opts)
            => MatchMessaging.TickerFor(this, kind, names?.Cast<object>().ToList() ?? new List<object>(),
                Get(opts, "playerId") as string, null, Get(opts, "param"));
        public Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset)
            => ps.BattleInput(side, colOffset);
        public IMatchSimBattle NewBossBattle(Dictionary<string, object> opts)
            => MatchCombat.NewBattle(BattleOptsOwner, opts, rules, false, ReportError);
        public void HookBossFieldLeaks(IMatchSimBattle battle)
        {
            if (!(battle is Battle b)) return;
            b.On("enemyLeak", (ctx, _) =>
            {
                object e = Get(ctx, "enemy");
                double lpr = e is Unit u
                    ? (!double.IsNaN(u.lpr) && u.lpr >= 0 ? u.lpr : 1)
                    : Get(e, "lpr") is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= 0 ? d : 1;
                MatchBossRounds.TeamLpLoss(this, lpr);
            }, -1000, "match");
            b.On("lpLoss", (ctx, _) => MatchBossRounds.TeamLpLoss(this, Get(ctx, "amount")), -1000, "match");
        }
        public object MakeRunner(List<RunnerField> fields, Action<MatchFieldRunner> onTick,
            Action<MatchFieldRunner> onDone, bool emit = true)
            => new MatchFieldRunner(this, fields, onTick, onDone, emit);
        public void StartRunner(object runnerIn) => (runnerIn as MatchFieldRunner)?.Start();
        public Dictionary<string, object> CcField(string fieldId, string kind, List<string> players,
            Dictionary<string, object> opts, Dictionary<string, object> boss)
            => MatchClientCombat.CcField(this, fieldId, kind, players, opts, boss);
        public void Launch(List<Dictionary<string, object>> recs) => MatchClientCombat.Launch(this, recs);
        public void WatchBossFields(List<Dictionary<string, object>> recs)
            => Watch.WatchBossFields(recs.Select(f => (IMatchWatchField)new MatchFieldView(f)).ToList());

        // ---- IMatchBossTickHost ----------------------------------------------------------------------------------------
        void IMatchBossTickHost.Flush() => Flush();
    }
}
