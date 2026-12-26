// Stronghold.Sim / Match/MatchIntentsHost.cs
//
// 第 647 批：把 `intents.js`（`MatchIntents.Handle`，已对拍的 `_handle`）接到一局上 ——
// `MatchSession : IMatchIntentsHost`，`MatchPlayerState : IMatchIntentPlayer`（见 MatchPlayerState.cs）：
//   * 备战意图（买 / 刷 / 冻 / 升级 / 卖 / 摆 / 装备 / 法术 / 拆 / 领奖 / 准备）转给 PlayerState；
//   * 确认 / 重抽票 / 交互窗口 / 表情 / 观战 / AI 托管 / 暂停 / 整帧重发 / 离席 走各自已接通的宿主；
//   * 策略起草 / 重构 / 选卡 / 开发者面板 / 测试指令 / 战报 / 排练结果仍是桩（各自批次接上）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession
    {
        /// <summary>`EMOTE_COOLDOWN_MS`（shared/constants.js）。</summary>
        public const double EMOTE_COOLDOWN_MS = 1000;

        // ---- IMatchIntentsHost ---------------------------------------------------------------------------------------
        int IMatchIntentsHost.SetupRevision => (int)setupRevision;
        public bool HasSetupVote => setupVote != null;

        public Dictionary<string, object> VoteSetupReroll(IMatchIntentPlayer ps, object voteId, object agree)
            => MatchSetupVote.VoteSetupReroll(this, (IMatchVotePlayer)ps, (int)KitShared.Num(voteId), Truthy(agree));

        public Dictionary<string, object> PickBondGroupChoice(IMatchIntentPlayer ps, object idx, object revision)
            => PickBondGroup((MatchPlayerState)ps, (int)KitShared.Num(idx), (int)KitShared.Num(revision));

        public Dictionary<string, object> PickBand(IMatchIntentPlayer ps, object bandId)
            => MatchBandDraft.PickBand(this, (MatchPlayerState)ps, bandId);
        public Dictionary<string, object> ConfirmDiyBring(IMatchIntentPlayer ps, List<object> slots)
            => ConfirmDiyBring((MatchPlayerState)ps, slots);
        public Dictionary<string, object> SkipBand(IMatchIntentPlayer ps)
            => MatchBandDraft.SkipBand(this, (MatchPlayerState)ps);
        public Dictionary<string, object> BandFocus(IMatchIntentPlayer ps, object bandId)
            => MatchBandDraft.BandFocus(this, (MatchPlayerState)ps, bandId);
        public Dictionary<string, object> PickPersonalChoice(IMatchIntentPlayer ps, object idx, object choiceId)
            => MatchSpDraft.PickPersonalChoice(this, (MatchPlayerState)ps, idx, choiceId as string);
        public Dictionary<string, object> PickCard(IMatchIntentPlayer ps, object idx)
            => MatchSpDraft.PickCard(this, (MatchPlayerState)ps, idx);

        public Dictionary<string, object> RequestOffer(IMatchIntentPlayer ps, object offerId, object idx,
            Dictionary<string, object> msg)
            => RequestOffer((MatchPlayerState)ps, offerId as string, IdxOf(idx), msg);
        public Dictionary<string, object> RequestOfferRefresh(IMatchIntentPlayer ps, object offerId, object idx,
            Dictionary<string, object> msg)
            => RequestOfferRefresh((MatchPlayerState)ps, offerId as string, IdxOf(idx), msg);

        static int? IdxOf(object v)
            => MatchBoard.IsInteger(MatchBoard.JsNumber(v)) ? (int)MatchBoard.JsNumber(v) : (int?)null;

        /// <summary>`emote(ps, id)`：目录校验、1 秒冷却、广播，再让 AI 队友回应。</summary>
        public Dictionary<string, object> Emote(IMatchIntentPlayer psI, object idObj)
        {
            string id = idObj as string;
            if (!ProtocolC2S.EMOTES.Contains(id)) return MatchCommon.Fail("BAD_MSG", "unknown emote");
            var ps = (MatchPlayerState)psI;
            double now = sched.Now();
            if (now - ps.lastEmoteAt < EMOTE_COOLDOWN_MS) return MatchCommon.Fail("RATE");
            ps.lastEmoteAt = now;
            MatchMessaging.Broadcast(this, KitShared.M("t", "m.emote", "playerId", ps.playerId, "id", id));
            MatchBotEmotes.OnHumanEmote(this, ps.playerId, id);
            return MatchCommon.Ok();
        }

        Dictionary<string, object> IMatchIntentsHost.Watch(IMatchIntentPlayer ps, object fieldId, object playerId)
            => Watch.Watch((MatchPlayerState)ps, fieldId as string, playerId as string);

        Dictionary<string, object> IMatchIntentsHost.Peek(IMatchIntentPlayer ps, bool open)
            => PeekPeek((MatchPlayerState)ps, open);

        /// <summary>`setAutoplay(ps, on)`：AI 托管。新托管的座位立刻让机器人接手当前阶段。</summary>
        public Dictionary<string, object> SetAutoplay(IMatchIntentPlayer psI, bool on)
        {
            var ps = (MatchPlayerState)psI;
            if (ps.autoplay == on) return MatchCommon.Ok();
            ps.autoplay = on;
            MatchMessaging.MarkPublic(msg);
            if (on) KickBot(ps);
            return MatchCommon.Ok();
        }

        /// <summary>`kickBot(ps)`：让机器人接手这个座位当前阶段该做的事。</summary>
        void KickBot(MatchPlayerState ps)
        {
            if (!ps.BotControlled || ended) return;
            offersMgr.OffersChanged();
            if (phase == "INFO_CHECK" && !ps.infoReady)
            {
                ps.infoReady = true;
                MatchMessaging.MarkPublic(msg);
                MaybeEndInfo();
            }
            else if (phase == "BAND_DRAFT" && DraftTurn() == ps.playerId)
                ScheduleBandBot();
            // 选择自编：转成 AI 托管 / AI 接管的座位立刻确认（与进入该步时一样）
            else if (phase == "CUSTOM_CHECK" && ps.diyBring == null)
            {
                ApplyDiyBring(ps, DiyChoice(ps));
                MatchMessaging.MarkPublic(msg);
                MaybeEndCustom();
            }
            else if (phase == "SP_DRAFT" && SpTurn() == ps.playerId)
                ScheduleSpBot();
            else if (phase == "PREP" && ps.alive && !ps.ready)
                ((IMatchPrepHost)this).ScheduleBotPrep(ps, 0);
        }

        public Dictionary<string, object> SetPause(IMatchIntentPlayer ps, bool on) => SetPause((object)ps, on);

        public Dictionary<string, object> UnitStats(IMatchIntentPlayer ps, object seq)
            => UnitStats((MatchPlayerState)ps, seq);

        public void OnLeave(string playerId) => Platform.OnLeave(playerId);

        public Dictionary<string, object> ApplyTestCommand(IMatchIntentPlayer ps, Dictionary<string, object> msg)
            => MatchTestCommands.ApplyTestCommand(this, new MatchTestPlayerRef(this, (MatchPlayerState)ps), msg);

        public Dictionary<string, object> OnProgress(IMatchIntentPlayer ps, Dictionary<string, object> msg)
            => MatchReports.OnProgress(this, (MatchPlayerState)ps, msg);
        public Dictionary<string, object> OnResult(IMatchIntentPlayer ps, Dictionary<string, object> msg)
            => MatchReports.OnResult(this, (MatchPlayerState)ps, msg);
        public void OnRehearsalResult(IMatchIntentPlayer ps, Dictionary<string, object> msg)
            => OnRehearsalResult((MatchPlayerState)ps, msg);
    }
}
