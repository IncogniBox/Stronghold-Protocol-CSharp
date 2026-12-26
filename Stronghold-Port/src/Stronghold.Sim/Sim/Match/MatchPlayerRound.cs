// Stronghold.Sim / Match/MatchPlayerRound.cs
//
// 逐行移植自原工程 server/match/player/round.js —— 回合生命周期（startRound / endPrep / eliminate）、
// recompute（合法性 / 越界召唤物 / 临时区补位 / 盟约重算与 onBondActivate / onBondChange / onActiveBonds）、
// 盟约视图与 battleInput（棋盘单位 + 装备 / 补位 / 自选 / 潜能 / 皮肤 / 特训链 / 联防状态）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        /// <summary>`this.diyPickOf(id)`：自选槽位的挑选（player/diy.js）；查无时回落到钩子。</summary>
        public Dictionary<string, object> DiyPickOf(string id)
        {
            if (id != null && _diyRecords.Get(id) is Dictionary<string, object> rec
                && KitShared.Get(rec, "diyFor") is string slotBase)
                return KitShared.Get(diy, slotBase) as Dictionary<string, object>;
            return DiyPickOfHook?.Invoke(id);
        }

        /// <summary>新回合：重置本回合计数、收入（onIncome 可改写）、召唤物补发、商店重摇（冻结位保留）。</summary>
        public void StartRound(int r)
        {
            var auditCap = Audit?.CapturePlayerRoundStart(this);
            roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshes"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0, ["spent"] = 0.0,
                ["gainedChess"] = 0.0, ["arts"] = 0.0,
            };
            pendingLayerGains = null;
            if (r > 1)
                shop["upgradePrice"] = Math.Max(0, ShopNum("upgradePrice") - 1);
            var ev = KitShared.M("round", (double)r, "income", gd.Income(r), "pending", pendingFunds);
            pendingFunds = 0;
            m.Dispatch(this, "onIncome", ev);
            double NonNeg(object v)
            {
                double n = MatchBoard.JsNumber(v);
                return !double.IsNaN(n) && !double.IsInfinity(n) && n > 0 ? Math.Truncate(n) : 0;
            }
            AddFunds(NonNeg(KitShared.Get(ev, "income")) + NonNeg(KitShared.Get(ev, "pending")));
            ready = false;
            // 上个 prep 期限里从临时区移除的召唤物堆叠回来了
            foreach (var p in board.Values.ToList())
                if (Equals(KitShared.Get(p, "kind"), "chess")) GrantTokensFor(p);
            RollShop(keepFrozen: true);
            shop["frozen"] = false;
            foreach (var raw in ShopSlotsList())
                if (raw is Dictionary<string, object> s) s["frozen"] = false;
            Recompute();
            if (auditCap != null) Audit.CheckPlayerRoundStart(this, r, auditCap);
        }

        /// <summary>准备期末：结算到期临时件；清空未冻结商店；不保留余钱的盟约把资金归零。</summary>
        public void EndPrep()
        {
            ResolveTemp();
            LapseOffers();
            prepsEnded++;
            foreach (var uid in _tempDue.Keys.ToList())
                if (!temp.Any(p => p != null && KitShared.Num(KitShared.Get(p, "uid"), -1) == uid)) _tempDue.Remove(uid);
            ClearUnfrozenShop();
            if (!MatchBandCommands.KeepsFunds(this)) funds = 0;
            ready = true;
            Dirty();
            Audit?.CheckEndPrep(this, null);
        }

        /// <summary>`lapseOffers()`：本 prep 到期的奖励报价整份作废（不给玩家代选）。</summary>
        public void LapseOffers()
        {
            var kept = offers.Where(o => OfferDue(o) > prepsEnded).ToList();
            if (kept.Count == offers.Count) return;
            offers = kept;
            Dirty();
        }

        /// <summary>淘汰：全部棋子的副本回池、装备回库存、棋盘 / 手牌 / 临时区清空。</summary>
        public void Eliminate(int round)
        {
            tempLayers = null;
            alive = false;
            ready = false;
            eliminatedRound = round;
            var all = new List<Dictionary<string, object>>();
            foreach (var p in board.Values) all.Add(p);
            foreach (var p in hand) if (p != null) all.Add(p);
            foreach (var p in temp) if (p != null) all.Add(p);
            foreach (var p in all)
            {
                ReturnCopies(p);
                if (Equals(KitShared.Get(p, "kind"), "item")) ReleaseItemStock(p);
                foreach (var raw in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                    if (raw is Dictionary<string, object> it) ReleaseItemStock(it);
            }
            board.Clear();
            for (int i = 0; i < hand.Count; i++) hand[i] = null;
            for (int i = 0; i < temp.Count; i++) temp[i] = null;
            _tempDue.Clear();
            offers.Clear();
            bounties.Clear();
            personalChoice = null;
            if (shop != null) shop["slots"] = new List<object>();
            funds = 0;
            pendingFunds = 0;
            Recompute();
        }

        /// <summary>`recompute()`：布阵合法性、越界召唤物、临时区补位、盟约重算与三个钩子。</summary>
        public void RecomputeReal()
        {
            DeployMap();
            if (_legalityStale) EvictIllegal();
            LiftOutOfRange();
            FillHandFromTemp();
            // 规程：重建视图前丢掉 noStack 盟约的过期隐藏层数（含待报告与临时账本）。
            if (gd.RegulationLayers)
                foreach (var id in gd.BondIds)
                    if (MatchBoard.Truthy(KitShared.Get(gd.Bond(id), "noStack")))
                    {
                        layers?.Remove(id);
                        pendingLayerGains?.Remove(id);
                        tempLayers?.Remove(id);
                    }
            var prev = bonds;
            bonds = MatchBondsMeta.ComputeBonds(gd, this);
            MatchBandCommands.SyncCommand(this);
            Dirty();
            // 0.4：onBondActivate / onBondChange 已删除，只剩 onActiveBonds（活跃集合变化）
            ReportActiveBonds(prev, bonds);
        }

        /// <summary>激活盟约集合变化时派发 onActiveBonds（每名在场的棋手一次）。</summary>
        void ReportActiveBonds(Dictionary<string, object> before, Dictionary<string, object> after)
        {
            if (!alive) return;
            if (!m.IsCurrentPlayer(this)) return;
            var activated = new List<object>();
            var deactivated = new List<object>();
            foreach (var id in gd.BondIds)
            {
                var b = KitShared.Get(before, id) as Dictionary<string, object>;
                var a = KitShared.Get(after, id) as Dictionary<string, object>;
                bool was = b != null && MatchBoard.Truthy(KitShared.Get(b, "active"));
                bool isNow = a != null && MatchBoard.Truthy(KitShared.Get(a, "active"));
                if (isNow && !was) activated.Add(id);
                else if (was && !isNow) deactivated.Add(id);
            }
            if (activated.Count > 0 || deactivated.Count > 0)
                m.Dispatch(this, "onActiveBonds", KitShared.M("activated", activated, "deactivated", deactivated));
        }

        public double ActivatedLayersNow() => MatchBondsMeta.ActivatedLayers(bonds);

        /// <summary>视图里的盟约状态（本场战果的层数预览也算进去）。</summary>
        public Dictionary<string, object> BondsView()
            => MatchBondsMeta.BondsWithGains(bonds, pendingLayerGains, gd);

        /// <summary>`battleInput`：这位棋手的 PlayerBattleInput。</summary>
        public Dictionary<string, object> BattleInput(string side = "L", double colOffset = 0,
            Dictionary<double, object> carry = null, bool reached = false)
        {
            DeployMap();
            if (_legalityStale) Recompute();
            // 哥伦比亚 6 人：源石辅助仪已继承的装备效果同时作用于所有至少携带 1 件装备的【哥伦比亚】干员。
            bool columbiaSix = bonds != null && bonds.TryGetValue(StardustBonds.COLUMBIA, out var cbRaw)
                && cbRaw is Dictionary<string, object> cb
                && Json.Truthy(KitShared.Get(cb, "active"))
                && KitShared.Num(KitShared.Get(cb, "tier")) >= 6;
            var devicePool = StardustBondsMeta.PeekDevicePool(this);
            bool hasPool = devicePool != null && devicePool.Count > 0;
            double playerRatio = hasPool ? StardustBondsMeta.PlayerDeviceRatio(this) : 0;
            var units = new List<object>();
            foreach (var e in MatchBoard.BoardOrder(board.Entries))
            {
                var piece = e.piece;
                string kind = KitShared.Get(piece, "kind") as string;
                if (kind == "chess")
                {
                    var rawItems = KitShared.Get(piece, "items") as List<object> ?? new List<object>();
                    var itemIds = rawItems.Select(x => (object)KitShared.Get(x as Dictionary<string, object>, "id")).ToList();
                    int inheritedStart = -1;
                    double inheritedRatio = 0;
                    if (hasPool && StardustBondsMeta.PieceHasDevice(this, piece))
                    {
                        // 源石辅助仪已继承并销毁的装备仍参与本场战斗（所有辅助仪共用继承池）
                        itemIds.AddRange(devicePool);
                        inheritedStart = rawItems.Count;
                        inheritedRatio = StardustBondsMeta.DeviceRatioForPiece(this, piece);
                    }
                    else if (hasPool && columbiaSix && rawItems.Count > 0
                        && MatchBondsMeta.PieceBonds(gd, piece).Contains(StardustBonds.COLUMBIA))
                    {
                        // 哥伦比亚 6 人：把继承池共享给所有携带装备的哥伦比亚干员
                        itemIds.AddRange(devicePool);
                        inheritedStart = rawItems.Count;
                        inheritedRatio = playerRatio;
                    }
                    var u = KitShared.M("uid", KitShared.Num(KitShared.Get(piece, "uid")),
                        "kind", "chess", "chessId", KitShared.Get(piece, "id"),
                        "row", e.r, "col", e.c, "dir", MatchBoard.PieceDir(piece),
                        "items", itemIds);
                    if (inheritedStart >= 0)
                    {
                        u["deviceInheritedStart"] = (double)inheritedStart;
                        u["deviceInheritedRatio"] = inheritedRatio;
                    }
                    // 棋子级追加盟约（白金特质）：随棋子一起进入战斗。
                    if (KitShared.Get(piece, "bondGrants") is List<object> bondGrants && bondGrants.Count > 0)
                        u["pieceData"] = KitShared.M("bondGrants", bondGrants);
                    var progress = MatchViewPrep.EquippedItemProgress(this, piece);
                    if (progress != null) u["itemProgress"] = progress;
                    var tags = MatchShowTags.GarrisonShowTags(this, piece);
                    if (tags != null) u["garrisonTags"] = tags;
                    var pick = DiyPickOf(KitShared.Get(piece, "id") as string);
                    if (pick != null)
                    {
                        u["diy"] = KitShared.M("charId", KitShared.Get(pick, "charId"),
                            "skillIndex", KitShared.Get(pick, "skillIndex"),
                            "uniEquipId", KitShared.Get(pick, "uniEquipId"));
                    }
                    else if (FieldsStandIn(gd.Chess(KitShared.Get(piece, "id") as string)))
                    {
                        u["standIn"] = true;
                    }
                    else
                    {
                        var lo = LoadoutFor(gd.Chess(KitShared.Get(piece, "id") as string));
                        u["skillIndex"] = KitShared.Get(lo, "skillIndex");
                        u["moduleId"] = KitShared.Get(lo, "moduleId");
                    }
                    var cv = MatchBoard.Truthy(KitShared.Get(u, "standIn"))
                        ? ((double, double)?)null : CultivationFor(gd.Chess(KitShared.Get(piece, "id") as string));
                    if (cv != null)
                    {
                        u["potential"] = cv.Value.Item1;
                        u["cultivate"] = cv.Value.Item2;
                    }
                    var skinId = SkinFor(gd.Chess(KitShared.Get(piece, "id") as string),
                        pick != null ? KitShared.Get(pick, "charId") as string : null);
                    if (!string.IsNullOrEmpty(skinId)) u["skin"] = skinId;
                    if (carry != null && carry.TryGetValue(KitShared.Num(KitShared.Get(piece, "uid"), -1), out var cs))
                        u["carryState"] = cs;
                    units.Add(u);
                }
                else if (kind == "token")
                {
                    var u = KitShared.M("uid", KitShared.Num(KitShared.Get(piece, "uid")),
                        "kind", "token", "tokenId", KitShared.Get(piece, "id"),
                        "row", e.r, "col", e.c, "dir", MatchBoard.PieceDir(piece),
                        "ownerUid", KitShared.Get(piece, "ownerUid"));
                    if (carry != null && carry.TryGetValue(KitShared.Num(KitShared.Get(piece, "uid"), -1), out var cs))
                        u["carryState"] = cs;
                    units.Add(u);
                }
            }
            var playerEffects = new List<object>();
            foreach (var eft in this.effects)
            {
                if (!(KitShared.Get(eft, "battle") is bool battle && !battle))
                    playerEffects.Add(KitShared.M("id", KitShared.Get(eft, "id"),
                        "key", KitShared.Get(eft, "key"),
                        "source", KitShared.Get(eft, "iconKind"),
                        "params", KitShared.Get(eft, "params"),
                        "counter", KitShared.Get(eft, "counter"),
                        "data", KitShared.Get(eft, "data")));
            }
            var input = KitShared.M(
                "playerId", playerId,
                "seat", (double)seat,
                "side", side,
                "colOffset", colOffset,
                "units", units);
            // 0.4：指令效果先铺上去，bonds / bandId / bandProgress / playerEffects / deviceOverrides 再覆盖它
            if (command != null)
                foreach (var kv in MatchBandCommands.CommandBattleInput(this, units))
                    input[kv.Key] = kv.Value;
            input["bonds"] = MatchBondsMeta.BondSnapshot(reached ? BondsView() : bonds);
            input["bandId"] = bandId;
            var bandProgress = MatchBandCommands.BandProgressView(this);
            if (bandProgress != null) input["bandProgress"] = bandProgress;
            input["playerEffects"] = playerEffects;
            input["deviceOverrides"] = new Dictionary<string, object>(
                deviceOverrides.ToDictionary(kv => kv.Key, kv => (object)kv.Value), StringComparer.Ordinal);
            // 规程 bench 召唤：带换人守卫的棋盘才带整备区输入（0.4 regulationBench，默认表无该效果键 ⇒ 不写）。
            var bench = RegulationBench();
            if (bench != null) input["bench"] = bench;
            return input;
        }

        /// <summary>规程里会从整备区换人的守卫效果键（0.4 `SWITCH_EFFECTS`）。</summary>
        static readonly HashSet<string> SWITCH_EFFECTS = new HashSet<string>(StringComparer.Ordinal)
        {
            "act3autochess_gar_effect_switchcharinhand[trigger]",
            "act3autochess_gar_effect_switchhand_triggergar",
        };

        /// <summary>`boardNeedsBench(ps)`：棋盘上有棋子挂着换人守卫。</summary>
        bool BoardNeedsBench()
        {
            foreach (var e in MatchBoard.BoardOrder(board.Entries))
            {
                var piece = e.piece;
                if (!Equals(KitShared.Get(piece, "kind"), "chess")) continue;
                var rec = gd.Chess(KitShared.Get(piece, "id") as string);
                if (!(KitShared.Get(rec, "garrisonIds") is List<object> gids)) continue;
                foreach (var gidRaw in gids)
                {
                    var g = gd.Garrison(gidRaw as string);
                    if (g != null && SWITCH_EFFECTS.Contains(KitShared.Get(g, "effectKey") as string)) return true;
                }
            }
            return false;
        }

        /// <summary>`regulationBench(ps)`：整备区手牌作为完整的战斗输入（0.4 player/round.js）。</summary>
        List<object> RegulationBench()
        {
            if (!BoardNeedsBench()) return null;
            var bench = new List<object>();
            for (int i = 0; i < hand.Count; i++)
            {
                var piece = hand[i];
                if (piece == null || !Equals(KitShared.Get(piece, "kind"), "chess")) continue;
                var rec = gd.Chess(KitShared.Get(piece, "id") as string);
                var itemIds = (KitShared.Get(piece, "items") as List<object> ?? new List<object>())
                    .Select(x => (object)KitShared.Get(x as Dictionary<string, object>, "id")).ToList();
                var u = KitShared.M(
                    "uid", KitShared.Get(piece, "uid"),
                    "kind", "chess",
                    "chessId", KitShared.Get(piece, "id"),
                    "idx", (double)i,
                    "dir", MatchBoard.PieceDir(piece),
                    "items", itemIds,
                    "bonds", KitShared.Get(rec, "bonds") is List<object> rb ? new List<object>(rb) : new List<object>());
                var benchPool = StardustBondsMeta.PeekDevicePool(this);
                if (benchPool != null && benchPool.Count > 0 && StardustBondsMeta.PieceHasDevice(this, piece))
                {
                    int normalCount = itemIds.Count;
                    itemIds.AddRange(benchPool);
                    u["deviceInheritedStart"] = (double)normalCount;
                    u["deviceInheritedRatio"] = StardustBondsMeta.DeviceRatioForPiece(this, piece);
                }
                var progress = MatchViewPrep.EquippedItemProgress(this, piece);
                if (progress != null) u["itemProgress"] = progress;
                var tags = MatchShowTags.GarrisonShowTags(this, piece);
                if (tags != null) u["garrisonTags"] = tags;
                var pick = DiyPickOf(KitShared.Get(piece, "id") as string);
                if (pick != null)
                {
                    u["diy"] = KitShared.M("charId", KitShared.Get(pick, "charId"),
                        "skillIndex", KitShared.Get(pick, "skillIndex"),
                        "uniEquipId", KitShared.Get(pick, "uniEquipId"));
                }
                else if (FieldsStandIn(rec))
                {
                    u["standIn"] = true;
                }
                else
                {
                    var lo = LoadoutFor(rec);
                    u["skillIndex"] = KitShared.Get(lo, "skillIndex");
                    u["moduleId"] = KitShared.Get(lo, "moduleId");
                }
                var cv = MatchBoard.Truthy(KitShared.Get(u, "standIn")) ? ((double, double)?)null : CultivationFor(rec);
                if (cv != null)
                {
                    u["potential"] = cv.Value.Item1;
                    u["cultivate"] = cv.Value.Item2;
                }
                var skinId = SkinFor(rec, pick != null ? KitShared.Get(pick, "charId") as string : null);
                if (!string.IsNullOrEmpty(skinId)) u["skin"] = skinId;
                bench.Add(u);
            }
            return bench;
        }
    }
}
