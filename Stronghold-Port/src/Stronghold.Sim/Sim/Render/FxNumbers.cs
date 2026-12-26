// Stronghold.Sim / Render/FxNumbers.cs
//
// 逐行移植自 public/js/render/fx/numbers.js 的**排版逻辑**：伤害数字的合并（running total）、
// 每个单位最多几条、车道堆叠（_numSlotPx 的"现在和以后都不重叠"）、拥挤时缩短寿命、上下限、
// 淡出，以及官方式红字（固定抖动）。不搬 PIXI BitmapText，输出每条数字的屏幕盒/缩放/透明度/文本。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一条伤害数字的记录（numbers.js 的 t，去掉 BitmapText 本身）。</summary>
    public sealed class NumRec
    {
        public FxView unit;
        public string style;
        public double value, life, end, born, lastHit, pop;
        public bool big, fading, official;
        public double ox, oy;          // 相对锚点的屏幕偏移
        public double x0, y0, z0;      // 世界锚点（跟随单位）
        public double risePx;
        public double X, Y;            // 屏幕盒底边中心
        public double W, H;            // 屏盒尺寸
        public double S;               // 上次排版的每格像素
        public double Sc;              // 文本缩放
        public double fadeFrom, fadeT0;
        public string text;
        /// <summary>输出：每帧的缩放 / 透明度 / 可见（对应 BitmapText 的属性）。</summary>
        public double scale = 1, alpha = 1;
        public bool visible = true;
    }

    /// <summary>浮动标签（'!' / '+10'）。</summary>
    public sealed class LabelRec
    {
        public string text;
        public double x, y0, life, max, positionY, alpha = 1, scale = 1;
        /// <summary>`t.tint`（BitmapText 的整条字形乘色，含描边与阴影）。</summary>
        public double tint = 0xffffff;
    }

    public sealed class FxNumbers
    {
        public const int MAX_NUMBERS = 90;
        public const double NUM_RISE = 0.45;
        public const double NUM_RISE_T = 0.9;
        public const double NUM_LIFE = 0.9;
        public const double NUM_MAX_LIFE = 1.8;
        public const double NUM_FADE_T = 0.27;
        public const double NUM_LINE_EM = 0.95;
        public const int NUM_MAX_LINES = 5;
        public const double NUM_DIGIT_EM = 0.66;
        public const double NUM_POP = 1.35;
        public const double NUM_GAP_PX = 7;
        public const double NUM_MERGE_GAP = 0.3;
        public const int NUM_PER_TARGET = 4;
        public const int NUM_CROWD = 6;
        public static readonly double[] NUM_LANES = { 0, -1, 1, -2, 2 };

        /// <summary>[ASSUMED] 官方红字在模型上方随机范围：宽度（±0.35）与抬升范围。</summary>
        public const double OFFICIAL_JITTER_X = 0.7, OFFICIAL_LIFT_MIN = 0.15, OFFICIAL_LIFT_SPAN = 0.4;

        /// <summary>攻击会在目标周围溅射的子职业（numbers.js 的 SPLASH_SUBS）。</summary>
        public static readonly HashSet<string> SPLASH_SUBS = new HashSet<string>(StringComparer.Ordinal)
        {
            "aoesniper", "splashcaster", "bombarder", "fortress", "hammer",
        };

        public double Time;
        /// <summary>自适应负载档（0–3）；≥2 时同屏数字上限减半。</summary>
        public int Load;

        public readonly List<NumRec> Nums = new List<NumRec>();
        public readonly List<LabelRec> Labels = new List<LabelRec>();

        double _laidAt = double.NaN;
        ProjCamera _laidCam;
        double _laidKey;

        static double JsRound(double v) => Math.Floor(v + 0.5);

        static double OrZero(double v) => v == 0 || double.IsNaN(v) ? 0 : v;

        static double HeadTiles(FxView v)
            => v.headTiles.HasValue && v.headTiles.Value != 0 && !double.IsNaN(v.headTiles.Value) ? v.headTiles.Value : 1.2;

        /// <summary>24px 字体在每格 s 像素下的屏幕缩放。</summary>
        public static double NumScale(double s, bool big, string style)
            => FxLimits.Clamp(s / 115, 0.42, 1.05) * (big ? 1.35 : 1) * (style == "heal" ? 0.9 : 1);

        /// <summary>画出来的字符数（治疗带 '+'；MISS 四个字母）。</summary>
        public static int NumChars(double v, string style)
            => style == "miss" ? 4 : JsRound(v).ToString("0", System.Globalization.CultureInfo.InvariantCulture).Length
                + (style == "heal" ? 1 : 0);

        /// <summary>世界锚点（单位头顶上方 0.8 个画高）与每格像素。</summary>
        double BaseOf(FxView view, ProjCamera cam, out double ax, out double ay, out double s)
        {
            double baseZ = OrZero(view.z) + OrZero(view.hover) + HeadTiles(view) * 0.8;
            var a = cam.Project(view.x, view.y, baseZ, new ProjPoint());
            ax = a.x; ay = a.y;
            s = a.s > 0 ? a.s : 100;
            return baseZ;
        }

        /// <summary>
        /// 一条伤害 / 治疗数字（见文件头的排版规则）：
        /// 先尝试并入同单位同风格的 running total；否则在车道里找最矮的空位，满了就并/顶掉，拥挤则缩短寿命。
        /// </summary>
        public void Number(FxView view, double amount, string style, bool big, ProjCamera cam)
        {
            double n = JsRound(amount);
            if (!(n > 0) || view == null) return;
            double now = Time;
            double ax, ay, s;
            double baseZ = BaseOf(view, cam, out ax, out ay, out s);
            double pxPerZ = ay - cam.Project(view.x, view.y, baseZ + 1, new ProjPoint()).y;
            double risePx = NUM_RISE * (pxPerZ > 1e-3 ? pxPerZ : s * 0.5);
            LayoutNumsOnce(cam);

            // 1. 并入同单位同风格的 running total
            int mine = 0;
            NumRec youngest = null, oldest = null;
            foreach (var t in Nums)
            {
                if (!ReferenceEquals(t.unit, view) || t.fading || t.official) continue;
                mine++;
                if (oldest == null || t.born < oldest.born) oldest = t;
                if (t.style == style && (youngest == null || t.born > youngest.born)) youngest = t;
            }
            NumRec merge = youngest != null && now - youngest.lastHit < NUM_MERGE_GAP && youngest.life < NUM_RISE_T * 0.55
                ? youngest
                : (mine >= NUM_PER_TARGET && youngest != null ? youngest : null);
            if (merge != null && GrowFits(merge, n, big))
            {
                merge.value += n;
                merge.text = (style == "heal" ? "+" : "") + JsRound(merge.value).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                merge.pop = 1;
                merge.big = merge.big || big;
                merge.lastHit = now;
                merge.end = Math.Min(merge.life + NUM_LIFE * 0.75,
                    Math.Max(merge.end, merge.life + NUM_LIFE * 0.6));
                merge.end = Math.Min(merge.end, NUM_MAX_LIFE);
                SizeNum(merge);
                return;
            }
            if (mine >= NUM_PER_TARGET && oldest != null) FadeNum(oldest, 0.1);

            // 2. 车道里找空位
            double sc = NumScale(s, big, style);
            double w = NumChars(n, style) * NUM_DIGIT_EM * 24 * sc * NUM_POP + NUM_GAP_PX;
            double h = 24 * NUM_LINE_EM * sc * NUM_POP;
            double lane = Math.Max(w, 24 * NUM_DIGIT_EM * sc * 3.2) * 0.62;
            double bestCx = 0, bestCy = 0, bestLift = 0;
            bool hasBest = false;
            foreach (var k in NUM_LANES)
            {
                double cx = ax + k * lane;
                double cy = NumSlotPx(cx, ay, w, h, risePx);
                double lift = ay - cy;
                if (!hasBest || lift < bestLift - 0.5) { bestCx = cx; bestCy = cy; bestLift = lift; hasBest = true; }
                if (lift <= h * 1.2) break;              // 够低了：保留最近的车道
            }
            double cap = h * NUM_MAX_LINES;
            double ccx = bestCx, ccy = bestCy;
            if (ay - ccy > cap)
            {
                // 超出容量：能并进同单位最新的同风格总计就并，否则占用封顶位置并立刻清掉重叠的
                NumRec same = null;
                foreach (var t in Nums)
                    if (ReferenceEquals(t.unit, view) && t.style == style && !t.fading && (same == null || t.born > same.born)) same = t;
                if (same != null && GrowFits(same, n, big))
                {
                    same.value += n;
                    same.text = (style == "heal" ? "+" : "") + JsRound(same.value).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                    same.pop = 1;
                    same.big = same.big || big;
                    same.lastHit = now;
                    SizeNum(same);
                    return;
                }
                ccx = ax; ccy = ay - cap;
                for (int i = Nums.Count - 1; i >= 0; i--)
                {
                    var t = Nums[i];
                    if (Math.Abs(t.X - ccx) < (t.W + w) / 2 && t.Y > ccy - h && t.Y - t.H < ccy) Nums.RemoveAt(i);
                }
            }
            // 3. 拥挤：附近数字多 → 新数字寿命短
            int near = 0;
            foreach (var t in Nums)
                if (!t.fading && Math.Abs(t.X - ccx) < 150 && Math.Abs(t.Y - ccy) < 110) near++;
            double life = near >= NUM_CROWD ? NUM_LIFE * 0.62 : NUM_LIFE;
            int maxNums = Load >= 2 ? MAX_NUMBERS >> 1 : MAX_NUMBERS;
            while (Nums.Count >= maxNums) Nums.RemoveAt(0);

            var rec = new NumRec
            {
                unit = view, style = style, value = n, life = 0, end = life, born = now, lastHit = now,
                pop = 1, big = big, fading = false, official = false,
                ox = ccx - ax, oy = ccy - ay, x0 = view.x, y0 = view.y, z0 = baseZ, risePx = risePx,
                X = ccx, Y = ccy, W = w, H = h,
                text = (style == "heal" ? "+" : "") + n.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
            };
            Nums.Add(rec);
        }

        /// <summary>官方红字：整数（含 0）或黄色 MISS，不并入总计，位置带固定抖动。</summary>
        public void OfficialNumber(FxView view, double amount, string style, ProjCamera cam, double rand1, double rand2)
        {
            if (view == null) return;
            bool miss = style == "miss";
            double n = miss ? 0 : JsRound(amount);
            if (!miss && (double.IsNaN(n) || double.IsInfinity(n) || n < 0)) return;
            double now = Time;
            double ax, ay, s;
            double baseZ = BaseOf(view, cam, out ax, out ay, out s);
            double pxPerZ = ay - cam.Project(view.x, view.y, baseZ + 1, new ProjPoint()).y;
            double tile = pxPerZ > 1e-3 ? pxPerZ : s;
            double cx = ax + (rand1 - 0.5) * OFFICIAL_JITTER_X * tile;
            double cy = ay - (OFFICIAL_LIFT_MIN + rand2 * OFFICIAL_LIFT_SPAN) * tile;
            double sc = NumScale(s, false, style);
            double w = NumChars(n, style) * NUM_DIGIT_EM * 24 * sc * NUM_POP + NUM_GAP_PX;
            double h = 24 * NUM_LINE_EM * sc * NUM_POP;
            int maxNums = Load >= 2 ? MAX_NUMBERS >> 1 : MAX_NUMBERS;
            while (Nums.Count >= maxNums) Nums.RemoveAt(0);
            var rec = new NumRec
            {
                unit = view, style = style, value = n, life = 0, end = NUM_LIFE, born = now, lastHit = now,
                pop = 1, big = false, fading = false, official = true,
                ox = cx - ax, oy = cy - ay, x0 = view.x, y0 = view.y, z0 = baseZ,
                risePx = NUM_RISE * tile * 0.5, X = cx, Y = cy, W = w, H = h,
                text = miss ? "MISS" : n.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
            };
            Nums.Add(rec);
        }

        /// <summary>并大后的数字还放得下吗（和邻居重叠就不并，另起一条）。</summary>
        bool GrowFits(NumRec t, double add, bool big)
        {
            double sc = NumScale(t.S > 0 ? t.S : 100, t.big || big, t.style);
            double w = NumChars(t.value + add, t.style) * NUM_DIGIT_EM * 24 * sc * NUM_POP + NUM_GAP_PX;
            foreach (var o in Nums)
            {
                if (ReferenceEquals(o, t) || o.fading) continue;
                if (Math.Abs(o.X - t.X) < (o.W + w) / 2 && Math.Abs(o.Y - t.Y) < (o.H + t.H) / 2) return false;
            }
            return true;
        }

        /// <summary>以 x 为中心、w×h 的数字最低（屏幕 y 最大）的底边：现在和以后都不与活着的数字重叠。</summary>
        double NumSlotPx(double x, double y0, double w, double h, double risePx)
        {
            double y = y0;
            for (int pass = 0; pass <= Nums.Count; pass++)
            {
                bool moved = false;
                foreach (var t in Nums)
                {
                    if (t.fading && t.alpha < 0.3) continue;         // 几乎消失了
                    if (Math.Abs(t.X - x) >= (t.W + w) / 2) continue;
                    double top = t.Y - t.H, bottom = t.Y;
                    double risen = t.risePx * FxLimits.EaseOut(Math.Min(1, t.life / NUM_RISE_T));
                    if (y <= top) continue;                            // 完全在它上面
                    if (y - h >= bottom + risen) continue;             // 永远在它下面
                    y = top;
                    moved = true;
                }
                if (!moved) break;
            }
            return y;
        }

        /// <summary>重算所有数字的屏幕盒（位置、已升起量、尺寸）。</summary>
        void LayoutNums(ProjCamera cam)
        {
            foreach (var t in Nums)
            {
                var u = t.unit;
                if (u != null && !u.destroyed) { t.x0 = u.x; t.y0 = u.y; }
                var p = cam.Project(t.x0, t.y0, t.z0, new ProjPoint());
                t.S = p.s;
                double k = Math.Min(1, t.life / NUM_RISE_T);
                t.X = p.x + t.ox;
                t.Y = p.y + t.oy - t.risePx * FxLimits.EaseOut(k);
                SizeNum(t);
            }
            _laidAt = Time;
            _laidCam = cam;
            _laidKey = FxCamera.CamKey(cam);
        }

        /// <summary>同一帧 + 同一取景才复用排版（重 AoE 一帧几十跳不重复投影）。</summary>
        void LayoutNumsOnce(ProjCamera cam)
        {
            if (_laidAt == Time && ReferenceEquals(_laidCam, cam) && _laidKey == FxCamera.CamKey(cam)) return;
            LayoutNums(cam);
        }

        /// <summary>数字盒尺寸（按值、风格、pop 与上次排版的每格像素）。</summary>
        void SizeNum(NumRec t)
        {
            double sc = NumScale(t.S > 0 ? t.S : 100, t.big, t.style);
            double pop = 1 + t.pop * (NUM_POP - 1);
            t.W = NumChars(t.value, t.style) * NUM_DIGIT_EM * 24 * sc * pop + NUM_GAP_PX;
            t.H = 24 * NUM_LINE_EM * sc * pop;
            t.Sc = sc;
        }

        void FadeNum(NumRec t, double within)
        {
            if (t.fading) return;
            t.fading = true;
            t.fadeFrom = t.alpha;
            t.end = Math.Min(t.end, t.life + within);
            t.fadeT0 = t.life;
        }

        /// <summary>推进数字：寿命、pop 衰减、重排版、重叠让位、输出缩放/透明度。</summary>
        public void Update(double dt, ProjCamera cam)
        {
            for (int i = Nums.Count - 1; i >= 0; i--)
            {
                var t = Nums[i];
                t.life += dt;
                if (t.life >= t.end) { Nums.RemoveAt(i); continue; }
                t.pop = Math.Max(0, t.pop - dt * 6);
            }
            // 顺序保持（原实现用压缩写回，顺序不变）
            LayoutNums(cam);
            // 仍重叠的一对（单位互相走进去了）：老的那条让位
            var L = Nums;
            for (int i = 0; i < L.Count; i++)
            {
                var a = L[i];
                if (a.fading) continue;
                for (int j = i + 1; j < L.Count; j++)
                {
                    var b = L[j];
                    if (b.fading) continue;
                    if (Math.Abs(a.X - b.X) < (a.W + b.W) / 2 - NUM_GAP_PX * 0.5
                        && Math.Abs((a.Y - a.H / 2) - (b.Y - b.H / 2)) < (a.H + b.H) / 2 * 0.9)
                    {
                        FadeNum(a.born <= b.born ? a : b, 0.06);
                        if (a.fading) break;
                    }
                }
            }
            foreach (var t in L)
            {
                t.scale = t.Sc * (1 + t.pop * (NUM_POP - 1));
                double alpha = 1;
                double left = t.end - t.life;
                if (t.fading) alpha = t.fadeFrom * FxLimits.Clamp(left / Math.Max(0.01, t.end - t.fadeT0), 0, 1);
                else if (left < NUM_FADE_T) alpha = left / NUM_FADE_T;
                t.alpha = alpha;
                t.visible = true;
            }
        }

        /// <summary>屏幕点上的浮动标签（'!' / '+10'）。</summary>
        public void NumberAt(double x, double y, string label, double tint, double life = 0.8)
        {
            if (Labels.Count >= 24) Labels.RemoveAt(0);
            Labels.Add(new LabelRec { text = label, x = x, y0 = y, life = 0, max = life, positionY = y, tint = tint });
        }

        /// <summary>推进标签：上浮 22px（easeOut）、尾段淡出、出生弹一下。</summary>
        public void UpdateLabels(double dt)
        {
            for (int i = Labels.Count - 1; i >= 0; i--)
            {
                var l = Labels[i];
                l.life += dt;
                if (l.life >= l.max) { Labels.RemoveAt(i); continue; }
                double k = l.life / l.max;
                l.positionY = l.y0 - 22 * FxLimits.EaseOut(k);
                l.alpha = k > 0.6 ? 1 - (k - 0.6) / 0.4 : 1;
                l.scale = k < 0.12 ? 0.6 + (k / 0.12) * 0.5 : 1.1 - Math.Min(0.1, k - 0.12);
            }
        }
    }
}
