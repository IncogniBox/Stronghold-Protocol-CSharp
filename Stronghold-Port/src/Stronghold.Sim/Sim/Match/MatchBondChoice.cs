// Stronghold.Sim / Match/MatchBondChoice.cs
//
// 逐行移植自上游 0.4 `server/match/match/phases.js` 的**规程盟约分组**（INFO_CHECK）与 `infra.js` 的两个判据：
//   * `pickBotBondGroup` / `pickBondGroup` / `enterBandDraft` 的「没人选就保住第一组」；
//   * `chessExcluded`（获得路径共用本局盟约禁用）与 `bondPlayable`（规程下被抽灰的核心盟约不可用）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        /// <summary>`this.bondChoice` 是否仍开放：没选，或仍在 INFO_CHECK（简报期间可反复切换）。</summary>
        public bool BondChoiceOpen => bondChoice != null && (bondChoice.picked == null || phase == "INFO_CHECK");

        /// <summary>`this.bondChoice?.picked === null`：规程分组选择待确认。</summary>
        public bool BondChoicePending => bondChoice != null && bondChoice.picked == null;

        /// <summary>`this._bondPreset`：简报打开时的默认第一组只是临时的，玩家一选即失效。</summary>
        public bool _bondPreset;

        /// <summary>`this.bondChoice`（`IMatchPublicViewHost` 的读面）。</summary>
        public BondChoice BondChoice => bondChoice;

        /// <summary>`chessExcluded(rec)`：规程下所有获得路径共用本局的盟约禁用。</summary>
        public bool ChessExcluded(Dictionary<string, object> rec)
            => boot.gd.RegulationBondDraw && boot.gd.BondsExclude(rec,
                new HashSet<string>((disabledBonds ?? new List<string>())
                    .Concat(staticInactiveBonds ?? new List<string>()), StringComparer.Ordinal));

        /// <summary>`bondPlayable(bondId)`：盟约还活着，且（规程）不是被抽灰的核心盟约。</summary>
        public bool BondPlayable(string bondId)
            => BondLive(bondId) && !(boot.gd.RegulationBondDraw
                && Truthy(KitShared.Get(boot.gd.Bond(bondId), "isCore"))
                && (disabledBonds ?? new List<string>()).Contains(bondId));

        /// <summary>`pickBotBondGroup(ps)`：机器人立刻选组。接管时若只是简报默认（_bondPreset），先清空再按计划选。</summary>
        public void PickBotBondGroup(MatchPlayerState ps)
        {
            var choice = bondChoice;
            if (choice == null || phase != "INFO_CHECK" || setupVote != null) return;
            if (choice.picked != null && !_bondPreset) return;
            if (choice.picked != null) ApplyBondGroup(null);
            PickBondGroup(ps, BotPickBondGroup(ps), (int)setupRevision);
        }

        /// <summary>`preselectBondGroup()`：简报打开时点亮第一组（机器人先前自己的选择保留）。</summary>
        public void PreselectBondGroup()
        {
            if (phase == "INFO_CHECK" && setupVote == null && bondChoice != null && bondChoice.picked == null)
            {
                ApplyBondGroup(0);
                _bondPreset = true;
            }
        }

        /// <summary>`botPickBondGroup(this, ps)`：计划的主盟约优先，其次策略的核心盟约，再其次上回合的 focus；没有就第 0 组。</summary>
        int BotPickBondGroup(MatchPlayerState ps)
        {
            if (ps == null) return 0;
            string main = AiPlan.PlanMainFor(Round, ps, Gd, BondPlayable)
                ?? Gd.BandBondIds(ps.bandId).FirstOrDefault(id => Truthy(KitShared.Get(Gd.Bond(id), "isCore")))
                ?? ps.BotFocusId;
            int idx = bondChoice?.groups.FindIndex(g => g.Contains(main)) ?? -1;
            return idx < 0 ? 0 : idx;
        }

        /// <summary>
        /// `g.bondGroup { idx, setupRevision }`：规程单人局在信息确认里选一组核心盟约。
        /// 选中的一组保持激活，另一组并入本局禁用；池子 / 禁用的干员 / 每位棋手的自选库存一起重建。
        /// </summary>
        public Dictionary<string, object> PickBondGroup(MatchPlayerState ps, int idx, int revision)
        {
            if (phase != "INFO_CHECK" || setupVote != null || bondChoice == null)
                return MatchCommon.Fail("WRONG_PHASE");
            if (ps == null || ps.left || !players.ContainsKey(ps.playerId)) return MatchCommon.Fail("NOT_IN_ROOM");
            if (revision != (int)setupRevision || idx < 0 || idx > 1) return MatchCommon.Fail("BAD_TARGET");
            // 已确认（准备就绪）且已有分组：简报的选择锁定
            if (ps.infoReady && bondChoice.picked != null) return MatchCommon.Fail("WRONG_PHASE");
            ApplyBondGroup(idx);
            _bondPreset = false;
            return MatchCommon.Ok();
        }

        /// <summary>
        /// `applyBondGroup(idx)`：让第 idx 组成为激活组。换组时上一组的盟约回到禁用集（并从禁用集里剔除），
        /// 被 ban 的干员、池子、每位棋手的自选库存都按这一组重建。`null` = 回到两组都开放（仅 pickBotBondGroup 用）。
        /// </summary>
        public void ApplyBondGroup(int? idx)
        {
            var choice = bondChoice;
            if (choice == null || choice.picked == idx) return;
            var left = choice.picked == null ? new List<string>() : choice.groups[1 - choice.picked.Value];
            var baseList = (disabledBonds ?? new List<string>()).Where(b => !left.Contains(b));
            var drawn = baseList
                .Concat(idx == null ? new List<string>() : choice.groups[1 - idx.Value])
                .OrderBy(x => x, StringComparer.Ordinal).ToList();
            var banned = MatchPool.BannedChessForBonds(Gd, drawn, staticInactiveBonds ?? new List<string>());
            var nextPool = new MatchPool.SharedPool(Gd, banned);
            var off = new HashSet<string>(drawn, StringComparer.Ordinal);
            foreach (var b in staticInactiveBonds ?? new List<string>()) off.Add(b);
            var stocks = order.Select(p => p.BuildDiyStock(off)).ToList();
            disabledBonds = drawn;
            bannedChess = banned;
            pool = nextPool;
            choice.picked = idx;
            for (int i = 0; i < order.Count; i++)
            {
                order[i].diyStock = stocks[i].stock;
                order[i].diyBanned = stocks[i].banned;
                MarkPrivate(order[i]);
            }
            MarkPublic();
        }

        /// <summary>`enterBandDraft` 的兜底：哪里都没定下分组时保住第一组。</summary>
        public void PickDefaultBondGroup()
        {
            if (bondChoice != null && bondChoice.picked == null) ApplyBondGroup(0);
        }

        /// <summary>
        /// 「全量模拟」：只关闭简报的分组选择，不套用任何一组的禁用 —— 两组核心盟约都保留在池子里，
        /// 这样测试任意 mod 的盟约 / 干员时不会被随机分到另一组而买不到。
        /// </summary>
        public void OpenAllBondGroupsForDev()
        {
            if (bondChoice == null || bondChoice.picked != null) return;
            bondChoice.picked = 0;
            MarkPublic();
        }
    }
}
