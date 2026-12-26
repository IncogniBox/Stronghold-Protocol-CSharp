// Stronghold.Sim / Render/FxFonts.cs
//
// 逐行移植自原工程 public/js/render/fx/fonts.js：伤害数字的**位图字体规格**（每页一次，失败也标记已就绪）。
// JS 用 PIXI.BitmapFont.from(name, opts, extra) 现场光栅化；这里只落地「传给光栅化器的那份规格」——
// 字体族回退链、44px / 700、fill + fillGradientStops、7px 描边、阴影四参数、字符集（miss 字体多一个 MISS）、
// resolution 2 / padding 6。真正的纹理生成属于宿主（Unity 侧尚未接，见 HANDOFF「未做」7）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim.Render
{
    public static class FxFonts
    {
        public static readonly List<string> FAMILIES = new List<string>
        {
            "Bender", "Oxanium", "Rajdhani", "Arial Black", "sans-serif",
        };
        public const double FONT_SIZE = 44;
        public const string FONT_WEIGHT = "700";
        public const double STROKE_THICKNESS = 7;
        public const string SHADOW_COLOR = "#000000";
        public const double SHADOW_ALPHA = 0.45;
        public const double SHADOW_DISTANCE = 2;
        public const double SHADOW_BLUR = 2;
        public const double RESOLUTION = 2;
        public const double PADDING = 6;

        static bool _ready;

        /// <summary>`ensureDamageFonts()`：按 `DMG_STYLE` 的插入顺序逐条交给光栅化器，只做一次。</summary>
        public static void Ensure(Action<string, Dictionary<string, object>, Dictionary<string, object>> from,
            Action<string> warn = null)
        {
            if (_ready) return;
            foreach (var kv in Style.DMG_STYLE)
            {
                try { from(kv.Value.font, Opts(kv.Value), Extra(kv.Value.font)); }
                catch (Exception err) { warn?.Invoke("[fx] bitmap font " + kv.Value.font + " " + err.Message); }
            }
            _ready = true;
        }

        /// <summary>测试 / 热重载用：忘掉「已就绪」。</summary>
        public static void Reset() => _ready = false;

        /// <summary>`{ fontFamily, fontSize, fontWeight, fill, fillGradientStops, stroke, strokeThickness, dropShadow… }`。</summary>
        public static Dictionary<string, object> Opts(DmgStyle st)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fontFamily"] = new List<object>(FAMILIES),
                ["fontSize"] = FONT_SIZE,
                ["fontWeight"] = FONT_WEIGHT,
                ["fill"] = st.fill,
                ["fillGradientStops"] = new List<object> { 0.25, 1.0 },
                ["stroke"] = st.stroke,
                ["strokeThickness"] = STROKE_THICKNESS,
                ["dropShadow"] = true,
                ["dropShadowColor"] = SHADOW_COLOR,
                ["dropShadowAlpha"] = SHADOW_ALPHA,
                ["dropShadowDistance"] = SHADOW_DISTANCE,
                ["dropShadowBlur"] = SHADOW_BLUR,
            };
            return outp;
        }

        /// <summary>`{ chars, resolution, padding }`：0.4 所有字体共用同一字符集。</summary>
        public static Dictionary<string, object> Extra(string font)
        {
            var chars = new List<object> { new List<object> { "0", "9" }, "+-−×!. COSTPMI" };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["chars"] = chars, ["resolution"] = RESOLUTION, ["padding"] = PADDING,
            };
        }
    }
}
