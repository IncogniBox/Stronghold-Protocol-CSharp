// Stronghold.Sim / Displacement.cs
//
// 逐行移植自原工程 server/sim/battle/displacement.js：敌人位移（受力等级 = 力度 − 重量）、推开 / 拉近、原始位移 displace
// 与“能不能被移动”。公开签名照 JS 用 opts 对象（{from,dir,fixed,fixedAngle,inward,effect,keepFacing}）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class DisplacementMath
    {
        static double Fin(object v, double d) => BattleUtil.Fin(v, d);

        /// <summary>受力等级 level 的官方推开距离（格）。</summary>
        public static double PushTiles(double level, bool effect = false)
        {
            int l = (int)Math.Floor(Fin(level, -99) + 0.5);
            if (l <= -3) return 0;
            var table = effect ? Constants.PUSH_TILES_EFFECT : Constants.PUSH_TILES;
            return table.TryGetValue(Math.Min(3, l).ToString(System.Globalization.CultureInfo.InvariantCulture), out var v) ? v : 0;
        }

        public static double PushUnbalance(double level)
        {
            int l = (int)Math.Floor(Fin(level, -99) + 0.5);
            if (l <= -3) return 0;
            return Constants.PUSH_UNBALANCE.TryGetValue(Math.Min(3, l).ToString(System.Globalization.CultureInfo.InvariantCulture), out var v) ? v : 0;
        }

        public static double PullUnbalance(double level)
        {
            int l = (int)Math.Floor(Fin(level, -99) + 0.5);
            return l <= -3 ? 0 : l < -1 ? Constants.PULL_UNBALANCE_WEAK : Constants.PULL_UNBALANCE;
        }
    }

    public sealed partial class Battle
    {
        static bool OptBool(Dictionary<string, object> o, string k, bool d = false)
            => o != null && o.TryGetValue(k, out var v) ? Json.Truthy(v) : d;

        static bool PointOf(object src, out double x, out double y)
        {
            x = y = 0;
            if (src is Unit u) { x = u.x; y = u.y; return true; }
            if (src is Dictionary<string, object> p && p.TryGetValue("x", out var xo) && p.TryGetValue("y", out var yo)
                && IsNum(xo) && IsNum(yo)) { x = BattleUtil.Fin(xo, 0); y = BattleUtil.Fin(yo, 0); return true; }
            return false;
        }

        /// <summary>坐标分量可能是 double（JSON）也可能是 int（如 `Dir.Vec` 的 Cell），按 JS 的 Number() 语义接受。</summary>
        static bool IsNum(object v) => v is double || v is int || v is long || v is float || v is decimal;

        public double ForceLevel(Unit e, double force)
            => Math.Floor(BattleUtil.Fin(force, 0) + 0.5) - (e != null && e.s != null ? e.s.massLevel : 0);

        /// <summary>推开敌人 `e`（力度 `force`）。返回移动的格数。</summary>
        public double Push(Unit e, double force, Dictionary<string, object> opts = null)
        {
            bool hasFrom = PointOf(Get(opts, "from"), out double fx0, out double fy0);
            bool hasDir = PointOf(Get(opts, "dir"), out double dirX, out double dirY);
            bool fixedDir = OptBool(opts, "fixed"), fixedAngle = OptBool(opts, "fixedAngle");
            bool inward = OptBool(opts, "inward"), effect = OptBool(opts, "effect");
            bool keepFacing = opts == null || !opts.ContainsKey("keepFacing") || Json.Truthy(opts["keepFacing"]);
            if (!Displaceable(e)) { StaticForce(e, force, false); return 0; }
            double level = ForceLevel(e, force);
            if (!hasFrom) { fx0 = e.x; fy0 = e.y; }
            double vx = e.x - fx0, vy = e.y - fy0, d = DetMath.Hypot(vx, vy);
            double ux = 0, uy = 0;
            double dl = hasDir ? DetMath.Hypot(dirX, dirY) : 0;
            if (dl > 0)
            {
                ux = dirX / dl;
                uy = dirY / dl;
                if (hasFrom && !fixedDir
                    && (d < Constants.PUSH_DIRECTIONAL_MIN_DIST
                        || (!fixedAngle && vx * ux + vy * uy < d * Math.Sqrt(0.5))))
                {
                    level -= 2;
                    if (d > 1e-6) { ux = vx / d; uy = vy / d; }
                }
            }
            else if (d > 1e-6) { ux = vx / d; uy = vy / d; }
            else if (!inward && Get(opts, "from") is Unit fu) { ux = fu.fwd.c; uy = fu.fwd.r; }
            else return 0;
            double dist = DisplacementMath.PushTiles(level, effect);
            if (inward && !(dl > 0))
            {
                ux = -ux; uy = -uy;
                dist = Math.Min(dist, Math.Max(0, d - Constants.PULL_STOP_RADIUS));
            }
            double hold = DisplacementMath.PushUnbalance(level);
            double moved = Displace(e, new Dictionary<string, object>(StringComparer.Ordinal) { ["x"] = ux, ["y"] = uy },
                dist, new Dictionary<string, object>(StringComparer.Ordinal) { ["dur"] = hold, ["keepFacing"] = keepFacing });
            if (hold > 0) Unbalance(e, moved > 0 ? hold : Constants.UNBALANCE_MIN);
            return moved;
        }

        /// <summary>把敌人 `e` 拉向 opts.to（力度 `force`）。返回移动的格数。</summary>
        public double Pull(Unit e, double force, Dictionary<string, object> opts = null)
        {
            if (!PointOf(Get(opts, "to"), out double tx, out double ty)) return 0;
            var center = Get(opts, "center") as Unit;
            if (e != null && center != null && center.side == "ally" && e.blockedBy == center) return 0;
            if (!Displaceable(e)) { StaticForce(e, force, true); return 0; }
            double level = ForceLevel(e, force);
            double hold = DisplacementMath.PullUnbalance(level);
            if (!(hold > 0)) return 0;
            double dx = tx - e.x, dy = ty - e.y, d0 = DetMath.Hypot(dx, dy);
            if (!(d0 > 1e-6)) { Unbalance(e, hold); return 0; }
            double ux = dx / d0, uy = dy / d0;
            double full = d0;
            double cx = center != null ? center.x : tx;
            double cy = center != null ? center.y : ty;
            double r = Math.Max(0, BattleUtil.Fin(Get(opts, "stop") ?? Constants.PULL_STOP_RADIUS, Constants.PULL_STOP_RADIUS));
            double wx = e.x - cx, wy = e.y - cy, wu = wx * ux + wy * uy, w2 = wx * wx + wy * wy;
            if (w2 <= r * r) full = 0;
            else
            {
                double disc = wu * wu - w2 + r * r;
                if (disc >= 0) { double t = -wu - Math.Sqrt(disc); if (t >= 0) full = Math.Min(full, t); }
            }
            double dist = level >= 0 ? full
                : level == -1 ? Math.Min(full, Constants.PULL_WEAK_SHARE * d0)
                : Math.Min(full, Constants.PULL_CRAWL);
            bool keepFacing = opts == null || !opts.ContainsKey("keepFacing") || Json.Truthy(opts["keepFacing"]);
            double moved = dist > 1e-6
                ? Displace(e, new Dictionary<string, object>(StringComparer.Ordinal) { ["x"] = ux, ["y"] = uy }, dist,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["dur"] = hold, ["keepFacing"] = keepFacing })
                : 0;
            Unbalance(e, hold);
            return moved;
        }

        /// <summary>力度 `force` 的推开在开阔地上会移动 `e` 多少格。</summary>
        public double PushDistance(Unit e, double force, Dictionary<string, object> opts = null)
            => Displaceable(e) ? DisplacementMath.PushTiles(ForceLevel(e, force), OptBool(opts, "effect")) : 0;

        /// <summary>把 `e` 拉到干员 `unit` 的“面前”。</summary>
        public double PullToFront(Unit e, Unit unit, double force)
        {
            if (unit == null) return 0;
            var f = unit.fwd;
            return Pull(e, force, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["to"] = new Dictionary<string, object>
                {
                    ["x"] = unit.x + f.c * Constants.PULL_ORIGIN, ["y"] = unit.y + f.r * Constants.PULL_ORIGIN,
                },
                ["center"] = unit, ["stop"] = Constants.PULL_STOP_RADIUS,
            });
        }

        public bool Displaceable(Unit e)
            => e != null && e.alive && e.side == "enemy" && !e.isBoss
               && !(e.s.flags.TryGetValue("noDisplace", out var nd) && nd)
               && !Json.Truthy(Get(e.def, "staticBody"));

        void StaticForce(Unit e, double force, bool pull = false)
        {
            if (!(e != null && e.alive && e.side == "enemy" && !e.isBoss
                  && !(e.s.flags.TryGetValue("noDisplace", out var nd) && nd)
                  && Json.Truthy(Get(e.def, "staticBody")))) return;
            double level = ForceLevel(e, force);
            if (level >= -2)
                Unbalance(e, pull ? Math.Max(Constants.UNBALANCE_MIN, DisplacementMath.PullUnbalance(level)) : Constants.UNBALANCE_MIN);
        }

        public void Unbalance(Unit e, double dur)
        {
            if (!(dur > 0) || e == null || !e.alive) return;
            double until = time + dur;
            if (!(e.unbalanceUntil >= until)) e.unbalanceUntil = until;
            CutAttackStand(e);
            e.atkStandUntil = double.NegativeInfinity;
        }

        /// <summary>沿 dir 把敌人移动 `distance` 格（可走格才前进）。返回实际移动的格数。</summary>
        public double Displace(Unit e, Dictionary<string, object> dir, double distance, Dictionary<string, object> opts = null)
        {
            if (!Displaceable(e)) return 0;
            PointOf(dir, out double dxv, out double dyv);
            double len = DetMath.Hypot(dxv, dyv);
            if (!(len > 0)) return 0;
            double eff = Math.Min(BattleUtil.Fin(distance, 0), 2 * Constants.COLS);
            if (!(eff > 0)) return 0;
            double dur = BattleUtil.Fin(Get(opts, "dur"), 0);
            bool keepFacing = OptBool(opts, "keepFacing");
            double ux = dxv / len, uy = dyv / len;
            double moved = 0;
            const double stepLen = 0.1;
            while (moved + 1e-9 < eff) // loop-cap: 距离上限 2*COLS、步长 0.1
            {
                double s = Math.Min(stepLen, eff - moved);
                double nx = e.x + ux * s, ny = e.y + uy * s;
                int r = (int)Math.Floor(ny + 0.5), c = (int)Math.Floor(nx + 0.5);
                bool ok = e.motion == "FLY" ? grid.InRect(r, c) : grid.GroundPassable(r, c);
                if (!ok) break;
                e.x = nx;
                e.y = ny;
                moved += s;
            }
            if (moved > 0)
            {
                Unblock(e);
                CutAttackStand(e);
                e.atkStandUntil = double.NegativeInfinity;
                if (e.route != null) e.route.pts = null;
                var payload = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["x"] = e.x, ["y"] = e.y, ["id"] = (double)e.id,
                };
                if (dur > 0) payload["dur"] = dur;
                if (keepFacing) payload["keepFacing"] = true;
                Fx("displace", payload);
            }
            return moved;
        }
    }
}
