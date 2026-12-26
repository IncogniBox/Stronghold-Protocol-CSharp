// Stronghold.Sim.Parity / RecordsLocalParity.cs
//
// screens/records.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareRecordsLocal(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var last = new List<object>();
            foreach (var list in spec.GetProperty("recordLists").EnumerateArray())
                last.Add(RecordsLocal.LastLocalRecord(FromJson(list)));

            var locals = new List<object>();
            foreach (var rec in spec.GetProperty("locals").EnumerateArray())
                locals.Add(RecordsLocal.FromLocal(FromJson(rec) as Dictionary<string, object>));

            var fmt = new List<object>();
            foreach (var v in spec.GetProperty("fmtValues").EnumerateArray()) fmt.Add(RecordsLocal.Fmt(FromJson(v)));

            var stats = new List<object>();
            foreach (var p in spec.GetProperty("statPlayers").EnumerateArray())
            {
                var player = FromJson(p) as Dictionary<string, object>;
                var row = new List<object>();
                foreach (var key in new[] { "dmgDealt", "damageSharePct", "bossDamage", "activatedLayers", "buys",
                             "refreshes", "merges", "itemsEquipped", "gold" })
                    row.Add(RecordsLocal.StatValue(player, key));
                stats.Add(row);
            }

            var blocks = new List<object>();
            foreach (var p in spec.GetProperty("blocks").EnumerateArray())
            {
                var player = FromJson(p) as Dictionary<string, object>;
                var row = new List<object>();
                foreach (var own in spec.GetProperty("own").EnumerateArray())
                    row.Add(RecordsLocal.PlayerBlock(player, own.GetBoolean()));
                blocks.Add(row);
            }

            var metas = new List<object>();
            foreach (var rec in spec.GetProperty("metas").EnumerateArray())
                metas.Add(RecordsLocal.MetaParts(FromJson(rec) as Dictionary<string, object>));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["last"] = last, ["locals"] = locals, ["fmt"] = fmt, ["stats"] = stats,
                ["labels"] = new List<object> { "造成伤害", "输出占比", "领袖伤害", "盟约层数", "买卡次数", "刷新次数",
                    "晋升次数", "配发装备", "消耗资金" },
                ["blocks"] = blocks, ["metas"] = metas,
            };
            CheckStr("recordslocal", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("recordslocal 对拍 " + n + " 项");
        return n;
    }
}
