// Stronghold.Sim.Parity / MatchReportsParity.cs
//
// server/match/match/reports.js 的 `_onProgress` 与 `_bossResultDamage` 对拍（第 578 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class ReportsHost : IMatchReportsHost
    {
        public bool ClientCombat { get; set; } = true;
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public double now = 7000;
        public double Now() => now;
        public readonly List<object> log = new List<object>();

        static object OrNull(object v) => v ?? null;

        public void CreditBoss(Dictionary<string, object> f, object cum, object by, object ops = null)
            => log.Add(new List<object> { "creditBoss", KitShared.Get(f, "fieldId"), OrNull(cum), OrNull(by) });
        public void CreditLp(Dictionary<string, object> f, object leaks, bool cumulative)
            => log.Add(new List<object> { "creditLp", KitShared.Get(f, "fieldId"), OrNull(leaks), cumulative });
        public void NoteLeaksBy(Dictionary<string, object> f, object leaksBy)
            => log.Add(new List<object> { "noteLeaksBy", KitShared.Get(f, "fieldId"), OrNull(leaksBy) });
        public void CheckFinalEnd() => log.Add(new List<object> { "checkFinalEnd" });
        public void BroadcastPool(bool force) => log.Add(new List<object> { "broadcastPool", force });
        public void BossPublic() => log.Add(new List<object> { "bossPublic" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
    }

    static void CompareMatchReports(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Progress(double gt = 0, double killed = 0, double total = 3, double leaks = 0,
            object resolved = null, Dictionary<string, object> left = null)
        {
            var p = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gt"] = gt, ["killed"] = killed, ["total"] = total, ["leaks"] = leaks, ["resolved"] = resolved,
            };
            if (left != null) p["left"] = left;
            return p;
        }

        Dictionary<string, object> Field(string id, string kind, List<string> players,
            bool done = false, string mode = "client", string authority = null,
            Dictionary<string, object> progress = null, Dictionary<string, object> bossBy = null)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true, ["fieldId"] = id, ["kind"] = kind, ["players"] = players.Cast<object>().ToList(),
                ["battleId"] = "b." + id, ["battle"] = null, ["live"] = true, ["done"] = done,
                ["mode"] = mode, ["authority"] = authority ?? (players.Count > 0 ? players[0] : null),
                ["startAt"] = 0.0, ["result"] = null, ["resultSource"] = null, ["timeline"] = null, ["endGt"] = null,
                ["progress"] = progress ?? Progress(),
                ["lastProgressAt"] = 0.0, ["bossAcked"] = 0.0,
                ["bossBy"] = bossBy ?? new Dictionary<string, object>(StringComparer.Ordinal),
                ["lpAcked"] = 0.0, ["lpCum"] = 0.0,
                ["deadlineTimer"] = null, ["doneTimer"] = null, ["waitTimer"] = null,
                ["spec"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["timeLimit"] = 90.0,
                    ["spawns"] = new List<object> { new Dictionary<string, object>(StringComparer.Ordinal), new Dictionary<string, object>(StringComparer.Ordinal) },
                },
            };

        object ProgressOf(Dictionary<string, object> f)
        {
            var p = KitShared.Get(f, "progress") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gt"] = KitShared.Get(p, "gt"),
                ["killed"] = KitShared.Get(p, "killed"),
                ["total"] = KitShared.Get(p, "total"),
                ["leaks"] = KitShared.Get(p, "leaks"),
                ["resolved"] = p.ContainsKey("resolved") ? p["resolved"] : null,
                ["left"] = p.ContainsKey("left") ? p["left"] : null,
                ["lastProgressAt"] = KitShared.Get(f, "lastProgressAt"),
            };
        }

        Dictionary<string, object> Msg(string battleId, double? gt = null, double? total = null, double? killed = null,
            object resolved = null, bool hasResolved = false, object leaks = null, object left = null,
            object bossDmg = null, object by = null, object leaksBy = null)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["battleId"] = battleId };
            if (gt.HasValue) d["gt"] = gt.Value;
            if (total.HasValue) d["total"] = total.Value;
            if (killed.HasValue) d["killed"] = killed.Value;
            if (hasResolved) d["resolved"] = resolved;
            if (leaks != null) d["leaks"] = leaks;
            if (left != null) d["left"] = left;
            if (bossDmg != null) d["bossDmg"] = bossDmg;
            if (by != null) d["by"] = by;
            if (leaksBy != null) d["leaksBy"] = leaksBy;
            return d;
        }

        var ps = new MatchPlayerState { playerId = "p0", seat = 0, connected = true };

        var cases = new (string name, bool clientCombat, Dictionary<string, object> field, Dictionary<string, object> msg)[]
        {
            ("serverRun", false, Field("n1", "normal", new List<string> { "p0" }), Msg("b.n1", 3)),
            ("missing", true, null, Msg("b.zz", 3)),
            ("staleBattle", true, Field("n1", "normal", new List<string> { "p0" }), Msg("b.other", 3)),
            ("done", true, Field("n1", "normal", new List<string> { "p0" }, done: true), Msg("b.n1", 3, 9)),
            ("serverMode", true, Field("n1", "normal", new List<string> { "p0" }, mode: "server"), Msg("b.n1", 3)),
            ("notAuthority", true, Field("n1", "normal", new List<string> { "p0" }, authority: "p1"), Msg("b.n1", 3)),
            ("normal", true, Field("n1", "normal", new List<string> { "p0" }),
                Msg("b.n1", 12.5, 50, 20, 7.0, true, 2.0)),
            ("clamp", true, Field("n2", "normal", new List<string> { "p0" },
                    progress: Progress(3700, 5, 800, 0)),
                Msg("b.n2", 99999, 9999, 5000, leaks: 1.0)),
            ("resolvedFloor", true, Field("n3", "normal", new List<string> { "p0" }),
                Msg("b.n3", 1, 3, 1, -5.0, true)),
            ("resolvedCeil", true, Field("n4", "normal", new List<string> { "p0" }),
                Msg("b.n4", 1, 3, 1, 200000.0, true)),
            ("resolvedFraction", true, Field("n5", "normal", new List<string> { "p0" }),
                Msg("b.n5", 1, 3, 1, 2.5, true)),
            ("uniteLeft", true, Field("u1", "unite", new List<string> { "p0" }),
                Msg("b.u1", 4, 6, 2, leaks: 3.0, left: KitShared.M("p0", 3.0, "p1", 0.0))),
            ("uniteNullLeft", true, Field("u2", "unite", new List<string> { "p0" },
                    progress: Progress(0, 0, 3, 0, null, KitShared.M("p0", 2.0))),
                Msg("b.u2", 2, 3, 1)),
            ("boss", true, Field("b1", "boss", new List<string> { "p0" }, bossBy: KitShared.M("p0", 4.0)),
                Msg("b.b1", 30, 12, 6, leaks: 5.0, bossDmg: 120.0, by: KitShared.M("p0", 120.0),
                    leaksBy: KitShared.M("p1", 2.0))),
            ("hidden", true, Field("h1", "hidden", new List<string> { "p0" }), Msg("b.h1", 8, 9, 1)),
        };

        for (int i = 0; i < cases.Length; i++)
        {
            var c = cases[i];
            var host = new ReportsHost
            {
                ClientCombat = c.clientCombat,
                Fields = c.field != null
                    ? new List<Dictionary<string, object>> { c.field }
                    : new List<Dictionary<string, object>>(),
            };
            var ret = MatchReports.OnProgress(host, ps, c.msg);
            got["progress." + i] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ret"] = ret,
                ["log"] = host.log,
                ["progress"] = c.field != null ? ProgressOf(c.field) : null,
            };
        }

        var dmgCases = new (List<string> players, Dictionary<string, object> bossBy, Dictionary<string, object> perPlayer)[]
        {
            (new List<string> { "p0", "p1" }, KitShared.M("p0", 30.0, "p1", 0.0),
                KitShared.M("p0", KitShared.M("bossDamage", 10.0), "p1", KitShared.M("bossDamage", 7.0))),
            (new List<string> { "p0", "p1" }, KitShared.M("p0", 30.0),
                KitShared.M("p0", KitShared.M(), "p1", KitShared.M())),
            (new List<string> { "p0" }, KitShared.M("p0", 12.0), KitShared.M()),
        };
        for (int i = 0; i < dmgCases.Length; i++)
        {
            var c = dmgCases[i];
            var f = Field("b" + i, "boss", c.players, bossBy: c.bossBy);
            var result = KitShared.M("perPlayer", c.perPlayer);
            MatchReports.BossResultDamage(f, result);
            got["bossDamage." + i] = c.perPlayer;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchreports." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchreports." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchreports 对拍 " + n + " 项");
    }
}
