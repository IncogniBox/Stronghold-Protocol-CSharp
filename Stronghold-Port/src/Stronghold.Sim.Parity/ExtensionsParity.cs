// Stronghold.Sim.Parity / ExtensionsParity.cs
//
// content/extensions.js 的对拍：kit 别名与优先级、动作预算、注册冲突/官方覆盖/封存、模块安装顺序与错误隔离、
// 敌人 builder、meta 注册、注册清单与重置。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> ErrLabels(Battle b)
        => b.errors.Select(e => KitShared.Get(e, "label") as string ?? "")
            .OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();

    static void CompareExtensions(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var tables = PlayersDataTables(root);
        var chess = (Dictionary<string, object>)tables["chess"];
        var chessRec = chess["chess_char_3_01_a"] as Dictionary<string, object>;
        Battle NewBattle() => DslBattle(root);
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "ext.register.kit":
                {
                    Extensions.Reset();
                    var b = NewBattle();
                    var calls = new List<object>();
                    var plugin = new ExtPlugin { id = "test_pack", budget = 2.0 };
                    Extensions.RegisterKit(plugin, "chess_x_9_99_a", (bb, ch, d) => KitShared.M(
                        "skill", new SkillSpec { kind = "duration", duration = 1.0 },
                        "install", (Action<Battle, Unit>)((b2, u2) => calls.Add("i"))));
                    var def = SimData.NormalizeChess(chessRec);
                    def["baseId"] = "chess_x_9_99";
                    var raw = new Dictionary<string, object>(
                        def["raw"] as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal)
                    {
                        ["dsl"] = KitShared.M("dsl", 2.0),
                    };
                    def["raw"] = raw;
                    Dictionary<string, object> built = null;
                    string threw = null;
                    try
                    {
                        var f = Content.KitOf(def);
                        built = f?.Invoke(new Dictionary<string, object>(StringComparer.Ordinal),
                            new Dictionary<string, object>(chessRec, StringComparer.Ordinal), def);
                    }
                    catch (DslException e) { threw = e.code ?? "no-code"; }
                    var install = KitShared.Get(built, "install") as Action<Battle, Unit>;
                    for (int i = 0; i < 3; i++)
                    {
                        try { install?.Invoke(b, null); } catch { /* charge 失败不抛 */ }
                    }
                    got = KitShared.M(
                        "keys", Extensions.EXTENSIONS.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                        "threw", threw,
                        "skillKind", (KitShared.Get(built, "skill") as SkillSpec)?.kind,
                        "installCalls", (double)calls.Count,
                        "used", DslBudget.Used(b, "test_pack"),
                        "disabled", DslBudget.Disabled(b, "test_pack"),
                        "errors", b.errorCount,
                        "errorLabels", ErrLabels(b));
                    break;
                }
                case "ext.conflicts":
                {
                    Extensions.Reset();
                    var codes = new Dictionary<string, object>(StringComparer.Ordinal);
                    void Cap(string k, Action fn)
                    {
                        try { fn(); codes[k] = null; }
                        catch (DslException e) { codes[k] = e.code ?? "no-code"; }
                        catch { codes[k] = "no-code"; }
                    }
                    var p = new ExtPlugin { id = "p1", budget = 10.0 };
                    Content.KitBuilder Bld = (bb, ch, d) => new Dictionary<string, object>(StringComparer.Ordinal);
                    Cap("dup", () => { Extensions.RegisterKit(p, "x1", Bld); Extensions.RegisterKit(p, "x1", Bld); });
                    Cap("badId", () => Extensions.RegisterKit(p, "bad id!", Bld));
                    Cap("officialNoOverride", () => Extensions.RegisterKit(p, "chess_char_1_01_a", Bld));
                    Cap("officialOverride", () => Extensions.RegisterKit(
                        new ExtPlugin { id = "p2", overrides = KitShared.L("chess_char_1_01_a") }, "chess_char_1_01_a", Bld));
                    Cap("notFn", () => Extensions.RegisterKit(p, "x2", null));
                    Extensions.Seal();
                    Cap("afterSeal", () => Extensions.RegisterKit(p, "x3", Bld));
                    got = KitShared.M(
                        "codes", codes,
                        "registrations", Extensions.Registrations().Select(r => KitShared.Get(r, "key") as string)
                            .OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());
                    break;
                }
                case "ext.install":
                {
                    Extensions.Reset();
                    var b = NewBattle();
                    var order = new List<object>();
                    Extensions.RegisterContent(new ExtPlugin { id = "pA" }, KitShared.M(
                        "id", "modA", "install", (Action<Battle>)(_ => order.Add("A"))));
                    Extensions.RegisterContent(new ExtPlugin { id = "pB" }, KitShared.M(
                        "id", "modB", "install", (Action<Battle>)(_ => { order.Add("B"); throw new Exception("boom"); })));
                    Extensions.RegisterContent(new ExtPlugin { id = "pC" }, KitShared.M(
                        "id", "modC", "install", (Action<Battle>)(_ => order.Add("C"))));
                    string enemyKey = BondEnemyKey(root);
                    Extensions.RegisterEnemy(new ExtPlugin { id = "pE" }, enemyKey,
                        def => KitShared.M("install", (Action<Battle, Unit>)((b2, e) => order.Add("E:" + e.defId))));
                    Extensions.Install(b);
                    string afterInstall = string.Join(",", order.Select(x => Convert.ToString(x)));
                    b.SpawnEnemy(enemyKey, KitShared.M("pos", KitShared.L(10.0, 5.0)));
                    got = KitShared.M(
                        "afterInstall", afterInstall,
                        "afterSpawn", string.Join(",", order.Select(x => Convert.ToString(x))),
                        "errorLabels", ErrLabels(b));
                    break;
                }
                case "ext.meta":
                {
                    Extensions.Reset();
                    Extensions.RegisterContent(new ExtPlugin { id = "pM" }, KitShared.M(
                        "id", "modM",
                        "registerMeta", (Action<Dictionary<string, object>>)(reg =>
                        {
                            var register = KitShared.Get(reg, "register") as Action<string, Dictionary<string, object>>;
                            register?.Invoke("meta.x", KitShared.M("run", (Action)(() => { })));
                            register?.Invoke("meta.y", KitShared.M("run", (Action)(() => { })));
                        })));
                    var items = new List<object>();
                    var registry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["register"] = (Action<string, Dictionary<string, object>>)((k, h) =>
                            items.Add(KitShared.L(k, KitShared.Get(h, "run") is Delegate ? "function" : "object"))),
                    };
                    Extensions.RegisterExtensionMeta(registry);
                    got = KitShared.M("items", items);
                    break;
                }
                case "ext.reset":
                {
                    Extensions.Reset();
                    Extensions.RegisterKit(new ExtPlugin { id = "pR" }, "r1",
                        (bb, ch, d) => new Dictionary<string, object>(StringComparer.Ordinal));
                    Extensions.RegisterMeta(new ExtPlugin { id = "pR" }, "m1", KitShared.M("run", (Action)(() => { })));
                    var before = Extensions.Registrations()
                        .Select(r => (KitShared.Get(r, "key") as string) + "=" + (KitShared.Get(r, "pluginId") as string))
                        .OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
                    Extensions.Seal();
                    string sealedCode = null;
                    try
                    {
                        Extensions.RegisterKit(new ExtPlugin { id = "pR" }, "r2",
                            (bb, ch, d) => new Dictionary<string, object>(StringComparer.Ordinal));
                    }
                    catch (DslException e) { sealedCode = e.code; }
                    Extensions.Reset();
                    got = KitShared.M(
                        "before", before, "sealedCode", sealedCode,
                        "afterKeys", (double)Extensions.EXTENSIONS.Count,
                        "afterRegs", (double)Extensions.Registrations().Count);
                    break;
                }
                default:
                    Fail("extensions: 未知场景 " + name);
                    continue;
            }
            CheckStr("extensions " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("extensions: " + n + " 项");
    }
}
