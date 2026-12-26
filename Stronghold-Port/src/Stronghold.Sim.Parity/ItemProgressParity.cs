// Stronghold.Sim.Parity / ItemProgressParity.cs
//
// 上游 0.4 `server/match/itemProgress.js` 的对拍：`itemProgress` / `equippedItemProgress`。
// 只认数字计数器（数字字符串不算）；params.count 缺失 / 非数字按 8，最小 1。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareItemProgress(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var items = FromJson(spec.GetProperty("items")) as Dictionary<string, object>;
            Dictionary<string, object> ItemOf(string id)
                => id != null && items != null && items.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;

            var singles = new List<object>();
            foreach (var cs in spec.GetProperty("singles").EnumerateArray())
            {
                var item = FromJson(cs.GetProperty("item")) as Dictionary<string, object>;
                var counters = FromJson(cs.GetProperty("counters")) as Dictionary<string, object>;
                object uid = item != null && item.TryGetValue("uid", out var u) ? u : null;
                string id = item != null && item.TryGetValue("id", out var i) ? i as string : null;
                singles.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(),
                    ["out"] = MatchViewPrep.ItemProgressOf(ItemOf(id), counters, uid),
                });
            }

            var equipped = new List<object>();
            foreach (var cs in spec.GetProperty("equipped").EnumerateArray())
            {
                var piece = FromJson(cs.GetProperty("piece")) as Dictionary<string, object>;
                var counters = FromJson(cs.GetProperty("counters")) as Dictionary<string, object>;
                equipped.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(),
                    ["out"] = MatchViewPrep.EquippedItemProgressOf(piece, ItemOf, counters),
                });
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["singles"] = singles, ["equipped"] = equipped };
            CheckStr("itemprogress", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("itemprogress 对拍 " + n + " 项");
        return n;
    }
}
