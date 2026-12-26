// Stronghold.Sim / Match/MatchPreRecon.cs
//
// 逐行移植自原工程 server/match/match/phases.js 的**预重构阶段**（第 597 批）：
//   * `enterPreRecon()`——BAND_DRAFT → PRE_RECON，清选择 / 总览 / 继续集合，机器人先记空选择，挂计时；
//   * `reconDeadline()` / `maybeEndPreRecon()`——计时耗尽先进总览再 15 秒兜底；全员交齐排一个 `later(0)` 进总览；
//   * `enterReconSummary()` / `reconContinue(ps)` / `maybeFinishReconSummary()`——总览锁定、AI 自动确认、真人点继续；
//   * `finishPreRecon()`——清计时、补选、应用自主禁用，进 BATTLE_CHECK；
//   * `fillReconChoices()`——「重构协助 / 熔芯负载」缺失项的独立流补选；
//   * `reconChoice(ps, msg)`——提交（可多次，后到覆盖先到；总览亮起后锁定）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>预重构阶段要读的一局。</summary>
    public interface IMatchPreReconHost
    {
        IMatchGameData Gd { get; }
        string Phase { get; set; }
        bool SoloUntimed { get; }
        double Seed { get; }
        /// <summary>`this.reconChoices`：playerId → 选择记录。</summary>
        Dictionary<string, object> ReconChoices { get; set; }
        /// <summary>`this.reconSummary`。</summary>
        bool ReconSummary { get; set; }
        /// <summary>`this.reconContinues`。</summary>
        HashSet<string> ReconContinues { get; }
        List<MatchPlayerState> Order { get; }
        /// <summary>`this._reconAdvanceTimer`。</summary>
        object ReconAdvanceTimer { get; set; }
        /// <summary>`this.setDeadline(seconds, fn)`。</summary>
        void SetDeadline(double seconds, Action onExpire);
        object Later(double ms, Action action);
        void MarkPublic();
        void Flush(bool full = false);
        /// <summary>`this.applyReconSelfBans()`。</summary>
        void ApplyReconSelfBans();
        void EnterBattleCheck();
    }

    public static class MatchPreRecon
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;

        /// <summary>`BAND_DRAFT` → `PRE_RECON`：清空选择 / 总览 / 继续集合，机器人先记空选择，挂计时。</summary>
        public static void EnterPreRecon(IMatchPreReconHost m)
        {
            if (m.Phase != Phase.BAND_DRAFT) return;
            m.Phase = Phase.PRE_RECON;
            m.ReconChoices = new Dictionary<string, object>(StringComparer.Ordinal);
            m.ReconSummary = false;
            m.ReconContinues.Clear();
            foreach (var ps in m.Order ?? new List<MatchPlayerState>())
                if (ps != null && ps.BotControlled)
                    m.ReconChoices[ps.playerId] = new Dictionary<string, object>(StringComparer.Ordinal);
            m.SetDeadline(m.SoloUntimed ? 0 : m.Gd.Timer("preRecon"), () => ReconDeadline(m));
            m.MarkPublic();
            m.Flush(true);
            MaybeEndPreRecon(m);
        }

        /// <summary>计时耗尽：先切到总览（没交的按空选择），再 15 秒兜底强制进入下一阶段。</summary>
        public static void ReconDeadline(IMatchPreReconHost m)
        {
            if (m.ReconSummary) { FinishPreRecon(m); return; }
            EnterReconSummary(m);
            m.Later(15000, () => FinishPreRecon(m));
        }

        /// <summary>全员交齐（机器人 / 离开的人算已交）⇒ 排一个 `later(0)` 切总览。</summary>
        public static void MaybeEndPreRecon(IMatchPreReconHost m)
        {
            if (m.Phase != Phase.PRE_RECON || m.ReconAdvanceTimer != null || m.ReconSummary) return;
            bool all = (m.Order ?? new List<MatchPlayerState>()).All(p =>
                p == null || p.isBot || p.left
                || (m.ReconChoices != null && m.ReconChoices.ContainsKey(p.playerId)));
            if (!all) return;
            m.ReconAdvanceTimer = m.Later(0, () =>
            {
                m.ReconAdvanceTimer = null;
                if (m.Phase == Phase.PRE_RECON) EnterReconSummary(m);
            });
        }

        /// <summary>切到「队伍预重构总览」：选择锁死，等每位在场真人点「继续」（AI 自动算已确认）。</summary>
        public static void EnterReconSummary(IMatchPreReconHost m)
        {
            if (m.Phase != Phase.PRE_RECON || m.ReconSummary) return;
            m.ReconSummary = true;
            // 没选协助 / 负载的座位在总览亮起时补选（总览展示的就是这一局实际生效的那一份）
            FillReconChoices(m);
            foreach (var ps in m.Order ?? new List<MatchPlayerState>())
                if (ps != null && ps.isBot) m.ReconContinues.Add(ps.playerId);
            m.MarkPublic();
            m.Flush(true);
            MaybeFinishReconSummary(m);
        }

        /// <summary>总览上点「继续」：记下这名真人；全齐 ⇒ 进入下一阶段。</summary>
        public static Dictionary<string, object> ReconContinue(IMatchPreReconHost m, MatchPlayerState ps)
        {
            if (m.Phase != Phase.PRE_RECON || !m.ReconSummary) return MatchCommon.Fail("WRONG_PHASE");
            if (ps == null || !ps.alive) return MatchCommon.Fail("ELIMINATED");
            if (m.ReconContinues.Contains(ps.playerId)) return MatchCommon.Ok();
            m.ReconContinues.Add(ps.playerId);
            m.MarkPublic();
            MaybeFinishReconSummary(m);
            return MatchCommon.Ok();
        }

        /// <summary>还有在场真人没点「继续」就等着；全齐 ⇒ 收尾。</summary>
        public static void MaybeFinishReconSummary(IMatchPreReconHost m)
        {
            if (m.Phase != Phase.PRE_RECON || !m.ReconSummary) return;
            bool waiting = (m.Order ?? new List<MatchPlayerState>()).Any(p =>
                p != null && p.alive && !p.left && !p.isBot && !m.ReconContinues.Contains(p.playerId));
            if (!waiting) FinishPreRecon(m);
        }

        /// <summary>预重构结束：清计时、补选、应用自主禁用，进 BATTLE_CHECK。</summary>
        public static void FinishPreRecon(IMatchPreReconHost m)
        {
            if (m.Phase != Phase.PRE_RECON) return;
            m.SetDeadline(0, null);
            m.ReconSummary = false;
            // 兜底（幂等）：总览上没补过（例如直接结束）的座位在这里补上协助 / 负载
            FillReconChoices(m);
            // 自主禁用（每名玩家自己禁的 1 个盟约）在阶段结束、第 1 回合开打之前生效
            m.ApplyReconSelfBans();
            m.EnterBattleCheck();
        }

        /// <summary>
        /// 「重构协助 / 熔芯负载」没人选时的随机补选：每个座位这两个字段各缺一个（含非法值）就抽一个补上，
        /// 已经选了合法 id 的保留。随机数来自独占流 `recon-seat:&lt;playerId&gt;:&lt;assist|load&gt;`。
        /// </summary>
        public static void FillReconChoices(IMatchPreReconHost m)
        {
            if (m.Gd == null || !m.Gd.IsRecon || m.ReconChoices == null) return;
            foreach (var ps in m.Order ?? new List<MatchPlayerState>())
            {
                if (ps == null) continue;
                var cur = m.ReconChoices.TryGetValue(ps.playerId, out var v) ? Obj(v) : null;
                var own = cur ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string assist = own.TryGetValue("assist", out var a0) && a0 is string a1
                    && ReconModes.RECON_ASSIST_IDS.Contains(a1) ? a1
                    : Rng.Create(Rng.DeriveSeed(m.Seed, "recon-seat:" + ps.playerId + ":assist"))
                        .Pick(ReconModes.RECON_ASSIST_IDS);
                string load = own.TryGetValue("load", out var l0) && l0 is string l1
                    && ReconModes.RECON_LOAD_IDS.Contains(l1) ? l1
                    : Rng.Create(Rng.DeriveSeed(m.Seed, "recon-seat:" + ps.playerId + ":load"))
                        .Pick(ReconModes.RECON_LOAD_IDS);
                var next = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in own) next[kv.Key] = kv.Value;
                next["assist"] = assist;
                next["load"] = load;
                m.ReconChoices[ps.playerId] = next;
            }
        }

        /// <summary>`g.reconChoice`：可多次提交，后到覆盖先到；总览亮起后锁死。</summary>
        public static Dictionary<string, object> ReconChoice(IMatchPreReconHost m, MatchPlayerState ps,
            Dictionary<string, object> msg)
        {
            if (m.Phase != Phase.PRE_RECON) return MatchCommon.Fail("WRONG_PHASE");
            if (ps == null || !ps.alive) return MatchCommon.Fail("ELIMINATED");
            if (m.ReconSummary) return MatchCommon.Fail("WRONG_PHASE");
            var cur = m.ReconChoices != null && m.ReconChoices.TryGetValue(ps.playerId, out var cv)
                ? Obj(cv) ?? new Dictionary<string, object>(StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            var next = new Dictionary<string, object>(StringComparer.Ordinal);
            next["major"] = msg.ContainsKey("major") ? CopyList(Get(msg, "major")) : Get(cur, "major");
            next["minor"] = msg.ContainsKey("minor") ? CopyList(Get(msg, "minor")) : Get(cur, "minor");
            next["story"] = msg.ContainsKey("story") ? Get(msg, "story") : Get(cur, "story");
            next["bosses"] = msg.ContainsKey("bosses")
                ? (Json.Truthy(Get(msg, "bosses")) ? MatchWaves.Copy(Obj(Get(msg, "bosses"))) : null)
                : Get(cur, "bosses");
            next["assist"] = msg.ContainsKey("assist") ? Get(msg, "assist") : Get(cur, "assist");
            next["load"] = msg.ContainsKey("load") ? Get(msg, "load") : Get(cur, "load");
            next["ban"] = msg.ContainsKey("ban") ? Get(msg, "ban") : Get(cur, "ban");
            m.ReconChoices[ps.playerId] = next;
            m.MarkPublic();
            MaybeEndPreRecon(m);
            return MatchCommon.Ok();
        }

        static List<object> CopyList(object v)
            => v is List<object> list ? new List<object>(list) : null;
    }
}
