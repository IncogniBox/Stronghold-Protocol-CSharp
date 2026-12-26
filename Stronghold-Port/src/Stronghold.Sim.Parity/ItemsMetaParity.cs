// Stronghold.Sim.Parity / ItemsMetaParity.cs
//
// content/items/meta.js 的对拍：紧急调度券 / 寻呼模块 / 教鞭 / “神秘顾客”（悬赏 + 主动销毁）/ 画卷 / 天师古鼎。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeItemGameData : IItemMetaGameData
    {
        public Dictionary<string, object> items = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> chess = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> enemies = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> bonds = new Dictionary<string, object>(StringComparer.Ordinal);
        public HashSet<string> inactiveEnemies = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, object> item(string id) => id != null && items.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> chess_(string id) => id != null && chess.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        Dictionary<string, object> IItemMetaGameData.chess(string id) => chess_(id);
        public Dictionary<string, object> enemy(string key) => key != null && enemies.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> bond(string id) => id != null && bonds.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        HashSet<string> IItemMetaGameData.inactiveEnemies => inactiveEnemies;
    }

    sealed class FakeItemMetaCtx : IItemMetaCtx
    {
        public Dictionary<string, object> _data = KitShared.M("choices", KitShared.M("cards", KitShared.M("bounty", new List<object>())));
        public FakeItemGameData gd = new FakeItemGameData();
        public Rng rng = Rng.Create(1);
        public double round => 3.0;
        public double? seat { get; set; } = 3.0;
        public HashSet<string> active = new HashSet<string>(StringComparer.Ordinal);

        public List<object> grants = new List<object>();
        public List<object> grantsOpts = new List<object>();
        public List<object> grantedItems = new List<object>();
        public List<object> setSlots = new List<object>();
        public List<object> offers = new List<object>();
        public List<object> toasts = new List<object>();
        public List<object> funds = new List<object>();
        public List<object> bounties = new List<object>();
        public Dictionary<string, double> counters = new Dictionary<string, double>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> slots = new List<Dictionary<string, object>>();
        public Dictionary<double, List<string>> pieceBondsMap = new Dictionary<double, List<string>>();
        public Dictionary<double, Dictionary<string, object>> pieces = new Dictionary<double, Dictionary<string, object>>();
        public Queue<string> rollQueue;
        public Func<string, object> grantChessFn;
        public Dictionary<string, object> offerResult = KitShared.M("ok", true);
        public bool addBountyOk = true;
        public Func<List<ItemTeammate>> matesFn;
        public Dictionary<string, object> sourcePiece;
        public Dictionary<string, object> sourceHolder;

        public Dictionary<string, object> data => _data;
        public IItemMetaGameData gdView => gd;
        IItemMetaGameData IItemMetaCtx.gd => gd;
        Rng IItemMetaCtx.rng => rng;

        public bool BondActive(string bondId) => active.Contains(bondId);
        public bool IsCoreBond(string bondId) => Json.Truthy(KitShared.Get(gd.bond(bondId), "isCore"));
        public string ItemKeyOf(string id)
        {
            var rec = gd.item(id);
            string key = Convert.ToString(KitShared.Get(rec, "effectRef") ?? id ?? "", System.Globalization.CultureInfo.InvariantCulture);
            return System.Text.RegularExpressions.Regex.Replace(key, "_[ab]$", "");
        }
        public double ShopLevel() => 6.0;
        public List<Dictionary<string, object>> ShopSlots() => slots;
        public void SetShopSlot(int index, object value)
        {
            setSlots.Add(KitShared.L((double)index, value));
            slots[index] = value as Dictionary<string, object>;
        }
        public object GrantChess(string id, bool requirePool = true, string source = null)
        {
            grants.Add(id);
            var opts = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!requirePool) opts["requirePool"] = false;
            if (source != null) opts["source"] = source;
            grantsOpts.Add(opts);
            return grantChessFn != null ? grantChessFn(id) : id;
        }
        public object GrantItem(string itemId, string source = null)
        {
            grantedItems.Add(KitShared.L(itemId, source));
            return itemId;
        }
        public List<string> PieceBonds(double uid)
            => pieceBondsMap.TryGetValue(uid, out var l) ? l : new List<string>();
        public Dictionary<string, object> Piece(double uid)
            => pieces.TryGetValue(uid, out var p) ? p : null;
        public Dictionary<string, object> ChessRecord(string id)
            => id != null && gd.chess.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public string RollChess(double maxTier, Func<string, bool> filter)
        {
            if (rollQueue == null || rollQueue.Count == 0) return null;
            string id = rollQueue.Dequeue();
            return id != null && filter(id) ? id : null;
        }
        public void OfferChess(List<string> ids, string source) => offers.Add(KitShared.L(ids.Cast<object>().ToList(), source));
        public void Toast(object message, string kind = "info") => toasts.Add(KitShared.L(message, kind));
        public Dictionary<string, object> OfferBountyChoice(List<Dictionary<string, object>> cards, string itemId)
        {
            offers.Add(KitShared.L("bounty", cards.Select(c => KitShared.Get(c, "enemyKey")).ToList(), itemId));
            return offerResult;
        }
        public bool AddBounty(Dictionary<string, object> card)
        {
            bounties.Add(KitShared.Get(card, "enemyKey"));
            return addBountyOk;
        }
        public List<ItemTeammate> Teammates() => matesFn?.Invoke() ?? new List<ItemTeammate>();
        public Dictionary<string, object> SourcePiece() => sourcePiece;
        public Dictionary<string, object> SourceHolder() => sourceHolder;
        public double Counter(string key) => counters.TryGetValue(key, out var v) ? v : 0;
        public void IncCounter(string key) => counters[key] = Counter(key) + 1;
        public void AddFunds(double n, string reason) => funds.Add(KitShared.L(n, reason));
    }

    static void FillItemsMetaData(FakeItemMetaDataBundle d)
    {
        d.ctx.gd.bonds["yanShip"] = KitShared.M("isCore", true);
        d.ctx.gd.bonds["visiShip"] = KitShared.M("isCore", true);
        d.ctx.gd.bonds["maniShip"] = KitShared.M("isCore", true);
        d.ctx.gd.bonds["deputShip"] = KitShared.M();
        d.ctx.gd.chess["chess_a"] = KitShared.M("bonds", KitShared.L("yanShip"));
        d.ctx.gd.chess["chess_b"] = KitShared.M("bonds", KitShared.L("deputShip"));
        foreach (var e in new[] { "e1", "e2", "e4" }) d.ctx.gd.enemies[e] = KitShared.M();
        d.ctx.gd.inactiveEnemies.Add("e4");
        d.ctx.gd.items["chess_item_2_02_e"] = KitShared.M("id", "chess_item_2_02_e",
            "buffs", KitShared.L(KitShared.M("key", "use_equip_reward_random_char_chess_in_shop", "bb", KitShared.M("count", 2.0))));
        d.ctx.gd.items["chess_item_4_01_e"] = KitShared.M("id", "chess_item_4_01_e", "name", "寻呼模块",
            "buffs", KitShared.L(KitShared.M("key", "use_equip_reward_special_goods_char_chess",
                "bb", KitShared.M("refresh_cnt", 2.0, "choice_cnt", 2.0))));
        d.ctx.gd.items["chess_item_6_01_m"] = KitShared.M("id", "chess_item_6_01_m",
            "buffs", KitShared.L(KitShared.M("key", "trap_disney_special", "bb", KitShared.M("count", 3.0))));
        d.ctx.gd.items["chess_item_6_02_m"] = KitShared.M("id", "chess_item_6_02_m");
        d.ctx.gd.items["chess_item_6_03_e"] = KitShared.M("id", "chess_item_6_03_e",
            "buffs", KitShared.L(KitShared.M("key", "equip_with_another_gain_coin_when_gain_char",
                "bb", KitShared.M("count", 2.0, "max", 3.0, "other_equip", "yan_dagger", "bond", "yanShip"))));
        d.ctx.gd.items["chess_item_6_03_m"] = KitShared.M("id", "chess_item_6_03_m");
        d.ctx.gd.items["yan_dagger_a"] = KitShared.M("effectRef", "yan_dagger_a");
        d.ctx.gd.items["yan_dagger"] = KitShared.M("effectRef", "yan_dagger");
        d.ctx.gd.items["it_x"] = KitShared.M("effectRef", "it_x");
        d.ctx.gd.items["it1"] = KitShared.M("effectRef", "it1");
        d.ctx.gd.items["it2"] = KitShared.M("effectRef", "it2");
    }

    sealed class FakeItemMetaDataBundle
    {
        public FakeItemMetaCtx ctx = new FakeItemMetaCtx();
    }

    static FakeItemMetaCtx MakeItemsMetaCtx()
    {
        var bundle = new FakeItemMetaDataBundle();
        FillItemsMetaData(bundle);
        return bundle.ctx;
    }

    static MetaRegistry NewItemsMetaRegistry(FakeItemMetaCtx ctx)
    {
        var reg = new MetaRegistry();
        ContentItemsMeta.RegisterMeta(reg);
        return reg;
    }

    static List<object> MsgIds(List<object> toasts)
        => toasts.Select(t =>
        {
            var m = (t as List<object>)?[0];
            return m is Dictionary<string, object> md ? KitShared.Get(md, "msgid") : null;
        }).ToList();

    static void CompareItemsMeta(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "im.shop":
                {
                    var ctx = MakeItemsMetaCtx();
                    ctx.slots = new List<Dictionary<string, object>>
                    {
                        KitShared.M("kind", "chess", "id", "c1"), KitShared.M("kind", "item"),
                        KitShared.M("kind", "chess", "id", "c2", "sold", true),
                        KitShared.M("kind", "chess", "id", "c3"), null,
                    };
                    ctx.grantChessFn = id => id == "c1" ? null : id;
                    var reg = NewItemsMetaRegistry(ctx);
                    ((Action<IItemMetaCtx, Dictionary<string, object>>)reg.items["chess_item_2_02_e"]["onEquip"])(
                        ctx, KitShared.M("item", KitShared.M("id", "chess_item_2_02_e")));
                    got = KitShared.M("grants", ctx.grants, "setSlots", ctx.setSlots, "slots", ctx.slots.Cast<object>().ToList());
                    break;
                }
                case "im.pager":
                {
                    var ctx = MakeItemsMetaCtx();
                    ctx.pieceBondsMap[5] = new List<string> { "yanShip" };
                    ctx.rollQueue = new Queue<string>(new[] { "chess_a", "chess_b", "chess_a" });
                    var reg = NewItemsMetaRegistry(ctx);
                    ((Action<IItemMetaCtx, Dictionary<string, object>>)reg.items["chess_item_4_01_e"]["onEquip"])(
                        ctx, KitShared.M("item", KitShared.M("id", "chess_item_4_01_e"), "target", KitShared.M("uid", 5.0)));
                    var hit = KitShared.M("offers", ctx.offers.ToList(), "toasts", ctx.toasts.ToList());
                    var ctx2 = MakeItemsMetaCtx();
                    ctx2.pieceBondsMap[5] = new List<string> { "deputShip" };
                    var reg2 = NewItemsMetaRegistry(ctx2);
                    ((Action<IItemMetaCtx, Dictionary<string, object>>)reg2.items["chess_item_4_01_e"]["onEquip"])(
                        ctx2, KitShared.M("item", KitShared.M("id", "chess_item_4_01_e"), "target", KitShared.M("uid", 5.0)));
                    got = KitShared.M("hit", hit,
                        "miss", KitShared.M("offers", ctx2.offers.ToList(), "toasts", ctx2.toasts.ToList()));
                    break;
                }
                case "im.whip":
                {
                    object Run(Dictionary<string, object> offerResult)
                    {
                        var ctx = MakeItemsMetaCtx();
                        ctx.offerResult = offerResult;
                        var bounty = new List<object>
                        {
                            KitShared.M("enemyKey", "e1", "payout", "perfect"),
                            KitShared.M("enemyKey", "e2", "payout", "kill"),
                            KitShared.M("enemyKey", "e3", "payout", "perfect"),
                            KitShared.M("enemyKey", "e4", "payout", "perfect"),
                        };
                        ctx._data = KitShared.M("choices", KitShared.M("cards", KitShared.M("bounty", bounty)));
                        var reg = NewItemsMetaRegistry(ctx);
                        var ev = KitShared.M("item", KitShared.M("id", "chess_item_6_03_m"));
                        ((Action<IItemMetaCtx, Dictionary<string, object>>)reg.items["chess_item_6_03_m"]["onArt"])(ctx, ev);
                        return KitShared.M("offers", ctx.offers.ToList(), "error", KitShared.Get(ev, "error"),
                            "detail", KitShared.Get(ev, "detail"));
                    }
                    got = KitShared.M("ok", Run(KitShared.M("ok", true)),
                        "bad", Run(KitShared.M("ok", false, "error", "NO_TARGET", "detail", "x")));
                    break;
                }
                case "im.mystery.art":
                {
                    var baseCalls = new List<object>();
                    Dictionary<string, object> BaseH(string tag) => KitShared.M(
                        "onArt", (Action<IItemMetaCtx, Dictionary<string, object>>)((c, e) => baseCalls.Add(tag)));
                    var ctx = MakeItemsMetaCtx();
                    ctx._data = KitShared.M("choices", KitShared.M("cards", KitShared.M("bounty", new List<object>
                    {
                        KitShared.M("enemyKey", "e1", "effectId", "enemeyeffect_b_1"),
                        KitShared.M("enemyKey", "e1", "effectId", "enemyeffect_b_1"),
                        KitShared.M("enemyKey", "e2", "effectId", "enemyeffect_b_2"),
                        KitShared.M("enemyKey", "e3", "effectId", "enemyeffect_b_3"),
                        KitShared.M("enemyKey", "e4", "effectId", "enemyeffect_b_4"),
                    })));
                    var reg = new MetaRegistry();
                    reg.items["chess_item_6_01_m"] = BaseH("base");
                    ContentItemsMeta.RegisterMeta(reg);
                    var ev = KitShared.M("item", KitShared.M("id", "chess_item_6_01_m"));
                    ((Action<IItemMetaCtx, Dictionary<string, object>>)reg.items["chess_item_6_01_m"]["onArt"])(ctx, ev);
                    var hit = KitShared.M("bounties", ctx.bounties.ToList(), "error", KitShared.Get(ev, "error"), "baseCalls", baseCalls);

                    var ctx2 = MakeItemsMetaCtx();
                    var reg2 = new MetaRegistry();
                    reg2.items["chess_item_6_01_m"] = BaseH("base2");
                    ContentItemsMeta.RegisterMeta(reg2);
                    ((Action<IItemMetaCtx, Dictionary<string, object>>)reg2.items["chess_item_6_01_m"]["onArt"])(
                        ctx2, KitShared.M("item", KitShared.M("id", "chess_item_6_01_m")));
                    got = KitShared.M("hit", hit,
                        "empty", KitShared.M("bounties", ctx2.bounties.ToList(), "baseCalls", baseCalls));
                    break;
                }
                case "im.scroll":
                {
                    object Run(List<object> targets, object grant)
                    {
                        var ctx = MakeItemsMetaCtx();
                        ctx.grantChessFn = id => grant;
                        var reg = NewItemsMetaRegistry(ctx);
                        var ev = KitShared.M("item", KitShared.M("id", "chess_item_6_02_m"), "targets", targets);
                        ((Action<IItemMetaCtx, Dictionary<string, object>>)reg.items["chess_item_6_02_m"]["onArt"])(ctx, ev);
                        return KitShared.M("grants", ctx.grants.ToList(), "opts", ctx.grantsOpts.ToList(),
                            "items", ctx.grantedItems.ToList(), "error", KitShared.Get(ev, "error"), "detail", KitShared.Get(ev, "detail"));
                    }
                    got = KitShared.M(
                        "ok", Run(KitShared.L(KitShared.M("kind", "item"),
                            KitShared.M("kind", "chess", "id", "chess_a",
                                "items", KitShared.L(KitShared.M("id", "it1"), KitShared.M("id", "it2")))), KitShared.M()),
                        "noTarget", Run(KitShared.L(KitShared.M("kind", "item")), KitShared.M()),
                        "handFull", Run(KitShared.L(KitShared.M("kind", "chess", "id", "chess_a",
                            "items", KitShared.L(KitShared.M("id", "it1")))), null));
                    break;
                }
                case "im.mystery.destroy":
                {
                    var mates = new List<object>();
                    object Run(string reason)
                    {
                        var ctx = MakeItemsMetaCtx();
                        ctx.seat = 3.0;
                        ctx.matesFn = () => new List<ItemTeammate>
                        {
                            new ItemTeammate { seat = 7.0, grantItem = (id, o) => mates.Add(KitShared.L(7.0, id, o)) },
                            new ItemTeammate { seat = 3.0, grantItem = (id, o) => mates.Add(KitShared.L(3.0, id, o)) },
                            new ItemTeammate { seat = 5.0, grantItem = (id, o) => mates.Add(KitShared.L(5.0, id, o)) },
                        };
                        var reg = NewItemsMetaRegistry(ctx);
                        ((Action<IItemMetaCtx, Dictionary<string, object>>)reg.items["chess_item_6_01_m"]["onDestroy"])(
                            ctx, KitShared.M("reason", reason, "item", KitShared.M("id", "chess_item_6_01_m")));
                        return KitShared.M("funds", ctx.funds.ToList(), "mates", mates.ToList());
                    }
                    got = KitShared.M("player", Run("player"), "other", Run("battle"));
                    break;
                }
                case "im.cauldron":
                {
                    object Run(bool maxed, List<string> bonds, string pieceId)
                    {
                        var ctx = MakeItemsMetaCtx();
                        ctx.active.Add("yanShip");
                        ctx.active.Add("maniShip");
                        ctx.pieceBondsMap[42] = bonds;
                        ctx.pieces[42] = KitShared.M("kind", "chess", "uid", 42.0, "id", "chess_a",
                            "items", KitShared.L(
                                KitShared.M("uid", 7.0, "id", "it_x"),
                                KitShared.M("uid", 8.0, "id", "yan_dagger_a")));
                        ctx.sourcePiece = KitShared.M("kind", "chess", "uid", 7.0, "id", pieceId);
                        ctx.sourceHolder = KitShared.M("kind", "chess", "uid", 42.0, "id", "chess_a");
                        if (maxed) ctx.counters["cauldron:7:3"] = 3.0;
                        var baseCalls = new List<object>();
                        var reg = new MetaRegistry();
                        reg.items["chess_item_6_03_e"] = KitShared.M(
                            "onGain", (Action<IItemMetaCtx, Dictionary<string, object>>)((c, e) => baseCalls.Add("base")));
                        ContentItemsMeta.RegisterMeta(reg);
                        ((Action<IItemMetaCtx, Dictionary<string, object>>)reg.items["chess_item_6_03_e"]["onGain"])(
                            ctx, KitShared.M("kind", "chess", "piece", true));
                        var counters = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var kv in ctx.counters) counters[kv.Key] = kv.Value;
                        return KitShared.M("funds", ctx.funds.ToList(), "counters", counters, "baseCalls", baseCalls);
                    }
                    got = KitShared.M(
                        "hit", Run(false, new List<string> { "yanShip" }, "chess_item_6_03_e"),
                        "maxed", Run(true, new List<string> { "yanShip" }, "chess_item_6_03_e"),
                        "notMember", Run(false, new List<string> { "deputShip" }, "chess_item_6_03_e"),
                        "notYan", Run(false, new List<string> { "yanShip" }, "chess_item_6_03_m"));
                    break;
                }
                default:
                    Fail("items-meta: 未知场景 " + name);
                    continue;
            }
            CheckStr("items-meta " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("items meta: " + n + " 项");
    }
}
