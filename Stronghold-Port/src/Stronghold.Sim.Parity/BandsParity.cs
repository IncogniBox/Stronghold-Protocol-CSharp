// Stronghold.Sim.Parity / BandsParity.cs
//
// bands/battle.js 的对拍：10 条有战斗部分的策略 + Touch 外勤医疗变体。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Battle BandsBattleCase(string root, string bandId)
    {
        var tables = PlayersDataTables(root);
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        var opts = new BattleOpts
        {
            data = new SimData.DataSource(tables, null), stageId = stageId, kind = "normal", seed = 0,
            timeLimit = 0, autoFinish = false, content = "kits",
        };
        opts.players.Add(KitShared.M("playerId", "p1", "dp", 99.0, "bandId", bandId));
        var b = new Battle(opts);
        b.Start();
        return b;
    }

    static Unit BandsAlly(Battle b, string root, string chessId, int r, int c)
    {
        var tables = PlayersDataTables(root);
        var chess = (Dictionary<string, object>)tables["chess"];
        var def = SimData.NormalizeChess(chess[chessId] as Dictionary<string, object>);
        var u = b.MakeAlly(b.players[0], def, "op", r, c, new AllyExtra { dir = "RIGHT" });
        b.Deploy(u, new DeployOpts { initial = false });
        return u;
    }

    static Dictionary<string, object> BandsBond(double layers = 0, double tier = 1, double count = 3)
        => KitShared.M("count", count, "active", true, "tier", tier, "layers", layers);

    static List<object> BandBuffSnap(Unit u)
    {
        var list = new List<Dictionary<string, object>>();
        foreach (var bf in u.buffs)
        {
            if (bf.key == null || !bf.key.StartsWith("band:", StringComparison.Ordinal)) continue;
            list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = bf.key,
                ["mods"] = bf.mods == null ? null : bf.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["stacks"] = (double)bf.stacks,
                ["maxStacks"] = bf.maxStacks == int.MaxValue ? (object)null : (double)bf.maxStacks,
                ["data"] = bf.data == null ? null : new Dictionary<string, object>(bf.data, StringComparer.Ordinal),
                ["shield"] = bf.shield,
            });
        }
        return list.OrderBy(d => (string)d["key"], StringComparer.Ordinal).Cast<object>().ToList();
    }

    static void CompareBands(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "bands.parts":
                {
                    var b = BandsBattleCase(root, null);
                    var has = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var id in new[] { "band_amiya", "band_emperor", "band_amedic", "band_orchid" })
                        has[id] = BandsBattle.HasBattlePart(b, id);
                    got = KitShared.M(
                        "keys", BandsBattle.BATTLE_BUFF_KEYS().OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                        "has", has);
                    break;
                }
                case "bands.amedic":
                {
                    var b = BandsBattleCase(root, null);
                    var variants = BandsBattle.AmedicVariants(b);
                    var vs = variants.Select(v => (object)KitShared.M(
                        "cond", v.cond, "cnt", v.cnt, "chars", v.chars.Cast<object>().ToList())).ToList();
                    var elites = new List<object>();
                    foreach (var e in new[] { 0, 1, 3, 6 })
                        elites.Add(BandsBattle.AmedicCharsFor(e, variants).Cast<object>().ToList());
                    got = KitShared.M("variants", vs, "elites", elites);
                    break;
                }
                case "bands.amiya":
                {
                    var b = BandsBattleCase(root, "band_amiya");
                    var u1 = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    var u2 = BandsAlly(b, root, "chess_char_3_01_a", 10, 5);
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["yanShip"] = BandsBond(), ["egirShip"] = BandsBond(),
                        ["kjeragShip"] = BandsBond(), ["lateranoShip"] = BandsBond(),
                    };
                    BandsBattle.Install(b);
                    got = KitShared.M("u1", BandBuffSnap(u1), "u2", BandBuffSnap(u2));
                    break;
                }
                case "bands.ermengard":
                {
                    var b = BandsBattleCase(root, "band_ermengard");
                    var u = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    BandsBattle.Install(b);
                    var before = KitShared.M("alive", u.alive, "r", (double)u.tileR, "c", (double)u.tileC);
                    b.Kill(u);
                    got = KitShared.M("before", before, "after", KitShared.M(
                        "alive", u.alive, "r", (double)u.tileR, "c", (double)u.tileC,
                        "hp", u.hp, "reason", u.removeReason));
                    break;
                }
                case "bands.clementia":
                {
                    var b = BandsBattleCase(root, "band_clementia");
                    var u = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    u.def["bonds"] = KitShared.L("egirShip");
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal) { ["egirShip"] = BandsBond() };
                    BandsBattle.Install(b);
                    b.Emit("death", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["reason"] = "killed" });
                    got = KitShared.M("layers", ((Dictionary<string, object>)b.players[0].bonds["egirShip"])["layers"]);
                    break;
                }
                case "bands.emperor":
                {
                    var b = BandsBattleCase(root, "band_emperor");
                    var u = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    BandsBattle.Install(b);
                    b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["initial"] = false });
                    b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["initial"] = false });
                    got = KitShared.M("buffs", BandBuffSnap(u));
                    break;
                }
                case "bands.mberry":
                {
                    var b = BandsBattleCase(root, "band_mberry");
                    var right = BandsAlly(b, root, "chess_char_3_01_a", 10, 9);
                    var left = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    BandsBattle.Install(b);
                    b.Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
                    for (int i = 0; i < 5; i++)
                        b.Emit("attack", new Dictionary<string, object>(StringComparer.Ordinal) { ["attacker"] = right });
                    b.Emit("attack", new Dictionary<string, object>(StringComparer.Ordinal) { ["attacker"] = left });
                    got = KitShared.M("right", BandBuffSnap(right), "left", BandBuffSnap(left));
                    break;
                }
                case "bands.humus":
                {
                    var b = BandsBattleCase(root, "band_humus");
                    var melee = BandsAlly(b, root, "chess_char_1_02_a", 10, 4);
                    var near = BandsAlly(b, root, "chess_char_3_01_a", 10, 5);
                    near.skill.sp = 0;
                    near.skill.charges = 0;
                    BandsBattle.Install(b);
                    b.Emit("skillEnd", new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["unit"] = melee, ["skill"] = melee.skill, ["reason"] = "duration",
                    });
                    got = KitShared.M("sp", near.skill.sp, "charges", near.skill.charges);
                    break;
                }
                case "bands.qalaisa":
                {
                    var b = BandsBattleCase(root, "band_qalaisa");
                    var d = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    var a = BandsAlly(b, root, "chess_char_3_01_a", 10, 5);
                    BandsBattle.Install(b);
                    b.Emit("death", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = d, ["reason"] = "killed" });
                    b.Emit("death", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = d, ["reason"] = "killed" });
                    got = KitShared.M("a", BandBuffSnap(a), "d", BandBuffSnap(d));
                    break;
                }
                case "bands.chen":
                {
                    var b = BandsBattleCase(root, "band_chen");
                    var u = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    BandsBattle.Install(b);
                    var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("row", 10.0, "col", 9.0));
                    var d = b.MakeDamage(KitShared.M("amount", 100.0, "type", "phys", "canDodge", false));
                    b.Emit("hit", new HitCtx { source = u, target = e, dmg = d });
                    got = KitShared.M("type", d.type);
                    break;
                }
                case "bands.dusk":
                {
                    var b = BandsBattleCase(root, "band_dusk");
                    var u1 = BandsAlly(b, root, "chess_char_3_01_a", 10, 4);
                    var u2 = BandsAlly(b, root, "chess_char_3_01_a", 10, 5);
                    var u3 = BandsAlly(b, root, "chess_char_1_02_a", 10, 6);
                    BandsBattle.Install(b);
                    b.Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
                    got = KitShared.M("u1", BandBuffSnap(u1), "u2", BandBuffSnap(u2), "u3", BandBuffSnap(u3));
                    break;
                }
                case "bands.ioleta":
                {
                    var b = BandsBattleCase(root, "band_ioleta");
                    var e1 = BandsAlly(b, root, "chess_char_3_01_b", 10, 4);
                    var e2 = BandsAlly(b, root, "chess_char_1_02_b", 10, 5);
                    var normal = BandsAlly(b, root, "chess_char_3_01_a", 10, 6);
                    BandsBattle.Install(b);
                    b.Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
                    got = KitShared.M("e1", BandBuffSnap(e1), "e2", BandBuffSnap(e2), "normal", BandBuffSnap(normal));
                    break;
                }
                default:
                    Fail("bands: 未知场景 " + name);
                    continue;
            }
            CheckStr("bands " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("bands: " + n + " 项");
    }
}
