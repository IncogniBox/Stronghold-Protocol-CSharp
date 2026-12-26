// Stronghold.Sim.Parity / DslParity.cs
//
// content/dsl（validate / compile / vocab）的对拍：结构检查、值表达式、条件、编译结果与天赋动作。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> DslProblems(List<DslProblem> problems)
        => problems.Select(p => (object)KitShared.M("code", p.code, "path", p.path, "zh", p.zh)).ToList();

    static object DslValidateSnap(Dictionary<string, object> spec, string kind = null)
    {
        var (ok, problems) = kind == "prep"
            ? DslValidate.ValidatePrepSpec(spec, "p1_test")
            : DslValidate.Validate(spec);
        return KitShared.M("ok", ok, "problems", DslProblems(problems));
    }

    static Dictionary<string, object> DslEnvOf(Battle b, string root, string pluginId = "p1_test", double budget = 8000,
        Dictionary<string, object> bb = null)
    {
        var tables = PlayersDataTables(root);
        var chess = (Dictionary<string, object>)tables["chess"];
        return KitShared.M(
            "bb", bb ?? KitShared.M("atk", 0.25, "dur", 4.0),
            "chess", chess["chess_char_3_01_a"],
            "def", null, "pluginId", pluginId, "budget", budget, "spec", new Dictionary<string, object>(StringComparer.Ordinal));
    }

    static DslEnv DslEnv(Dictionary<string, object> d)
        => new DslEnv
        {
            bb = KitShared.Obj(d, "bb"),
            chess = KitShared.Obj(d, "chess"),
            def = KitShared.Obj(d, "def"),
            pluginId = KitShared.Get(d, "pluginId") as string,
            budget = KitShared.Num(KitShared.Get(d, "budget"), 8000),
            spec = KitShared.Obj(d, "spec"),
        };

    static object HitStatusSnap(object v)
    {
        if (!(v is HitStatusSpec hs)) return v;
        // JS 的 duration 缺省时是 undefined（canon 丢键），C# 用 0 表示缺省
        return hs.duration == 0
            ? (object)KitShared.M("key", hs.key)
            : KitShared.M("key", hs.key, "duration", hs.duration);
    }

    static Battle DslBattle(string root)
    {
        var tables = PlayersDataTables(root);
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        var opts = new BattleOpts
        {
            data = new SimData.DataSource(tables, null), stageId = stageId, kind = "normal", seed = 0,
            timeLimit = 0, autoFinish = false, content = "kits",
        };
        opts.players.Add(KitShared.M("playerId", "p1", "dp", 99.0));
        var b = new Battle(opts);
        b.Start();
        return b;
    }

    static void CompareDsl(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "dsl.validate.good":
                {
                    var good = KitShared.M(
                        "dsl", 1.0, "pluginId", "p1_test", "budget", 100.0,
                        "skill", KitShared.M("kind", "duration", "duration", KitShared.M("bb", "dur", "default", 3.0),
                            "mods", KitShared.M("atkPct", KitShared.M("bb", "atk"))),
                        "talents", KitShared.L(KitShared.M("when", "deploy",
                            "do", KitShared.L(KitShared.M("damage", KitShared.M("target", "self", "amount", 10.0))))),
                        "trait", KitShared.M("mods", KitShared.M("defPct", 0.1)));
                    got = DslValidateSnap(good);
                    break;
                }
                case "dsl.validate.errors":
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["shape"] = DslValidateSnap(null),
                        ["version"] = DslValidateSnap(KitShared.M("dsl", 2.0)),
                        ["pluginId"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "bad id!")),
                        ["budget"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p", "budget", 0.0)),
                        ["trigger"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "nope")))),
                        ["every"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "every", "seconds", 0.0)))),
                        ["hpBelow"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "hpBelow", "below", 2.0)))),
                        ["cond"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "deploy", "if", KitShared.M("nope", 1.0))))),
                        ["action"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "deploy", "do", KitShared.L(
                                KitShared.M("damage", KitShared.M("amount", 1.0), "heal", KitShared.M("amount", 1.0))))))),
                        ["target"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "deploy", "do", KitShared.L(
                                KitShared.M("damage", KitShared.M("target", "nope", "amount", 1.0))))))),
                        ["value"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "deploy", "do", KitShared.L(
                                KitShared.M("damage", KitShared.M("amount", KitShared.M("bb", "x", "mul", KitShared.L(1.0))))))))),
                        ["div0"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "talents", KitShared.L(KitShared.M("when", "deploy", "do", KitShared.L(
                                KitShared.M("damage", KitShared.M("amount", KitShared.M("div", KitShared.L(1.0, 0.0))))))))),
                        ["skill"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "skill", KitShared.M("kind", "nope"))),
                        ["meta"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p",
                            "meta", KitShared.M("key", "bad", "on", KitShared.L()))),
                        ["loop"] = DslValidateSnap(KitShared.M("dsl", 1.0, "pluginId", "p", "loop", 1.0)),
                    };
                    got = outp;
                    break;
                }
                case "dsl.prep":
                {
                    var good = KitShared.M("dsl", 1.0, "pluginId", "p1_test",
                        "meta", KitShared.M("key", "effect:p1_test:foo",
                            "on", KitShared.L(KitShared.M("when", "roundStart",
                                "do", KitShared.L(KitShared.M("funds", KitShared.M("amount", 2.0)))))));
                    var bad = KitShared.M("dsl", 1.0, "pluginId", "p1_test",
                        "meta", KitShared.M("key", "effect:other:foo", "on", KitShared.L()));
                    got = KitShared.M(
                        "good", KitShared.M("ok", DslValidate.ValidatePrepSpec(good, "p1_test").ok),
                        "bad", DslValidateSnap(bad, "prep"));
                    break;
                }
                case "dsl.value":
                {
                    var b = DslBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    var envD = DslEnvOf(b, root);
                    var env = DslEnv(envD);
                    var rt = DslVocab.MakeRuntime(b, u, env);
                    var cases = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["number"] = 2.5, ["bool"] = true, ["nil"] = null, ["string"] = "1.5",
                        ["bb"] = KitShared.M("bb", "atk"), ["bbDefault"] = KitShared.M("bb", "none", "default", 0.7),
                        ["talent"] = KitShared.M("talent", KitShared.L(0.0, "atk")),
                        ["trait"] = KitShared.M("trait", "atk"),
                        ["stat"] = KitShared.M("stat", "atk"),
                        ["statTarget"] = KitShared.M("stat", "maxHp", "of", "target"),
                        ["mul"] = KitShared.M("mul", KitShared.L(2.0, KitShared.M("bb", "atk"), 3.0)),
                        ["add"] = KitShared.M("add", KitShared.L(1.0, 2.0, KitShared.M("bb", "dur"))),
                        ["sub"] = KitShared.M("sub", KitShared.L(10.0, 3.0, 2.0)),
                        ["div"] = KitShared.M("div", KitShared.L(9.0, 3.0, 2.0)),
                        ["div0"] = KitShared.M("div", KitShared.L(1.0, 0.0)),
                        ["min"] = KitShared.M("min", KitShared.L(3.0, 1.0, 2.0)),
                        ["max"] = KitShared.M("max", KitShared.L(3.0, 1.0, 2.0)),
                        ["unknown"] = KitShared.M("nope", 1.0),
                        ["emptyArr"] = KitShared.M("add", KitShared.L()),
                    };
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in cases) outp[kv.Key] = DslVocab.ResolveValue(kv.Value, env, rt);
                    got = outp;
                    break;
                }
                case "dsl.mods":
                {
                    var b = DslBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    var env = DslEnv(DslEnvOf(b, root));
                    var rt = DslVocab.MakeRuntime(b, u, env);
                    got = KitShared.M("mods", DslVocab.ResolveMods(
                        KitShared.M("atkPct", KitShared.M("bb", "atk"), "flat", 3.0, "bad", KitShared.M("nope", 1.0)),
                        env, rt));
                    break;
                }
                case "dsl.cond":
                {
                    var b = DslBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    b.SpawnEnemy(BondEnemyKey(root), KitShared.M("pos", KitShared.L(10.0, 5.0)));
                    b.Step(); // 敌人空间索引在 step 里建立
                    b.players[0].bonds = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["yanShip"] = KitShared.M("count", 3.0, "active", true, "tier", 2.0, "layers", 1.0),
                    };
                    var env = DslEnv(DslEnvOf(b, root, bb: KitShared.M("below", 2.0)));
                    var rt = DslVocab.MakeRuntime(b, u, env);
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["none"] = DslVocab.EvalCond(null, rt),
                        ["selfHpBelowFalse"] = DslVocab.EvalCond(KitShared.M("selfHpBelow", 0.5), rt),
                        ["enemies"] = DslVocab.EvalCond(KitShared.M("enemiesInRange", 1.0), rt),
                        ["enemiesMany"] = DslVocab.EvalCond(KitShared.M("enemiesInRange", 99.0), rt),
                        ["bond"] = DslVocab.EvalCond(KitShared.M("bondActive", "yanShip"), rt),
                        ["bondTier"] = DslVocab.EvalCond(KitShared.M("bondActive", KitShared.M("id", "yanShip", "tier", 3.0)), rt),
                        ["bondMissing"] = DslVocab.EvalCond(KitShared.M("bondActive", "nope"), rt),
                        ["skillActiveNo"] = DslVocab.EvalCond(KitShared.M("skillActive", true), rt),
                        ["targetHasNo"] = DslVocab.EvalCond(KitShared.M("targetHas", "stun"), rt),
                    };
                    break;
                }
                case "dsl.compile":
                {
                    var spec = KitShared.M(
                        "dsl", 1.0, "pluginId", "p1_test", "budget", 50.0,
                        "skill", KitShared.M(
                            "kind", "duration", "duration", KitShared.M("bb", "dur", "default", 3.0),
                            "mods", KitShared.M("atkPct", KitShared.M("bb", "atk")),
                            "flags", KitShared.M("stun", KitShared.M("bb", "stun")),
                            "targeting", KitShared.M("maxTargets", 2.0, "rangeExtend", 1.0),
                            "attack", KitShared.M("atkScale", 1.5, "onHitStatus", KitShared.M("key", "stun", "duration", 1.0)),
                            "on", KitShared.M("start", KitShared.L(KitShared.M("damage",
                                KitShared.M("target", "self", "amount", 10.0))))),
                        "skills", KitShared.M(
                            "default", KitShared.M("kind", "instant", "duration", 2.0),
                            "other", KitShared.M("kind", "ammo", "ammo", 3.0)),
                        "talents", KitShared.L(KitShared.M("when", "deploy",
                            "do", KitShared.L(KitShared.M("damage", KitShared.M("amount", 5.0))))),
                        "trait", KitShared.M("mods", KitShared.M("defPct", 0.1), "onHitStatus", KitShared.M("key", "cold")));
                    var kit = DslCompile.CompileDsl(spec, new DslOpts
                    {
                        bb = KitShared.M("atk", 0.2, "dur", 4.0, "stun", 0.0),
                        pluginId = "p1_test",
                    });
                    var sk = (SkillSpec)kit["skill"];
                    var skills = kit.TryGetValue("skills", out var sv) && sv is Dictionary<string, object> sd
                        ? sd.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList()
                        : new List<object>();
                    var atk = sk.attack;
                    var trait = KitShared.Obj(kit, "trait");
                    got = KitShared.M(
                        "skill", KitShared.M(
                            "kind", sk.kind, "id", sk.id, "duration", sk.duration, "ammo", sk.ammo,
                            "mods", sk.mods, "flags", sk.flags,
                            "targeting", sk.targeting == null ? null : KitShared.M(
                                "maxTargets", sk.targeting.maxTargets, "rangeExtend", sk.targeting.rangeExtend),
                            "attack", atk == null ? null : KitShared.M(
                                "atkScale", KitShared.Get(atk, "atkScale"),
                                "onHitStatus", HitStatusSnap(KitShared.Get(atk, "onHitStatus"))),
                            "hasStart", sk.onStart != null),
                        "skills", skills,
                        "skillCount", (double)skills.Count,
                        "talents", kit.TryGetValue("talents", out var tv) && tv is List<object> tl ? (double)tl.Count : 0.0,
                        "trait", trait == null ? null : KitShared.M(
                            "mods", KitShared.Get(trait, "mods"),
                            "onHitStatus", HitStatusSnap(KitShared.Get(trait, "onHitStatus"))));
                    break;
                }
                case "dsl.run":
                {
                    object RunTalent(double budget)
                    {
                        var b = DslBattle(root);
                        var u = EnemyAlly(b, root, 10, 4);
                        var e = b.SpawnEnemy(BondEnemyKey(root), KitShared.M("pos", KitShared.L(10.0, 5.0)));
                        var env = DslEnv(DslEnvOf(b, root, budget: budget, bb: new Dictionary<string, object>(StringComparer.Ordinal)));
                        var talent = KitShared.M("when", "deploy", "do", KitShared.L(
                            KitShared.M("damage", KitShared.M("target", KitShared.M("enemiesInRadius", 3.0), "amount", 100.0, "type", "true")),
                            KitShared.M("damage", KitShared.M("target", KitShared.M("enemiesInRadius", 3.0), "amount", 100.0, "type", "true"))));
                        DslVocab.InstallTrigger(talent, b, u, env);
                        double hp0 = e.hp;
                        b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = u, ["initial"] = false });
                        return KitShared.M("hp0", hp0, "hp", e.hp);
                    }
                    got = KitShared.M("normal", RunTalent(8000), "budget1", RunTalent(1));
                    break;
                }
                case "dsl.kitOf":
                {
                    var tables = PlayersDataTables(root);
                    var chess = (Dictionary<string, object>)tables["chess"];
                    var chessRec = chess["chess_char_3_01_a"] as Dictionary<string, object>;
                    var def = SimData.NormalizeChess(chessRec);
                    if (!(def["raw"] is Dictionary<string, object> raw))
                    {
                        raw = new Dictionary<string, object>(StringComparer.Ordinal);
                        def["raw"] = raw;
                    }
                    raw["pluginId"] = "p1_test";
                    raw["dsl"] = KitShared.M("dsl", 1.0, "pluginId", "p1_test",
                        "skill", KitShared.M("kind", "duration", "duration", KitShared.M("bb", "dur", "default", 3.0)),
                        "talents", KitShared.L(KitShared.M("when", "deploy",
                            "do", KitShared.L(KitShared.M("damage", KitShared.M("amount", 5.0))))));
                    var build = Content.KitOf(def);
                    var kit = build?.Invoke(KitShared.M("atk", 0.2, "dur", 4.0), chessRec, def);
                    var sk = kit != null ? KitShared.Get(kit, "skill") as SkillSpec : null;
                    var talents = kit != null ? KitShared.Get(kit, "talents") as List<object> : null;
                    got = KitShared.M(
                        "hasBuilder", build != null, "kind", sk?.kind, "duration", sk?.duration,
                        "talents", (double)(talents?.Count ?? 0));
                    break;
                }
                case "dsl.skillSpec":
                {
                    var tables = PlayersDataTables(root);
                    var chess = (Dictionary<string, object>)tables["chess"];
                    var chessRec = chess["chess_char_3_01_a"] as Dictionary<string, object>;
                    Dictionary<string, object> WithRawSpec(Dictionary<string, object> specObj)
                    {
                        var def = SimData.NormalizeChess(chessRec);
                        var rawCopy = new Dictionary<string, object>(
                            def["raw"] as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal);
                        rawCopy["skillSpec"] = specObj;
                        def["raw"] = rawCopy;
                        return def;
                    }
                    var spec = KitShared.M("kind", "duration", "duration", 2.0, "spCost", 10.0,
                        "mods", KitShared.M("atkPct", 0.1), "targeting", KitShared.M("maxTargets", 2.0),
                        "attack", KitShared.M("dmgType", "arts", "atkScale", 1.2));
                    var chess2 = new Dictionary<string, object>(chessRec, StringComparer.Ordinal)
                    {
                        ["talentMods"] = KitShared.M("atkPct", 0.1),
                    };
                    var defGood = WithRawSpec(spec);
                    var build = Content.KitOf(defGood);
                    var kit = build?.Invoke(new Dictionary<string, object>(StringComparer.Ordinal), chess2, defGood);
                    var skills = kit != null ? KitShared.Get(kit, "skills") as Dictionary<string, object> : null;
                    var sk = skills != null && skills.Count > 0 ? skills.Values.First() as SkillSpec : null;
                    var atk = sk?.attack;
                    string badCode = null;
                    try
                    {
                        var defBad = WithRawSpec(KitShared.M("kind", "nope"));
                        Content.KitOf(defBad)?.Invoke(new Dictionary<string, object>(StringComparer.Ordinal), chess2, defBad);
                    }
                    catch (DslException e) { badCode = e.code ?? "no-code"; }
                    got = KitShared.M(
                        "hasBuilder", build != null,
                        "skillKeys", skills == null ? new List<object>() : skills.Keys.Cast<object>().ToList(),
                        "kind", sk?.kind, "duration", sk?.duration,
                        "maxTargets", sk?.targeting?.maxTargets,
                        "dmgType", atk != null ? KitShared.Get(atk, "dmgType") : null,
                        "atkScale", atk != null ? KitShared.Get(atk, "atkScale") : null,
                        "talents", kit != null && KitShared.Get(kit, "talents") is List<object> tl ? (double)tl.Count : 0.0,
                        "badCode", badCode);
                    break;
                }
                case "dsl.contentFault":
                {
                    var b = DslBattle(root);
                    var tables = PlayersDataTables(root);
                    var chess = (Dictionary<string, object>)tables["chess"];
                    var chessRec = chess["chess_char_3_01_a"] as Dictionary<string, object>;
                    var def = SimData.NormalizeChess(chessRec);
                    var rawCopy = new Dictionary<string, object>(
                        def["raw"] as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal)
                    {
                        ["dsl"] = KitShared.M("dsl", 2.0, "pluginId", "p1_test"),
                    };
                    def["raw"] = rawCopy;
                    var u = b.MakeAlly(b.players[0], def, "op", 10, 4, new AllyExtra { dir = "RIGHT" });
                    bool threw = false;
                    try { Content.SetupUnitKit(b, u); }
                    catch { threw = true; }
                    got = KitShared.M("threw", threw, "fault", b.contentFault == null ? null
                        : (object)KitShared.M("layer", KitShared.Get(b.contentFault, "layer"),
                            "code", KitShared.Get(b.contentFault, "code")));
                    break;
                }
                default:
                    Fail("dsl: 未知场景 " + name);
                    continue;
            }
            CheckStr("dsl " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("dsl: " + n + " 项");
    }
}
