// Stronghold.Sim.Parity / MatchIntentsParity.cs
//
// server/match/match/intents.js 的意图路由（_handle）对拍：转发表 / 阶段门禁 / 参数缺省 / 错误码透传。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeIntentPlayer : IMatchIntentPlayer
    {
        public List<object> log;
        public string PlayerId { get; set; }
        public bool Alive { get; set; }
        public bool InfoReady { get; set; }
        static Dictionary<string, object> Ok() => MatchCommon.Ok();
        void L(string name, params object[] args)
        {
            var row = new List<object> { "ps." + name };
            row.AddRange(args);
            log.Add(row);
        }
        public Dictionary<string, object> Buy(object slot) { L("buy", slot); return Ok(); }
        public Dictionary<string, object> UseCommand(object effectId, object target) { L("useCommand", effectId, target); return Ok(); }
        public Dictionary<string, object> PickCommand(object choiceId, object idx) { L("pickCommand", choiceId, idx); return Ok(); }
        public Dictionary<string, object> Refresh() { L("refresh"); return Ok(); }
        public Dictionary<string, object> Freeze() { L("freeze"); return Ok(); }
        public Dictionary<string, object> LevelUp() { L("levelUp"); return Ok(); }
        public Dictionary<string, object> Sell(object uid) { L("sell", uid); return Ok(); }
        public Dictionary<string, object> Move(object uid, object to, object dir) { L("move", uid, to, dir); return Ok(); }
        public Dictionary<string, object> Equip(object itemUid, object targetUid, object replaceUid) { L("equip", itemUid, targetUid, replaceUid); return Ok(); }
        public Dictionary<string, object> UseArt(object itemUid, object row, object col, object dir) { L("useArt", itemUid, row, col, dir); return Ok(); }
        public Dictionary<string, object> Destroy(object uid) { L("destroy", uid); return Ok(); }
        public Dictionary<string, object> Unequip(object itemUid) { L("unequip", itemUid); return Ok(); }
        public Dictionary<string, object> PickReward(object idx) { L("pickReward", idx); return Ok(); }
        public Dictionary<string, object> SetReady(bool ready) { L("setReady", ready); return Ok(); }
    }

    sealed class FakeIntentsHost : IMatchIntentsHost
    {
        public List<object> log;
        public string failOn;
        public string failCode = "BAD_TARGET";
        public string Phase { get; set; }
        public bool HasSetupVote { get; set; }
        public int SetupRevision { get; set; }
        void L(string name, IMatchIntentPlayer ps, params object[] args)
        {
            var row = new List<object> { name, ps.PlayerId };
            row.AddRange(args);
            log.Add(row);
        }
        Dictionary<string, object> R(string name, IMatchIntentPlayer ps, params object[] args)
        {
            L(name, ps, args);
            return failOn == name ? MatchCommon.Fail(failCode) : MatchCommon.Ok();
        }
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void MaybeEndInfo() => log.Add(new List<object> { "maybeEndInfo" });
        public Dictionary<string, object> VoteSetupReroll(IMatchIntentPlayer ps, object voteId, object agree) => R("voteSetupReroll", ps, voteId, agree);
        public Dictionary<string, object> PickBondGroupChoice(IMatchIntentPlayer ps, object idx, object revision) => R("pickBondGroup", ps, idx, revision);
        public Dictionary<string, object> PickBand(IMatchIntentPlayer ps, object bandId) => R("pickBand", ps, bandId);
        public Dictionary<string, object> ConfirmDiyBring(IMatchIntentPlayer ps, List<object> slots) => R("confirmDiyBring", ps, slots);
        public Dictionary<string, object> SkipBand(IMatchIntentPlayer ps) => R("skipBand", ps);
        public Dictionary<string, object> BandFocus(IMatchIntentPlayer ps, object bandId) => R("bandFocus", ps, bandId);
        public Dictionary<string, object> PickPersonalChoice(IMatchIntentPlayer ps, object idx, object choiceId) => R("pickPersonalChoice", ps, idx, choiceId);
        public Dictionary<string, object> PickCard(IMatchIntentPlayer ps, object idx) => R("pickCard", ps, idx);
        public Dictionary<string, object> RequestOffer(IMatchIntentPlayer ps, object offerId, object idx, Dictionary<string, object> msg) => R("requestOffer", ps, offerId, idx, msg);
        public Dictionary<string, object> RequestOfferRefresh(IMatchIntentPlayer ps, object offerId, object idx, Dictionary<string, object> msg) => R("requestOfferRefresh", ps, offerId, idx, msg);
        public Dictionary<string, object> Emote(IMatchIntentPlayer ps, object id) => R("emote", ps, id);
        public Dictionary<string, object> Watch(IMatchIntentPlayer ps, object fieldId, object playerId) => R("watch", ps, fieldId, playerId);
        public Dictionary<string, object> SetAutoplay(IMatchIntentPlayer ps, bool on) => R("setAutoplay", ps, on);
        public Dictionary<string, object> SetPause(IMatchIntentPlayer ps, bool on) => R("setPause", ps, on);
        public Dictionary<string, object> UnitStats(IMatchIntentPlayer ps, object seq) => R("unitStats", ps, seq);
        public void OnLeave(string playerId) => log.Add(new List<object> { "onLeave", playerId });
        public Dictionary<string, object> ApplyTestCommand(IMatchIntentPlayer ps, Dictionary<string, object> msg) => R("applyTestCommand", ps, msg);
        public Dictionary<string, object> OnProgress(IMatchIntentPlayer ps, Dictionary<string, object> msg) => R("_onProgress", ps, msg);
        public Dictionary<string, object> OnResult(IMatchIntentPlayer ps, Dictionary<string, object> msg) => R("_onResult", ps, msg);
        public void OnRehearsalResult(IMatchIntentPlayer ps, Dictionary<string, object> msg) => L("_onRehearsalResult", ps, msg);
    }

    static void CompareMatchIntents(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var c in cases)
        {
            var log = new List<object>();
            var ps = new FakeIntentPlayer
            {
                log = log,
                PlayerId = "p0",
                Alive = c["alive"] is bool a && a,
                InfoReady = c["infoReady"] is bool ir && ir,
            };
            var host = new FakeIntentsHost
            {
                log = log,
                Phase = c["phase"] as string,
                HasSetupVote = c["setupVote"] is bool sv && sv,
                SetupRevision = (int)Json.Num(c["setupRevision"]),
                failOn = c["failOn"] as string,
                failCode = c["failCode"] as string ?? "BAD_TARGET",
            };

            var results = new List<object>();
            foreach (var msg in ((List<object>)c["msgs"]))
            {
                var payload = msg as Dictionary<string, object>;
                var res = MatchIntents.Handle(host, ps, payload);
                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["msg"] = msg,
                    ["res"] = res,
                    ["infoReady"] = ps.InfoReady,
                });
            }
            got["case." + (c["name"] as string)] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = log,
                ["results"] = results,
                ["infoReady"] = ps.InfoReady,
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchintents." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchintents." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchintents 对拍 " + n + " 项");
    }
}
