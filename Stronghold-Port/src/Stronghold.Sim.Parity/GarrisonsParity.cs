// Stronghold.Sim.Parity / GarrisonsParity.cs
//
// garrisons/battle.js 的对拍：ADD_BOND 授予 / 层数事件 / 属性读取器 / 命中修正。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> BondDict(double layers = 0, double tier = 1, double count = 3)
        => KitShared.M("count", count, "active", true, "tier", tier, "layers", layers);

    static Unit SetGarrison(Unit u, params string[] ids)
    {
        var raw = u.def["raw"] as Dictionary<string, object>;
        if (raw == null)
        {
            raw = new Dictionary<string, object>(StringComparer.Ordinal);
            u.def["raw"] = raw;
        }
        raw["garrisonIds"] = ids.Cast<object>().ToList();
        return u;
    }

    static Dictionary<string, object> GarLayers(Battle b, params string[] ids)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        var ps = b.players[0];
        foreach (var id in ids)
        {
            double v = 0;
            if (ps.bonds != null && ps.bonds.TryGetValue(id, out var bv) && bv is Dictionary<string, object> rec
                && rec.TryGetValue("layers", out var lv) && lv is double d) v = d;
            outp[id] = v;
        }
        return outp;
    }

    static List<object> GarBuffSnap(Unit u)
    {
        var list = new List<Dictionary<string, object>>();
        foreach (var bf in u.buffs)
        {
            if (bf.key == null || !bf.key.StartsWith("gar:", StringComparison.Ordinal)) continue;
            list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = bf.key,
                ["mods"] = bf.mods == null ? null : bf.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["flags"] = bf.flags == null ? null : bf.flags.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["duration"] = double.IsNaN(bf.duration) || double.IsInfinity(bf.duration) ? (object)null : bf.duration,
            });
        }
        return list.OrderBy(d => (string)d["key"], StringComparer.Ordinal).Cast<object>().ToList();
    }

    static void CompareGarrisons(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "garrisons.useskill":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_42_a");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal) { ["sargonShip"] = BondDict() };
                    GarrisonsBattle.Install(b);
                    b.Emit("skillStart", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["skill"] = u.skill });
                    var once = GarLayers(b, "sargonShip");
                    b.Emit("skillStart", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["skill"] = u.skill });
                    got = KitShared.M("once", once, "twice", GarLayers(b, "sargonShip"));
                    break;
                }
                case "garrisons.reader":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_05_a");
                    u.def["bonds"] = KitShared.L("kjeragShip", "arcaneShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["kjeragShip"] = BondDict(7), ["arcaneShip"] = BondDict(2),
                    };
                    GarrisonsBattle.Install(b);
                    got = KitShared.M("buffs", GarBuffSnap(u));
                    break;
                }
                case "garrisons.passives":
                {
                    var b = EnemiesBattle(root);
                    var u1 = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_03_a");
                    var u2 = SetGarrison(EnemyAlly(b, root, 10, 5), "garrison_08_a");
                    GarrisonsBattle.Install(b);
                    got = KitShared.M("u1", GarBuffSnap(u1), "u2", GarBuffSnap(u2));
                    break;
                }
                case "garrisons.onstart":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_106_a");
                    u.def["bonds"] = KitShared.L("yanShip", "egirShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["yanShip"] = BondDict(10), ["egirShip"] = BondDict(0),
                    };
                    GarrisonsBattle.Install(b);
                    b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["initial"] = false });
                    got = KitShared.M("layers", GarLayers(b, "yanShip", "egirShip"));
                    break;
                }
                case "garrisons.ammo":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_22_a");
                    u.def["bonds"] = KitShared.L("lateranoShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal) { ["lateranoShip"] = BondDict(3) };
                    GarrisonsBattle.Install(b);
                    for (int i = 0; i < 6; i++)
                        b.Emit("ammoUsed", new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["unit"] = u, ["left"] = 6.0 - i, ["skill"] = u.skill,
                        });
                    got = KitShared.M("layers", GarLayers(b, "lateranoShip"));
                    break;
                }
                case "garrisons.kill":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_38_a");
                    u.def["bonds"] = KitShared.L("egirShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal) { ["egirShip"] = BondDict(0) };
                    GarrisonsBattle.Install(b);
                    var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("row", 10.0, "col", 9.0));
                    b.Emit("kill", new Dictionary<string, object>(StringComparer.Ordinal) { ["killer"] = u, ["victim"] = e });
                    var once = GarLayers(b, "egirShip");
                    b.Emit("kill", new Dictionary<string, object>(StringComparer.Ordinal) { ["killer"] = u, ["victim"] = e });
                    got = KitShared.M("once", once, "twice", GarLayers(b, "egirShip"));
                    break;
                }
                case "garrisons.selfdead":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_40_a");
                    u.def["bonds"] = KitShared.L("egirShip", "indomShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["egirShip"] = BondDict(0), ["indomShip"] = BondDict(0),
                    };
                    GarrisonsBattle.Install(b);
                    b.Emit("death", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["reason"] = "killed" });
                    got = KitShared.M("layers", GarLayers(b, "egirShip", "indomShip"));
                    break;
                }
                case "garrisons.statusApplied":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 7), "garrison_28_a");
                    u.def["bonds"] = KitShared.L("kjeragShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal) { ["kjeragShip"] = BondDict(0) };
                    GarrisonsBattle.Install(b);
                    var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("row", 10.0, "col", 5.0));
                    for (int i = 0; i < 10; i++)
                        b.Emit("statusApplied", new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["target"] = e, ["status"] = "freeze", ["entered"] = true,
                        });
                    got = KitShared.M("layers", GarLayers(b, "kjeragShip"));
                    break;
                }
                case "garrisons.addbond":
                {
                    var b = EnemiesBattle(root);
                    var u1 = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_72_a");
                    var u2 = EnemyAlly(b, root, 10, 5);
                    u1.def["bonds"] = KitShared.L("yanShip");
                    u2.def["bonds"] = KitShared.L("yanShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal) { ["yanShip"] = BondDict(0) };
                    GarrisonsBattle.Install(b);
                    b.Emit("skillStart", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u2, ["skill"] = u2.skill });
                    got = KitShared.M("layers", GarLayers(b, "yanShip"));
                    break;
                }
                case "garrisons.hit.tag":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_18_a");
                    GarrisonsBattle.Install(b);
                    var e = b.SpawnEnemy("enemy_1148_dssbr", KitShared.M("row", 10.0, "col", 9.0));
                    var d = b.MakeDamage(KitShared.M("amount", 100.0, "type", "phys", "canDodge", false));
                    b.Emit("hit", new HitCtx { source = u, target = e, dmg = d });
                    got = KitShared.M("amount", d.amount, "mul", d.mul);
                    break;
                }
                case "garrisons.hit.chaos":
                {
                    var b = EnemiesBattle(root);
                    var u = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_01_a");
                    GarrisonsBattle.Install(b);
                    var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("row", 10.0, "col", 9.0));
                    var d = b.MakeDamage(KitShared.M("amount", 100.0, "type", "phys", "canDodge", false));
                    b.Emit("hit", new HitCtx { source = u, target = e, dmg = d });
                    got = KitShared.M("type", d.type);
                    break;
                }
                case "garrisons.additionCnt":
                {
                    var b = EnemiesBattle(root);
                    var u1 = SetGarrison(EnemyAlly(b, root, 10, 4), "garrison_59_a");
                    var u2 = EnemyAlly(b, root, 10, 5);
                    u1.def["bonds"] = KitShared.L("yanShip");
                    u2.def["bonds"] = KitShared.L("yanShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal) { ["yanShip"] = BondDict(0) };
                    GarrisonsBattle.Install(b);
                    double added = b.AddLayers("p1", "yanShip", 1, "garrison",
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["source"] = u2 });
                    got = KitShared.M("added", added, "layers", GarLayers(b, "yanShip"));
                    break;
                }
                default:
                    Fail("garrisons: 未知场景 " + name);
                    continue;
            }
            CheckStr("garrisons " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("garrisons: " + n + " 项");
    }
}
