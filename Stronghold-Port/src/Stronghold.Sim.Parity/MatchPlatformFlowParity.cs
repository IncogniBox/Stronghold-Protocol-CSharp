// Stronghold.Sim.Parity / MatchPlatformFlowParity.cs
//
// server/match/match/platform.js 的平台入口对拍：start / handle / setLoadout / setSupport / setSkins /
// 断线·重连·整帧重发 / _resync。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakePlatformPlayer : IMatchPlatformPlayer
    {
        public List<object> log;
        public Dictionary<string, object> loadouts = new Dictionary<string, object>(StringComparer.Ordinal);
        public string PlayerId { get; set; }
        public string Name { get; set; }
        public bool IsBot { get; set; }
        public bool Left { get; set; }
        public bool Connected { get; set; }
        public bool Ready { get; set; }
        public bool Spectator { get; set; }
        public bool Autoplay { get; set; }
        public bool Alive { get; set; }
        public double Lp { get; set; }
        public string BandId { get; set; }
        public object Eliminated = false;
        public void Eliminate(int passedRound)
        {
            Eliminated = (double)passedRound;
            Alive = false;
            log.Add(new List<object> { "ps.eliminate", PlayerId, (double)passedRound });
        }
        public IMatchPlatformData Data => fakeData;
        public FakePlatformData fakeData = new FakePlatformData();
        public void ResetLastPriv() => lastPriv = null;
        public string lastPriv = "undef";
        public bool failLoadout, failSupport, failSkins;
        public List<string> owners = new List<string>();
        public Dictionary<string, object> loadoutAfter;
        public bool SetLoadout(Dictionary<string, object> loadout, object ops, bool merge)
        {
            var row = new List<object> { "ps.setLoadout", PlayerId, loadout, ops ?? "undef", merge };
            log.Add(row);
            if (failLoadout) return false;
            if (loadoutAfter != null)
                foreach (var kv in loadoutAfter) loadouts[kv.Key] = kv.Value;
            return true;
        }
        public bool SetSupport(List<object> entries)
        {
            log.Add(new List<object> { "ps.setSupport", PlayerId, entries });
            return !failSupport;
        }
        public bool SetSkins(object skins)
        {
            log.Add(new List<object> { "ps.setSkins", PlayerId, skins });
            return !failSkins;
        }
        public List<Dictionary<string, object>> AllChess()
            => owners.Select(id => new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = id }).ToList();
        public Dictionary<string, object> LoadoutFor(Dictionary<string, object> rec)
            => rec != null && loadouts.TryGetValue(rec["id"] as string, out var v) ? v as Dictionary<string, object> : null;
        public void ReconcileTokensFor(Dictionary<string, object> owner)
            => log.Add(new List<object> { "reconcile", PlayerId, owner["id"] });
        public void Recompute() => log.Add(new List<object> { "recompute", PlayerId });
    }

    sealed class FakePlatformData : IMatchPlatformData
    {
        public Dictionary<string, object> Chess(string id)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = id };
    }

    sealed class FakePlatformField : IMatchPlatformField
    {
        public string FieldId { get; set; }
        public bool Live { get; set; }
        public string Kind { get; set; } = "normal";
        public List<string> Players { get; set; } = new List<string>();
        public bool Cc { get; set; }
        public Dictionary<string, object> Result { get; set; }
        public List<object> log;
        public void ForceEnd(string reason) => log.Add(new List<object> { "forceEnd", FieldId, reason });
    }

    sealed class FakePlatformRunner : IMatchPlatformRunner
    {
        public List<object> log;
        public void Stop() => log.Add(new List<object> { "runnerStop" });
    }

    sealed class FakeTimerRef { public int Id; }

    sealed class FakePlatformHost : IMatchPlatformHost
    {
        public List<object> log;
        public List<FakePlatformPlayer> players = new List<FakePlatformPlayer>();
        public List<FakePlatformPlayer> spectators = new List<FakePlatformPlayer>();
        public List<FakePlatformField> battleFields = new List<FakePlatformField>();
        public WatchMap watchers = new WatchMap();
        public List<IMatchWatchField> fields = new List<IMatchWatchField>();
        public Dictionary<string, object> lastResultMsg;
        public List<string> intentFails = new List<string>();
        public List<string> throwOn = new List<string>();
        public bool testFail;
        public bool follows;
        public HashSet<string> visibleChess = new HashSet<string>(StringComparer.Ordinal) { "c0" };
        public int poolSize = 3;
        public Dictionary<string, object> finished;
        public Dictionary<string, string> draftPicks = new Dictionary<string, string>(StringComparer.Ordinal);
        public string draftTurn;
        public string spTurn;
        public string defaultBand = "band_default";
        public bool hasBossWaves;
        public IMatchPlatformRunner runner;
        public HashSet<object> timers = new HashSet<object>();
        public object pubTimer;
        public int round = 5;
        public bool Disposed { get; set; }
        public bool Ended { get; set; }
        public bool ClientCombat { get; set; }
        public bool Test { get; set; }
        public bool Dev => false;
        public IMatchGameData Gd { get; set; }
        public void EnterBattleCheck() { }
        public void OpenAllBondGroupsForDev() { }
        public string Phase { get; set; }
        public string RoomCode => "R1";
        public object Behaviour { get; set; }
        public object Rules { get; set; }
        public bool HasVisibleChess => visibleChess.Count > 0;
        public int PoolSize => poolSize;
        public List<IMatchPlatformPlayer> Players => players.Cast<IMatchPlatformPlayer>().ToList();
        public List<IMatchPlatformPlayer> Order => players.Cast<IMatchPlatformPlayer>().ToList();
        public IEnumerable<IMatchPlatformPlayer> Spectators => spectators.Cast<IMatchPlatformPlayer>();
        public List<IMatchPlatformPlayer> AlivePlayers() => players.Where(p => p.Alive).Cast<IMatchPlatformPlayer>().ToList();
        public List<IMatchPlatformField> BattleFields => battleFields.Cast<IMatchPlatformField>().ToList();
        public double? TeamLp { get; set; }
        public int Round => round;
        public bool HasDraft { get; set; }
        public Dictionary<string, string> DraftPicks => draftPicks;
        public string DraftTurn() => draftTurn;
        public string DefaultBand(string playerId)
        {
            log.Add(new List<object> { "defaultBand", playerId });
            return defaultBand;
        }
        public void StartDraftTurn() => log.Add(new List<object> { "startDraftTurn" });
        public bool HasBossWaves => hasBossWaves;
        public void PlanBossWaves() => log.Add(new List<object> { "planBossWaves" });
        public void MaybeEndInfo() => log.Add(new List<object> { "maybeEndInfo" });
        public void MaybeEndPrep() => log.Add(new List<object> { "maybeEndPrep" });
        public string SpTurn() => spTurn;
        public void StartSpTurn() => log.Add(new List<object> { "startSpTurn" });
        public void OffersChanged() => log.Add(new List<object> { "offersChanged" });
        public void TickerText(Dictionary<string, object> message, int priority)
            => log.Add(new List<object> { "ticker", message, (double)priority });
        public Dictionary<string, object> SyntheticResult(List<string> playersIn)
            => MatchFields.SyntheticResult(playersIn);
        public void FieldDone(IMatchPlatformField f) => log.Add(new List<object> { "fieldDone", f.FieldId });
        public void SyncTeamLp() => log.Add(new List<object> { "syncTeamLp" });
        public IMatchPlatformRunner Runner => runner;
        public void StopClientCombat() => log.Add(new List<object> { "stopClientCombat" });
        public void CancelRehearsal() => log.Add(new List<object> { "cancelRehearsal" });
        public void OffersDispose() => log.Add(new List<object> { "offersDispose" });
        public HashSet<object> Timers => timers;
        public object PubTimer { get => pubTimer; set => pubTimer = value; }
        public void SchedClear(object handle) => log.Add(new List<object> { "clearTimeout", (double)((FakeTimerRef)handle).Id });
        public void SchedDispose() => log.Add(new List<object> { "schedDispose" });
        public bool OwnsScheduler { get; set; }
        public Dictionary<string, object> LastResultMsg => lastResultMsg;
        public WatchMap Watchers => watchers;
        public List<IMatchWatchField> WatchFields => fields;
        public IMatchPlatformPlayer Player(string playerId) => players.FirstOrDefault(p => p.PlayerId == playerId);
        public IMatchPlatformPlayer SpectatorPlayer(string playerId) => spectators.FirstOrDefault(p => p.PlayerId == playerId);
        public IMatchPlatformPlayer AnySeat(string playerId) => Player(playerId) ?? SpectatorPlayer(playerId);
        public void LogError(string line) => log.Add(new List<object> { "errorLog", line });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void MarkPrivate(IMatchPlatformPlayer ps) => log.Add(new List<object> { "markPrivate", ps.PlayerId });
        public void Flush(bool full = false) => log.Add(new List<object> { "flush", full });
        public void Finish(Dictionary<string, object> outcome) { finished = outcome; log.Add(new List<object> { "finish" }); }
        public void EnterInfoCheck() => log.Add(new List<object> { "enterInfoCheck" });
        public void Guard(Action fn) { log.Add(new List<object> { "guard" }); fn(); }
        public void ReportError(string label, Exception e) => log.Add(new List<object> { "reportError", label, e?.Message });
        public Dictionary<string, object> HandleIntent(IMatchPlatformPlayer ps, Dictionary<string, object> msg)
        {
            log.Add(new List<object> { "_handle", ps.PlayerId, KitShared.Get(msg, "t") });
            string t = KitShared.Get(msg, "t") as string;
            if (throwOn.Contains(t)) throw new Exception("boom " + t);
            return intentFails.Contains(t) ? MatchCommon.Fail("BAD_TARGET") : MatchCommon.Ok();
        }
        public Dictionary<string, object> ApplyTestCommand(IMatchPlatformPlayer ps, Dictionary<string, object> msg)
        {
            log.Add(new List<object> { "applyTestCommand", ps.PlayerId, KitShared.Get(msg, "t") });
            return testFail ? MatchCommon.Fail("BAD_TARGET") : MatchCommon.Ok();
        }
        public void CancelSetupVote() => log.Add(new List<object> { "cancelSetupVote" });
        public void Resume() => log.Add(new List<object> { "resume" });
        public void AuthorityLost(IMatchPlatformPlayer ps, string reason) => log.Add(new List<object> { "authorityLost", ps.PlayerId, reason });
        public void RehearsalHostChanged() => log.Add(new List<object> { "rehearsalHostChanged" });
        public void ForgetRerollStart(string playerId) { }
        public void MarkMembershipChanged() => log.Add(new List<object> { "membership" });
        public Dictionary<string, object> PublicView()
        {
            log.Add(new List<object> { "publicView" });
            return KitShared.M("rid", 1.0);
        }
        public void SendPrivate(IMatchPlatformPlayer ps, bool full) => log.Add(new List<object> { "sendPrivate", ps.PlayerId, full });
        public void ResendBattle(IMatchPlatformPlayer ps) => log.Add(new List<object> { "resendBattle", ps.PlayerId });
        public void SendTo(string playerId, Dictionary<string, object> payload) => log.Add(new List<object> { "send", playerId, payload });
        public bool Follows(IMatchPlatformPlayer ps) { log.Add(new List<object> { "follows", ps.PlayerId }); return follows; }
        public void FollowScout(IMatchPlatformPlayer ps, bool keep) => log.Add(new List<object> { "followScout", ps.PlayerId, keep });
        public IMatchWatchField WatchTargetField(IMatchPlatformPlayer ps)
        {
            log.Add(new List<object> { "watchTargetField", ps.PlayerId });
            return fields.Count > 0 ? fields[0] : null;
        }
        public void WatchSendField(string playerId, string fieldId) => log.Add(new List<object> { "sendField", playerId, fieldId });
    }

    sealed class FakeWatchFieldRef : IMatchWatchField
    {
        public string FieldId { get; set; }
        public string Kind { get; set; } = "normal";
        public List<string> Players { get; set; } = new List<string>();
        public bool Live { get; set; }
        public bool Cc { get; set; }
        public Dictionary<string, object> FieldMeta() => null;
        public Dictionary<string, object> Snapshot() => null;
        public Dictionary<string, object> Spec => null;
        public Dictionary<string, object> SpectatorSpec { get; set; }
    }

    static void CompareMatchPlatformFlow(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var c in cases)
        {
            string name = c["name"] as string;
            var log = new List<object>();
            var host = new FakePlatformHost
            {
                log = log,
                Disposed = c["disposed"] is bool dp && dp,
                Ended = c["ended"] is bool en && en,
                ClientCombat = c["clientCombat"] is bool cc && cc,
                Test = c["test"] is bool ts && ts,
                Phase = c["phase"] as string,
                Behaviour = c["behaviour"],
                Rules = c["rules"],
                poolSize = (int)Json.Num(c["poolSize"]),
                visibleChess = new HashSet<string>(((List<object>)c["visibleChess"]).OfType<string>(), StringComparer.Ordinal),
                lastResultMsg = c["lastResultMsg"] as Dictionary<string, object>,
                intentFails = ((List<object>)c["intentFails"]).OfType<string>().ToList(),
                throwOn = ((List<object>)c["throwOn"]).OfType<string>().ToList(),
                testFail = c["testFail"] is bool tf && tf,
                follows = c["follows"] is bool fw && fw,
                round = (int)Json.Num(c["round"]),
                hasBossWaves = c["bossWaves"] != null,
                OwnsScheduler = c["ownsScheduler"] is bool os && os,
                defaultBand = c["defaultBand"] as string ?? "band_default",
                TeamLp = c.TryGetValue("teamLp", out var tlv) && tlv != null ? Json.Num(tlv) : (double?)null,
            };
            if (c["runner"] != null) host.runner = new FakePlatformRunner { log = log };
            foreach (var t in ((List<object>)c["timers"]).Select(x => (int)Json.Num(x)))
                host.timers.Add(new FakeTimerRef { Id = t });
            if (c["pubTimer"] != null) host.pubTimer = new FakeTimerRef { Id = (int)Json.Num(c["pubTimer"]) };
            if (c["draft"] is Dictionary<string, object> draft)
            {
                host.HasDraft = true;
                if (draft.TryGetValue("picks", out var dpk) && dpk is Dictionary<string, object> dpkD)
                    foreach (var kv in dpkD)
                        if (kv.Value is string s) host.draftPicks[kv.Key] = s;
                host.draftTurn = draft.TryGetValue("turn", out var dturn) ? dturn as string : null;
            }
            if (c["sp"] is Dictionary<string, object> sp)
                host.spTurn = sp.TryGetValue("turn", out var sturn) ? sturn as string : null;
            foreach (var spec in ((List<object>)c["players"]).Cast<Dictionary<string, object>>())
                host.players.Add(MkPlatformPlayer(spec, log, c));
            foreach (var spec in ((List<object>)c["spectators"]).Cast<Dictionary<string, object>>())
                host.spectators.Add(MkPlatformPlayer(spec, log, c, true));
            foreach (var w in ((List<object>)c["watchers"]).Cast<List<object>>())
                host.watchers.Set(w[0] as string, w[1] as string);
            foreach (var f in ((List<object>)c["fields"]).Cast<Dictionary<string, object>>())
            {
                var pf = new FakePlatformField
                {
                    log = log,
                    FieldId = f["fieldId"] as string,
                    Live = f.TryGetValue("live", out var lv) && lv is bool lvb && lvb,
                    Kind = f.TryGetValue("kind", out var kd) ? kd as string : "normal",
                    Players = (f.TryGetValue("players", out var pl) ? pl as List<object> : null)?.OfType<string>().ToList() ?? new List<string>(),
                    Cc = f.TryGetValue("cc", out var fcc) && fcc is bool fccb && fccb,
                    Result = f.TryGetValue("result", out var rs) ? rs as Dictionary<string, object> : null,
                };
                host.battleFields.Add(pf);
                host.fields.Add(new FakeWatchFieldRef
                {
                    FieldId = f["fieldId"] as string,
                    Kind = pf.Kind,
                    Players = pf.Players,
                    Live = pf.Live,
                    Cc = pf.Cc,
                });
            }

            var platform = new MatchPlatformFlow(host);
            var results = new List<object>();
            foreach (var op in ((List<object>)c["ops"]).Cast<Dictionary<string, object>>())
            {
                string kind = op["op"] as string;
                switch (kind)
                {
                    case "start":
                        platform.Start();
                        results.Add(new List<object> { "start" });
                        break;
                    case "handle":
                        results.Add(new List<object>
                        {
                            "handle", op["pid"],
                            platform.Handle(op["pid"] as string, op["msg"] as Dictionary<string, object>),
                        });
                        break;
                    case "setLoadout":
                        results.Add(new List<object>
                        {
                            "setLoadout", op["pid"],
                            platform.SetLoadout(op["pid"] as string, op["loadout"] as Dictionary<string, object>,
                                op.TryGetValue("ops", out var opsv) ? opsv : null),
                        });
                        break;
                    case "setSkins":
                        results.Add(new List<object> { "setSkins", op["pid"], platform.SetSkins(op["pid"] as string, op["skins"]) });
                        break;
                    case "disconnect":
                        platform.OnDisconnect(op["pid"] as string);
                        results.Add(new List<object> { "disconnect", op["pid"] });
                        break;
                    case "reconnect":
                        platform.OnReconnect(op["pid"] as string);
                        results.Add(new List<object> { "reconnect", op["pid"] });
                        break;
                    case "resync":
                    {
                        var ps = host.AnySeat(op["pid"] as string);
                        platform.Resync(ps);
                        results.Add(new List<object> { "resync", op["pid"] });
                        break;
                    }
                    case "leave":
                        platform.OnLeave(op["pid"] as string);
                        results.Add(new List<object> { "leave", op["pid"] });
                        break;
                    case "quit":
                        platform.Quit(host.AnySeat(op["pid"] as string));
                        results.Add(new List<object> { "quit", op["pid"] });
                        break;
                    case "dispose":
                        platform.Dispose();
                        results.Add(new List<object> { "dispose" });
                        break;
                    case "setPhase":
                        host.Phase = op["value"] as string;
                        results.Add(new List<object> { "setPhase", op["value"] });
                        break;
                    case "state":
                        results.Add(new List<object> { "state", PlatformSnapshot(host) });
                        break;
                    default:
                        throw new Exception("unknown op " + kind);
                }
            }

            got["case." + name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["results"] = results,
                ["final"] = PlatformSnapshot(host),
                ["log"] = log,
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplatformflow." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want)
            {
                int i = 0;
                while (i < have.Length && i < want.Length && have[i] == want[i]) i++;
                int s0 = Math.Max(0, i - 200);
                Fail("matchplatformflow." + name + "\n  @" + i + "\n  got=" + have.Substring(s0, Math.Min(420, have.Length - s0))
                    + "\n want=" + want.Substring(s0, Math.Min(420, want.Length - s0)));
            }
            n++;
        }
        Console.WriteLine("matchplatformflow 对拍 " + n + " 项");
    }

    static FakePlatformPlayer MkPlatformPlayer(Dictionary<string, object> spec, List<object> log,
        Dictionary<string, object> c, bool forceSpectator = false)
    {
        var p = new FakePlatformPlayer
        {
            log = log,
            PlayerId = spec["playerId"] as string,
            Name = spec.TryGetValue("name", out var nm) ? nm as string : spec["playerId"] as string,
            IsBot = spec.TryGetValue("isBot", out var ib) && ib is bool ibb && ibb,
            Left = spec.TryGetValue("left", out var lf) && lf is bool lfb && lfb,
            Connected = !(spec.TryGetValue("connected", out var cn) && cn is bool cnb && !cnb),
            Ready = spec.TryGetValue("ready", out var rd) && rd is bool rdb && rdb,
            Spectator = forceSpectator || (spec.TryGetValue("spectator", out var sp) && sp is bool spb && spb),
            Autoplay = spec.TryGetValue("autoplay", out var ap) && ap is bool apb && apb,
            Alive = !(spec.TryGetValue("alive", out var av) && av is bool avb && !avb),
            Lp = spec.TryGetValue("lp", out var lp) ? Json.Num(lp) : 10,
            BandId = spec.TryGetValue("bandId", out var bd) ? bd as string : null,
            failLoadout = c["failLoadout"] is bool fl && fl,
            failSupport = c["failSupport"] is bool fs && fs,
            failSkins = c["failSkins"] is bool fk && fk,
            owners = ((List<object>)c["owners"]).OfType<string>().ToList(),
            loadoutAfter = c["loadoutAfter"] as Dictionary<string, object>,
        };
        if (c["loadouts"] is Dictionary<string, object> lo)
            foreach (var kv in lo) p.loadouts[kv.Key] = kv.Value;
        return p;
    }

    static Dictionary<string, object> PlatformSnapshot(FakePlatformHost host)
    {
        var players = host.players.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["playerId"] = p.PlayerId,
            ["connected"] = p.Connected,
            ["left"] = p.Left,
            ["ready"] = p.Ready,
            ["autoplay"] = p.Autoplay,
            ["lastPriv"] = p.lastPriv,
            ["alive"] = p.Alive,
            ["lp"] = p.Lp,
            ["bandId"] = p.BandId,
            ["eliminated"] = p.Eliminated,
        }).ToList();
        var fields = host.battleFields.Select(f => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["fieldId"] = host.fields[host.battleFields.IndexOf(f)].FieldId,
            ["live"] = f.Live,
            ["kind"] = f.Kind,
            ["cc"] = f.Cc,
            ["result"] = f.Result,
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["phase"] = host.Phase,
            ["disposed"] = host.Disposed,
            ["ended"] = host.Ended,
            ["players"] = players,
            ["watchers"] = host.watchers.Entries.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            ["fields"] = fields,
            ["timers"] = host.timers.Cast<FakeTimerRef>().OrderBy(t => t.Id).Select(t => (object)(double)t.Id).ToList(),
            ["pubTimer"] = host.pubTimer is FakeTimerRef pt ? (object)(double)pt.Id : null,
            ["finished"] = host.finished,
        };
    }
}
