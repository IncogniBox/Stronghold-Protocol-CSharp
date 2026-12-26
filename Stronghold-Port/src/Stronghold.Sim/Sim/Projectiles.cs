// Stronghold.Sim / Projectiles.cs
//
// 逐行移植自原工程 server/sim/projectiles.js：投射物飞行与命中。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed class ProjectileSystem
    {
        readonly Battle battle;
        public List<Projectile> list = new List<Projectile>();
        static int _seq;

        public ProjectileSystem(Battle b) { battle = b; }

        static double Fin(double v, double d) => double.IsNaN(v) || double.IsInfinity(v) ? d : v;

        public Projectile Add(Projectile p)
        {
            p.id = ++_seq;
            // JS 的 from 是 `{ u }`（取单位当前位置）或显式坐标；C# 用 fromX/fromY 是否给出来区分
            p.x = p.fromX.HasValue ? Fin(p.fromX.Value, 0) : (p.fromUnit != null ? Fin(p.fromUnit.x, 0) : 0);
            p.y = p.fromY.HasValue ? Fin(p.fromY.Value, 0) : (p.fromUnit != null ? Fin(p.fromUnit.y, 0) : 0);
            p.tseq = p.target != null ? p.target.deploySeq : 0;
            p.tx = p.toX.HasValue ? Fin(p.toX.Value, p.x) : (p.target != null ? Fin(p.target.x, p.x) : p.x);
            p.ty = p.toY.HasValue ? Fin(p.toY.Value, p.y) : (p.target != null ? Fin(p.target.y, p.y) : p.y);
            if (!(p.speed > 0)) p.speed = Constants.PROJECTILE_SPEED;
            if (p.visual == null) p.visual = "arrow";
            if (p.source == null) p.source = p.fromUnit;
            // 0.4：`speedChangeable ?? (visual !== 'none' && visual !== '')`；`removable ?? speedChangeable`。
            p.speedChangeable = p.speedChangeable ?? (p.visual != "none" && p.visual != "");
            p.removable = p.removable ?? p.speedChangeable;
            p.age = 0;
            if (!(p.maxAge > 0)) p.maxAge = 10;
            list.Add(p);
            return p;
        }

        public void Update(double dt)
        {
            if (list.Count == 0) return;
            // 0.4：先摘下当前列表 —— 飞行钩子（projectileStep）里新生成的投射物下一 tick 才开始移动。
            var moving = list;
            list = new List<Projectile>();
            var keep = new List<Projectile>();
            var arrived = new List<Projectile>();
            bool watch = battle.HasHook("projectileStep");
            foreach (var p in moving)
            {
                p.age += dt;
                if (p.target != null)
                {
                    if (p.target.alive && !p.target.hidden && p.target.deploySeq == p.tseq)
                    {
                        p.tx = Fin(p.target.x, p.tx);
                        p.ty = Fin(p.target.y, p.ty);
                    }
                    else if (!p.hitDead) continue; // 目标中途没了：消散
                    else p.target = null;
                }
                double dx = p.tx - p.x, dy = p.ty - p.y;
                double d = DetMath.Hypot(dx, dy);
                double step = p.speed * dt;
                bool lands = d <= step || p.age >= p.maxAge;
                if (lands)
                {
                    p.x = p.tx;
                    p.y = p.ty;
                }
                else
                {
                    p.x += dx / d * step;
                    p.y += dy / d * step;
                }
                if (watch)
                {
                    var ctx = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["projectile"] = p, ["cancel"] = false,
                    };
                    battle.Emit("projectileStep", ctx);
                    if (Json.Truthy(ctx.TryGetValue("cancel", out var cv) ? cv : null)) continue;
                }
                if (lands) arrived.Add(p);
                else keep.Add(p);
            }
            keep.AddRange(list);
            list = keep;
            foreach (var p in arrived)
            {
                if (p.onHit == null) continue;
                var t = p.target != null && p.target.alive && p.target.deploySeq == p.tseq ? p.target : null;
                battle.Safe(() =>
                {
                    p.onHit(new ProjectileHit { target = t, x = p.x, y = p.y });
                    return null;
                }, "projectile.onHit", p.source);
            }
        }

        public void Clear() => list = new List<Projectile>();
    }
}
