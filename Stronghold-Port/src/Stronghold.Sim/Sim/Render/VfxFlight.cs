// Stronghold.Sim / Render/VfxFlight.cs
//
// 逐行移植自 public/js/render/vfx/flight.js：官方投射物怎么飞（DESIGN §35.12）——
//   projectileParts(proj)   飞的效应 / HarpoonRenderer 的绳 / 连锁闪电的线 / 投射物类的 LIMITED life
//   paracurve(mv, hs, ht, dist, seed)  ParacurveMovement 的抛物线（起点高度 hs、终点 ht、地面距离 dist）
//   arcHeight(arc, k, ht)   飞行进度 k（0…1）处的高度（落点跟当前终点高度走）
//   wobble(mv, seed)        AmiyaS2Movement 的横向摆动 { amp, hz, phase }
// 纯函数。JS 里 `__parts` 的缓存只是省分配；这里每次算（无副作用），结果一致。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class VfxFlight
    {
        static readonly Regex ProjectileEnd = new Regex("Projectile$");

        static string Lc(object v) => v is string s && s.Length > 0 ? s.ToLowerInvariant() : null;

        /// <summary>JS 的 Number(v)：null → 0，空串 → 0，非数字串 → NaN。</summary>
        static double NumOf(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v == null) return 0;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                if (s.Trim().Length == 0) return 0;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            }
            return double.NaN;
        }

        static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        static double NumOr(object v, double fallback)
        {
            double n = NumOf(v);
            return Finite(n) ? n : fallback;
        }

        static Dictionary<string, object> Dict(object v) => v as Dictionary<string, object>;

        /// <summary>投射物按角色拆出的部件（缓存字段不参与）。</summary>
        public sealed class Parts
        {
            public string main, rope, chain;
            public double? life;
        }

        public static Parts ProjectileParts(Dictionary<string, object> proj)
        {
            var r = new Parts();
            if (proj == null) return r;
            Dictionary<string, object> own = null;
            var behaviours = proj.TryGetValue("behaviours", out var bv) && bv is List<object> bl ? bl : null;
            if (behaviours != null)
            {
                foreach (var raw in behaviours)
                {
                    if (!(raw is Dictionary<string, object> b)) continue;
                    var f = b.TryGetValue("fields", out var fv) ? Dict(fv) : null;
                    if (f == null || !(f.TryGetValue("_mainEffect", out var me) && me is string)) continue;
                    string cls = b.TryGetValue("class", out var cv) ? Convert.ToString(cv, CultureInfo.InvariantCulture) ?? "" : "";
                    if (cls == "HarpoonRenderer") { if (r.rope == null) r.rope = Lc(me); }
                    else if (cls == "ChainLightningEffectBehaviour") { if (r.chain == null) r.chain = Lc(me); }
                    else if (own == null && ProjectileEnd.IsMatch(cls)) own = b;
                }
            }
            string idxMain = Lc(proj.TryGetValue("main", out var mv) ? mv : null);
            r.main = own != null ? Lc(own["fields"] is Dictionary<string, object> of && of.TryGetValue("_mainEffect", out var ome) ? ome : null)
                : (idxMain != null && idxMain != r.rope && idxMain != r.chain ? idxMain : null);
            double ownLife = double.NaN;
            if (own != null && own.TryGetValue("fields", out var ofv) && ofv is Dictionary<string, object> ofd
                && NumOf(ofd.TryGetValue("_lifeTimeType", out var ltt) ? ltt : null) == 1)
                ownLife = NumOf(ofd.TryGetValue("_lifeTime", out var lt) ? lt : null);
            if (Finite(ownLife)) r.life = ownLife;
            else if (proj.TryGetValue("lifeTime", out var pl) && pl != null)
            {
                double n = NumOf(pl);
                r.life = Finite(n) ? n : (double?)null;
            }
            return r;
        }

        /// <summary>种子的确定性 0…1（ParacurveMovement 的随机高度 / 反向硬币）。</summary>
        public static double Unit01(int seed)
        {
            uint h = unchecked((uint)seed) ^ 0x9e3779b9u;
            h = unchecked((h ^ (h >> 16)) * 0x85ebca6bu);
            h = unchecked((h ^ (h >> 13)) * 0xc2b2ae35u);
            return (double)(h ^ (h >> 16)) / 4294967296.0;
        }

        /// <summary>ParacurveMovement 的抛物线参数；别的 movement class 返回 null。</summary>
        public sealed class Arc
        {
            public double h, hs;
            public bool inverse;

            /// <summary>输出形状（JS 的 { h, inverse, hs }）。</summary>
            public Dictionary<string, object> ToDict() => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["h"] = h, ["inverse"] = inverse, ["hs"] = hs,
            };
        }

        public static Arc Paracurve(Dictionary<string, object> mv, double hs, double ht, double dist, int seed = 0)
        {
            if (mv == null || !(mv.TryGetValue("class", out var cls) && Convert.ToString(cls, CultureInfo.InvariantCulture) == "ParacurveMovement"))
                return null;
            double h = Math.Max(0, NumOr(mv.TryGetValue("raiseHeight", out var rh) ? rh : null, 0));
            if (NumOf(mv.TryGetValue("useRandomHeight", out var urh) ? urh : null) == 1
                && mv.TryGetValue("randomHeightRange", out var rhr) && rhr is List<object> range)
            {
                double a = NumOr(range.Count > 0 ? range[0] : null, h);
                double b = NumOr(range.Count > 1 ? range[1] : null, h);
                h = Math.Max(0, a + (b - a) * Unit01(seed));
            }
            if (!(dist > NumOr(mv.TryGetValue("noRaiseHeightThreshold", out var nrt) ? nrt : null, 0))) h = 0;
            bool inverse = NumOf(mv.TryGetValue("randomInverseParacurve", out var rip) ? rip : null) == 1
                ? Unit01(unchecked(seed ^ 0x5bd1e995)) < 0.5
                : NumOf(mv.TryGetValue("inverseParacurve", out var ip) ? ip : null) == 1;
            return new Arc { h = h, inverse = inverse, hs = hs };
        }

        /// <summary>飞行进度 k 处的高度（越界夹到 0…1；落点按当前终点高度 ht）。</summary>
        public static double ArcHeight(Arc arc, double k, double ht)
        {
            double kk = k < 0 ? 0 : k > 1 ? 1 : k;
            double rh = Math.Sqrt(arc.h);
            double s = rh + Math.Sqrt(Math.Max(0, arc.hs + arc.h - ht));
            if (!(s > 0)) return arc.hs + (ht - arc.hs) * kk;
            double y = arc.inverse
                ? arc.hs + 2 * s * (rh - s) * kk + s * s * kk * kk
                : arc.hs + 2 * rh * s * kk - s * s * kk * kk;
            double y1 = arc.hs + 2 * rh * s - s * s;
            return y + (ht - y1) * kk;
        }

        /// <summary>AmiyaS2Movement 的横向摆动；别的 class 或零振幅返回 null。</summary>
        public sealed class WobbleRec
        {
            public double amp, hz, phase;

            public Dictionary<string, object> ToDict() => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["amp"] = amp, ["hz"] = hz, ["phase"] = phase,
            };
        }

        public static WobbleRec Wobble(Dictionary<string, object> mv, int seed = 0)
        {
            if (mv == null || !(mv.TryGetValue("class", out var cls) && Convert.ToString(cls, CultureInfo.InvariantCulture) == "AmiyaS2Movement"))
                return null;
            double amp = NumOf(mv.TryGetValue("yAnimateOffset", out var ao) ? ao : null);
            if (!Finite(amp)) amp = 0;
            double hz = NumOf(mv.TryGetValue("yAnimateSpeed", out var asp) ? asp : null);
            if (!Finite(hz)) hz = 0;
            if (amp == 0) return null;
            return new WobbleRec { amp = amp, hz = hz, phase = Unit01(seed) * Math.PI * 2 };
        }
    }
}
