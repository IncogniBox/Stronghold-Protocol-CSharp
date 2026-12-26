// Stronghold.Sim / Match/MatchPlayerPlacement.cs
//
// 逐行移植自原工程 server/match/player/placement.js —— g.move（棋盘 / 手牌 / 临时区的摆放与换位）：
// 布阵合法性（board.js canPlace + 召唤物的 ownerRange / ownerRangeOutside / 相邻四格）、
// 干员换格时召回的召唤物（_liftTokensOf / _liftOutOfRange）与原地转向（_reorient）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        /// <summary>某个干员在棋盘上的位置（JS 的 `{ key, piece, dir }`）。</summary>
        public sealed class OwnerPos
        {
            public string key;
            public Dictionary<string, object> piece;
            public string dir;
        }

        // ---- player/prep.js `_gate`（每个准备阶段意图的闸）-----------------------------------------------------------
        public Dictionary<string, object> Gate(bool allowWhenReady = false)
        {
            if (!alive) return MatchCommon.Fail("ELIMINATED");
            if (m.Phase != "PREP") return MatchCommon.Fail("WRONG_PHASE");
            if (ready && !allowWhenReady) return MatchCommon.Fail("WRONG_PHASE", "ready");
            return null;
        }

        // ---- player/placement.js --------------------------------------------------------------------------------------
        /// <summary>
        /// g.move {uid, to, dir?}：棋子 / 召唤物在棋盘、手牌、临时区之间移动；装备只能在手牌内换位。
        /// `dir`（缺省 ⇒ RIGHT；顶层没有时读 `to.dir`）是棋子放上棋盘后的朝向——落在自己那格就是原地转向。
        /// </summary>
        public Dictionary<string, object> Move(double uid, Dictionary<string, object> to, object dir = null)
        {
            var g = Gate(); if (g != null) return g;
            var loc = Find(uid);
            if (loc == null || Equals(KitShared.Get(loc, "area"), "equipped")) return MatchCommon.Fail("BAD_TARGET");
            if (to == null) return MatchCommon.Fail("BAD_TARGET");
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            if (Equals(KitShared.Get(to, "area"), "board"))
            {
                if (Equals(KitShared.Get(piece, "kind"), "item"))
                    return MatchCommon.Fail("BAD_TARGET", "items are equipped, not placed");
                var d = MatchBoard.ParseDir(dir != null ? dir : KitShared.Get(to, "dir"));
                if (d == null) return MatchCommon.Fail("BAD_TARGET", "bad dir");
                object row = KitShared.Get(to, "row"), col = KitShared.Get(to, "col");
                return Equals(KitShared.Get(piece, "kind"), "token")
                    ? MoveTokenToBoard(loc, row, col, d)
                    : MoveChessToBoard(loc, row, col, d);
            }
            if (Equals(KitShared.Get(to, "area"), "hand"))
            {
                if (EquipHand && Equals(KitShared.Get(piece, "kind"), "item"))
                    return MatchCommon.Fail("BAD_TILE");
                double idx = MatchBoard.JsNumber(KitShared.Get(to, "idx"));
                if (!MatchBoard.IsInteger(idx) || idx < 0 || idx >= hand.Count)
                    return MatchCommon.Fail("BAD_TARGET");
                return MoveToHand(loc, (int)idx);
            }
            // 规程：装备只能在自己的整备区行里换位（与占用者对调）
            if (EquipHand && Equals(KitShared.Get(to, "area"), "temp"))
            {
                if (!Equals(KitShared.Get(piece, "kind"), "item"))
                    return MatchCommon.Fail("BAD_TILE");
                double idx = MatchBoard.JsNumber(KitShared.Get(to, "idx"));
                if (!MatchBoard.IsInteger(idx) || idx < 0 || idx >= PlayerCommon.TEMP_SIZE)
                    return MatchCommon.Fail("BAD_TARGET");
                var occ = temp[(int)idx];
                if (ReferenceEquals(occ, piece)) return MatchCommon.Ok();
                double due = occ != null ? TempDue(piece) : 0;
                int locIdx = (int)KitShared.Num(KitShared.Get(loc, "idx"), -1);
                Detach(loc);
                PutTemp((int)idx, piece);
                if (occ != null)
                {
                    PutTemp(locIdx, occ);
                    if (locIdx >= PlayerCommon.TEMP_SIZE)
                        _tempDue[(int)KitShared.Num(KitShared.Get(occ, "uid"), -1)] = (int)due;
                }
                Recompute();
                return MatchCommon.Ok();
            }
            return MatchCommon.Fail("BAD_TARGET");
        }

        /// <summary>棋子的布阵类别来源（补位按补位记录，见 board.js placeClass）。</summary>
        public string PlacementOf(Dictionary<string, object> piece)
        {
            var rec = Equals(KitShared.Get(piece, "kind"), "token")
                ? gd.Token(KitShared.Get(piece, "id") as string)
                : gd.Chess(KitShared.Get(piece, "id") as string);
            return MatchBoard.PlaceClass(this, rec);
        }

        /// <summary>棋盘格是否落在**当前**布阵场（自己那块，或 boss 回合里它的半场）。</summary>
        public bool InFieldAt(object r, object c)
        {
            DeployMap();
            return MatchBoard.InField(MatchBoard.JsNumber(r), MatchBoard.JsNumber(c));
        }

        /// <summary>棋子能不能站在 (r, c)：布阵地图的类别 + 召唤物的范围绑定。</summary>
        public bool Legal(Dictionary<string, object> piece, object r, object c, OwnerPos owner = null)
        {
            if (LegalHook != null) return LegalHook(piece, (int)MatchBoard.JsNumber(r), (int)MatchBoard.JsNumber(c));
            var dmap = DeployMap();
            double rr = MatchBoard.JsNumber(r), cc = MatchBoard.JsNumber(c);
            if (!MatchBoard.CanPlace(dmap, PlacementOf(piece), rr, cc)) return false;
            // “模拟宝藏”（enemy_9038_achest）：标记还在时，所在格无法部署
            var marks = commandMarks;
            if (marks != null)
                foreach (var m in marks)
                {
                    if (!Equals(KitShared.Get(m, "enemyId"), "enemy_9038_achest")) continue;
                    if (MatchBoard.JsNumber(KitShared.Get(m, "row")) != rr
                        || MatchBoard.JsNumber(KitShared.Get(m, "col")) != cc) continue;
                    if (Json.Truthy(KitShared.Get(m, "persistent"))
                        || MatchBoard.JsNumber(KitShared.Get(m, "round")) == this.m.Round) return false;
                }
            var k = MatchBoard.TileKey(rr, cc);
            var range = SummonRange(piece, owner);
            if (range != null && !range.Contains(k)) return false;
            var outside = SummonExcluded(piece, owner);
            return outside == null || !outside.Contains(k);
        }

        /// <summary>
        /// 范围绑定召唤物（狼群 / 流形 / 重构体）可站的格：主人按部署朝向旋转后的攻击范围；
        /// 杰西卡的盾用固定的相邻四格。不适用 / 主人不在场 → null。
        /// </summary>
        public HashSet<string> SummonRange(Dictionary<string, object> piece, OwnerPos owner = null)
        {
            if (piece == null || !Equals(KitShared.Get(piece, "kind"), "token")) return null;
            var grid = SummonPlacement.SummonPlacementGrid(KitShared.Get(piece, "id"));
            var tok = gd.Token(KitShared.Get(piece, "id") as string);
            if (grid == null && !(KitShared.Get(tok, "ownerRange") is bool or0 && or0))
                return null;
            return OwnerRangeOf(piece, owner, grid);
        }

        /// <summary>范围外召唤物（战术锚点）**不能**站的格（主人的攻击范围）；不适用 → null。</summary>
        public HashSet<string> SummonExcluded(Dictionary<string, object> piece, OwnerPos owner = null)
        {
            if (piece == null || !Equals(KitShared.Get(piece, "kind"), "token")) return null;
            var tok = gd.Token(KitShared.Get(piece, "id") as string);
            if (!(KitShared.Get(tok, "ownerRangeOutside") is bool oo && oo)) return null;
            return OwnerRangeOf(piece, owner, null);
        }

        /// <summary>召唤物主人的攻击范围（或固定放置格）；主人不在棋盘上 → null。</summary>
        HashSet<string> OwnerRangeOf(Dictionary<string, object> piece, OwnerPos owner = null,
            List<object> placementGrid = null)
        {
            var at = owner;
            if (at == null)
                foreach (var kv in board.Entries)
                {
                    var p = kv.Value;
                    if (KitShared.Num(KitShared.Get(p, "uid"), -1) == KitShared.Num(KitShared.Get(piece, "ownerUid"), -1)
                        && Equals(KitShared.Get(p, "kind"), "chess"))
                    {
                        at = new OwnerPos { key = kv.Key, piece = p, dir = MatchBoard.PieceDir(p) };
                        break;
                    }
                }
            var chess = at != null ? gd.Chess(KitShared.Get(at.piece, "id") as string) : null;
            if (chess == null) return null;
            var rec = FieldRecord(chess);   // 0.2.0 补位：补位干员用自己的范围
            List<object> grid = placementGrid;
            if (grid == null)
            {
                List<object> fromLoadout = null;
                try
                {
                    var lo = LoadoutRecord.Resolve(rec, LoadoutFor(chess));
                    var cells = LoadoutRecord.AttackRangeGrid(LoadoutRecord.Apply(rec, lo));
                    fromLoadout = cells?.Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList();
                }
                catch { fromLoadout = null; }
                grid = fromLoadout ?? KitShared.Get(rec, "rangeGrid") as List<object>;
            }
            var rc = MatchBoard.ParseKey(at.key);
            return MatchBoard.OwnerRangeKeys(grid, (int)rc[0], (int)rc[1], at.dir);
        }

        static void AddList(List<string> list, string v) => list.Add(v);

        void ToastNames(string msgid, List<string> names)
            => m.Toast(this, "warn", I18n.Msg(msgid, KitShared.M("names",
                names.Select(n => (object)I18n.Dn(n)).ToList())));

        /// <summary>
        /// 主人转向 / 晋升 / 换装 / 移动后落在攻击范围外的范围绑定召唤物退回堆叠；仍在范围内的留下。
        /// 被动收走（allowTemp）没有堆叠时进可扩展的临时区。返回从棋盘上撤下的数量。
        /// </summary>
        public int LiftOutOfRange()
        {
            var back = new List<string>();
            var gone = new List<string>();
            var backOut = new List<string>();
            var goneOut = new List<string>();
            var backAdjacent = new List<string>();
            var goneAdjacent = new List<string>();
            var backTile = new List<string>();
            var goneTile = new List<string>();
            foreach (var kv in board.Entries.ToList())
            {
                var k = kv.Key;
                var p = kv.Value;
                if (!Equals(KitShared.Get(p, "kind"), "token")) continue;
                var rc0 = MatchBoard.ParseKey(k);
                // 0.4.1：落在它不能站的地块（位置类别 / 水域 / 阻挡 / 宝箱）也退回堆叠；仍合法则保留朝向与身份。
                if (Legal(p, rc0[0], rc0[1])) continue;
                var range = SummonRange(p);
                var outside = SummonExcluded(p);
                bool inside = outside != null && outside.Contains(k);
                bool rangeBad = inside || (range != null && !range.Contains(k));
                board.Delete(k);
                bool ok = ReturnToken(p, null, true);
                var returned = !rangeBad ? (ok ? backTile : goneTile)
                    : inside ? (ok ? backOut : goneOut)
                    : SummonPlacement.SummonPlacementGrid(KitShared.Get(p, "id")) != null
                        ? (ok ? backAdjacent : goneAdjacent)
                        : (ok ? back : gone);
                var tok = gd.Token(KitShared.Get(p, "id") as string);
                var nm = KitShared.Get(tok, "name") as string;
                AddList(returned, string.IsNullOrEmpty(nm) ? KitShared.Get(p, "id") as string : nm);
            }
            if (back.Count > 0) ToastNames("{names}只能部署在召唤者攻击范围内，已退回整备区", back);
            if (gone.Count > 0) ToastNames("{names}只能部署在召唤者攻击范围内，整备区已满，下回合返还", gone);
            if (backOut.Count > 0) ToastNames("{names}只能部署在召唤者攻击范围外，已退回整备区", backOut);
            if (goneOut.Count > 0) ToastNames("{names}只能部署在召唤者攻击范围外，整备区已满，下回合返还", goneOut);
            if (backAdjacent.Count > 0) ToastNames("{names}只能部署在召唤者相邻四格，已退回整备区", backAdjacent);
            if (goneAdjacent.Count > 0) ToastNames("{names}只能部署在召唤者相邻四格，整备区已满，下回合返还", goneAdjacent);
            if (backTile.Count > 0) ToastNames("{names}不能部署在该地块，已退回整备区", backTile);
            if (goneTile.Count > 0) ToastNames("{names}不能部署在该地块，整备区已满，下回合返还", goneTile);
            return back.Count + gone.Count + backOut.Count + goneOut.Count + backAdjacent.Count + goneAdjacent.Count
                + backTile.Count + goneTile.Count;
        }

        /// <summary>按 (ownerKey, dir) 的新范围，owner 的范围绑定召唤物是否都有地方可退（堆叠或空槽）。</summary>
        public bool RoomForOutOfRange(Dictionary<string, object> owner, string ownerKey, string dir)
        {
            var at = new OwnerPos { key = ownerKey, piece = owner, dir = dir };
            double uid = KitShared.Num(KitShared.Get(owner, "uid"), -1);
            var stacks = hand.Concat(temp)
                .Where(p => p != null && Equals(KitShared.Get(p, "kind"), "token")
                    && KitShared.Num(KitShared.Get(p, "ownerUid"), -1) == uid)
                .ToList();
            var needSlot = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in board.Entries)
            {
                var p = kv.Value;
                if (!Equals(KitShared.Get(p, "kind"), "token")
                    || KitShared.Num(KitShared.Get(p, "ownerUid"), -1) != uid
                    || stacks.Any(s => Equals(KitShared.Get(s, "id"), KitShared.Get(p, "id")))) continue;
                var range = SummonRange(p, at);
                var outside = SummonExcluded(p, at);
                if ((range != null && !range.Contains(kv.Key)) || (outside != null && outside.Contains(kv.Key)))
                    needSlot.Add(KitShared.Get(p, "id") as string);
            }
            // 规程：召唤物只能回手牌（装备行不放召唤物）
            var slots = EquipHand ? hand : hand.Concat(temp).ToList();
            return needSlot.Count <= slots.Count(p => p == null);
        }

        /// <summary>干员从手牌 / 临时区放上棋盘（或棋盘内换位 / 交换）。</summary>
        public Dictionary<string, object> MoveChessToBoard(Dictionary<string, object> loc,
            object row, object col, string dir = "RIGHT")
        {
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            if (!InFieldAt(row, col) || !Legal(piece, row, col)) return MatchCommon.Fail("BAD_TILE");
            double rr = MatchBoard.JsNumber(row), cc = MatchBoard.JsNumber(col);
            var key = MatchBoard.TileKey(rr, cc);
            var occ = board.Get(key);
            if (ReferenceEquals(occ, piece)) return Reorient(piece, dir);
            if (Equals(KitShared.Get(loc, "area"), "board"))
            {
                // 棋盘 → 棋盘：移动或交换（被交换者要能在原格合法站着，并保留自己的朝向）
                if (occ != null)
                {
                    var src = MatchBoard.ParseKey(KitShared.Get(loc, "key") as string);
                    bool ownSummon = Equals(KitShared.Get(occ, "kind"), "token")
                        && KitShared.Num(KitShared.Get(occ, "ownerUid"), -1) == KitShared.Num(KitShared.Get(piece, "uid"), -1);
                    if (!ownSummon && !Legal(occ, src[0], src[1])) return MatchCommon.Fail("BAD_TILE");
                    board.Set(KitShared.Get(loc, "key") as string, occ);
                }
                else board.Delete(KitShared.Get(loc, "key") as string);
                piece["dir"] = dir;
                board.Set(key, piece);
                // 0.4.1：不再整体撤下召唤物；recompute 的 _liftOutOfRange 只收走最终不合法的那些。
                Recompute();
                return MatchCommon.Ok();
            }
            // 手牌 / 临时区 → 棋盘
            if (occ == null || !Equals(KitShared.Get(occ, "kind"), "chess"))
            {
                if (DeployCount >= DeployCap) return MatchCommon.Fail("BOARD_FULL");
            }
            Detach(loc);
            if (occ != null)
            {
                board.Delete(key);
                if (Equals(KitShared.Get(occ, "kind"), "chess"))
                {
                    RemoveTokensOf(KitShared.Num(KitShared.Get(occ, "uid"), -1));
                    PutBack(loc, occ);
                }
                else ReturnToken(occ, loc);
            }
            piece["dir"] = dir;
            board.Set(key, piece);
            GrantTokensFor(piece);
            Recompute();
            var rec = gd.Chess(KitShared.Get(piece, "id") as string);
            if (HasTraitForHook != null && HasTraitForHook(KitShared.Get(rec, "charId") as string))
                m.Dispatch(this, "onTraitDeploy", KitShared.M("piece", piece));
            return MatchCommon.Ok();
        }

        /// <summary>原地转向：新范围撇下的召唤物无处可去时 HAND_FULL（什么都不改）。</summary>
        public Dictionary<string, object> Reorient(Dictionary<string, object> piece, string dir)
        {
            if (MatchBoard.PieceDir(piece) == dir) return MatchCommon.Ok();
            if (Equals(KitShared.Get(piece, "kind"), "chess"))
            {
                var loc = Find(KitShared.Num(KitShared.Get(piece, "uid"), -1));
                if (loc != null && Equals(KitShared.Get(loc, "area"), "board")
                    && !RoomForOutOfRange(piece, KitShared.Get(loc, "key") as string, dir))
                    return MatchCommon.Fail("HAND_FULL");
            }
            piece["dir"] = dir;
            Recompute();
            return MatchCommon.Ok();
        }

        /// <summary>把棋子放回 `loc` 描述的槽（该槽还空着），否则找任意空位。</summary>
        public bool PutBack(Dictionary<string, object> loc, Dictionary<string, object> piece)
        {
            // 规程：按种类回到手牌 / 装备行（优先原槽）
            if (EquipHand)
                return Stow(piece, allowTemp: true,
                    preferIdx: Equals(KitShared.Get(loc, "area"), "hand")
                        ? KitShared.Num(KitShared.Get(loc, "idx"), double.NaN) : (double?)null) != null;
            if (Equals(KitShared.Get(loc, "area"), "hand"))
            {
                int idx = (int)KitShared.Num(KitShared.Get(loc, "idx"), -1);
                if (idx >= 0 && idx < hand.Count && hand[idx] == null) { hand[idx] = piece; return true; }
            }
            if (Equals(KitShared.Get(loc, "area"), "temp"))
            {
                int idx = (int)KitShared.Num(KitShared.Get(loc, "idx"), -1);
                if (idx >= 0 && idx < temp.Count && temp[idx] == null) { PutTemp(idx, piece); return true; }
            }
            return Stow(piece, allowTemp: true) != null;
        }

        /// <summary>
        /// 棋盘上的召唤物回手牌：并进主人的堆叠，否则占一个空槽。`allowTemp: false`（玩家自己撤回）
        /// 时手牌满且无堆叠可并 ⇒ 返回 false（像任何一张牌一样 HAND_FULL）。
        /// </summary>
        public bool ReturnTokenReal(Dictionary<string, object> tok, Dictionary<string, object> preferLoc, bool allowTemp)
        {
            var stack = hand.Concat(temp).FirstOrDefault(p => p != null
                && Equals(KitShared.Get(p, "kind"), "token")
                && KitShared.Num(KitShared.Get(p, "ownerUid"), -1) == KitShared.Num(KitShared.Get(tok, "ownerUid"), -1)
                && Equals(KitShared.Get(p, "id"), KitShared.Get(tok, "id")));
            if (stack != null)
            {
                stack["count"] = CountOf(stack) + CountOf(tok);
                return true;
            }
            if (!MatchBoard.Truthy(KitShared.Get(tok, "count"))) tok["count"] = 1.0;
            if (preferLoc != null && Equals(KitShared.Get(preferLoc, "area"), "hand"))
            {
                int idx = (int)KitShared.Num(KitShared.Get(preferLoc, "idx"), -1);
                if (idx >= 0)
                {
                    while (hand.Count <= idx) hand.Add(null);
                    if (hand[idx] == null) { hand[idx] = tok; return true; }
                }
            }
            return Stow(tok, allowTemp: allowTemp) != null;
        }

        /// <summary>召唤物放上棋盘（拖到自己主人身上就是与主人交换）。</summary>
        public Dictionary<string, object> MoveTokenToBoard(Dictionary<string, object> loc,
            object row, object col, string dir = "RIGHT")
        {
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            if (!InFieldAt(row, col)) return MatchCommon.Fail("BAD_TILE");
            double rr = MatchBoard.JsNumber(row), cc = MatchBoard.JsNumber(col);
            var key = MatchBoard.TileKey(rr, cc);
            var occ = board.Get(key);
            OwnerPos ownerAfter = null;
            if (Equals(KitShared.Get(loc, "area"), "board") && occ != null && !ReferenceEquals(occ, piece)
                && KitShared.Num(KitShared.Get(occ, "uid"), -1) == KitShared.Num(KitShared.Get(piece, "ownerUid"), -1))
                ownerAfter = new OwnerPos
                {
                    key = KitShared.Get(loc, "key") as string,
                    piece = occ,
                    dir = MatchBoard.PieceDir(occ),
                };
            if (!Legal(piece, rr, cc, ownerAfter)) return MatchCommon.Fail("BAD_TILE");
            if (ReferenceEquals(occ, piece)) return Reorient(piece, dir);
            if (Equals(KitShared.Get(loc, "area"), "board"))
            {
                if (occ != null)
                {
                    var src = MatchBoard.ParseKey(KitShared.Get(loc, "key") as string);
                    if (!Legal(occ, src[0], src[1])) return MatchCommon.Fail("BAD_TILE");
                    board.Set(KitShared.Get(loc, "key") as string, occ);
                }
                else board.Delete(KitShared.Get(loc, "key") as string);
                piece["dir"] = dir;
                board.Set(key, piece);
                // 0.4.1：位移后的召唤物按最终位置复核（recompute → _liftOutOfRange），仍合法的保留。
                Recompute();
                return MatchCommon.Ok();
            }
            if (occ != null) return MatchCommon.Fail("BAD_TILE", "occupied");
            // 主人必须在场上，召唤物才可部署
            var owner = board.Values.FirstOrDefault(p =>
                KitShared.Num(KitShared.Get(p, "uid"), -1) == KitShared.Num(KitShared.Get(piece, "ownerUid"), -1));
            if (owner == null) return MatchCommon.Fail("BAD_TARGET", "owner not deployed");
            if (CountOf(piece) > 1)
            {
                piece["count"] = CountOf(piece) - 1;
                var one = NewPiece("token", KitShared.Get(piece, "id") as string, KitShared.M(
                    "count", 1.0, "ownerUid", KitShared.Get(piece, "ownerUid"), "dir", dir));
                board.Set(key, one);
            }
            else
            {
                Detach(loc);
                piece["count"] = 1.0;
                piece["dir"] = dir;
                board.Set(key, piece);
            }
            Recompute();
            return MatchCommon.Ok();
        }

        /// <summary>棋子回手牌（棋盘的干员是撤退：占空槽或与手牌干员交换）。</summary>
        public Dictionary<string, object> MoveToHand(Dictionary<string, object> loc, int idx)
        {
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            var occ = idx >= 0 && idx < hand.Count ? hand[idx] : null;
            if (ReferenceEquals(occ, piece)) return MatchCommon.Ok();
            if (Equals(KitShared.Get(piece, "kind"), "token"))
            {
                if (!Equals(KitShared.Get(loc, "area"), "board")) return SwapContainers(loc, idx);
                board.Delete(KitShared.Get(loc, "key") as string);
                if (!ReturnToken(piece, occ == null ? KitShared.M("area", "hand", "idx", (double)idx) : null, false))
                {
                    board.Set(KitShared.Get(loc, "key") as string, piece);
                    return MatchCommon.Fail("HAND_FULL");
                }
                Recompute();
                return MatchCommon.Ok();
            }
            if (Equals(KitShared.Get(loc, "area"), "board"))
            {
                bool OwnStack(Dictionary<string, object> p) => p != null
                    && Equals(KitShared.Get(p, "kind"), "token")
                    && KitShared.Num(KitShared.Get(p, "ownerUid"), -1) == KitShared.Num(KitShared.Get(piece, "uid"), -1);
                if (occ == null || OwnStack(occ))
                {
                    board.Delete(KitShared.Get(loc, "key") as string);
                    RemoveTokensOf(KitShared.Num(KitShared.Get(piece, "uid"), -1));
                    SetHandSlot(idx, piece);
                }
                else if (Equals(KitShared.Get(occ, "kind"), "chess"))
                {
                    var src = MatchBoard.ParseKey(KitShared.Get(loc, "key") as string);
                    if (!Legal(occ, src[0], src[1])) return MatchCommon.Fail("BAD_TILE");
                    // 替补卡接管撤退干员那格，并沿用那格的朝向
                    occ["dir"] = MatchBoard.PieceDir(piece);
                    board.Set(KitShared.Get(loc, "key") as string, occ);
                    SetHandSlot(idx, piece);
                    RemoveTokensOf(KitShared.Num(KitShared.Get(piece, "uid"), -1));
                    GrantTokensFor(occ);
                }
                else
                {
                    int j = MatchBoard.FreeSlot(hand.Cast<object>().ToList());
                    if (j < 0) j = hand.FindIndex(p => OwnStack(p));
                    if (j < 0) return MatchCommon.Fail("HAND_FULL");
                    board.Delete(KitShared.Get(loc, "key") as string);
                    RemoveTokensOf(KitShared.Num(KitShared.Get(piece, "uid"), -1));
                    SetHandSlot(j, piece);
                }
                Recompute();
                return MatchCommon.Ok();
            }
            return SwapContainers(loc, idx);
        }

        /// <summary>手牌 / 临时区 → 手牌槽：进空槽或与占用者交换。</summary>
        public Dictionary<string, object> SwapContainers(Dictionary<string, object> loc, int idx)
        {
            var piece = KitShared.Get(loc, "piece") as Dictionary<string, object>;
            var occ = idx >= 0 && idx < hand.Count ? hand[idx] : null;
            Detach(loc);
            SetHandSlot(idx, piece);
            if (occ != null)
            {
                if (Equals(KitShared.Get(loc, "area"), "hand")) SetHandSlot((int)KitShared.Num(KitShared.Get(loc, "idx"), -1), occ);
                else PutTemp((int)KitShared.Num(KitShared.Get(loc, "idx"), -1), occ);
            }
            Recompute();
            return MatchCommon.Ok();
        }

        void SetHandSlot(int idx, Dictionary<string, object> piece)
        {
            if (idx < 0) return;
            while (hand.Count <= idx) hand.Add(null);
            hand[idx] = piece;
        }
    }
}
