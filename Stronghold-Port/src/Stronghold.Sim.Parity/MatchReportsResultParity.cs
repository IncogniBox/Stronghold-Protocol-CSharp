// Stronghold.Sim.Parity / MatchReportsResultParity.cs
//
// server/match/match/reports.js 的 `_onResult`（b.result 的校验 / 可信度 / 接管分派）对拍（第 579 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class ReportsPool : IMatchBossPool
    {
        public double hp;
        public readonly List<object> dmg = new List<object>();
        public double Hp => hp;
        public double MaxHp => hp;
        public Dictionary<string, double> ByPlayer { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, LeaderPoolRow> Ops { get; } = new Dictionary<string, LeaderPoolRow>(StringComparer.Ordinal);
        public double Damage(string pid, double amount)
        {
            dmg.Add(new List<object> { pid, amount });
            return amount;
        }
    }

    sealed class ReportsResultHost : IMatchReportsResultHost
    {
        public IMatchGameData Gd { get; set; }
        public bool ClientCombat { get; set; } = true;
        public List<Dictionary<string, object>> Fields { get; set; } = new List<Dictionary<string, object>>();
        public bool RequireCs { get; set; }
        public string Cs { get; set; } = "csmatch000";
        public string RoomCode => "R1";
        public string FinalEnding { get; set; }
        public IMatchBossPool BossPool { get; set; }
        public double now;
        public double Now() => now;
        public double ClockNow() => 6250;
        public double GameSpeed => 2;
        public readonly List<object> log = new List<object>();
        public readonly List<string> warns = new List<string>();
        public int rejected;

        public void CreditBoss(Dictionary<string, object> f, object cum, object by, object ops = null)
            => log.Add(new List<object> { "creditBoss", KitShared.Get(f, "fieldId"), cum ?? null, by ?? null });
        public void CreditLp(Dictionary<string, object> f, object leaks, bool cumulative)
            => log.Add(new List<object> { "creditLp", KitShared.Get(f, "fieldId"), leaks ?? null, cumulative });
        public void NoteLeaksBy(Dictionary<string, object> f, object leaksBy)
            => log.Add(new List<object> { "noteLeaksBy", KitShared.Get(f, "fieldId"), leaksBy ?? null });
        public void CheckFinalEnd() => log.Add(new List<object> { "checkFinalEnd" });
        public void BroadcastPool(bool force) => log.Add(new List<object> { "broadcastPool", force });
        public void BossPublic() => log.Add(new List<object> { "bossPublic" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void Warn(string message) => log.Add(new List<object> { "warn", message });
        public void CountRejected() => rejected++;
        public void FieldDone(Dictionary<string, object> f)
        {
            f["done"] = true;
            log.Add(new List<object> { "fieldDone", KitShared.Get(f, "fieldId") });
        }
        public void BossHandover(Dictionary<string, object> f, string why, bool demote)
            => log.Add(new List<object> { "bossHandover", KitShared.Get(f, "fieldId"), why, demote });
        public void RunOnServer(Dictionary<string, object> f, string reason)
            => log.Add(new List<object> { "runOnServer", KitShared.Get(f, "fieldId"), reason });
        public void VerifyResult(Dictionary<string, object> f, Dictionary<string, object> result,
            Action<Dictionary<string, object>> accept)
        {
            log.Add(new List<object> { "verify", KitShared.Get(f, "fieldId"), KitShared.Get(result, "reason") });
            accept(result);
        }
    }

    static void CompareMatchReportsResult(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        Dictionary<string, object> Spec(string kind) => KitShared.M(
            "v", 1.0, "kind", kind, "modeId", "mode_multi_hard", "round", 1.0, "timeLimit", 60.0, "seed", 42.0,
            "players", KitShared.L(KitShared.M("playerId", "p0", "units", KitShared.L())),
            "spawns", KitShared.L(), "routes", KitShared.L(),
            "flags", KitShared.M("layerGainsEnabled", true));

        Dictionary<string, object> Result(string reason = "forced") => KitShared.M(
            "time", 10.0, "reason", reason,
            "perPlayer", KitShared.M("p0", KitShared.M(
                "killed", 0.0, "total", 0.0, "leaked", KitShared.L(), "perfect", true,
                "layerGains", KitShared.M(), "coins", 0.0, "bossDamage", 120.0)));

        Dictionary<string, object> Field(string id, string kind, bool done = false,
            Dictionary<string, object> held = null, string mode = "client", string authority = "p0",
            Dictionary<string, object> bossBy = null)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true, ["fieldId"] = id, ["kind"] = kind, ["players"] = new List<object> { "p0" },
                ["battleId"] = "b." + id, ["battle"] = null, ["live"] = true, ["done"] = done,
                ["mode"] = mode, ["authority"] = authority,
                ["startAt"] = 0.0, ["result"] = null, ["resultSource"] = null, ["timeline"] = null, ["endGt"] = null,
                ["progress"] = KitShared.M("gt", 0.0, "killed", 0.0, "total", 3.0, "leaks", 0.0, "resolved", null),
                ["lastProgressAt"] = 0.0, ["bossAcked"] = 0.0,
                ["bossBy"] = bossBy ?? new Dictionary<string, object>(StringComparer.Ordinal),
                ["lpAcked"] = 0.0, ["lpCum"] = 0.0,
                ["heldResult"] = held, ["bossReported"] = null, ["verifyJob"] = null,
                ["deadlineTimer"] = null, ["doneTimer"] = null, ["waitTimer"] = null,
                ["spec"] = Spec(kind),
            };

        object ResSum(Dictionary<string, object> res)
        {
            if (res == null) return null;
            var perPlayer = KitShared.Get(res, "perPlayer") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var pp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in perPlayer)
            {
                var v = kv.Value as Dictionary<string, object>;
                pp[kv.Key] = KitShared.M(
                    "bossDamage", v != null && v.ContainsKey("bossDamage") ? v["bossDamage"] : null,
                    "killed", KitShared.Get(v, "killed"),
                    "total", KitShared.Get(v, "total"));
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["keys"] = res.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                ["reason"] = KitShared.Get(res, "reason"),
                ["time"] = KitShared.Get(res, "time"),
                ["perPlayer"] = pp,
            };
        }

        var ps = new MatchPlayerState { playerId = "p0", seat = 0, connected = true };

        var cases = new List<(bool clientCombat, bool requireCs, string msgCs, string finalEnding, double? poolHp,
            Dictionary<string, object> field, Dictionary<string, object> result)>
        {
            (false, false, null, null, null, Field("n1", "normal"), Result()),
            (true, false, null, null, null, null, Result()),
            (true, false, null, null, null, Field("n1", "normal", done: true), Result()),
            (true, false, null, null, null, Field("n1", "normal", held: Result()), Result()),
            (true, false, null, null, null, Field("n1", "normal", mode: "server"), Result()),
            (true, false, null, null, null, Field("n1", "normal", authority: "p9"), Result()),
            (true, true, null, null, null, Field("n1", "normal"), Result()),
            (true, true, "othercontent1", null, null, Field("n1", "normal"), Result()),
            (true, true, "csmatch000", null, null, Field("n1", "normal"), Result()),
            (true, false, null, null, null, Field("n1", "normal"), Result("bogus")),
            (true, false, null, null, null, Field("b1", "boss"), Result("bogus")),
            (true, false, null, "forced", null, Field("b1", "boss"), Result("bogus")),
            (true, false, null, null, null, Field("n1", "normal"), Result()),
            (true, false, null, null, 0, Field("b1", "boss", bossBy: KitShared.M("p0", 0.0)), Result("cleared")),
            (true, false, null, "other", 0.5, Field("b1", "boss"), Result("cleared")),
            (true, false, null, null, 100, Field("b1", "boss"), Result("cleared")),
            (true, false, null, null, 500, Field("b1", "boss"), Result("cleared")),
            (true, false, null, "forced", 500, Field("b1", "boss"), Result("cleared")),
        };

        for (int i = 0; i < cases.Count; i++)
        {
            var c = cases[i];
            var host = new ReportsResultHost
            {
                Gd = gd,
                ClientCombat = c.clientCombat,
                RequireCs = c.requireCs,
                FinalEnding = c.finalEnding,
                Fields = c.field != null
                    ? new List<Dictionary<string, object>> { c.field }
                    : new List<Dictionary<string, object>>(),
            };
            ReportsPool pool = null;
            if (c.poolHp.HasValue) { pool = new ReportsPool { hp = c.poolHp.Value }; host.BossPool = pool; }
            var msg = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["battleId"] = c.field != null ? c.field["battleId"] : "b.zz",
                ["result"] = c.result,
            };
            if (c.msgCs != null) msg["cs"] = c.msgCs;
            var ret = MatchReports.OnResult(host, ps, msg);
            got["result." + i] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ret"] = ret,
                ["log"] = host.log,
                ["rejected"] = (double)host.rejected,
                ["done"] = c.field != null && Json.Truthy(c.field["done"]),
                ["resultSource"] = c.field != null ? c.field["resultSource"] : null,
                ["held"] = c.field != null && KitShared.Get(c.field, "heldResult") != null,
                ["result"] = c.field != null ? ResSum(KitShared.Get(c.field, "result") as Dictionary<string, object>) : null,
                ["poolDmg"] = c.poolHp.HasValue ? pool.dmg : null,
            };
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchreportsresult." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchreportsresult." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchreportsresult 对拍 " + n + " 项");
    }
}
