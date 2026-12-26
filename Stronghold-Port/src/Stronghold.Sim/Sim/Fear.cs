// Stronghold.Sim / Fear.cs
//
// 逐行移植自原工程 server/sim/fear.js（恐惧移动控制器）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed class FearStamp
    {
        public double seq, hx, hy;
        public bool self;
        public double sx, sy;
    }

    public sealed class FearMove
    {
        public double seq = -1;
        public List<int> tiles = new List<int>();
        public List<PointD> pts;
        public int i;
        public int ver;
        public double px, py;
        public int k;
        public PointD goal;
    }

    public static class Fear
    {
        /// <summary>半径 10 格。</summary>
        public const double FEAR_RADIUS = 10;
        /// <summary>左右各 45°。</summary>
        public static readonly double FEAR_HALF_COS = Math.Sqrt(0.5);
        /// <summary>寻路距离 5 格内。</summary>
        public const double FEAR_REACH = 5;
        /// <summary>0.5 边长正方形随机偏移。</summary>
        public const double FEAR_JITTER = 0.5;

        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>在 buff 上盖一次恐惧印记（Battle.applyStatus）。</summary>
        public static void StampFear(IAiBattle b, Unit target, Buff buff, Unit source)
        {
            bool self = source == null || source == target;
            b.fearSeq = b.fearSeq + 1;
            var stamp = new FearStamp
            {
                seq = b.fearSeq,
                hx = target.x, hy = target.y,
                self = self,
                sx = self ? target.x : source.x,
                sy = self ? target.y : source.y,
            };
            if (buff.data == null) buff.data = new Dictionary<string, object>(StringComparer.Ordinal);
            buff.data["fear"] = stamp;
        }

        /// <summary>最新的恐惧印记（没有则 null）。</summary>
        public static FearStamp StampOf(Unit e)
        {
            FearStamp best = null;
            foreach (var b in e.buffs)
            {
                if ((b.status == "fear" || b.key == "fear") && b.data != null && b.data.TryGetValue("fear", out var fv))
                {
                    var f = fv as FearStamp;
                    if (f != null && (best == null || f.seq > best.seq)) best = f;
                }
            }
            return best;
        }

        static Leg GoalOf(Unit e)
        {
            var legs = e.route?.legs;
            if (legs == null) return null;
            for (int i = legs.Count - 1; i >= 0; i--)
                if (legs[i].final && (legs[i].t == "move" || legs[i].t == "appear")) return legs[i];
            return null;
        }

        static bool Passable(Grid g, bool fly, int r, int c)
            => fly ? g.FlyPassable(r, c) : g.Walkable(r, c, true);

        /// <summary>恐惧可达地块（行优先顺序）。</summary>
        public static List<int> ReachableTiles(IAiBattle b, Unit e, FearStamp st)
        {
            var outp = new List<int>();
            if (st == null || st.self) return outp;
            double dx = st.hx - st.sx, dy = st.hy - st.sy, d = DetMath.Hypot(dx, dy);
            if (!(d > 1e-9)) return outp;
            double ux = dx / d, uy = dy / d;
            var g = b.grid;
            bool fly = e.motion == "FLY";
            var goal = GoalOf(e);
            FlowField field = null, field2 = null;
            if (!fly && goal != null)
            {
                field = g.FlowField(goal.r, goal.c);
                field2 = g.FlowField(goal.r, goal.c, true, true);
            }
            for (int r = g.r0; r <= g.r1; r++)
            {
                for (int c = g.c0; c <= g.c1; c++)
                {
                    double vx = c - st.hx, vy = r - st.hy, L = DetMath.Hypot(vx, vy);
                    if (L > FEAR_RADIUS + 1e-9) continue;
                    if (L > 1e-9 && vx * ux + vy * uy < FEAR_HALF_COS * L - 1e-9) continue;
                    if (!Passable(g, fly, r, c) || g.Tile(r, c).special == "end") continue;
                    int k = r * Constants.COLS + c;
                    if (field != null && field.dist[k] < 0 && field2.dist[k] < 0) continue;
                    outp.Add(k);
                }
            }
            return outp;
        }

        static bool OpenTile(Grid g, bool fly, int k)
        {
            int r = k / Constants.COLS, c = k - r * Constants.COLS;
            return Passable(g, fly, r, c) && (fly || !g.IsObstacle(r, c));
        }

        static double StepsBetween(IAiBattle b, Unit e, int from, int to, double limit)
        {
            if (from == to) return 0;
            var g = b.grid;
            bool fly = e.motion == "FLY";
            if (!OpenTile(g, fly, to)) return double.PositiveInfinity;
            var frontier = new List<int> { from };
            var seen = new HashSet<int>(frontier);
            for (int d = 1; d <= limit && frontier.Count > 0; d++)
            {
                var next = new List<int>();
                foreach (var k in frontier)
                {
                    int r = k / Constants.COLS, c = k - r * Constants.COLS;
                    int[][] dirs = { new[] { 1, 0 }, new[] { 0, 1 }, new[] { -1, 0 }, new[] { 0, -1 } };
                    foreach (var dk in dirs)
                    {
                        int rr = r + dk[0], cc = c + dk[1];
                        if (!g.InRect(rr, cc)) continue;
                        int kk = rr * Constants.COLS + cc;
                        if (seen.Contains(kk)) continue;
                        if (kk == to) return d;
                        seen.Add(kk);
                        if (OpenTile(g, fly, kk)) next.Add(kk);
                    }
                }
                frontier = next;
            }
            return double.PositiveInfinity;
        }

        static (int r, int c, int k) HereOf(Grid g, Unit e)
        {
            int r = Math.Max(g.r0, Math.Min(g.r1, (int)Math.Floor(e.y + 0.5)));
            int c = Math.Max(g.c0, Math.Min(g.c1, (int)Math.Floor(e.x + 0.5)));
            return (r, c, r * Constants.COLS + c);
        }

        static bool PlanPath(IAiBattle b, Unit e, FearMove m)
        {
            var g = b.grid;
            var h = HereOf(g, e);
            var pts = new List<PointD>();
            if (e.motion != "FLY" && m.k != h.k)
            {
                if (!OpenTile(g, false, m.k)) return false;
                int r = m.k / Constants.COLS, c = m.k - r * Constants.COLS;
                var wp = g.Waypoints(h.r, h.c, r, c);
                if (wp == null) return false;
                for (int j = 1; j < wp.Count - 1; j++) pts.Add(new PointD { x = wp[j].c, y = wp[j].r });
                var first = pts.Count > 0 ? pts[0] : new PointD { x = c, y = r };
                if ((e.x != h.c || e.y != h.r) && !g.StraightClear(e.x, e.y, new Cell((int)first.y, (int)first.x)))
                    pts.Insert(0, new PointD { x = h.c, y = h.r });
            }
            pts.Add(m.goal);
            m.pts = pts;
            m.i = 0;
            m.ver = g.version;
            return true;
        }

        static void PickCheckpoint(IAiBattle b, Unit e, FearMove m)
        {
            int here = HereOf(b.grid, e).k;
            int k = here;
            if (m.tiles.Count > 0)
            {
                int i = (int)Math.Floor(b.Rng() * m.tiles.Count);
                int cand = m.tiles[i];
                if (StepsBetween(b, e, here, cand, FEAR_REACH) <= FEAR_REACH) k = cand;
                else m.tiles.RemoveAt(i);
            }
            double ox = (b.Rng() - 0.5) * FEAR_JITTER, oy = (b.Rng() - 0.5) * FEAR_JITTER;
            bool Aim(int key)
            {
                int r = key / Constants.COLS, c = key - r * Constants.COLS;
                m.k = key;
                m.goal = new PointD { x = c + ox, y = r + oy };
                return PlanPath(b, e, m);
            }
            if (!Aim(k)) Aim(here);
        }

        /// <summary>恐惧移动的一帧（updateEnemy 在 fear 标志下调用）。</summary>
        public static void MoveFeared(IAiBattle b, Unit e, double dt)
        {
            var st = StampOf(e);
            var m = e.mem.TryGetValue("fearMove", out var mv) ? mv as FearMove : null;
            if (m == null || (st != null && m.seq != st.seq))
            {
                m = new FearMove { seq = st != null ? st.seq : -1, tiles = ReachableTiles(b, e, st), pts = null, i = 0 };
                e.mem["fearMove"] = m;
            }
            if (m.pts != null && (m.ver != b.grid.version || e.x != m.px || e.y != m.py) && !PlanPath(b, e, m)) m.pts = null;
            var R = e.route;
            var leg = R != null && R.legs != null && R.legIdx < R.legs.Count ? R.legs[R.legIdx] : null;
            if (leg != null && leg.t == "wait")
            {
                if (R.waitLeft == null) R.waitLeft = leg.time;
                R.waitLeft -= dt;
                if (R.waitLeft <= 1e-9) { R.waitLeft = null; R.legIdx++; }
            }
            if (R != null) R.pts = null;
            double speed = e.s.moveSpeed * Constants.MOVE_SCALE;
            bool moved = false;
            if (speed > 0)
            {
                double dist = speed * dt;
                for (int guard = 8; dist > 1e-9 && guard > 0; guard--)
                {
                    if (m.pts == null || m.i >= m.pts.Count) PickCheckpoint(b, e, m);
                    var p = m.pts[m.i];
                    double dx = p.x - e.x, dy = p.y - e.y, d = DetMath.Hypot(dx, dy);
                    if (d <= dist) { e.x = p.x; e.y = p.y; dist -= d; m.i++; }
                    else { e.x += (dx / d) * dist; e.y += (dy / d) * dist; dist = 0; }
                    moved = moved || d > 1e-9;
                }
            }
            m.px = e.x; m.py = e.y;
            e.moving = moved;
        }

        /// <summary>恐惧结束：忘掉控制器，路线从当前位置重新规划。</summary>
        public static void EndFear(Unit e)
        {
            e.mem["fearMove"] = null;
            if (e.route != null) e.route.pts = null;
        }
    }
}
