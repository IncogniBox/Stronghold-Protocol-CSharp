// Stronghold.Sim / Match/MatchCustomCheck.cs
//
// 逐行移植自上游 0.4 server/match/match/phases.js 的**选择自编（CUSTOM_CHECK）**：
//   * `_diyOff()` / `_diyBannedSlots(ps)` / `_diyChoice(ps)` / `_applyDiyBring(ps, slots)`；
//   * `enterCustomCheck()` / `confirmDiyBring(ps, slots)` / `maybeEndCustom()` / `finishCustomCheck(timeout)`。
// 只有数据带 `diyBringLimits`（`timers.enterSteps` 有 CUSTOM_CHECK 且 config 有上限表）的赛季才进入这一步。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        /// <summary>`this._diyAdvanceTimer`（全员确认后的 0ms 收尾）。</summary>
        object _diyAdvanceTimer;

        /// <summary>`_diyOff()`：本局抽出的禁用盟约 ∪ 模式的静态禁用。</summary>
        public HashSet<string> DiyOff()
            => new HashSet<string>((disabledBonds ?? new List<string>())
                .Concat(staticInactiveBonds ?? new List<string>()), StringComparer.Ordinal);

        /// <summary>`_diyBannedSlots(ps)`：这位棋手名单里被盟约判定排除的槽位（选择自编里画灰的那些）。</summary>
        public List<string> DiyBannedSlots(MatchPlayerState ps)
        {
            var off = DiyOff();
            var banned = new List<string>();
            if (ps == null) return banned;
            foreach (var slotId in ps.diy.Keys)
            {
                var rec = ps._diyRecords.Get(slotId);
                if (rec != null && Gd.BondsExclude(rec, off)) banned.Add(slotId);
            }
            return banned;
        }

        /// <summary>
        /// `_diyChoice(ps)`：没有选择时这个座位带什么 —— 机器人按盟约覆盖度排序挑，其他按数据顺序带到上限。
        /// 机器人的空名单先合成。
        /// </summary>
        public List<string> DiyChoice(MatchPlayerState ps)
        {
            var limits = Gd.DiyBringLimits;
            var off = DiyOff();
            if (ps.isBot && ps.diy.Count == 0) ps.SynthesizeBotRoster(off, limits);
            var data = MatchPlayerState.DiyDataOf(Gd);
            double? TierOf(string id) => Diy.DiySlot(id, data)?.tier;
            var orderIds = Diy.DiySlotIds(data);
            var banned = new HashSet<string>(DiyBannedSlots(ps), StringComparer.Ordinal);
            if (ps.isBot)
            {
                return DiyBring.BotPick(orderIds, ps.diy, banned, limits, TierOf, id =>
                {
                    var rec = ps._diyRecords.Get(id);
                    var bonds = KitShared.Get(rec, "bonds") as List<object> ?? new List<object>();
                    int count = bonds.Count(b => b is string s && !off.Contains(s));
                    string charId = KitShared.Get(ps.diy.TryGetValue(id, out var pick) ? pick : null, "charId") as string ?? "";
                    return (count, charId);
                });
            }
            return DiyBring.Default(orderIds, ps.diy, banned, limits, TierOf);
        }

        /// <summary>`_applyDiyBring(ps, slots)`：固定确认的槽位并重建这位棋手的自选库存。</summary>
        public void ApplyDiyBring(MatchPlayerState ps, List<string> slots)
        {
            if (ps == null || ps.diyBring != null) return;
            ps.diyBring = new List<string>(slots ?? new List<string>());
            var (stock, banned) = ps.BuildDiyStock(DiyOff());
            ps.diyStock = stock;
            ps.diyBanned = banned;
            MarkPrivate(ps);
        }

        /// <summary>
        /// 选择自编。机器人（含 AI 托管）立刻确认。
        /// 单人 / 唯一真人不计时，其余用 enter step 的秒数（规程 30）。
        /// </summary>
        public void EnterCustomCheck()
        {
            if (Gd.DiyBringLimits == null) { EnterBattleCheck(); return; }
            phase = "CUSTOM_CHECK";
            foreach (var ps in order)
                if (ps.BotControlled) ApplyDiyBring(ps, DiyChoice(ps));
            SetDeadline(SoloUntimed ? 0 : Gd.CustomCheckSeconds(), () => FinishCustomCheck(true));
            MarkPublic();
            foreach (var ps in order) MarkPrivate(ps);
            Flush(true);
            MaybeEndCustom();
            audit?.CheckEnterCustomCheck();
        }

        /// <summary>
        /// `g.diyBring { slots }`：确认本局带入的槽位。任何一个非法槽都会拒绝整张清单。
        /// 空表 = 禁用自选。
        /// </summary>
        public Dictionary<string, object> ConfirmDiyBring(MatchPlayerState ps, List<object> slots)
        {
            if (phase != "CUSTOM_CHECK" || Gd.DiyBringLimits == null)
                return MatchCommon.Fail("WRONG_PHASE");
            if (ps == null || ps.left || ps.spectator || !players.ContainsKey(ps.playerId))
                return MatchCommon.Fail("NOT_IN_ROOM");
            if (ps.diyBring != null) return MatchCommon.Fail("ALREADY");
            var data = MatchPlayerState.DiyDataOf(Gd);
            var res = DiyBring.Check(slots, ps.diy,
                new HashSet<string>(DiyBannedSlots(ps), StringComparer.Ordinal),
                Gd.DiyBringLimits, id => Diy.DiySlot(id, data)?.tier);
            if (!res.ok)
                return MatchCommon.Fail(res.error == "BAD_MSG" ? "BAD_MSG" : "BAD_TARGET", res.detail);
            ApplyDiyBring(ps, res.slots);
            MarkPublic();
            MaybeEndCustom();
            return MatchCommon.Ok();
        }

        /// <summary>全员确认（或离席）⇒ 取消时限并排一次 0ms 的收尾。</summary>
        public void MaybeEndCustom()
        {
            if (phase != "CUSTOM_CHECK" || _diyAdvanceTimer != null) return;
            if (!order.All(p => p.diyBring != null || p.left)) return;
            SetDeadline(0, null);
            _diyAdvanceTimer = Later(0, () =>
            {
                _diyAdvanceTimer = null;
                if (phase == "CUSTOM_CHECK") FinishCustomCheck(false);
            });
        }

        /// <summary>选择自编结束：没确认的按默认带入，然后进战斗确认。</summary>
        public void FinishCustomCheck(bool timeout)
        {
            if (phase != "CUSTOM_CHECK") return;
            Cancel(_diyAdvanceTimer);
            _diyAdvanceTimer = null;
            foreach (var ps in order)
                if (ps.diyBring == null) ApplyDiyBring(ps, DiyChoice(ps));
            EnterBattleCheck();
        }
    }
}
