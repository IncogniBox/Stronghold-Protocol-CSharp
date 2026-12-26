// Stronghold.Sim / Match/MatchPlayerItems.cs
//
// 逐行移植自原工程 server/match/player/items.js —— 装备与法术：
// g.equip（每名干员最多 2 件，第 3 件顶掉玩家选的那件；消耗型装备先顶替再结算）、g.art（法术的范围格按朝向旋转）、
// g.destroy（手牌 / 临时区的装备；已装备的锁着）、内容层的 destroyItem 与 g.unequip（房间规则 / 玩家级许可）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        // ---- 装备位策略（shared/morph.js matchSlotPolicy）-------------------------------------------------------------
        public sealed class BoundSlotPolicy
        {
            public MorphSlotPolicy p;
            public Func<object, object> getItem;
            public bool active => p.active;
            public bool Occupies(Dictionary<string, object> rec) => p.occupies(rec, getItem);
            public bool Accepts(List<object> items, Dictionary<string, object> rec) => p.accepts(items, rec, getItem);
            public double SlotsUsed(List<object> items) => p.slotsUsed(items, getItem);
            public int ReplacedIndex(List<object> items, object uid) => p.replacedIndex(items, uid, getItem);
            public double SlotCap(double cap) => p.slotCap(cap);
            public double MaxItems(double cap) => p.maxItems(cap);
        }

        public BoundSlotPolicy SlotPolicy()
        {
            // 0.4 shared/plugins/rules.js：只有房间规则 morphPairing === 'plus' 才用 plus 档，其余都是官方档。
            var rule = Rules.RuleOption(m.Rules, "morphPairing");
            var p = rule == "plus" ? MorphSlots.PLUS_SLOT_POLICY : MorphSlots.OFFICIAL_SLOT_POLICY;
            return new BoundSlotPolicy
            {
                p = p,
                getItem = arg => gd.Item(arg is Dictionary<string, object> d
                    ? KitShared.Get(d, "id") as string : arg as string),
            };
        }

        static List<object> ItemsOf(Dictionary<string, object> target)
        {
            var items = KitShared.Get(target, "items") as List<object>;
            if (items == null) { items = new List<object>(); target["items"] = items; }
            return items;
        }

        void BumpStat(string key)
        {
            stats.TryGetValue(key, out var v);
            stats[key] = KitShared.Num(v) + 1;
        }

        /// <summary>装备格上限：基础值 + 已装备物品自带的 slot_cap（源石辅助仪「干员可携带的装备 +1 / +2」）。</summary>
        double SlotCapWith(Dictionary<string, object> target, Dictionary<string, object> incoming)
        {
            double cap = gd.EquipSlots(KitShared.Get(target, "id") as string);
            double Extra(Dictionary<string, object> it)
            {
                if (it == null) return 0;
                var prm = KitShared.Get(gd.Item(KitShared.Get(it, "id") as string), "params") as Dictionary<string, object>;
                if (prm == null || !prm.TryGetValue("slot_cap", out var raw)) return 0;
                double n = KitShared.Num(raw);
                return double.IsFinite(n) && n > 0 ? n : 0;
            }
            foreach (var raw in KitShared.Get(target, "items") as List<object> ?? new List<object>())
                if (raw is Dictionary<string, object> it) cap += Extra(it);
            cap += Extra(incoming);
            return SlotPolicy().SlotCap(cap);
        }

        /// <summary>把携带者身上满足条件的装备取下并销毁（源石辅助仪继承其余装备）。</summary>
        public List<Dictionary<string, object>> TakeEquippedItems(Dictionary<string, object> target,
            Func<Dictionary<string, object>, bool> take)
        {
            var items = ItemsOf(target);
            var outp = new List<Dictionary<string, object>>();
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (items[i] is not Dictionary<string, object> it || take == null || !take(it)) continue;
                items.RemoveAt(i);
                outp.Add(it);
                m.DispatchItem(this, it, target, "onDestroy",
                    KitShared.M("item", it, "holder", target, "reason", "device"));
                ReleaseItemStock(it);
            }
            return outp;
        }

        /// <summary>沙盘·α/β：装备时销毁，按调度中心等级获得哥伦比亚干员 / 随机装备。</summary>
        Dictionary<string, object> EquipSandbox(Dictionary<string, object> item, Dictionary<string, object> target,
            double? replaceUid, bool beta, Dictionary<string, object> rec)
        {
            var off = TakeReplaced(target, replaceUid, rec);
            int count = Math.Max(1, (int)KitShared.Num(KitShared.Get(KitShared.Get(rec, "params"), "count"), 1));
            int lvl = (int)Math.Max(1, Math.Min(6, KitShared.Num(KitShared.Get(shop, "level"), 1)));
            var rng = MatchBandCommands.RngOf(this);
            var pool = MainPool();
            for (int i = 0; i < count; i++)
            {
                if (beta)
                {
                    string rolled = pool?.RollItem(rng, lvl);
                    if (rolled != null) AcquireItem(rolled, "item:sandbox");
                }
                else
                {
                    var opts = new MatchPool.SharedPool.RollOpts
                    {
                        maxTier = lvl,
                        filter = (cid, e) => (KitShared.Get(gd.Chess(cid), "bonds") as List<object>)
                            ?.Any(x => x is string s && s == StardustBonds.COLUMBIA) == true,
                        extra = DiyRollEntries(),
                    };
                    string id = pool?.Roll(rng, opts);
                    if (id != null) AcquireChess(id, "item:sandbox");
                }
            }
            if (off != null)
            {
                m.DispatchItem(this, off.piece, target, "onDestroy",
                    KitShared.M("item", off.piece, "holder", target, "reason", "replace"));
                ReleaseItemStock(off.piece);
            }
            var again = Find(KitShared.Num(KitShared.Get(item, "uid"), -1));
            if (again != null && !Equals(KitShared.Get(again, "area"), "equipped")) Detach(again);
            ReleaseItemStock(item);
            BumpStat("itemsEquipped");
            CheckItemMerges();
            Recompute();
            return MatchCommon.Ok();
        }

        /// <summary>
        /// 颂乐音符：装备时销毁，给这名干员写上「两名即可合成精锐」（`mergeNum`，合成判定按它算）。
        /// </summary>
        Dictionary<string, object> EquipMusicNote(Dictionary<string, object> item, Dictionary<string, object> target,
            double? replaceUid, Dictionary<string, object> rec)
        {
            var off = TakeReplaced(target, replaceUid, rec);
            double mergeNum = KitShared.Num(KitShared.Get(KitShared.Get(rec, "params"), "merge_num"), 2);
            target["mergeNum"] = mergeNum > 1 ? mergeNum : 2;
            if (off != null)
            {
                m.DispatchItem(this, off.piece, target, "onDestroy",
                    KitShared.M("item", off.piece, "holder", target, "reason", "replace"));
                ReleaseItemStock(off.piece);
            }
            var again = Find(KitShared.Num(KitShared.Get(item, "uid"), -1));
            if (again != null && !Equals(KitShared.Get(again, "area"), "equipped")) Detach(again);
            ReleaseItemStock(item);
            BumpStat("itemsEquipped");
            CheckItemMerges();
            Recompute();
            return MatchCommon.Ok();
        }

        static Dictionary<string, object> FailFromEv(Dictionary<string, object> ev)
        {
            var err = KitShared.Get(ev, "error") as string;
            if (string.IsNullOrEmpty(err)) err = "BAD_TARGET";
            var detail = KitShared.Get(ev, "detail") as string;
            return MatchCommon.Fail(err, string.IsNullOrEmpty(detail) ? null : detail);
        }

        /// <summary>g.equip { itemUid, targetUid, replaceUid? }。</summary>
        public Dictionary<string, object> Equip(double itemUid, double targetUid, double? replaceUid = null)
        {
            var g = Gate(); if (g != null) return g;
            var iloc = Find(itemUid);
            if (iloc == null || !Equals(KitShared.Get(KitShared.Get(iloc, "piece"), "kind"), "item")
                || !(Equals(KitShared.Get(iloc, "area"), "hand") || Equals(KitShared.Get(iloc, "area"), "temp")))
                return MatchCommon.Fail("BAD_TARGET");
            var item = KitShared.Get(iloc, "piece") as Dictionary<string, object>;
            var rec = gd.Item(KitShared.Get(item, "id") as string);
            if (rec == null || !Equals(KitShared.Get(rec, "itemType"), "EQUIP"))
                return MatchCommon.Fail("BAD_TARGET", "not equipment");
            var tloc = Find(targetUid);
            if (tloc == null || !Equals(KitShared.Get(KitShared.Get(tloc, "piece"), "kind"), "chess")
                || Equals(KitShared.Get(tloc, "area"), "equipped"))
                return MatchCommon.Fail("BAD_TARGET");
            var target = KitShared.Get(tloc, "piece") as Dictionary<string, object>;
            // 规程可按版本禁止在整备区装备（`config.version.rules.benchEquip === false`）
            if (!gd.BenchEquipAllowed && !Equals(KitShared.Get(tloc, "area"), "board"))
                return MatchCommon.Fail("BAD_TARGET");
            // 任何东西移动之前：信标等官方文字写「无法装备给自编干员」的装备不能落在自选件上
            if (ItemRules.ItemForbidsDiy(rec) && ItemRules.ChessIsDiy(gd.Chess(KitShared.Get(target, "id") as string)))
                return MatchCommon.Fail("BAD_TARGET", "diy");
            if (replaceUid != null && !(MatchBoard.IsInteger(replaceUid.Value)
                && ItemsOf(target).Any(x => KitShared.Num(KitShared.Get(x as Dictionary<string, object>, "uid"), -1) == replaceUid.Value)))
                return MatchCommon.Fail("BAD_TARGET", "replace: not equipped on the target");
            var policy = SlotPolicy();
            // 每名干员最多一件变形同构体：第二件在任何东西动之前就拒
            if (!policy.Accepts(ItemsOf(target), rec))
                return MatchCommon.Fail("BAD_TARGET", "morph already equipped");
            var kind = KitShared.Get(rec, "kind") as string;
            bool consume = kind != null && kind.StartsWith("consume_on_equip", StringComparison.Ordinal);
            string itemKey = gd.ItemKey(KitShared.Get(item, "id") as string);
            if (consume && (itemKey == "chess_item_stardust_sandboxa" || itemKey == "chess_item_stardust_sandboxb"))
                return EquipSandbox(item, target, replaceUid, itemKey == "chess_item_stardust_sandboxb", rec);
            if (consume && itemKey == "chess_item_stardust_musicnote")
                return EquipMusicNote(item, target, replaceUid, rec);
            if (consume)
            {
                string key = "item:" + gd.ItemKey(KitShared.Get(item, "id") as string);
                if (!m.RegistryHas(key)) return MatchCommon.Fail("BAD_TARGET", "effect not available");
                // 满格携带者先顶替（消耗品也一样）：被指定的那件在效果前取下、效果通过后销毁
                var off = TakeReplaced(target, replaceUid, rec);
                var ev = KitShared.M("item", item, "target", target,
                    "golden", MatchBoard.Truthy(KitShared.Get(rec, "isGolden")),
                    "keep", false, "error", null, "consumed", true);
                m.DispatchItem(this, item, target, "onEquip", ev);
                if (MatchBoard.Truthy(KitShared.Get(ev, "error")))
                {
                    if (off != null)
                    {
                        var items = ItemsOf(target);
                        items.Insert(Math.Min(off.idx, items.Count), off.piece);
                    }
                    return FailFromEv(ev);
                }
                if (off != null)
                {
                    m.DispatchItem(this, off.piece, target, "onDestroy",
                        KitShared.M("item", off.piece, "holder", target, "reason", "replace"));
                    ReleaseItemStock(off.piece);
                }
                // 处理器可能把携带者销毁了（信标）—— 重新定位这件
                var again = Find(KitShared.Num(KitShared.Get(item, "uid"), -1));
                if (again != null && !Equals(KitShared.Get(again, "area"), "equipped")) Detach(again);
                if (MatchBoard.Truthy(KitShared.Get(ev, "keep")))
                {
                    var holder = Find(KitShared.Num(KitShared.Get(target, "uid"), -1));
                    if (holder != null && Equals(KitShared.Get(KitShared.Get(holder, "piece"), "kind"), "chess"))
                        Attach(KitShared.Get(holder, "piece") as Dictionary<string, object>, item);
                }
                if (Find(KitShared.Num(KitShared.Get(item, "uid"), -1)) == null) ReleaseItemStock(item);
                BumpStat("itemsEquipped");
                CheckItemMerges();
                Recompute();
                return MatchCommon.Ok();
            }
            Detach(iloc);
            if (CompletesItemMerge(KitShared.Get(item, "id") as string))
            {
                // 已持有同名普通件（可能装在别人身上）：直接合成，精锐进手牌
                if (MergeItem(KitShared.Get(item, "id") as string, item) != null) { Recompute(); return MatchCommon.Ok(); }
                if (Find(KitShared.Num(KitShared.Get(item, "uid"), -1)) == null) Stow(item, allowTemp: true);
            }
            Attach(target, item, replaceUid);
            BumpStat("itemsEquipped");
            m.DispatchItem(this, item, target, "onEquip", KitShared.M("item", item, "target", target,
                "golden", MatchBoard.Truthy(KitShared.Get(rec, "isGolden")), "consumed", false));
            CheckItemMerges();
            Recompute();
            return MatchCommon.Ok();
        }

        sealed class Taken
        {
            public Dictionary<string, object> piece;
            public int idx;
        }

        /// <summary>装上装备；两格都满时顶掉 `replaceUid` 指定的那件（否则最旧的一件）。</summary>
        public void Attach(Dictionary<string, object> target, Dictionary<string, object> item, double? replaceUid = null)
        {
            var items = ItemsOf(target);
            var policy = SlotPolicy();
            var rec = gd.Item(KitShared.Get(item, "id") as string);
            // 上限 = 该形态自己的装备格数（0.4 equipSlots：equipSlotNum，否则 equipPerChess）+ 装备自带的额外格
            int guard = 0;
            while (policy.Occupies(rec)
                && policy.SlotsUsed(items) >= SlotCapWith(target, rec))
            {
                int i = policy.ReplacedIndex(items, replaceUid);
                var old = items[i >= 0 ? i : 0] as Dictionary<string, object>;
                items.RemoveAt(i >= 0 ? i : 0);
                replaceUid = null;
                m.DispatchItem(this, old, target, "onDestroy",
                    KitShared.M("item", old, "holder", target, "reason", "replace"));
                ReleaseItemStock(old);
                if (++guard > 32) break;
            }
            items.Add(item);
        }

        /// <summary>消耗型装备在满格携带者身上：先把要顶掉的那件取下（尚未销毁），返回 { piece, idx }。</summary>
        Taken TakeReplaced(Dictionary<string, object> target, double? replaceUid, Dictionary<string, object> incoming)
        {
            var items = ItemsOf(target);
            var policy = SlotPolicy();
            if (incoming != null && !policy.Occupies(incoming)) return null;
            if (policy.SlotsUsed(items) < SlotCapWith(target, incoming)) return null;
            int idx = policy.ReplacedIndex(items, replaceUid);
            int at = idx >= 0 ? idx : 0;
            var piece = items[at] as Dictionary<string, object>;
            items.RemoveAt(at);
            return new Taken { piece = piece, idx = at };
        }

        /// <summary>g.art { itemUid, row, col, dir? }：法术的范围格按朝向旋转。</summary>
        public Dictionary<string, object> UseArt(double itemUid, object row, object col, object dir = null)
        {
            var g = Gate(); if (g != null) return g;
            var d = MatchBoard.ParseDir(dir);
            if (d == null) return MatchCommon.Fail("BAD_TARGET", "bad dir");
            var loc = Find(itemUid);
            if (loc == null || !Equals(KitShared.Get(KitShared.Get(loc, "piece"), "kind"), "item")
                || !(Equals(KitShared.Get(loc, "area"), "hand") || Equals(KitShared.Get(loc, "area"), "temp")))
                return MatchCommon.Fail("BAD_TARGET");
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            var rec = gd.Item(KitShared.Get(piece, "id") as string);
            if (rec == null || !Equals(KitShared.Get(rec, "itemType"), "MAGIC"))
                return MatchCommon.Fail("BAD_TARGET", "not an art");
            if (!InFieldAt(row, col)) return MatchCommon.Fail("BAD_TILE");
            roundStats.TryGetValue("arts", out var arts0);
            if (KitShared.Num(arts0) >= gd.MaxArtsPerRound) return MatchCommon.Fail("BAD_TARGET", "art limit");
            string key = "item:" + gd.ItemKey(KitShared.Get(piece, "id") as string);
            if (!m.RegistryHas(key)) return MatchCommon.Fail("BAD_TARGET", "effect not available");
            var grid = KitShared.Get(rec, "rangeGrid") as List<object>;
            if (grid == null || grid.Count == 0)
                grid = new List<object> { new List<object> { 0.0, 0.0 } };
            int rr = (int)MatchBoard.JsNumber(row), cc = (int)MatchBoard.JsNumber(col);
            var targets = new List<object>();
            foreach (var raw in grid)
            {
                if (raw is not List<object> off || off.Count < 2) continue;
                var cell = Dir.OffsetTile(rr, cc, (int)MatchBoard.JsNumber(off[0]), (int)MatchBoard.JsNumber(off[1]), d);
                var p = board.Get(MatchBoard.TileKey((double)cell.r, (double)cell.c));
                if (p != null) targets.Add(p);
            }
            var ev = KitShared.M("item", piece, "row", MatchBoard.JsNumber(row), "col", MatchBoard.JsNumber(col),
                "dir", d, "targets", targets, "error", null, "used", true);
            m.DispatchItem(this, piece, null, "onArt", ev);
            if (MatchBoard.Truthy(KitShared.Get(ev, "error"))) return FailFromEv(ev);
            if (!(KitShared.Get(ev, "used") is bool used && !used))
            {
                var again = Find(itemUid);
                if (again != null) Detach(again);
                ReleaseItemStock(piece);
                roundStats["arts"] = KitShared.Num(arts0) + 1;
            }
            Recompute();
            return MatchCommon.Ok();
        }

        /// <summary>g.destroy { uid }：手牌 / 临时区的装备（含法术）；已装备的锁着。</summary>
        public Dictionary<string, object> Destroy(double uid)
        {
            var g = Gate(); if (g != null) return g;
            var loc = Find(uid);
            if (loc == null || !Equals(KitShared.Get(KitShared.Get(loc, "piece"), "kind"), "item"))
                return MatchCommon.Fail("BAD_TARGET", "only items can be destroyed");
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            if (Equals(KitShared.Get(loc, "area"), "equipped"))
                return MatchCommon.Fail("BAD_TARGET", "equipped items are locked");
            Detach(loc);
            ReleaseItemStock(piece);
            m.DispatchItem(this, piece, KitShared.Get(loc, "holder") as Dictionary<string, object>, "onDestroy",
                KitShared.M("item", piece, "holder", KitShared.Get(loc, "holder"), "reason", "player"));
            Recompute();
            return MatchCommon.Ok();
        }

        /// <summary>g.unequip { itemUid }：把一件已装备的装备放回手牌 / 临时区（原子回滚）。</summary>
        public Dictionary<string, object> Unequip(double itemUid)
        {
            var g = Gate(); if (g != null) return g;
            if (Rules.RuleOption(m.Rules, "unequip") != "allow")
                return MatchCommon.Fail("BAD_TARGET", "equipped items are locked");
            var loc = Find(itemUid);
            if (loc == null || !Equals(KitShared.Get(KitShared.Get(loc, "piece"), "kind"), "item"))
                return MatchCommon.Fail("BAD_TARGET");
            if (!Equals(KitShared.Get(loc, "area"), "equipped"))
                return MatchCommon.Fail("BAD_TARGET");
            var holder = KitShared.Get(loc, "holder") as Dictionary<string, object>;
            var items = KitShared.Get(holder, "items") as List<object>;
            int idx = items != null ? items.IndexOf(KitShared.Get(loc, "piece")) : -1;
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            // 规程：装备只能回到整备区的装备行（不许进隐藏暂存）
            if (EquipHand)
            {
                if (HandSlot("item") < 0) return MatchCommon.Fail("HAND_FULL");
                Detach(loc);
                Stow(piece, allowTemp: false);
                Recompute();
                return MatchCommon.Ok();
            }
            Detach(loc);
            if (Stow(piece, allowTemp: true) == null)
            {
                if (items != null) items.Insert(idx < 0 ? 0 : Math.Min(idx, items.Count), piece);
                return MatchCommon.Fail("HAND_FULL");
            }
            Recompute();
            return MatchCommon.Ok();
        }
        /// <summary>内容层拆卸（无视房间拆卸许可）：装备回手牌 / 临时区，失败回滚到原位。</summary>
        public bool UnequipDirect(double itemUid)
        {
            var loc = Find(itemUid);
            if (loc == null || !Equals(KitShared.Get(KitShared.Get(loc, "piece"), "kind"), "item")) return false;
            if (!Equals(KitShared.Get(loc, "area"), "equipped")) return false;
            var holder = KitShared.Get(loc, "holder") as Dictionary<string, object>;
            var items = KitShared.Get(holder, "items") as List<object>;
            int idx = items != null ? items.IndexOf(KitShared.Get(loc, "piece")) : -1;
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            Detach(loc);
            if (Stow(piece, allowTemp: true) == null)
            {
                if (items != null) items.Insert(idx < 0 ? 0 : Math.Min(idx, items.Count), piece);
                Recompute();
                return false;
            }
            Recompute();
            return true;
        }
    }
}
