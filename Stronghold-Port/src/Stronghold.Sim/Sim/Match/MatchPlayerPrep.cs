// Stronghold.Sim / Match/MatchPlayerPrep.cs
//
// 逐行移植自原工程 server/match/player/prep.js —— 准备阶段意图：棋子特质并集、g.reward（报价三选一）、
// Ready（临时区不为空时拒绝）与准备期末的临时区结算。
// 资金侧 addFunds / spend / _afterSpend 在本批一并落到 MatchPlayerEconomy.cs（pickReward 要用）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        /// <summary>`releaseItemStock(item)`（player/items.js）：一件真的离开对局的装备先还共享库存的欠账。</summary>
        public Action<Dictionary<string, object>> ReleaseItemStockHook;
        public void ReleaseItemStock(Dictionary<string, object> item)
        {
            if (ReleaseItemStockHook != null) { ReleaseItemStockHook(item); return; }
            if (item == null || !Equals(KitShared.Get(item, "kind"), "item") || m.ItemPool == null) return;
            var id = KitShared.Get(item, "id") as string;
            m.ItemPool.Repay(id, m.ItemPool.Need(id));
        }

        /// <summary>棋子的特质列表（自己的整备 / 作战能力）。</summary>
        public List<string> PieceGarrisonIds(Dictionary<string, object> piece)
        {
            var rec = piece != null ? gd.Chess(KitShared.Get(piece, "id") as string) : null;
            var outp = new List<string>();
            foreach (var raw in KitShared.Get(rec, "garrisonIds") as List<object> ?? new List<object>())
                if (raw is string s) outp.Add(s);
            return outp;
        }

        /// <summary>g.reward {idx}：排队中的第一份报价里挑一个（招募同购买——常规手牌满即拒绝）。</summary>
        /// <summary>g.reward {idx}：排队中的第一份报价里挑一个（招募同购买——常规手牌满即拒绝）。</summary>
        public Dictionary<string, object> PickReward(int idx)
        {
            var g = Gate(); if (g != null) return g;
            var offer = offers.Count > 0 ? offers[0] : null;
            if (offer == null) return MatchCommon.Fail("BAD_TARGET", "no reward");
            var slots = KitShared.Get(offer, "slots") as List<object> ?? new List<object>();
            if (idx < 0 || idx >= slots.Count) return MatchCommon.Fail("BAD_TARGET");
            var slot = slots[idx] as Dictionary<string, object>;
            if (slot == null || MatchBoard.Truthy(KitShared.Get(slot, "sold"))) return MatchCommon.Fail("SOLD_OUT");
            bool handFull = HandSlot(KitShared.Get(slot, "kind") as string) < 0;
            string kind = KitShared.Get(slot, "kind") as string;
            string id = KitShared.Get(slot, "id") as string;
            if (kind == "item")
            {
                if (gd.Item(id) == null) return MatchCommon.Fail("BAD_TARGET");
                if (handFull) return MatchCommon.Fail("HAND_FULL");
            }
            else if (kind == "chess")
            {
                var rec = gd.Chess(id);
                if (rec == null || (MatchBoard.Truthy(KitShared.Get(rec, "isDiy"))
                    && !MatchBoard.Truthy(KitShared.Get(rec, "diyFor"))) || m.ChessExcluded(rec))
                    return MatchCommon.Fail("BAD_TARGET");
                if (handFull) return MatchCommon.Fail("HAND_FULL");
            }
            else return MatchCommon.Fail("BAD_TARGET");
            double rawPrice = MatchBoard.JsNumber(KitShared.Get(slot, "price"));
            double price = !double.IsNaN(rawPrice) && !double.IsInfinity(rawPrice) && rawPrice > 0
                ? Math.Truncate(rawPrice) : 0;
            if (price > funds) return MatchCommon.Fail("NO_FUNDS");
            slot["sold"] = true;
            // 多选奖励（规程 促销券 2 of 6）：拿够 `picks` 或全部售罄才移出队列
            double picksNum = MatchBoard.JsNumber(KitShared.Get(offer, "picks"));
            bool multi = !double.IsNaN(picksNum) && !double.IsInfinity(picksNum)
                && picksNum > 1 && Math.Floor(picksNum) == picksNum;
            if (multi)
            {
                int taken = (int)MatchBoard.JsNumber(KitShared.Get(offer, "taken")) + 1;
                offer["taken"] = (double)taken;
                bool allSold = slots.All(s => s is Dictionary<string, object> d
                    && MatchBoard.Truthy(KitShared.Get(d, "sold")));
                if (taken >= (int)picksNum || allSold) offers.RemoveAt(0);
            }
            else offers.RemoveAt(0);
            if (price > 0) Spend(price);
            if (kind == "item")
            {
                var gained = AcquireItem(id, "reward", false, false, false, true, true);
                // #677：Cathy 的细胞道具每位玩家全局只拿一次
                if (gained != null && Equals(KitShared.Get(offer, "source"), "band:band_cathy")
                    && id == "chess_item_5_08_e_a")
                {
                    counters["band:cathy:cellTaken"] = 1.0;
                    foreach (var pending in offers)
                        if (Equals(KitShared.Get(pending, "source"), "band:band_cathy"))
                        {
                            var ps = KitShared.Get(pending, "slots") as List<object> ?? new List<object>();
                            pending["slots"] = ps.Where(s => !Equals(KitShared.Get(s as Dictionary<string, object>, "id"), id)).ToList();
                        }
                    offers = offers.Where(o => (KitShared.Get(o, "slots") as List<object> ?? new List<object>()).Count > 0).ToList();
                }
            }
            else AcquireChess(id, "reward");
            AfterSpend(price, "reward");
            Recompute();
            return MatchCommon.Ok();
        }

        /// <summary>Ready / 取消就绪：临时区不为空、个人选择未完成时拒绝；取消就绪把到期推回本 prep。</summary>
        public Dictionary<string, object> SetReady(bool on)
        {
            if (!alive) return MatchCommon.Fail("ELIMINATED");
            if (m.Phase != "PREP") return MatchCommon.Fail("WRONG_PHASE");
            if (on && personalChoice != null) return MatchCommon.Fail("BAD_TARGET", "请先完成教鞭选择");
            if (on && commandDrafts != null && commandDrafts.Count > 0)
                return MatchCommon.Fail("BAD_TARGET", "command choice pending");
            if (on && TempBlocksReady) return MatchCommon.Fail("TEMP_NOT_EMPTY");
            if (ready == on) return MatchCommon.Ok();
            ready = on;
            // 取消就绪：玩家又能行动了，就绪期间溢出 / 排队的报价改在本 prep 的最后期限处理
            if (!on)
            {
                foreach (var p in TempPieces())
                    if (p != null && TempDue(p) > prepsEnded)
                        _tempDue[(int)KitShared.Num(KitShared.Get(p, "uid"), -1)] = prepsEnded;
                foreach (var o in offers)
                    if (OfferDue(o) > prepsEnded) o["due"] = (double)prepsEnded;
            }
            Dirty();
            m.OnReadyChanged(this);
            var okReady = MatchCommon.Ok();
            Audit?.CheckReady(this, on, okReady);
            return okReady;
        }

        /// <summary>
        /// 准备期末：临时区里到期（tempDue ≤ prepsEnded）的件逐件结算——干员卖回池（副本归还、召唤物移除、装备退回库存），
        /// 装备销毁，仍在场上的主人的召唤物堆叠移除（下一回合开始由 grantTokensFor 返还）。
        /// </summary>
        public void ResolveTemp()
        {
            if (EquipHand) { ResolveStash(); return; }
            bool changed = false;
            for (int i = 0; i < temp.Count; i++)
            {
                var p = temp[i];
                if (p == null || TempDue(p) > prepsEnded) continue;
                temp[i] = null;
                _tempDue.Remove((int)KitShared.Num(KitShared.Get(p, "uid"), -1));
                changed = true;
                if (Equals(KitShared.Get(p, "kind"), "chess"))
                {
                    RemoveTokensOf(KitShared.Num(KitShared.Get(p, "uid"), -1));
                    ReturnCopies(p);
                    foreach (var raw in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                        if (raw is Dictionary<string, object> it) ReleaseItemStock(it);
                    p["items"] = new List<object>();
                }
                else if (Equals(KitShared.Get(p, "kind"), "item")) ReleaseItemStock(p);
            }
            if (changed) Recompute();
        }

        /// <summary>
        /// 规程的期末结算（`_resolveStash`）：只清隐藏暂存里到期的件（装备行永不过期）；清法与契约临时区一致
        /// （副本 / 库存归还，装备行是「清空」而不是道具自己的销毁效果）。
        /// </summary>
        void ResolveStash()
        {
            var due = TempPieces().Where(p => TempDue(p) <= prepsEnded).ToList();
            foreach (var p in due)
            {
                var loc = Find(KitShared.Num(KitShared.Get(p, "uid"), -1));
                if (loc == null || !Equals(KitShared.Get(loc, "area"), "temp")) continue;
                Detach(loc);
                if (Equals(KitShared.Get(p, "kind"), "chess"))
                {
                    RemoveTokensOf(KitShared.Num(KitShared.Get(p, "uid"), -1));
                    ReturnCopies(p);
                    foreach (var raw in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                        if (raw is Dictionary<string, object> it) ReleaseItemStock(it);
                    p["items"] = new List<object>();
                }
                else if (Equals(KitShared.Get(p, "kind"), "item")) ReleaseItemStock(p);
            }
            if (due.Count > 0) Recompute();
        }
    }
}
