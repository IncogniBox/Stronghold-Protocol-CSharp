// Stronghold.Sim / Render/FxSim.cs
//
// 逐行移植自 public/js/render/fx/simfx.js：sim fx 事件（b.ev ['fx', kind, x, y, extra]）→ 表现。
// 只做**摆放与参数**：锚点吸附（_where / _point）、fxSpec 原型分派，然后把调用转给已移植的
// FxParticles / FxZones / FxRings / FxBeams / FxLocks / FxProjectiles / FxNumbers / FxPops。
// 官方 prefab 层（_qiOfficial / _officialFx，Unity 的 ofx）不在纯逻辑内，这里返回 false 不画。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>sim fx 的上下文（原实现 this.ctx 里用到的部分）。</summary>
    public sealed class FxSimCtx
    {
        public ProjCamera Cam;
        public Func<int, FxView> ViewOf;
        public Func<int, int, double> HeightAt;
        public string Quality = "high";
        public int Load;
        public double TimeScale = 2;
        public bool DamageNumbers = true;
        public bool OfficialDamageNumbers;
        /// <summary>场地矩形（r0, r1, c0, c1），火墙用；null = 无限制。</summary>
        public Rect FieldRect;
        /// <summary>屏幕尺寸（飘雪 / 全屏效果）。</summary>
        public Func<(double width, double height)> ScreenSize = () => (1920, 1080);
        /// <summary>单位的子职业 id（numbers.js 的 SPLASH_SUBS 溅射环）；null = 不判定。</summary>
        public Func<FxView, string> SubProfOf;
        /// <summary>Math.random 的替代（固定序列用于对拍）。</summary>
        public Func<double> Rng = () => 0;
    }

    public sealed class FxSim
    {
        /// <summary>fx 锚在单位上时，事件坐标与该单位位置的容差（格）。</summary>
        public const double ANCHOR_SNAP = 0.75;

        public readonly FxParticles Particles = new FxParticles();
        public readonly FxZones Zones = new FxZones();
        public readonly FxRings Rings = new FxRings();
        public readonly FxBeams Beams = new FxBeams();
        public readonly FxLocks Locks = new FxLocks();
        public readonly FxNumbers Numbers = new FxNumbers();
        public readonly FxPops Pops = new FxPops();
        public readonly List<FxProj> Projs = new List<FxProj>();
        /// <summary>枪口闪光次数（projectiles.js `_muzzle`；冒烟断言用）。</summary>
        public int MuzzleFx;

        public FxSimCtx Ctx;
        public double Time;
        /// <summary>与 JS 一样的共享投影暂存（同一个对象被反复写；blink 的 p 会被 streak 覆盖就是靠它）。</summary>
        readonly ProjPoint _p = new ProjPoint(), _q = new ProjPoint(), _g = new ProjPoint();
        /// <summary>屏幕清洗（flashScreen）：剩余时间 / 总时长 / 强度。</summary>
        public double TintT, TintDur = 1, TintA;
        /// <summary>屏幕清洗 / 暗角这一帧的实际透明度（system.js 的 update）。</summary>
        public double TintAlpha, VigAlpha;
        /// <summary>屏幕清洗的颜色（zones.js 的 flashScreen 写 tintSprite.tint）。</summary>
        public double TintColor = 0xffffff;
        /// <summary>红色暗角（leak）。</summary>
        public double VigT;
        /// <summary>最近一帧光束描边（对拍 / 渲染用）。</summary>
        public List<BeamPass> BeamDraw = new List<BeamPass>();
        /// <summary>最近一帧投射物的可见参数（渲染用，按 Projs 顺序）。</summary>
        public readonly List<ProjVis> ProjVisList = new List<ProjVis>();
        /// <summary>numbers.js 的 _slashAt：最近一次近战（atk 'none'）的攻击者 id，下一次伤害画月牙。</summary>
        public int? SlashAt;
        /// <summary>溅射环的节流（numbers.js 的 _lastRing）。</summary>
        double _lastSplashRing = double.NegativeInfinity;

        public FxSim(FxSimCtx ctx) { Ctx = ctx; }

        // ---- 基础工具 ------------------------------------------------------------------------------------------

        static double Num(Dictionary<string, object> d, string k, double fallback)
        {
            if (d == null || !d.TryGetValue(k, out var v)) return fallback;
            if (v is double x) return double.IsNaN(x) || double.IsInfinity(x) ? fallback : x;
            if (v is int i) return i;
            if (v is string s && s.Trim() != "")
                return double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : fallback;
            return fallback;
        }

        static double? NumOpt(Dictionary<string, object> d, string k)
        {
            if (d == null || !d.TryGetValue(k, out var v) || v == null) return null;
            if (v is double x) return double.IsNaN(x) || double.IsInfinity(x) ? (double?)null : x;
            if (v is int i) return i;
            if (v is string s && s.Trim() != "")
                return double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : (double?)null;
            return null;
        }

        static int? IntOpt(Dictionary<string, object> d, string k)
        {
            var v = NumOpt(d, k);
            return v.HasValue ? (int)v.Value : (int?)null;
        }

        static bool Truthy(Dictionary<string, object> d, string k)
        {
            if (d == null || !d.TryGetValue(k, out var v)) return false;
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double x) return x != 0 && !double.IsNaN(x);
            if (v is int i) return i != 0;
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>取第一个非 null 的数值键（原实现的 `a ?? b` 链）。</summary>
        static double NumFirst(Dictionary<string, object> d, string[] keys, double fallback)
        {
            foreach (var k in keys)
            {
                var v = NumOpt(d, k);
                if (v.HasValue) return v.Value;
            }
            return fallback;
        }

        public FxView ViewOf(int? id)
        {
            if (!id.HasValue || Ctx.ViewOf == null) return null;
            var v = Ctx.ViewOf(id.Value);
            return v != null && !v.destroyed ? v : null;
        }

        double GroundZ(double x, double y)
            => Ctx.HeightAt != null ? Ctx.HeightAt((int)Math.Floor(y + 0.5), (int)Math.Floor(x + 0.5)) : 0;

        /// <summary>sim 坐标 (x, y) 的地面点。</summary>
        public FxPoint Point(double x, double y)
            => new FxPoint
            {
                x = x, y = y,
                z = double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y) ? 0 : GroundZ(x, y),
                v = null,
            };

        /// <summary>fx 发生在哪：锚点单位在事件点附近（或事件没有坐标）就跟着单位，否则在 (x, y) 地面。</summary>
        public FxPoint Where(double x, double y, Dictionary<string, object> ex)
        {
            var v = ViewOf(IntOpt(ex, "id"));
            if (v != null && !double.IsNaN(v.x) && !double.IsInfinity(v.x) && !double.IsNaN(v.y) && !double.IsInfinity(v.y))
            {
                bool here = double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)
                    || FxMath.Hypot(v.x - x, v.y - y) <= ANCHOR_SNAP;
                if (here) return new FxPoint { x = v.x, y = v.y, z = v.z + v.hover, v = v };
            }
            return Point(x, y);
        }

        void SyncParticleSettings()
        {
            Particles.Quality = Ctx.Quality;
            Particles.Load = Ctx.Load;
            Particles.TimeScale = Ctx.TimeScale;
            Beams.Parts = Particles;
            Beams.Rng = Ctx.Rng;
            Beams.Quality = Ctx.Quality;
            Beams.Rich = Particles.Rich;
        }

        double Ts => Ctx.TimeScale > 0.25 ? Ctx.TimeScale : 0.25;

        // ---- 通用表现助手（zones.js 的粒子组合） ---------------------------------------------------------------

        /// <summary>部署（fx/arrivals.js `deploy`）：光柱 + 地面环 + 6 颗小点。</summary>
        public void Deploy(FxView view)
        {
            if (view == null) return;
            double z = view.z == 0 || double.IsNaN(view.z) ? 0 : view.z;
            var p = Ctx.Cam.Project(view.x, view.y, z, new ProjPoint());
            double s = p.s;
            double col = view.isEnemy ? 0xff6a5a : 0x9ff0dc;
            Particles.Particle("pillar", p.x, p.y, new PartOpts
            {
                tint = col, life = 0.45, s0 = s / 64 * 0.7, s1 = s / 64 * 0.2, a0 = 0.9, a1 = 0, sx = 1,
                ay = 1,
            });
            Rings.Ring(view.x, view.y, z, 0.1, 0.8, col, 0.45);
            Particles.Burst(p.x, p.y, s, 6, col, Ctx.Rng, speed: 1.6, up: 0.4, life: 0.4, tex: "dot");
        }

        /// <summary>
        /// 技能起手 / 结束（fx/rings.js `skill`）：开启时脚下两道金色光柱（白芯）、胸口 flare + glow、
        /// shock / hex 两圈地面环、10（low 画质 4）颗金色光点，再建立常驻光环；关闭只关光环（弹药技能没有常驻光环）。
        /// </summary>
        public void Skill(FxView view, bool on, bool ammoSkill = false)
        {
            if (view == null) return;
            if (!on) { Rings.Aura(view, false, ammoSkill); return; }
            double z = (view.z == 0 || double.IsNaN(view.z) ? 0 : view.z)
                + (view.hover == 0 || double.IsNaN(view.hover) ? 0 : view.hover);
            var g = Ctx.Cam.Project(view.x, view.y, z, new ProjPoint());
            double gx = g.x, gy = g.y, s = g.s;
            var c = FxCamera.Chest(Ctx.Cam, view, new ProjPoint());
            Particles.Particle("pillar", gx, gy, new PartOpts
            {
                tint = FxLimits.SKILL_GOLD, life = 0.7, s0 = s / 64 * 1.05, s1 = s / 64 * 1.3,
                a0 = 0.95, a1 = 0, sx = 0.8, ay = 1,
            });
            Particles.Particle("pillar", gx, gy, new PartOpts
            {
                tint = 0xffffff, life = 0.38, s0 = s / 64 * 0.9, s1 = s / 64 * 1.15,
                a0 = 0.9, a1 = 0, sx = 0.28, ay = 1,
            });
            Particles.Particle("flare", c.x, c.y, new PartOpts
            {
                tint = 0xfff0b0, life = 0.3, s0 = s / 128 * 1.9, s1 = s / 128 * 0.6, a0 = 1, a1 = 0,
                rot = Ctx.Rng(),
            });
            Particles.Particle("glow", c.x, c.y, new PartOpts
            {
                tint = FxLimits.SKILL_GOLD, life = 0.36, s0 = s / 128 * 1.2, s1 = s / 128 * 2.4, a0 = 0.9, a1 = 0,
            });
            Rings.Ring(view.x, view.y, z, 0.15, 1.7, 0xffe7a0, 0.45, "shock");
            Rings.Ring(view.x, view.y, z, 0.3, 1.25, FxLimits.SKILL_GOLD, 0.6, "hex");
            Particles.Burst(c.x, c.y, s, Particles.Rich ? 10 : 4, 0xffe28a, Ctx.Rng,
                speed: 1.4, up: 1.6, life: 0.7, tex: "dot", size: 0.34);
            Rings.Aura(view, true, ammoSkill);
        }

        /// <summary>通用死亡粒子（fx/arrivals.js `death`）：12 颗点 / 碎片（low 画质 5 颗）+ 一团黑烟。</summary>
        public void Death(FxView view)
        {
            if (view == null) return;
            var p = FxCamera.Chest(Ctx.Cam, view, new ProjPoint());
            double s = p.s;
            double col = view.isEnemy ? 0xff7a52 : 0xbfeee2;
            int n = Ctx.Quality == "low" ? 5 : 12;
            for (int i = 0; i < n; i++)
            {
                Particles.Particle(i % 3 != 0 ? "dot" : "shard",
                    p.x + (Ctx.Rng() - 0.5) * s * 0.5, p.y + (Ctx.Rng() - 0.3) * s * 0.6,
                    new PartOpts
                    {
                        tint = col,
                        vx = (Ctx.Rng() - 0.5) * s * 0.6,
                        vy = -s * (0.4 + Ctx.Rng() * 0.8),
                        drag = 1.5,
                        life = 0.7 + Ctx.Rng() * 0.5,
                        s0 = s / 32 * 0.12, s1 = 0, a0 = 0.9, a1 = 0,
                        spin = (Ctx.Rng() - 0.5) * 6,
                    });
            }
            Particles.Particle("smoke", p.x, p.y, new PartOpts
            {
                add = false, tint = 0x1a1a1a, life = 0.8, s0 = s / 128 * 0.6, s1 = s / 128 * 1.4, a0 = 0.5, a1 = 0,
            });
        }

        /// <summary>本局晋升次数（fx/arrivals.js `this.promotions`，冒烟 / 对拍用）。</summary>
        public int Promotions;

        /// <summary>
        /// 精锐晋升（fx/arrivals.js `promote`）：从被吞掉的副本各拉一道金色 streak 到精锐脚下，再放
        /// 金色光柱 + 白芯、shock / hex 两圈地面环与胸口金点（12 颗，低画质 5 颗）。
        /// </summary>
        public void Promote(FxView view, List<(double x, double y, double z)> from)
        {
            if (view == null) return;
            Promotions++;
            double z = view.z == 0 || double.IsNaN(view.z) ? 0 : view.z;
            var g = Ctx.Cam.Project(view.x, view.y, z, new ProjPoint());
            double gx = g.x, gy = g.y, s = g.s;
            if (from != null)
                foreach (var f in from)
                {
                    if (double.IsNaN(f.x) || double.IsInfinity(f.x) || double.IsNaN(f.y) || double.IsInfinity(f.y)) continue;
                    double fz = double.IsNaN(f.z) || double.IsInfinity(f.z) ? 0 : f.z;
                    Streak(f.x, f.y, view.x, view.y, Math.Max(z, fz) + 0.3, FxLimits.SKILL_GOLD, 0.45);
                }
            Particles.Particle("pillar", gx, gy, new PartOpts
            {
                tint = FxLimits.SKILL_GOLD, life = 0.8, s0 = s / 64 * 1.1, s1 = s / 64 * 1.4, a0 = 0.95, a1 = 0, sx = 0.85,
                ay = 1,
            });
            Particles.Particle("pillar", gx, gy, new PartOpts
            {
                tint = 0xffffff, life = 0.42, s0 = s / 64 * 0.9, s1 = s / 64 * 1.2, a0 = 0.9, a1 = 0, sx = 0.3,
                ay = 1,
            });
            Rings.Ring(view.x, view.y, z, 0.15, 1.6, 0xffe7a0, 0.5, "shock");
            Rings.Ring(view.x, view.y, z, 0.3, 1.2, FxLimits.SKILL_GOLD, 0.7, "hex");
            var c = FxCamera.Chest(Ctx.Cam, view, new ProjPoint());
            Particles.Burst(c.x, c.y, s, Particles.Rich ? 12 : 5, 0xffe28a, Ctx.Rng,
                speed: 1.5, up: 1.8, life: 0.8, size: 0.36, tex: "dot");
        }

        /// <summary>装置碎裂（fx/arrivals.js `crateBreak`）：10 片碎屑（low 画质 4 片）+ 一团烟。</summary>
        public void CrateBreak(double x, double y, double z = 0, double? tint = null)        {
            var p = Ctx.Cam.Project(x, y, z + 0.35, new ProjPoint());
            double s = p.s;
            int n = Ctx.Quality == "low" ? 4 : 10;
            for (int i = 0; i < n; i++)
            {
                Particles.Particle("shard", p.x, p.y, new PartOpts
                {
                    add = false,
                    tint = tint ?? (i % 2 != 0 ? 0xc89a5a : 0x9a6d38),
                    vx = (Ctx.Rng() - 0.5) * s * 2.2,
                    vy = -s * (0.6 + Ctx.Rng()),
                    g = s * 4,
                    life = 0.6,
                    s0 = s / 32 * 0.25,
                    s1 = s / 32 * 0.15,
                    a0 = 1, a1 = 0.2,
                    spin = (Ctx.Rng() - 0.5) * 14,
                });
            }
            Particles.Particle("smoke", p.x, p.y, new PartOpts
            {
                add = false, tint = 0x8a7a60, life = 0.7, s0 = s / 128 * 0.6, s1 = s / 128 * 1.5, a0 = 0.45, a1 = 0,
            });
        }

        public void Smoke(double x, double y, double size, double tint, double alpha = 0.45)
            => Particles.Particle("smoke", x, y, new PartOpts
            {
                add = false, tint = tint, life = 0.8, s0 = size / 128 * 0.9, s1 = size / 128 * 2, a0 = alpha, a1 = 0,
            });

        /// <summary>两点之间的运动拖影（冲刺/拉拽/闪现）。</summary>
        public void Streak(double x0, double y0, double x1, double y1, double z, double tint, double life = 0.3)
        {
            var a = Ctx.Cam.Project(x0, y0, z, _p);
            var b = Ctx.Cam.Project(x1, y1, z, _q);
            double len = FxMath.Hypot(b.x - a.x, b.y - a.y);
            if (len < 2) return;
            double th = Math.Max(0.05, (b.s * 0.3) / 32);
            Particles.Particle("streak", b.x, b.y, new PartOpts
            {
                tint = tint, life = life, s0 = th, s1 = th * 0.5, sx = len / 128 / th, a0 = 0.8, a1 = 0,
                rot = DetMath.Atan2(b.y - a.y, b.x - a.x), anchorX = 1,
            });
        }

        /// <summary>从天而降的一击（闪电 / 技能落点 / 光柱）。</summary>
        public void Strike(double x, double y, double z, double tint, bool wide = false)
        {
            var g = Ctx.Cam.Project(x, y, z, new ProjPoint());
            Particles.Particle("pillar", g.x, g.y, new PartOpts
            {
                tint = tint, life = 0.4, s0 = g.s / 64 * (wide ? 1.2 : 0.7), s1 = g.s / 64 * (wide ? 0.9 : 0.2),
                a0 = 1, a1 = 0, sx = wide ? 1 : 0.5, ay = 1,
            });
            Particles.Particle("glow", g.x, g.y - g.s * 0.2, new PartOpts
            {
                tint = tint, life = 0.3, s0 = g.s / 128 * 0.8, s1 = g.s / 128 * 1.6, a0 = 0.9, a1 = 0,
            });
            Rings.Ring(x, y, z, 0.1, wide ? 1.2 : 0.7, tint, 0.35);
            Particles.Burst(g.x, g.y - g.s * 0.2, g.s, 6, tint, Ctx.Rng, speed: 2.4, life: 0.35);
        }

        /// <summary>一次落地爆炸（火焰球 / 白光 / 冲击波 / 色环 / 火花与烟；heavy 加碎屑与焦痕）。</summary>
        public void Explosion(double x, double y, double z, double r, double col,
            double? smokeTint = null, bool heavy = false, bool small = false)
        {
            var g = Ctx.Cam.Project(x, y, z + 0.3, new ProjPoint());
            double gx = g.x, gy = g.y, s = g.s;
            double R = Math.Max(0.4, r);
            Particles.Particle("glow", gx, gy, new PartOpts
            {
                tint = col, life = heavy ? 0.5 : small ? 0.3 : 0.4,
                s0 = (s / 128) * (0.7 + R * 0.7), s1 = (s / 128) * (1.2 + R * 1.2), a0 = 1, a1 = 0,
            });
            Particles.Particle("flare", gx, gy, new PartOpts
            {
                tint = 0xfff4e0, life = heavy ? 0.28 : 0.18,
                s0 = (s / 128) * (0.9 + R * 0.7), s1 = (s / 128) * (0.3 + R * 0.2), a0 = 1, a1 = 0,
                rot = Ctx.Rng() * 3,
            });
            Rings.Ring(x, y, z, 0.1, R * 1.1, 0xfff0d8, heavy ? 0.42 : 0.3, "shock");
            if (!small) Rings.Ring(x, y, z, 0.15, R, col, heavy ? 0.6 : 0.45);
            Particles.Burst(gx, gy, s, (int)Math.Floor((small ? 4 : 6) + R * (heavy ? 6 : 3) + 0.5), col, Ctx.Rng,
                speed: 1.8 + R, life: heavy ? 0.6 : 0.45, up: 0.5);
            Smoke(gx, gy - s * 0.15, s * (0.35 + R * 0.35), smokeTint ?? 0x2a2522, heavy ? 0.5 : 0.35);
            if (Particles.Rich && heavy)
            {
                for (int i = 0; i < 8; i++)
                {
                    double a = -Math.PI * (0.15 + Ctx.Rng() * 0.7), v = s * (1.6 + Ctx.Rng() * 1.8);
                    bool hot = i % 2 == 0;
                    Particles.Particle(hot ? "dot" : "shard", gx, gy, new PartOpts
                    {
                        add = hot, tint = hot ? col : 0x2e2620,
                        vx = Math.Cos(a) * v, vy = Math.Sin(a) * v, g = s * 5,
                        life = 0.55 + Ctx.Rng() * 0.25,
                        s0 = (s / 32) * (hot ? 0.16 : 0.2), s1 = (s / 32) * (hot ? 0.04 : 0.14),
                        a0 = 1, a1 = hot ? 0 : 0.4, spin = (Ctx.Rng() - 0.5) * 14,
                    });
                }
                var c = Ctx.Cam.Project(x, y, z + 0.01, new ProjPoint());
                var q = Ctx.Cam.Project(x, y + 1, z + 0.01, new ProjPoint());
                double flat = FxLimits.Clamp((c.y - q.y) / Math.Max(1, c.s), 0.25, 1);
                Particles.Particle("soft", c.x, c.y, new PartOpts
                {
                    add = false, tint = 0x000000, life = 1.6,
                    s0 = (c.s / 128) * R * 1.5 * flat, s1 = (c.s / 128) * R * 1.6 * flat,
                    sx = 1 / flat, a0 = 0.4, a1 = 0,
                });
            }
        }

        /// <summary>一次治疗（绿光 + 上升的十字）；`spark=false` 时官方特效已经画了这一下，只留数字。</summary>
        public void Heal(FxView view, double amount, bool spark = true)
        {
            if (view == null) return;
            var p = FxCamera.Chest(Ctx.Cam, view, new ProjPoint());
            double s = p.s;
            if (spark)
            {
                Particles.Particle("glow", p.x, p.y, new PartOpts
                {
                    tint = 0x62f08a, life = 0.3, s0 = (s / 128) * 0.5, s1 = (s / 128) * 0.9, a0 = 0.55, a1 = 0,
                });
                int n = Ctx.Quality == "low" ? 1 : 3;
                for (int i = 0; i < n; i++)
                    Particles.Particle("plus", p.x + (Ctx.Rng() - 0.5) * s * 0.5, p.y + (Ctx.Rng() - 0.2) * s * 0.3, new PartOpts
                    {
                        tint = 0x7dffa8, vy = -s * 0.9, life = 0.7, s0 = s / 64 * 0.32, s1 = s / 64 * 0.2,
                        a0 = 0.95, a1 = 0, fadeIn = 0.08,
                    });
            }
            if (Ctx.DamageNumbers && !Ctx.OfficialDamageNumbers)
                Numbers.Number(view, amount, "heal", false, Ctx.Cam);
        }

        /// <summary>
        /// b.ev 'dmg' 的表现（numbers.js 的 damage）：命中色的 glow + 火花；近战（刚发生的 atk 'none'）补一道月牙；
        /// 溅射子职业补地面环；数字按设置走普通 / 官方式。
        /// </summary>
        public void Damage(FxView view, double amount, string type, FxView src, string mark, bool spark = true)
        {
            if (view == null) return;
            SyncParticleSettings();
            string style = Style.DmgStyleKey(type);
            var p = FxCamera.Chest(Ctx.Cam, view, _p);
            double px = p.x, py = p.y, s = p.s;
            double tint = Style.HIT_TINT.TryGetValue(style, out var tv) ? tv : 0xffffff;
            bool big = view.maxHp > 0 && amount >= view.maxHp * 0.18;
            bool melee = src != null && SlashAt.HasValue && SlashAt.Value == src.id;
            if (melee) SlashAt = null;
            if (spark)
            {
                Particles.Particle("glow", px, py, new PartOpts
                {
                    tint = tint, life = 0.18, s0 = (s / 128) * (big ? 1.0 : 0.6), s1 = (s / 128) * (big ? 1.5 : 0.9),
                    a0 = 0.9, a1 = 0,
                });
                if (melee) MeleeSlash(view, src, px, py, s, style, big);
                Particles.Burst(px, py, s, big ? 8 : melee ? 6 : 4, tint, Ctx.Rng,
                    speed: melee ? 2.8 : 2.4, size: big ? 0.6 : 0.46);
            }
            if (src != null && Ctx.SubProfOf != null && FxNumbers.SPLASH_SUBS.Contains(Ctx.SubProfOf(src) ?? ""))
            {
                if (Time - _lastSplashRing > 0.08)
                {
                    _lastSplashRing = Time;
                    Rings.Ring(view.x, view.y, view.z, 0.1, 1.1, tint, 0.3);
                }
            }
            if (!Ctx.DamageNumbers) return;
            if (Ctx.OfficialDamageNumbers)
            {
                if (mark == "r") Numbers.OfficialNumber(view, amount, "crit", Ctx.Cam, Ctx.Rng(), Ctx.Rng());
                return;
            }
            Numbers.Number(view, amount, style, big, Ctx.Cam);
        }

        /// <summary>近战月牙（numbers.js 的 _slash）：沿攻击者 → 受击者的方向扫过，物理伤害用暖白色。</summary>
        void MeleeSlash(FxView view, FxView src, double px, double py, double s, string style, bool big)
        {
            var q = FxCamera.Chest(Ctx.Cam, src, _q);
            double dx = px - q.x, dy = py - q.y;
            double ang = Math.Abs(dx) + Math.Abs(dy) > 1 ? DetMath.Atan2(dy, dx) : (src.x > view.x ? Math.PI : 0);
            double rot = ang + Math.PI / 2 + (Ctx.Rng() - 0.5) * 0.9;
            double flip = Ctx.Rng() < 0.5 ? -1 : 1;
            double k = big ? 1.25 : 1;
            double tint = style == "phys" ? 0xffe2b0 : (Style.HIT_TINT.TryGetValue(style, out var v) ? v : 0xffffff);
            var a = Particles.Particle("slash", px, py, new PartOpts
            {
                tint = tint, life = 0.2, s0 = (s / 128) * 1.05 * k, s1 = (s / 128) * 1.3 * k, a0 = 1, a1 = 0, rot = rot,
            });
            a.sx = flip;   // 原实现创建后再改 sx（首帧不镜像）
            var b = Particles.Particle("slash", px, py, new PartOpts
            {
                tint = 0xffffff, life = 0.12, s0 = (s / 128) * 0.8 * k, s1 = (s / 128) * 1.0 * k, a0 = 0.85, a1 = 0, rot = rot,
            });
            b.sx = flip;
        }

        // ---- sim fx 主体 ---------------------------------------------------------------------------------------

        /// <summary>b.ev 'fx'：每个 kind 都有对应的表现（FX_KINDS 原型），'none' 不画。</summary>
        public void SimFx(string kind, double x, double y, Dictionary<string, object> extra)
        {
            var ex = extra ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var spec = FxKinds.FxSpec(kind, ex);
            string a = spec.TryGetValue("a", out var av) ? av as string : null;
            if (a == "none") return;
            bool isPt = spec.TryGetValue("pt", out var ptv) && ptv is bool ptb && ptb;
            var at = isPt ? Point(x, y) : Where(x, y, ex);
            if (double.IsNaN(at.x) || double.IsInfinity(at.x) || double.IsNaN(at.y) || double.IsInfinity(at.y)) return;

            // 蕾缪安 S2：瞄准的 'crit'（同一射击者 → 同一目标）结束那枚锁
            if (kind == "crit" && ex.ContainsKey("src") && ex.ContainsKey("id"))
            {
                int? src = IntOpt(ex, "src"), id = IntOpt(ex, "id");
                foreach (var L in Locks.Locks)
                    if (L.src == src && L.id == id) FxLocks.ReleaseLock(L);
            }

            double col = spec.TryGetValue("c", out var cv) && cv is double cd ? cd : 0xfff2d0;
            double r = FxLimits.Clamp(NumFirst(ex, new[] { "r", "radius" },
                spec.TryGetValue("r", out var rv) && rv is double rd ? rd : 1), 0.3, 30);
            double ts = Ctx.TimeScale > 0.25 ? Ctx.TimeScale : 2;
            double dur = NumFirst(ex, new[] { "dur", "duration" },
                spec.TryGetValue("dur", out var dv) && dv is double dd ? dd : 0) / ts;
            var cam = Ctx.Cam;
            var p = ChestPoint(at);
            double s = p.s;
            SyncParticleSettings();

            switch (a)
            {
                case "blast":
                {
                    if (r >= 12) { FlashScreen(col, 0.5); break; }
                    if (kind == "bombard")
                    {
                        int? shooter = IntOpt(ex, "id") ?? IntOpt(ex, "src");
                        Locks.TouchLocks(shooter);
                        Landed(shooter, at.x, at.y, r);
                    }
                    var tiles = Truthy(ex, "tiles") ? FxKinds.TilesAround(at.x, at.y, r, ex["tiles"]) : null;
                    Explosion(at.x, at.y, at.z, r, col,
                        spec.TryGetValue("smoke", out var sm) && sm is double smd ? smd : (double?)null,
                        spec.TryGetValue("heavy", out var hv) && hv is bool hb && hb);
                    if (tiles != null)
                        Zones.TileFlash(tiles.ConvertAll(t => (t.r, t.c)), col, 0.45);
                    break;
                }
                case "shell":
                {
                    double flight = NumFirst(ex, new[] { "t", "flight", "dur", "duration" }, 1) / ts;
                    int? shooter = IntOpt(ex, "id") ?? IntOpt(ex, "src");
                    Locks.TouchLocks(shooter);
                    var shellSrc = ViewOf(shooter);
                    Projs.Add(FxProjectiles.Mortar(shellSrc, at.x, at.y, r, flight, cam,
                        (gx, gy) => GroundZ(gx, gy)));
                    if (shellSrc != null && Particles.Rich)
                    {
                        // 炮弹朝天上窜出去：枪口闪光 + 一道升空的拖影（projectiles.js mortar）
                        var mp = FxCamera.BodyPt(cam, shellSrc, FxCamera.SHOT_HEIGHT["launch"], _g);
                        double ms = mp.s;
                        MuzzleFx++;
                        Particles.Particle("muzzle", mp.x, mp.y, new PartOpts
                        {
                            tint = 0xffc27a, life = 0.1, s0 = (ms / 64) * 0.6, s1 = (ms / 64) * 0.8,
                            a0 = 1, a1 = 0, rot = -Math.PI / 2, anchorX = 0.19,
                        });
                        Particles.Particle("glow", mp.x, mp.y, new PartOpts
                        {
                            tint = 0xffb35c, life = 0.14, s0 = (ms / 128) * 0.5, s1 = (ms / 128) * 0.9, a0 = 0.9, a1 = 0,
                        });
                        Particles.Particle("tracer", mp.x, mp.y, new PartOpts
                        {
                            tint = 0xffe0b0, life = 0.16, vy = -ms * 16, s0 = (ms * 0.3) / 16, s1 = (ms * 0.24) / 16,
                            sx = (1.3 * 16) / (0.3 * 128), a0 = 1, a1 = 0.2, rot = -Math.PI / 2, anchorX = 1,
                        });
                    }
                    break;
                }
                case "zone":
                    Zones.Zone(at.x, at.y, at.z, r, col, Math.Max(0.6, dur != 0 ? dur : 1.5),
                        warn: false, key: ex.ContainsKey("key") && ex["key"] != null ? Convert.ToString(ex["key"], System.Globalization.CultureInfo.InvariantCulture) : null);
                    break;
                case "wall":
                {
                    var owner = ViewOf(IntOpt(ex, "id"));
                    string axis = (ex.TryGetValue("axis", out var ax) ? ax as string : null) == "row" ? "row" : "col";
                    var tiles = FxKinds.WallTiles(x, y, axis, Ctx.FieldRect);
                    FxZones.WallRef wall = null;
                    if (owner != null)
                        wall = new FxZones.WallRef
                        {
                            ownerDestroyed = owner.destroyed, ownerAlive = owner.alive != false,
                            ownerHasSkill = (owner.flags & FxLocks.UF_SKILL) != 0,
                            axis = ex.TryGetValue("axis", out var ax2) ? ax2 as string : null,
                            dir = ex.TryGetValue("dir", out var dr) ? dr as string : null,
                        };
                    Zones.TileFlash(tiles.ConvertAll(t => (t.r, t.c)), col, Math.Max(0.6, dur != 0 ? dur : 1.5), wall: wall);
                    break;
                }
                case "telegraph":
                {
                    double d = Math.Max(0.4, dur != 0 ? dur : 1);
                    if (r >= 12) { FlashScreen(col, 0.45, d); break; }
                    if (Truthy(ex, "tiles"))
                    {
                        var tiles = FxKinds.TilesAround(at.x, at.y, r, ex["tiles"]);
                        Zones.TileFlash(tiles.ConvertAll(t => (t.r, t.c)), col, d, warn: true);
                    }
                    else Zones.Zone(at.x, at.y, at.z, r, col, d, warn: true);
                    break;
                }
                case "domain":
                    Zones.DomainField(ex.ContainsKey("key") && ex["key"] != null
                        ? Convert.ToString(ex["key"], System.Globalization.CultureInfo.InvariantCulture) : null,
                        ex.TryGetValue("tiles", out var dtiles) ? dtiles : null, col, Math.Max(0.3, dur != 0 ? dur : 0.75));
                    break;
                case "chill":
                {
                    var size = Ctx.ScreenSize();
                    if (!ex.ContainsKey("id") || ex["id"] == null)
                    {
                        FlashScreen(col, 0.45, 1);
                        Snowfall(col, true, size.width, size.height);
                    }
                    else
                    {
                        FlashScreen(col, 0.35, 0.8);
                        Snowfall(col, false, size.width, size.height);
                    }
                    break;
                }
                case "heal":
                    Heal(at.v ?? new FxView { x = at.x, y = at.y, z = at.z }, 0);
                    break;
                case "healAoe":
                {
                    Rings.Ring(at.x, at.y, at.z, 0.2, r, col, 0.6);
                    int n = Ctx.Quality == "low" ? 4 : 9;
                    for (int i = 0; i < n; i++)
                    {
                        double ang = Ctx.Rng() * Math.PI * 2, d = Ctx.Rng() * r * 0.85;
                        var q = cam.Project(at.x + Math.Cos(ang) * d, at.y + Math.Sin(ang) * d, at.z + 0.2, new ProjPoint());
                        Particles.Particle("plus", q.x, q.y, new PartOpts
                        {
                            tint = col, vy = -q.s * 0.9, life = 0.8, s0 = q.s / 64 * 0.3, s1 = q.s / 64 * 0.18,
                            a0 = 0.9, a1 = 0, fadeIn = 0.1,
                        });
                    }
                    break;
                }
                case "sp":
                {
                    int n = Ctx.Quality == "low" ? 3 : 7;
                    for (int i = 0; i < n; i++)
                        Particles.Particle("dot", p.x + (Ctx.Rng() - 0.5) * s * 0.6, p.y + (Ctx.Rng() - 0.2) * s * 0.4, new PartOpts
                        {
                            tint = col, vy = -s * (0.6 + Ctx.Rng() * 0.6), life = 0.7, s0 = s / 32 * 0.2, s1 = 0,
                            a0 = 1, a1 = 0, fadeIn = 0.05,
                        });
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.3, s0 = s / 128 * 0.6, s1 = s / 128 * 1.1, a0 = 0.7, a1 = 0,
                    });
                    break;
                }
                case "shield":
                    Particles.Particle("hex", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.55, s0 = s / 128 * 0.9, s1 = s / 128 * 1.25, a0 = 0.85, a1 = 0, sx = 0.85,
                    });
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.4, s0 = s / 128 * 0.9, s1 = s / 128 * 1.3, a0 = 0.5, a1 = 0,
                    });
                    break;
                case "shatter":
                {
                    Particles.Particle("hex", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.25, s0 = s / 128 * 1.1, s1 = s / 128 * 1.5, a0 = 0.9, a1 = 0,
                    });
                    int n = Ctx.Quality == "low" ? 5 : 12;
                    for (int i = 0; i < n; i++)
                    {
                        double ang = Ctx.Rng() * Math.PI * 2;
                        Particles.Particle("shard", p.x + Math.Cos(ang) * s * 0.3, p.y + Math.Sin(ang) * s * 0.3, new PartOpts
                        {
                            tint = col, vx = Math.Cos(ang) * s * 1.6, vy = Math.Sin(ang) * s * 1.2 - s * 0.3, g = s * 3,
                            life = 0.55, s0 = s / 32 * 0.16, s1 = s / 32 * 0.05, a0 = 1, a1 = 0,
                            spin = (Ctx.Rng() - 0.5) * 12,
                        });
                    }
                    break;
                }
                case "summon":
                {
                    var g = cam.Project(at.x, at.y, at.z, new ProjPoint());
                    Particles.Particle("pillar", g.x, g.y, new PartOpts
                    {
                        tint = col, life = 0.55, s0 = g.s / 64 * 0.8, s1 = g.s / 64 * 0.3, a0 = 0.9, a1 = 0,
                        sx = 1, ay = 1,
                    });
                    Rings.Ring(at.x, at.y, at.z, 0.1, 0.9, col, 0.5, "hex");
                    Particles.Burst(g.x, g.y - g.s * 0.3, g.s, 8, col, Ctx.Rng, speed: 1.4, up: 0.8, life: 0.5, tex: "dot");
                    break;
                }
                case "vanish":
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.4, s0 = s / 128 * 0.7, s1 = s / 128 * 1.5, a0 = 0.8, a1 = 0,
                    });
                    Smoke(p.x, p.y, s * 0.7, 0x2c2436, 0.5);
                    Particles.Burst(p.x, p.y, s, 7, col, Ctx.Rng, speed: 1.5, tex: "dot", life: 0.45);
                    break;
                case "blink":
                {
                    double fx0 = NumFirst(ex, new[] { "fx", "fromX" }, double.NaN);
                    double fy0 = NumFirst(ex, new[] { "fy", "fromY" }, double.NaN);
                    if (!double.IsNaN(fx0) && !double.IsNaN(fy0))
                    {
                        var q = cam.Project(fx0, fy0, at.z + 0.5, _q);
                        Smoke(q.x, q.y, q.s * 0.6, 0x2c2436, 0.45);
                        Particles.Particle("glow", q.x, q.y, new PartOpts
                        {
                            tint = col, life = 0.3, s0 = q.s / 128 * 0.8, s1 = q.s / 128 * 0.2, a0 = 0.8, a1 = 0,
                        });
                        Streak(fx0, fy0, at.x, at.y, at.z + 0.5, col, 0.3);
                    }
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.35, s0 = s / 128 * 0.3, s1 = s / 128 * 1.2, a0 = 0.9, a1 = 0,
                    });
                    Particles.Burst(p.x, p.y, s, 6, col, Ctx.Rng, speed: 1.4, tex: "dot", life: 0.4);
                    break;
                }
                case "move":
                {
                    double fx0 = NumFirst(ex, new[] { "fromX", "fx", "x0" }, double.NaN);
                    double fy0 = NumFirst(ex, new[] { "fromY", "fy", "y0" }, double.NaN);
                    double tx = NumFirst(ex, new[] { "tx" }, double.NaN);
                    double ty = NumFirst(ex, new[] { "ty" }, double.NaN);
                    if (!double.IsNaN(fx0) && !double.IsNaN(fy0)) Streak(fx0, fy0, at.x, at.y, at.z + 0.35, col, 0.35);
                    else if (!double.IsNaN(tx) && !double.IsNaN(ty)) Streak(at.x, at.y, tx, ty, at.z + 0.35, col, 0.35);
                    var g = cam.Project(at.x, at.y, at.z + 0.05, new ProjPoint());
                    int n = Ctx.Quality == "low" ? 2 : 5;
                    for (int i = 0; i < n; i++)
                        Particles.Particle("smoke", g.x + (Ctx.Rng() - 0.5) * g.s * 0.5, g.y, new PartOpts
                        {
                            add = false, tint = 0x6b6358, vx = (Ctx.Rng() - 0.5) * g.s * 0.6, vy = -g.s * 0.2,
                            drag = 2, life = 0.5, s0 = g.s / 128 * 0.25, s1 = g.s / 128 * 0.55, a0 = 0.45, a1 = 0,
                        });
                    break;
                }
                case "qi":
                {
                    double z = at.z + 0.35;
                    double fx0 = NumFirst(ex, new[] { "fromX" }, double.NaN);
                    double fy0 = NumFirst(ex, new[] { "fromY" }, double.NaN);
                    if (!double.IsNaN(fx0) && !double.IsNaN(fy0)) Streak(fx0, fy0, at.x, at.y, z, col, 0.34);
                    var h = cam.Project(at.x, at.y, z, _p);
                    double hx = h.x, hy = h.y, hs = h.s;
                    double dr = NumFirst(ex, new[] { "dr" }, double.NaN);
                    double dc = NumFirst(ex, new[] { "dc" }, double.NaN);
                    double rot = 0;
                    if (!double.IsNaN(dr) && !double.IsNaN(dc) && (dr != 0 || dc != 0))
                    {
                        var q = cam.Project(at.x + dc * 0.5, at.y + dr * 0.5, z, _q);
                        rot = DetMath.Atan2(q.x - hx, -(q.y - hy));
                    }
                    Particles.Particle("slash", hx, hy, new PartOpts
                    {
                        tint = col, life = 0.3, s0 = hs / 128 * 1.3, s1 = hs / 128 * 2.0, a0 = 0.9, a1 = 0, rot = rot,
                    });
                    Particles.Particle("glow", hx, hy, new PartOpts
                    {
                        tint = col, life = 0.26, s0 = hs / 128 * 0.8, s1 = hs / 128 * 1.5, a0 = 0.55, a1 = 0,
                    });
                    break;
                }
                case "lanes":
                {
                    // 塔露拉 S3 簇火（无官方飞行时）：每条 lane 一条火痕 + 核心痕 + 余烬
                    var lanes = VfxLanes.HeatwaveLanes(x, y, ex.TryGetValue("dir", out var dirv) ? dirv as string : null,
                        ex.TryGetValue("n", out var nv) ? nv : null, Ctx.FieldRect);
                    double z = at.z + 0.15, hot = 0xfff0c0;
                    int steps = Ctx.Quality == "low" ? 0 : 3;
                    foreach (var L in lanes)
                    {
                        Streak(L.x0, L.y0, L.x1, L.y1, z, col, 0.7);
                        if (Ctx.Quality != "low") Streak(L.x0, L.y0, L.x1, L.y1, z + 0.04, hot, 0.4);
                        for (int si = 1; si <= steps; si++)
                        {
                            double f = 0.4 + 0.5 * (si / (double)(steps + 1));
                            var q = cam.Project(L.x0 + (L.x1 - L.x0) * f, L.y0 + (L.y1 - L.y0) * f, z, _p);
                            Particles.Particle("glow", q.x, q.y, new PartOpts
                            {
                                tint = col, life = 0.45, s0 = q.s / 128 * 0.4, s1 = q.s / 128 * 0.85, a0 = 0.7, a1 = 0,
                            });
                        }
                    }
                    break;
                }
                case "wave":
                {
                    double k = FxLimits.Clamp(Num(ex, "scale", 1), 0.5, 4);
                    double rr = Math.Max(0.8, r * (ex.ContainsKey("scale") ? Math.Min(2, k / 2) : 1));
                    for (int i = 0; i < 3; i++)
                        Rings.Ring(at.x, at.y, at.z, 0.15 + i * 0.15, rr * (0.7 + i * 0.25), col, 0.45 + i * 0.12);
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.3, s0 = s / 128 * 0.5, s1 = s / 128 * 1.2, a0 = 0.7, a1 = 0,
                    });
                    break;
                }
                case "mark":
                case "reticle":
                {
                    if (kind == "lock")
                    {
                        var lv = at.v ?? ViewOf(IntOpt(ex, "id"));
                        int? src = IntOpt(ex, "src");
                        Locks.TouchLocks(src);
                        Locks.Lock(lv, src, lv != null ? lv.x : at.x, lv != null ? lv.y : at.y,
                            lv != null ? FxCamera.BodyZ(cam, lv, FxCamera.SHOT_HEIGHT["aim"]) : at.z + 0.55,
                            Truthy(ex, "hold"), Ctx.TimeScale);
                        break;
                    }
                    var v = at.v;
                    double hz = v != null
                        ? v.z + v.hover + (v.headTiles.HasValue && v.headTiles.Value != 0 ? v.headTiles.Value : 1.2) + 0.25
                        : at.z + 1.4;
                    var q = cam.Project(at.x, at.y, hz, _q);
                    if (a == "mark")
                    {
                        Particles.Particle("glow", q.x, q.y, new PartOpts
                        {
                            tint = col, life = 0.6, s0 = q.s / 128 * 0.5, s1 = q.s / 128 * 0.7, a0 = 0.8, a1 = 0,
                        });
                        Numbers.NumberAt(q.x, q.y, "!", col, 0.8);
                    }
                    else
                    {
                        Particles.Particle("ring", p.x, p.y, new PartOpts
                        {
                            tint = col, life = 0.6, s0 = s / 128 * 1.3, s1 = s / 128 * 0.7, a0 = 0.95, a1 = 0, spin = 3,
                        });
                        Particles.Particle("hex", p.x, p.y, new PartOpts
                        {
                            tint = col, life = 0.6, s0 = s / 128 * 0.5, s1 = s / 128 * 0.9, a0 = 0.8, a1 = 0, spin = -2,
                        });
                    }
                    break;
                }
                case "buff":
                {
                    var g = cam.Project(at.x, at.y, at.z + 0.05, new ProjPoint());
                    int n = Ctx.Quality == "low" ? 3 : 6;
                    for (int i = 0; i < n; i++)
                    {
                        double ox = (Ctx.Rng() - 0.5) * g.s * 0.7;
                        Particles.Particle("chevron", g.x + ox, g.y - g.s * (0.1 + Ctx.Rng() * 0.5), new PartOpts
                        {
                            tint = col, vy = -g.s * (1 + Ctx.Rng() * 0.5), life = 0.65, s0 = g.s / 64 * 0.22,
                            s1 = g.s / 64 * 0.12, a0 = 0.95, a1 = 0, rot = -Math.PI / 2, fadeIn = 0.06,
                        });
                    }
                    Rings.Ring(at.x, at.y, at.z, 0.2, 0.75, col, 0.4);
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.35, s0 = s / 128 * 0.6, s1 = s / 128 * 1.1, a0 = 0.6, a1 = 0,
                    });
                    break;
                }
                case "lift":
                {
                    var g = cam.Project(at.x, at.y, at.z, new ProjPoint());
                    Rings.Ring(at.x, at.y, at.z, 0.2, 0.8, col, 0.5);
                    int n = Ctx.Quality == "low" ? 3 : 7;
                    for (int i = 0; i < n; i++)
                        Particles.Particle("streak", g.x + (Ctx.Rng() - 0.5) * g.s * 0.6, g.y - g.s * Ctx.Rng() * 0.4, new PartOpts
                        {
                            tint = col, vy = -g.s * 1.8, life = 0.4, s0 = g.s / 128 * 0.4, s1 = g.s / 128 * 0.2,
                            a0 = 0.8, a1 = 0, rot = -Math.PI / 2, sx = 1,
                        });
                    break;
                }
                case "sleep":
                {
                    var v = at.v;
                    double hz = v != null
                        ? v.z + (v.headTiles.HasValue && v.headTiles.Value != 0 ? v.headTiles.Value : 1.2)
                        : at.z + 1.2;
                    var q = cam.Project(at.x + 0.2, at.y, hz, new ProjPoint());
                    for (int i = 0; i < 3; i++)
                        Particles.Particle("st_sleep", q.x + i * q.s * 0.12, q.y - i * q.s * 0.12, new PartOpts
                        {
                            add = false, vy = -q.s * 0.5, vx = q.s * 0.15, life = 0.9 + i * 0.2,
                            s0 = q.s / 32 * 0.22, s1 = q.s / 32 * 0.32, a0 = 1, a1 = 0, fadeIn = 0.1 * i,
                        });
                    break;
                }
                case "crit":
                    Particles.Particle("spark", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.28, s0 = s / 64 * 1.3, s1 = s / 64 * 0.2, a0 = 1, a1 = 0,
                        rot = Ctx.Rng() * Math.PI,
                    });
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = 0xffffff, life = 0.18, s0 = s / 128 * 0.9, s1 = s / 128 * 1.4, a0 = 0.9, a1 = 0,
                    });
                    Particles.Burst(p.x, p.y, s, 8, col, Ctx.Rng, speed: 3.2, life: 0.3, size: 0.5);
                    break;
                case "dodge":
                    Particles.Particle("soft", p.x, p.y, new PartOpts
                    {
                        tint = 0xffffff, life = 0.3, s0 = s / 128 * 0.5, s1 = s / 128 * 0.9, a0 = 0.5, a1 = 0,
                    });
                    Particles.Particle("slash", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.22, s0 = s / 128 * 0.8, s1 = s / 128 * 1.1, a0 = 0.7, a1 = 0, rot = -0.5,
                    });
                    if (ex.TryGetValue("num", out var numv) && numv as string == "m" && at.v != null
                        && Ctx.DamageNumbers && Ctx.OfficialDamageNumbers)
                        Numbers.OfficialNumber(at.v, 0, "miss", cam, Ctx.Rng(), Ctx.Rng());
                    break;
                case "counter":
                    Particles.Particle("spark", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.22, s0 = s / 64 * 0.9, s1 = 0, a0 = 1, a1 = 0,
                    });
                    Particles.Particle("slash", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.22, s0 = s / 128 * 0.9, s1 = s / 128 * 1.2, a0 = 0.9, a1 = 0, rot = 0.6,
                    });
                    Particles.Burst(p.x, p.y, s, 4, col, Ctx.Rng, speed: 2.4, life: 0.25);
                    break;
                case "dp":
                {
                    Particles.Particle("shard", p.x, p.y, new PartOpts
                    {
                        tint = col, vy = -s * 0.6, life = 0.9, s0 = s / 32 * 0.28, s1 = s / 32 * 0.22, a0 = 1, a1 = 0,
                    });
                    break;
                }
                case "coin":
                    for (int i = 0; i < 4; i++)
                        Particles.Particle("coin", p.x + (Ctx.Rng() - 0.5) * s * 0.4, p.y, new PartOpts
                        {
                            add = false, vx = (Ctx.Rng() - 0.5) * s, vy = -s * (1.2 + Ctx.Rng() * 0.6), g = s * 4,
                            life = 0.7, s0 = s / 48 * 0.2, s1 = s / 48 * 0.16, a0 = 1, a1 = 0.2,
                        });
                    break;
                case "crate":
                {
                    var q = cam.Project(at.x, at.y, at.z + 0.35, new ProjPoint());
                    int n = Ctx.Quality == "low" ? 4 : 10;
                    for (int i = 0; i < n; i++)
                        Particles.Particle("shard", q.x, q.y, new PartOpts
                        {
                            add = false, tint = i % 2 == 0 ? 0xc89a5a : 0x9a6d38,
                            vx = (Ctx.Rng() - 0.5) * q.s * 2.2, vy = -q.s * (0.6 + Ctx.Rng()), g = q.s * 4,
                            life = 0.6, s0 = q.s / 32 * 0.25, s1 = q.s / 32 * 0.15, a0 = 1, a1 = 0.2,
                            spin = (Ctx.Rng() - 0.5) * 14,
                        });
                    Smoke(q.x, q.y, q.s * 0.6, 0x8a7a60, 0.45);
                    break;
                }
                case "down":
                    Smoke(p.x, p.y, s * 0.6,
                        spec.TryGetValue("smoke", out var smk) && smk is double smkd ? smkd : 0x1a1a1a, 0.5);
                    Particles.Burst(p.x, p.y, s, 5, col, Ctx.Rng, speed: 1.2, tex: "dot", life: 0.5, g: 2);
                    break;
                case "beam":
                case "bolt":
                {
                    var av2 = ViewOf(IntOpt(ex, "from") ?? IntOpt(ex, "src")) ?? (a == "bolt" ? null : at.v);
                    var bv = ViewOf(IntOpt(ex, "to") ?? IntOpt(ex, "target")) ?? (ReferenceEquals(av2, at.v) ? null : at.v);
                    if (av2 != null && bv != null && !ReferenceEquals(av2, bv))
                        SpawnBeam(av2, bv, col, a == "bolt" ? 0.28 : 0.4, a == "bolt" ? 1 : 0.4, false);
                    else Strike(at.x, at.y, at.z, col);
                    break;
                }
                case "flame":
                    Beams.Flame(IntOpt(ex, "id") ?? IntOpt(ex, "src"), IntOpt(ex, "target") ?? IntOpt(ex, "to"),
                        x, y, r, col, Math.Max(0.2, dur != 0 ? dur : 0.5), (gx, gy) => GroundZ(gx, gy), Ctx.Rng() * 100);
                    break;
                case "strike":
                case "pillar":
                    Strike(at.x, at.y, at.z, col, a == "pillar");
                    break;
                case "volley":
                {
                    var list = new List<int>();
                    if (ex.TryGetValue("targets", out var tv) && tv is List<object> tl)
                        foreach (var t in tl) { if (list.Count >= 12) break; if (t is double dd2) list.Add((int)dd2); }
                    var srcV = ViewOf(IntOpt(ex, "src") ?? IntOpt(ex, "id"));
                    foreach (var id in list)
                    {
                        var t = ViewOf(id);
                        if (t == null) continue;
                        if (srcV != null && !ReferenceEquals(srcV, t))
                        {
                            var pr = FxProjectiles.Attack(srcV, t, "arrow", cam, Ctx.TimeScale, Ctx.Rng(), Ctx.Rng() * 6);
                            if (pr != null) Projs.Add(pr);
                        }
                        else
                        {
                            var q = FxCamera.Chest(cam, t, new ProjPoint());
                            Particles.Burst(q.x, q.y, q.s, 4, col, Ctx.Rng, speed: 2, life: 0.3);
                        }
                    }
                    if (list.Count == 0)
                        Particles.Burst(p.x, p.y, s, 6, col, Ctx.Rng, speed: 2.4, life: 0.35);
                    break;
                }
                case "lp":
                    VigT = 0.9;
                    break;
                case "element":
                {
                    string el = ex.TryGetValue("element", out var ev) ? ev as string : null;
                    double c2 = el == "burn" ? 0xff7a33 : el == "neural" ? 0xff5ad0
                        : el == "necrosis" || el == "apoptosis" ? 0x9dff6a
                        : el == "erosion" ? 0x6fe0ff : col;
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = c2, life = 0.45, s0 = s / 128 * 1.2, s1 = s / 128 * 2.6, a0 = 1, a1 = 0,
                    });
                    Rings.Ring(at.x, at.y, at.z, 0.2, 1.5, c2, 0.55);
                    Particles.Burst(p.x, p.y, s, 12, c2, Ctx.Rng, speed: 3, life: 0.5);
                    break;
                }
                default:
                    Particles.Particle("spark", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.35, s0 = s / 64 * 0.6, s1 = 0, a0 = 0.9, a1 = 0, rot = Ctx.Rng(),
                    });
                    Particles.Particle("glow", p.x, p.y, new PartOpts
                    {
                        tint = col, life = 0.3, s0 = s / 128 * 0.4, s1 = s / 128 * 0.9, a0 = 0.6, a1 = 0,
                    });
                    Particles.Burst(p.x, p.y, s, 4, col, Ctx.Rng, speed: 1.6, tex: "dot", life: 0.35);
                    break;
            }
        }

        /// <summary>在 (x, y) 附近找一个能接管该落点的锁（炮弹落地）。</summary>
        void Landed(int? src, double x, double y, double r)
        {
            LockRec best = null;
            double bd = double.PositiveInfinity;
            foreach (var L in Locks.Locks)
            {
                if (L.outT >= 0 || (src != null && L.src != null && L.src != src)) continue;
                double d = L.shell ? FxMath.Hypot(L.sx - x, L.sy - y) : FxMath.Hypot(L.x - x, L.y - y) + 0.5;
                if (d < bd) { bd = d; best = L; }
            }
            if (best != null && bd <= r + 1.5) FxLocks.ReleaseLock(best);
        }

        ProjPoint ChestPoint(FxPoint at)
            => at.v != null
                ? FxCamera.Chest(Ctx.Cam, at.v, _p)
                : Ctx.Cam.Project(at.x, at.y, at.z + 0.5, _p);

        /// <summary>全屏颜色脉冲（雾/寒风/大范围预警）。</summary>
        public void FlashScreen(double tint, double alpha = 0.4, double dur = 0.6)
        {
            TintT = dur; TintDur = dur; TintA = alpha;
            TintColor = tint;
        }

        /// <summary>
        /// 漏怪（`render/fx/zones.js` 的 `leak()`，`render/app.js` 的 `case 'leak'` 调 `fx.leak()`）：
        /// 屏幕红色脉动 0.9 秒（`vigT`；alpha = `sin(vigT/0.9·π)·0.55`，由 `Advance` 推进）。
        /// </summary>
        public void Leak() => VigT = 0.9;

        /// <summary>飘雪：gust = 盟约寒风的暴风雪（从底部向上刮），否则轻雪。</summary>
        public void Snowfall(double tint, bool gust, double width, double height)
        {
            bool low = Ctx.Quality == "low";
            if (!gust)
            {
                int n = low ? 10 : 26;
                for (int i = 0; i < n; i++)
                    Particles.Particle("dot", Ctx.Rng() * width, Ctx.Rng() * height * 0.7, new PartOpts
                    {
                        tint = tint, vx = 30 + Ctx.Rng() * 40, vy = 60 + Ctx.Rng() * 60,
                        life = 1 + Ctx.Rng() * 0.6, s0 = 0.25 + Ctx.Rng() * 0.3, s1 = 0.1,
                        a0 = 0.8, a1 = 0, fadeIn = 0.2,
                    });
                return;
            }
            int n2 = low ? 22 : 48;
            for (int i = 0; i < n2; i++)
            {
                double vy = -height * (0.55 + Ctx.Rng() * 0.5), vx = width * (0.04 + Ctx.Rng() * 0.1);
                Particles.Particle("dot", Ctx.Rng() * width, height * (0.55 + Ctx.Rng() * 0.55), new PartOpts
                {
                    tint = tint, vx = vx, vy = vy, life = 1.4 + Ctx.Rng() * 0.9,
                    s0 = 0.22 + Ctx.Rng() * 0.34, s1 = 0.08, a0 = 0.9, a1 = 0, fadeIn = 0.12,
                    spin = (Ctx.Rng() - 0.5) * 6,
                });
            }
            int n3 = low ? 4 : 10;
            for (int i = 0; i < n3; i++)
            {
                double vy = -height * (0.9 + Ctx.Rng() * 0.6), vx = width * (0.1 + Ctx.Rng() * 0.12);
                Particles.Particle("streak", Ctx.Rng() * width, height * (0.6 + Ctx.Rng() * 0.5), new PartOpts
                {
                    tint = tint, vx = vx, vy = vy, life = 0.7 + Ctx.Rng() * 0.4,
                    s0 = 0.04 + Ctx.Rng() * 0.03, s1 = 0.02, sx = 6 + Ctx.Rng() * 6,
                    a0 = 0.55, a1 = 0, fadeIn = 0.08, rot = DetMath.Atan2(vy, vx),
                });
            }
        }

        /// <summary>一条光束 + 命中点的闪光（projectiles.js _beam 的粒子部分）。</summary>
        public void SpawnBeam(FxView a, FxView b, double color, double dur, double jitter, bool chain)
        {
            Beams.AddBeam(a, b, color, dur, jitter, chain, Ctx.Rng() * 1000);
            var q = FxCamera.BodyPt(Ctx.Cam, b, FxCamera.SHOT_HEIGHT["aim"], _g);
            Particles.Particle("flare", q.x, q.y, new PartOpts
            {
                tint = color, life = 0.16, s0 = (q.s / 128) * 0.7, s1 = (q.s / 128) * 0.25,
                a0 = 1, a1 = 0, rot = Ctx.Rng(),
            });
        }

        /// <summary>b.ev 'atk' 的表现：chain/chainHeal/beam 走光束，其余走投射物（无 spec 的 'none' 只是标记近战）。</summary>
        public void Attack(FxView src, FxView tgt, string kind)
        {
            if (src == null) return;
            if (kind == "chain" || kind == "chainHeal")
            {
                if (tgt != null && !ReferenceEquals(tgt, src))
                    SpawnBeam(src, tgt, kind == "chainHeal" ? 0x7dffa8 : 0xc9a2ff, 0.22, 1, true);
                return;
            }
            if (kind == "beam")
            {
                if (tgt != null && !ReferenceEquals(tgt, src))
                    SpawnBeam(src, tgt, src.isEnemy ? 0xff7a5a : 0xffe6a8, 0.18, 0.15, false);
                return;
            }
            bool hasSpec = kind != null && Style.PROJ.ContainsKey(kind);
            if (!hasSpec || tgt == null)
            {
                // 近战的 'none' 只做标记：紧接着的 dmg 画月牙（projectiles.js 的 _slashAt）
                if (kind == "none" || kind == null) SlashAt = src.id;
                return;
            }
            SyncParticleSettings();
            var pr = FxProjectiles.Attack(src, tgt, kind, Ctx.Cam, Ctx.TimeScale, Ctx.Rng(), Ctx.Rng() * 6);
            if (pr == null) return;
            Projs.Add(pr);
            if (Particles.Rich) Muzzle(pr);
        }

        /// <summary>
        /// 射击瞬间射手处的枪口闪光（projectiles.js `_muzzle`）：`tracer` 用朝向目标的锥形火光 + 光晕，
        /// 其余只放光晕，`shell` 再加一团烟。
        /// </summary>
        void Muzzle(FxProj pr)
        {
            var spec = pr.spec;
            if (spec == null || !spec.TryGetValue("muzzle", out var mv) || !(mv is double muzzle)) return;
            MuzzleFx++;
            string look = spec.TryGetValue("look", out var lv) ? lv as string : null;
            var p = Ctx.Cam.Project(pr.x0, pr.y0, pr.z0, _g);
            double px = p.x, py = p.y, s = p.s;
            if (look == "tracer")
            {
                var q = Ctx.Cam.Project(pr.tx, pr.ty, pr.tz, _q);
                Particles.Particle("muzzle", px, py, new PartOpts
                {
                    tint = muzzle, life = 0.09, s0 = (s / 64) * 0.55, s1 = (s / 64) * 0.72,
                    a0 = 1, a1 = 0, rot = DetMath.Atan2(q.y - py, q.x - px), anchorX = 0.19,
                });
                Particles.Particle("glow", px, py, new PartOpts
                {
                    tint = muzzle, life = 0.1, s0 = (s / 128) * 0.45, s1 = (s / 128) * 0.7, a0 = 0.9, a1 = 0,
                });
            }
            else
            {
                double specGlow = spec.TryGetValue("glow", out var gv) && gv is double gd ? gd : 0;
                Particles.Particle("glow", px, py, new PartOpts
                {
                    tint = pr.glow == specGlow ? muzzle : pr.glow,
                    life = 0.16, s0 = (s / 128) * 0.45, s1 = (s / 128) * 0.8, a0 = 0.9, a1 = 0,
                });
                if (look == "shell")
                    Smoke(px, py, s * 0.28,
                        spec.TryGetValue("smoke", out var sm) && sm is double smd ? smd : 0x2a2522, 0.3);
            }
        }

        /// <summary>投射物到达的爆点（projectiles.js _impact）：按 PROJ 的 hit 类型放粒子/爆炸。</summary>
        public void Impact(FxProj pr)
        {
            var spec = pr.spec;
            var p = Ctx.Cam.Project(pr.tx, pr.ty, pr.tz, _g);
            double x = p.x, y = p.y, s = p.s;
            string hit = spec.TryGetValue("hit", out var hv) ? hv as string : null;
            switch (hit)
            {
                case "arts":
                    Particles.Particle("glow", x, y, new PartOpts
                    {
                        tint = pr.glow, life = 0.24, s0 = (s / 128) * 0.7, s1 = (s / 128) * 1.2, a0 = 0.95, a1 = 0,
                    });
                    Particles.Particle("shock", x, y, new PartOpts
                    {
                        tint = pr.glow, life = 0.26, s0 = (s / 128) * 0.25, s1 = (s / 128) * 1.05, a0 = 0.9, a1 = 0,
                    });
                    if (Particles.Rich)
                        Particles.Burst(x, y, s, 4, pr.trailTint, Ctx.Rng, speed: 2.2, life: 0.3, tex: "dot", size: 0.35);
                    break;
                case "heal":
                    Particles.Particle("glow", x, y, new PartOpts
                    {
                        tint = pr.glow, life = 0.3, s0 = (s / 128) * 0.6, s1 = (s / 128) * 1.1, a0 = 0.9, a1 = 0,
                    });
                    Particles.Particle("flare", x, y, new PartOpts
                    {
                        tint = 0xc8ffd8, life = 0.22, s0 = (s / 128) * 0.9, s1 = (s / 128) * 0.3, a0 = 1, a1 = 0,
                        rot = Ctx.Rng(),
                    });
                    for (int i = 0; i < (Particles.Rich ? 3 : 1); i++)
                        Particles.Particle("plus", x + (Ctx.Rng() - 0.5) * s * 0.45, y - Ctx.Rng() * s * 0.2, new PartOpts
                        {
                            tint = 0x7dffa8, vy = -s * 0.8, life = 0.6, s0 = (s / 64) * 0.26, s1 = (s / 64) * 0.14,
                            a0 = 0.95, a1 = 0, fadeIn = 0.05,
                        });
                    break;
                case "boom":
                    Explosion(pr.tx, pr.ty, GroundZ(pr.tx, pr.ty), 1, pr.glow,
                        spec.TryGetValue("smoke", out var sm) && sm is double sd ? sd : (double?)null, small: true);
                    break;
                case "splash":
                    Explosion(pr.tx, pr.ty, GroundZ(pr.tx, pr.ty), 0.7, pr.glow,
                        spec.TryGetValue("smoke", out var sm2) && sm2 is double sd2 ? sd2 : (double?)null, small: true);
                    break;
                case "zap":
                    Particles.Particle("flare", x, y, new PartOpts
                    {
                        tint = pr.glow, life = 0.16, s0 = (s / 128) * 0.7, s1 = (s / 128) * 0.25, a0 = 1, a1 = 0,
                        rot = Ctx.Rng(),
                    });
                    if (Particles.Rich)
                        Particles.Burst(x, y, s, 3, pr.glow, Ctx.Rng, speed: 2.4, life: 0.22, size: 0.35);
                    break;
                case "enemy":
                    Particles.Particle("glow", x, y, new PartOpts
                    {
                        tint = pr.glow, life = 0.2, s0 = (s / 128) * 0.6, s1 = (s / 128) * 1.0, a0 = 0.9, a1 = 0,
                    });
                    Particles.Particle("flare", x, y, new PartOpts
                    {
                        tint = 0xffb0a0, life = 0.16, s0 = (s / 128) * 0.8, s1 = (s / 128) * 0.3, a0 = 1, a1 = 0,
                        rot = Ctx.Rng(),
                    });
                    break;
                default:   // 'spark'
                    Particles.Particle("flare", x, y, new PartOpts
                    {
                        tint = pr.glow, life = 0.11, s0 = (s / 128) * 0.55, s1 = (s / 128) * 0.2, a0 = 1, a1 = 0,
                        rot = Ctx.Rng(),
                    });
                    break;
            }
        }

        /// <summary>推进所有表现通道（等价 FxSystem.update 里与本移植相关的那几行）。</summary>
        public void Update(double dt)
        {
            Time += dt;
            SyncParticleSettings();
            Particles.Update(dt);
            ProjVisList.Clear();
            for (int i = 0; i < Projs.Count; i++)
            {
                var pr = Projs[i];
                var vis = new ProjVis();
                string look = pr.spec.TryGetValue("look", out var lv) ? lv as string : null;
                bool live;
                if (look == "boomerang") live = FxProjectiles.StepBoomerang(pr, dt, Ctx.Cam, Ctx.TimeScale, (gx, gy) => GroundZ(gx, gy), vis);
                else if (look == "mortar") live = FxProjectiles.StepMortar(pr, dt, Ctx.Cam, (gx, gy) => GroundZ(gx, gy), vis);
                else live = FxProjectiles.StepShot(pr, dt, Ctx.Cam, (gx, gy) => GroundZ(gx, gy), vis);
                if (!live)
                {
                    if (vis.caught)
                    {
                        // 回环射手接住飞盘（projectiles.js `_catch`）
                        var cp = Ctx.Cam.Project(pr.bx, pr.by, pr.bz, _g);
                        Particles.Particle("flare", cp.x, cp.y, new PartOpts
                        {
                            tint = Num(pr.spec, "glow", 0), life = 0.12, s0 = (cp.s / 128) * 0.6,
                            s1 = (cp.s / 128) * 0.2, a0 = 0.9, a1 = 0, rot = Ctx.Rng(),
                        });
                    }
                    Projs.RemoveAt(i); i--; continue;
                }
                ProjVisList.Add(vis);
                if (vis.impact) Impact(pr);
            }
            Locks.UpdateLocks(dt, Ctx.Cam, id => Ctx.ViewOf != null ? Ctx.ViewOf(id) : null, Ctx.ViewOf != null);
            BeamDraw = Beams.UpdateBeams(dt, Ctx.Cam);
            Beams.UpdateFlames(dt, Ctx.Cam, id => Ctx.ViewOf != null ? Ctx.ViewOf(id) : null, (gx, gy) => GroundZ(gx, gy));
            Numbers.Update(dt, Ctx.Cam);
            Numbers.UpdateLabels(dt);
            Rings.UpdateRings(dt, Ctx.Cam);
            Rings.UpdateAuras(dt, Ctx.Cam);
            // 光环每 0.3 秒冒一颗上升的金色光点（rings.js `_updateAuras` 的 mote；rich 且有粒子余量时）
            if (Particles.Rich)
            {
                foreach (var a in Rings.Auras)
                {
                    var v = a.view;
                    bool ending = a.off || v == null || v.destroyed || v.alive == false;
                    if (ending) continue;
                    a.mote += dt;
                    if (a.mote < 0.3) continue;
                    a.mote = 0;
                    if (!Particles.Room) continue;
                    double ang = Ctx.Rng() * Math.PI * 2;
                    double mz = (v.z == 0 || double.IsNaN(v.z) ? 0 : v.z) + 0.01;
                    var m = Ctx.Cam.Project(v.x + Math.Cos(ang) * 0.38, v.y + Math.Sin(ang) * 0.3, mz, new ProjPoint());
                    Particles.Particle("dot", m.x, m.y, new PartOpts
                    {
                        tint = 0xffe28a, vy = -m.s * 0.9, life = 0.75, s0 = m.s / 32 * 0.14, s1 = 0,
                        a0 = 0.9, fadeIn = 0.1,
                    });
                }
            }
            Pops.UpdatePops(dt);
            Zones.UpdateZones(dt, Ctx.Cam);
            Zones.UpdateDomains(dt, Ctx.Cam, Ctx.HeightAt);
            Zones.UpdateTileFlashes(dt, Ctx.Cam, Ctx.HeightAt);
            if (TintT > 0)
            {
                TintT = Math.Max(0, TintT - dt);
                TintAlpha = Math.Sin((TintT / TintDur) * Math.PI) * TintA * 0.35;
            }
            else TintAlpha = 0;
            if (VigT > 0)
            {
                VigT = Math.Max(0, VigT - dt);
                VigAlpha = Math.Sin((VigT / 0.9) * Math.PI) * 0.55;
            }
            else VigAlpha = 0;
        }

        /// <summary>战斗重开：清空所有表现通道（system.js 的 clear；不重置 time）。</summary>
        public void Clear()
        {
            Particles.Parts.Clear();
            Projs.Clear();
            ProjVisList.Clear();
            Locks.Locks.Clear();
            SlashAt = null;
            Numbers.Nums.Clear();
            Numbers.Labels.Clear();
            Rings.Rings.Clear();
            Rings.Auras.Clear();
            Pops.Pops.Clear();
            Beams.Beams.Clear();
            Beams.Flames.Clear();
            BeamDraw.Clear();
            Zones.Zones.Clear();
            Zones.TileFlashes.Clear();
            TintT = 0; TintAlpha = 0;
            VigT = 0; VigAlpha = 0;
        }
    }

    /// <summary>fx 发生点：sim 坐标 + 地面高度 + 可选锚点单位。</summary>
    public sealed class FxPoint
    {
        public double x, y, z;
        public FxView v;
    }
}
