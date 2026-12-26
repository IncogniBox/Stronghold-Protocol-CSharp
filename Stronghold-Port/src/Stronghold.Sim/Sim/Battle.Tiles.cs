// Stronghold.Sim / Battle.Tiles.cs
//
// 逐行移植自原工程 server/sim/battle/tiles.js：地面障碍、挪位与【移动】、倒地干员（isDown / downOn / restTile /
// _layBody）、预留格、战术点与敌人的地面路径。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>开关一个地面障碍（敌人会重读流场）。</summary>
        public void SetObstacle(int r, int c, bool on, string kind = "block") => grid.SetObstacle(r, c, on, kind);

        /// <summary>把一个己方单位挪到另一个格（保持状态），不越过活单位 / 倒地干员。</summary>
        public bool Relocate(Unit unit, int r, int c)
        {
            // 0.4：雷霞追猎者是连续坐标实体，不拥有 _occ 格；格子位移会把它变成普通阻挡者
            if (IsPursuer(unit)) return false;
            if (unit == null || unit.side != "ally" || !unit.alive || !unit.deployed) return false;
            if (!grid.InRect(r, c)) return false;
            int k = r * Constants.COLS + c;
            if (_occ.TryGetValue(k, out var occ) && occ != null && occ != unit && occ.alive) return false;
            if (DownOn(r, c) != null) return false;
            int ok = unit.tileR * Constants.COLS + unit.tileC;
            if (_occ.TryGetValue(ok, out var old) && old == unit) _occ.Remove(ok);
            ReleaseBlocked(unit);
            if (unit.obstacle) grid.SetObstacle(unit.tileR, unit.tileC, false, unit.obstacleKind);
            unit.tileR = r;
            unit.tileC = c;
            unit.x = c;
            unit.y = r;
            unit.ground = grid.IsLow(r, c) && !_elevated.Contains(k);
            _occ[k] = unit;
            if (unit.obstacle) grid.SetObstacle(r, c, true, unit.obstacleKind);
            RefreshRangeUnchecked(unit); // 当前 + 初始范围，CUSTOM_RANGE 触发格
            return true;
        }

        /// <summary>【移动】：离场并在目标位置立刻部署（一次新的部署，但没有 die / death）。</summary>
        public bool MoveRedeploy(Unit unit, int r, int c, bool clearSp = false)
        {
            if (!Relocate(unit, r, c)) return false;
            // #903：一次【移动】= 撤退 + 重新部署，元素量表随真实部署重置、元素爆发的锁一并清掉；其它 buff 保留（DESIGN §22.3）。
            foreach (var b in unit.buffs.FindAll(x => x.flags != null
                         && x.flags.TryGetValue("burstLock", out var bl) && bl))
                RemoveBuff(unit, b);
            unit.elem["burn"] = unit.elem["neural"] = unit.elem["necrosis"] = unit.elem["apoptosis"] = unit.elem["erosion"] = 0;
            unit.MarkDirty();
            unit.deploySeq = ++_deploySeq;
            unit.aggroSeq = unit.deploySeq;
            unit.deployedAt = time;
            var sk = unit.skill;
            if (clearSp && sk != null && !sk.noSkill && sk.kind != "passive" && !(sk.active && sk.isTimed))
            {
                sk.sp = 0;
                sk.charges = sk.spCost <= 0 ? sk.maxCharges : 0;
            }
            Ev(new List<object> { "deploy", (double)unit.id });
            if (HasHook("deploy")) Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["unit"] = unit, ["initial"] = false, ["move"] = true,
            });
            return true;
        }

        /// <summary>自动放置不能占的格（活单位站着，或某己方棋子的待归位格 / 初始格）。</summary>
        public bool IsReservedTile(int r, int c)
        {
            if (r < 0 || r >= Constants.ROWS || c < 0 || c >= Constants.COLS) return true;
            if (_occ.TryGetValue(r * Constants.COLS + c, out var u) && u != null && u.alive) return true;
            foreach (var a in allyUnits)
            {
                if (a.alive || a.removed || (a.kind != "op" && a.kind != "token")) continue;
                var rest = RestTile(a);
                if (rest[0] == r && rest[1] == c) return true;
            }
            return false;
        }

        /// <summary>躺在 (r, c) 的倒地干员（除 except 外），没有则 null。</summary>
        public Unit DownOn(int r, int c, Unit except = null)
        {
            foreach (var a in allyUnits)
            {
                if (a == except || !IsDown(a)) continue;
                var body = a.body ?? new[] { a.tileR, a.tileC };
                if (body[0] == r && body[1] == c) return a;
            }
            return null;
        }

        /// <summary>离场干员回来时站的格：倒地干员的 body，否则自己的初始格。</summary>
        public int[] RestTile(Unit u)
            => IsDown(u) ? (u.body ?? new[] { u.tileR, u.tileC }) : new[] { u.homeR, u.homeC };

        /// <summary>倒地干员躺在哪（被击倒的位置；初始位置被别的棋子占着时回自己的初始格）。</summary>
        public void LayBody(Unit u)
        {
            int r = u.tileR, c = u.tileC, hr = u.homeR, hc = u.homeC;
            u.body = new[] { r, c };
            if (r == hr && c == hc) return;
            if (!u.downAtHome && !allyUnits.Exists(a => a != u && a.uid != null
                && (a.kind == "op" || a.kind == "token") && a.homeR == r && a.homeC == c)) return;
            if (!grid.InRect(hr, hc) || IsReservedTile(hr, hc)) return;
            u.body = new[] { hr, hc };
        }

        /// <summary>战术点（战术家的援军）：初始范围里可站立、未被预留的地面格，优先敌人路径，其次最近。</summary>
        public int[] FindTacticalPoint(Unit unit)
        {
            if (unit == null) return null;
            var onPath = GroundPathTiles();
            int[] best = null;
            int bp = 2;
            double bd = double.PositiveInfinity;
            Cell? bo = null;
            var keys = unit.baseRangeKeys ?? unit.rangeKeys ?? new List<int>();
            foreach (var k in keys)
            {
                int r = (k / Constants.COLS) | 0, c = k % Constants.COLS;
                if (!grid.GroundPassable(r, c) || !grid.CanStand(r, c)) continue;
                if (IsReservedTile(r, c)) continue;
                var o = Dir.LocalOrder(r - unit.tileR, c - unit.tileC, unit.dir);
                double d = Math.Max(Math.Abs(r - unit.tileR), Math.Abs(c - unit.tileC)) + 0.01 * Math.Abs(o.r);
                if (!(d > 0)) continue;
                int p = onPath.Contains(k) ? 0 : 1;
                if (p < bp || (p == bp && (d < bd - 1e-9 || (Math.Abs(d - bd) <= 1e-9 && Dir.LocalBefore(o, bo)))))
                {
                    bp = p;
                    bd = d;
                    bo = o;
                    best = new[] { r, c };
                }
            }
            return best;
        }

        /// <summary>敌人走的地面格（非 FLY 路线逐段寻路；按 grid version 缓存）。</summary>
        public HashSet<int> GroundPathTiles()
        {
            int ver = grid.version;
            var used = _pathRoutesUsed ?? new HashSet<int>();
            _pathRoutesUsed = used;
            int before = used.Count;
            foreach (var p in _pending)
                if (Get(p, "route") == null && Get(p, "routeIndex") is double ri && ri == Math.Floor(ri)) used.Add((int)ri);
            var cached = _pathTiles as HashSet<int>;
            if (cached != null && _pathTilesVer == ver && used.Count == before) return cached;
            var set = new HashSet<int>();
            var R = rect as Rect ?? Geo.NORMAL_RECT;
            List<object> ClampPt(List<object> p)
                => new List<object>
                {
                    (double)Math.Max(R.r0, Math.Min(R.r1, Math.Floor(BattleUtil.Fin(p[0], 0) + 0.5))),
                    (double)Math.Max(R.c0, Math.Min(R.c1, Math.Floor(BattleUtil.Fin(p[1], 0) + 0.5))),
                };
            bool Ok(List<object> p) => p != null && p.Count >= 2 && p[0] is double && p[1] is double;
            bool Walk(Dictionary<string, object> route)
                => route != null && !Equals(Get(route, "motion"), "FLY") && Ok(RouteStart(route));
            bool any = false;
            foreach (var i in used) if (i < routes.Count && Walk(routes[i])) { any = true; break; }
            for (int i = 0; i < routes.Count; i++)
            {
                var route = routes[i];
                if (!Walk(route) || (any && !used.Contains(i))) continue;
                var pts = new List<List<object>> { ClampPt(RouteStart(route)) };
                if (Get(route, "checkpoints") is List<object> cps)
                    foreach (var cp in cps)
                        if (cp is Dictionary<string, object> cpd
                            && (Equals(Get(cpd, "type"), "MOVE") || Equals(Get(cpd, "type"), "APPEAR"))
                            && Get(cpd, "pos") is List<object> pos && Ok(pos))
                            pts.Add(ClampPt(pos));
                if (Get(route, "end") is List<object> end && Ok(end)) pts.Add(ClampPt(end));
                for (int j = 1; j < pts.Count; j++)
                {
                    var a = pts[j - 1];
                    var b = pts[j];
                    var path = grid.FindPath((int)BattleUtil.Fin(a[0], 0), (int)BattleUtil.Fin(a[1], 0),
                        (int)BattleUtil.Fin(b[0], 0), (int)BattleUtil.Fin(b[1], 0))
                        ?? grid.FindPath((int)BattleUtil.Fin(a[0], 0), (int)BattleUtil.Fin(a[1], 0),
                            (int)BattleUtil.Fin(b[0], 0), (int)BattleUtil.Fin(b[1], 0), true);
                    foreach (var cell in path) set.Add(cell.r * Constants.COLS + cell.c);
                }
            }
            _pathTiles = set;
            _pathTilesVer = ver;
            return set;
        }

        /// <summary>场上的倒地干员（等待再部署：计时走完、格空、DP 够）。</summary>
        public bool IsDown(Unit u)
            => u != null && u.side == "ally" && u.kind == "op" && !u.alive && !u.removed
               && u.removeReason != "raid" && u.deploySeq > 0
               && !double.IsNaN(u.respawnAt) && !double.IsInfinity(u.respawnAt);

        /// <summary>倒地干员的倒计时状态（DOWN_STATE）。</summary>
        public int DownState(Unit u)
        {
            if (time + 1e-9 < u.respawnAt) return Constants.DOWN_STATE.COUNTING;
            var rest = RestTile(u);
            int r = rest[0], c = rest[1];
            if ((_occ.TryGetValue(r * Constants.COLS + c, out var occ) && occ != null && occ.alive && occ != u)
                || DownOn(r, c, u) != null) return Constants.DOWN_STATE.WAIT_TILE;
            var ps = GetPlayer(u.ownerId);
            return ps == null || ps.dp + 1e-9 < u.@base["cost"] ? Constants.DOWN_STATE.WAIT_DP : Constants.DOWN_STATE.COUNTING;
        }
    }
}
