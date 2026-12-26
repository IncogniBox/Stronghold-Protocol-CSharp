// Stronghold.Sim / Match/MatchBandDraft.cs
//
// 逐行移植自原工程 server/match/match/phases.js 的**策略起草助手**：
//   * `humansFirst(order)`（「AI 队友最后选择」的稳定分组）；
//   * `draftTurn()` / `bandTurnMs()`；
//   * `bandTaken(bandId, playerId)` / `defaultBand(playerId)` / `timeoutBand(playerId)`；
//   * `bandFocus(ps, bandId)` / `pickBand(ps, bandId)` / `skipBand(ps)` / `_applyBand(ps, bandId, { dedupe })`。
// 计时器与下一回合的开始属于对局调度，等 phases 那一批接上。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>本局的策略起草状态（JS 的 `this.draft`）。</summary>
    public sealed class MatchBandDraftState
    {
        public List<string> order = new List<string>();
        public int idx;
        public Dictionary<string, string> picks = new Dictionary<string, string>(StringComparer.Ordinal);
        public Dictionary<string, int> skipsLeft = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>g.bandFocus：playerId → 高亮的策略（没有时 null）。</summary>
        public Dictionary<string, string> focus;
        public bool untimed;
        public double turnDeadline;
    }

    /// <summary>`phases.js` 的策略起草助手要读的一局。</summary>
    public interface IMatchBandDraftHost
    {
        string Phase { get; }
        /// <summary>`this.aiPicksLast`（「AI 队友最后选择」）。</summary>
        bool AiPicksLast { get; }
        bool IsSolo { get; }
        IMatchGameData Gd { get; }
        MatchBandDraftState Draft { get; }
        bool IsBot(string playerId);
        /// <summary>`this.scaled(ms)`。</summary>
        double Scaled(double ms);
        void MarkPrivate(MatchPlayerState ps);
        void MarkPublic();
        void StartDraftTurn();
    }

    /// <summary>策略起草的**编排**（阶段进入、轮次计时、AI 席位、收尾）要读的一局。</summary>
    public interface IMatchBandDraftFlowHost : IMatchBandDraftHost
    {
        new string Phase { get; set; }
        new MatchBandDraftState Draft { get; set; }
        List<MatchPlayerState> Order { get; }
        MatchPlayerState PlayerById(string playerId);
        bool SoloUntimed { get; }
        bool SetupVote { get; }
        bool Test { get; }
        /// <summary>`ps.botControlled`（AI 席位与 AI 托管）。</summary>
        bool BotControlled(string playerId);
        Rng RngDraft { get; }
        /// <summary>`this.deadline`（公开的倒计时；起草时就是本轮的截止）。</summary>
        double Deadline { get; set; }
        double TimerScale { get; }
        /// <summary>`this._infoAdvanceTimer`。</summary>
        object InfoAdvanceTimer { get; set; }
        /// <summary>`this._turnTimer`。</summary>
        object TurnTimer { get; set; }
        /// <summary>`this._turnToken`。</summary>
        int TurnToken { get; set; }
        double Now { get; }
        void SetDeadline(double seconds, Action onExpire);
        void SetDeadline(double seconds);
        object Later(double ms, Action fn);
        void Cancel(object handle);
        void Flush(bool full);
        void MaybeEndInfo();
        void ScheduleBandBot();
        /// <summary>`botPickBand(this, ps)`（bot.js 尚未移植）。</summary>
        string BotPickBand(MatchPlayerState ps);
        void EnterBattleCheck();
        /// <summary>`enterCustomCheck()`（数据带 diyBringLimits 时的选择自编）。</summary>
        void EnterCustomCheck();
        /// <summary>`this.bondChoice?.picked === null`（规程单人局的分组还没选）。</summary>
        bool BondChoicePending => false;
        /// <summary>`pickBondGroup(order[0], 0, setupRevision)`（没人选时保住种子第一组）。</summary>
        void PickDefaultBondGroup() { }
    }

    public static class MatchBandDraft
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>`humansFirst(order)`：开着「AI 队友最后选择」时真人全在前、AI 全在后（两组内部保持原序）。</summary>
        public static List<string> HumansFirst(IMatchBandDraftHost m, List<string> order)
        {
            if (!m.AiPicksLast) return order;
            var humans = order.Where(pid => !m.IsBot(pid)).ToList();
            humans.AddRange(order.Where(m.IsBot));
            return humans;
        }

        /// <summary>轮到谁挑策略。</summary>
        public static string DraftTurn(IMatchBandDraftHost m)
        {
            var d = m.Draft;
            if (d == null) return null;
            return d.idx >= 0 && d.idx < d.order.Count ? d.order[d.idx] : null;
        }

        /// <summary>一轮策略起草的真实毫秒（`BAND_TURN_SECONDS × timerScale`）。</summary>
        public static double BandTurnMs(IMatchBandDraftHost m) => m.Scaled(MatchCommon.BAND_TURN_SECONDS * 1000);

        /// <summary>INFO_CHECK：AI 席位自动确认，单人无时限 / 联机 25 秒守卫，随后试一次提前结束。</summary>
        public static void EnterInfoCheck(IMatchBandDraftFlowHost m)
        {
            m.Phase = Phase.INFO_CHECK;
            foreach (var ps in m.Order)
                if (m.BotControlled(ps.playerId)) ps.infoReady = true;
            m.SetDeadline(m.SoloUntimed ? 0 : m.Gd.Timer("infoCheck"), () => EnterBandDraft(m));
            m.MarkPublic();
            foreach (var ps in m.Order) m.MarkPrivate(ps);
            m.Flush(true);
            MaybeEndInfo(m);
        }

        /// <summary>全员已确认（或 AI / 离席）时立刻排一次进起草（整局重抽投票期间不推进）。</summary>
        public static void MaybeEndInfo(IMatchBandDraftFlowHost m)
        {
            if (m.Phase != Phase.INFO_CHECK || m.SetupVote || m.InfoAdvanceTimer != null) return;
            if (m.Order.All(p => m.IsBot(p.playerId) || p.left || p.infoReady))
            {
                m.SetDeadline(0);
                m.InfoAdvanceTimer = m.Later(0, () =>
                {
                    m.InfoAdvanceTimer = null;
                    if (m.Phase == Phase.INFO_CHECK && !m.SetupVote) EnterBandDraft(m);
                });
            }
        }

        /// <summary>BAND_DRAFT：洗牌（非单人）+「AI 最后」分组，建起草状态并开第一轮。</summary>
        public static void EnterBandDraft(IMatchBandDraftFlowHost m)
        {
            if (m.Phase != Phase.INFO_CHECK) return;
            // 人类确认 / 超时都没选分组：保住种子给的第一组
            if (m.BondChoicePending) m.PickDefaultBondGroup();
            m.Phase = Phase.BAND_DRAFT;
            var order = m.Order.Select(p => p.playerId).ToList();
            if (!m.IsSolo) m.RngDraft.Shuffle(order);
            order = HumansFirst(m, order);
            int skips = m.IsSolo ? 0 : (int)Json.Num(Get(m.Gd.BandDraft, "skipsPerPlayer"), 0);
            bool untimed = m.SoloUntimed;
            var d = new MatchBandDraftState
            {
                order = order, idx = 0, untimed = untimed, turnDeadline = 0,
                focus = new Dictionary<string, string>(StringComparer.Ordinal),
            };
            foreach (var pid in order) d.skipsLeft[pid] = skips;
            m.Draft = d;
            m.SetDeadline(0);
            StartDraftTurn(m);
            m.MarkPublic();
        }

        /// <summary>起草的下一轮：跳过已挑的、排本轮计时（超时按高亮 / 默认落子），AI 席位立刻挑。</summary>
        public static void StartDraftTurn(IMatchBandDraftFlowHost m)
        {
            var d = m.Draft;
            m.Cancel(m.TurnTimer);
            m.TurnTimer = null;
            if (m.Test) m.SetDeadline(0);
            while (d.idx < d.order.Count && d.picks.ContainsKey(d.order[d.idx])) d.idx++;
            if (d.idx >= d.order.Count)
            {
                d.turnDeadline = 0;
                m.Deadline = 0;
                m.Later(0, () => FinishBandDraft(m, false));
                return;
            }
            int token = m.TurnToken + 1;
            m.TurnToken = token;
            if (!d.untimed)
            {
                double ms = BandTurnMs(m);
                d.turnDeadline = m.Now + ms;
                // 步骤倒计时就是本轮倒计时（一处数字）
                m.Deadline = d.turnDeadline;
                Action expire = () =>
                {
                    if (m.Phase != Phase.BAND_DRAFT || token != m.TurnToken) return;
                    string pid = DraftTurn(m);
                    if (pid != null) ApplyBand(m, m.PlayerById(pid), TimeoutBand(m, pid), false);
                };
                if (m.Test)
                {
                    m.SetDeadline(ms / 1000.0 / (m.TimerScale != 0 ? m.TimerScale : 1), expire);
                    d.turnDeadline = m.Deadline;
                }
                else m.TurnTimer = m.Later(ms, expire);
            }
            else
            {
                d.turnDeadline = 0;
                m.Deadline = 0;
            }
            var cur = m.PlayerById(DraftTurn(m));
            if (cur != null && m.BotControlled(cur.playerId)) ScheduleBandBot(m);
            m.MarkPublic();
        }

        /// <summary>AI 席位（或 AI 托管）的回合：立刻挑（队友已选的会重抽，再退到第一条没人拿的）。</summary>
        public static void ScheduleBandBot(IMatchBandDraftFlowHost m)
        {
            int token = m.TurnToken;
            m.Later(0, () =>
            {
                if (m.Phase != Phase.BAND_DRAFT || token != m.TurnToken) return;
                var ps = m.PlayerById(DraftTurn(m));
                if (ps == null || !m.BotControlled(ps.playerId)) return;
                string id = m.BotPickBand(ps);
                for (int k = 0; k < 8 && BandTaken(m, id, ps.playerId); k++) id = m.BotPickBand(ps);
                if (BandTaken(m, id, ps.playerId))
                    id = m.Gd.BandIds().FirstOrDefault(b => !BandTaken(m, b, ps.playerId)) ?? id;
                ApplyBand(m, ps, id, true);
            });
        }

        /// <summary>收尾：没挑的按座位顺序补默认策略，然后进预重构 / 战斗确认。</summary>
        public static void FinishBandDraft(IMatchBandDraftFlowHost m, bool timeout)
        {
            if (m.Phase != Phase.BAND_DRAFT) return;
            m.Cancel(m.TurnTimer);
            m.TurnTimer = null;
            foreach (var ps in m.Order)
            {
                if (!m.Draft.picks.ContainsKey(ps.playerId))
                {
                    // 一位一位按座位顺序补，默认策略才看得见前面刚补的（不会重复）
                    string id = DefaultBand(m, ps.playerId);
                    m.Draft.picks[ps.playerId] = id;
                    ps.bandId = id;
                    // 离席的座位保留离席时的 0 LP（0.4 finishBandDraft）
                    if (ps.alive) ps.lp = m.Gd.StartLp(id);
                }
                m.MarkPrivate(ps);
            }
            // 0.4：数据带选择自编上限 ⇒ 进 CUSTOM_CHECK，否则直接战斗确认
            if (m.Gd.DiyBringLimits != null) m.EnterCustomCheck();
            else m.EnterBattleCheck();
        }

        /// <summary>这条策略是不是已经被同局的另一位（队友）挑走了。</summary>
        public static bool BandTaken(IMatchBandDraftHost m, string bandId, string playerId)
        {
            var d = m.Draft;
            if (d == null) return false;
            foreach (var kv in d.picks)
                if (kv.Key != playerId && kv.Value == bandId) return true;
            return false;
        }

        /// <summary>自动分配给的策略：官方的默认策略（没人拿时），否则按 sortId 第一条没人拿的。</summary>
        public static string DefaultBand(IMatchBandDraftHost m, string playerId)
        {
            string def = Get(m.Gd.BandDraft, "timeoutBandId") as string;
            if (!BandTaken(m, def, playerId)) return def;
            return m.Gd.BandIds().FirstOrDefault(b => !BandTaken(m, b, playerId)) ?? def;
        }

        /// <summary>一轮超时后分配的策略：玩家高亮的那条（合法且没人拿），否则 `defaultBand`。</summary>
        public static string TimeoutBand(IMatchBandDraftHost m, string playerId)
        {
            var d = m.Draft;
            string f = d?.focus != null && d.focus.TryGetValue(playerId, out var fv) ? fv : null;
            if (f != null && m.Gd.BandAllowed(f) && !BandTaken(m, f, playerId)) return f;
            return DefaultBand(m, playerId);
        }

        /// <summary>g.bandFocus { bandId? }：起草屏上高亮的那条策略（缺省 / null 清除）。</summary>
        public static Dictionary<string, object> BandFocus(IMatchBandDraftHost m, MatchPlayerState ps, object bandId)
        {
            if (m.Phase != "BAND_DRAFT" || m.Draft == null) return MatchCommon.Fail("WRONG_PHASE");
            var d = m.Draft;
            if (d.picks.ContainsKey(ps.playerId)) return MatchCommon.Fail("ALREADY");
            d.focus = d.focus ?? new Dictionary<string, string>(StringComparer.Ordinal);
            if (bandId == null)
            {
                d.focus.Remove(ps.playerId);
                return MatchCommon.Ok();
            }
            if (!(bandId is string b) || !m.Gd.BandAllowed(b)) return MatchCommon.Fail("BAD_TARGET");
            d.focus[ps.playerId] = b;
            return MatchCommon.Ok();
        }

        /// <summary>g.bandPick { bandId }：当前这一位挑策略。</summary>
        public static Dictionary<string, object> PickBand(IMatchBandDraftHost m, MatchPlayerState ps, object bandId)
        {
            if (m.Phase != "BAND_DRAFT" || m.Draft == null) return MatchCommon.Fail("WRONG_PHASE");
            if (m.Draft.picks.ContainsKey(ps.playerId)) return MatchCommon.Fail("ALREADY");
            if (DraftTurn(m) != ps.playerId) return MatchCommon.Fail("NOT_YOUR_TURN");
            if (!(bandId is string b) || !m.Gd.BandAllowed(b)) return MatchCommon.Fail("BAD_TARGET");
            if (BandTaken(m, b, ps.playerId)) return MatchCommon.Fail("BAD_TARGET", "队友已选");
            ApplyBand(m, ps, b, false);
            return MatchCommon.Ok();
        }

        /// <summary>g.bandSkip：放弃这一轮（把这一位挪到队尾；开了「AI 队友最后选择」时挪到最后一位真人之后）。</summary>
        public static Dictionary<string, object> SkipBand(IMatchBandDraftHost m, MatchPlayerState ps)
        {
            if (m.Phase != "BAND_DRAFT" || m.Draft == null) return MatchCommon.Fail("WRONG_PHASE");
            var d = m.Draft;
            if (m.IsSolo) return MatchCommon.Fail("WRONG_PHASE", "no skip in solo");
            if (d.picks.ContainsKey(ps.playerId)) return MatchCommon.Fail("ALREADY");
            if (DraftTurn(m) != ps.playerId) return MatchCommon.Fail("NOT_YOUR_TURN");
            if (!(d.skipsLeft.TryGetValue(ps.playerId, out var left) && left > 0))
                return MatchCommon.Fail("ALREADY", "no skip left");
            if (d.order.Count - d.idx <= 1) return MatchCommon.Fail("BAD_TARGET", "nobody to pass to");
            d.skipsLeft[ps.playerId] = left - 1;
            d.order.RemoveAt(d.idx);
            int at = d.order.Count;
            if (m.AiPicksLast)
            {
                for (int j = d.order.Count - 1; j >= d.idx; j--)
                    if (!m.IsBot(d.order[j])) { at = j + 1; break; }
            }
            d.order.Insert(at, ps.playerId);
            m.StartDraftTurn();
            return MatchCommon.Ok();
        }

        /// <summary>把策略落到这一位身上（不合法时给默认策略；`dedupe` 时避开队友已选的）。</summary>
        public static void ApplyBand(IMatchBandDraftHost m, MatchPlayerState ps, string bandId, bool dedupe)
        {
            var d = m.Draft;
            if (d == null || ps == null || d.picks.ContainsKey(ps.playerId)) return;
            string id = m.Gd.BandAllowed(bandId) ? bandId : DefaultBand(m, ps.playerId);
            if (dedupe && BandTaken(m, id, ps.playerId))
                id = m.Gd.BandIds().FirstOrDefault(b => !BandTaken(m, b, ps.playerId)) ?? id;
            d.picks[ps.playerId] = id;
            ps.bandId = id;
            // 策略的开局 LP 只给活着的座位（离席的座位保留它的 0）
            if (ps.alive) ps.lp = m.Gd.StartLp(id);
            m.MarkPrivate(ps);
            m.MarkPublic();
            m.StartDraftTurn();
        }
    }
}
