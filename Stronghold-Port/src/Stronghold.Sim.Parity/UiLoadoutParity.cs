// Stronghold.Sim.Parity / UiLoadoutParity.cs
//
// public/js/ui/gameLogic/loadout.js + shared/protocol.js（loadout 部分）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiLoadout(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            Func<object, object> getChess = id => id is string s && chess.TryGetValue(s, out var v) ? v : null;
            Dictionary<string, object> ChessOf(string id) => id == null ? null : chess[id] as Dictionary<string, object>;

            var options = new List<object>();
            foreach (var oc in spec.GetProperty("optCases").EnumerateArray())
            {
                var b = oc[0].ValueKind == JsonValueKind.Null ? null : oc[0].GetString();
                var g = oc[1].ValueKind == JsonValueKind.Null ? null : oc[1].GetString();
                var opt = ProtocolLoadout.Options(ChessOf(b), ChessOf(g));
                options.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skills"] = opt.skills.Select(x => (object)x).ToList(),
                    ["defaultSkill"] = opt.defaultSkill.HasValue ? (object)opt.defaultSkill.Value : null,
                    ["modules"] = opt.modules.Select(x => (object)x).ToList(),
                    ["defaultModule"] = opt.defaultModule,
                });
            }

            var resolves = new List<object>();
            foreach (var rc in spec.GetProperty("resCases").EnumerateArray())
            {
                var lo = FromJson(rc.GetProperty("lo")) as Dictionary<string, object>;
                var id = rc.GetProperty("id").GetString();
                var (skillIndex, moduleId) = ProtocolLoadout.Resolve(lo, ChessOf(id), getChess);
                resolves.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skillIndex"] = skillIndex.HasValue ? (object)skillIndex.Value : null,
                    ["moduleId"] = moduleId,
                });
            }

            var loadouts = new List<object>();
            foreach (var lc in spec.GetProperty("loadoutCases").EnumerateArray())
            {
                var id = lc.GetProperty("id").ValueKind == JsonValueKind.Null ? null : lc.GetProperty("id").GetString();
                var lo = FromJson(lc.GetProperty("lo")) as Dictionary<string, object>;
                var opts = FromJson(lc.GetProperty("opts")) as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                loadouts.Add(UiLoadout.ChessLoadout(ChessOf(id), lo, getChess, opts));
            }

            var unitCult = new List<object>();
            foreach (var uc in spec.GetProperty("unitCultCases").EnumerateArray())
                unitCult.Add(UiLoadout.UnitCultivation(FromJson(uc) as Dictionary<string, object>));

            var unitLo = new List<object>();
            foreach (var uc in spec.GetProperty("unitLoCases").EnumerateArray())
            {
                var id = uc.GetProperty("id").ValueKind == JsonValueKind.Null ? null : uc.GetProperty("id").GetString();
                unitLo.Add(UiLoadout.UnitLoadout(ChessOf(id), FromJson(uc.GetProperty("unit")) as Dictionary<string, object>));
            }

            var tokens = new List<object>();
            foreach (var tc in spec.GetProperty("tokenCases").EnumerateArray())
            {
                var owner = tc.GetProperty("owner").ValueKind == JsonValueKind.Null ? null : tc.GetProperty("owner").GetString();
                tokens.Add(UiLoadout.TokenVariantFor(FromJson(tc.GetProperty("token")) as Dictionary<string, object>, owner));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["MODULE_NONE"] = ProtocolLoadout.MODULE_NONE,
                ["options"] = options,
                ["resolve"] = resolves,
                ["loadouts"] = loadouts,
                ["unitCult"] = unitCult,
                ["unitLoadout"] = unitLo,
                ["tokens"] = tokens,
            };
            CheckStr("uiloadout", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui loadout pure: " + n + " 项");
        return n;
    }
}
