// Stronghold.Sim / Match/MatchIntents.cs
//
// 逐行移植自原工程 server/match/match/intents.js 的 **g.* / b.* 意图路由**（`_handle`）：
// 备战 / 抽卡 / 观战 / 暂停 / 战报各自转给对应的模块，这里只负责阶段门禁、参数形状与错误码。
// 被转去的模块（PlayerState 的 prep 方法、MatchChoices、MatchOffers、MatchWatch、MatchPause
// 等）通过宿主 / 棋手接口承接。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>意图路由要转给的一名棋手（JS 的 `ps` 上的 prep 方法）。</summary>
    public interface IMatchIntentPlayer
    {
        string PlayerId { get; }
        bool Alive { get; }
        bool InfoReady { get; set; }
        Dictionary<string, object> Buy(object slot);
        Dictionary<string, object> UseCommand(object effectId, object target);
        Dictionary<string, object> PickCommand(object choiceId, object idx);
        Dictionary<string, object> Refresh();
        Dictionary<string, object> Freeze();
        Dictionary<string, object> LevelUp();
        Dictionary<string, object> Sell(object uid);
        Dictionary<string, object> Move(object uid, object to, object dir);
        Dictionary<string, object> Equip(object itemUid, object targetUid, object replaceUid);
        Dictionary<string, object> UseArt(object itemUid, object row, object col, object dir);
        Dictionary<string, object> Destroy(object uid);
        Dictionary<string, object> Unequip(object itemUid);
        Dictionary<string, object> PickReward(object idx);
        Dictionary<string, object> SetReady(bool ready);
    }

    /// <summary>意图路由要转去的一局（JS 的 `m`）。</summary>
    public interface IMatchIntentsHost
    {
        string Phase { get; }
        bool HasSetupVote { get; }
        int SetupRevision { get; }
        void MarkPublic();
        void MaybeEndInfo();
        Dictionary<string, object> VoteSetupReroll(IMatchIntentPlayer ps, object voteId, object agree);
        /// <summary>`g.bondGroup { idx, setupRevision }`（规程单人局的盟约分组）。</summary>
        Dictionary<string, object> PickBondGroupChoice(IMatchIntentPlayer ps, object idx, object revision);
        Dictionary<string, object> PickBand(IMatchIntentPlayer ps, object bandId);
        Dictionary<string, object> ConfirmDiyBring(IMatchIntentPlayer ps, List<object> slots);
        Dictionary<string, object> SkipBand(IMatchIntentPlayer ps);
        Dictionary<string, object> BandFocus(IMatchIntentPlayer ps, object bandId);
        Dictionary<string, object> PickPersonalChoice(IMatchIntentPlayer ps, object idx, object choiceId);
        Dictionary<string, object> PickCard(IMatchIntentPlayer ps, object idx);
        Dictionary<string, object> RequestOffer(IMatchIntentPlayer ps, object offerId, object idx, Dictionary<string, object> msg);
        Dictionary<string, object> RequestOfferRefresh(IMatchIntentPlayer ps, object offerId, object idx, Dictionary<string, object> msg);
        Dictionary<string, object> Emote(IMatchIntentPlayer ps, object id);
        Dictionary<string, object> Watch(IMatchIntentPlayer ps, object fieldId, object playerId);
        /// <summary>`g.peek { open }`（同盟盟约速查浮窗的名册通道）。</summary>
        Dictionary<string, object> Peek(IMatchIntentPlayer ps, bool open) => MatchCommon.Ok();
        Dictionary<string, object> SetAutoplay(IMatchIntentPlayer ps, bool on);
        Dictionary<string, object> SetPause(IMatchIntentPlayer ps, bool on);
        Dictionary<string, object> UnitStats(IMatchIntentPlayer ps, object seq);
        void OnLeave(string playerId);
        Dictionary<string, object> ApplyTestCommand(IMatchIntentPlayer ps, Dictionary<string, object> msg);
        Dictionary<string, object> OnProgress(IMatchIntentPlayer ps, Dictionary<string, object> msg);
        Dictionary<string, object> OnResult(IMatchIntentPlayer ps, Dictionary<string, object> msg);
        void OnRehearsalResult(IMatchIntentPlayer ps, Dictionary<string, object> msg);
    }

    public static class MatchIntents
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>一条已验证的意图：按 `t` 分派（未知类型 ⇒ BAD_MSG）。</summary>
        public static Dictionary<string, object> Handle(IMatchIntentsHost m, IMatchIntentPlayer ps, Dictionary<string, object> msg)
        {
            string t = Get(msg, "t") as string;
            if (t == null) return MatchCommon.Fail("BAD_MSG");
            switch (t)
            {
                case "g.infoReady":
                    if (m.Phase != "INFO_CHECK") return MatchCommon.Fail("WRONG_PHASE");
                    if (m.HasSetupVote) return MatchCommon.Fail("WRONG_PHASE", "setup reroll vote in progress");
                    if (Json.Num(Get(msg, "setupRevision"), 0) != m.SetupRevision)
                        return MatchCommon.Fail("BAD_TARGET", "setup changed; confirm the current revision");
                    if (!ps.InfoReady) { ps.InfoReady = true; m.MarkPublic(); m.MaybeEndInfo(); }
                    return MatchCommon.Ok();
                case "g.rerollVote":
                    return m.VoteSetupReroll(ps, Get(msg, "voteId"), Get(msg, "agree"));
                case "g.bondGroup":
                    return m.PickBondGroupChoice(ps, Get(msg, "idx"), Get(msg, "setupRevision"));
                case "g.band":
                    return m.PickBand(ps, Get(msg, "bandId"));
                case "g.diyBring":
                    return m.ConfirmDiyBring(ps, Get(msg, "slots") as List<object>);
                case "g.bandSkip":
                    return m.SkipBand(ps);
                case "g.bandFocus":
                    return m.BandFocus(ps, msg.ContainsKey("bandId") ? Get(msg, "bandId") : null);
                case "g.buy":
                    return ps.Buy(Get(msg, "slot"));
                case "g.command":
                    return ps.UseCommand(Get(msg, "effectId"), Get(msg, "target"));
                case "g.commandChoice":
                    return ps.PickCommand(Get(msg, "choiceId"), Get(msg, "idx"));
                case "g.refresh":
                    return ps.Refresh();
                case "g.freeze":
                    return ps.Freeze();
                case "g.levelUp":
                    return ps.LevelUp();
                case "g.sell":
                    return ps.Sell(Get(msg, "uid"));
                case "g.move":
                    return ps.Move(Get(msg, "uid"), Get(msg, "to"), Get(msg, "dir"));
                case "g.equip":
                    return ps.Equip(Get(msg, "itemUid"), Get(msg, "targetUid"),
                        msg.ContainsKey("replaceUid") ? Get(msg, "replaceUid") : null);
                case "g.art":
                    return ps.UseArt(Get(msg, "itemUid"), Get(msg, "row"), Get(msg, "col"), Get(msg, "dir"));
                case "g.destroy":
                    return ps.Destroy(Get(msg, "uid"));
                case "g.unequip":
                    return ps.Unequip(Get(msg, "itemUid"));
                case "g.reward":
                    return ps.PickReward(Get(msg, "idx"));
                case "g.choice":
                    return msg.ContainsKey("choiceId")
                        ? m.PickPersonalChoice(ps, Get(msg, "idx"), Get(msg, "choiceId"))
                        : m.PickCard(ps, Get(msg, "idx"));
                case "g.offer":
                    return m.RequestOffer(ps, Get(msg, "offerId"), Get(msg, "idx"), msg);
                case "g.offerRefresh":
                    return m.RequestOfferRefresh(ps, Get(msg, "offerId"), Get(msg, "idx"), msg);
                case "g.ready":
                    return ps.SetReady(Truthy(Get(msg, "ready")));
                case "g.emote":
                    return m.Emote(ps, Get(msg, "id"));
                case "g.watch":
                    return m.Watch(ps, Get(msg, "fieldId"),
                        msg.ContainsKey("playerId") ? Get(msg, "playerId") : null);
                case "g.peek":
                    return m.Peek(ps, Truthy(Get(msg, "open")));
                case "g.autoplay":
                    return m.SetAutoplay(ps, Truthy(Get(msg, "on")));
                case "g.pause":
                    return m.SetPause(ps, Truthy(Get(msg, "on")));
                case "g.unitStats":
                    return m.UnitStats(ps, msg.ContainsKey("seq") ? Get(msg, "seq") : null);
                case "g.leave":
                    m.OnLeave(ps.PlayerId);
                    return MatchCommon.Ok();
                case "g.test":
                    return m.ApplyTestCommand(ps, msg);
                case "b.progress":
                    return m.OnProgress(ps, msg);
                case "b.result":
                    return m.OnResult(ps, msg);
                case "b.rehearsalResult":
                    m.OnRehearsalResult(ps, msg);
                    return MatchCommon.Ok();
                default:
                    return MatchCommon.Fail("BAD_MSG");
            }
        }
    }
}
