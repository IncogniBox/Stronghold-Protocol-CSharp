// Stronghold.Sim.Parity / MatchOperatorTraits2Parity.cs
//
// server/match/operatorTraits.js 的备战钩子面（operatorTraitHandler / hasTraitFor）对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchOperatorTraits2(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var traits = ((List<object>)P["traits"]).Cast<Dictionary<string, object>>().ToList();
        var hooks = ((List<object>)P["hooks"]).OfType<string>().ToList();
        var ctxDesc = (Dictionary<string, object>)P["ctx"];

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> L(IEnumerable<object> xs) => xs.ToList();

        for (int ti = 0; ti < traits.Count; ti++)
        {
            foreach (var hook in hooks)
            {
                string name = "trait." + ti + "." + hook;
                try
                {
                    var h = OperatorTraits.OperatorTraitHandler(traits[ti], hook);
                    var log = new List<object>();
                    string bond0 = gd.BondIds.Count > 0 ? gd.BondIds[0] : "yanShip";
                    var ctx = new DslMetaCtx
                    {
                        round = Json.Num(ctxDesc["round"]),
                        rng = Rng.Create(Json.Num(ctxDesc["seed"])),
                        bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            [bond0] = KitShared.M("active", true, "tier", 2.0),
                        },
                        bond = id => KitShared.M("active", true, "tier", 2.0),
                        bondActive = id => id == bond0,
                        addFunds = n => log.Add(new List<object> { "funds", n }),
                        addLayers = (b, n, o) => log.Add(new List<object> { "layers", b, n, o.TryGetValue("reason", out var why) ? why : null }),
                        grantItem = (id, o) => log.Add(new List<object> { "item", id, o.TryGetValue("source", out var src) ? src : null }),
                    };
                    var ev = new Dictionary<string, object>(StringComparer.Ordinal);
                    var keys = h.Keys.ToList();
                    foreach (var k in keys) h[k](ctx, ev);
                    Put(name, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["keys"] = L(keys.Cast<object>()), ["log"] = log, ["ev"] = ev,
                    });
                }
                catch (DslException e)
                {
                    Put(name, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["error"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["code"] = e.code, ["message"] = e.Message,
                        },
                    });
                }
            }
        }

        Put("hasTraitFor", L(new object[]
        {
            OperatorTraits.HasTraitFor(gd, "char_498_inside"),
            OperatorTraits.HasTraitFor(gd, "char_fx_a"),
        }));

        var dataTrait = new Dictionary<string, object>(data, StringComparer.Ordinal);
        var garrisons = new Dictionary<string, object>((Dictionary<string, object>)data["garrisons"], StringComparer.Ordinal);
        var tg = (Dictionary<string, object>)P["traitGarrison"];
        garrisons[(string)tg["id"]] = tg["rec"];
        dataTrait["garrisons"] = garrisons;
        var gdTrait = new MatchGameData(dataTrait, "mode_multi_hard");
        Put("hasTraitFor.synthetic", L(new object[]
        {
            OperatorTraits.HasTraitFor(gdTrait, "char_fx_z"),
            OperatorTraits.HasTraitFor(gdTrait, "char_fx_y"),
        }));

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchoperatortraits2." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchoperatortraits2." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchoperatortraits2 对拍 " + n + " 项");
    }
}
