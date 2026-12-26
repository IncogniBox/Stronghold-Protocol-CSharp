// Stronghold.Sim.Parity / PromoteParity.cs
//
// public/js/render/promote.js 的对拍：合成时新精英 uid → 被吞掉的普通复制体（含两个 baseId、已存在精英、
// 非棋子、金色复制体、空上一状态、非精英新棋子等边界）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<PrepEntry> PrepList(JsonElement arr)
    {
        var list = new List<PrepEntry>();
        foreach (var e in arr.EnumerateArray())
        {
            var piece = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = e[2].GetString(), ["id"] = e[3].GetString(),
            };
            if (e[4].GetBoolean()) piece["golden"] = true;
            list.Add(new PrepEntry { uid = e[0].GetDouble(), area = e[1].GetString(), piece = piece });
        }
        return list;
    }

    static void ComparePromote(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "promote.of") { Fail("promote: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var chess = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("chess").EnumerateObject())
            {
                var rec = (Dictionary<string, object>)FromJson(p.Value);
                chess[p.Name] = rec;
            }
            Func<string, Dictionary<string, object>> chessOf = id => id != null && chess.TryGetValue(id, out var r) ? r : null;

            var cases = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var prev = PrepList(cs.GetProperty("prev"));
                var next = PrepList(cs.GetProperty("next"));
                var got = Promote.PromotionsOf(prev, next, chessOf);
                var pairs = new List<object>();
                foreach (var kv in got.OrderBy(k => k.Key))
                {
                    var copies = new List<object>();
                    foreach (var e in kv.Value)
                        copies.Add(new List<object>
                        {
                            e.uid, e.area,
                            e.piece.TryGetValue("kind", out var kd) ? kd : null,
                            e.piece.TryGetValue("id", out var idv) ? idv : null,
                            e.piece.TryGetValue("golden", out var gv) && gv is bool gb && gb,
                        });
                    pairs.Add(new List<object> { kv.Key, copies });
                }
                cases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(), ["out"] = pairs,
                });
            }
            var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases };
            CheckStr("promote " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("promote: " + n + " 项");
    }
}
