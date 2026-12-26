// Stronghold.Sim / Format.cs
//
// 逐行移植自 public/js/ui/gameLogic/format.js：HUD 数字、状态字形、射程框、单位标记。
// （format.js 再导出的 UF 位在 Snapshot.UF。）
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Stronghold.Sim
{
    public static class Format
    {
        // ---- 状态 ------------------------------------------------------------------------------------

        /// <summary>状态 → 字形 + 文本 + 色调（research 06 §11.1）。</summary>
        public static readonly Dictionary<string, object> STATUS_META =
            new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["acting"] = M("dots", "行动中", "lo"),
                ["ready"] = M("check", "已就绪", "mint"),
                ["deciding"] = M("hourglass", "决策中", "gold"),
                ["combat"] = M("sword", "作战中", "orange"),
                ["done"] = M("check", "作战结束", "mint"),
                ["helping"] = M("shield", "联防中", "orange"),
                ["left"] = M("exit", "已离开", "red"),
                ["dead"] = M("close", "已淘汰", "red"),
            };

        static Dictionary<string, object> M(string glyph, string text, string tone) =>
            new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["glyph"] = glyph, ["text"] = text, ["tone"] = tone,
            };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>JS 的 Number(v)（无效 → NaN）。</summary>
        static double JsNumber(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : double.NaN;
            }
            return double.NaN;
        }

        /// <summary>JS 的 `Number.isFinite(v) ? v : null`（不做类型转换：字符串一律 null）。</summary>
        static object FiniteOrNull(object v)
            => v is double d && Finite(d) ? (object)d : null;

        /// <summary>缺键按 JS 的 undefined → NaN。</summary>
        static double NumProp(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? JsNumber(v) : double.NaN;

        // ---- 快照 / 战斗 HUD -------------------------------------------------------------------------

        /// <summary>b.snap 的 HUD 数字 { killed, resolved, total, dp, boss }（boss 为 { hp, max } 或 null）。</summary>
        public static Dictionary<string, object> SnapHud(Dictionary<string, object> snap)
        {
            if (!IsObj(snap)) return null;
            object boss = null;
            var sb = Get(snap, "boss") as Dictionary<string, object>;
            var bossHpRaw = Get(sb, "hp");
            if (sb != null && bossHpRaw is double bhd && Finite(bhd))
            {
                var maxRaw = sb.TryGetValue("max", out var mv) && mv != null ? mv : Get(sb, "maxHp");
                boss = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hp"] = bossHpRaw,
                    ["max"] = FiniteOrNull(maxRaw),
                };
            }
            var killed = FiniteOrNull(Get(snap, "killed"));
            var resolved = FiniteOrNull(Get(snap, "resolved")) ?? killed;
            // 颂乐人偶的共享 Fever 条（JS 端在 snap.fever 缺失时写 null）。
            object fever = null;
            if (Get(snap, "fever") is Dictionary<string, object> sf)
            {
                double fmax = NumProp(sf, "max");
                if (Finite(fmax) && fmax > 0)
                    fever = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["v"] = FiniteOrNull(Get(sf, "v")) ?? 0.0,
                        ["max"] = fmax,
                        ["active"] = Json.Truthy(Get(sf, "active")),
                        ["full"] = Json.Truthy(Get(sf, "full")),
                        ["notes"] = FiniteOrNull(Get(sf, "notes")),
                    };
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killed"] = killed,
                ["resolved"] = resolved,
                ["total"] = FiniteOrNull(Get(snap, "total")),
                ["dp"] = FiniteOrNull(Get(snap, "dp")),
                ["boss"] = boss,
                ["fever"] = fever,
            };
        }

        /// <summary>Boss 血量比例 0..1（未知 → null）。</summary>
        public static double? BossFrac(Dictionary<string, object> bossHp)
        {
            if (!IsObj(bossHp)) return null;
            var hpd = bossHp as Dictionary<string, object>;
            double hp = NumProp(hpd, "hp");
            var maxRaw = hpd.TryGetValue("max", out var mv) && mv != null ? mv : (hpd.TryGetValue("maxHp", out var mh) ? mh : null);
            double max = JsNumber(maxRaw);
            if (!Finite(hp) || !Finite(max) || max <= 0) return null;
            return GameLogicShared.Clamp(hp / max, 0, 1);
        }

        /// <summary>Boss 血条的百分比文本（10% 起整数，以下一位小数，0–0.05% 记 "<0.1%"）。</summary>
        public static string BossPctText(double? frac)
        {
            if (frac == null || !Finite(frac.Value)) return null;
            double pct = GameLogicShared.Clamp(frac.Value, 0, 1) * 100;
            if (pct >= 10) return JsToFixed(pct, 0) + "%";
            if (pct > 0 && pct < 0.05) return "<0.1%";
            return JsToFixed(pct, 1) + "%";
        }

        /// <summary>快照单位元组是否带某位标记。</summary>
        public static bool HasFlag(object flags, int bit) => (ToInt32(flags) & bit) != 0;

        /// <summary>JS 的 `v | 0`（ToInt32）。</summary>
        static int ToInt32(object v)
        {
            double d = JsNumber(v);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            double t = d < 0 ? Math.Ceiling(d) : Math.Floor(d);
            double m = t - Math.Floor(t / 4294967296.0) * 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return unchecked((int)(long)m);
        }

        // ---- 数值 ------------------------------------------------------------------------------------

        /// <summary>攻击间隔（秒）：bat × 100 / aspd。</summary>
        public static double? AttackInterval(object bat, object aspd = null)
        {
            double b = JsNumber(bat);
            double a = JsNumber(aspd) > 0 ? JsNumber(aspd) : 100;
            if (!Finite(b) || b <= 0) return null;
            return b * 100 / a;
        }

        /// <summary>紧凑数字：12345 → '12,345'；1.5e6 → '150万'（中文按 10⁴ / 10⁸ 分档）。</summary>
        public static string FmtNum(object v)
        {
            double n = JsNumber(v);
            if (!Finite(n)) return "—";
            double abs = Math.Abs(n);
            if (abs >= 1e8) return JsToFixed(n / 1e8, n >= 1e9 ? 0 : 1) + "亿";
            if (abs >= 1e5) return JsToFixed(n / 1e4, n >= 1e6 ? 0 : 1) + "万";
            return GroupThousands(Math.Floor(n + 0.5));
        }

        /// <summary>JS 的 Number.prototype.toFixed（取最近的 n；恰好等距远离零，和 V8 一致）。</summary>
        public static string JsToFixed(double x, int digits)
        {
            if (double.IsNaN(x)) return "NaN";
            if (double.IsInfinity(x)) return x > 0 ? "Infinity" : "-Infinity";
            if (Math.Abs(x) >= 1e21) return GameLogicShared.JsNum(x);
            // .NET 的 F 格式按精确二进制值取最近（与 JS 一致），只有恰好等距时取偶数；
            // V8 的 toFixed 等距时远离零 —— 先按 F 格式化，等距时再用精确整数重算。
            string s = x.ToString("F" + digits, CultureInfo.InvariantCulture);
            if (!ExactDecimalTie(x, digits)) return s;
            return AwayFromZero(x, digits);
        }

        /// <summary>`x * 10^digits` 是否恰好是「整数 + 0.5」（精确判定，不靠乘法近似）。</summary>
        static bool ExactDecimalTie(double x, int digits)
        {
            double ax = Math.Abs(x);
            if (ax == 0 || double.IsNaN(ax) || double.IsInfinity(ax)) return false;
            long bits = BitConverter.DoubleToInt64Bits(ax);
            int exp = (int)((bits >> 52) & 0x7FF);
            long frac = bits & 0xFFFFFFFFFFFFFL;
            long m;
            int e;
            if (exp == 0) { m = frac; e = -1074; }
            else { m = frac | (1L << 52); e = exp - 1075; }
            if (m == 0) return false;
            var big = new System.Numerics.BigInteger(m);
            for (int i = 0; i < digits; i++) big *= 10;
            int shift = e + 1;                       // 2 * 10^d * x = m·10^d·2^(e+1)
            if (shift >= 0) return !(big << shift).IsEven;
            int k = -shift;
            if (big < (System.Numerics.BigInteger.One << k)) return false;
            return (big & ((System.Numerics.BigInteger.One << k) - 1)).IsZero && !(big >> k).IsEven;
        }

        /// <summary>等距时远离零的结果：|x|·10^d = N + 0.5 → 取 N + 1。</summary>
        static string AwayFromZero(double x, int digits)
        {
            double ax = Math.Abs(x);
            long bits = BitConverter.DoubleToInt64Bits(ax);
            int exp = (int)((bits >> 52) & 0x7FF);
            long frac = bits & 0xFFFFFFFFFFFFFL;
            long m = exp == 0 ? frac : frac | (1L << 52);
            int e = exp == 0 ? -1074 : exp - 1075;
            var big = new System.Numerics.BigInteger(m);
            for (int i = 0; i < digits; i++) big *= 10;
            int shift = e + 1;
            var a = shift >= 0 ? big << shift : big >> (-shift);   // 2N+1
            var n = (a + 1) / 2;
            string ds = n.ToString(CultureInfo.InvariantCulture);
            string outp;
            if (digits == 0) outp = ds;
            else
            {
                if (ds.Length <= digits) ds = new string('0', digits + 1 - ds.Length) + ds;
                outp = ds.Substring(0, ds.Length - digits) + "." + ds.Substring(ds.Length - digits);
            }
            return x < 0 ? "-" + outp : outp;
        }

        /// <summary>Math.round 后的 toLocaleString('en-US')：千分位。</summary>
        static string GroupThousands(double v)
        {
            bool neg = v < 0;
            long n = (long)Math.Abs(v);
            var sb = new StringBuilder();
            foreach (var c in n.ToString(CultureInfo.InvariantCulture)) sb.Append(c);
            var s = sb.ToString();
            var outSb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && (s.Length - i) % 3 == 0) outSb.Append(',');
                outSb.Append(s[i]);
            }
            return (neg ? "-" : "") + outSb;
        }

        // ---- 射程框 ------------------------------------------------------------------------------------

        /// <summary>射程格的外框 + 格子集合（总含自身格 [0,0]）；mirror 翻转列。</summary>
        public static Dictionary<string, object> RangeGridBox(List<object> grid, bool mirror = false)
        {
            var cells = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            double minR = 0, maxR = 0, minC = 0, maxC = 0;
            foreach (var gRaw in grid ?? new List<object>())
            {
                if (!(gRaw is List<object> g) || g.Count < 2) continue;
                double r = JsNumber(g[0]);
                double c0 = JsNumber(g[1]);
                if (!Finite(r) || !Finite(c0)) continue;
                double c = mirror ? -c0 : c0;
                var key = GameLogicShared.TileKey(r, c);
                if (seen.Add(key)) cells.Add(key);
                minR = Math.Min(minR, r); maxR = Math.Max(maxR, r);
                minC = Math.Min(minC, c); maxC = Math.Max(maxC, c);
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rows"] = maxR - minR + 1,
                ["cols"] = maxC - minC + 1,
                ["r0"] = maxR,
                ["c0"] = minC,
                ["cells"] = cells,
                ["self"] = new List<object> { 0.0, 0.0 },
            };
        }
    }
}
