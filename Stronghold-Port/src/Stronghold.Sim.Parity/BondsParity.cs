// Stronghold.Sim.Parity / BondsParity.cs
//
// bonds/core.js 的对拍：效果黑板 / reached / 炎佑分摊 / PRD 常数 / 八条核心盟约的 install 效果。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> BondBuffSnap(Unit u)
    {
        var list = new List<Dictionary<string, object>>();
        foreach (var bf in u.buffs)
        {
            if (bf.key == null || !bf.key.StartsWith("bond:", StringComparison.Ordinal)) continue;
            list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = bf.key,
                ["mods"] = bf.mods == null ? null : bf.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["flags"] = bf.flags == null ? null : bf.flags.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["duration"] = double.IsNaN(bf.duration) || double.IsInfinity(bf.duration) ? (object)null : bf.duration,
                ["stacks"] = (double)bf.stacks,
                ["maxStacks"] = (double)bf.maxStacks,
            });
        }
        return list.OrderBy(d => (string)d["key"], StringComparer.Ordinal).Cast<object>().ToList();
    }

    static Dictionary<string, object> ToObj(Dictionary<string, double> m)
        => m.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal);

    static object BondSkillSnap(Unit u)
        => u?.skill == null ? null : KitShared.M("sp", u.skill.sp, "charges", u.skill.charges, "spCostMul", u.skill.spCostMul);

    static List<object> BondStatusSnap(Unit u, string key)
    {
        var list = new List<object>();
        foreach (var bf in u.buffs)
        {
            if (bf.key != key) continue;
            list.Add(KitShared.M(
                "key", bf.key,
                "mods", bf.mods == null ? null : bf.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                "duration", double.IsNaN(bf.duration) || double.IsInfinity(bf.duration) ? (object)null : bf.duration,
                "stacks", (double)bf.stacks));
        }
        return list;
    }

    static string BondEnemyKey(string root)
    {
        var tables = PlayersDataTables(root);
        var enemies = (Dictionary<string, object>)tables["enemies"];
        return enemies.ContainsKey("enemy_1000_gopro_2")
            ? "enemy_1000_gopro_2"
            : enemies.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
    }

    static void CompareBonds(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.TryGetProperty("spec", out var sp) ? sp : default;
            object got;
            switch (name)
            {
                case "bonds.bb":
                {
                    var b = EnemiesBattle(root);
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var id in new[] { "yanShip", "sargonShip", "victoriaShip", "kjeragShip", "lateranoShip", "egirShip", "siracusaShip", "kazimierzShip" })
                        outp[id] = BondsCore.BondBb(b, id);
                    got = outp;
                    break;
                }
                case "bonds.reached":
                {
                    var b = EnemiesBattle(root);
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["yanShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 2.0),
                        ["egirShip"] = KitShared.M("count", 6.0, "active", true, "tier", 2.0, "layers", 4.0),
                        ["preciShip"] = KitShared.M("count", 9.0, "active", false, "tier", 3.0, "layers", 9.0),
                    };
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["yan3"] = BondsCore.Reached(b, "p1", "yanShip", 3.0),
                        ["yan6"] = BondsCore.Reached(b, "p1", "yanShip", 6.0),
                        ["egir6"] = BondsCore.Reached(b, "p1", "egirShip", 6.0),
                        ["egir9"] = BondsCore.Reached(b, "p1", "egirShip", 9.0),
                        ["off"] = BondsCore.Reached(b, "p1", "preciShip", 3.0),
                        ["zero"] = BondsCore.Reached(b, "p1", "yanShip", 0.0),
                    };
                    break;
                }
                case "bonds.share":
                {
                    var b = EnemiesBattle(root);
                    got = KitShared.M("yan", BondsCore.YanyouShare(b));
                    break;
                }
                case "bonds.prd":
                {
                    var list = new List<object>();
                    foreach (var p in new[] { 0.0, 0.03, 0.1, 0.25, 1.0 })
                        list.Add(KitShared.L(p, BondsCore.PrdConstant(p)));
                    got = list;
                    break;
                }
                case "bonds.addon.procChance":
                {
                    got = KitShared.L(
                        BondsAddon.ProcChance(KitShared.M("base_prob", 0.2, "prob_per_stack", 0.01), 30),
                        BondsAddon.ProcChance(KitShared.M("base_prob", 2.0, "prob_per_stack", 0.0), 0),
                        BondsAddon.ProcChance(new Dictionary<string, object>(StringComparer.Ordinal), 5),
                        BondsAddon.ProcChance(KitShared.M("base_prob", 0.1, "prob_per_stack", 0.5), 10));
                    break;
                }
                case "bonds.addon.bondBb":
                {
                    var b = EnemiesBattle(root);
                    got = KitShared.M("preci", BondsAddon.BondBb(b, "preciShip"), "none", BondsAddon.BondBb(b, "nope"));
                    break;
                }
                case "bonds.addon.passives":
                {
                    var b = EnemiesBattle(root);
                    var u1 = EnemyAlly(b, root, 10, 4);
                    var u2 = EnemyAlly(b, root, 10, 5);
                    var u3 = EnemyAlly(b, root, 10, 6);
                    u1.def["bonds"] = KitShared.L("preciShip", "steadShip", "deputShip", "raidShip", "emptyShip", "soloShip", "suntShip", "arcaneShip", "skillfulShip");
                    u2.def["bonds"] = KitShared.L("preciShip", "steadShip", "deputShip", "raidShip", "emptyShip", "suntShip", "arcaneShip", "skillfulShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["preciShip"] = KitShared.M("count", 3.0, "active", true, "tier", 2.0, "layers", 2.0),
                        ["steadShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 2.0),
                        ["deputShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 2.0),
                        ["raidShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 60.0),
                        ["emptyShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 0.0),
                        ["soloShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 0.0),
                        ["suntShip"] = KitShared.M("count", 5.0, "active", true, "tier", 2.0, "layers", 0.0),
                        ["arcaneShip"] = KitShared.M("count", 3.0, "active", true, "tier", 2.0, "layers", 2.0),
                        ["skillfulShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 2.0),
                        ["indomShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 300.0),
                    };
                    BondsAddon.Install(b);
                    got = KitShared.M(
                        "u1", BondBuffSnap(u1), "u2", BondBuffSnap(u2), "u3", BondBuffSnap(u3),
                        "sk1", BondSkillSnap(u1), "sk3", BondSkillSnap(u3));
                    break;
                }
                case "bonds.addon.aura":
                {
                    var b = EnemiesBattle(root);
                    var m = EnemyAlly(b, root, 10, 4);
                    m.def["bonds"] = KitShared.L("skillfulShip");
                    var near = EnemyAlly(b, root, 10, 5);
                    var far = EnemyAlly(b, root, 10, 9);
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["skillfulShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 2.0),
                    };
                    BondsAddon.Install(b);
                    b.Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
                    got = KitShared.M("m", BondBuffSnap(m), "near", BondBuffSnap(near), "far", BondBuffSnap(far));
                    break;
                }
                case "bonds.addon.soloSp":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    u.def["bonds"] = KitShared.L("soloShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["soloShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 0.0),
                    };
                    BondsAddon.Install(b);
                    u.skill.sp = 0;
                    u.skill.charges = 0;
                    b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["initial"] = false });
                    got = BondSkillSnap(u);
                    break;
                }
                case "bonds.addon.swiftSp":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    u.def["bonds"] = KitShared.L("swiftShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["swiftShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 999.0),
                    };
                    BondsAddon.Install(b);
                    u.skill.sp = 0;
                    u.skill.charges = 0;
                    b.Emit("skillEnd", new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["unit"] = u, ["skill"] = u.skill, ["reason"] = "duration",
                    });
                    got = BondSkillSnap(u);
                    break;
                }
                case "bonds.addon.indom":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    u.def["bonds"] = KitShared.L("indomShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["indomShip"] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 300.0),
                    };
                    BondsAddon.Install(b);
                    var before = KitShared.M("alive", u.alive, "r", (double)u.tileR, "c", (double)u.tileC);
                    b.Kill(u);
                    got = KitShared.M("before", before, "after", KitShared.M(
                        "alive", u.alive, "r", (double)u.tileR, "c", (double)u.tileC,
                        "reason", u.removeReason, "hp", u.hp));
                    break;
                }
                case "bonds.addon.stead":
                {
                    var b = EnemiesBattle(root);
                    var u1 = EnemyAlly(b, root, 10, 4);
                    var u2 = EnemyAlly(b, root, 10, 5);
                    u1.def["bonds"] = KitShared.L("steadShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["steadShip"] = KitShared.M("count", 3.0, "active", true, "tier", 2.0, "layers", 2.0),
                    };
                    BondsAddon.Install(b);
                    var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("row", 10.0, "col", 9.0));
                    double hp1 = u1.hp, hp2 = u2.hp, hpE = e.hp;
                    b.DealDamage(e, u2, b.MakeDamage(KitShared.M("amount", 1000.0, "type", "phys", "canDodge", false)));
                    got = KitShared.M(
                        "hp1", KitShared.L(hp1, u1.hp), "hp2", KitShared.L(hp2, u2.hp), "hpE", KitShared.L(hpE, e.hp),
                        "frag", BondStatusSnap(e, "fragile"));
                    break;
                }
                case "bonds.addon.arcane":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    u.def["bonds"] = KitShared.L("arcaneShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["arcaneShip"] = KitShared.M("count", 3.0, "active", true, "tier", 2.0, "layers", 2.0),
                    };
                    BondsAddon.Install(b);
                    var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("row", 10.0, "col", 9.0));
                    b.DealDamage(u, e, b.MakeDamage(KitShared.M("amount", 100.0, "type", "arts", "canDodge", false)));
                    var full = BondStatusSnap(e, "bond:arcaneShip");
                    e.hp = e.s.maxHp * 0.3;
                    b.DealDamage(u, e, b.MakeDamage(KitShared.M("amount", 100.0, "type", "arts", "canDodge", false)));
                    got = KitShared.M("full", full, "low", BondStatusSnap(e, "bond:arcaneShip"), "hp", e.hp);
                    break;
                }
                default:
                {
                    if (!name.StartsWith("bonds.install.", StringComparison.Ordinal))
                    {
                        Fail("bonds: 未知场景 " + name);
                        continue;
                    }
                    string bond = name.Substring("bonds.install.".Length);
                    var b = EnemiesBattle(root);
                    var u1 = EnemyAlly(b, root, 10, 4);
                    var u2 = EnemyAlly(b, root, 10, 5);
                    foreach (var u in new[] { u1, u2 })
                    {
                        u.def["bonds"] = KitShared.L(bond);
                    }
                    u1.items = new List<object> { "chess_item_1_01_e_a" };
                    u2.items = new List<object> { "chess_item_1_01_e_b" };
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        [bond] = KitShared.M("count", 3.0, "active", true, "tier", 1.0, "layers", 2.0),
                        ["maniShip"] = KitShared.M("count", 1.0, "active", true, "tier", 1.0, "layers", 0.0),
                    };
                    BondsCore.Install(b);
                    b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u1, ["initial"] = false });
                    b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u2, ["initial"] = false });
                    b.Emit("skillStart", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u1, ["skill"] = u1.skill });
                    got = KitShared.M("u1", BondBuffSnap(u1), "u2", BondBuffSnap(u2));
                    break;
                }
            }
            CheckStr("bonds " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("bonds: " + n + " 项");
    }
}
