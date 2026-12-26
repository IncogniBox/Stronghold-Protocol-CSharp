// Stronghold.Sim.Parity / SettleParity.cs
//
// screens/settle.js 的纯逻辑对拍：levelOf / dayKey / dailyPointsFor / levelProgress / opLevel / aceOf /
// fmtDuration / fmtDate（自身行与玩法插件判定走已移植的 Stats）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSettle(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            switch (name)
            {
                case "level":
                {
                    object milestones = FromJson(spec.GetProperty("milestones"));
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                        outs.Add(Settle.LevelOf(FromJson(e.GetProperty("total")), milestones));
                    break;
                }
                case "day":
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                    {
                        var o = FromJson(e) as Dictionary<string, object>;
                        outs.Add(Settle.DayKey((double)o["ts"], (double)o["reset"]));
                    }
                    break;
                case "points":
                {
                    object table = FromJson(spec.GetProperty("table"));
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                        outs.Add(Settle.DailyPointsFor(FromJson(e), table));
                    break;
                }
                case "progress":
                {
                    var records = FromJson(spec.GetProperty("records")) as List<object>;
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                    {
                        var caseRecords = e.TryGetProperty("records", out var rr)
                            ? FromJson(rr) as List<object>
                            : records;
                        outs.Add(Settle.LevelProgress(caseRecords, FromJson(e.GetProperty("opts")) as Dictionary<string, object>));
                    }
                    break;
                }
                case "oplevel":
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                        outs.Add(Settle.OpLevel(FromJson(e)));
                    break;
                case "ace":
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                        outs.Add(Settle.AceOf(FromJson(e)));
                    break;
                case "dur":
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                        outs.Add(Settle.FmtDuration(FromJson(e), ToastT));
                    break;
                case "date":
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                        outs.Add(Settle.FmtDate(FromJson(e)));
                    break;
                case "intro":
                    CheckStr("settle intro", Canon(Settle.INTRO_MS), c.GetProperty("out").GetString());
                    n++;
                    continue;
                case "row":
                    foreach (var e in spec.GetProperty("cases").EnumerateArray())
                        outs.Add(Settle.RowCleared(FromJson(e[0]), FromJson(e[1]), e[2].GetBoolean()));
                    break;
            }
            CheckStr("settle " + name, Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("settle 对拍 " + n + " 项");
        return n;
    }
}
