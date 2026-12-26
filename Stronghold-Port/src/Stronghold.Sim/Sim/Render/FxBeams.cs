// Stronghold.Sim / Render/FxBeams.cs
//
// 逐行移植自 public/js/render/fx/beams.js 的**几何与透明度部分**：连锁/连接光束（三层：柔光/本体/白芯，
// 中段按 seed 抖动）与炎佑喷火（地面燃烧圆盘 + 从龙胸口到目标胸口的三层锥形火舌）。
// 不搬 PIXI Graphics 与粒子。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一条光束（beams.js 的 bm）。</summary>
    public sealed class BeamRec
    {
        public FxView a, b;
        public double color, t, dur, jitter, seed;
        public bool chain;
    }

    /// <summary>一层描边：宽度、透明度、是否白芯、折线点（x0,y0,x1,y1,…）。</summary>
    public sealed class BeamPass
    {
        public double width, alpha, color;
        public bool white;
        public readonly List<double> pts = new List<double>();
        /// <summary>火舌按段绘制（每段单独宽度）：段列表，见 <see cref="Seg"/>。</summary>
        public readonly List<Seg> segs = new List<Seg>();
    }

    public struct Seg
    {
        public double x0, y0, x1, y1, width, alpha, color;
    }

    /// <summary>炎佑的喷火（beams.js 的 F）。</summary>
    public sealed class FlameRec
    {
        public int? src, tgt;
        public double x, y, z, r, col, t, end, seed;
        public double discX, discY, discSX, discSY, discA;
        public double edgeX, edgeY, edgeSX, edgeSY, edgeA;
        public double fade, flick;
        public double fire, smoke, jetEmit;
        public bool alive = true;
        /// <summary>火焰舌（三层，每层 6 段）。</summary>
        public readonly List<BeamPass> jet = new List<BeamPass>();
    }

    public sealed class FxBeams
    {
        /// <summary>火舌比 tick 的 dur 多烧一会儿（下一 game 秒的 tick 会在淡出前重新瞄准并延长）。</summary>
        public const double FLAME_TAIL = 0.2, FLAME_FADE = 0.15;
        public const int MAX_FLAMES = 8;
        public static readonly double[] FLAME_TINTS = { 0xffd27a, 0xffa94d, 0xff8a3d, 0xff5a2a };

        public readonly List<BeamRec> Beams = new List<BeamRec>();
        public readonly List<FlameRec> Flames = new List<FlameRec>();

        /// <summary>喷火的粒子通道（由宿主注入；null 时只算几何不喷粒子）。</summary>
        public FxParticles Parts;
        public Func<double> Rng = () => 0;
        public string Quality = "high";
        public bool Rich;

        /// <summary>一条从 a 到 b 的光束；chain 的 a 是上一跳的目标（从胸口射出）。</summary>
        public BeamRec AddBeam(FxView a, FxView b, double color, double dur = 0.22, double jitter = 1,
            bool chain = false, double seed = 0)
        {
            var bm = new BeamRec { a = a, b = b, color = color, t = 0, dur = dur, jitter = jitter, chain = chain, seed = seed };
            Beams.Add(bm);
            if (Beams.Count > 40) Beams.RemoveAt(0);
            return bm;
        }

        /// <summary>推进光束并产出一帧的描边（三层 × 7 段折线）；到寿命或端点消失的移除。</summary>
        public List<BeamPass> UpdateBeams(double dt, ProjCamera cam)
        {
            var outp = new List<BeamPass>();
            for (int i = 0; i < Beams.Count; i++)
            {
                var bm = Beams[i];
                bm.t += dt;
                if (bm.t >= bm.dur || bm.a == null || bm.b == null) { Beams.RemoveAt(i); i--; continue; }
                var p = FxCamera.BodyPt(cam, bm.a, bm.chain ? FxCamera.SHOT_HEIGHT["aim"] : FxCamera.SHOT_HEIGHT["launch"], new ProjPoint());
                var q = FxCamera.BodyPt(cam, bm.b, FxCamera.SHOT_HEIGHT["aim"], new ProjPoint());
                double px = p.x, py = p.y, s = p.s;
                double k = 1 - bm.t / bm.dur;
                const int segs = 7;
                for (int pass = 0; pass < 3; pass++)
                {
                    double wd = pass == 0 ? s * 0.16 : pass == 1 ? s * 0.065 : s * 0.026;
                    var bp = new BeamPass
                    {
                        width = Math.Max(1, wd),
                        white = pass == 2,
                        color = pass == 2 ? 0xffffff : bm.color,
                        alpha = (pass == 0 ? 0.22 : pass == 1 ? 0.6 : 0.95) * k,
                    };
                    bp.pts.Add(px); bp.pts.Add(py);
                    for (int seg = 1; seg < segs; seg++)
                    {
                        double f = (double)seg / segs;
                        double j = DetMath.Sin(bm.seed + seg * 12.9 + bm.t * 40) * s * 0.12 * bm.jitter;
                        bp.pts.Add(px + (q.x - px) * f + j);
                        bp.pts.Add(py + (q.y - py) * f - j * 0.5);
                    }
                    bp.pts.Add(q.x); bp.pts.Add(q.y);
                    outp.Add(bp);
                }
            }
            return outp;
        }

        /// <summary>
        /// fx 'yanyouFlame'：每个 game 秒的一跳把同一条龙（srcId）的火延长 dur + FLAME_TAIL；
        /// 目标活着时火跟着目标，燃烧圆盘跟着目标位置。
        /// </summary>
        public FlameRec Flame(int? srcId, int? tgtId, double x, double y, double r, double col, double dur,
            Func<double, double, double> groundZ, double seed = 0)
        {
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) return null;
            FlameRec F = srcId.HasValue ? Flames.Find(f => f.src == srcId) : null;
            if (F == null)
            {
                F = new FlameRec { src = srcId, t = 0, end = 0, seed = seed };
                Flames.Add(F);
                if (Flames.Count > MAX_FLAMES) Flames.RemoveAt(0);
            }
            F.tgt = tgtId;
            F.x = x; F.y = y; F.z = groundZ != null ? groundZ(x, y) : 0;
            F.r = r; F.col = col;
            F.end = Math.Max(F.end, F.t + dur + FLAME_TAIL);
            return F;
        }

        /// <summary>推进火舌：跟随目标、燃烧圆盘的大小与闪烁、三层锥形火舌的折线。</summary>
        public void UpdateFlames(double dt, ProjCamera cam, Func<int, FxView> viewOf,
            Func<double, double, double> groundZ)
        {
            if (Flames.Count == 0) return;
            for (int i = Flames.Count - 1; i >= 0; i--)
            {
                var F = Flames[i];
                F.t += dt;
                var sv = F.src.HasValue && viewOf != null ? viewOf(F.src.Value) : null;
                if (F.t >= F.end || (F.src != null && viewOf != null && (sv == null || sv.alive == false)))
                {
                    F.alive = false;
                    Flames.RemoveAt(i);
                    continue;
                }
                var tv = F.tgt.HasValue && viewOf != null ? viewOf(F.tgt.Value) : null;
                if (tv != null && tv.alive != false && !double.IsNaN(tv.x) && !double.IsInfinity(tv.x)
                    && !double.IsNaN(tv.y) && !double.IsInfinity(tv.y))
                {
                    F.x = tv.x; F.y = tv.y; F.z = tv.z;
                }
                double fade = Math.Min(1, Math.Min(F.t / 0.12, (F.end - F.t) / FLAME_FADE));
                double flick = 0.82 + 0.18 * DetMath.Sin(F.t * 23 + F.seed) * DetMath.Sin(F.t * 7.3);
                F.fade = fade; F.flick = flick;

                var p = cam.Project(F.x, F.y, F.z + 0.02, new ProjPoint());
                var q = cam.Project(F.x, F.y + F.r, F.z + 0.02, new ProjPoint());
                double cx = p.x, cy = p.y, s = p.s;
                double rx = s * F.r, ry = Math.Max(1, cy - q.y);
                F.discX = cx; F.discY = cy;
                F.discSX = (rx * 2) / 128; F.discSY = (ry * 2) / 128;
                F.discA = 0.5 * fade * flick;
                F.edgeX = cx; F.edgeY = cy;
                F.edgeSX = (rx * 2.05) / 128; F.edgeSY = (ry * 2.05) / 128;
                F.edgeA = 0.7 * fade * flick;

                bool low = Quality == "low";
                if (Parts != null)
                {
                    // 圆盘上冒出的火舌与火星
                    F.fire += dt * (low ? 14 : 34) * fade;
                    while (F.fire >= 1)
                    {
                        F.fire -= 1;
                        if (!Parts.Room) { F.fire = 0; break; }
                        double a = Rng() * Math.PI * 2, d = Math.Sqrt(Rng()) * 0.9;
                        double px = cx + Math.Cos(a) * rx * d, py = cy + Math.Sin(a) * ry * d;
                        bool ember = Rng() < 0.3;
                        var o = new PartOpts
                        {
                            tint = ember ? 0xffd27a : FLAME_TINTS[(int)(Rng() * FLAME_TINTS.Length)],
                            vx = (Rng() - 0.5) * s * 0.3,
                            vy = -s * (ember ? 1.6 : 0.9 + Rng() * 0.6),
                            drag = ember ? 0.5 : 1.5,
                            life = ember ? 0.7 : 0.35 + Rng() * 0.25,
                            s0 = (s / 128) * (ember ? 0.06 : 0.28 + Rng() * 0.12),
                            s1 = (s / 128) * (ember ? 0.02 : 0.08),
                            a0 = 0.9, a1 = 0, fadeIn = 0.05,
                        };
                        Parts.Particle(ember ? "dot" : "soft", px, py, o);
                    }
                    if (Rich)
                    {
                        F.smoke += dt * 5 * fade;
                        while (F.smoke >= 1)
                        {
                            F.smoke -= 1;
                            if (!Parts.Room) { F.smoke = 0; break; }
                            var o = new PartOpts
                            {
                                add = false, tint = 0x3a3430,
                                vx = (Rng() - 0.5) * s * 0.2, vy = -s * 0.5, drag = 1,
                                life = 0.9, s0 = (s / 128) * 0.35, s1 = (s / 128) * 0.8,
                                a0 = 0.32, a1 = 0, fadeIn = 0.15,
                            };
                            Parts.Particle("smoke", cx + (Rng() - 0.5) * rx, cy - s * 0.2, o);
                        }
                    }
                }

                F.jet.Clear();
                if (sv != null)
                {
                    var m = FxCamera.Chest(cam, sv, new ProjPoint());
                    double mx = m.x, my = m.y;
                    double tx, ty;
                    if (tv != null && tv.alive != false)
                    {
                        var q2 = FxCamera.Chest(cam, tv, new ProjPoint());
                        tx = q2.x; ty = q2.y;
                    }
                    else { tx = cx; ty = cy - s * 0.15; }
                    const int segs2 = 6;
                    for (int pass = 0; pass < 3; pass++)
                    {
                        double col = pass == 2 ? 0xfff2c0 : pass == 1 ? 0xffb347 : F.col;
                        double alpha = (pass == 0 ? 0.3 : pass == 1 ? 0.55 : 0.8) * fade * flick;
                        var bp = new BeamPass { color = col, alpha = alpha, white = pass == 2 };
                        double x0 = mx, y0 = my;
                        for (int seg2 = 1; seg2 <= segs2; seg2++)
                        {
                            double f = (double)seg2 / segs2;
                            double wd = s * (pass == 0 ? 0.1 + 0.22 * f : pass == 1 ? 0.05 + 0.1 * f : 0.02 + 0.03 * f);
                            double j = seg2 < segs2 ? DetMath.Sin(F.seed + seg2 * 3.1 + F.t * 30) * s * 0.05 * f : 0;
                            double x1 = mx + (tx - mx) * f + j, y1 = my + (ty - my) * f - j * 0.5;
                            bp.segs.Add(new Seg { x0 = x0, y0 = y0, x1 = x1, y1 = y1, width = Math.Max(1, wd), alpha = alpha, color = col });
                            x0 = x1; y0 = y1;
                        }
                        F.jet.Add(bp);
                    }
                    if (Parts != null)
                    {
                        // 火舌上流的火团
                        F.jetEmit += dt * (low ? 18 : 42) * fade;
                        const double T = 0.2;
                        while (F.jetEmit >= 1)
                        {
                            F.jetEmit -= 1;
                            if (!Parts.Room) { F.jetEmit = 0; break; }
                            double a = Rng() * Math.PI * 2, d = Rng() * 0.5;
                            double gx = tx + Math.Cos(a) * rx * d, gy = ty + Math.Sin(a) * ry * d;
                            var o = new PartOpts
                            {
                                tint = FLAME_TINTS[(int)(Rng() * FLAME_TINTS.Length)],
                                vx = (gx - mx) / T, vy = (gy - my) / T,
                                life = T * (0.9 + Rng() * 0.3),
                                s0 = (s / 128) * 0.1, s1 = (s / 128) * (0.38 + Rng() * 0.2),
                                a0 = 0.85, a1 = 0.15,
                            };
                            Parts.Particle("soft", mx, my, o);
                        }
                    }
                }
            }
        }
    }
}
