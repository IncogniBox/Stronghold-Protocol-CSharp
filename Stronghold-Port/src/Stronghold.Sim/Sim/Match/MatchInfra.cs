// Stronghold.Sim / Match/MatchInfra.cs
//
// 第 640 批：逐行移植自原工程 server/match/match/infra.js —— 对局的**基础设施**：
//   * 错误隔离（guard）、跨 dispose 跟踪的定时器（later / cancel / scaled）、阶段截止（setDeadline）；
//   * 单人 / 无 Ready 门的时间规则（soloUntimed / hasReadyableHuman / prepUntimed / prepFallbackGuard）；
//   * 玩家列表（alivePlayers / humans）、池里还有哪些盟约（bondInPool / bondLive）；
//   * 首领回合的分组 / 场地（bossGroupOf / bossAreaOf / deployLayoutOf / bossAreaRectOf / bossAreaMidOf）；
//   * 左右两半普通带（dualNormal / normalSideOf / normalGroups / deployFieldOf / deployMapFor）。
// 读这些的静态判据已经在 MatchViewEnemies / Layouts / MatchBoard 里，本文件只把它们接到一局上，
// 并按 JS 的时序维护定时器集合（dispatch / dispatchItem 随效果派发器那一批接）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        readonly HashSet<object> _timers = new HashSet<object>();
        object _phaseTimer;
        /// <summary>测试房间被扣下的阶段回调（`_testHeld` / `_testArmed`）。</summary>
        MatchTestHeldTimer _testHeld;
        MatchTestHeldTimer _testArmed;

        /// <summary>`!!this._phaseTimer`（诊断 / 对拍用）。</summary>
        public bool HasPhaseTimer => _phaseTimer != null;
        /// <summary>`this.cancel(this._phaseTimer)`。</summary>
        public void CancelPhaseTimer() => Cancel(_phaseTimer);
        /// <summary>`this._timers.size`（诊断用）。</summary>
        public int TimerCount => _timers.Count;

        /// <summary>`guard(fn)`：错误隔离后 flush 视图。</summary>
        public void Guard(Action fn)
        {
            if (disposed) return;
            try { fn(); }
            catch (Exception e) { ReportError("guard", e); }
            try { Flush(); }
            catch (Exception e) { ReportError("flush", e); }
        }

        /// <summary>`later(ms, fn)`：受 dispose 跟踪的定时器（回调本身再套 guard）。</summary>
        public object Later(double ms, Action fn)
        {
            if (disposed) return null;
            object h = null;
            h = sched.SetTimeout(() =>
            {
                _timers.Remove(h);
                if (disposed) return;
                Guard(fn);
            }, ms);
            if (h != null) _timers.Add(h);
            return h;
        }

        public void Cancel(object handle)
        {
            if (handle == null) return;
            sched.ClearTimeout(handle);
            _timers.Remove(handle);
        }

        /// <summary>`scaled(ms)`：`max(0, round(ms * timerScale))`（JS 的 round = floor(x + 0.5)）。</summary>
        public double Scaled(double ms) => Math.Max(0, Math.Floor(ms * timerScale + 0.5));

        /// <summary>`setDeadline(seconds, fn, { silent })`：0 / 非有限 ⇒ 不计时。</summary>
        public void SetDeadline(double seconds, Action fn, bool silent = false)
        {
            Cancel(_phaseTimer);
            _phaseTimer = null;
            if (test) { _testHeld = null; _testArmed = null; }
            if (test && !testTimers && seconds > 0 && fn != null)
            {
                deadline = 0;
                var held = new MatchTestHeldTimer { Seconds = seconds, Fn = fn, Silent = silent };
                _testHeld = held;
                _testArmed = held;
                return;
            }
            if (!(seconds > 0) || fn == null)
            {
                deadline = 0;
                if (test) { _testHeld = null; _testArmed = null; }
                return;
            }
            double ms = Scaled(seconds * 1000);
            deadline = silent ? 0 : sched.Now() + ms;
            _phaseTimer = Later(ms, () =>
            {
                _phaseTimer = null;
                if (test) { _testArmed = null; _testHeld = null; }
                fn();
            });
            if (test) _testArmed = new MatchTestHeldTimer { Seconds = seconds, Fn = fn, Silent = silent };
        }

        // ---- 时间规则 -----------------------------------------------------------------------------------------------
        /// <summary>
        /// `soloUntimed`（0.4）：同盟房只有一位真人 ⇒ 不计时；单人局看版本的 `rules.soloTimed`
        /// （维护者口径：历史单人局仍计时，除非房间选了不限时）。
        /// </summary>
        public bool SoloUntimed
        {
            get
            {
                if (!isSolo) return loneHuman;
                var verRules = KitShared.Get(KitShared.Get(KitShared.Get(boot.gd.Config, "version"), "rules"), "soloTimed");
                return !Equals(verRules, true) || Equals(KitShared.Get(opts, "soloUnlimited"), true);
            }
        }

        // ---- 玩家列表 -----------------------------------------------------------------------------------------------
        public List<MatchPlayerState> AlivePlayerList() => order.Where(p => p.alive).ToList();
        public List<MatchPlayerState> Humans() => order.Where(p => !p.isBot && !p.left).ToList();

        /// <summary>`bondInPool(bondId)`：池里至少有一枚带这个盟约的干员。</summary>
        public bool BondInPool(string bondId)
        {
            foreach (var kv in pool.Entries)
            {
                var c = boot.gd.Chess(kv.Key);
                if (c != null && KitShared.Get(c, "bonds") is List<object> bonds
                    && bonds.Any(b => Equals(b, bondId))) return true;
            }
            return false;
        }

        /// <summary>`bondLive(bondId)`：不在模式的静态失效表里，且池里还有成员。</summary>
        public bool BondLive(string bondId)
            => !boot.gd.ModeInactiveBonds.Contains(bondId) && !UnionBondBanned(bondId) && BondInPool(bondId);

        /// <summary>
        /// 本局被禁用的联合盟约：`disabledBonds` 里 `bondCategory: "UNION"` 的那些。整条词条从干员身上移除
        /// （不同于核心 / 附加盟约的「阵容不完整」，可继续靠其他盟约激活）。
        /// </summary>
        public bool UnionBondBanned(string bondId)
        {
            if (string.IsNullOrEmpty(bondId) || disabledBonds == null) return false;
            var bond = boot?.gd?.Bond(bondId);
            return bond != null && Equals(KitShared.Get(bond, "bondCategory"), "UNION")
                && disabledBonds.Contains(bondId);
        }

        /// <summary>本局被禁用的联合盟约集合（算盟约成员时一次取出，逐条 `UnionBondBanned` 太碎）。</summary>
        public HashSet<string> UnionBannedBonds()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in disabledBonds ?? new List<string>())
                if (UnionBondBanned(id)) set.Add(id);
            return set;
        }

        // ---- 首领回合的分组 -------------------------------------------------------------------------------------------
        public MatchBossGroupRef BossGroupOf(MatchPlayerState ps)
            => ps == null ? null : MatchViewEnemies.BossGroupOf(bossWaves, ps.playerId);
    }
}
