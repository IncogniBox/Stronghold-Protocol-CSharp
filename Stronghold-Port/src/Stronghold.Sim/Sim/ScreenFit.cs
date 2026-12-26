// Stronghold.Sim / ScreenFit.cs
//
// 逐行移植自 public/js/ui/screenFit.js 的纯逻辑：异形屏适配的四个像素偏移（内侧为正）与 0–100 滑杆的换算。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ScreenFit
    {
        public static readonly string[] FIT_SIDES = { "l", "r", "t", "b" };
        public const double FIT_MIN = -100;
        public const double FIT_MAX = 100;
        public const double MID = 50;
        public const double PX_PER_STEP = 2;
        /// <summary>界面大小：设计尺寸的百分比（75–100，5% 一档）。</summary>
        public const double UI_MIN = 75;
        public const double UI_MAX = 100;
        public const double UI_STEP = 5;

        static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        static double Num(object v)
        {
            if (v is double d) return d;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            if (v is bool b) return b ? 1 : 0;
            return double.NaN;
        }

        /// <summary>成员取值：缺键 = undefined → NaN；键存在但为 null 按 JS 的 Number(null) → 0。</summary>
        static double Member(Dictionary<string, object> d, string k)
        {
            if (d == null || !d.TryGetValue(k, out var v)) return double.NaN;
            return v == null ? 0 : Num(v);
        }

        /// <summary>界面大小百分比 → 75..100 且按 5% 取整（非法或旧存档 → 100）。</summary>
        public static double SanitizeUi(object v)
        {
            object n = v is string s && s.Trim().Length > 0 ? (double.TryParse(s.Trim(),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p)
                ? p : double.NaN) : v;
            if (!(n is double d) || !IsFinite(d)) return 100;
            return Math.Min(UI_MAX, Math.Max(UI_MIN, Math.Floor(d / UI_STEP + 0.5) * UI_STEP));
        }

        /// <summary>存下来的值 → 四个整数像素偏移（-100..100）与界面大小 `ui`，其余一律 0 / 100。</summary>
        public static Dictionary<string, object> SanitizeFit(object v)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in FIT_SIDES) outp[k] = 0.0;
            outp["ui"] = 100.0;
            if (!(v is Dictionary<string, object> d) && !(v is List<object>)) return outp;
            var obj = v as Dictionary<string, object>;
            foreach (var k in FIT_SIDES)
            {
                double n = Math.Floor(Member(obj, k) + 0.5); // Math.round
                outp[k] = IsFinite(n) ? Math.Min(FIT_MAX, Math.Max(FIT_MIN, n)) : 0.0;
            }
            outp["ui"] = SanitizeUi(obj != null && obj.TryGetValue("ui", out var uv) ? uv : null);
            return outp;
        }

        /// <summary>像素偏移 → 滑杆读数 0–100（null 按 JS 的 Number(null) → 0）。</summary>
        public static double SliderOf(object px)
            => Math.Floor(MID + (px == null ? 0 : Num(px)) / PX_PER_STEP + 0.5);

        /// <summary>滑杆读数 → 像素偏移（null 按 JS 的 Number(null) → 0）。</summary>
        public static double PxOf(object v) => ((v == null ? 0 : Num(v)) - MID) * PX_PER_STEP;
    }
}
