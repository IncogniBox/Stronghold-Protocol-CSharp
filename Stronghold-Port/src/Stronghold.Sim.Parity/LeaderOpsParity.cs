// Stronghold.Sim.Parity / LeaderOpsParity.cs
//
// 0.4 `shared/leaderOps.js` + `server/match/leaderRank.js` 的纯函数对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> LeaderRowsToObjects(List<LeaderOpRow> rows)
    {
        if (rows == null) return null;
        return rows.Select(r => (object)KitShared.M(
            "uid", r.uid, "pid", r.pid, "chess", r.chess, "tier", r.tier, "dmg", r.dmg)).ToList();
    }

    static int CompareLeaderOps(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var got = new List<object>();
            foreach (var row in spec.EnumerateArray())
            {
                object label = FromJson(row[0]);
                var input = row[1];
                object outp;
                if (name == "leaderops.rows")
                {
                    var raw = input.ValueKind == JsonValueKind.Null ? null : FromJson(input);
                    outp = LeaderRowsToObjects(LeaderOps.Rows(raw));
                }
                else if (name == "leaderrank.parts")
                {
                    var ops = LeaderRank.FromObjects(FromJson(input.GetProperty("ops")));
                    var players = (FromJson(input.GetProperty("players")) as List<object> ?? new List<object>())
                        .OfType<string>().ToList();
                    var caps = FromJson(input.GetProperty("caps")) as Dictionary<string, object>;
                    var parts = LeaderRank.ClientPartsForField(ops, players, pid =>
                        caps != null && caps.TryGetValue(pid, out var cv) && cv is double cd ? cd : 0);
                    outp = parts.Select(r => (object)KitShared.M(
                        "uid", r.uid, "pid", r.pid, "chess", r.chess, "tier", r.tier, "dmg", r.dmg)).ToList();
                }
                else
                {
                    var ops = LeaderRank.FromObjects(FromJson(input.GetProperty("ops")));
                    var pool = new Dictionary<string, LeaderPoolRow>(StringComparer.Ordinal);
                    foreach (var r in ops)
                        pool[LeaderRank.RowKey(r.pid, r.uid)] = new LeaderPoolRow
                        { pid = r.pid, uid = r.uid, chess = r.chess, tier = r.tier, dmg = r.dmg };
                    var seats = FromJson(input.GetProperty("seats")) as Dictionary<string, object>;
                    outp = LeaderRank.LeaderTopRows(pool, pid =>
                            seats != null && seats.TryGetValue(pid, out var sv)
                                ? MatchBoard.JsNumber(sv) : 1e9)
                        .Cast<object>().ToList();
                }
                got.Add(new List<object> { label, outp });
            }
            CheckStr("leaderops." + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("leaderops 对拍 " + n + " 项");
        return n;
    }
}
