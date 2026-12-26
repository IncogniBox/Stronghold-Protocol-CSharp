// Stronghold.Sim.Parity / MatchWatchParity.cs
//
// server/match/match/watch.js（MatchWatch）的对拍：观战席 / g.watch / 默认分配 / 重连重发 / 侦察推送。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeWatchPlayer : IMatchWatchPlayer
    {
        public string PlayerId { get; set; }
        public bool IsBot { get; set; }
        public bool Left { get; set; }
        public bool Alive { get; set; }
        public bool Connected { get; set; }
        public bool Spectator { get; set; }
        public string PrepScoutSig { get; set; }
        public string fieldId;
        public Dictionary<string, object> prepMeta;
    }

    sealed class FakeWatchField : IMatchWatchField
    {
        public string FieldId { get; set; }
        public string Kind { get; set; }
        public List<string> Players { get; set; }
        public bool Cc { get; set; }
        public bool Live { get; set; }
        public List<object> units = new List<object>();
        public Dictionary<string, object> rect;
        public double snapT = 1.5;
        public List<object> snapUnits = new List<object>();
        public Dictionary<string, object> Spec { get; set; }
        public Dictionary<string, object> SpectatorSpec { get; set; }
        public Dictionary<string, object> FieldMeta() => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["fieldId"] = FieldId, ["kind"] = Kind, ["rect"] = rect,
            ["units"] = units,
        };
        public Dictionary<string, object> Snapshot() => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["t"] = snapT, ["units"] = snapUnits,
        };
    }

    sealed class FakeWatchHost : IMatchWatchHost
    {
        public List<object> Log = new List<object>();
        public List<FakeWatchPlayer> OrderList = new List<FakeWatchPlayer>();
        public List<FakeWatchPlayer> PlayersList = new List<FakeWatchPlayer>();
        public List<FakeWatchPlayer> SpectatorsList = new List<FakeWatchPlayer>();
        public List<FakeWatchField> FieldList = new List<FakeWatchField>();
        public WatchMap Watchers { get; } = new WatchMap();
        public WatchMap WatchPref { get; } = new WatchMap();
        public bool Disposed { get; set; }
        public bool ClientCombat { get; set; }
        public string Phase { get; set; }
        public IEnumerable<IMatchWatchPlayer> Order => OrderList;
        public IEnumerable<IMatchWatchPlayer> Spectators => SpectatorsList;
        public List<IMatchWatchField> Fields => FieldList.Cast<IMatchWatchField>().ToList();
        public bool HasPlayer(string playerId) => PlayersList.Any(p => p.PlayerId == playerId);
        public IMatchWatchPlayer Player(string playerId) => PlayersList.FirstOrDefault(p => p.PlayerId == playerId);
        public IMatchWatchPlayer Spectator(string playerId) => SpectatorsList.FirstOrDefault(p => p.PlayerId == playerId);
        public IMatchWatchPlayer CreateSpectator(string playerId) => new FakeWatchPlayer
        {
            PlayerId = playerId, IsBot = false, Left = false, Alive = false, Connected = true, Spectator = true,
        };
        public void AddSpectator(IMatchWatchPlayer spectator) => SpectatorsList.Add((FakeWatchPlayer)spectator);
        public bool RemoveSpectator(string playerId)
        {
            var s = SpectatorsList.FirstOrDefault(p => p.PlayerId == playerId);
            if (s == null) return false;
            SpectatorsList.Remove(s);
            return true;
        }
        public void Guard(Action fn) { Log.Add(new List<object> { "guard" }); fn(); }
        public void Resync(IMatchWatchPlayer spectator) => Log.Add(new List<object> { "resync", spectator.PlayerId });
        public void MarkMembershipChanged() => Log.Add(new List<object> { "membership" });
        public void SendTo(string playerId, Dictionary<string, object> payload)
            => Log.Add(new List<object> { "send", playerId, payload });
        public void ReportError(string label, Exception e) => Log.Add(new List<object> { "error", label, e?.Message });
        public Dictionary<string, object> StartMsg(IMatchWatchField f, string playerId, bool watch)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "b.start", ["fieldId"] = f.FieldId, ["playerId"] = playerId, ["watch"] = watch,
            };
        public void SendStart(string playerId, IMatchWatchField f, bool watch)
            => Log.Add(new List<object> { "sendStart", playerId, f.FieldId, watch });
        public string FieldOf(IMatchWatchPlayer ps) => ((FakeWatchPlayer)ps)?.fieldId;
        public Dictionary<string, object> PrepFieldMeta(IMatchWatchPlayer ps) => ((FakeWatchPlayer)ps).prepMeta;
    }

    static void CompareMatchWatch(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var scenarios = ((List<object>)P["scenarios"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var sc in scenarios)
        {
            string name = sc["name"] as string;
            var host = new FakeWatchHost
            {
                Disposed = sc["disposed"] is bool d && d,
                ClientCombat = sc["clientCombat"] is bool cc && cc,
                Phase = sc["phase"] as string,
            };
            foreach (var ps in ((List<object>)sc["players"]).Cast<Dictionary<string, object>>())
            {
                var p = new FakeWatchPlayer
                {
                    PlayerId = ps["playerId"] as string,
                    IsBot = ps.TryGetValue("isBot", out var ib) && ib is bool ibb && ibb,
                    Left = ps.TryGetValue("left", out var lf) && lf is bool lfb && lfb,
                    Alive = !(ps.TryGetValue("alive", out var al) && al is bool alb && !alb),
                    Connected = !(ps.TryGetValue("connected", out var cn) && cn is bool cnb && !cnb),
                    fieldId = ps.TryGetValue("fieldId", out var fid) ? fid as string : null,
                    prepMeta = ps.TryGetValue("prepMeta", out var pm) ? pm as Dictionary<string, object>
                        : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["t"] = "m.field", ["playerId"] = ps["playerId"], ["view"] = 0.0,
                        },
                };
                host.PlayersList.Add(p);
            }
            foreach (var pid in ((List<object>)sc["order"]).OfType<string>())
            {
                var p = host.PlayersList.FirstOrDefault(x => x.PlayerId == pid);
                if (p != null) host.OrderList.Add(p);
            }
            ReplaceFields(host, sc["fields"]);

            var watch = new MatchWatch(host);
            FakeWatchPlayer ById(string pid) => (FakeWatchPlayer)host.Player(pid) ?? (FakeWatchPlayer)host.Spectator(pid);

            foreach (var op in ((List<object>)sc["ops"]).Cast<Dictionary<string, object>>())
            {
                string kind = op["op"] as string;
                switch (kind)
                {
                    case "addSpectator":
                        watch.AddSpectator(op["pid"] as string);
                        break;
                    case "removeSpectator":
                        watch.RemoveSpectator(op["pid"] as string);
                        break;
                    case "watch":
                    {
                        string pid = op["pid"] as string;
                        string fieldId = op["fieldId"] as string;
                        string target = op.TryGetValue("playerId", out var t) ? t as string : null;
                        host.Log.Add(new List<object> { "watch", pid, watch.Watch(ById(pid), fieldId, target) });
                        break;
                    }
                    case "defaultWatch":
                        watch.DefaultWatch();
                        host.Log.Add(new List<object> { "defaultWatch" });
                        break;
                    case "bossFields":
                        watch.WatchBossFields(host.FieldList.Cast<IMatchWatchField>().ToList());
                        host.Log.Add(new List<object> { "bossFields" });
                        break;
                    case "resend":
                        watch.ResendBattle(ById(op["pid"] as string));
                        host.Log.Add(new List<object> { "resend", op["pid"] });
                        break;
                    case "followScout":
                        watch.FollowScout(ById(op["pid"] as string), op.TryGetValue("keep", out var k) && k is bool kb && kb);
                        host.Log.Add(new List<object> { "followScout", op["pid"], op.TryGetValue("keep", out var k2) && k2 is bool kb2 && kb2 });
                        break;
                    case "spec":
                        host.Log.Add(new List<object> { "spec", watch.SpectatorSpec(host.FieldList[(int)Json.Num(op["idx"])]) });
                        break;
                    case "humans":
                        host.Log.Add(new List<object>
                        {
                            "humans", op["idx"],
                            watch.HumansShowing(host.FieldList[(int)Json.Num(op["idx"])]).Cast<object>().ToList(),
                        });
                        break;
                    case "watchersOf":
                        host.Log.Add(new List<object> { "watchersOf", op["fieldId"], watch.WatchersOf(op["fieldId"] as string).Cast<object>().ToList() });
                        break;
                    case "target":
                        host.Log.Add(new List<object> { "target", op["pid"], watch.WatchTargetOf(ById(op["pid"] as string)) });
                        break;
                    case "setPrepMeta":
                        ById(op["pid"] as string).prepMeta = op["meta"] as Dictionary<string, object>;
                        host.Log.Add(new List<object> { "setPrepMeta", op["pid"] });
                        break;
                    case "setAlive":
                        ById(op["pid"] as string).Alive = op["value"] is bool a1 && a1;
                        host.Log.Add(new List<object> { "setAlive", op["pid"], op["value"] });
                        break;
                    case "setConnected":
                        ById(op["pid"] as string).Connected = op["value"] is bool c1 && c1;
                        host.Log.Add(new List<object> { "setConnected", op["pid"], op["value"] });
                        break;
                    case "setLeft":
                        ById(op["pid"] as string).Left = op["value"] is bool l1 && l1;
                        host.Log.Add(new List<object> { "setLeft", op["pid"], op["value"] });
                        break;
                    case "setPhase":
                        host.Phase = op["value"] as string;
                        host.Log.Add(new List<object> { "setPhase", op["value"] });
                        break;
                    case "setClientCombat":
                        host.ClientCombat = op["value"] is bool c2 && c2;
                        host.Log.Add(new List<object> { "setClientCombat", op["value"] });
                        break;
                    case "setFields":
                        ReplaceFields(host, op["fields"] as List<object>);
                        host.Log.Add(new List<object> { "setFields", host.FieldList.Select(f => (object)f.FieldId).ToList() });
                        break;
                    case "state":
                        host.Log.Add(new List<object> { "state", WatchSnapshot(host) });
                        break;
                    default:
                        throw new Exception("unknown op " + kind);
                }
            }

            got["scenario." + name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.Log,
                ["final"] = WatchSnapshot(host),
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchwatch." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchwatch." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchwatch 对拍 " + n + " 项");
    }

    static void ReplaceFields(FakeWatchHost host, object raw)
    {
        host.FieldList.Clear();
        if (raw is List<object> list)
        {
            foreach (var o in list.Cast<Dictionary<string, object>>())
            {
                host.FieldList.Add(new FakeWatchField
                {
                    FieldId = o["fieldId"] as string,
                    Kind = o.TryGetValue("kind", out var kd) ? kd as string : "normal",
                    Players = (o.TryGetValue("players", out var pl) ? (pl as List<object>)?.OfType<string>().ToList() : null) ?? new List<string>(),
                    Cc = o.TryGetValue("cc", out var cc) && cc is bool ccb && ccb,
                    Live = o.TryGetValue("live", out var lv) && lv is bool lvb && lvb,
                    units = (o.TryGetValue("units", out var un) ? un as List<object> : null) ?? new List<object>(),
                    Spec = o.TryGetValue("spec", out var sp) ? sp as Dictionary<string, object> : null,
                    snapT = o.TryGetValue("snapT", out var st) && st != null ? Json.Num(st) : 1.5,
                    snapUnits = (o.TryGetValue("snapUnits", out var su) ? su as List<object> : null) ?? new List<object>(),
                });
            }
        }
    }

    static Dictionary<string, object> WatchSnapshot(FakeWatchHost host)
    {
        var fields = host.FieldList.Select(f => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["fieldId"] = f.FieldId,
            ["kind"] = f.Kind,
            ["players"] = f.Players.Cast<object>().ToList(),
            ["cc"] = f.Cc,
            ["live"] = f.Live,
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["watchers"] = host.Watchers.Entries
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            ["watchPref"] = host.WatchPref.Entries
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            ["spectators"] = host.SpectatorsList.Select(p => (object)p.PlayerId).ToList(),
            ["fields"] = fields,
        };
    }
}
