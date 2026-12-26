// Stronghold.Sim.Parity / MatchInfoParity.cs
//
// public/js/ui/matchInfo.js 的 matchInfoModel 对拍：5 组 pub × 4 组 mode × 3 组 priv × 2 组 diyData。
// 脚本顺序与 tools/dump-matchinfo.mjs 一致（pub → mode → priv → diyData 四层嵌套）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareMatchInfo(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chessTable = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            object Chess(object id) => id != null && chessTable.TryGetValue(DataUtils.JsString(id), out var v) ? v : null;

            var bonds = (List<object>)FromJson(spec.GetProperty("bonds"));
            var pubs = spec.GetProperty("pubs").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(x)).ToList();
            var modes = spec.GetProperty("modes").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(x)).ToList();
            var privs = spec.GetProperty("privs").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(x)).ToList();
            var diyData = spec.GetProperty("diyData").EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(x)).ToList();
            var probes = spec.GetProperty("probes").EnumerateArray().Select(x => x.GetString()).ToList();

            var outList = new List<object>();
            object BondId(object b) => b is Dictionary<string, object> d && d.TryGetValue("bondId", out var v) ? v : null;
            foreach (var pub in pubs)
                foreach (var mode in modes)
                    foreach (var priv in privs)
                        foreach (var dd in diyData)
                        {
                            var m = MatchInfo.Model(pub, bonds, Chess, mode, priv, dd);
                            var sortedDrawn = m.sets.Drawn.Items.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
                            var sortedOff = m.sets.Off.Items.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
                            outList.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["drawn"] = sortedDrawn,
                                ["off"] = sortedOff,
                                ["state"] = probes.Select(p => (object)m.stateOf(p)).ToList(),
                                ["bonds"] = m.bonds.Select(BondId).ToList(),
                                ["core"] = m.core.Select(BondId).ToList(),
                                ["addon"] = m.addon.Select(BondId).ToList(),
                                ["banned"] = m.banned,
                                ["perBond"] = m.perBond.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                                ["diyBanned"] = m.diyBanned.Cast<object>().ToList(),
                            });
                        }

            var outs = outList;
            CheckStr("matchinfo", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("match info pure: " + n + " 项");
        return n;
    }
}
