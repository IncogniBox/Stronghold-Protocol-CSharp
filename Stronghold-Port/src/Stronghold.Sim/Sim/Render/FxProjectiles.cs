// Stronghold.Sim / Render/FxProjectiles.cs
//
// 逐行移植自 public/js/render/fx/projectiles.js 的**飞行数值部分**：b.ev 'atk' 的投射物记录、
// 直线/抛物弹道、回环射手的两段航程、蕾缪安 S3 炮弹，以及每帧的屏幕位置/角度/拖尾/光晕/核心/影子参数。
// 不搬 PIXI 精灵与粒子（那些在 Unity 侧用 GameObject 表达）；命中特效由调用方按 spec.hit 触发。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一发飞行中的投射物（projectiles.js 的 pr 记录，去掉精灵字段）。</summary>
    public sealed class FxProj
    {
        public string kind;
        public Dictionary<string, object> spec;
        public FxView src, tgt;
        public double x0, y0, z0;      // 起点（射手手部）
        public double tx, ty, tz;      // 目标点
        public double t, fade, emit, ang, dur, arc, glow, trailTint;
        public int phase;              // 回环：0 去程 / 1 回程
        public double bx, by, bz;      // 回环当前位置
        public double trav, d0, ux, uy, spin;
        public double rise;            // 迫击炮：升空段占比
        public bool hit;
    }

    /// <summary>一帧的可见参数（像素/比例，已按原实现的公式算出）。</summary>
    public sealed class ProjVis
    {
        public bool live;
        public bool caught;
        /// <summary>这一帧触发了命中（原实现的 _impact：爆发特效交给调用方）。</summary>
        public bool impact;
        public double px, py, s;
        public double trailX, trailY, trailRot, trailSX, trailSY, trailA;
        public double haloX, haloY, haloScale, haloA;
        public double coreX, coreY, coreRot, coreSX;
        /// <summary>原实现有的分支只给 scale.set(x) 一个参数（y 留 undefined），这里对应 null。</summary>
        public double? coreSY;
        public double coreA;
        public double shadowX, shadowY, shadowSX, shadowSY, shadowA;
    }

    public static class FxProjectiles
    {
        public const int MAX_PROJ = 260;
        /// <summary>每个飞行投射物每秒的拖尾粒子数（表现，节流用）。</summary>
        public const double TRAIL_HZ = 36;
        /// <summary>命中后拖影残留的实时秒数。</summary>
        public const double SHOT_FADE = 0.08;
        public const double BOOM_SPIN = 22, BOOM_BOW = 0.35, BOOM_MAX_T = 6;
        /// <summary>炮弹：升空段占飞行比例，爬升/下落高度（格）。</summary>
        public const double SHELL_RISE = 0.34, SHELL_UP = 5.5;

        /// <summary>蕾缪安 S3 炮弹（fx 'bombardShell'，自带 mortar 画法）。</summary>
        public static readonly Dictionary<string, object> BOMBARD_SHELL = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["look"] = "mortar", ["tint"] = (double)0xfff2d8, ["glow"] = (double)0xff9c33,
            ["trail"] = (double)0xffb35c, ["smoke"] = (double)0x3a3430,
            ["len"] = 1.3, ["width"] = 0.3, ["head"] = 0.56,
        };

        static double N(Dictionary<string, object> d, string k, double fallback = 0)
            => d != null && d.TryGetValue(k, out var v) && v is double x ? x : fallback;

        static string S(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v as string : null;

        /// <summary>战斗时钟倍率（game s / real s），最低 0.25。</summary>
        public static double Ts(double timeScale) => timeScale > 0.25 ? timeScale : 0.25;

        /// <summary>世界点在相机下的屏幕坐标。</summary>
        static ProjPoint Proj(ProjCamera cam, double x, double y, double z, ProjPoint outp = null)
            => cam.Project(x, y, z, outp);

        /// <summary>
        /// b.ev 'atk' 的飞行投射物：建记录并算好起点/目标/时长/抛物高度。
        /// chain / chainHeal / beam 不是投射物（由光束通道处理）；未知 kind 或没有目标返回 null。
        /// </summary>
        public static FxProj Attack(FxView src, FxView tgt, string kind, ProjCamera cam,
            double timeScale, double emit = 0, double spin = 0)
        {
            if (src == null) return null;
            if (kind == "chain" || kind == "chainHeal" || kind == "beam") return null;
            if (kind == null || !Style.PROJ.TryGetValue(kind, out var spec) || tgt == null) return null;

            double dx = tgt.x - src.x, dy = tgt.y - src.y;
            double dist = FxMath.Hypot(dx, dy);
            double facing = src.facing ?? 0;
            if (facing == 0 || double.IsNaN(facing)) facing = 1;
            double ux = dist > 1e-6 ? dx / dist : facing >= 0 ? 1 : -1;
            double uy = dist > 1e-6 ? dy / dist : 0;
            double hand = Math.Min(0.28, dist * 0.3);
            string look = S(spec, "look");

            var pr = new FxProj
            {
                kind = kind, spec = spec, src = src, tgt = tgt, rise = 0,
                x0 = src.x + ux * hand, y0 = src.y + uy * hand,
                z0 = FxCamera.BodyZ(cam, src, FxCamera.SHOT_HEIGHT["launch"]),
                tx = tgt.x, ty = tgt.y,
                tz = look == "shell" ? FxCamera.FeetZ(tgt) : FxCamera.BodyZ(cam, tgt, FxCamera.SHOT_HEIGHT["aim"]),
                t = 0, fade = 0, hit = false, emit = emit, ang = DetMath.Atan2(-uy, ux),
            };
            pr.dur = FxLimits.Clamp(dist / FxSpeeds.ProjSpeed(kind) / Ts(timeScale), 0.04, 1.5);
            pr.arc = spec.TryGetValue("arc", out var arcv) && arcv is double arc0 && arc0 != 0
                ? arc0 * FxLimits.Clamp(0.45 + dist * 0.18, 0.6, 1.8) : 0;
            pr.glow = N(spec, "glow");
            pr.trailTint = spec.TryGetValue("trail", out var tr) && tr is double trd ? trd : pr.glow;
            pr.phase = 0;
            pr.bx = pr.x0; pr.by = pr.y0; pr.bz = pr.z0;
            pr.trav = 0; pr.d0 = Math.Max(0.1, dist); pr.ux = ux; pr.uy = uy;
            pr.spin = spin;
            return pr;
        }

        /// <summary>直线/抛物弹道在飞行比例 k 处的屏幕点（抛物线高 arc 架在起终点的连线上）。</summary>
        public static ProjPoint ShotPoint(FxProj pr, double k, ProjCamera cam, ProjPoint outp = null)
        {
            double x = pr.x0 + (pr.tx - pr.x0) * k, y = pr.y0 + (pr.ty - pr.y0) * k;
            double z = pr.z0 + (pr.tz - pr.z0) * k + (pr.arc != 0 ? pr.arc * 4 * k * (1 - k) : 0);
            return cam.Project(x, y, z, outp);
        }

        /// <summary>
        /// 一帧的直线/抛物投射物（追踪目标）：按飞行时间定位，拖尾沿已飞过的路径，
        /// 命中后做 SHOT_FADE 秒的残留。返回 false 表示该记录可以回收。
        /// </summary>
        public static bool StepShot(FxProj pr, double dt, ProjCamera cam,
            Func<double, double, double> groundZ, ProjVis vis)
        {
            var spec = pr.spec;
            string look = S(spec, "look");
            pr.t += dt;
            var tg = pr.tgt;
            if (tg != null && !tg.destroyed && tg.alive != false)
            {
                pr.tx = tg.x; pr.ty = tg.y;
                pr.tz = look == "shell" ? FxCamera.FeetZ(tg) : FxCamera.BodyZ(cam, tg, FxCamera.SHOT_HEIGHT["aim"]);
            }
            double k = Math.Min(1, pr.t / pr.dur);
            if (k >= 1 && !pr.hit) { pr.hit = true; pr.fade = 0; vis.impact = true; }
            double fk = 0;
            if (pr.hit)
            {
                pr.fade += dt;
                fk = pr.fade / SHOT_FADE;
                if (fk >= 1) return false;
            }
            var p = ShotPoint(pr, k, cam, new ProjPoint());
            double kb = Math.Max(0, k - (pr.arc != 0 ? 0.12 : 0.25));
            var q = ShotPoint(pr, kb, cam, new ProjPoint());
            double s = p.s, px = p.x, py = p.y;
            double seg = FxMath.Hypot(px - q.x, py - q.y);
            if (seg > 0.5) pr.ang = DetMath.Atan2(py - q.y, px - q.x);
            bool thin = look == "tracer" || look == "dart";
            double flown = k > kb ? seg * (k / (k - kb)) : 0;
            double L = Math.Min(N(spec, "len") * s, flown) * (1 - fk);
            double hs = N(spec, "head") * s;

            vis.live = true;
            vis.px = px; vis.py = py; vis.s = s;
            vis.trailX = px; vis.trailY = py; vis.trailRot = pr.ang;
            vis.trailSX = Math.Max(0.001, L / 128);
            vis.trailSY = (N(spec, "width") * s) / (thin ? 16 : 20);
            vis.trailA = (thin ? 1 : 0.85) * (1 - fk);
            vis.haloX = px; vis.haloY = py;
            vis.haloScale = (hs / 128) * (1 + 0.12 * DetMath.Sin(pr.t * 40));
            vis.haloA = 0.85 * (1 - fk);
            vis.coreX = px; vis.coreY = py;
            if (thin) { vis.coreRot = 0; vis.coreSX = (hs * 0.5) / 32; vis.coreSY = null; }
            else if (look == "shell") { vis.coreRot = pr.ang; vis.coreSX = (hs * 0.85) / 64; vis.coreSY = (hs * 0.55) / 64; }
            else { vis.coreRot = 0; vis.coreSX = (hs * 0.62) / 64; vis.coreSY = null; }
            vis.coreA = 1 - fk;
            if (look == "shell")
            {
                // 地面影子：越低越大越深
                double gx = pr.x0 + (pr.tx - pr.x0) * k, gy = pr.y0 + (pr.ty - pr.y0) * k;
                var g = cam.Project(gx, gy, (groundZ != null ? groundZ(gx, gy) : 0) + 0.01, new ProjPoint());
                double near = 1 - FxLimits.Clamp((pr.arc * 4 * k * (1 - k)) / Math.Max(0.3, pr.arc), 0, 1);
                double r = g.s * (0.17 + 0.13 * near);
                vis.shadowX = g.x; vis.shadowY = g.y;
                vis.shadowSX = (r * 2) / 128; vis.shadowSY = (r * 0.9) / 128;
                vis.shadowA = (0.32 + 0.3 * near) * (1 - fk);
            }
            return true;
        }

        /// <summary>
        /// 一帧的回环射手飞盘：去程追目标、命中后回程追投掷者（15 / 3.75 格每秒），
        /// 每段向自己的左侧内弯、翻转，落地影子跟着。返回 false 表示回收（caught=true 为被接住）。
        /// </summary>
        public static bool StepBoomerang(FxProj pr, double dt, ProjCamera cam, double timeScale,
            Func<double, double, double> groundZ, ProjVis vis)
        {
            var spec = pr.spec;
            pr.t += dt;
            if (pr.t > BOOM_MAX_T) return false;
            double step = FxSpeeds.ProjSpeed(pr.phase != 0 ? "boomerangReturn" : pr.kind) * Ts(timeScale) * dt;
            double gx, gy, gz;
            if (pr.phase == 0)
            {
                var tg = pr.tgt;
                if (tg != null && !tg.destroyed && tg.alive != false)
                {
                    pr.tx = tg.x; pr.ty = tg.y;
                    pr.tz = FxCamera.BodyZ(cam, tg, FxCamera.SHOT_HEIGHT["aim"]);
                }
                gx = pr.tx; gy = pr.ty; gz = pr.tz;
            }
            else
            {
                var sv = pr.src;
                if (sv == null || sv.destroyed || sv.alive == false) return false;
                gx = sv.x; gy = sv.y; gz = FxCamera.BodyZ(cam, sv, FxCamera.SHOT_HEIGHT["launch"]);
            }
            double dx = gx - pr.bx, dy = gy - pr.by, dz = gz - pr.bz;
            double d = FxMath.Hypot(dx, dy, dz);
            if (d <= step)
            {
                pr.bx = gx; pr.by = gy; pr.bz = gz;
                if (pr.phase == 1) { vis.caught = true; return false; }
                vis.impact = true;
                // 掉头：下一段从命中点飞回投掷者（投掷者已不在就什么都不回）
                var sv = pr.src;
                if (sv == null || sv.destroyed || sv.alive == false) return false;
                double bx = sv.x - gx, by = sv.y - gy;
                double bd = FxMath.Hypot(bx, by);
                pr.phase = 1; pr.trav = 0; pr.d0 = Math.Max(0.1, bd);
                if (bd > 1e-6) { pr.ux = bx / bd; pr.uy = by / bd; }
                else { pr.ux = -pr.ux; pr.uy = -pr.uy; }
            }
            else
            {
                pr.bx += (dx / d) * step; pr.by += (dy / d) * step; pr.bz += (dz / d) * step;
                pr.trav += step;
            }
            double arcK = DetMath.Sin(FxLimits.Clamp(pr.trav / pr.d0, 0, 1) * Math.PI);
            double bow = arcK * BOOM_BOW * Math.Min(1, pr.d0 / 2);
            double x = pr.bx - pr.uy * bow, y = pr.by + pr.ux * bow, z = pr.bz + arcK * 0.12;
            var p = cam.Project(x, y, z, new ProjPoint());
            double px = p.x, py = p.y, hs = N(spec, "head") * p.s;
            pr.spin += BOOM_SPIN * dt;

            vis.live = true;
            vis.px = px; vis.py = py; vis.s = p.s;
            vis.coreX = px; vis.coreY = py; vis.coreRot = pr.spin;
            vis.coreSX = hs / 64; vis.coreSY = null; vis.coreA = 1;
            vis.haloX = px; vis.haloY = py;
            vis.haloScale = (hs * 1.5) / 128; vis.haloA = 0.4;
            var g = cam.Project(x, y, (groundZ != null ? groundZ(x, y) : 0) + 0.01, new ProjPoint());
            vis.shadowX = g.x; vis.shadowY = g.y;
            vis.shadowSX = (g.s * 0.4) / 128; vis.shadowSY = (g.s * 0.18) / 128;
            vis.shadowA = 0.22;
            return true;
        }

        /// <summary>
        /// 一帧的蕾缪安炮弹：先按 rise 段从炮口窜出（跟着射手），再越来越快地砸向落点；
        /// 落点影子随之长大。返回到达（false）时由 sim 自己的 'bombard' 播爆炸。
        /// </summary>
        public static bool StepMortar(FxProj pr, double dt, ProjCamera cam,
            Func<double, double, double> groundZ, ProjVis vis)
        {
            var spec = pr.spec;
            pr.t += dt;
            double k = pr.t / pr.dur;
            if (k >= 1) return false;
            double x, y, z, zq;
            if (k < pr.rise)
            {
                double u = k / pr.rise, ub = Math.Max(0, u - 0.25);
                var sv = pr.src;
                if (sv != null && !sv.destroyed) { pr.x0 = sv.x; pr.y0 = sv.y; }
                x = pr.x0; y = pr.y0;
                z = pr.z0 + SHELL_UP * (1 - (1 - u) * (1 - u));
                zq = pr.z0 + SHELL_UP * (1 - (1 - ub) * (1 - ub));
            }
            else
            {
                double u = (k - pr.rise) / (1 - pr.rise), ub = Math.Max(0, u - 0.25);
                x = pr.tx; y = pr.ty;
                z = pr.tz + SHELL_UP * (1 - u * u);
                zq = pr.tz + SHELL_UP * (1 - ub * ub) + 0.3;
                var g = cam.Project(x, y, pr.tz + 0.01, new ProjPoint());
                double r = g.s * (0.12 + 0.3 * u);
                vis.shadowX = g.x; vis.shadowY = g.y;
                vis.shadowSX = (r * 2) / 128; vis.shadowSY = (r * 0.9) / 128;
                vis.shadowA = 0.12 + 0.36 * u;
            }
            var p = cam.Project(x, y, z, new ProjPoint());
            var q = cam.Project(x, y, zq, new ProjPoint());
            double s = p.s, px = p.x, py = p.y;
            double seg = FxMath.Hypot(px - q.x, py - q.y);
            if (seg > 0.5) pr.ang = DetMath.Atan2(py - q.y, px - q.x);
            double hs = N(spec, "head") * s;

            vis.live = true;
            vis.px = px; vis.py = py; vis.s = s;
            vis.trailX = px; vis.trailY = py; vis.trailRot = pr.ang;
            vis.trailSX = Math.Max(0.001, Math.Min(N(spec, "len") * s, seg * 1.6) / 128);
            vis.trailSY = (N(spec, "width") * s) / 20;
            vis.trailA = 0.95;
            vis.haloX = px; vis.haloY = py;
            vis.haloScale = (hs / 128) * (1 + 0.15 * DetMath.Sin(pr.t * 50));
            vis.haloA = 0.95;
            vis.coreX = px; vis.coreY = py; vis.coreRot = pr.ang;
            vis.coreSX = (hs * 0.85) / 64; vis.coreSY = (hs * 0.5) / 64; vis.coreA = 1;
            return true;
        }

        /// <summary>蕾缪安 S3：立即从 src（可为 null）朝 (x, y) 发一发，flight 实时秒后落地。</summary>
        public static FxProj Mortar(FxView src, double x, double y, double r, double flight,
            ProjCamera cam, Func<double, double, double> groundZ)
        {
            double gz = groundZ != null ? groundZ(x, y) : 0;
            var pr = new FxProj
            {
                kind = "bombardShell", spec = BOMBARD_SHELL, src = src, tgt = null,
                x0 = src != null ? src.x : x, y0 = src != null ? src.y : y,
                z0 = src != null ? FxCamera.BodyZ(cam, src, FxCamera.SHOT_HEIGHT["launch"]) : gz + 0.5,
                tx = x, ty = y, tz = gz,
                t = 0, dur = FxLimits.Clamp(flight, 0.1, 4), fade = 0, hit = false, emit = 0,
                arc = 0, ang = Math.PI / 2,
                glow = N(BOMBARD_SHELL, "glow"), trailTint = N(BOMBARD_SHELL, "trail"),
            };
            pr.rise = pr.dur >= 0.45 ? SHELL_RISE : 0;
            return pr;
        }

    }
}
