// Stronghold.Sim / Render/FxRings.cs
//
// 逐行移植自 public/js/render/fx/rings.js 的**数值部分**：地面扩散环（ring：in / pulse / 普通三种模式）
// 与技能持续光环（aura：淡入淡出、地面压扁大小、六边形旋转）。不搬 PIXI 精灵与粒子。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一个地面环（rings.js 的 r，去掉精灵）。</summary>
    public sealed class RingRec
    {
        public double x, y, z, r0, r1, t, dur;
        /// <summary>贴图键（rings.js 的 `tex`：`ring` / `shock` / `hex`）。</summary>
        public string tex = "ring";
        public string mode;
        public double tint;
        public bool visible = true;
        public double px, py, scaleX, scaleY, alpha;
        /// <summary>输出：这一帧的半径（格），渲染地面环用。</summary>
        public double rad;
    }

    /// <summary>一个技能光环（auras 表的条目，去掉容器/精灵）。</summary>
    public sealed class AuraRec
    {
        public FxView view;
        public double t, alpha, px, py, scaleX, scaleY, hexRot, hexAlpha, discAlpha;
        /// <summary>下一颗上升光点的计时（rings.js 的 `a.mote`，0.3 秒一颗）。</summary>
        public double mote;
        public bool off;
    }

    public sealed class FxRings
    {
        public const int MAX_RINGS = 80;

        public readonly List<RingRec> Rings = new List<RingRec>();
        public readonly List<AuraRec> Auras = new List<AuraRec>();

        /// <summary>地面环：从 r0 到 r1（格）经 dur 秒（easeOut）；mode 'in' 线性收拢并变亮，'pulse' 满尺寸跳动。</summary>
        public RingRec Ring(double x, double y, double z, double r0, double r1, double tint,
            double dur = 0.4, string tex = "ring", string mode = null)
        {
            var r = new RingRec
            {
                x = x, y = y, z = z, r0 = r0, r1 = r1, t = 0, dur = Math.Max(0.01, dur), mode = mode,
                tex = string.IsNullOrEmpty(tex) ? "ring" : tex,
                tint = tint, visible = true, alpha = 0,
            };
            Rings.Add(r);
            if (Rings.Count > MAX_RINGS) Rings.RemoveAt(0);
            return r;
        }

        /// <summary>推进所有地面环；到寿命的标记不可见并移除。</summary>
        public void UpdateRings(double dt, ProjCamera cam)
        {
            for (int i = Rings.Count - 1; i >= 0; i--)
            {
                var r = Rings[i];
                r.t += dt;
                if (r.t >= r.dur) { r.visible = false; Rings.RemoveAt(i); continue; }
                double u = r.t / r.dur;
                double k = r.mode == "in" ? u : FxLimits.EaseOut(u);
                double rad = r.r0 + (r.r1 - r.r0) * k;
                r.rad = rad;
                var p = cam.Project(r.x, r.y, r.z + 0.01, new ProjPoint());
                var q = cam.Project(r.x, r.y + rad, r.z + 0.01, new ProjPoint());
                double rx = p.s * rad, ry = Math.Max(1, p.y - q.y);
                r.px = p.x; r.py = p.y;
                r.scaleX = (rx * 2) / 128;
                r.scaleY = (ry * 2) / 128;
                r.alpha = r.mode == "in" ? 0.35 + 0.65 * u
                    : r.mode == "pulse"
                        ? (0.35 + 0.35 * Math.Abs(DetMath.Sin(r.t * 9))) * Math.Min(1, Math.Min((r.dur - r.t) / 0.06, r.t / 0.06))
                        : 1 - u;
            }
        }

        /// <summary>技能开启 / 结束：开启时建立（或恢复）光环；弹药类技能没有常驻光环。</summary>
        public void Aura(FxView view, bool on, bool ammoSkill = false)
        {
            if (view == null) return;
            if (on && ammoSkill) return;
            var a = Auras.Find(x => x.view != null && x.view.id == view.id);
            if (on)
            {
                if (a == null)
                {
                    a = new AuraRec { view = view, t = 0, alpha = 0, off = false };
                    Auras.Add(a);
                }
                a.view = view;
                a.off = false;
            }
            else if (a != null) a.off = true;
        }

        /// <summary>推进光环：结束（显式关闭 / 单位消失）时按 dt*3 淡出，否则按 dt*5 淡入。</summary>
        public void UpdateAuras(double dt, ProjCamera cam)
        {
            if (Auras.Count == 0) return;
            for (int i = Auras.Count - 1; i >= 0; i--)
            {
                var a = Auras[i];
                a.t += dt;
                var v = a.view;
                bool ending = a.off || v == null || v.destroyed || v.alive == false;
                if (ending)
                {
                    a.alpha -= dt * 3;
                    if (a.alpha <= 0) { Auras.RemoveAt(i); continue; }
                }
                else a.alpha = Math.Min(1, a.alpha + dt * 5);
                if (v == null || v.destroyed) continue;
                double z = v.z + 0.01;
                var p = cam.Project(v.x, v.y, z, new ProjPoint());
                var q = cam.Project(v.x, v.y + 0.55, z, new ProjPoint());
                a.px = p.x; a.py = p.y;
                a.scaleX = (p.s * 0.95) / 128;
                a.scaleY = (Math.Max(1, p.y - q.y) * 1.72) / 128;
                a.hexRot = a.t * 0.9;
                a.hexAlpha = 0.8 + 0.2 * DetMath.Sin(a.t * 4);
                a.discAlpha = 0.42 + 0.1 * DetMath.Sin(a.t * 4);
            }
        }
    }
}
