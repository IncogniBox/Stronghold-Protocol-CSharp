// Stronghold.Sim.Parity / MatchFieldsParity.cs
//
// server/match/fields.js 的客户端结果校验对拍（specBounds / uniteBillBounds / validateClientResult /
// syntheticResult / maxTicksPerInterval）+ operatorTraits.js 的两个层允许判据。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchFields(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        List<object> Lst(string k) => (List<object>)P[k];
        List<Dictionary<string, object>> Ds(string k) => Lst(k).OfType<Dictionary<string, object>>().ToList();

        var specs = Ds("specs");
        var cases = Ds("cases");
        var speeds = Lst("speeds");
        var traitGarrison = (Dictionary<string, object>)P["traitGarrison"];
        var bareSpec = (Dictionary<string, object>)P["bareSpec"];
        var uniteBills = ((List<object>)P["uniteBillInputs"]).Cast<List<object>>().ToList();
        var synthInputs = Ds("syntheticInputs");

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> L(IEnumerable<object> xs) => xs.ToList();

        // ---- 纯助手 ------------------------------------------------------------------------------------------------
        Put("maxTicksPerInterval", L(speeds.Select(s => (object)MatchFields.MaxTicksPerInterval(
            s is double d ? d : double.NaN))));
        Put("constants", new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["MAX_TICKS_PER_INTERVAL"] = (double)MatchFields.MAX_TICKS_PER_INTERVAL,
            ["INTERVAL_MS"] = MatchFields.INTERVAL_MS,
            ["GAME_SPEED"] = MatchFields.GAME_SPEED,
            ["HARD_CAP_SECONDS"] = MatchFields.HARD_CAP_SECONDS,
        });
        Put("syntheticResult", L(synthInputs.Select(x =>
        {
            var players = ((List<object>)x["players"]).OfType<string>().ToList();
            var bossBy = x["bossBy"] as Dictionary<string, object>;
            double time = x["time"] is double t ? t : 0;
            return (object)MatchFields.SyntheticResult(players, bossBy, time);
        })));

        // ---- bounds ------------------------------------------------------------------------------------------------
        for (int i = 0; i < specs.Count; i++)
            Put("bounds." + i, BoundsObj(MatchFields.SpecBounds(specs[i], gd)));
        Put("bounds.noGd", BoundsObj(MatchFields.SpecBounds(specs[0], null)));
        Put("bounds.bare", BoundsObj(MatchFields.SpecBounds(bareSpec, gd)));

        Put("uniteBillBounds", L(uniteBills.Select(spawns => (object)PairsInt(MatchFields.UniteBillBounds(spawns, gd)))));

        // ---- validate ----------------------------------------------------------------------------------------------
        for (int i = 0; i < cases.Count; i++)
        {
            int si = (int)(double)cases[i]["spec"];
            Put("validate." + i, MatchFields.ValidateClientResult(specs[si], (Dictionary<string, object>)cases[i]["raw"], gd));
        }
        Put("validate.noGd", MatchFields.ValidateClientResult(specs[0], (Dictionary<string, object>)cases[0]["raw"], null));
        Put("validate.unspecified", MatchFields.ValidateClientResult(specs[3], (Dictionary<string, object>)cases[0]["raw"], gd));

        // ---- 合成的 operatorTrait 记录 -----------------------------------------------------------------------------
        var dataTrait = new Dictionary<string, object>(data, StringComparer.Ordinal);
        var garrisons = new Dictionary<string, object>((Dictionary<string, object>)data["garrisons"], StringComparer.Ordinal);
        garrisons[(string)traitGarrison["garrisonId"]] = traitGarrison["rec"];
        dataTrait["garrisons"] = garrisons;
        var gdTrait = new MatchGameData(dataTrait, "mode_multi_hard");

        var player0 = (Dictionary<string, object>)((List<object>)specs[0]["players"])[0];
        Put("trait.allowance", PairsDoubleRaw(OperatorTraits.OperatorTraitLayerAllowance(player0, gdTrait)));
        Put("trait.requires", L(new object[]
        {
            OperatorTraits.RequiresTraitLayerAuthority(specs[0], gdTrait),
            OperatorTraits.RequiresTraitLayerAuthority(specs[1], gdTrait),
            OperatorTraits.RequiresTraitLayerAuthority(specs[0], gd),
        }));
        Put("trait.bounds", BoundsObj(MatchFields.SpecBounds(specs[0], gdTrait)));
        Put("trait.validate", MatchFields.ValidateClientResult(specs[0], (Dictionary<string, object>)cases[0]["raw"], gdTrait));

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchfields." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchfields." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchfields 对拍 " + n + " 项");
    }

    // ---- bounds 视图（与 dump 的 boundsObj 同形） ------------------------------------------------------------------

    static List<object> PairsInt(Dictionary<string, int> m)
        => m.OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (object)new List<object> { kv.Key, (double)kv.Value }).ToList();

    static List<object> PairsDouble(Dictionary<string, double> m)
        => m.OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (object)new List<object> { kv.Key, double.IsPositiveInfinity(kv.Value) ? (object)"Infinity" : kv.Value }).ToList();

    static List<object> PairsDoubleRaw(Dictionary<string, double> m)
        => m.OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();

    static List<object> PairsUid(Dictionary<int, string> m)
        => m.OrderBy(kv => kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal)
            .Select(kv => (object)new List<object> { (double)kv.Key, kv.Value }).ToList();

    static object BoundsObj(FieldsBounds B)
    {
        var players = B.players.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv =>
        {
            var pb = kv.Value;
            return (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pid"] = kv.Key,
                ["chess"] = PairsUid(pb.chess),
                ["all"] = PairsUid(pb.all),
                ["names"] = PairsUid(pb.names),
                ["defIds"] = pb.defIds.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                ["bonds"] = pb.bonds == null ? null : pb.bonds.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                ["startLayers"] = PairsDouble(pb.startLayers),
                ["layerAllow"] = PairsDouble(pb.layerAllow),
            };
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["keyCounts"] = PairsInt(B.keyCounts),
            ["keySourceCounts"] = PairsInt(B.keySourceCounts),
            ["derivedSourceCounts"] = PairsInt(B.derivedSourceCounts),
            ["uncountedKeys"] = B.uncountedKeys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
            ["derived"] = B.derived.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
            ["spawnCount"] = (double)B.spawnCount,
            ["bountyCoins"] = B.bountyCoins,
            ["sources"] = B.sources.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
            ["players"] = players,
            ["maxTotal"] = (double)B.maxTotal,
            ["layerCap"] = B.layerCap,
            ["maxTime"] = B.maxTime,
        };
    }
}
