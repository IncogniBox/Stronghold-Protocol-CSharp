// Stronghold.Sim / Match/MatchPlayerViews.cs
//
// 逐行移植自原工程 server/match/player/views.js —— 私人视图的三块：pieceView（棋子 / 装备 / 召唤物的视图 +
// 装备声明的「已继承」数据）、effectsView（策略 / 机变 / 悬赏栏）与 m.private（privateView）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        static string StrOr(object a, object b) => a is string s && s.Length > 0 ? s : b as string;
        static string StrOrEmpty(object a) => a as string ?? "";
        static bool HasKey(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k);

        /// <summary>0.4 `tokenSkin`：召唤物穿持有者的外观（自选持有者用 pick 的 operator）。</summary>
        public string TokenSkin(Dictionary<string, object> p)
        {
            if (p == null || !Equals(KitShared.Get(p, "kind"), "token")) return null;
            double ou = KitShared.Num(KitShared.Get(p, "ownerUid"), double.NaN);
            if (double.IsNaN(ou)) return null;
            var owner = KitShared.Get(Find(ou), "piece") as Dictionary<string, object>;
            if (owner == null || !Equals(KitShared.Get(owner, "kind"), "chess")) return null;
            var pick = DiyPickOf(KitShared.Get(owner, "id") as string);
            string charId = pick != null ? KitShared.Get(pick, "charId") as string : null;
            return SkinFor(gd.Chess(KitShared.Get(owner, "id") as string), charId);
        }

        /// <summary>`_itemProgressView(item)`：装备计数器 + 官方卡面 `{showtag_value_N}` 的实时值。</summary>
        Dictionary<string, object> ItemProgressView(Dictionary<string, object> item)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var pr = MatchViewPrep.ItemProgress(this, item);
            if (pr != null) outp["progress"] = pr;
            var tags = MatchShowTags.ItemShowTags(this, item);
            if (tags != null) outp["showTag"] = tags.Cast<object>().ToList();
            return outp;
        }

        /// <summary>`pieceView(p, rc?)`：一枚棋子 / 装备 / 召唤物在棋盘 / 手牌 / 临时区的视图。</summary>
        public Dictionary<string, object> PieceView(Dictionary<string, object> p, double[] rc = null)
        {
            string kind = KitShared.Get(p, "kind") as string;
            var rec = kind == "item" ? gd.Item(KitShared.Get(p, "id") as string)
                : kind == "token" ? gd.Token(KitShared.Get(p, "id") as string)
                : gd.Chess(KitShared.Get(p, "id") as string);
            var skinId = kind == "chess" ? SkinFor(rec) : kind == "token" ? TokenSkin(p) : null;
            var v = KitShared.M(
                "uid", KitShared.Num(KitShared.Get(p, "uid")),
                "kind", kind,
                "id", KitShared.Get(p, "id"),
                "golden", MatchBoard.Truthy(KitShared.Get(rec, "isGolden")),
                "tier", MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(rec, "tier")))
                    ? (object)KitShared.Num(KitShared.Get(rec, "tier")) : null,
                "items", kind == "chess"
                    ? (KitShared.Get(p, "items") as List<object> ?? new List<object>())
                        .Select(it =>
                        {
                            var row = KitShared.M("uid", KitShared.Get(it as Dictionary<string, object>, "uid"),
                                "id", KitShared.Get(it as Dictionary<string, object>, "id"));
                            foreach (var kv in ItemProgressView(it as Dictionary<string, object>)) row[kv.Key] = kv.Value;
                            return (object)row;
                        }).ToList()
                    : new List<object>(),
                "count", kind == "token"
                    ? (MatchBoard.Truthy(KitShared.Get(p, "count")) ? KitShared.Num(KitShared.Get(p, "count")) : 1.0)
                    : 1.0,
                "ownerUid", kind == "token" ? KitShared.Get(p, "ownerUid") : null);
            if (!string.IsNullOrEmpty(skinId)) v["skin"] = skinId;
            // 源石辅助仪已继承并销毁的装备：所有辅助仪共用玩家级继承池，装备自身给详情页（inherited），
            // 携带者给干员卡的装备行（deviceInherited）
            List<object> inheritedIds = null;
            var devicePool = StardustBondsMeta.PeekDevicePool(this);
            if (devicePool != null && devicePool.Count > 0)
            {
                if (kind == "item" && StardustBondsMeta.IsDevice(this, KitShared.Get(p, "id") as string))
                    inheritedIds = new List<object>(devicePool);
                else if (kind == "chess" && StardustBondsMeta.PieceHasDevice(this, p))
                    inheritedIds = new List<object>(devicePool);
            }
            if (inheritedIds == null)
                inheritedIds = KitShared.Get(KitShared.Get(p, "meta"), "stardust:deviceInherited") as List<object>;
            if (inheritedIds != null && inheritedIds.Count > 0)
                v[kind == "item" ? "inherited" : "deviceInherited"] = new List<object>(inheritedIds);
            // 装备自身的计数器 / 实时值；干员的特质实时值（`showTags.js`，只有规程文本带占位符）。
            if (kind == "item")
                foreach (var kv in ItemProgressView(p)) v[kv.Key] = kv.Value;
            else if (kind == "chess")
            {
                var garrisonTags = MatchShowTags.GarrisonShowTags(this, p);
                if (garrisonTags != null) v["garrisonTags"] = garrisonTags;
            }
            if (rc != null)
            {
                v["row"] = rc[0];
                v["col"] = rc[1];
                v["dir"] = MatchBoard.PieceDir(p);
            }
            // 维什戴尔：详情页显示战斗开始时从身前一格获得的盟约（只做展示，不计入盟约激活/人数）
            if (kind == "chess" && rec != null && rc != null
                && Equals(KitShared.Get(rec, "charId") as string, "char_1035_wisdel"))
            {
                var tb = WisdelTraitBonds(p, rec, rc);
                if (tb != null && tb.Count > 0) v["traitBonds"] = tb.Cast<object>().ToList();
            }
            return v;
        }

        /// <summary>维什戴尔在战斗中会从身前一格干员获得的盟约（普通取第一盟约，精锐取全部未持有的）。</summary>
        List<string> WisdelTraitBonds(Dictionary<string, object> p, Dictionary<string, object> rec, double[] rc)
        {
            if (board == null || gd == null || rc == null || rc.Length < 2) return null;
            var cell = Dir.FrontOf((int)Math.Floor(rc[0]), (int)Math.Floor(rc[1]), MatchBoard.PieceDir(p), 1);
            var front = board.Get(MatchBoard.TileKey(cell.r, cell.c));
            if (front == null || !Equals(KitShared.Get(front, "kind"), "chess")) return null;
            var rules = m?.Rules;
            var off = (m as MatchSession)?.UnionBannedBonds();
            var src = MatchBondsMeta.PieceBonds(gd, front, rules, off);
            if (src == null || src.Count == 0) return null;
            var own = MatchBondsMeta.PieceBonds(gd, p, rules, off);
            bool golden = MatchBoard.Truthy(KitShared.Get(rec, "isGolden"));
            var outp = new List<string>();
            if (golden) { foreach (var b in src) if (!own.Contains(b)) outp.Add(b); }
            else if (!own.Contains(src[0])) outp.Add(src[0]);
            return outp;
        }

        /// <summary>`effectsView()`：策略（band）+ 效果 + 悬赏三栏。</summary>
        public List<object> EffectsView()
        {
            var outp = new List<object>();
            var band = !string.IsNullOrEmpty(bandId) ? gd.Band(bandId) : null;
            if (band != null)
            {
                var command = MatchBandCommands.CommandView(this);
                var rows = command != null && (KitShared.Get(band, "skills") as List<object>)?.Count > 0
                    ? MatchBandCommands.DisplayEffects(this, command) : null;
                if (rows != null && rows.Count > 0) outp.AddRange(rows);
                else
                {
                    var legacy = KitShared.M("id", StrOr(KitShared.Get(band, "effectId"), KitShared.Get(band, "bandId")),
                        "name", StrOr(KitShared.Get(band, "effectName"), KitShared.Get(band, "name")),
                        "desc", StrOrEmpty(KitShared.Get(band, "desc")),
                        "iconKind", "band",
                        "iconId", StrOr(KitShared.Get(band, "iconId"), KitShared.Get(band, "bandId")));
                    var progress = MatchBandCommands.BandProgressView(this);
                    if (progress != null) foreach (var kv in progress) legacy[kv.Key] = kv.Value;
                    outp.Add(legacy);
                }
            }
            foreach (var e in effects)
            {
                if (MatchBoard.Truthy(KitShared.Get(e, "hidden"))) continue;
                var v = KitShared.M("id", KitShared.Get(e, "id"),
                    "name", StrOr(KitShared.Get(e, "name"), KitShared.Get(e, "id")),
                    "desc", StrOrEmpty(KitShared.Get(e, "desc")),
                    "iconKind", StrOr(KitShared.Get(e, "iconKind"), "choice"),
                    "iconId", StrOr(KitShared.Get(e, "iconId"), KitShared.Get(e, "id")));
                var counter = KitShared.Get(e, "counter");
                if (counter != null) v["counter"] = counter;
                outp.Add(v);
            }
            foreach (var b in bounties)
            {
                var card = KitShared.Get(b, "card") as Dictionary<string, object>;
                double rl = MatchBoard.JsNumber(KitShared.Get(b, "roundsLeft"));
                double? left = !double.IsNaN(rl) && !double.IsInfinity(rl) && rl < 90 ? rl : (double?)null;
                var eff = KitShared.Get(card, "effectId") is string eid ? gd.Effect(eid) : null;
                outp.Add(KitShared.M("id", KitShared.Get(b, "id"),
                    "name", StrOr(KitShared.Get(card, "name"), "悬赏"),
                    "desc", MatchBounty.BountyText(
                        StrOr(KitShared.Get(eff, "descRaw"), KitShared.Get(card, "desc")), card),
                    "iconKind", "choice",
                    "iconId", StrOr(KitShared.Get(card, "effectId"), "bounty"),
                    "counter", left,
                    "counterText", left == null ? "之后的每场作战" : "还剩 " + MatchBoard.JsStr(left) + " 场作战"));
            }
            return outp;
        }

        /// <summary>0.4 商店格布局：`ps.shop.layout` 优先，否则按等级取数据的 `shopSlots`。</summary>
        Dictionary<string, object> LayoutOf(Dictionary<string, object> shop, int level)
        {
            var src = KitShared.Get(shop, "layout") as Dictionary<string, object> ?? gd.ShopSlots(level);
            return KitShared.M("chess", KitShared.Get(src, "chess"), "item", KitShared.Get(src, "item"));
        }

        /// <summary>对拍夹具：JS 的 `m._boardOps` 缺失时 privateView 返回 []；置空即模拟。</summary>
        public Func<List<object>> BoardOpsSource;

        /// <summary>`_boardOps(ps)`：「同盟盟约速查」浮窗用的简化场上干员表（id / golden / eq 装备种类标记）。</summary>
        public List<object> BoardOps()
        {
            var ops = new List<object>();
            if (!alive) return ops;
            var fused = gd.FusedItemIds();
            foreach (var e in MatchBoard.BoardOrder(board.Entries))
            {
                var piece = e.piece;
                if (!Equals(KitShared.Get(piece, "kind"), "chess")) continue;
                var rec = FieldRecord(gd.Chess(KitShared.Get(piece, "id") as string));
                var eq = new List<object>();
                if (KitShared.Get(piece, "items") is List<object> items)
                    foreach (var raw in items)
                    {
                        var it = raw as Dictionary<string, object>;
                        eq.Add(fused.Contains(KitShared.Get(it, "id") as string) ? 1.0 : 0.0);
                    }
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                string charId = KitShared.Get(rec, "charId") as string;
                o["id"] = !string.IsNullOrEmpty(charId) ? charId : KitShared.Get(piece, "id");
                if (MatchBoard.Truthy(KitShared.Get(rec, "isGolden"))) o["golden"] = 1.0;
                if (eq.Count > 0) o["eq"] = eq;
                ops.Add(o);
            }
            return ops;
        }

        /// <summary>`privateView()`：m.private 的整帧（商店 / 手牌 / 棋盘 / 盟约 / 效果 / 环境）。</summary>
        public Dictionary<string, object> PrivateView()
        {
            var slots = new List<object>();
            foreach (var raw in ShopSlotsList())
            {
                var s = raw as Dictionary<string, object>;
                if (s == null) { slots.Add(null); continue; }
                var v = KitShared.M("kind", KitShared.Get(s, "kind"), "id", KitShared.Get(s, "id"),
                    "price", PriceOf(s), "basePrice", KitShared.Get(s, "basePrice"),
                    "sold", MatchBoard.Truthy(KitShared.Get(s, "sold")),
                    "frozen", MatchBoard.Truthy(KitShared.Get(s, "frozen")));
                slots.Add(v);
            }
            var offer = offers.Count > 0 ? offers[0] : null;
            bool free = ShopNum("freeRefreshes") > 0;
            var boardView = new List<object>();
            foreach (var e in MatchBoard.BoardOrder(board.Entries))
                boardView.Add(PieceView(e.piece, new[] { e.r, e.c }));
            Dictionary<string, object> rewardOffer = null;
            if (offer != null)
            {
                var offSlots = new List<object>();
                foreach (var raw in KitShared.Get(offer, "slots") as List<object> ?? new List<object>())
                {
                    var s = raw as Dictionary<string, object>;
                    offSlots.Add(KitShared.M(
                        "kind", Equals(KitShared.Get(s, "kind"), "item") ? "item" : "chess",
                        "id", KitShared.Get(s, "id"), "price", KitShared.Get(s, "price"),
                        "sold", MatchBoard.Truthy(KitShared.Get(s, "sold"))));
                }
                rewardOffer = KitShared.M("tier", KitShared.Get(offer, "tier"),
                    "source", Equals(KitShared.Get(offer, "source"), "merge") ? "merge" : "special",
                    "label", KitShared.Get(offer, "label") is string lb && lb.Length > 0 ? lb : null,
                    "queued", (double)(offers.Count - 1),
                    "slots", offSlots);
            }
            Dictionary<string, object> personal = null;
            if (personalChoice != null)
            {
                var cards = KitShared.Get(personalChoice, "cards") as List<object> ?? new List<object>();
                personal = KitShared.M("id", KitShared.Get(personalChoice, "id"),
                    "round", KitShared.Get(personalChoice, "round"),
                    "sourceItemId", KitShared.Get(personalChoice, "sourceItemId"),
                    "cards", cards.Select(raw => (object)MatchBounty.BountyCard(gd, raw as Dictionary<string, object>)).ToList());
            }
            var outp = KitShared.M(
                "t", "m.private",
                "playerId", playerId,
                "seat", (double)seat,
                "alive", alive,
                "lp", lp,
                "funds", funds,
                "bandId", bandId,
                "ready", ready,
                "canReady", alive && !TempBlocksReady && personalChoice == null
                    && (commandDrafts == null || commandDrafts.Count == 0) && m.Phase == "PREP",
                "personalChoice", personal,
                "shop", KitShared.M(
                    "level", ShopNum("level"),
                    "maxLevel", (double)gd.MaxShopLevel,
                    "upgradePrice", ShopNum("level") >= gd.MaxShopLevel ? 0.0 : ShopNum("upgradePrice"),
                    "refreshPrice", free ? 0.0 : gd.RefreshPrice,
                    "freeRefreshes", ShopNum("freeRefreshes"),
                    "frozen", MatchBoard.Truthy(KitShared.Get(shop, "frozen")),
                    "refreshSeq", ShopNum("refreshSeq"),
                    "specialRefresh", MatchBoard.Truthy(KitShared.Get(shop, "specialRefresh")),
                    "specialRefreshArmed", ShopNum("specialRefreshCharges") > 0
                        || (KitShared.Get(shop, "bondRefresh") is List<object> brq && brq.Count > 0),
                    // 0.4：商店格布局（chess / item 数量；本局覆盖优先）
                    "layout", LayoutOf(shop, (int)ShopNum("level")),
                    "slots", slots,
                    "rewardOffer", rewardOffer),
                "hand", hand.Select(p => (object)(p == null ? null : PieceView(p))).ToList(),
                // 规程（equipHand）：temp 只暴露装备行的可见格，隐藏暂存另记数量
                "temp", temp.Take(EquipHand ? PlayerCommon.TEMP_SIZE : temp.Count)
                    .Select(p => (object)(p == null ? null : PieceView(p))).ToList(),
                "board", boardView,
                // 「同盟盟约速查」浮窗：自己的场上干员（id / 精锐 / 装备种类标记），按观众裁剪。
                "boardOps", BoardOpsSource != null ? BoardOpsSource() : BoardOps(),
                "prepMapChars", m.PrepMapChars(this),
                "deployCap", (double)DeployCap,
                "deployCount", (double)DeployCount,
                "bonds", MatchBondsMeta.BondList(gd, BondsView(), true, MatchBondsMeta.OffBondCounts(gd, this), tempLayers),
                "effects", EffectsView(),
                "nextEnemies", m.NextEnemiesFor(this),
                "loadout", loadout,
                "ops", ops,
                "standIns", standIns != null ? standIns.Cast<object>().ToList() : new List<object>(),
                "diy", diy,
                "diyBanned", diyBanned != null ? diyBanned.Cast<object>().ToList() : new List<object>(),
                "stats", KitShared.M(
                    "dmgDealt", Math.Floor(KitShared.Num(KitShared.Get(stats, "dmgDealt")) + 0.5),
                    "kills", KitShared.Num(KitShared.Get(stats, "kills")),
                    "leaks", KitShared.Num(KitShared.Get(stats, "leaks")),
                    "gold", KitShared.Num(KitShared.Get(stats, "gold")),
                    "refreshes", KitShared.Num(KitShared.Get(stats, "refreshes")),
                    "merges", KitShared.Num(KitShared.Get(stats, "merges"))));
            // 选择自编：赛季没有该步骤时整键省略，有该步骤时 null = 尚未确认（空表 = 禁用自选）
            if (m.GData?.DiyBringLimits != null)
                outp["diyBring"] = diyBring != null ? diyBring.Cast<object>().ToList() : null;
            // 规程：`stashCount`（仍在隐藏暂存里的件数）紧跟 temp 之后
            if (EquipHand) outp["stashCount"] = (double)TempPieces().Count;
            // 0.4：观战者接管的座位（本人页面据此提示「含此前席位数据，不计入个人统计或奖励」）。
            if (AiTakeoverRound is int takeoverRound) outp["aiTakeoverRound"] = (double)takeoverRound;
            if (command != null)
            {
                outp["command"] = MatchBandCommands.CommandView(this);
                outp["commandDraft"] = MatchBandCommands.CommandDraftView(this);
            }            var bossMate = m.BossMateView(this);
            if (bossMate != null) outp["bossMate"] = bossMate;
            // 0.4：normalMate（大战场左右半场的队友视图）随大战场一起退场
            return outp;
        }
    }
}
