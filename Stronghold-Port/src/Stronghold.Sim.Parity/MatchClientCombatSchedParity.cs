// Stronghold.Sim.Parity / MatchClientCombatSchedParity.cs
//
// server/match/match/clientCombat.js 的开场分派与计时器（`_launch` / `_assignClient` / `_armDeadline` /
// `_armRelease` / `_clearFieldTimers` / `_fieldDone` / `_maybeFieldsDone`）对拍（第 577 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class CcSchedTimer
    {
        public string id;
        public double delay;
        public Action action;
    }

    sealed class CcSchedHost : IMatchClientCombatSchedHost
    {
        public IMatchGameData Gd { get; set; }
        public string BattlePrefix => "b";
        public int Round => 1;
        public int NextBattleSeq() => 0;
        public string BattleContent => "kits";
        public List<object> WorkshopKitModules => new List<object>();
        public List<object> WorkshopBattleModules => new List<object>();
        public Dictionary<string, object> Mods => new Dictionary<string, object>(StringComparer.Ordinal);
        public object Rules { get; set; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public string MorphPairing => "official";
        public string Cs => "cs";
        public string Vs => "vs";
        public double now;
        public double Now() => now;
        public double ClockNow() => now;
        public double GameSpeed => 2;
        public Dictionary<string, MatchPlayerState> Players { get; set; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public bool IsSpectator(string pid) => false;
        public Dictionary<string, object> SpectatorSpec(Dictionary<string, object> f) => f?["spec"] as Dictionary<string, object>;

        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public object ProgressTimer { get; set; }
        public bool Paused { get; set; }
        public bool InstantScheduler { get; set; }
        public readonly List<CcSchedTimer> timers = new List<CcSchedTimer>();
        public readonly List<object> log = new List<object>();
        int seq;

        public object Later(double delayMs, Action action)
        {
            var t = new CcSchedTimer { id = "t" + (++seq), delay = delayMs, action = action };
            timers.Add(t);
            return t;
        }

        public void Cancel(object timer)
        {
            if (timer is CcSchedTimer t) timers.Add(new CcSchedTimer { id = t.id, delay = double.NaN });
        }

        public void RunOnServer(Dictionary<string, object> f, string reason)
            => log.Add(new List<object> { "runOnServer", KitShared.Get(f, "fieldId"), reason });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void FinishCombat(Func<Dictionary<string, object>, Dictionary<string, object>> resultOf)
            => log.Add(new List<object>
            {
                "finishCombat",
                Fields.Select(f => (object)(resultOf(f) != null ? "y" : "n")).ToList(),
            });
        public void FinishUniteClient() => log.Add(new List<object> { "finishUniteClient" });
        public void FinishFinal(bool hidden, Func<Dictionary<string, object>, Dictionary<string, object>> resultOf)
            => log.Add(new List<object>
            {
                "finishFinal", hidden,
                Fields.Select(f => (object)(resultOf(f) != null ? "y" : "n")).ToList(),
            });

        public string Phase { get; set; } = "";
    }

    static void CompareMatchClientCombatSched(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Field(string id, string kind, List<string> players,
            double startAt = 0, object endGt = null, Dictionary<string, object> result = null,
            bool done = false, double timeLimit = 90, Dictionary<string, object> bossBy = null)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true, ["fieldId"] = id, ["kind"] = kind, ["players"] = players.Cast<object>().ToList(),
                ["battleId"] = "b." + id, ["battle"] = null, ["live"] = true, ["done"] = done,
                ["mode"] = null, ["authority"] = null, ["startAt"] = startAt,
                ["result"] = result, ["resultSource"] = null, ["timeline"] = null, ["endGt"] = endGt,
                ["progress"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["gt"] = 0.0, ["killed"] = 0.0, ["total"] = 3.0, ["leaks"] = 0.0,
                    ["resolved"] = null, ["done"] = false,
                },
                ["lastProgressAt"] = 0.0, ["bossAcked"] = 0.0,
                ["bossBy"] = bossBy ?? new Dictionary<string, object>(StringComparer.Ordinal),
                ["lpAcked"] = 0.0, ["lpCum"] = 0.0,
                ["deadlineTimer"] = null, ["doneTimer"] = null, ["waitTimer"] = null,
                ["spec"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["timeLimit"] = timeLimit },
            };

        object Summary(Dictionary<string, object> f)
        {
            var result = KitShared.Get(f, "result") as Dictionary<string, object>;
            Dictionary<string, object> resultSum = null;
            if (result != null)
            {
                var perPlayer = KitShared.Get(result, "perPlayer") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                resultSum = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["keys"] = result.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                    ["time"] = KitShared.Get(result, "time"),
                    ["perPlayer"] = perPlayer.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                };
            }
            object Timer(object v) => v is CcSchedTimer t ? t.id : null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["mode"] = KitShared.Get(f, "mode"),
                ["authority"] = KitShared.Get(f, "authority"),
                ["done"] = Json.Truthy(KitShared.Get(f, "done")),
                ["live"] = Json.Truthy(KitShared.Get(f, "live")),
                ["startAt"] = KitShared.Get(f, "startAt"),
                ["lastProgressAt"] = KitShared.Get(f, "lastProgressAt"),
                ["result"] = resultSum,
                ["progressDone"] = Json.Truthy(KitShared.Get(KitShared.Get(f, "progress") as Dictionary<string, object>, "done")),
                ["timers"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["deadline"] = Timer(KitShared.Get(f, "deadlineTimer")),
                    ["done"] = Timer(KitShared.Get(f, "doneTimer")),
                    ["wait"] = Timer(KitShared.Get(f, "waitTimer")),
                    ["slice"] = Timer(KitShared.Get(f, "sliceTimer")),
                    ["verify"] = Timer(KitShared.Get(f, "verifyTimer")),
                },
                ["job"] = KitShared.Get(f, "job"),
                ["rearmDeadline"] = KitShared.Get(f, "rearmDeadline"),
                ["rearmRelease"] = KitShared.Get(f, "rearmRelease"),
            };
        }

        List<object> Timers(CcSchedHost h)
            => h.timers.Select(t =>
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = t.id };
                if (double.IsNaN(t.delay)) d["delay"] = "cancel";
                else { d["delay"] = t.delay; d["fn"] = new Dictionary<string, object>(StringComparer.Ordinal); }
                return (object)d;
            }).ToList();

        MatchPlayerState Ps(string id, int seat, bool bot = false)
            => new MatchPlayerState { playerId = id, seat = seat, isBot = bot, connected = true, left = false };

        // ---- _launch / _assignClient / _armDeadline -----------------------------------------------------------------
        {
            var h = new CcSchedHost { now = 1000 };
            foreach (var ps in new[] { Ps("p0", 0), Ps("p1", 1, true), Ps("p2", 2, true), Ps("p3", 3) })
                h.Players[ps.playerId] = ps;
            var fields = new List<Dictionary<string, object>>
            {
                Field("n1", "normal", new List<string> { "p0", "p1" }),
                Field("u1", "unite", new List<string> { "p2" }),
                Field("b1", "boss", new List<string> { "p3" }, timeLimit: 120),
            };
            MatchClientCombat.Launch(h, fields);
            got["launch.fields"] = fields.Select(Summary).ToList();
            got["launch.timers"] = Timers(h);
            var dl = h.timers.FirstOrDefault(t => t.delay == 60000);
            dl?.action();
            got["launch.log"] = h.log;
        }

        // ---- 暂停时的 _assignClient ---------------------------------------------------------------------------------
        {
            var h = new CcSchedHost { now = 2000, Paused = true };
            h.Players["p0"] = Ps("p0", 0);
            var fields = new List<Dictionary<string, object>> { Field("n2", "normal", new List<string> { "p0" }) };
            MatchClientCombat.Launch(h, fields);
            got["paused.fields"] = fields.Select(Summary).ToList();
            got["paused.timers"] = Timers(h);
            got["paused.log"] = h.log;
        }

        // ---- _armRelease --------------------------------------------------------------------------------------------
        {
            var h = new CcSchedHost { now = 5000 };
            h.Players["p0"] = Ps("p0", 0);
            var r1 = Field("r1", "normal", new List<string> { "p0" }, startAt: 1000, endGt: 12.0,
                result: KitShared.M("time", 12.0, "perPlayer", KitShared.M("p0", KitShared.M())));
            var r2 = Field("r2", "normal", new List<string> { "p0" }, startAt: 1000);
            var r3 = Field("r3", "normal", new List<string> { "p0" }, startAt: 1000, endGt: 4.0,
                result: KitShared.M("time", 4.0, "perPlayer", KitShared.M()), done: true);
            var fields = new List<Dictionary<string, object>> { r1, r2, r3 };
            h.Fields = fields;
            foreach (var f in fields) MatchClientCombat.ArmRelease(h, f);
            got["release.timers"] = Timers(h);
            got["release.fields"] = fields.Select(Summary).ToList();
            var t = h.timers.FirstOrDefault(x => x.delay == 2000);
            t?.action();
            got["release.after"] = fields.Select(Summary).ToList();

            var inst = new CcSchedHost { now = 5000, InstantScheduler = true };
            inst.Players["p0"] = Ps("p0", 0);
            inst.Fields = new List<Dictionary<string, object>> { r1 };
            MatchClientCombat.ArmRelease(inst, r1);
            got["release.instant"] = Timers(inst);
        }

        // ---- _fieldDone（缺战果时补合成结果） -----------------------------------------------------------------------
        {
            var h = new CcSchedHost { now = 3000 };
            h.Players["p0"] = Ps("p0", 0);
            var d1 = Field("d1", "normal", new List<string> { "p0" }, bossBy: KitShared.M("p0", 30.0));
            h.Fields = new List<Dictionary<string, object>> { d1 };
            MatchClientCombat.FieldDone(h, d1);
            got["done.field"] = Summary(d1);
            got["done.log"] = h.log;
        }

        // ---- _maybeFieldsDone 的阶段分派 ----------------------------------------------------------------------------
        Dictionary<string, object> DoneField(string id, string kind)
            => Field(id, kind, new List<string> { "p0" }, done: true, result: KitShared.M("time", 1.0));
        var maybeCases = new (string phase, List<Dictionary<string, object>> fields)[]
        {
            ("COMBAT", new List<Dictionary<string, object>> { DoneField("c1", "normal"), DoneField("c2", "normal") }),
            ("UNITE", new List<Dictionary<string, object>> { DoneField("u1", "unite") }),
            ("FINAL_ASSAULT", new List<Dictionary<string, object>> { DoneField("f1", "boss") }),
            ("HIDDEN_CORE", new List<Dictionary<string, object>> { DoneField("h1", "hidden") }),
            ("COMBAT", new List<Dictionary<string, object>>
            {
                DoneField("c3", "normal"), Field("c4", "normal", new List<string> { "p0" }),
            }),
            ("COMBAT", new List<Dictionary<string, object>>
            {
                DoneField("c5", "normal"),
                new Dictionary<string, object>(DoneField("x6", "normal"), StringComparer.Ordinal) { ["cc"] = false },
            }),
            ("COMBAT", new List<Dictionary<string, object>>()),
        };
        for (int i = 0; i < maybeCases.Length; i++)
        {
            var c = maybeCases[i];
            var h = new CcSchedHost { Phase = c.phase, Fields = c.fields };
            h.Players["p0"] = Ps("p0", 0);
            MatchClientCombat.MaybeFieldsDone(h);
            got["maybe." + i] = h.log;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchccsched." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchccsched." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchccsched 对拍 " + n + " 项");
    }
}

