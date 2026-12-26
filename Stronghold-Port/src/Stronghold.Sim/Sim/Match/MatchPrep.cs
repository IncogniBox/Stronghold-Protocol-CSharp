// Stronghold.Sim / Match/MatchPrep.cs
//
// 逐行移植自原工程 server/match/match/prep.js 的**决定 / 收尾**部分（第 572 批）：
//   * `prepDeadlineSeconds()`——本回合休整期的时限（单人 / 无人能按 Ready ⇒ null；回合声明 prepTime 用它；
//     没声明但「1 真人 + N AI」的兜底房间里用 `timers.infoCheck`）；
//   * `onReadyChanged(ps)` / `maybeEndPrep()`——全员就绪后排队一次结束（deadline 一直留到阶段真的结束）；
//   * `prepDeadline()`——时限到了：未就绪的人替选个人选择、结算临时区、置就绪，然后结束；
//   * `endPrep()`——取消彩排、清 deadline、`onPrepEnd` + `PlayerState.endPrep`，再按回合分派最终攻势 / 隐秘核心 / 战斗。
// `enterPrep` / `scheduleBotPrep`（机器人分片）属于运行时管线，等调度那一批接上。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`prep.js` 的决定 / 收尾要读的一局。</summary>
    public interface IMatchPrepHost
    {
        IMatchGameData Gd { get; }
        string Phase { get; set; }
        /// <summary>`this.sp`（进入休整期时清空）。</summary>
        object Sp { get; set; }
        int Round { get; }
        bool IsSolo { get; }
        /// <summary>`this.soloUntimed`（0.4：休整期不计时的唯一口径）。</summary>
        bool SoloUntimed { get; }
        /// <summary>`this._prepEndQueued`。</summary>
        bool PrepEndQueued { get; set; }
        /// <summary>`this.hiddenLayerSum`。</summary>
        double HiddenLayerSum { get; set; }
        List<MatchPlayerState> AlivePlayers();
        /// <summary>`this.setDeadline(seconds, fn)`（seconds 为 null = 取消）。</summary>
        void SetDeadline(double? seconds, Action onExpire);
        /// <summary>`this.later(0, fn)`。</summary>
        void LaterZero(Action action);
        void MarkPublic();
        /// <summary>`this.autoPickPersonalChoice(ps, 'random')`。</summary>
        void AutoPickPersonalChoice(MatchPlayerState ps, string mode);
        /// <summary>`ps.autoPickCommands()`（0.4：时限到了先替选指令草稿）。</summary>
        void AutoPickCommands(MatchPlayerState ps);
        /// <summary>`ps.resolveTemp()`。</summary>
        void ResolveTemp(MatchPlayerState ps);
        /// <summary>`ps.ready = v; ps.dirty()`。</summary>
        void SetReadyRaw(MatchPlayerState ps, bool ready);
        /// <summary>`ps.endPrep()`。</summary>
        void EndPrepPlayer(MatchPlayerState ps);
        /// <summary>`ps.activatedLayers()`。</summary>
        double ActivatedLayers(MatchPlayerState ps);
        /// <summary>`this.dispatch(ps, 'onPrepEnd', { round })`。</summary>
        void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev);
        /// <summary>`this._cancelRehearsal()`。</summary>
        void CancelRehearsal();
        /// <summary>`ps.checkItemMerges()`（上一期结束时欠着的合成在这里补）。</summary>
        void CheckItemMerges(MatchPlayerState ps);
        /// <summary>`ps.recompute()`。</summary>
        void Recompute(MatchPlayerState ps);
        /// <summary>`this.scheduleBotPrep(ps, i)`（机器人分片整备，调度那一批接上）。</summary>
        void ScheduleBotPrep(MatchPlayerState ps, int index);
        void StartFinalAssault(bool hidden);
        void StartCombat();
    }

    public static class MatchPrep
    {
        /// <summary>
        /// 进入休整期：清 `sp`、逐个座位复位就绪并补做上一期欠着的合成 / 重算、派发 `onPrepStart`，
        /// 然后挂上限时（到点走 `PrepDeadline`）、给机器人座位排分片整备，最后看能不能直接结束。
        /// </summary>
        public static void EnterPrep(IMatchPrepHost m)
        {
            m.Phase = Phase.PREP;
            m.Sp = null;
            var alive = m.AlivePlayers() ?? new List<MatchPlayerState>();
            foreach (var ps in alive)
            {
                ps.ready = false;
                MatchBandCommands.BeginCommandPrep(ps);
                // 上一期结束时获得的装备等在这里补合成：赶在本期的 onPrepStart 发放与玩家操作之前
                m.CheckItemMerges(ps);
                m.Recompute(ps);
                try { m.Dispatch(ps, "onPrepStart", KitShared.M("round", (double)m.Round)); }
                finally { ps.tempLayers = null; }
                m.Recompute(ps);
            }
            m.SetDeadline(m.SoloUntimed ? (double?)null : m.Gd?.PrepTime(m.Round), () => PrepDeadline(m));
            int i = 0;
            foreach (var ps in alive) if (ps.BotControlled) m.ScheduleBotPrep(ps, i++);
            m.MarkPublic();
            MaybeEndPrep(m);
        }

        /// <summary>就绪状态变了：广播 + 看能不能结束。</summary>
        public static void OnReadyChanged(IMatchPrepHost m, MatchPlayerState ps)
        {
            m.MarkPublic();
            MaybeEndPrep(m);
        }

        /// <summary>全员就绪：排队一次结束（deadline 留到阶段真的结束；期间有人取消就绪就作废）。</summary>
        public static void MaybeEndPrep(IMatchPrepHost m)
        {
            if (m.Phase != Phase.PREP || m.PrepEndQueued) return;
            bool AllReady()
            {
                var alive = m.AlivePlayers() ?? new List<MatchPlayerState>();
                return alive.Count > 0 && alive.All(p => p.ready);
            }
            if (!AllReady()) return;
            int round = m.Round;
            m.PrepEndQueued = true;
            // 结束被排进下一拍：玩家可能在这之前取消就绪
            m.LaterZero(() =>
            {
                m.PrepEndQueued = false;
                if (m.Phase == Phase.PREP && m.Round == round && AllReady()) EndPrep(m);
            });
        }

        /// <summary>休整期时限到了：未就绪的人替选个人选择、结算临时区、置就绪，然后结束这一期。</summary>
        public static void PrepDeadline(IMatchPrepHost m)
        {
            if (m.Phase != Phase.PREP) return;
            foreach (var ps in m.AlivePlayers() ?? new List<MatchPlayerState>())
            {
                if (ps.ready) continue;
                m.AutoPickCommands(ps);
                m.AutoPickPersonalChoice(ps, "random");
                m.ResolveTemp(ps);
                m.SetReadyRaw(ps, true);
            }
            EndPrep(m);
        }

        /// <summary>休整期结束：取消彩排、清 deadline、派发 `onPrepEnd`、结算每位棋手，再按回合分派下一阶段。</summary>
        public static void EndPrep(IMatchPrepHost m)
        {
            if (m.Phase != Phase.PREP) return;
            // 等房主答案的彩排随休整期一起死掉：它们的机器人改放默认阵型，迟到的答案被忽略
            m.CancelRehearsal();
            m.SetDeadline(0, null);
            var alive = m.AlivePlayers() ?? new List<MatchPlayerState>();
            // §37.356：本期到期的临时件先于 <休整期结束时> 效果结算（不论这期怎么结束）。
            foreach (var ps in alive) m.ResolveTemp(ps);
            foreach (var ps in alive) m.Dispatch(ps, "onPrepEnd", KitShared.M("round", (double)m.Round));
            foreach (var ps in alive) m.EndPrepPlayer(ps);
            int r = m.Round;
            if (r == m.Gd.BossRound)
            {
                m.HiddenLayerSum = alive.Sum(ps => m.ActivatedLayers(ps));
                m.StartFinalAssault(false);
            }
            else if (r == m.Gd.HiddenRound)
            {
                m.StartFinalAssault(true);
            }
            else
            {
                m.StartCombat();
            }
        }
    }
}
