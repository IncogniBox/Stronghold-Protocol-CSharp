// Stronghold.Sim / Render/FxCamera.cs
//
// 逐行移植自 public/js/render/fx/camera.js：射击高度（SHOT_HEIGHT）、经由相机解出的世界高度
// （bodyZ）、脚下高度（feetZ）与相机取景指纹（camKey）。
// 表现层只读，不参与模拟。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>表现层视野里的一个单位快照（对应 JS 的 view 对象，只取 fx 用到的字段）。</summary>
    public sealed class FxView
    {
        public int id;
        public double x, y;
        public double z, hover;
        /// <summary>画出的模型高度（格）；null 时按 1.2。</summary>
        public double? headTiles;
        public double maxHp;
        public bool destroyed;
        public bool? alive = true;
        /// <summary>朝向（1 = 右，-1 = 左）；0/NaN 按 1。</summary>
        public double? facing;
        /// <summary>快照单位标记位（shared/constants UF，SKILL = 16）。</summary>
        public int flags;
        /// <summary>是否敌人（光束颜色用）。</summary>
        public bool isEnemy;
    }

    public static class FxCamera
    {
        /// <summary>射击点相对模型画高（自脚下）的比例：launch ≈ 手，aim ≈ 胸口。</summary>
        public static readonly Dictionary<string, double> SHOT_HEIGHT = new Dictionary<string, double>
        {
            ["launch"] = 0.45, ["aim"] = 0.5,
        };

        /// <summary>单位画高（格）：_headTiles，缺省 1.2（JS 的 `||`：0 / NaN 也回落）。</summary>
        static double HeadTiles(FxView v)
            => v.headTiles.HasValue && v.headTiles.Value != 0 && !double.IsNaN(v.headTiles.Value) ? v.headTiles.Value : 1.2;

        /// <summary>JS 的 `x || 0`：0 / NaN 都当 0。</summary>
        static double OrZero(double v) => v == 0 || double.IsNaN(v) ? 0 : v;

        /// <summary>单位脚下之上 frac 比例处的世界高度（SHOT_HEIGHT），经相机把屏幕像素解成世界高度。</summary>
        public static double BodyZ(ProjCamera cam, FxView v, double frac)
        {
            double z0 = OrZero(v.z) + OrZero(v.hover);
            double h = HeadTiles(v) * frac;
            if (cam == null) return z0 + h;
            double dz = cam.LiftFor(v.x, v.y, z0, h * cam.ScaleAt(v.x, v.y, z0));
            return double.IsNaN(dz) || double.IsInfinity(dz) ? z0 + h : z0 + dz;
        }

        /// <summary>脚上方一点的世界高度（炮弹落点）。</summary>
        public static double FeetZ(FxView v) => OrZero(v.z) + OrZero(v.hover) + 0.2;

        /// <summary>单位画高 frac 比例处的屏幕点（光束、炮口）：先投影脚点，再按画高上移像素。</summary>
        public static ProjPoint BodyPt(ProjCamera cam, FxView v, double frac, ProjPoint outp = null)
        {
            var p = cam.Project(v.x, v.y, OrZero(v.z) + OrZero(v.hover), outp);
            p.y -= HeadTiles(v) * frac * p.s;
            return p;
        }

        /// <summary>单位胸口（光束/命中点）：世界高度 = z + hover + 0.45×画高（画高缺失时按 0.5）。</summary>
        public static ProjPoint Chest(ProjCamera cam, FxView v, ProjPoint outp = null)
        {
            double h = v.headTiles.HasValue && v.headTiles.Value != 0 && !double.IsNaN(v.headTiles.Value)
                ? v.headTiles.Value * 0.45 : 0.5;
            return cam.Project(v.x, v.y, OrZero(v.z) + OrZero(v.hover) + h, outp);
        }

        /// <summary>相机取景指纹（伤害数字布局缓存只在它不变时复用）。</summary>
        public static double CamKey(ProjCamera c)
            => c == null ? 0 : c.tx + c.ty * 1e3 + c.tz * 1e6 + c.tilt * 7.13 + c.dist * 1e4 + c.scale * 3.7e-2 + c.cx * 1.1e-5 + c.cy * 1.3e-8;
    }
}
