// Stronghold.Sim.Parity / EnemiesParity.cs
//
// content/enemies 运行时核心（helpers.js + enemies.js 的分发）的对拍：能力簿记 / 分发表 / 选择与伤害助手 /
// 区域 / 子体 / canCast。场景与 tools/dump-enemies-core.mjs 一一对应。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Battle EnemiesBattle(string root, Dictionary<string, Dictionary<string, object>> enemyOverrides = null)
    {
        var tables = PlayersDataTables(root);
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        var opts = new BattleOpts
        {
            data = new SimData.DataSource(tables, null), stageId = stageId, kind = "normal", seed = 0,
            timeLimit = 0, autoFinish = false,
        };
        opts.players.Add(KitShared.M("playerId", "p1", "dp", 99.0));
        if (enemyOverrides != null) opts.enemyOverrides = enemyOverrides;
        var b = new Battle(opts);
        b.Start();
        return b;
    }

    static Unit EnemyAlly(Battle b, string root, int r, int c, string dir = "RIGHT")
    {
        var tables = PlayersDataTables(root);
        var chess = (Dictionary<string, object>)tables["chess"];
        var def = SimData.NormalizeChess(chess["chess_char_3_01_a"] as Dictionary<string, object>);
        var u = b.MakeAlly(b.players[0], def, "op", r, c, new AllyExtra { dir = dir });
        b.Deploy(u, new DeployOpts { initial = false });
        return u;
    }

    static List<object> EnemyIds(List<Unit> xs) => xs.Select(u => (object)(double)u.id).OrderBy(x => (double)x).ToList();

    static readonly string[] EnemyHookNames = { "spawn", "tick", "dealt", "taken", "hitIn", "hitOut", "before", "attack",
        "blocked", "killed", "death", "status", "burst", "otherDeath", "cond", "fire" };

    static Dictionary<string, object> EnemyAbilitySnap(EnemyAbility a)
    {
        bool Has(string h)
        {
            switch (h)
            {
                case "spawn": return a.spawn != null;
                case "tick": return a.tick != null;
                case "dealt": return a.dealt != null;
                case "taken": return a.taken != null;
                case "hitIn": return a.hitIn != null;
                case "hitOut": return a.hitOut != null;
                case "before": return a.before != null;
                case "attack": return a.attack != null;
                case "blocked": return a.blocked != null;
                case "killed": return a.killed != null;
                case "death": return a.death != null;
                case "status": return a.status != null;
                case "burst": return a.burst != null;
                case "otherDeath": return a.otherDeath != null;
                case "cond": return a.cond != null;
                case "fire": return a.fire != null;
                default: return false;
            }
        }
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["hooks"] = EnemyHookNames.Where(Has).Select(h => (object)h).ToList(),
            ["sil"] = a.sil,
            ["cd"] = a.cd,
            ["icd"] = a.icd,
            ["iv"] = a.iv,
            ["sk"] = a.sk != null,
        };
    }

    static Dictionary<string, object> BossBuffsSnap(Unit e)
    {
        var ab = e.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
        var buffs = new List<object>();
        foreach (var bf in e.buffs)
        {
            if (bf.key == null || !bf.key.StartsWith("boss:", StringComparison.Ordinal)) continue;
            buffs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = bf.key,
                ["mods"] = bf.mods == null ? null : bf.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["flags"] = bf.flags == null ? null : bf.flags.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                ["duration"] = double.IsNaN(bf.duration) || double.IsInfinity(bf.duration) ? (object)null : bf.duration,
            });
        }
        var sorted = buffs.Cast<Dictionary<string, object>>()
            .OrderBy(d => (string)d["key"], StringComparer.Ordinal).Cast<object>().ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["form"] = ab?.form,
            ["strikes"] = ab != null && ab.form != null ? (object)ab.strikes : null,
            ["buffs"] = sorted,
        };
    }

    static void CompareEnemyFamilies(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            string key = spec.ValueKind == JsonValueKind.Object && spec.TryGetProperty("key", out var kp)
                ? kp.GetString() : null;
            object got;
            if (name == "registry.keys")
            {
                got = EnemyContent.KITS.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList();
            }
            else if (name == "registry.statsOnly")
            {
                got = EnemyContent.STATS_ONLY.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList();
            }
            else if (name == "registry.bossKeys")
            {
                got = Bosses.BOSS_KEYS.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList();
            }
            else if (name.StartsWith("scenario.", StringComparison.Ordinal))
            {
                var b = EnemiesBattle(root);
                var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 4.0));
                if (e == null) got = KitShared.M("missingEnemy", true);
                else
                {
                    switch (name)
                    {
                        case "scenario.helmLow":
                            e.hp = e.s.maxHp * 0.19;
                            e.MarkDirty();
                            b.Step();
                            break;
                        case "scenario.echoForm":
                            Bosses.SetEchoForm(b, e, "gold");
                            Bosses.EchoHit(b, e);
                            Bosses.EchoHit(b, e);
                            break;
                    }
                    got = BossBuffsSnap(e);
                }
            }
            else if (name.StartsWith("spawn.", StringComparison.Ordinal))
            {
                var b = EnemiesBattle(root);
                var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 4.0));
                if (e == null) got = KitShared.M("missingEnemy", true);
                else
                {
                    var ab = e.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
                    got = KitShared.M("list", (ab?.list ?? new List<EnemyAbility>())
                        .Select(x => (object)EnemyAbilitySnap(x)).ToList());
                }
            }
            else
            {
                var b = EnemiesBattle(root);
                var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 4.0));
                if (e == null) got = KitShared.M("missingEnemy", true);
                else if (!EnemyContent.KITS.TryGetValue(key, out var build)
                         && !(spec.TryGetProperty("family", out var famEl) && famEl.GetString() == "bosses"
                              && Bosses.BOSS_KITS.TryGetValue(key, out var bossBuild)))
                {
                    Fail("enemies family " + name + " C# 侧未登记");
                    continue;
                }
                else
                {
                    var ab = EnemyContent.AbOf(b, e);
                    List<EnemyAbility> list;
                    try
                    {
                        if (spec.TryGetProperty("family", out var famEl2) && famEl2.GetString() == "bosses")
                            list = Bosses.BOSS_KITS[key](ab, e, b, null) ?? new List<EnemyAbility>();
                        else
                            list = EnemyContent.KITS[key](ab, e, b) ?? new List<EnemyAbility>();
                    }
                    catch (Exception ex) { list = new List<EnemyAbility>(); Fail("enemies family " + name + " 构建抛错 " + ex.Message); }
                    got = KitShared.M("list", list.Select(x => (object)EnemyAbilitySnap(x)).ToList());
                }
            }
            CheckStr("enemies family " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("enemies families: " + n + " 项");
    }

    static void CompareEnemies(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            string key = spec.TryGetProperty("key", out var ke) ? ke.GetString() : null;
            object got;
            switch (name)
            {
                case "ab.merge":
                {
                    var ov = J(spec.GetProperty("ov")) as Dictionary<string, object>;
                    var b = EnemiesBattle(root, new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
                    {
                        [key] = ov,
                    });
                    var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 4.0));
                    var ab = EnemyContent.AbOf(b, e);
                    var skills = new List<object>();
                    foreach (var kv in ab.sk.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                        skills.Add(KitShared.L(kv.Key, kv.Value.cd, kv.Value.icd, kv.Value.sp, (double)kv.Value.slot,
                            kv.Value.bb, kv.Value.bs));
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = ab.key,
                        ["tKeys"] = ab.t.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList(),
                        ["tX"] = ab.t.TryGetValue("attack@x", out var tx) ? tx : null,
                        ["skills"] = skills,
                        ["origMaxHp"] = ab.origMaxHp,
                    };
                    break;
                }
                case "ability.dispatch":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 5.0));
                    var log = new List<object>();
                    e.mem["ev"] = log;
                    var a1 = new EnemyAbility
                    {
                        iv = 0.5,
                        tick = (bb, ee, aa, dt) => { log.Add(KitShared.L("tick", dt > 0)); return null; },
                    };
                    var a2 = new EnemyAbility
                    {
                        sil = true,
                        hitIn = (ctx, bb, ee, aa, ab) => { log.Add(KitShared.L("hitIn")); return null; },
                        status = (ctx, bb, ee, aa, ab) =>
                        {
                            log.Add(KitShared.L("status", KitShared.Get(ctx, "status")));
                            return null;
                        },
                    };
                    var a3 = new EnemyAbility
                    {
                        cd = 1, left = 1,
                        cond = (bb, ee, aa) => true,
                        fire = (bb, ee, aa) => log.Add(KitShared.L("fire")),
                    };
                    EnemyContent.Attach(b, e, new List<EnemyAbility> { a1, a2, a3 });
                    for (int i = 0; i < 60; i++) b.Step();
                    var after = new List<object>(log);
                    b.ApplyStatus(e, "silence", new StatusOpts { duration = 5 });
                    for (int i = 0; i < 30; i++) b.Step();
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["after"] = after,
                        ["silent"] = new List<object>(log),
                        ["casts"] = a3.casts,
                        ["left"] = a3.left ?? 0,
                    };
                    break;
                }
                case "helpers.selection":
                {
                    var b = EnemiesBattle(root);
                    var a1 = EnemyAlly(b, root, 10, 4);
                    var a2 = EnemyAlly(b, root, 11, 4);
                    var a3 = EnemyAlly(b, root, 10, 7);
                    a3.hidden = true;
                    var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 5.0));
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["tiles"] = EnemyIds(EnemyContent.AlliesInTiles(b, 10, 4, "plus", 1)),
                        ["box"] = EnemyIds(EnemyContent.AlliesInTiles(b, 10, 4, "box", 1)),
                        ["near"] = EnemyIds(EnemyContent.TargetsNear(b, e, 3)),
                        ["all"] = EnemyIds(EnemyContent.AllTargets(b, e)),
                        ["area"] = EnemyIds(EnemyContent.AreaAllies(b, e, 10, 4, 2)),
                        ["aura"] = EnemyIds(EnemyContent.AuraAllies(b, e, 10, 4, 2)),
                        ["field"] = EnemyIds(EnemyContent.FieldAllies(b, e)),
                        ["locked"] = EnemyIds(EnemyContent.TargetAndArea(a1, new List<Unit> { a2, a3 })),
                        ["prio"] = EnemyIds(EnemyContent.ByPriority(e, new List<Unit> { a2, a1 })),
                    };
                    break;
                }
                case "helpers.damage":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 5.0));
                    double hp0 = u.hp, ehp0 = e.hp;
                    double d1 = EnemyContent.Hurt(b, e, u, 37, "phys");
                    double d2 = EnemyContent.Elem(b, e, u, "erosion", 21);
                    double d3 = EnemyContent.Hurt(b, e, u, 11, "arts");
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["d1"] = d1, ["d2"] = d2, ["d3"] = d3,
                        ["dh"] = hp0 - u.hp, ["eh"] = ehp0 - e.hp,
                        ["alive"] = KitShared.L(u.alive, e.alive),
                    };
                    break;
                }
                case "helpers.misc":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 5.0));
                    EnemyContent.SetHits(e, 5);
                    var before = KitShared.M("maxHp", e.@base["maxHp"], "hp", e.hp);
                    EnemyContent.HitCount(b, e, true, false);
                    EnemyContent.SetForm(b, e, "form2");
                    EnemyContent.Expose(b, u, 3, 1.5);
                    var h = EnemyContent.Zone(b, 4, 10, 1, 1.0,
                        (x, y, r) => b.AlliesInRadius(x, y, r),
                        xs => { foreach (var a in xs) EnemyContent.Hurt(b, e, a, 5); }, 0.5);
                    for (int i = 0; i < 40; i++) b.Step();
                    var exposed = u.buffs.Where(x => x.key == "ab:exposed").Select(x => (object)KitShared.L(
                        x.timeLeft,
                        x.mods == null ? null : x.mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal)))
                        .ToList();
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["before"] = before,
                        ["form"] = e.form,
                        ["hit"] = EnemyContent.IsHitCount(e),
                        ["exposed"] = exposed,
                        ["zoneCancelled"] = h != null && h.cancelled,
                        ["uHpLoss"] = u.hp < u.s.maxHp,
                    };
                    break;
                }
                case "helpers.children":
                {
                    var b = EnemiesBattle(root);
                    var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 4.0,
                        "route", KitShared.M("motion", "WALK", "start", KitShared.L(10.0, 4.0),
                            "end", KitShared.L(10.0, 12.0),
                            "checkpoints", KitShared.L(KitShared.M("r", 10.0, "c", 9.0)))));
                    var kids = EnemyContent.SpawnChildren(b, e, key, 3);
                    var rem = EnemyContent.RemainingRoute(e);
                    var stay = EnemyContent.StayRoute(e, 9);
                    double R2(double v) => Math.Round(v * 100) / 100;
                    var tiles = kids.Select(k => (object)KitShared.L(R2(k.y), R2(k.x))).ToList();
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["n"] = (double)kids.Count,
                        ["tiles"] = tiles,
                        ["remKeys"] = rem.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k).ToList(),
                        ["remEnd"] = rem.TryGetValue("end", out var re) ? re : null,
                        ["staySteps"] = stay.TryGetValue("steps", out var ss) ? ss : null,
                        ["sameKey"] = kids.All(k => k.defId == e.defId),
                    };
                    break;
                }
                case "ability.canCast":
                {
                    var b = EnemiesBattle(root);
                    var e = b.SpawnEnemy(key, KitShared.M("row", 10.0, "col", 4.0));
                    var list = new List<object>();
                    list.Add(EnemyContent.CanCast(e, false, b));
                    e.unbalanceUntil = 2;
                    b.time = 1;
                    list.Add(EnemyContent.CanCast(e, false, b));
                    b.time = 3;
                    list.Add(EnemyContent.CanCast(e, false, b));
                    b.ApplyStatus(e, "silence", new StatusOpts { duration = 2 });
                    list.Add(EnemyContent.CanCast(e, false, b));
                    list.Add(EnemyContent.CanCast(e, true, b));
                    got = list;
                    break;
                }
                default:
                    Fail("enemies: 未知场景 " + name);
                    continue;
            }
            CheckStr("enemies " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("enemies: " + n + " 项");
    }
}
