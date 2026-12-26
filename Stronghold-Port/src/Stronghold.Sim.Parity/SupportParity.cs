// Stronghold.Sim.Parity / SupportParity.cs
//
// content/support/index.js（战斗侧）与 shared/morph.js 成员资格的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Stronghold.Sim;

static partial class Program
{
    static List<object> PairObj((int r, int c) cell) => KitShared.L((double)cell.r, (double)cell.c);

    static void CompareSupport(string root, string path)
    {
        var tables = PlayersDataTables(root);
        var ds = new SimData.DataSource(tables, null);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "buffs.bonds":
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var id in ds.BondIds().OrderBy(k => k, StringComparer.Ordinal))
                    {
                        var b = EnemiesBattle(root);
                        outp[id] = ContentSupport.BuffsOf(b.data.RawBond(id)).Cast<object>().ToList();
                    }
                    got = outp;
                    break;
                }
                case "buffs.params":
                {
                    var b = EnemiesBattle(root);
                    var rec = b.data.RawBond("yanShip");
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["yan"] = ContentSupport.BuffParams(rec, new Regex(".")),
                        ["missing"] = ContentSupport.BuffParams(rec, "no-such-key"),
                    };
                    break;
                }
                case "bond.core":
                {
                    var b = EnemiesBattle(root);
                    got = ContentSupport.CoreBondIds(b).OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList();
                    break;
                }
                case "bond.active":
                {
                    var b = EnemiesBattle(root);
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["state"] = ContentSupport.BondState(b, "p1", "yanShip"),
                        ["tier"] = ContentSupport.BondTier(b, "p1", "yanShip"),
                        ["layers"] = ContentSupport.BondLayers(b, "p1", "yanShip"),
                        ["active"] = ContentSupport.BondActive(b, "p1", "yanShip", 2),
                    };
                    break;
                }
                case "bond.players":
                {
                    var b = EnemiesBattle(root);
                    var ps = b.GetPlayer("p1");
                    ps.bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["yanShip"] = KitShared.M("count", 3.0, "active", true, "tier", 2.0, "layers", 4.0),
                        ["maniShip"] = KitShared.M("count", 1.0, "active", true, "tier", 1.0, "layers", 2.0),
                        ["preciShip"] = KitShared.M("count", 2.0, "active", false, "tier", 0.0, "layers", 5.0),
                    };
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["ids"] = ContentSupport.ActiveBondIds(b, "p1").Cast<object>().ToList(),
                        ["top"] = ContentSupport.TopActiveBond(b, "p1"),
                        ["tier2"] = ContentSupport.BondTier(b, "p1", "yanShip"),
                        ["layersInactive"] = ContentSupport.BondLayers(b, "p1", "preciShip"),
                    };
                    break;
                }
                case "unit.bonds":
                case "unit.bondsPlus":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    u.items = new List<object> { "chess_item_6_09_e_a", "chess_item_1_01_e_a" };
                    var raw = u.def.TryGetValue("raw", out var rv) && rv is Dictionary<string, object> rd
                        ? new Dictionary<string, object>(rd, StringComparer.Ordinal)
                        : new Dictionary<string, object>(StringComparer.Ordinal);
                    raw["trait"] = KitShared.M("grantsBonds", KitShared.L("yanShip", "notABond"));
                    u.def["raw"] = raw;
                    u.def["bonds"] = KitShared.L("siracusaShip");
                    u.pieceData = KitShared.M("bondGrants", KitShared.L("kazimierzShip"));
                    if (name == "unit.bondsPlus" && u.player is PlayerState ps) ps.morphPairing = "plus";
                    got = ContentSupport.UnitBonds(b, u).Cast<object>().ToList();
                    break;
                }
                case "unit.member":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    u.items = new List<object> { "chess_item_6_09_e_a", "chess_item_1_01_e_a" };
                    var raw = u.def.TryGetValue("raw", out var rv) && rv is Dictionary<string, object> rd
                        ? new Dictionary<string, object>(rd, StringComparer.Ordinal)
                        : new Dictionary<string, object>(StringComparer.Ordinal);
                    raw["trait"] = KitShared.M("grantsBonds", KitShared.L("yanShip", "notABond"));
                    u.def["raw"] = raw;
                    u.def["bonds"] = KitShared.L("siracusaShip");
                    u.pieceData = KitShared.M("bondGrants", KitShared.L("kazimierzShip"));
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["own"] = ContentSupport.IsMember(b, u, "siracusaShip"),
                        ["item"] = ContentSupport.IsMember(b, u, "victoriaShip"),
                        ["trait"] = ContentSupport.IsMember(b, u, "yanShip"),
                        ["grant"] = ContentSupport.IsMember(b, u, "kazimierzShip"),
                        ["none"] = ContentSupport.IsMember(b, u, "egirShip"),
                        ["members"] = ContentSupport.BondMembers(b, "p1", "siracusaShip").Select(x => (object)(double)x.id).ToList(),
                        ["ops"] = ContentSupport.PlayerOps(b, "p1").Select(x => (object)(double)x.id).ToList(),
                    };
                    break;
                }
                case "geo.basic":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4, "RIGHT");
                    var a = EnemyAlly(b, root, 10, 5, "LEFT");
                    var l = EnemyAlly(b, root, 9, 4, "RIGHT");
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["front"] = PairObj(ContentSupport.FrontTile(u, 1)),
                        ["back"] = PairObj(ContentSupport.FrontTile(u, -1)),
                        ["side"] = ContentSupport.SideTiles(u).Select(PairObj).Cast<object>().ToList(),
                        ["at"] = (double)a.id,
                        ["around"] = ContentSupport.AlliesAround(b, u).Select(x => (object)(double)x.id).ToList(),
                        ["row"] = ContentSupport.RowMates(b, u).Select(x => (object)(double)x.id).ToList(),
                        ["key"] = (double)ContentSupport.TileKey(u),
                    };
                    break;
                }
                case "geo.range":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4, "RIGHT");
                    var a = EnemyAlly(b, root, 10, 5, "LEFT");
                    var l = EnemyAlly(b, root, 9, 4, "RIGHT");
                    u.rangeKeySet = new HashSet<int> { ContentSupport.TileKey(a) };
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["on"] = ContentSupport.InRange(u, a),
                        ["off"] = ContentSupport.InRange(u, l),
                    };
                    break;
                }
                case "mods.direct":
                {
                    got = ContentSupport.DirectMods(0.3, 0, -0.1, KitShared.M("extra", 2.0));
                    break;
                }
                default:
                    Fail("support: 未知场景 " + name);
                    continue;
            }
            CheckStr("support " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("support: " + n + " 项");
    }
}
