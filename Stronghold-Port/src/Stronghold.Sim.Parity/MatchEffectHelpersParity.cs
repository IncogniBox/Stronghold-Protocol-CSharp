// Stronghold.Sim.Parity / MatchEffectHelpersParity.cs
//
// server/match/effectsMeta.js 的两个纯助手对拍（第 624 批）：investRepeat / reconTraitExtra。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class EffectHelperHost : IMatchHost
    {
        public IMatchGameData Gd { get; set; }
        public int Round { get; set; } = 7;
        public string Phase => "PREP";
        public int NextUid() => 1;
    }

    static void CompareMatchEffectHelpers(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var tables = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
            ["bands"] = Load("bands.json"),
            ["bonds"] = Load("bonds.json"),
            ["chess"] = Load("chess.json"),
            ["items"] = Load("items.json"),
            ["tokens"] = Load("tokens.json"),
            ["garrisons"] = Load("garrisons.json"),
        };
        var gd = new MatchGameData(tables, "mode_multi_hard");

        // 注入：投资人改成本 3 / 里程碑 50
        var bonds2 = (Dictionary<string, object>)DataUtils.Clone(tables["bonds"]);
        var inv = (Dictionary<string, object>)bonds2["investShip"];
        inv["bb"] = KitShared.M("count", 3.0, "layer", 0.0);
        inv["layerMilestones"] = new List<object>
        {
            KitShared.M("layer", 50.0, "mode", "reach", "effect", "bond_layer_char_garrison_bonus"),
        };
        var tables2 = new Dictionary<string, object>(tables, StringComparer.Ordinal)
        {
            ["bonds"] = bonds2,
        };
        var gd2 = new MatchGameData(tables2, "mode_multi_hard");

        var host = new EffectHelperHost { Gd = gd };
        var host2 = new EffectHelperHost { Gd = gd2 };

        MatchPlayerState MkPs(EffectHelperHost h, Dictionary<string, object> bonds)
            => new MatchPlayerState
            {
                m = h, gd = h.Gd, playerId = "p0", seat = 0, alive = true, isBot = true,
                bonds = bonds ?? new Dictionary<string, object>(StringComparer.Ordinal),
                layers = new Dictionary<string, double>(StringComparer.Ordinal),
            };
        static Dictionary<string, object> Bombs(bool active, double layers)
            => KitShared.M("investShip", KitShared.M("active", active, "layers", layers));
        static Dictionary<string, object> Piece(string id, double uid)
            => KitShared.M("kind", "chess", "id", id, "uid", uid, "items", new List<object>());

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- invest -------------------------------------------------------------------------------------------------
        {
            double R(Dictionary<string, object> bonds)
                => MatchEffectsMeta.InvestRepeat(gd, MkPs(host, bonds));
            got["invest"] = KitShared.M(
                "none", R(null),
                "inactive", R(Bombs(false, 50)),
                "l0", R(Bombs(true, 0)),
                "l99", R(Bombs(true, 99)),
                "l100", R(Bombs(true, 100)),
                "l150", R(Bombs(true, 150)));
            got["investCustom"] = KitShared.M(
                "l49", MatchEffectsMeta.InvestRepeat(gd2, MkPs(host2, Bombs(true, 49))),
                "l50", MatchEffectsMeta.InvestRepeat(gd2, MkPs(host2, Bombs(true, 50))));
        }
        // ---- recon（0.4 已随侦察模式整块删除）--------------------------------------------------------------------

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matcheffecthelpers." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matcheffecthelpers." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matcheffecthelpers 对拍 " + count + " 项");
    }
}
