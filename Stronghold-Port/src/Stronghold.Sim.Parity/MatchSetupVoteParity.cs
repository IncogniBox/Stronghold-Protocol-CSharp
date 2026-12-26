// Stronghold.Sim.Parity / MatchSetupVoteParity.cs
//
// server/match/match/setupVote.js 的对拍：整局重抽投票的发起 / 同意 / 拒绝 / 取消 / 拒绝分支 / 失败回滚。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeVoteTimer
    {
        public int Id;
        public double Due;
        public Action Fn;
    }

    sealed class FakeVotePlayer : IMatchVotePlayer
    {
        public string PlayerId { get; set; }
        public bool IsBot { get; set; }
        public bool Left { get; set; }
        public bool Connected { get; set; }
        public bool BotControlled { get; set; }
        public object DiyStock { get; set; }
        public List<string> DiyBanned { get; set; }
        public bool InfoReady { get; set; }
        public List<object> log;
        public bool failStock;
        public void InvalidateDeployMap() => log.Add(new List<object> { "invalidate", PlayerId });
    }

    sealed class FakeSetupVoteHost : IMatchSetupVoteHost
    {
        public List<object> Log = new List<object>();
        public List<FakeVotePlayer> OrderList = new List<FakeVotePlayer>();
        public List<FakeVoteTimer> Timers = new List<FakeVoteTimer>();
        public double T;
        int timerSeq;
        public bool Disposed { get; set; }
        public bool Ended { get; set; }
        public string Phase { get; set; }
        public IMatchGameData GData { get; set; }
        public double Seed { get; set; }
        public double Now => T;
        public double Deadline { get; set; }
        public object InfoAdvanceTimer { get; set; }
        public object PhaseTimer { get; set; }
        public Dictionary<string, double> RerollStartAt { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        public int SetupVoteSeq { get; set; }
        public int SetupRevision { get; set; }
        public MatchSetupVoteView SetupVote { get; set; }
        public string StageId { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public List<string> Factions { get; set; }
        public MatchWaves.MatchWavesSetup WavesSetup { get; set; }
        public string BossId { get; set; }
        public string HiddenBossId { get; set; }
        public List<string> DisabledBonds { get; set; }
        public List<string> StaticInactiveBonds { get; set; }
        public List<string> BannedChess { get; set; }
        public object BondChoice { get; set; }
        public object Pool { get; set; }
        public object BotPath { get; set; }

        public IMatchVotePlayer Player(string playerId)
            => OrderList.FirstOrDefault(p => p.PlayerId == playerId);
        public List<IMatchVotePlayer> Humans()
            => OrderList.Where(p => !p.IsBot && !p.Left).Cast<IMatchVotePlayer>().ToList();
        public List<IMatchVotePlayer> Order => OrderList.Cast<IMatchVotePlayer>().ToList();
        public void Cancel(object handle)
        {
            if (handle == null) return;
            var t = (FakeVoteTimer)handle;
            Log.Add(new List<object> { "cancel", (double)t.Id });
            Timers.Remove(t);
        }
        public object Later(double ms, Action fn)
        {
            var t = new FakeVoteTimer { Id = ++timerSeq, Due = T + ms, Fn = fn };
            Timers.Add(t);
            Log.Add(new List<object> { "later", (double)t.Id, ms });
            return t;
        }
        public void SetDeadline(double seconds)
        {
            Log.Add(new List<object> { "setDeadline", seconds });
            if (PhaseTimer != null) { Cancel(PhaseTimer); PhaseTimer = null; }
            Deadline = seconds > 0 ? T + Math.Floor(seconds * 1000 + 0.5) : 0;
        }
        public void MarkPublic() => Log.Add(new List<object> { "public" });
        public void Flush(bool full) => Log.Add(new List<object> { "flush", full });
        public void ReportError(string label, Exception e) => Log.Add(new List<object> { "error", label, e?.Message });
        public void EnterInfoCheck() => Log.Add(new List<object> { "enterInfoCheck" });
        public void EnterBandDraft() => Log.Add(new List<object> { "enterBandDraft" });
        public void MaybeEndInfo() => Log.Add(new List<object> { "maybeEndInfo" });
        public (object stock, List<string> banned) BuildDiyStock(IMatchVotePlayer ps, HashSet<string> off)
        {
            var p = (FakeVotePlayer)ps;
            var list = off.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
            Log.Add(new List<object> { "stock", p.PlayerId, list });
            if (p.failStock) throw new Exception("stock failed for " + p.PlayerId);
            return (new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = p.PlayerId,
                ["off"] = list,
            }, new List<string> { "bank_" + p.PlayerId });
        }
    }

    static void CompareMatchSetupVote(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var scenarios = ((List<object>)P["scenarios"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var sc in scenarios)
        {
            string name = sc["name"] as string;
            var failStock = new HashSet<string>(((List<object>)sc["failStock"]).OfType<string>(), StringComparer.Ordinal);
            var host = new FakeSetupVoteHost
            {
                GData = gd,
                Seed = Json.Num(sc["seed"]),
                Phase = sc["phase"] as string,
                Disposed = sc["disposed"] is bool d && d,
                Ended = sc["ended"] is bool e2 && e2,
                Deadline = Json.Num(sc["deadline"]),
                SetupRevision = (int)Json.Num(sc["setupRevision"]),
                SetupVoteSeq = (int)Json.Num(sc["setupVoteSeq"]),
                StageId = "keep_stage",
                Stage = new Dictionary<string, object>(StringComparer.Ordinal) { ["keep"] = true },
                Factions = new List<string> { "keep" },
                BossId = "keep_boss",
                HiddenBossId = "keep_hidden",
                DisabledBonds = new List<string> { "keep_disabled" },
                StaticInactiveBonds = new List<string> { "keep_static" },
                BannedChess = new List<string> { "keep_banned" },
                Pool = new Dictionary<string, object>(StringComparer.Ordinal) { ["keep"] = true },
                BotPath = "keep",
            };
            if (sc["rerollStartAt"] is Dictionary<string, object> rs0)
                foreach (var kv in rs0) host.RerollStartAt[kv.Key] = Json.Num(kv.Value);
            foreach (var ps in ((List<object>)sc["players"]).Cast<Dictionary<string, object>>())
            {
                host.OrderList.Add(new FakeVotePlayer
                {
                    PlayerId = ps["playerId"] as string,
                    IsBot = ps.TryGetValue("isBot", out var ib) && ib is bool ibb && ibb,
                    Left = ps.TryGetValue("left", out var lf) && lf is bool lfb && lfb,
                    Connected = !(ps.TryGetValue("connected", out var cn) && cn is bool cnb && !cnb),
                    BotControlled = ps.TryGetValue("botControlled", out var bc) && bc is bool bcb && bcb,
                    InfoReady = !(ps.TryGetValue("isBot", out var ib2) && ib2 is bool ib2b && ib2b),
                    log = host.Log,
                    failStock = failStock.Contains(ps["playerId"] as string),
                });
            }

            foreach (var op in ((List<object>)sc["ops"]).Cast<Dictionary<string, object>>())
            {
                string kind = op["op"] as string;
                switch (kind)
                {
                    case "tick":
                        host.T += Json.Num(op["ms"]);
                        break;
                    case "request":
                        host.Log.Add(new List<object>
                        {
                            "request", op["pid"], op["revision"],
                            MatchSetupVote.RequestSetupReroll(host, op["pid"] as string, (int)Json.Num(op["revision"])),
                        });
                        break;
                    case "vote":
                    {
                        var ps = host.Player(op["pid"] as string);
                        host.Log.Add(new List<object>
                        {
                            "vote", op["pid"], op["voteId"], op["agree"],
                            MatchSetupVote.VoteSetupReroll(host, ps, (int)Json.Num(op["voteId"]), op["agree"] is bool a && a),
                        });
                        break;
                    }
                    case "cancelRequest":
                        host.Log.Add(new List<object>
                        {
                            "cancelRequest", op["pid"], op["voteId"],
                            MatchSetupVote.CancelSetupReroll(host, op["pid"] as string, (int)Json.Num(op["voteId"])),
                        });
                        break;
                    case "cancelOwn":
                        MatchSetupVote.CancelSetupVote(host);
                        host.Log.Add(new List<object> { "cancelOwn" });
                        break;
                    case "setConnected":
                        ((FakeVotePlayer)host.Player(op["pid"] as string)).Connected = op["value"] is bool v1 && v1;
                        host.Log.Add(new List<object> { "setConnected", op["pid"], op["value"] });
                        break;
                    case "setPhase":
                        host.Phase = op["value"] as string;
                        host.Log.Add(new List<object> { "setPhase", op["value"] });
                        break;
                    case "setDisposed":
                        host.Disposed = op["value"] is bool v2 && v2;
                        host.Log.Add(new List<object> { "setDisposed", op["value"] });
                        break;
                    case "setEnded":
                        host.Ended = op["value"] is bool v3 && v3;
                        host.Log.Add(new List<object> { "setEnded", op["value"] });
                        break;
                    case "infoTimer":
                        host.InfoAdvanceTimer = host.Later(Json.Num(op["ms"]), () =>
                        {
                            host.InfoAdvanceTimer = null;
                            host.Log.Add(new List<object> { "infoAdvance" });
                        });
                        break;
                    case "fire":
                    {
                        int guard = 0;
                        for (;;)
                        {
                            int i = host.Timers.FindIndex(x => x.Due <= host.T);
                            if (i < 0 || guard++ > 500) break;
                            var t = host.Timers[i];
                            host.Timers.RemoveAt(i);
                            host.Log.Add(new List<object> { "fire", (double)t.Id });
                            t.Fn();
                        }
                        break;
                    }
                    case "state":
                        host.Log.Add(new List<object> { "state", SetupVoteSnapshot(host) });
                        break;
                    default:
                        throw new Exception("unknown op " + kind);
                }
            }

            got["scenario." + name] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.Log,
                ["final"] = SetupVoteSnapshot(host),
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchsetupvote." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want)
            {
                int i = 0;
                while (i < have.Length && i < want.Length && have[i] == want[i]) i++;
                int s0 = Math.Max(0, i - 160);
                Fail("matchsetupvote." + name + "\n  @" + i + "\n  got=" + have.Substring(s0, Math.Min(320, have.Length - s0))
                    + "\n want=" + want.Substring(s0, Math.Min(320, want.Length - s0)));
            }
            n++;
        }
        Console.WriteLine("matchsetupvote 对拍 " + n + " 项");
    }

    static Dictionary<string, object> SetupVoteSnapshot(FakeSetupVoteHost host)
    {
        var vote = host.SetupVote;
        var players = host.OrderList.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["playerId"] = p.PlayerId,
            ["connected"] = p.Connected,
            ["left"] = p.Left,
            ["isBot"] = p.IsBot,
            ["infoReady"] = p.InfoReady,
            ["banned"] = p.DiyBanned?.Cast<object>().ToList(),
            ["stock"] = p.DiyStock,
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["stageId"] = host.StageId,
            ["stage"] = host.Stage,
            ["factions"] = host.Factions.Cast<object>().ToList(),
            ["bossId"] = host.BossId,
            ["hiddenBossId"] = host.HiddenBossId,
            ["disabledBonds"] = host.DisabledBonds.Cast<object>().ToList(),
            ["staticInactiveBonds"] = host.StaticInactiveBonds.Cast<object>().ToList(),
            ["bannedChess"] = host.BannedChess.Cast<object>().ToList(),
            ["poolSize"] = host.Pool is MatchPool.SharedPool pool ? (object)(double)pool.Entries.Count() : null,
            ["botPath"] = host.BotPath,
            ["setupRevision"] = (double)host.SetupRevision,
            ["vote"] = vote == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = (double)vote.id,
                ["proposerId"] = vote.proposerId,
                ["voters"] = vote.voters.Cast<object>().ToList(),                ["agreed"] = vote.agreed.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                ["remainingMs"] = vote.remainingMs,
            },
            ["deadline"] = host.Deadline,
            ["rerollAt"] = host.RerollStartAt.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            ["seq"] = (double)host.SetupVoteSeq,
            ["phase"] = host.Phase,
            ["timers"] = host.Timers.Select(t => (object)(double)t.Id).ToList(),
            ["players"] = players,
        };
    }
}
