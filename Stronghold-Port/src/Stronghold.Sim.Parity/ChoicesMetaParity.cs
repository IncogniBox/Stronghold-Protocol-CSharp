// Stronghold.Sim.Parity / ChoicesMetaParity.cs
//
// content/choices.js 备战侧的对拍：bountyOf 全量扫描、mapAliases/gateOf/benchGate/hasBattlePart/choiceCardIds、
// BOUNTY / ITEM / TACTIC handler 与 registerMeta 覆盖。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeChoiceCtx : Choices.IChoiceMetaCtx
    {
        public Dictionary<string, object> data { get; set; }
        public Dictionary<string, object> source { get; set; } = KitShared.M("kind", "choice");
        public double round => 5.0;
        public List<object> hand = new List<object>();
        public List<object> temp = new List<object>();
        public List<object> bounties = new List<object>();
        public List<object> items = new List<object>();
        public List<object> chess = new List<object>();
        public List<object> layers = new List<object>();
        public List<object> funds = new List<object>();
        public List<object> effects = new List<object>();
        public List<object> devices = new List<object>();
        public double free;
        public Dictionary<string, double> counters = new Dictionary<string, double>(StringComparer.Ordinal);
        public Func<string, Dictionary<string, object>> rollPoolFn;
        public Func<string, double?, string> rollChessFn;
        public Func<double, string> rollItemFn;
        public double shopLevel = 6;

        public Dictionary<string, object> Enemy(string key) => key != null ? KitShared.M() : null;
        public Dictionary<string, object> Item(string id)
            => id != null && KitShared.Get(data, "items") is Dictionary<string, object> items2
               && items2.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> Effect(string id)
            => id != null && KitShared.Get(data, "effects") is Dictionary<string, object> effs
               && effs.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public List<object> Hand() => hand;
        public List<object> Temp() => temp;
        public void AddBounty(Dictionary<string, object> spec) => bounties.Add(spec);
        public void GrantItem(string id, string src) => items.Add(KitShared.L(id, src));
        public object GrantChess(string id, string src) { chess.Add(KitShared.L(id, src)); return id; }
        public string RollChess(string bond, double? maxTier = null) => rollChessFn?.Invoke(bond, maxTier);
        public Dictionary<string, object> RollPool(string poolId) => rollPoolFn?.Invoke(poolId);
        public string RollItem(double tier) => rollItemFn?.Invoke(tier);
        public double IncCounter(string key, double n)
        {
            counters[key] = (counters.TryGetValue(key, out var v) ? v : 0) + n;
            return counters[key];
        }
        public void AddLayers(string bond, double n, bool requireActive, string reason)
            => layers.Add(KitShared.L(bond, n, requireActive, reason));
        public void AddFunds(double n, string reason) => funds.Add(KitShared.L(n, reason));
        public void GrantFreeRefresh(double n) => free += n;
        public void AddEffect(Dictionary<string, object> effect) => effects.Add(effect);
        public void SetDeviceActive(string alias, bool on) => devices.Add(KitShared.L(alias, on));
        public double ShopLevel() => shopLevel;

        public Dictionary<string, object> CountersSnap()
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in counters) d[kv.Key] = kv.Value;
            return d;
        }
    }

    static Dictionary<string, object> ChoiceMetaTables(string root) => ChoicesTables(root);

    static Dictionary<string, object> ChoiceCard(Dictionary<string, object> data, string family, string id)
    {
        var cards = KitShared.Get(KitShared.Get(data, "choices"), "cards") as Dictionary<string, object>;
        return cards != null && cards.TryGetValue(family, out var l) && l is List<object> list
            ? list.OfType<Dictionary<string, object>>().FirstOrDefault(c => Convert.ToString(KitShared.Get(c, "effectId")) == id)
            : null;
    }

    static List<string> ChoiceIdsOf(Dictionary<string, object> data, string kind)
        => ((List<object>)Choices.ChoiceCardIds(data)[kind]).Select(x => Convert.ToString(x)).ToList();

    static object ChoiceTacticSnap(FakeChoiceCtx ctx) => KitShared.M(
        "items", ctx.items, "chess", ctx.chess, "layers", ctx.layers, "funds", ctx.funds,
        "free", ctx.free, "effects", ctx.effects, "devices", ctx.devices, "counters", ctx.CountersSnap());

    static void InvokeChoiceHandler(Dictionary<string, object> handler, string hook, Choices.IChoiceMetaCtx ctx,
        Dictionary<string, object> ev = null)
        => ((Action<Choices.IChoiceMetaCtx, Dictionary<string, object>>)handler[hook])(ctx, ev);

    static void CompareChoicesMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var tables = ChoiceMetaTables(root);
        var effects = (Dictionary<string, object>)tables["effects"];
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "ch.bountyOf":
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in effects.OrderBy(k => k.Key, StringComparer.Ordinal))
                    {
                        if (!(kv.Value is Dictionary<string, object> e)) continue;
                        if (Convert.ToString(KitShared.Get(e, "effectType")) != "ENEMY_GAIN") continue;
                        var spec = Choices.BountyOf(e, ChoiceCard(tables, "bounty", kv.Key));
                        if (spec != null) outp[kv.Key] = spec;
                    }
                    var synthetic = KitShared.M(
                        "empty", Choices.BountyOf(null),
                        "noBuffs", Choices.BountyOf(KitShared.M("effectId", "x")),
                        "noEnemyId", Choices.BountyOf(KitShared.M("buffs", KitShared.L(
                            KitShared.M("key", "add_enemy_kill_gain_coin", "bb", KitShared.M("coin", 2.0), "bbStr", KitShared.M())))),
                        "cardTier", Choices.BountyOf(
                            KitShared.M("effectId", "y", "name", "N", "enemyPrice", 2.0,
                                "buffs", KitShared.L(KitShared.M("key", "add_enemy_kill_gain_coin",
                                    "bb", KitShared.M("count", 3.0), "bbStr", KitShared.M("enemy_id", "e1")))),
                            KitShared.M("effectId", "y", "tier", 2.0, "name", "C")));
                    got = KitShared.M("out", outp, "synthetic", synthetic);
                    break;
                }
                case "ch.helpers":
                {
                    var aliases = new Dictionary<string, object>(StringComparer.Ordinal);
                    var gates = new Dictionary<string, object>(StringComparer.Ordinal);
                    var battle = new List<string>();
                    foreach (var kv in effects.OrderBy(k => k.Key, StringComparer.Ordinal))
                    {
                        if (!(kv.Value is Dictionary<string, object> e)) continue;
                        if (Convert.ToString(KitShared.Get(e, "effectType")) != "BUFF_GAIN") continue;
                        var a = Choices.MapAliases(e);
                        if (a.Count > 0) aliases[kv.Key] = a.ToDictionary(x => x.Key, x => (object)x.Value, StringComparer.Ordinal);
                        gates[kv.Key] = GateSnap(Choices.GateOf(e));
                        if (Choices.HasBattlePart(e)) battle.Add(kv.Key);
                    }
                    battle.Sort(StringComparer.Ordinal);
                    string[] Ids(string k) => ChoiceIdsOf(tables, k).ToArray();
                    got = KitShared.M(
                        "aliases", aliases, "gates", gates,
                        "battleCount", (double)battle.Count, "battle", battle.Cast<object>().ToList(),
                        "benchGate", KitShared.L(
                            Choices.BenchGate(null, 3), Choices.BenchGate(new Choices.Gate { kind = "benchAtLeast", count = 3 }, 3),
                            Choices.BenchGate(new Choices.Gate { kind = "benchAtLeast", count = 4 }, 3),
                            Choices.BenchGate(new Choices.Gate { kind = "benchAtMost", count = 2 }, 2),
                            Choices.BenchGate(new Choices.Gate { kind = "benchAtMost", count = 1 }, 2),
                            Choices.BenchGate(new Choices.Gate { kind = "sameRow", count = 3 }, 9)),
                        "ids", KitShared.M(
                            "bounty", Ids("bounty").Cast<object>().ToList(),
                            "tactic", Ids("tactic").Cast<object>().ToList(),
                            "items", Ids("items").Cast<object>().ToList()));
                    break;
                }
                case "ch.pick.bounty":
                {
                    var ids = ChoiceIdsOf(tables, "bounty");
                    string bountyId = ids.First(id => Choices.BountyOf(effects[id] as Dictionary<string, object>,
                        ChoiceCard(tables, "bounty", id)) != null);
                    var ctx = new FakeChoiceCtx { data = tables };
                    var handler = Choices.BOUNTY_HANDLER;
                    InvokeChoiceHandler(handler, "onChoicePick", ctx, KitShared.M("card", KitShared.M("id", bountyId)));
                    var picked = ctx.bounties.ToList();
                    InvokeChoiceHandler(handler, "onChoicePick", ctx,
                        KitShared.M("card", KitShared.M("id", bountyId), "forTeammate", true));
                    int mate = ctx.bounties.Count;
                    var ctx2 = new FakeChoiceCtx { data = tables, source = KitShared.M("kind", "effect") };
                    InvokeChoiceHandler(handler, "onChoicePick", ctx2, KitShared.M("card", KitShared.M("id", bountyId)));
                    got = KitShared.M("bountyId", bountyId, "picked", picked, "mate", (double)mate,
                        "other", (double)ctx2.bounties.Count);
                    break;
                }
                case "ch.pick.item":
                {
                    var ids = ChoiceIdsOf(tables, "items");
                    string itemId = ids[0];
                    var registry = new MetaRegistry();
                    Choices.RegisterMeta(registry, tables);
                    var ctx = new FakeChoiceCtx { data = tables };
                    InvokeChoiceHandler(registry.choices[itemId], "onChoicePick", ctx, KitShared.M("card", KitShared.M("id", itemId)));
                    var ctx2 = new FakeChoiceCtx { data = tables };
                    InvokeChoiceHandler(registry.choices[itemId], "onChoicePick", ctx2,
                        KitShared.M("card", KitShared.M("id", "missing_item_id")));
                    got = KitShared.M("itemId", itemId, "items", ctx.items, "skipped", ctx2.items,
                        "missing", !registry.choices.ContainsKey("missing_item_id"));
                    break;
                }
                case "ch.tactic":
                {
                    var ids = ChoiceIdsOf(tables, "tactic");
                    string ByKey(string key) => ids.FirstOrDefault(id =>
                        (KitShared.Get(effects[id], "buffs") as List<object> ?? new List<object>())
                        .OfType<Dictionary<string, object>>().Any(b => Convert.ToString(KitShared.Get(b, "key")) == key));
                    var registry = new MetaRegistry();
                    Choices.RegisterMeta(registry, tables);
                    FakeChoiceCtx RunPick(string id, Func<string, Dictionary<string, object>> pool = null,
                        Func<string, double?, string> rollChess = null, Func<double, string> rollItem = null,
                        List<object> hand = null, List<object> temp = null)
                    {
                        var ctx = new FakeChoiceCtx
                        {
                            data = tables, rollPoolFn = pool, rollChessFn = rollChess, rollItemFn = rollItem,
                            hand = hand ?? new List<object>(), temp = temp ?? new List<object>(),
                        };
                        InvokeChoiceHandler(registry.choices[id], "onChoicePick", ctx, KitShared.M("card", KitShared.M("id", id)));
                        return ctx;
                    }
                    var gainEquip = ByKey("global_special_choice_gain_equip");
                    var addLayer = ByKey("global_special_choice_bond_addlayer");
                    var gainCoin = ByKey("global_special_choice_gain_coin");
                    var freeRefresh = ByKey("global_special_choice_refresh_free");
                    var goldenItem = ByKey("single_special_choice_gloden_equip_chess");
                    var eliteChess = ByKey("single_special_choice_gloden_char_chess");
                    var bondChess = ByKey("single_special_choice_gain_bond_chess");
                    var mapId = ids.FirstOrDefault(id => Choices.MapAliases(effects[id] as Dictionary<string, object>).Count > 0);
                    var gateId = ids.FirstOrDefault(id =>
                    {
                        var g = Choices.GateOf(effects[id] as Dictionary<string, object>);
                        return (g.kind == "benchAtLeast" || g.kind == "benchAtMost")
                               && Choices.HasBattlePart(effects[id] as Dictionary<string, object>);
                    });

                    var outp = KitShared.M(
                        "gainEquip", ChoiceTacticSnap(RunPick(gainEquip,
                            pool: _ => KitShared.M("kind", "item", "id", "it_a"), rollItem: _ => "it_b")),
                        "addLayer", ChoiceTacticSnap(RunPick(addLayer)),
                        "gainCoin", ChoiceTacticSnap(RunPick(gainCoin)),
                        "freeRefresh", ChoiceTacticSnap(RunPick(freeRefresh)),
                        "goldenItem", ChoiceTacticSnap(RunPick(goldenItem)),
                        "eliteChess", ChoiceTacticSnap(RunPick(eliteChess)),
                        "bondChess", ChoiceTacticSnap(RunPick(bondChess,
                            rollChess: (bond, maxTier) => maxTier.HasValue ? "chess_a" : "chess_b")),
                        "map", mapId != null ? ChoiceTacticSnap(RunPick(mapId)) : null,
                        "gate", gateId != null
                            ? ChoiceTacticSnap(RunPick(gateId,
                                hand: KitShared.L(KitShared.M("kind", "chess"), null, KitShared.M("kind", "item")),
                                temp: KitShared.L(null, KitShared.M("kind", "item"))))
                            : null);
                    if (gateId != null)
                    {
                        var ctx = new FakeChoiceCtx
                        {
                            data = tables,
                            source = KitShared.M("kind", "effect", "ref", KitShared.M(
                                "id", "r1", "key", "choice:" + gateId,
                                "data", KitShared.M("effectId", gateId), "params", KitShared.M("x", 1.0))),
                            hand = KitShared.L(KitShared.M("kind", "chess")),
                        };
                        InvokeChoiceHandler(registry.choices[gateId], "onPrepEnd", ctx);
                        var ctx2 = new FakeChoiceCtx { data = tables, source = KitShared.M("kind", "choice") };
                        InvokeChoiceHandler(registry.choices[gateId], "onPrepEnd", ctx2);
                        outp["prepEnd"] = KitShared.M("effects", ctx.effects, "skipped", ctx2.effects);
                    }
                    got = outp;
                    break;
                }
                case "ch.register":
                {
                    var idsObj = Choices.ChoiceCardIds(tables);
                    var bounty = ((List<object>)idsObj["bounty"]).Select(x => Convert.ToString(x)).ToList();
                    var tactic = ((List<object>)idsObj["tactic"]).Select(x => Convert.ToString(x)).ToList();
                    var items = ((List<object>)idsObj["items"]).Select(x => Convert.ToString(x)).ToList();
                    var registry = new MetaRegistry();
                    Choices.RegisterMeta(registry, tables);
                    var keys = registry.choices.Keys.ToList();
                    got = KitShared.M(
                        "bounty", keys.Where(id => bounty.Contains(id)).OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                        "tactic", keys.Where(id => tactic.Contains(id) && !bounty.Contains(id)).OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                        "items", keys.Where(id => items.Contains(id)).OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                        "total", (double)keys.Count,
                        "ids", KitShared.M(
                            "bounty", bounty.Cast<object>().ToList(),
                            "tactic", tactic.Cast<object>().ToList(),
                            "items", items.Cast<object>().ToList()));
                    break;
                }
                default:
                    Fail("choices-meta: 未知场景 " + name);
                    continue;
            }
            CheckStr("choices-meta " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("choices meta: " + n + " 项");
    }
}
