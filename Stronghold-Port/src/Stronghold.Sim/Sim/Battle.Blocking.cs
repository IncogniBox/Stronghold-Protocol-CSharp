// Stronghold.Sim / Battle.Blocking.cs
//
// 逐行移植自原工程 server/sim/battle/blocking.js：接触阻挡（阻挡半径 / 容量 / 围墙 / 起飞）、阻挡者的可打目标、
// 解除阻挡与解除后的隐匿恢复窗口。
//
// `_occ`（敌人占格索引）与 `grid` 由 queries.js / spawns.js 维护；这里先声明字段。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>敌人占格索引（queries.js `_indexEnemies` 维护；键 = r * COLS + c）。</summary>
        public Dictionary<int, Unit> _occ = new Dictionary<int, Unit>();
        /// <summary>关卡地形格（Grid；spawns.js / deploy.js 用）。</summary>
        public Grid grid;
        /// <summary>0.4 `_lethaniaPursuers`：本场出现过雷霞追猎者（连续实体不在 `_occ`，阻挡需额外扫描友军表）。</summary>
        public bool _lethaniaPursuers;

        static bool IsPursuer(Unit u)
            => u != null && u.mem != null && u.mem.TryGetValue("lethaniaPursuit", out var v) && Json.Truthy(v);

        static int JsRound(double v) => (int)Math.Floor(v + 0.5);

        /// <summary>尝试在敌人 `e` 脚下把它挡住；成功返回 true。</summary>
        public bool CheckBlock(Unit e)
        {
            if (e == null) return false;
            if (e.blockedBy != null || e.hidden || !e.alive) return e.blockedBy != null;
            var f = e.s.flags;
            if (BuffFlag(f, "unblockable") || BuffFlag(f, "levitate") || BuffFlag(f, "fear") || BuffFlag(f, "sleep")) return false;
            int r0 = JsRound(e.y), c0 = JsRound(e.x);
            double w = e.blockWeight ?? 1;
            Unit u = null;
            double bd = double.PositiveInfinity;
            bool fly = e.isFlying;
            for (int r = r0 - 1; r <= r0 + 1; r++)
            {
                if (r < 0 || r >= Constants.ROWS) continue;
                for (int c = c0 - 1; c <= c0 + 1; c++)
                {
                    // 斜邻格的格心 ≥ √0.5：地面（与装置）半径够不到
                    if (c < 0 || c >= Constants.COLS || (!fly && r != r0 && c != c0)) continue;
                    if (!_occ.TryGetValue(r * Constants.COLS + c, out var o) || o == null) continue;
                    if (IsPursuer(o)) continue;
                    if (!BlockerFor(o, e, w, fly)) continue;
                    double d2 = (e.x - c) * (e.x - c) + (e.y - r) * (e.y - r);
                    double k = fly ? 1 + (o.s.blockRadiusScale) : 1;
                    double r2 = o.kind == "device" ? Constants.BLOCK_RADIUS_SQ.device
                        : fly ? Constants.BLOCK_RADIUS_SQ.fly * k * k : Constants.BLOCK_RADIUS_SQ.ground;
                    if (d2 < r2 && d2 < bd) { u = o; bd = d2; }
                }
            }
            // 连续坐标的雷霞追猎者不占 `_occ`：按实际坐标扫友军表（只在出现过追猎者的场次做）
            if (_lethaniaPursuers)
                foreach (var o in allyUnits)
                {
                    if (!IsPursuer(o) || o.kind != "token" || !o.alive || !o.deployed) continue;
                    if (!BlockerFor(o, e, w, fly)) continue;
                    double d2 = (e.x - o.x) * (e.x - o.x) + (e.y - o.y) * (e.y - o.y);
                    double k = fly ? 1 + o.s.blockRadiusScale : 1;
                    double r2 = fly ? Constants.BLOCK_RADIUS_SQ.fly * k * k : Constants.BLOCK_RADIUS_SQ.ground;
                    if (d2 < r2 && d2 < bd) { u = o; bd = d2; }
                }
            if (u == null) return false;
            e.blockedBy = u;
            u.blocking.Add(e);
            e.moving = false;
            if (HasHook("blocked")) Emit("blocked", new Dictionary<string, object>(StringComparer.Ordinal) { ["blocker"] = u, ["enemy"] = e });
            return true;
        }

        /// <summary>盟友 `u` 挡住的、它按 `profile` 能打到的敌人。</summary>
        public List<Unit> BlockedTargets(Unit u, UnitProfile profile)
        {
            var outp = new List<Unit>();
            if (u == null || u.blocking == null || u.blocking.Count == 0) return outp;
            foreach (var e in u.blocking)
                if (e.blockedBy == u && Targeting.CanTargetEnemy(u, e, profile)) outp.Add(e);
            return outp;
        }

        /// <summary>盟友 / 装置 `u` 现在能不能挡敌人 `e`（除接触距离外的一切条件）。</summary>
        public bool BlockerFor(Unit u, Unit e, double w, bool? fly = null)
        {
            if (u == null) return false;
            bool isFly = fly ?? e.isFlying;
            var f = u.s.flags;
            if (!u.alive || !u.deployed || u.hidden
                || BuffFlag(f, "noBlock") || BuffFlag(f, "sleep") || BuffFlag(f, "noNewBlock")) return false;
            if (isFly && !(BuffFlag(f, "blockFly") || (u.profile != null && u.profile.blockFly))) return false;
            // 地面敌人：只有没起飞、且站在地面单位能通过的地面格上的地面单位才挡
            if (!isFly && (!u.ground || BuffFlag(f, "liftoff")
                || grid == null || grid.Tile(u.tileR, u.tileC).pass != "ALL")) return false;
            double cap = u.s.blockCnt;
            if (cap <= 0) return false;
            double used = 0;
            foreach (var x in u.blocking) used += x.blockWeight ?? 1;
            return used + w <= cap;
        }

        public void Unblock(Unit e)
        {
            var bl = e.blockedBy;
            if (bl == null) return;
            int i = bl.blocking.IndexOf(e);
            if (i >= 0) bl.blocking.RemoveAt(i);
            e.blockedBy = null;
            StealthSwitch(e);
        }

        /// <summary>解除盟友 `u` 挡着的全部敌人（阵亡、撤退、阻挡数下降、换人…）。</summary>
        public void ReleaseBlocked(Unit u)
        {
            if (u == null || u.blocking == null || u.blocking.Count == 0) return;
            var was = u.blocking;
            u.blocking = new List<Unit>();
            foreach (var e in was)
                if (e.blockedBy == u) { e.blockedBy = null; StealthSwitch(e); }
        }

        /// <summary>敌人 `e` 的阻挡刚刚结束：每条隐匿源按恢复时间关闭（stealthOff）。</summary>
        public void StealthSwitch(Unit e)
        {
            if (e == null || e.side != "enemy" || !e.alive || !BuffFlag(e.s.flags, "stealth")) return;
            foreach (var b in new List<Buff>(e.buffs))
            {
                if (b.flags == null || !BuffFlag(b.flags, "stealth")) continue;
                double t = b.data != null && b.data.TryGetValue("stealthRestore", out var sr) && sr is double srd && Fin(srd)
                    ? srd : Constants.STEALTH_RESTORE;
                if (t > 0)
                    AddBuff(e, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = Targeting.StealthOffKey(b.key), ["duration"] = t,
                        ["flags"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["stealthOff"] = true },
                    });
            }
        }
    }
}
