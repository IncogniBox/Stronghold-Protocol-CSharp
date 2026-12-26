// Stronghold.Sim / Render/FxParticles.cs
//
// 逐行移植自 public/js/render/fx/particles.js：屏幕空间粒子的发射、拖拽/重力/缩放/透明度曲线、池上限与画质档，
// 以及 burst（火花）、_mote（拖尾点）、_puff（壳体尾迹的余烬/烟）。不搬 PIXI 精灵容器。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>粒子发射选项（particle() 的 o，只读；默认值同 _o()）。</summary>
    public sealed class PartOpts
    {
        public bool add = true;
        public double tint = 0xffffff;
        public double vx, vy, g, drag;
        public double life = 0.5;
        public double s0 = 1, s1 = 1, sx = 1;
        public double a0 = 1, a1 = 0;
        public double spin, fadeIn, rot;
        public double anchorX = 0.5, ay = 0.5;
    }

    /// <summary>一个粒子（p）。</summary>
    public sealed class PartRec
    {
        public string tex;
        public bool add;
        /// <summary>精灵染色（对应 PIXI 的 sp.tint）。</summary>
        public double tint = 0xffffff;
        public double x, y, vx, vy, g, drag;
        public double life, max, s0, s1, sx, a0, a1, spin, fadeIn;
        /// <summary>精灵锚点（PIXI `anchor.set`）：(0.5, 0.5) 在中心，(1, …) 在右缘，`ay = 1` 在下缘。</summary>
        public double anchorX = 0.5, ay = 0.5;
        // 输出
        public double alpha, scaleX, scaleY, rotation;
    }

    public sealed class FxParticles
    {
        public static readonly double[] LOAD_PARTICLES = { 1, 0.75, 0.55, 0.4 };
        /// <summary>装饰性粒子只用到总上限的这个比例，剩下的留给命中与爆发。</summary>
        public const double SOFT_CAP = 0.75;

        public readonly List<PartRec> Parts = new List<PartRec>();
        public readonly List<PartRec> FreeAdd = new List<PartRec>();
        public readonly List<PartRec> FreeNorm = new List<PartRec>();

        public string Quality = "high";
        public int Load;
        public double TimeScale = 2;

        public static int MaxParticles(string quality, int load)
        {
            double baseN = FxLimits.MAX_PARTICLES.TryGetValue(quality ?? "high", out var v) ? v : FxLimits.MAX_PARTICLES["high"];
            return (int)Math.Floor(baseN * LOAD_PARTICLES[Math.Min(3, Math.Max(0, load))] + 0.5);
        }

        public int MaxParticlesNow => MaxParticles(Quality, Load);

        /// <summary>装饰性特效（拖尾/炮口/残影/碎屑/焦痕/微尘）是否开启。</summary>
        public bool Rich => Quality != "low" && Load < 2;

        /// <summary>还能再放一个装饰粒子吗。</summary>
        public bool Room => Parts.Count < MaxParticlesNow * SOFT_CAP;

        /// <summary>战斗时钟倍率（game s / real s），最低 0.25。</summary>
        public double Ts() => TimeScale > 0.25 ? TimeScale : 0.25;

        /// <summary>发射一个屏幕粒子；到上限回收最老的。返回记录。</summary>
        public PartRec Particle(string tex, double x, double y, PartOpts o = null)
        {
            o = o ?? new PartOpts();
            if (Parts.Count >= MaxParticlesNow) Parts.RemoveAt(0);
            var p = new PartRec { tex = tex, add = o.add, tint = o.tint };
            p.x = x; p.y = y;
            p.vx = o.vx; p.vy = o.vy; p.g = o.g; p.drag = o.drag;
            p.life = 0; p.max = o.life;
            p.s0 = o.s0; p.s1 = o.s1; p.sx = o.sx;
            p.a0 = o.a0; p.a1 = o.a1; p.spin = o.spin; p.fadeIn = o.fadeIn;
            p.anchorX = o.anchorX; p.ay = o.ay;
            p.rotation = o.rot;
            p.scaleX = p.s0 * p.sx; p.scaleY = p.s0;
            p.alpha = p.fadeIn > 0 ? 0 : p.a0;
            Parts.Add(p);
            return p;
        }

        /// <summary>推进粒子：寿命、阻力、重力、位移、缩放与透明度曲线；过期的移除。</summary>
        public void Update(double dt)
        {
            for (int i = Parts.Count - 1; i >= 0; i--)
            {
                var p = Parts[i];
                p.life += dt;
                if (p.life >= p.max) { Parts.RemoveAt(i); continue; }
                double k = p.life / p.max;
                if (p.drag != 0)
                {
                    double d = Math.Max(0, 1 - p.drag * dt);
                    p.vx *= d; p.vy *= d;
                }
                p.vy += p.g * dt;
                p.x += p.vx * dt; p.y += p.vy * dt;
                double s = p.s0 + (p.s1 - p.s0) * k;
                p.scaleX = s * p.sx; p.scaleY = s;
                if (p.spin != 0) p.rotation += p.spin * dt;
                double a = p.a0 + (p.a1 - p.a0) * k;
                if (p.fadeIn > 0 && p.life < p.fadeIn) a *= p.life / p.fadeIn;
                p.alpha = FxLimits.Clamp(a, 0, 1);
            }
        }

        /// <summary>`n` 个火花从屏幕点飞出（low 画质减半）。</summary>
        public void Burst(double x, double y, double s, int n, double tint, Func<double> rng,
            double speed = 2.2, double up = 0, double g = 0, double life = 0.35, double size = 0.45, string tex = "spark")
        {
            int q = Quality == "low" ? (int)Math.Ceiling(n / 2.0) : n;
            double gs = g * s;
            double sz = (s / 64) * size;
            for (int i = 0; i < q; i++)
            {
                double a = rng() * Math.PI * 2, v = s * speed * (0.4 + rng() * 0.8);
                var o = new PartOpts
                {
                    tint = tint, vx = Math.Cos(a) * v, vy = Math.Sin(a) * v * 0.7 - up * s,
                    drag = 3, g = gs,
                    life = life * (0.7 + rng() * 0.6), s0 = sz, s1 = (s / 64) * 0.05,
                    spin = (rng() - 0.5) * 8,
                };
                Particle(tex, x, y, o);
            }
        }

        /// <summary>球体后面的拖尾微尘（加色小点，微微飘）。</summary>
        public PartRec Mote(double x, double y, double s, double tint, double width, Func<double> rng)
        {
            double j = s * width * 0.25;
            var o = new PartOpts
            {
                tint = tint, life = 0.28, s0 = (s * width * 0.75) / 32, s1 = 0, a0 = 0.8,
                vx = (rng() - 0.5) * s * 0.25, vy = (rng() - 0.5) * s * 0.25,
            };
            return Particle("dot", x + (rng() - 0.5) * j, y + (rng() - 0.5) * j, o);
        }

        /// <summary>壳体尾迹：交替一个热余烬（加色）与一团灰烟（普通混合）。</summary>
        public PartRec Puff(double x, double y, double s, double tint, double? smoke, int n, Func<double> rng)
        {
            var o = new PartOpts();
            if (((n + (Parts.Count & 1)) & 1) != 0)
            {
                o.tint = tint; o.life = 0.24; o.s0 = (s * 0.16) / 32; o.s1 = 0; o.a0 = 0.9;
                return Particle("dot", x, y, o);
            }
            o.add = false; o.tint = smoke ?? 0x3a3430; o.life = 0.55;
            o.s0 = (s * 0.22) / 128; o.s1 = (s * 0.55) / 128; o.a0 = 0.45;
            o.vy = -s * 0.25; o.spin = (rng() - 0.5) * 2; o.rot = rng() * 6;
            return Particle("smoke", x, y, o);
        }
    }
}
