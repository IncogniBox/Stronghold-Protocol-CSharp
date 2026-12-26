// Stronghold.Sim.Parity / ChoicesParity.cs
//
// choices.js 的对拍：纯函数（赏金 / 门禁 / 战斗计划）+ 战斗侧（自愈 / 无瑕 / 同行门禁 / 敌人减益）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> ChoicesTables(string root)
    {
        var tables = PlayersDataTables(root);
        tables["choices"] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "choices.json")));
        return tables;
    }

    static Battle ChoicesBattle(string root, List<object> effects)
    {
        var tables = ChoicesTables(root);
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        var opts = new BattleOpts
        {
            data = new SimData.DataSource(tables, null), stageId = stageId, kind = "normal", seed = 0,
            timeLimit = 0, autoFinish = false, content = "kits",
        };
        opts.players.Add(KitShared.M("playerId", "p1", "dp", 99.0, "playerEffects", effects));
        var b = new Battle(opts);
        b.Start();
        return b;
    }

    static Dictionary<string, object> ChoiceRef(string id)
        => KitShared.M("id", "choice:" + id + "#7", "key", "choice:" + id,
            "params", new Dictionary<string, object>(StringComparer.Ordinal));

    static Dictionary<string, object> GateSnap(Choices.Gate g) => KitShared.M("kind", g.kind, "count", (double)g.count);

    static object PlanSnap(Choices.Plan p)
    {
        if (p == null) return null;
        var enemy = p.enemy.Select(e => (object)KitShared.M("rank", e.rank, "mods", e.mods)).ToList();
        return KitShared.M(
            "effectId", p.effectId, "key", p.key, "gate", GateSnap(p.gate), "heal", p.heal,
            "flawless", p.flawless, "opMods", p.opMods, "enemy", enemy);
    }

    static List<object> ChoiceBuffSnap(Unit u)
    {
        var list = new List<Dictionary<string, object>>();
        foreach (var bf in u.buffs)
        {
            if (bf.key == null || !bf.key.StartsWith("choice:", StringComparison.Ordinal)) continue;
            list.Add(KitShared.M("key", bf.key,
                "mods", bf.mods == null ? null : bf.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal)));
        }
        return list.OrderBy(d => (string)d["key"], StringComparer.Ordinal).Cast<object>().ToList();
    }

    static void CompareChoices(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "choices.ids":
                {
                    var tables = ChoicesTables(root);
                    var idsObj = Choices.ChoiceCardIds(tables);
                    string[] List(string k) => ((List<object>)idsObj[k]).Cast<string>().ToArray();
                    got = KitShared.M(
                        "bounty", (double)List("bounty").Length, "tactic", (double)List("tactic").Length,
                        "items", (double)List("items").Length,
                        "firstBounty", List("bounty").Take(3).Cast<object>().ToList(),
                        "firstTactic", List("tactic").Take(3).Cast<object>().ToList(),
                        "firstItem", List("items").Take(3).Cast<object>().ToList());
                    break;
                }
                case "choices.bounty":
                {
                    var tables = ChoicesTables(root);
                    var effects = (Dictionary<string, object>)tables["effects"];
                    got = KitShared.M(
                        "bounty", Choices.BountyOf((Dictionary<string, object>)effects["enemyeffect_3_2"]),
                        "none", Choices.BountyOf((Dictionary<string, object>)effects["allybuff_select_11"]));
                    break;
                }
                case "choices.gate":
                {
                    var tables = ChoicesTables(root);
                    var effects = (Dictionary<string, object>)tables["effects"];
                    Dictionary<string, object> Eff(string id) => (Dictionary<string, object>)effects[id];
                    var g13 = Choices.GateOf(Eff("allybuff_select_13"));
                    var g19 = Choices.GateOf(Eff("allybuff_select_19"));
                    var battleParts = new List<object>();
                    foreach (var id in new[] { "allybuff_select_11", "allybuff_select_13", "allybuff_select_14", "aceffect_enemy_2", "map_m01_1" })
                        battleParts.Add(KitShared.L(id, Choices.HasBattlePart(Eff(id))));
                    got = KitShared.M(
                        "benchLeast", GateSnap(g13), "benchMost", GateSnap(g19),
                        "sameRow", GateSnap(Choices.GateOf(Eff("allybuff_select_14"))),
                        "always", GateSnap(Choices.GateOf(Eff("allybuff_select_11"))),
                        "bench", KitShared.L(
                            KitShared.L(Choices.BenchGate(g13, 0), Choices.BenchGate(g13, 3), Choices.BenchGate(g13, 9)),
                            KitShared.L(Choices.BenchGate(g19, 0), Choices.BenchGate(g19, 3), Choices.BenchGate(g19, 9))),
                        "battleParts", battleParts,
                        "aliases", Choices.MapAliases(Eff("map_m01_1")).ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal));
                    break;
                }
                case "choices.plan":
                {
                    var b = ChoicesBattle(root, new List<object>());
                    got = KitShared.M(
                        "heal", PlanSnap(Choices.BattlePlanOf(b, ChoiceRef("allybuff_select_11"))),
                        "flawless", PlanSnap(Choices.BattlePlanOf(b, ChoiceRef("allybuff_select_18"))),
                        "sameRow", PlanSnap(Choices.BattlePlanOf(b, ChoiceRef("allybuff_select_14"))),
                        "enemyMul", PlanSnap(Choices.BattlePlanOf(b, ChoiceRef("aceffect_enemy_2"))),
                        "enemyAdd", PlanSnap(Choices.BattlePlanOf(b, ChoiceRef("enemydebuff_select_2"))),
                        "mapOnly", PlanSnap(Choices.BattlePlanOf(b, ChoiceRef("map_m01_1"))));
                    break;
                }
                case "choices.install.heal":
                {
                    var b = ChoicesBattle(root, new List<object> { ChoiceRef("allybuff_select_11") });
                    var u = EnemyAlly(b, root, 10, 4);
                    Choices.Install(b);
                    double before = u.hp;
                    b.DealDamage(null, u, b.MakeDamage(KitShared.M("amount", 500.0, "type", "true", "canDodge", false)));
                    got = KitShared.M("before", before, "after", u.hp);
                    break;
                }
                case "choices.install.flawless":
                {
                    var b = ChoicesBattle(root, new List<object> { ChoiceRef("allybuff_select_18") });
                    var u = EnemyAlly(b, root, 10, 4);
                    Choices.Install(b);
                    b.Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
                    var full = ChoiceBuffSnap(u);
                    b.DealDamage(null, u, b.MakeDamage(KitShared.M("amount", 300.0, "type", "true", "canDodge", false)));
                    got = KitShared.M("full", full, "hurt", ChoiceBuffSnap(u), "hp", u.hp, "maxHp", u.s.maxHp);
                    break;
                }
                case "choices.install.sameRow":
                {
                    var b = ChoicesBattle(root, new List<object> { ChoiceRef("allybuff_select_14") });
                    var u1 = EnemyAlly(b, root, 10, 4);
                    var u2 = EnemyAlly(b, root, 10, 5);
                    var u3 = EnemyAlly(b, root, 10, 6);
                    var u4 = EnemyAlly(b, root, 11, 4);
                    Choices.Install(b);
                    b.Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
                    got = KitShared.M("u1", ChoiceBuffSnap(u1), "u2", ChoiceBuffSnap(u2),
                        "u3", ChoiceBuffSnap(u3), "u4", ChoiceBuffSnap(u4));
                    break;
                }
                case "choices.install.enemy":
                {
                    var b = ChoicesBattle(root, new List<object> { ChoiceRef("aceffect_enemy_2"), ChoiceRef("enemydebuff_select_2") });
                    Choices.Install(b);
                    var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("row", 10.0, "col", 9.0));
                    got = KitShared.M("buffs", ChoiceBuffSnap(e));
                    break;
                }
                case "choices.install.opMods":
                {
                    var b = ChoicesBattle(root, new List<object> { ChoiceRef("aceffect_band_35") });
                    var u = EnemyAlly(b, root, 10, 4);
                    Choices.Install(b);
                    b.Emit("battleStart", new Dictionary<string, object>(StringComparer.Ordinal));
                    got = KitShared.M("buffs", ChoiceBuffSnap(u));
                    break;
                }
                default:
                    Fail("choices: 未知场景 " + name);
                    continue;
            }
            CheckStr("choices " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("choices: " + n + " 项");
    }
}
