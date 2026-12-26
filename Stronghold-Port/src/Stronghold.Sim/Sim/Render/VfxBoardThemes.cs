// Stronghold.Sim / Sim/Render/VfxBoardThemes.cs
//
// 逐行移植自 public/js/render/board3d/themes.js 的纯数据：3D 棋盘主题表（背景 / 环境光 mood / 主题图集与面矩形）、
// 主题 id 表与回退查询。贴图加载与材质留在渲染层。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class VfxBoardThemes
    {
        public const string DEFAULT_BOARD_THEME = "autochess";

        static List<object> Rect(double x, double y, double w, double h)
            => new List<object> { x, y, w, h };

        static Dictionary<string, object> D(params (string k, object v)[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (k, v) in kv) d[k] = v;
            return d;
        }

        static List<object> L(params object[] xs) => new List<object>(xs);

        /// <summary>辞岁行「天镜阁」的图集切块（Rect key → 矩形）。</summary>
        static Dictionary<string, object> SkymirrorR() => D(
            ("navy", Rect(0, 0, 128, 128)),
            ("dark", Rect(896, 384, 128, 128)),
            ("wood", Rect(790, 256, 100, 100)),
            ("grid", Rect(640, 448, 128, 128)),
            ("zige", Rect(896, 0, 128, 128)),
            ("shelf", Rect(0, 256, 128, 128)),
            ("brown", Rect(896, 258, 60, 60)));

        static Dictionary<string, object> SkymirrorSurfaces() => D(
            ("concrete", "navy"), ("concreteRailTL", "navy"), ("concreteRailT", "navy"), ("concreteRailL", "navy"),
            ("concreteStripe", "dark"), ("concreteArrow", "dark"), ("concreteRed", "zige"),
            ("hatch", "navy"), ("blockX", "navy"), ("lift", "shelf"), ("ringHatch", "zige"),
            ("slats", "dark"), ("mech", "dark"), ("steel", "navy"),
            ("plateL", "wood"), ("plateM", "wood"), ("plateR", "wood"), ("plateS", "wood"),
            ("padReinf", "navy"), ("padEquip", "grid"),
            ("goldSide", "dark"), ("graySide", "dark"), ("benchRail", "dark"), ("restPanel", "dark"),
            ("evacPanel", "dark"), ("pipePanel", "dark"), ("crateSide", "brown"), ("crateTop", "brown"));

        static Dictionary<string, object> SuilingR() => D(
            ("ground", Rect(636, 256, 80, 80)),
            ("redrock", Rect(128, 0, 128, 128)),
            ("mason", Rect(8, 196, 64, 64)),
            ("dark", Rect(16, 336, 60, 60)),
            ("panel", Rect(520, 200, 64, 64)));

        static Dictionary<string, object> SuilingSurfaces() => D(
            ("concrete", "ground"), ("concreteRailTL", "ground"), ("concreteRailT", "ground"), ("concreteRailL", "ground"),
            ("concreteStripe", "mason"), ("concreteArrow", "mason"), ("concreteRed", "redrock"),
            ("hatch", "panel"), ("lift", "mason"), ("ringHatch", "panel"),
            ("slats", "dark"), ("mech", "dark"), ("steel", "mason"),
            ("plateL", "mason"), ("plateM", "mason"), ("plateR", "mason"), ("plateS", "mason"),
            ("padReinf", "mason"), ("padEquip", "dark"),
            ("goldSide", "dark"), ("graySide", "dark"), ("benchRail", "dark"), ("restPanel", "dark"),
            ("evacPanel", "dark"), ("pipePanel", "dark"), ("crateSide", "redrock"), ("crateTop", "redrock"));

        /// <summary>Rect key → 面记录（`{src:'D', rect}`，同一块矩形按引用共享，与 JS 一致）。</summary>
        static Dictionary<string, object> ToSurfaces(Dictionary<string, object> rects, Dictionary<string, object> names)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in names)
                outp[kv.Key] = D(("src", "D"), ("rect", rects[(string)kv.Value]));
            return outp;
        }

        public static readonly List<string> BOARD_THEME_IDS =
            new List<string> { "autochess", "skymirror", "suilingcave" };

        public static readonly Dictionary<string, Dictionary<string, object>> BOARD_THEMES = BuildThemes();

        static Dictionary<string, Dictionary<string, object>> BuildThemes()
        {
            var skymirrorR = SkymirrorR();
            var suilingR = SuilingR();
            return new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["autochess"] = D(
                    ("bg", L("map/autochess", "TX_autochessi_BG")),
                    ("mood", null),
                    ("atlas", null)),
                ["skymirror"] = D(
                    ("bg", L("map/skymirror", "TX_SkyMirror_background")),
                    ("bgMesh", L("mesh/skymirror_bkg", "BG_SkyMirror")),
                    ("bgScene", "mesh/skymirror_scene"),
                    ("bgSceneScale", 2.0),
                    ("bgSceneRot", 3.0),
                    ("snow", true),
                    ("props", "props/skymirror"),
                    ("mood", D(
                        ("clear", (double)0x060a12), ("fog", (double)0x060a12),
                        ("hemiSky", (double)0xc6d4e6), ("hemiGround", (double)0x40495a),
                        ("bgColor", 1.0), ("keyIntensity", 6.4))),
                    ("atlas", D(
                        ("d", "TX_SkyMirror_D"), ("e", "TX_SkyMirror_E"),
                        ("n", "TX_SkyMirror_N_rgb"), ("r", "TX_SkyMirror_M_rough"),
                        ("fade", "TX_SkyMirror_Fade_D"), ("fadeE", "TX_SkyMirror_Fade_E"),
                        ("wood", L("TX_SkyMirror_Wood_D", 1024.0, 1024.0)),
                        ("woodTint", L(10.0, 8.0, 6.0)),
                        ("woodOn", L("blockX")),
                        ("common", "TX_SkyMirror_common_D"), ("commonE", "TX_SkyMirror_common_E"),
                        ("commonM", "TX_SkyMirror_common_M"),
                        ("sources", D(("D", D(("w", 1024.0), ("h", 1024.0))))),
                        ("surfaces", ToSurfaces(skymirrorR, SkymirrorSurfaces()))))),
                ["suilingcave"] = D(
                    ("bg", L("map/suilingcave", "TX_SuilingCave_BG")),
                    ("mood", D(
                        ("clear", (double)0x120c08), ("fog", (double)0x120c08),
                        ("hemiSky", (double)0xd9c3a8), ("hemiGround", (double)0x2a1d16),
                        ("bgColor", 0.9), ("keyIntensity", 3.1))),
                    ("atlas", D(
                        ("d", "TX_SuilingCave_D"), ("e", "TX_SuilingCave_E"),
                        ("n", "TX_SuilingCave_N_rgb"), ("r", "TX_SuilingCave_M_rough"),
                        ("common", "TX_SuilingCave_common_D"), ("commonE", "TX_SuilingCave_common_E"),
                        ("sources", D(("D", D(("w", 1024.0), ("h", 1024.0))))),
                        ("surfaces", ToSurfaces(suilingR, SuilingSurfaces()))))),
            };
        }

        static string KeyOf(object id)
        {
            if (id is string s) return s;
            if (id is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            if (id is bool b) return b ? "true" : "false";
            return null;
        }

        /// <summary>主题记录；未知 id 回退到默认主题。</summary>
        public static Dictionary<string, object> BoardTheme(object id)
        {
            var k = KeyOf(id);
            if (k != null && BOARD_THEMES.TryGetValue(k, out var t)) return t;
            return BOARD_THEMES[DEFAULT_BOARD_THEME];
        }
    }
}
