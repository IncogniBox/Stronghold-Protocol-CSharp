// Stronghold.Sim.Parity / BondAddonMetaParity.cs
//
// content/bonds/addon/meta.js 的对拍：助力（onPrepEnd 加层）、远见（层数换资金 / 折扣锁存 / onPrice）、
// 奇迹（手动刷新免单概率）、prepend 全局标记。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeBondAddonCtx : IBondAddonMetaCtx
    {
        public Dictionary<string, object> _data;
        public string _phase = "BATTLE";
        public Dictionary<string, object> data => _data;
        public string phase => _phase;
        public double round => 5.0;
        public Dictionary<string, Dictionary<string, object>> states = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public Dictionary<string, double> counters = new Dictionary<string, double>(StringComparer.Ordinal);
        public List<object> funds = new List<object>();
        public List<object> toasts = new List<object>();
        public List<object> layers = new List<object>();
        public List<object> prices = new List<object>();
        public double free;
        public double rngValue;

        public bool BondActive(string bondId) => states.TryGetValue(bondId, out var s) && Json.Truthy(KitShared.Get(s, "active"));
        public Dictionary<string, object> Bond(string bondId) => states.TryGetValue(bondId, out var s) ? s : null;
        public Dictionary<string, object> Bonds()
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in states) outp[kv.Key] = kv.Value;
            return outp;
        }
        public double Layers(string bondId) => states.TryGetValue(bondId, out var s) ? KitShared.Num(KitShared.Get(s, "layers"), 0) : 0;
        public double Counter(string key) => counters.TryGetValue(key, out var v) ? v : 0;
        public void SetCounter(string key, double value) => counters[key] = value;
        public void AddPendingFunds(double n) => funds.Add(KitShared.L("pending", n));
        public void AddFunds(double n, string reason) => funds.Add(KitShared.L("funds", n, reason));
        public void Toast(object message, string kind = "info") => toasts.Add(KitShared.L(message, kind));
        public void AddLayers(string bondId, double n, bool requireActive, string reason)
            => layers.Add(KitShared.L(bondId, n, requireActive, reason));
        public void ModifyPrice(double delta) => prices.Add(delta);
        public double Rng() => rngValue;
        public double GrantFreeRefresh(double n)
        {
            if (n > 0) free += n;
            return free;
        }
        public Dictionary<string, object> ChessRecord(string id)
            => id == "chess_visi" ? KitShared.M("bonds", KitShared.L("visiShip"))
             : id == "chess_other" ? KitShared.M("bonds", KitShared.L("deputShip")) : null;
        public Dictionary<string, object> RoundStats() => KitShared.M("refreshes", 0.0);
        public double ShopLevel() => 3.0;
        public List<Dictionary<string, object>> ShopSlots() => new List<Dictionary<string, object>>();
        public void SetShopSlot(int index, Dictionary<string, object> slot) { }
        public string RollChess(int tier) => null;
    }

    static FakeBondAddonCtx MakeBondAddonCtx()
    {
        var ctx = new FakeBondAddonCtx
        {
            _data = KitShared.M("bonds", KitShared.M(
                "deputShip", KitShared.M("buffs", KitShared.L(
                    KitShared.M("key", "bond_activated_add_layer", "bb", KitShared.M("layer", 1.0, "more_layer", 2.0)))),
                "visiShip", KitShared.M("buffs", KitShared.L(
                    KitShared.M("key", "bond_multi_layer_char_goods_price_bond_discount",
                        "bb", KitShared.M("layer1", 3.0, "layer2", 6.0, "discount", 2.0, "bond", "visiShip")),
                    KitShared.M("key", "bond_layer_gain_coin", "bb", KitShared.M("layer", 3.0, "count", 2.0)))),
                "miraShip", KitShared.M("buffs", KitShared.L(
                    KitShared.M("key", "bond_refresh_shop_next_free", "bb", KitShared.M("baseprob", 0.1, "prob", 0.1)))))),
        };
        return ctx;
    }

    static object ToastMsgIds(FakeBondAddonCtx ctx)
        => ctx.toasts.Select(t =>
        {
            var m = (t as List<object>)?[0];
            return m is Dictionary<string, object> md ? KitShared.Get(md, "msgid") : null;
        }).ToList();

    static object CountersSnap(FakeBondAddonCtx ctx)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in ctx.counters) d[kv.Key] = kv.Value;
        return d;
    }

    static void CompareBondAddonMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "bondaddon.prepend":
                {
                    var reg = new MetaRegistry();
                    ContentBondAddonMeta.RegisterMeta(reg);
                    var ctx = MakeBondAddonCtx();
                    if (KitShared.Get(reg.globals["bondaddon_prepend"], "onPrepEnd") is Action<IBondAddonMetaCtx, Dictionary<string, object>> fn)
                        fn(ctx, null);
                    got = KitShared.M("counters", KitShared.M("prepEndedRound", ctx.Counter("bondaddon:prepEndedRound")));
                    break;
                }
                case "bondaddon.deput":
                {
                    var reg = new MetaRegistry();
                    ContentBondAddonMeta.RegisterMeta(reg);
                    var ctx = MakeBondAddonCtx();
                    ctx.states["deputShip"] = KitShared.M("active", true, "tier", 2.0);
                    ctx.states["visiShip"] = KitShared.M("active", true, "tier", 1.0);
                    ctx.states["miraShip"] = KitShared.M("active", false, "tier", 1.0);
                    if (KitShared.Get(reg.bonds["deputShip"], "onPrepEnd") is Action<IBondAddonMetaCtx, Dictionary<string, object>> fn)
                        fn(ctx, null);
                    got = KitShared.M("layers", ctx.layers, "counters", new Dictionary<string, object>());
                    break;
                }
                case "bondaddon.visi":
                {
                    var reg = new MetaRegistry();
                    ContentBondAddonMeta.RegisterMeta(reg);
                    var ctx = MakeBondAddonCtx();
                    ctx.states["visiShip"] = KitShared.M("active", true, "tier", 1.0, "layers", 7.0);
                    ctx.counters["bondaddon:visi:paid"] = 1;
                    ctx.counters["bondaddon:visi:disc"] = 0;
                    var h = reg.bonds["visiShip"];
                    ((Action<IBondAddonMetaCtx, Dictionary<string, object>>)h["onActiveBonds"])(ctx, null);
                    var afterSettle = KitShared.M(
                        "funds", ctx.funds.ToList(), "toasts", (double)ctx.toasts.Count,
                        "disc", ctx.Counter("bondaddon:visi:disc"), "paid", ctx.Counter("bondaddon:visi:paid"));
                    ctx._phase = "PREP";
                    ctx.SetCounter("bondaddon:prepEndedRound", 5);
                    ctx.states["visiShip"]["layers"] = 10.0;
                    ((Action<IBondAddonMetaCtx, Dictionary<string, object>>)h["onRoundStart"])(ctx, null);
                    var prepSettle = KitShared.M(
                        "funds", ctx.funds.ToList(), "pending", new List<object>(), "disc", ctx.Counter("bondaddon:visi:disc"));
                    var onPrice = (Action<IBondAddonMetaCtx, Dictionary<string, object>>)h["onPrice"];
                    onPrice(ctx, KitShared.M("kind", "chess", "id", "chess_visi"));
                    onPrice(ctx, KitShared.M("kind", "chess", "id", "chess_other"));
                    onPrice(ctx, KitShared.M("kind", "item", "id", "chess_visi"));
                    got = KitShared.M(
                        "afterSettle", afterSettle, "prepSettle", prepSettle,
                        "prices", ctx.prices, "toasts", ToastMsgIds(ctx), "counters", CountersSnap(ctx));
                    break;
                }
                case "bondaddon.mira":
                {
                    object Mira(double rng, double startFree)
                    {
                        var reg = new MetaRegistry();
                        ContentBondAddonMeta.RegisterMeta(reg);
                        var ctx = MakeBondAddonCtx();
                        ctx.states["miraShip"] = KitShared.M("active", true, "tier", 1.0, "layers", 4.0);
                        ctx.rngValue = rng;
                        ctx.free = startFree;
                        var h = reg.bonds["miraShip"];
                        var onRefresh = (Action<IBondAddonMetaCtx, Dictionary<string, object>>)h["onRefresh"];
                        onRefresh(ctx, KitShared.M("trigger", false));
                        var first = KitShared.M("free", ctx.free, "toasts", ToastMsgIds(ctx));
                        onRefresh(ctx, KitShared.M("trigger", true));
                        return KitShared.M("first", first, "afterTrigger", ctx.free);
                    }
                    object AlreadyFree()
                    {
                        var reg = new MetaRegistry();
                        ContentBondAddonMeta.RegisterMeta(reg);
                        var ctx = MakeBondAddonCtx();
                        ctx.states["miraShip"] = KitShared.M("active", true, "tier", 1.0, "layers", 4.0);
                        ctx.rngValue = 0.9;
                        ctx.free = 1;
                        ((Action<IBondAddonMetaCtx, Dictionary<string, object>>)reg.bonds["miraShip"]["onRefresh"])(
                            ctx, KitShared.M("trigger", false));
                        return KitShared.M("free", ctx.free, "toasts", (double)ctx.toasts.Count);
                    }
                    got = KitShared.M("hit", Mira(0.4, 0), "miss", Mira(0.6, 0), "alreadyFree", AlreadyFree());
                    break;
                }
                default:
                    Fail("bondaddon: 未知场景 " + name);
                    continue;
            }
            CheckStr("bondaddon " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("bondaddon meta: " + n + " 项");
    }
}
