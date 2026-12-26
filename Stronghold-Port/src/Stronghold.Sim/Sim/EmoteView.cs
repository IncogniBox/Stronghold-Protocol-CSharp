// Stronghold.Sim / EmoteView.cs
//
// 逐行移植自 public/js/ui/emotes.js 的视图逻辑（纯部分）：CSS 注入、EmoteArt 的三种显示、气泡的时长 / 样式 /
// 无障碍标签、轮盘的翻页与发送门禁、按键与橡皮筋拖拽、按钮贴图选择。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EmoteView
    {
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static double JsRound(double v) => Math.Floor(v + 0.5);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>
        /// `<link rel="stylesheet" href=".../emotes.css">` 只注入一次（宿主页面没链时才做）。
        /// `querySelector` 对应 `doc.querySelector('link[rel="stylesheet"][href$="..."]')`；`appendLink(rel, href)` 建链。
        /// </summary>
        public static bool EnsureEmoteCss(bool hasHead, Func<string, bool> querySelector, Action<string, string> appendLink)
        {
            if (!hasHead || querySelector == null) return false;
            if (querySelector(EmoteWheel.EMOTE_CSS_HREF)) return false;
            appendLink?.Invoke("stylesheet", EmoteWheel.EMOTE_CSS_HREF);
            return true;
        }

        /// <summary>EmoteArt 画什么：有图 → image；认识 id 但清单还没到 → pending（空框）；否则中性字形。</summary>
        public static string ArtDisplay(string src, bool hasInfo, bool manifestsPending)
        {
            if (!string.IsNullOrEmpty(src)) return "image";
            return hasInfo && manifestsPending ? "pending" : "glyph";
        }

        /// <summary>气泡显示时长：至少 300ms；`Number(ttl) || 3000`。</summary>
        public static double BubbleLife(object ttl)
        {
            double n = TestDock.JsNumber(ttl);
            if (double.IsNaN(n) || n == 0) n = 3000;
            return Math.Max(300, n);
        }

        /// <summary>气泡的内联样式（`;` 连接，跳过假值）。</summary>
        public static string BubbleStyle(double life, double age, string bg)
        {
            var parts = new List<string> { "--ebubble-ttl:" + GameLogicShared.JsNum(life) + "ms" };
            if (age != 0) parts.Add("--ebubble-age:" + GameLogicShared.JsNum(JsRound(age)) + "ms");
            if (!string.IsNullOrEmpty(bg)) parts.Add("--ebubble-bg:url(\"" + bg + "\")");
            return string.Join(";", parts);
        }

        /// <summary>气泡的无障碍标签：认识的表情用它的 aria-label，否则「表情」；data-emote 是 id 或空串。</summary>
        public static Dictionary<string, object> BubbleA11y(object id)
        {
            var e = EmoteCatalog.EmoteInfo(id);
            return M("label", e != null ? I18n.T(e.label) : I18n.T("表情"),
                "dataEmote", e != null ? e.id : "");
        }

        /// <summary>
        /// 轮盘翻页（`go`）：夹进轮盘；与当前相同不动；否则方向 +1 / -1。
        /// 返回 `{changed, dir, page}`。
        /// </summary>
        public static Dictionary<string, object> GoPage(object current, object to, int themeCount)
        {
            double next = EmoteWheel.ClampPage(to, themeCount);
            double cur = TestDock.JsNumber(current);
            if (next == cur) return M("changed", false, "dir", 0d, "page", cur);
            return M("changed", true, "dir", next > cur ? 1d : -1d, "page", next);
        }

        /// <summary>
        /// 点表情的发送门禁：拖动后的那次点击只吞掉；冷却 / 禁用 / 未知表情都不发。
        /// 返回 `{swallow, send}`。
        /// </summary>
        public static Dictionary<string, object> SendGate(bool swallowClick, bool cooling, bool disabled,
            double cooldownLeft, bool hasEmote)
        {
            if (swallowClick) return M("swallow", true, "send", false);
            if (!hasEmote || cooling || disabled || cooldownLeft > 0)
                return M("swallow", false, "send", false);
            return M("swallow", false, "send", true);
        }

        /// <summary>
        /// 轮盘打开时的按键：带修饰键 / 在输入框里都不接管；← →（只认这两个）翻页（夹进轮盘，同页不算）。
        /// 返回 `{handled, changed, page}`。
        /// </summary>
        public static Dictionary<string, object> WheelKey(object keyObj, bool ctrl, bool meta, bool alt,
            bool inInput, object page, int themeCount)
        {
            if (ctrl || meta || alt || inInput) return M("handled", false, "changed", false, "page", null);
            string key = keyObj as string;
            if (key != "ArrowLeft" && key != "ArrowRight")
                return M("handled", false, "changed", false, "page", null);
            var go = GoPage(page, TestDock.JsNumber(page) + (key == "ArrowRight" ? 1d : -1d), themeCount);
            return M("handled", true, "changed", go["changed"], "page", go["page"]);
        }

        /// <summary>拖动位移：第一页往右 / 最后一页往左时橡皮筋（÷3）。</summary>
        public static double DragDx(double off, double page, int lastPage)
            => (off > 0 && page == 0) || (off < 0 && page == lastPage) ? off / 3 : off;

        /// <summary>超过 8px 才算拖动（否则是点击）。</summary>
        public static bool DragMoved(double off) => Math.Abs(off) >= EmoteWheel.DRAG_SLOP_PX;

        /// <summary>抬手翻几页：取消为 0，否则按 40px 阈值（已移植的 swipeStep）。</summary>
        public static double EndDragStep(double off, bool cancelled) => cancelled ? 0 : EmoteWheel.SwipeStep(off);

        /// <summary>交流按钮的贴图：禁用 / 冷却时用 disable 那张。</summary>
        public static string ButtonSprite(bool disabled, bool cooling)
            => disabled || cooling ? "emoji_btn_disable" : "emoji_btn";
    }
}
