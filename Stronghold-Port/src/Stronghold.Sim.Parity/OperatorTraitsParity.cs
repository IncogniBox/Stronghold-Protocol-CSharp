// Stronghold.Sim.Parity / OperatorTraitsParity.cs
//
// public/js/battle/operatorTraits.js 的可判定部分：表过滤 / 三道门 / 匹配 / 条件拆分 / selfActive 展开 /
// layers 预算 getter / 路由键与 addLayers 改写 / elementBurst 冷却与 deploySeq 重置。
// 桩 Battle / vocab 与 dump 里的一致（dump 用 `installOperatorTraits(raw, base)` 指向同一组桩）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareOperatorTraits(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var rawEmpty = FromJson(spec.GetProperty("rawEmpty")) as Dictionary<string, object>;
            var rawOne = FromJson(spec.GetProperty("rawOne")) as Dictionary<string, object>;
            var rawTwo = FromJson(spec.GetProperty("rawTwo")) as Dictionary<string, object>;
            var cases = new List<object>();

            // 1. 空表
            {
                var b = new FakeTraitBattle();
                var kit = b.Setup(OperatorTraits.TraitTable(rawEmpty), OTUnit("c1", false));
                cases.Add(OTDict(("name", "empty-table"), ("kit", kit), ("logLen", (double)b.log.Count), ("events", (double)b.events.Count)));
            }

            // 2. 有表 → 空表
            {
                var b = new FakeTraitBattle();
                b.table = OperatorTraits.TraitTable(rawOne);
                b.table = OperatorTraits.TraitTable(rawEmpty);
                var kit = b.Setup(b.table, OTUnit("c1", false));
                cases.Add(OTDict(("name", "table-then-empty"), ("kit", kit), ("logLen", (double)b.log.Count)));
            }

            // 3. 三道门
            {
                var b1 = new FakeTraitBattle { contentMode = "sim" };
                b1.Setup(OperatorTraits.TraitTable(rawOne), OTUnit("c1", false));
                cases.Add(OTDict(("name", "gate-content-mode"), ("logLen", (double)b1.log.Count)));

                var b2 = new FakeTraitBattle();
                b2.Setup(OperatorTraits.TraitTable(rawOne), OTUnit("c1", false, new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "token" }));
                cases.Add(OTDict(("name", "gate-kind"), ("logLen", (double)b2.log.Count)));

                var b3 = new FakeTraitBattle();
                var u3 = OTUnit("c1", false);
                ((Dictionary<string, object>)u3["mem"])["operatorTraitsInstalled"] = true;
                b3.Setup(OperatorTraits.TraitTable(rawOne), u3);
                cases.Add(OTDict(("name", "gate-mem"), ("logLen", (double)b3.log.Count), ("flag", OTGet((Dictionary<string, object>)u3["mem"], "operatorTraitsInstalled"))));
            }

            // 4. charId + elite
            {
                Func<string, bool, Dictionary<string, object>> mk = (charId, golden) =>
                {
                    var b = new FakeTraitBattle();
                    b.Setup(OperatorTraits.TraitTable(rawTwo), OTUnit(charId, golden));
                    return OTDict(("log", (double)b.log.Count), ("events", (double)b.events.Count));
                };
                cases.Add(OTDict(
                    ("name", "match"),
                    ("hit", mk("c1", false)),
                    ("eliteOnGolden", mk("c2", true)),
                    ("eliteOnPlain", mk("c2", false)),
                    ("plainOnGolden", mk("c1", true)),
                    ("otherChar", mk("c3", false))));
            }

            // 5. 条件拆分 + env
            {
                var b = new FakeTraitBattle();
                b.Setup(OperatorTraits.TraitTable(rawOne), OTUnit("c1", false));
                var log = (Dictionary<string, object>)b.log[0];
                var entry = (Dictionary<string, object>)log["entry"];
                var env = (Dictionary<string, object>)log["env"];
                cases.Add(OTDict(
                    ("name", "install-shape"),
                    ("logLen", (double)b.log.Count),
                    ("when", OTGet(entry, "when")),
                    ("ifKeys", KeysOf((Dictionary<string, object>)OTGet(entry, "if"))),
                    ("ifExtra", OTGet((Dictionary<string, object>)OTGet(entry, "if"), "extra")),
                    ("env", env),
                    ("doLen", (double)((List<object>)OTGet(entry, "do")).Count)));
            }

            // 6. lower 形状
            {
                var b = new FakeTraitBattle();
                b.Setup(OperatorTraits.TraitTable(rawOne), OTUnit("c1", false));
                var entry = (Dictionary<string, object>)((Dictionary<string, object>)b.log[0])["entry"];
                var doNode = (List<object>)OTGet(entry, "do");
                var keys = new List<object>();
                var bonds = new List<object>();
                var views = new List<object>();
                foreach (var node in doNode)
                {
                    var nd = (Dictionary<string, object>)node;
                    keys.Add(KeysOf(nd));
                    var layers = OTLayers(OTGet(nd, "layers"));
                    bonds.Add(OTLayersBond(OTGet(nd, "layers")));
                    views.Add(OTLayersView(OTGet(nd, "layers")));
                }
                cases.Add(OTDict(("name", "lower-shape"), ("len", (double)doNode.Count), ("keys", keys), ("bonds", bonds), ("views", views)));
            }

            // 7. 预算 getter
            {
                var b = new FakeTraitBattle();
                b.Setup(OperatorTraits.TraitTable(rawOne), OTUnit("c1", false));
                var entry = (Dictionary<string, object>)((Dictionary<string, object>)b.log[0])["entry"];
                var doNode = (List<object>)OTGet(entry, "do");
                var A = (OperatorTraits.TraitLayers)OTGet((Dictionary<string, object>)doNode[2], "layers");
                var first = new List<object> { A.Next(), A.Next(), A.Next(), A.Next() };
                b.SetBondActive("bA", false);
                var off = new List<object> { A.Next(), A.Next() };
                b.SetBondActive("bA", true);
                var back = new List<object> { A.Next() };
                cases.Add(OTDict(("name", "layers-budget"), ("first", first), ("off", off), ("back", back)));
            }

            // 8. 路由
            {
                var b = new FakeTraitBattle();
                var u = OTUnit("c1", false);
                b.Setup(OperatorTraits.TraitTable(rawOne), u);
                var entry = (Dictionary<string, object>)((Dictionary<string, object>)b.log[0])["entry"];
                var doNode = (List<object>)OTGet(entry, "do");
                string key = OTLayersBond(OTGet((Dictionary<string, object>)doNode[0], "layers")) as string;
                var other = OTUnit("c1", false);
                b.router.AddLayers("p1", key, 4.0, "plugin:pl1", OTDict(("source", u)));
                b.router.AddLayers("p1", key, 5.0, "plugin:pl1", OTDict(("source", other)));
                b.router.AddLayers("p1", key, 6.0, "plugin:other", OTDict(("source", u)));
                b.router.AddLayers("p1", "plain", 7.0, "plugin:pl1", OTDict(("source", u)));
                cases.Add(OTDict(("name", "route"), ("key", key), ("calls", b.addCalls)));
            }

            // 9. elementBurst
            {
                var b = new FakeTraitBattle();
                var u = OTUnit("c2", true);
                b.Setup(OperatorTraits.TraitTable(rawTwo), u);
                var ev = b.events.Count > 0 ? b.events[0] : null;
                var ok = OTDict(("element", "fire"), ("target", OTDict(("alive", true), ("side", "enemy"))));
                var wrongEl = OTDict(("element", "water"), ("target", OTDict(("alive", true), ("side", "enemy"))));
                var deadTarget = OTDict(("element", "fire"), ("target", OTDict(("alive", false), ("side", "enemy"))));
                double vWrongEl = 0, vDead = 0, vFirst = 0, vSoon = 0, vEps = 0, vLater = 0, vRedeploy = 0, vAfter = 0;
                if (ev != null)
                {
                    vWrongEl = b.Fire(ev, 1.0, wrongEl);
                    vDead = b.Fire(ev, 1.0, deadTarget);
                    vFirst = b.Fire(ev, 1.0, ok);
                    vSoon = b.Fire(ev, 2.5, ok);
                    vEps = b.Fire(ev, 2.9999999, ok);
                    vLater = b.Fire(ev, 3.2, ok);
                    u["deploySeq"] = 2.0;
                    vRedeploy = b.Fire(ev, 3.3, ok);
                    vAfter = b.Fire(ev, 3.4, ok);
                }
                cases.Add(OTDict(
                    ("name", "element-burst"),
                    ("hasEvent", ev != null),
                    ("ownerIsUnit", ev != null && ReferenceEquals(ev.unit, u)),
                    ("wrongEl", vWrongEl),
                    ("deadTarget", vDead),
                    ("first", vFirst),
                    ("tooSoon", vSoon),
                    ("epsilon", vEps),
                    ("later", vLater),
                    ("redeploy", vRedeploy),
                    ("afterRedeploy", vAfter)));
            }

            var got = OTDict(("cases", cases));
            CheckStr("operatortraits", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("operatortraits 对拍 " + n + " 项");
        return n;
    }

    // ---- 桩 -----------------------------------------------------------------------------------------

    sealed class FakeTraitBattle
    {
        public string contentMode = "full";
        public double time;
        public List<object> log = new List<object>();
        public List<object> addCalls = new List<object>();
        public List<TraitEvent> events = new List<TraitEvent>();
        public List<object> table;
        public readonly OperatorTraits.TraitRouter router;
        readonly Dictionary<string, object> _players;
        double _runCount;

        public FakeTraitBattle()
        {
            _players = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["p1"] = OTDict(("bonds", OTDict(
                    ("bA", OTDict(("active", true))),
                    ("bB", OTDict(("active", false)))))),
            };
            router = new OperatorTraits.TraitRouter((playerId, id, n, reason, opts) =>
                addCalls.Add(OTDict(
                    ("playerId", playerId), ("id", id), ("n", n), ("reason", reason),
                    ("source", opts != null && opts.ContainsKey("source") ? "src" : null))));
        }

        public void SetBondActive(string bond, bool active)
        {
            var p = (Dictionary<string, object>)_players["p1"];
            var bonds = (Dictionary<string, object>)p["bonds"];
            ((Dictionary<string, object>)bonds[bond])["active"] = active;
        }

        bool BondActive(object ownerId, object bond)
        {
            var p = OTGet(_players, ownerId as string) as Dictionary<string, object>;
            var bonds = OTGet(p, "bonds") as Dictionary<string, object>;
            var rec = OTGet(bonds, bond as string) as Dictionary<string, object>;
            return rec != null && Json.Truthy(OTGet(rec, "active"));
        }

        public Dictionary<string, object> Setup(List<object> table, Dictionary<string, object> unit)
        {
            var kit = OTDict(("kit", "base"));
            if (table == null || table.Count == 0) return kit;
            var mem = OTGet(unit, "mem") as Dictionary<string, object>;
            if (!OperatorTraits.ShouldInstall(contentMode, OTGet(unit, "kind") as string, mem)) return kit;
            mem["operatorTraitsInstalled"] = true;

            var def = (Dictionary<string, object>)OTGet(unit, "def");
            string charId = OTGet(def, "charId") as string;
            bool golden = Json.Truthy(OTGet((Dictionary<string, object>)OTGet(def, "raw"), "isGolden"));
            foreach (var g in table)
            {
                var trait = OTGet((Dictionary<string, object>)g, "operatorTrait") as Dictionary<string, object>;
                if (!OperatorTraits.Matches(trait, charId, golden)) continue;
                InstallTrait(trait, unit, def);
            }
            return kit;
        }

        void InstallTrait(Dictionary<string, object> trait, Dictionary<string, object> unit, Dictionary<string, object> def)
        {
            var ctx = new OperatorTraits.LowerCtx
            {
                ownBonds = OTGet(unit, "bonds") as List<object> ?? new List<object>(),
                router = router,
                unit = unit,
                pluginId = OTGet(trait, "pluginId") as string,
                bondActive = bond => BondActive(OTGet(unit, "ownerId"), bond),
            };
            var env = OperatorTraits.Env(def, trait, "BUDGET");
            foreach (var p in OperatorTraits.PrepareTalents(trait, ctx))
            {
                if (p.elementBurst)
                {
                    events.Add(new TraitEvent
                    {
                        entry = p.entry,
                        conds = p.conditions,
                        unit = unit,
                        cooldown = OTGet(p.entry, "cooldown") is double cd ? cd : 0,
                        gate = new OperatorTraits.ElementBurstGate(OTGet(unit, "deploySeq")),
                    });
                }
                else
                {
                    log.Add(OTDict(("entry", p.entry), ("env", OTEnvSummary(p.entry, env, def, unit))));
                }
            }
        }

        public double Fire(TraitEvent ev, double t, Dictionary<string, object> ctx)
        {
            time = t;
            _runCount = 0;
            ev.gate.Sync(OTGet(ev.unit, "deploySeq"));
            ev.gate.TryFire(time, ev.cooldown,
                () => OperatorTraits.Accepts(ctx, ev.conds, ev.unit),
                () => true,
                () => { _runCount += 1; return true; });
            return _runCount;
        }
    }

    sealed class TraitEvent
    {
        public Dictionary<string, object> entry;
        public OperatorTraits.Conditions conds;
        public Dictionary<string, object> unit;
        public double cooldown;
        public OperatorTraits.ElementBurstGate gate;
    }

    static Dictionary<string, object> OTEnvSummary(Dictionary<string, object> entry, Dictionary<string, object> env, Dictionary<string, object> def, Dictionary<string, object> unit)
    {
        var spec = OTGet(env, "spec") as Dictionary<string, object>;
        var talents = OTGet(spec, "talents") as List<object>;
        return OTDict(
            ("bb", OTGet(env, "bb")),
            ("budget", OTGet(env, "budget")),
            ("pluginId", OTGet(env, "pluginId")),
            ("chessIsRaw", ReferenceEquals(OTGet(env, "chess"), OTGet(def, "raw"))),
            ("defIsUnitDef", ReferenceEquals(OTGet(env, "def"), def)),
            ("specWhen", talents == null ? (object)null : (double)talents.Count));
    }

    static Dictionary<string, object> OTUnit(string charId, bool golden, Dictionary<string, object> extra = null)
    {
        var def = OTDict(
            ("charId", charId),
            ("raw", OTDict(("isGolden", golden))),
            ("skill", OTDict(("bb", OTDict(("atk", 3.0))))));
        var u = OTDict(
            ("kind", "op"), ("side", "ally"), ("deployed", true), ("alive", true),
            ("hidden", false), ("removed", false), ("ownerId", "p1"), ("deploySeq", 1.0),
            ("mem", OTDict()), ("bonds", new List<object> { "bA", "bB" }), ("def", def));
        if (extra != null) foreach (var kv in extra) u[kv.Key] = kv.Value;
        return u;
    }

    /// <summary>`layers` 可能是预算体（改写后）或普通字典。</summary>
    static object OTLayersBond(object layers)
    {
        if (layers is OperatorTraits.TraitLayers tl) return OTGet(tl.rest, "bond");
        return OTGet(layers as Dictionary<string, object>, "bond");
    }

    static List<object> OTLayers(object layers)
    {
        if (layers is OperatorTraits.TraitLayers tl)
        {
            var keys = new List<string>(tl.rest.Keys) { "amount" };
            keys.Sort(StringComparer.Ordinal);
            var objs = new List<object>();
            foreach (var k in keys) objs.Add(k);
            return objs;
        }
        return KeysOf(layers as Dictionary<string, object>);
    }

    /// <summary>`layersView`：下去掉了 maxPerBattle / activeOnly，amount 变成 getter。</summary>
    static Dictionary<string, object> OTLayersView(object layers)
    {
        if (layers == null) return null;
        if (layers is OperatorTraits.TraitLayers tl)
        {
            return OTDict(
                ("keys", OTLayers(layers)),
                ("hasMax", false),
                ("hasActiveOnly", false),
                ("bond", OTGet(tl.rest, "bond")),
                ("amountIsGetter", true));
        }
        var d = (Dictionary<string, object>)layers;
        return OTDict(
            ("keys", KeysOf(d)),
            ("hasMax", d.ContainsKey("maxPerBattle")),
            ("hasActiveOnly", d.ContainsKey("activeOnly")),
            ("bond", OTGet(d, "bond")),
            ("amountIsGetter", false));
    }

    static Dictionary<string, object> OTDict(params (string, object)[] pairs)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (k, v) in pairs) outp[k] = v;
        return outp;
    }

    static object OTGet(object d, string k) => d is Dictionary<string, object> m && m.TryGetValue(k, out var v) ? v : null;
}
