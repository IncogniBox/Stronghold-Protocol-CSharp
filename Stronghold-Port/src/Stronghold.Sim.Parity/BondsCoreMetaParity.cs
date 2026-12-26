// Stronghold.Sim.Parity / BondsCoreMetaParity.cs
//
// content/bonds/core.js 准备侧的对拍：维多利亚“维式重锤”里程碑（payHammers）与 registerMeta 的钩子包装。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeVictoriaCtx : IVictoriaMetaCtx
    {
        public Dictionary<string, object> data { get; set; }
        public double round { get; set; } = 4;
        public bool active = true;
        public double layers;
        public string item = "hammer";
        public bool grantFail;
        public Dictionary<string, double> counters = new Dictionary<string, double>(StringComparer.Ordinal);
        public List<object> items = new List<object>();
        public List<object> toasts = new List<object>();
        public List<object> pools = new List<object>();

        public bool BondActive(string bondId) => active;
        public double Layers(string bondId) => layers;
        public double Counter(string key) => counters.TryGetValue(key, out var v) ? v : 0;
        public void SetCounter(string key, double value) => counters[key] = value;
        public Dictionary<string, object> BondRecord(string bondId) => null;
        public string RollItem(string pool) { pools.Add(pool); return item; }
        public object GrantItem(string id, string source)
        {
            items.Add(KitShared.L(id, source));
            return grantFail ? null : id;
        }
        public void Toast(object message, string kind = "info") => toasts.Add(KitShared.L(message, kind));
    }

    static FakeVictoriaCtx NewVictoriaCtx(double layers, Dictionary<string, object> bb = null,
        bool active = true, string item = "hammer", bool grantFail = false)
    {
        var ctx = new FakeVictoriaCtx
        {
            data = KitShared.M("bonds", KitShared.M(
                "victoriaShip", KitShared.M("buffs", KitShared.L(
                    KitShared.M("key", "bond_layer_added_reward_equip",
                        "bb", bb ?? KitShared.M("layer", 3.0, "count", 1.0, "pool", "pool_h")))))),
            layers = layers, active = active, item = item, grantFail = grantFail,
        };
        return ctx;
    }

    static object VictoriaSnap(FakeVictoriaCtx ctx)
    {
        var counters = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in ctx.counters) counters[kv.Key] = kv.Value;
        return KitShared.M(
            "counters", counters, "items", ctx.items, "pools", ctx.pools,
            "toasts", ctx.toasts.Select(t =>
            {
                var m = (t as List<object>)?[0];
                return m is Dictionary<string, object> md ? KitShared.Get(md, "msgid") : m;
            }).ToList());
    }

    static void CompareBondsCoreMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "bc.pay":
                {
                    var ctx = NewVictoriaCtx(6);
                    double first = ContentBondsCoreMeta.PayHammers(ctx);
                    double second = ContentBondsCoreMeta.PayHammers(ctx);
                    got = KitShared.M("first", first, "second", second,
                        "counters", KitShared.Get(VictoriaSnap(ctx), "counters"),
                        "items", ctx.items, "pools", ctx.pools,
                        "toasts", KitShared.Get(VictoriaSnap(ctx), "toasts"));
                    break;
                }
                case "bc.round":
                {
                    var ctx = NewVictoriaCtx(9, KitShared.M("layer", 3.0, "count", 1.0, "pool", "pool_h", "rewardPerRound", 1.0));
                    double first = ContentBondsCoreMeta.PayHammers(ctx);
                    double sameRound = ContentBondsCoreMeta.PayHammers(ctx);
                    var fresh = KitShared.M("counters", KitShared.Get(VictoriaSnap(ctx), "counters"), "items", (double)ctx.items.Count);
                    ctx.round = 5;
                    double nextRound = ContentBondsCoreMeta.PayHammers(ctx);
                    got = KitShared.M("first", first, "sameRound", sameRound, "fresh", fresh, "nextRound", nextRound,
                        "counters", KitShared.Get(VictoriaSnap(ctx), "counters"), "items", ctx.items,
                        "pools", ctx.pools, "toasts", KitShared.Get(VictoriaSnap(ctx), "toasts"));
                    break;
                }
                case "bc.guards":
                {
                    var inactive = NewVictoriaCtx(6, active: false);
                    double off = ContentBondsCoreMeta.PayHammers(inactive);
                    var fail = NewVictoriaCtx(6, grantFail: true);
                    double failed = ContentBondsCoreMeta.PayHammers(fail);
                    var noItem = NewVictoriaCtx(6, item: null);
                    double none = ContentBondsCoreMeta.PayHammers(noItem);
                    got = KitShared.M("off", off, "failed", failed, "none", none,
                        "failSnap", VictoriaSnap(fail), "noItemSnap", VictoriaSnap(noItem));
                    break;
                }
                case "bc.register":
                {
                    var log = new List<object>();
                    var registry = new MetaRegistry();
                    var before = KitShared.M(
                        "onRoundStart", (Action<IVictoriaMetaCtx, Dictionary<string, object>>)((ctx, ev) => log.Add("before:round")),
                        "onLayers", (Action<IVictoriaMetaCtx, Dictionary<string, object>>)((ctx, ev) => log.Add("before:layers")));
                    // 0.4 夹具的 fake registry 对任何 id 都返回同一个 got：kjerag 包装的是同一份 before。
                    registry.bonds["victoriaShip"] = before;
                    registry.bonds["kjeragShip"] = before;
                    ContentBondsCoreMeta.RegisterMeta(registry);
                    var ctx = NewVictoriaCtx(6);
                    // 0.4 的 registerMeta 最后注册的是 kjeragShip，handler 也就是它。
                    var handler = registry.bonds["kjeragShip"];
                    ((Action<IVictoriaMetaCtx, Dictionary<string, object>>)handler["onLayers"])(ctx, KitShared.M("bondId", "otherShip"));
                    var other = KitShared.M("log", log.ToList(), "items", (double)ctx.items.Count);
                    ((Action<IVictoriaMetaCtx, Dictionary<string, object>>)handler["onLayers"])(ctx, KitShared.M("bondId", "victoriaShip"));
                    ((Action<IVictoriaMetaCtx, Dictionary<string, object>>)handler["onRoundStart"])(ctx, null);
                    got = KitShared.M(
                        "bondId", "kjeragShip",
                        "other", other,
                        "after", KitShared.M("log", log, "items", (double)ctx.items.Count,
                            "counters", KitShared.Get(VictoriaSnap(ctx), "counters")));
                    break;
                }
                default:
                    Fail("bondscore-meta: 未知场景 " + name);
                    continue;
            }
            CheckStr("bondscore-meta " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("bonds core meta: " + n + " 项");
    }
}
