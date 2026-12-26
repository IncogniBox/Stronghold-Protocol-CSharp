// Stronghold.Sim / Match/MatchUnitePhase.cs
//
// 逐行移植自原工程 server/match/match/unitePhase.js 的**开场 / 收尾**部分（第 575 批；0.4 已删除 100 席变体、
// 阶段 1→2 规划与接力，这些函数随之退场）：
//   * `startUnite(plan)` / `_startUnite*Client(plan)` / `_finishUniteClient()`——唯一一份计划的一轮联防；
//   * `_uniteOpts(plan, limit)`（第 576 批）——联防战场的 Battle 选项：`u:<round>` 种子、GEO.UNITE_RECT、
//     `uniteBattleOpts` 的出怪 / 帮手输入、`layerGainsEnabled:false` 的旗标、本回合波次的数值覆盖。
// `_uniteTick` 的实时公开帧见下方。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`_uniteOpts` 要读的一局。</summary>
    public interface IMatchUniteOptsHost
    {
        IMatchGameData Gd { get; }
        string StageId { get; }
        string ModeId { get; }
        int Round { get; }
        /// <summary>`this.seed`。</summary>
        double Seed { get; }
        /// <summary>`this.wave`（只用到它的数值覆盖）。</summary>
        MatchWaves.WaveBuild Wave { get; }
        Dictionary<string, Dictionary<string, object>> LastResults { get; }
        /// <summary>`ps.battleInput({ side, colOffset, carry, reached })`。</summary>
        Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset,
            Dictionary<double, object> carry, bool reached);
        /// <summary>`this.dispatch(ps, 'onBattleStart', ev)`。</summary>
        void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
    }

    /// <summary>`_uniteTick` / `_uniteTickMany` 要读的一局。</summary>
    public interface IMatchUniteTickHost
    {
        /// <summary>`this._uniteLeftKey`（上一拍的 `uniteLeft` 序列化字节）。</summary>
        string UniteLeftKey { get; set; }
        void MarkPublic();
    }

    /// <summary>`_uniteTick` 读的场地主时钟（JS 的 `runner`）。</summary>
    public interface IMatchUniteTickRunner
    {
        IReadOnlyList<RunnerField> Fields { get; }
        int Ticks { get; }
    }

    /// <summary>`startUnite`（单人计划 / 服务端跑）要读的一局。</summary>
    public interface IMatchUniteStartHost : IMatchUniteOptsHost, IMatchUniteTickHost
    {
        string Phase { get; set; }
        bool ClientCombat { get; }
        MatchUnite.UnitePlan UnitePlan { get; set; }
        List<Dictionary<string, object>> Fields { get; set; }
        double Deadline { get; set; }
        bool SchedulerInstant { get; }
        double Now();
        double GameSpeed { get; }
        object Runner { get; set; }
        void DefaultWatch();
        /// <summary>`tickerText(msg(...), priority)`：渲染好的字符串或 `{msgid, params}` 消息体。</summary>
        void TickerText(object message, int priority);
        /// <summary>`onStartUnite(this, plan)`（AI 帮手说一句「合作愉快」）。</summary>
        void OnStartUnite(MatchUnite.UnitePlan plan);
        /// <summary>`this._startUniteClient(plan)`（客户端开战分支）。</summary>
        void StartUniteClient(MatchUnite.UnitePlan plan);
        IMatchSimBattle NewUniteBattle(Dictionary<string, object> opts);
        object MakeRunner(List<RunnerField> fields, Action<MatchFieldRunner> onTick, Action<MatchFieldRunner> onDone);
        void StartRunner(object runner);
        void CollectSimErrors(Dictionary<string, object> f, Dictionary<string, object> res);
        object Later(double ms, Action action);
        double Scaled(double ms);
        /// <summary>`this.settle(plan, res)`。</summary>
        void Settle(MatchUnite.UnitePlan plan, Dictionary<string, object> result);

        // ---- 客户端战斗（_startUniteClient / _finishUniteClient） --------------------------------------------------
        string RoomCode { get; }
        /// <summary>`this._ccField({ fieldId, kind, players, opts })`。</summary>
        Dictionary<string, object> CcField(string fieldId, string kind, List<string> players,
            Dictionary<string, object> opts);
        /// <summary>`this._viewers()`。</summary>
        List<MatchPlayerState> Viewers();
        void ClearWatchers();
        void SetWatcher(string playerId, string fieldId);
        bool HasWatcher(string playerId);
        /// <summary>`this._sendStart(pid, f, { watch })`。</summary>
        void SendStart(string playerId, Dictionary<string, object> f, bool watch);
        void Launch(List<Dictionary<string, object>> fields);
        void StopClientCombat();
        IMatchSimBattle SpecBattle(Dictionary<string, object> spec);
        void LogWarn(string message);
        MatchTestTrace.Slice TestSlice();
        void ReportError(string label, Exception e);
    }

    public static class MatchUnitePhase
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        static double JsRound(double x) => Math.Floor(x + 0.5);

        static Dictionary<string, object> RectDict(Rect r)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["r0"] = (double)r.r0, ["r1"] = (double)r.r1, ["c0"] = (double)r.c0, ["c1"] = (double)r.c1,
            };

        public static void UniteTick(IMatchUniteTickHost m, IMatchUniteTickRunner runner)
        {
            if (runner?.Fields == null) return;
            var f = runner.Fields.Count > 0 ? runner.Fields[0] : null;
            if (f == null || f.battle == null || runner.Ticks % 30 != 0) return;
            string key = "";
            try { key = JsJson.Stringify(f.battle.UniteLeft()); }
            catch { key = ""; }
            if (key == m.UniteLeftKey) return;
            m.UniteLeftKey = key;
            m.MarkPublic();
        }

        /// <summary>
        /// 开一场联防（≤ MAX_SEATS 的单计划形状）：服务端跑一块 `u` 场地，结束时 `COMBAT_END` 之后结算。
        /// `clientCombat` 时交给 `_startUniteClient`（100 席变体的多计划形状由 `_startUniteVariant` 处理）。
        /// </summary>
        public static void StartUnite(IMatchUniteStartHost m, MatchUnite.UnitePlan plan, int round = 1)
        {
            if (m.ClientCombat) { m.StartUniteClient(plan); return; }
            m.Phase = Phase.UNITE;
            m.UnitePlan = plan;
            double limit = m.Wave != null ? m.Wave.timeLimit : 60;
            var battle = m.NewUniteBattle(UniteOpts(m, plan, limit));
            var players = (plan?.helpers ?? new List<MatchPlayerState>()).Select(p => (object)p.playerId).ToList();
            var f = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = "u", ["kind"] = "unite", ["players"] = players, ["battle"] = battle, ["live"] = true,
            };
            m.Fields = new List<Dictionary<string, object>> { f };
            m.Deadline = m.SchedulerInstant ? 0 : m.Now() + JsRound((limit / m.GameSpeed) * 1000);
            m.DefaultWatch();
            m.MarkPublic();
            var names = (plan?.helpers ?? new List<MatchPlayerState>()).Select(p => (object)p.name).ToList();
            m.TickerText(KitShared.M(
                "msgid", "联防阶段：{names} 迎战突破防线的敌人",
                "params", KitShared.M("names", names)), MatchCommon.FLOW_TICKER_PRIORITY);
            m.OnStartUnite(plan);   // AI 帮手在联防开场说一句「合作愉快」
            m.UniteLeftKey = null;
            var rf = new RunnerField
            {
                fieldId = "u", kind = "unite",
                players = (plan?.helpers ?? new List<MatchPlayerState>()).Select(p => p.playerId).ToList(),
                battle = battle, live = true,
            };
            var runnerFields = new List<RunnerField> { rf };
            var runner = m.MakeRunner(runnerFields,
                r => UniteTick(m, r),
                r =>
                {
                    if (m.Phase != Phase.UNITE) return;
                    var res = r.ResultOf(rf);
                    m.CollectSimErrors(f, res);
                    f["live"] = false;
                    m.Deadline = 0;
                    m.MarkPublic();
                    m.Later(m.Scaled(KitShared.Num(MatchCommon.DELAYS["COMBAT_END"])), () => m.Settle(plan, res));
                });
            m.Runner = runner;
            m.StartRunner(runner);
        }

        static List<string> PlayerIds(Dictionary<string, object> f)
            => (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();

        /// <summary>
        /// 客户端战斗下的联防开场：一块 `u` 场地（复算 spec），所有观战者（含观战座）本地跑同一份 spec；
        /// 参战的帮手看自己的场地，其余人带 `watch: true`。
        /// </summary>
        public static void StartUniteClient(IMatchUniteStartHost m, MatchUnite.UnitePlan plan)
        {
            m.Phase = Phase.UNITE;
            m.UnitePlan = plan;
            double limit = m.Wave != null ? m.Wave.timeLimit : 60;
            var f = m.CcField("u", "unite",
                (plan?.helpers ?? new List<MatchPlayerState>()).Select(p => p.playerId).ToList(),
                UniteOpts(m, plan, limit));
            m.Deadline = m.SchedulerInstant ? 0 : m.Now() + JsRound((limit / m.GameSpeed) * 1000);
            m.ClearWatchers();
            m.Launch(new List<Dictionary<string, object>> { f });
            var psList = f["players"] as List<object> ?? new List<object>();
            foreach (var ps in m.Viewers() ?? new List<MatchPlayerState>())
            {
                m.SetWatcher(ps.playerId, "u");
                m.SendStart(ps.playerId, f, !psList.Contains(ps.playerId));
            }
            m.MarkPublic();
            var names = (plan?.helpers ?? new List<MatchPlayerState>()).Select(p => (object)p.name).ToList();
            m.TickerText(KitShared.M(
                "msgid", "联防阶段：{names} 迎战突破防线的敌人",
                "params", KitShared.M("names", names)), MatchCommon.FLOW_TICKER_PRIORITY);
        }

        /// <summary>客户端跑的联防结束（每块 cc 场地都完成时调用）：收战果、停客户端战斗、`COMBAT_END` 后结算。</summary>
        public static void FinishUniteClient(IMatchUniteStartHost m)
        {
            if (m.Phase != Phase.UNITE) return;
            var f = m.Fields[0];
            var res = f != null ? Get(f, "result") as Dictionary<string, object> : null;
            m.CollectSimErrors(f, res);
            m.StopClientCombat();
            f["live"] = false;
            m.Deadline = 0;
            m.MarkPublic();
            var plan = m.UnitePlan;
            m.Later(m.Scaled(KitShared.Num(MatchCommon.DELAYS["COMBAT_END"])), () => m.Settle(plan, res));
        }

        public static Dictionary<string, object> UniteOpts(IMatchUniteOptsHost m, MatchUnite.UnitePlan plan,
            double limit)
        {
            var bo = MatchUnite.UniteBattleOpts(m.Gd, m.Round, plan, limit, m.LastResults,
                (ps, side, colOffset, carry, reached) => m.BattleInput(ps, side, colOffset, carry, reached),
                (ps, hook, ev) => m.Dispatch(ps, hook, ev));
            var wave = bo["wave"] as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var flags = new Dictionary<string, object>(StringComparer.Ordinal) { ["layerGainsEnabled"] = false };
            if (m.Gd?.Dp != null) foreach (var kv in m.Gd.Dp) flags[kv.Key] = kv.Value;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seed"] = (double)Rng.DeriveSeed(m.Seed, "u:" + m.Round.ToString(CultureInfo.InvariantCulture)),
                ["kind"] = "unite",
                ["modeId"] = m.ModeId,
                ["round"] = (double)m.Round,
                ["stageId"] = m.StageId,
                ["rect"] = RectDict(Geo.UNITE_RECT),
                ["timeLimit"] = limit,
                ["players"] = bo["players"],
                ["spawns"] = MatchCombat.SanitizeSpawns(m.Gd, wave["spawns"]),
                ["routes"] = wave["routes"],
                ["sharedBoss"] = null,
                ["flags"] = flags,
                ["fieldId"] = "u",
                ["enemyOverrides"] = m.Wave?.overrides != null
                    ? new Dictionary<string, object>(m.Wave.overrides, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal),
                ["waveId"] = wave["templateId"],
            };
            return outp;
        }
    }
}
