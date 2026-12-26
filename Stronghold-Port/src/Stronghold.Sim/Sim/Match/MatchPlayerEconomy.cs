// Stronghold.Sim / Match/MatchPlayerEconomy.cs
//
// 逐行移植自原工程 server/match/player/economy.js —— 资金（addFunds / spend / _afterSpend）、休整期盟约层数、
// 商店（价格 / 抽签 / 冻结 / 升级 / 清空）与意图 g.buy / g.refresh / g.freeze / g.levelUp / g.sell。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        /// <summary>`addFunds(n)`：非有限 / 0 不变；向下取整；不为负；返回实际增减。</summary>
        public double AddFunds(double n)
        {
            if (double.IsNaN(n) || double.IsInfinity(n) || n == 0) return 0;
            double v = Math.Truncate(n);
            double before = funds;
            funds = Math.Max(0, funds + v);
            if (v > 0)
            {
                stats.TryGetValue("fundsGained", out var fg);
                stats["fundsGained"] = KitShared.Num(fg) + v;
            }
            Dirty();
            return funds - before;
        }

        /// <summary>`spend(n)`：钱不够返回 false（什么都不改）。</summary>
        public bool Spend(double n)
        {
            double v = double.IsNaN(n) || double.IsInfinity(n) ? 0 : Math.Max(0, Math.Truncate(n));
            if (v > funds) return false;
            funds -= v;
            stats.TryGetValue("gold", out var gold);
            stats["gold"] = KitShared.Num(gold) + v;
            roundStats.TryGetValue("spent", out var spent);
            roundStats["spent"] = KitShared.Num(spent) + v;
            Dirty();
            return true;
        }

        /// <summary>`_afterSpend(amount, reason)`：一笔支付的动作完成后派发 onSpend。</summary>
        public void AfterSpend(double amount, string reason)
        {
            MatchBandCommands.SyncCommand(this);
            if (!(amount > 0)) return;
            stats.TryGetValue("gold", out var gold);
            m.Dispatch(this, "onSpend", KitShared.M("amount", amount, "reason", reason, "total", KitShared.Num(gold)));
        }

        // ---- 盟约层数 ------------------------------------------------------------------------------------------------
        /// <summary>休整期的盟约层数收益（至多顶到本局的层数上限）；返回实际加的层数。</summary>
        public double AddLayers(string bondId, double n, bool requireActive = false, string reason = "")
        {
            if (gd.Bond(bondId) == null || double.IsNaN(n) || double.IsInfinity(n) || n <= 0) return 0;
            if (requireActive && !(KitShared.Get(bonds, bondId) is Dictionary<string, object> bs
                && MatchBoard.Truthy(KitShared.Get(bs, "active")))) return 0;
            layers.TryGetValue(bondId, out var before0);
            double before = before0;
            double add = Constants.LayerGainRoom(before, Math.Floor(n));
            if (add <= 0) return 0;
            layers[bondId] = before + add;
            Recompute();
            // 这是一次真实发生的休整期收益（不是视图增量）：重连 / 战果回填不该重播
            if (m.Phase == "ROUND_START" || m.Phase == "SP_DRAFT" || m.Phase == "PREP")
                m.SendTo(playerId, KitShared.M("t", "m.layer", "playerId", playerId, "bondId", bondId, "add", add));
            m.Dispatch(this, "onLayers", KitShared.M("bondId", bondId, "from", before, "to", before + add, "reason", reason));
            return add;
        }

        // ---- 商店 ----------------------------------------------------------------------------------------------------
        double ShopNum(string key)
        {
            double v = MatchBoard.JsNumber(KitShared.Get(shop, key));
            return double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
        }

        int ShopLevel => (int)ShopNum("level");

        List<object> ShopSlotsList()
            => KitShared.Get(shop, "slots") as List<object> ?? new List<object>();

        (int chess, int item) ShopSlotsOf(int level)
        {
            var ss = gd.ShopSlots(level) as Dictionary<string, object> ?? new Dictionary<string, object>();
            double c = MatchBoard.JsNumber(KitShared.Get(ss, "chess"));
            double i = MatchBoard.JsNumber(KitShared.Get(ss, "item"));
            int ci = double.IsNaN(c) || double.IsInfinity(c) ? 0 : (int)c;
            int ii = double.IsNaN(i) || double.IsInfinity(i) ? 0 : (int)i;
            return (ci, ii);
        }

        /// <summary>`diyRollEntries()`（player/diy.js）：自选库存并进商店抽签。</summary>
        public List<KeyValuePair<string, MatchPool.SharedPool.Entry>> DiyRollEntries()
            => DiyRollEntriesHook != null ? DiyRollEntriesHook() : DiyStockEntriesForShop();

        /// <summary>商店位的有效价格（onPrice 之后，不为负）。</summary>
        public double PriceOf(Dictionary<string, object> slot)
        {
            if (slot == null) return 0;
            var ev = KitShared.M("slot", slot, "kind", KitShared.Get(slot, "kind"),
                "id", KitShared.Get(slot, "id"), "price", KitShared.Get(slot, "basePrice"));
            m.Dispatch(this, "onPrice", ev);
            double p = MatchBoard.JsNumber(KitShared.Get(ev, "price"));
            if (!double.IsNaN(p) && !double.IsInfinity(p)) return Math.Max(0, Math.Floor(p + 0.5));
            return MatchBoard.JsNumber(KitShared.Get(slot, "basePrice"));
        }

        Dictionary<string, object> ChessSlotOf(string id)
            => KitShared.M("kind", "chess", "id", id, "basePrice", gd.ChessPrice(id), "frozen", false, "sold", false);

        Dictionary<string, object> RollChessSlot()
        {
            var slot = RollChessSlotRaw();
            Audit?.OnRollChessSlot(this, slot);
            return slot;
        }

        Dictionary<string, object> RollChessSlotRaw()
        {
            var pool = MainPool();
            var rng = m.ShopRng;
            int maxTier = Math.Min(ShopLevel, gd.MaxShopLevel);
            var id = pool != null && rng != null
                ? pool.Roll(rng, new MatchPool.SharedPool.RollOpts { maxTier = maxTier, extra = DiyRollEntries() })
                : null;
            return id != null ? ChessSlotOf(id) : null;
        }

        /// <summary>已激活盟约的 id 集合（按 `bonds` 的对象身份缓存）。</summary>
        public HashSet<string> ActiveBondIds()
        {
            if (ReferenceEquals(_biasBondsAt, bonds) && _biasBonds != null) return _biasBonds;
            var outp = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in bonds)
                if (kv.Value is Dictionary<string, object> st && MatchBoard.Truthy(KitShared.Get(st, "active")))
                    outp.Add(kv.Key);
            _biasBondsAt = bonds;
            _biasBonds = outp;
            return outp;
        }

        /// <summary>`shopBias: "bondBias"` 的模块层读取点：要偏就给出偏向的盟约，否则 null。</summary>
        public HashSet<string> ShopBiasBonds() => BondBiasBondsOf(this);

        static HashSet<string> BondBiasBondsOf(MatchPlayerState ps)
        {
            if (Rules.RuleOption(ps.m.Rules, "shopBias") != "bondBias") return null;
            var active = ps.ActiveBondIds();
            return active.Count > 0 ? active : null;
        }

        sealed class ItemStockAdapter : IMatchItemStock
        {
            readonly IItemPool _pool;
            public ItemStockAdapter(IItemPool pool) { _pool = pool; }
            public bool CanGain(string id) => _pool == null || _pool.CanGain(id);
            public string Pick(Rng rng, List<string> list)
                => list != null && list.Count > 0 ? list[(int)Math.Floor(rng.Next() * list.Count)] : null;
        }

        Dictionary<string, object> RollItemSlot()
        {
            HashSet<string> bias;
            if (Rules.RuleOption(m.Rules, "shopBias") == "bondBias")
            {
                var bondsNow = ComputeBondsHook != null ? ComputeBondsHook() : MatchBondsMeta.ComputeBonds(gd, this);
                bias = new HashSet<string>(StringComparer.Ordinal);
                foreach (var kv in bondsNow ?? new Dictionary<string, object>())
                    if (kv.Value is Dictionary<string, object> st && MatchBoard.Truthy(KitShared.Get(st, "active")))
                        bias.Add(kv.Key);
            }
            else bias = ShopBiasBonds();
            var pool = MainPool();
            var rng = m.ShopRng;
            var id = pool != null && rng != null
                ? pool.RollItem(rng, ShopLevel, new ItemStockAdapter(m.ItemPool), bias)
                : null;
            return id != null
                ? KitShared.M("kind", "item", "id", id, "basePrice", gd.ItemPrice(id), "frozen", false, "sold", false)
                : null;
        }

        /// <summary>`g.test shop` 排队的下一份商店：替换这一次摇号，不抽 rng。</summary>
        public bool ConsumeTestShop()
        {
            var queued = _testShopNext;
            if (!m.Test || queued == null) return false;
            _testShopNext = null;
            var (nChess, nItem) = ShopSlotsOf(ShopLevel);
            bool ok = queued.Count == nChess + nItem;
            if (ok)
                for (int i = 0; i < queued.Count; i++)
                {
                    var s = queued[i] as Dictionary<string, object>;
                    string kind = i < nChess ? "chess" : "item";
                    if (s == null || !Equals(KitShared.Get(s, "kind"), kind)
                        || (kind == "chess" ? gd.Chess(KitShared.Get(s, "id") as string) == null
                                            : gd.Item(KitShared.Get(s, "id") as string) == null))
                    { ok = false; break; }
                }
            if (!ok) return false;
            var slots = queued.Select(raw =>
            {
                var s = (Dictionary<string, object>)raw;
                string kind = KitShared.Get(s, "kind") as string;
                string id = KitShared.Get(s, "id") as string;
                return (object)KitShared.M("kind", kind, "id", id,
                    "basePrice", kind == "chess" ? gd.ChessPrice(id) : gd.ItemPrice(id),
                    "frozen", false, "sold", false);
            }).ToList();
            shop["slots"] = slots;
            shop["layout"] = KitShared.M("chess", (double)nChess, "item", (double)nItem);
            bool frozen = MatchBoard.Truthy(KitShared.Get(shop, "frozen"));
            foreach (var raw in slots) ((Dictionary<string, object>)raw)["frozen"] = frozen;
            shop["refreshSeq"] = ShopNum("refreshSeq") + 1;
            shop["specialRefresh"] = false;
            Dirty();
            return true;
        }

        /// <summary>重摇商店。keepFrozen → 未售出的冻结位保留（回合开始）；否则全部重摇（手动刷新）。
        /// skipBondRefresh → 不消耗 bondRefresh 队列、也不标记 specialRefresh（指挥刷新）。</summary>
        public void RollShop(bool keepFrozen = false, bool skipBondRefresh = false)
        {
            if (ConsumeTestShop()) return;
            var (nChess, nItem) = ShopSlotsOf(ShopLevel);
            var old = ShopSlotsList();
            var layoutD = KitShared.Get(shop, "layout") as Dictionary<string, object>;
            int layChess = layoutD != null ? (int)KitShared.Num(KitShared.Get(layoutD, "chess")) : old.Count;
            var oldChess = old.Take(layChess).ToList();
            var oldItems = old.Skip(layChess).ToList();
            Dictionary<string, object> Keep(List<object> arr, int i, string kind)
            {
                if (!keepFrozen || i >= arr.Count) return null;
                var s = arr[i] as Dictionary<string, object>;
                if (s == null || !Equals(KitShared.Get(s, "kind"), kind)) return null;
                if (MatchBoard.Truthy(KitShared.Get(s, "sold")) || !MatchBoard.Truthy(KitShared.Get(s, "frozen"))) return null;
                return new Dictionary<string, object>(s, StringComparer.Ordinal);
            }
            var slots = new List<object>();
            var fresh = new HashSet<int>();
            for (int i = 0; i < nChess; i++)
            {
                var kept = Keep(oldChess, i, "chess");
                slots.Add(kept ?? RollChessSlot());
                if (kept == null) fresh.Add(i);
            }
            for (int i = 0; i < nItem; i++) slots.Add(Keep(oldItems, i, "item") ?? RollItemSlot());
            shop["slots"] = slots;
            shop["layout"] = KitShared.M("chess", (double)nChess, "item", (double)nItem);
            bool special = skipBondRefresh ? false : ApplyBondRefresh(fresh, nChess);
            bool frozen = MatchBoard.Truthy(KitShared.Get(shop, "frozen"));
            foreach (var raw in slots) if (raw != null) ((Dictionary<string, object>)raw)["frozen"] = frozen;
            // 每一行新商店都推进 refreshSeq；specialRefresh 只在本次消耗了 bondRefresh 时为真。
            shop["refreshSeq"] = ShopNum("refreshSeq") + 1;
            shop["specialRefresh"] = special;
            Dirty();
        }

        /// <summary>规程特殊刷新：下一次摇商店补足 count 名指定盟约的棋子；冻结格不替换。返回本次是否消耗了一次充能。</summary>
        bool ApplyBondRefresh(HashSet<int> fresh, int nChess)
        {
            if (!(KitShared.Get(shop, "bondRefresh") is List<object> jobs) || jobs.Count == 0) return false;
            var job = jobs[0] as Dictionary<string, object>;
            jobs.RemoveAt(0);
            if (jobs.Count == 0) shop.Remove("bondRefresh");
            string bondStr = KitShared.Get(job, "bond") as string;
            double needN = KitShared.Num(KitShared.Get(job, "count"), 0);
            var bondIds = (bondStr ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            if (bondIds.Count == 0 || !(needN > 0)) return false;
            int need = (int)Math.Floor(needN);
            bool InBonds(Dictionary<string, object> rec)
                => KitShared.Get(rec, "bonds") is List<object> bs && bondIds.Any(b => bs.Contains(b));
            bool HasBond(Dictionary<string, object> s)
            {
                if (s == null || !Equals(KitShared.Get(s, "kind"), "chess")) return false;
                return InBonds(gd.Chess(KitShared.Get(s, "id") as string));
            }
            int found = 0;
            var slots = KitShared.Get(shop, "slots") as List<object>;
            if (slots == null) return true;
            for (int i = 0; i < nChess; i++) if (HasBond(slots[i] as Dictionary<string, object>)) found++;
            if (found >= need) return true;
            var rng = m.ShopRng;
            for (int i = nChess - 1; i >= 0 && found < need; i--)
            {
                if (!fresh.Contains(i)) continue;
                var cur = slots[i] as Dictionary<string, object>;
                if (cur != null && MatchBoard.Truthy(KitShared.Get(cur, "frozen"))) continue;
                if (HasBond(cur)) continue;
                var id = MainPool()?.Roll(rng, new MatchPool.SharedPool.RollOpts
                {
                    maxTier = ShopLevel,
                    filter = (cid, e) => InBonds(gd.Chess(cid)),
                    extra = DiyRollEntries(),
                });
                if (id == null) continue;
                slots[i] = ChessSlotOf(id);
                found++;
            }
            return true;
        }

        /// <summary>升级只多出空槽（不附赠卡）；下一次摇号才填。</summary>
        public void OpenLevelSlots()
        {
            var (nChess, nItem) = ShopSlotsOf(ShopLevel);
            var old = ShopSlotsList();
            var layoutD = KitShared.Get(shop, "layout") as Dictionary<string, object>;
            int layChess = layoutD != null ? (int)KitShared.Num(KitShared.Get(layoutD, "chess")) : old.Count;
            int layItem = layoutD != null ? (int)KitShared.Num(KitShared.Get(layoutD, "item")) : 0;
            if (nChess <= layChess && nItem <= layItem) return;
            var chess = old.Take(layChess).ToList();
            var items = old.Skip(layChess).ToList();
            while (chess.Count < nChess) chess.Add(null);
            while (items.Count < nItem) items.Add(null);
            var slots = new List<object>();
            slots.AddRange(chess);
            slots.AddRange(items);
            shop["slots"] = slots;
            shop["layout"] = KitShared.M("chess", (double)chess.Count, "item", (double)items.Count);
        }

        /// <summary>开战：未冻结的槽位清空。</summary>
        public void ClearUnfrozenShop()
        {
            shop["slots"] = ShopSlotsList().Select(raw =>
            {
                var s = raw as Dictionary<string, object>;
                return (object)(s != null && MatchBoard.Truthy(KitShared.Get(s, "frozen"))
                    && !MatchBoard.Truthy(KitShared.Get(s, "sold")) ? s : null);
            }).ToList();
            Dirty();
        }

        /// <summary>g.buy {slot}：常规手牌满拒绝每一次购买（包括会立刻合成的）。</summary>
        public Dictionary<string, object> Buy(int slotIdx)
        {
            var auditCap = Audit?.CaptureBuy(this, slotIdx);
            var g = Gate(); if (g != null) return g;
            var slots = ShopSlotsList();
            if (slotIdx < 0 || slotIdx >= slots.Count) return MatchCommon.Fail("BAD_TARGET");
            var slot = slots[slotIdx] as Dictionary<string, object>;
            if (slot == null) return MatchCommon.Fail("BAD_TARGET");
            if (MatchBoard.Truthy(KitShared.Get(slot, "sold"))) return MatchCommon.Fail("SOLD_OUT");
            double price = PriceOf(slot);
            if (funds < price) return MatchCommon.Fail("NO_FUNDS");
            string kind = KitShared.Get(slot, "kind") as string;
            bool handFull = HandSlot(kind) < 0;
            object piece;
            string id = KitShared.Get(slot, "id") as string;
            if (kind == "chess")
            {
                var rec = gd.Chess(id);
                if (rec == null || (MatchBoard.Truthy(KitShared.Get(rec, "isDiy"))
                    && !MatchBoard.Truthy(KitShared.Get(rec, "diyFor"))) || m.ChessExcluded(rec))
                    return MatchCommon.Fail("BAD_TARGET");
                if (handFull) return MatchCommon.Fail("HAND_FULL");
                Spend(price);
                slot["sold"] = true;
                piece = AcquireChess(id, "buy");
            }
            else
            {
                if (gd.Item(id) == null) return MatchCommon.Fail("BAD_TARGET");
                if (handFull) return MatchCommon.Fail("HAND_FULL");
                Spend(price);
                slot["sold"] = true;
                piece = AcquireItem(id, "buy", false, false, false, true, true);
            }
            stats.TryGetValue("buys", out var sbuys);
            stats["buys"] = KitShared.Num(sbuys) + 1;
            roundStats.TryGetValue("buys", out var rbuys);
            roundStats["buys"] = KitShared.Num(rbuys) + 1;
            m.Dispatch(this, "onBuy", KitShared.M("piece", piece, "slot", slot, "price", price, "kind", kind));
            AfterSpend(price, "buy");
            Recompute();
            var okBuy = MatchCommon.Ok();
            if (auditCap != null) Audit.CheckBuy(this, auditCap, okBuy);
            return okBuy;
        }

        public Dictionary<string, object> Refresh()
        {
            var auditCap = Audit?.CaptureRefresh(this);
            var g = Gate(); if (g != null) return g;
            bool free = ShopNum("freeRefreshes") > 0;
            double price = free ? 0 : gd.RefreshPrice;
            if (!free && funds < price) return MatchCommon.Fail("NO_FUNDS");
            if (free) shop["freeRefreshes"] = ShopNum("freeRefreshes") - 1;
            else Spend(price);
            // 手动刷新取消冻结：新卡不再冻结（刷新失败（资金 / 阶段）在上面就返回，冻结保持）
            shop["frozen"] = false;
            RollShop(false);
            stats.TryGetValue("refreshes", out var sref);
            stats["refreshes"] = KitShared.Num(sref) + 1;
            roundStats.TryGetValue("refreshes", out var rref);
            roundStats["refreshes"] = KitShared.Num(rref) + 1;
            m.Dispatch(this, "onRefresh", KitShared.M("slots", ShopSlotsList(), "free", free, "price", price));
            AfterSpend(price, "refresh");
            Dirty();
            var okRefresh = MatchCommon.Ok();
            if (auditCap != null) Audit.CheckRefresh(this, auditCap, okRefresh);
            return okRefresh;
        }

        public Dictionary<string, object> Freeze()
        {
            var g = Gate(); if (g != null) return g;
            bool frozen = !MatchBoard.Truthy(KitShared.Get(shop, "frozen"));
            shop["frozen"] = frozen;
            foreach (var raw in ShopSlotsList())
            {
                var s = raw as Dictionary<string, object>;
                if (s != null && !MatchBoard.Truthy(KitShared.Get(s, "sold"))) s["frozen"] = frozen;
            }
            Dirty();
            return MatchCommon.Ok();
        }

        public Dictionary<string, object> LevelUp()
        {
            var auditCap = Audit?.CaptureLevelUp(this);
            // 测试房间排队的商店还没被消费时升级被挡（上游 0.3.1 §36.8）
            if (m.Test && _testShopNext != null) return MatchCommon.Fail("WRONG_PHASE");
            var g = Gate(); if (g != null) return g;
            if (ShopLevel >= gd.MaxShopLevel) return MatchCommon.Fail("MAX_LEVEL");
            double price = Math.Max(0, ShopNum("upgradePrice"));
            if (funds < price) return MatchCommon.Fail("NO_FUNDS");
            Spend(price);
            shop["level"] = (double)(ShopLevel + 1);
            shop["upgradePrice"] = gd.UpgradeBase(ShopLevel) ?? 0;
            OpenLevelSlots();
            TickerForHook?.Invoke("SHOP_LEVEL", new List<object> { name, ShopLevel.ToString() },
                KitShared.M("playerId", playerId, "param", ShopLevel.ToString()));
            m.Dispatch(this, "onLevelUp", KitShared.M("level", (double)ShopLevel, "price", price));
            AfterSpend(price, "levelUp");
            Dirty();
            var okLevel = MatchCommon.Ok();
            if (auditCap != null) Audit.CheckLevelUp(this, auditCap, okLevel);
            return okLevel;
        }

        /// <summary>棋子卖价：meta.sellPrice 覆盖优先，否则数据表。</summary>
        public double SellPriceOf(Dictionary<string, object> piece)
        {
            var meta = KitShared.Get(piece, "meta") as Dictionary<string, object>;
            double ov = KitShared.Num(KitShared.Get(meta, "sellPrice"), double.NaN);
            return !double.IsNaN(ov) && !double.IsInfinity(ov)
                ? Math.Max(0, ov) : gd.SellPrice(KitShared.Get(piece, "id") as string);
        }

        public Dictionary<string, object> Sell(double uid)
        {
            var auditCap = Audit?.CaptureSell(this, uid);
            var g = Gate(); if (g != null) return g;
            var loc = Find(uid);
            if (loc == null) return MatchCommon.Fail("BAD_TARGET");
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            if (!Equals(KitShared.Get(piece, "kind"), "chess"))
                return MatchCommon.Fail("BAD_TARGET", Equals(KitShared.Get(piece, "kind"), "item")
                    ? "items cannot be sold" : "tokens cannot be sold");
            // 退回的装备总能进溢出队列（十五个可见槽都满也不丢）
            Detach(loc);
            RemoveTokensOf(KitShared.Num(KitShared.Get(piece, "uid"), -1));
            foreach (var raw in KitShared.Get(piece, "items") as List<object> ?? new List<object>())
                if (raw is Dictionary<string, object> it) Stow(it, allowTemp: true);
            piece["items"] = new List<object>();
            ReturnCopies(piece);
            var ev = KitShared.M("piece", piece, "gain", SellPriceOf(piece));
            m.Dispatch(this, "onSold", ev);
            double rawGain = MatchBoard.JsNumber(KitShared.Get(ev, "gain"));
            double gain = !double.IsNaN(rawGain) && !double.IsInfinity(rawGain) ? Math.Max(0, Math.Truncate(rawGain)) : 1;
            AddFunds(gain);
            stats.TryGetValue("sells", out var ss);
            stats["sells"] = KitShared.Num(ss) + 1;
            roundStats.TryGetValue("sells", out var rs);
            roundStats["sells"] = KitShared.Num(rs) + 1;
            CheckItemMerges();
            Recompute();
            var okSell = MatchCommon.Ok();
            if (auditCap != null) Audit.CheckSell(this, auditCap, okSell);
            return okSell;
        }
    }
}
