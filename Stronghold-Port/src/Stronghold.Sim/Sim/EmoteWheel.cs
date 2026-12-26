// Stronghold.Sim / EmoteWheel.cs
//
// 逐行移植自 public/js/ui/emotes.js 的纯助手：翻页下标（clampPage）、滑动翻页（swipeStep）、滚轮距离
//（wheelDelta）、一次手势最多翻一页（wheelStep）、交流按钮的冷却（cooldownLeft）、气泡已播放的时长（bubbleAge）、
// 主题下标（themeIndex / lastThemeIndex）与常量。主题表由宿主给出。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class EmoteWheel
    {
        public const string EMOTE_CSS_HREF = "/css/emotes.css";
        public const double WHEEL_STEP_PX = 60;
        public const double WHEEL_GAP_MS = 180;
        public const double SWIPE_PX = 40;
        public const double DRAG_SLOP_PX = 8;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static double Num(object v) => TestDock.JsNumber(v);

        static double NumOr0(object v)
        {
            double n = Num(v);
            return double.IsNaN(n) ? 0 : n;
        }

        /// <summary>把翻页下标夹进轮盘（NaN → 0）。</summary>
        public static double ClampPage(object i, int themeCount)
        {
            double n = Num(i);
            double v = double.IsNaN(n) ? 0 : Math.Truncate(n);
            return Math.Max(0, Math.Min(themeCount - 1, v));
        }

        /// <summary>横向拖动结束后翻几页：-1 上一页 / +1 下一页 / 0 不动（负数 = 向左 = 下一页）。</summary>
        public static double SwipeStep(object dx, double threshold = SWIPE_PX)
        {
            double d = Num(dx);
            if (d <= -threshold) return 1;
            if (d >= threshold) return -1;
            return 0;
        }

        /// <summary>滚轮事件沿翻页器走的距离（以绝对值大的一轴为准，行 / 页换算成像素）。</summary>
        public static double WheelDelta(Dictionary<string, object> e, double pagePx = 300)
        {
            double x = NumOr0(Get(e, "deltaX"));
            double y = NumOr0(Get(e, "deltaY"));
            double d = Math.Abs(x) >= Math.Abs(y) ? x : y;
            object mode = Get(e, "deltaMode");
            double unit = Equals(mode, 1d) ? 16 : Equals(mode, 2d) ? pagePx : 1;
            return d * unit;
        }

        /// <summary>
        /// 滚轮翻页（一次手势最多一页）：相隔不足 WHEEL_GAP_MS 的滚轮事件算同一手势；已翻过页的手势不再动作。
        /// `acc` 需要 x / t / spent 三个键，原地更新。
        /// </summary>
        public static double WheelStep(Dictionary<string, object> acc, object dObj, object nowObj)
        {
            double d = Num(dObj), now = Num(nowObj);
            double t = Num(Get(acc, "t"));
            bool spent = Json.Truthy(Get(acc, "spent"));
            if (!(now - t < WHEEL_GAP_MS) || now < t)
            {
                acc["x"] = 0d;
                acc["spent"] = false;
                spent = false;
            }
            acc["t"] = now;
            if (spent || double.IsNaN(d) || d == 0) return 0;
            double x = NumOr0(Get(acc, "x")) + d;
            acc["x"] = x;
            if (Math.Abs(x) < WHEEL_STEP_PX) return 0;
            acc["spent"] = true;
            return x > 0 ? 1 : -1;
        }

        /// <summary>交流按钮的冷却剩余（时钟倒退不锁按钮）。</summary>
        public static double CooldownLeft(object sentAt, object now, double cooldownMs)
        {
            double left = JsNumber(sentAt) + cooldownMs - JsNumber(now);
            return left > 0 && left <= cooldownMs ? left : 0;
        }

        /// <summary>JS 的 Number(v)：null → 0，缺失（本方法的 null 也算）→ 0。</summary>
        static double JsNumber(object v) => v == null ? 0 : Num(v);

        /// <summary>气泡已播放的时长（未知的到达时间给 0，最多 ttl）。</summary>
        public static double BubbleAge(object at, object now, double ttl)
        {
            double a = Num(at), n = Num(now);
            bool finite = !double.IsNaN(a) && !double.IsInfinity(a) && !double.IsNaN(n) && !double.IsInfinity(n);
            double age = finite ? n - a : 0;
            return age > 0 ? Math.Min(age, Math.Max(0, ttl)) : 0;
        }

        /// <summary>主题在轮盘里的下标（找不到 0）。</summary>
        public static double ThemeIndex(object themeId, IList<object> themeIds)
        {
            if (themeIds != null)
            {
                for (int i = 0; i < themeIds.Count; i++)
                    if (Equals(themeIds[i], themeId)) return i;
            }
            return 0;
        }

        /// <summary>轮盘打开时停在哪一页：上次发出表情的主题（字符串），否则第一页。</summary>
        public static double LastThemeIndex(object stored, IList<object> themeIds)
            => stored is string s ? ThemeIndex(s, themeIds) : 0;
    }
}
