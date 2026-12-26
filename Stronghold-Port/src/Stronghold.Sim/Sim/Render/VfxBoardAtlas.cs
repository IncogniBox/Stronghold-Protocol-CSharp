// Stronghold.Sim / Sim/Render/VfxBoardAtlas.cs
//
// 逐行移植自 public/js/render/board3d/atlas.js 的纯数据与 UV 数学：官方棋盘贴图 atlas 的区域表
// （SOURCES / SURFACES）、tiles.json `board3d` 覆盖与校验（cleanSurface / resolveUvTable）、
// 四角 UV（surfaceUV）、侧面裁切（sideRect）、颜色 tint（tintRgb）。three.js 采样留在渲染层。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    /// <summary>一个贴图来源的像素尺寸（SOURCES）。</summary>
    public sealed class BoardSource
    {
        public double w, h;
    }

    /// <summary>atlas 里的一块面（重建 JS 的冻结对象；null 表示 tiles.json 里非法的一条）。</summary>
    public sealed class BoardSurface
    {
        public string src;
        public double[] rect = new double[4];
        public int rot;
        public bool flipX;
        public string tint;
        /// <summary>若干键在原对象里是否出现过（JS 对象只写给出的键）。</summary>
        public bool hasRot, hasFlipX, hasTint;
    }

    public static class VfxBoardAtlas
    {
        public static readonly Dictionary<string, BoardSource> SOURCES =
            new Dictionary<string, BoardSource>(StringComparer.Ordinal)
            {
                ["D"] = new BoardSource { w = 2048, h = 2048 },
                ["common"] = new BoardSource { w = 1024, h = 1024 },
            };

        static BoardSurface S(string src, double x, double y, double w, double h,
            int rot = 0, bool hasRot = false, bool flipX = false, bool hasFlipX = false,
            string tint = null)
            => new BoardSurface
            {
                src = src, rect = new[] { x, y, w, h }, rot = rot, hasRot = hasRot,
                flipX = flipX, hasFlipX = hasFlipX, tint = tint, hasTint = tint != null,
            };

        /// <summary>Surface → atlas 区域（与 atlas.js 同名）。</summary>
        public static readonly Dictionary<string, BoardSurface> SURFACES = BuildSurfaces();

        static Dictionary<string, BoardSurface> BuildSurfaces()
        {
            var d = new Dictionary<string, BoardSurface>(StringComparer.Ordinal)
            {
                // floors
                ["concrete"] = S("D", 256, 512, 256, 256),
                ["concreteRailTL"] = S("D", 0, 256, 256, 256),
                ["concreteRailT"] = S("D", 256, 256, 256, 256),
                ["concreteRailL"] = S("D", 0, 512, 256, 256),
                ["concreteStripe"] = S("D", 512, 256, 256, 256),
                ["concreteArrow"] = S("D", 768, 256, 256, 256),
                ["concreteRed"] = S("D", 768, 512, 256, 256),
                ["hatch"] = S("D", 549, 1787, 255, 256),
                ["lift"] = S("D", 804, 1790, 234, 234),
                ["ringHatch"] = S("D", 1290, 1400, 190, 190),
                ["slats"] = S("D", 1036, 480, 404, 216),
                ["mech"] = S("D", 1088, 708, 356, 310),
                ["steel"] = S("D", 12, 776, 196, 196),
                // high ground
                ["plateL"] = S("D", 0, 0, 256, 256),
                ["plateM"] = S("D", 256, 0, 256, 256),
                ["plateR"] = S("D", 512, 0, 256, 256),
                ["plateS"] = S("D", 768, 0, 256, 256),
                // bench pads
                ["padReinf"] = S("D", 0, 1024, 512, 512),
                ["padEquip"] = S("D", 512, 1024, 512, 512),
                // side panels
                ["goldSide"] = S("D", 0, 1664, 272, 384),
                ["graySide"] = S("D", 272, 1664, 272, 384),
                ["benchRail"] = S("D", 0, 1538, 512, 98),
                ["restPanel"] = S("D", 0, 768, 512, 208),
                ["evacPanel"] = S("D", 512, 768, 256, 208),
                ["pipePanel"] = S("D", 544, 1540, 480, 244),
                // devices
                ["crateSide"] = S("D", 1087, 1938, 134, 108),
                ["crateTop"] = S("D", 1222, 1938, 134, 108, 90, true),
                // common atlas plates
                ["hazardX"] = S("common", 2, 2, 250, 248),
                ["heal"] = S("common", 264, 2, 256, 250),
                ["shield"] = S("common", 538, 2, 256, 250),
                ["target"] = S("common", 2, 262, 250, 250),
                ["blast"] = S("common", 538, 262, 250, 250),
                ["enemyMark"] = S("common", 792, 258, 232, 262),
                ["fast"] = S("common", 2, 520, 250, 250),
                ["arrowUp"] = S("common", 508, 762, 244, 244),
                ["arrowDown"] = S("common", 776, 762, 244, 244),
            };
            return d;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>JS 的 `Number(v)`（tiles.json 里的 rect 值会被这样转一次）。</summary>
        static double JsNumber(object v)
        {
            switch (v)
            {
                case null: return 0;
                case bool b: return b ? 1 : 0;
                case double d: return d;
                case string s:
                {
                    var t = s.Trim();
                    if (t.Length == 0) return 0;
                    if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return parsed;
                    if (t == "Infinity" || t == "+Infinity") return double.PositiveInfinity;
                    if (t == "-Infinity") return double.NegativeInfinity;
                    return double.NaN;
                }
                case List<object> a:
                    if (a.Count == 0) return 0;
                    return a.Count == 1 ? JsNumber(a[0]) : double.NaN;
                default: return double.NaN;
            }
        }

        static bool IsFinite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        static bool IsHex6(string s)
        {
            if (s == null || s.Length != 7 || s[0] != '#') return false;
            for (int i = 1; i < 7; i++)
            {
                char ch = s[i];
                bool ok = (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f') || (ch >= 'A' && ch <= 'F');
                if (!ok) return false;
            }
            return true;
        }

        static string KeyOf(object v)
        {
            if (v is string s) return s;
            if (v is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            return null;
        }

        static BoardSource SourceOf(string key, Dictionary<string, BoardSource> sources)
        {
            if (key == null) return null;
            var table = sources ?? SOURCES;
            return table.TryGetValue(key, out var s) ? s : null;
        }

        /// <summary>校验 tiles.json 里的一条面 → 干净记录（非法返回 null）。</summary>
        public static BoardSurface CleanSurface(object v, Dictionary<string, BoardSource> sources = null)
        {
            if (v is BoardSurface bs)
            {
                var raw = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["src"] = bs.src,
                    ["rect"] = new List<object> { bs.rect[0], bs.rect[1], bs.rect[2], bs.rect[3] },
                };
                if (bs.hasRot) raw["rot"] = (double)bs.rot;
                if (bs.hasFlipX) raw["flipX"] = bs.flipX;
                if (bs.hasTint) raw["tint"] = bs.tint;
                v = raw;
            }
            if (!IsObj(v)) return null;
            var o = (Dictionary<string, object>)v;
            var srcKey = KeyOf(Get(o, "src"));
            var src = SourceOf(srcKey, sources);
            if (src == null) return null;
            if (!(Get(o, "rect") is List<object> rect) || rect.Count != 4) return null;
            double x = JsNumber(rect[0]), y = JsNumber(rect[1]), w = JsNumber(rect[2]), h = JsNumber(rect[3]);
            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(w) || !IsFinite(h)) return null;
            if (w < 4 || h < 4 || x < 0 || y < 0 || x + w > src.w || y + h > src.h) return null;
            var rotV = Get(o, "rot");
            bool rotOk = rotV is double rd && (rd == 0 || rd == 90 || rd == 180 || rd == 270);
            var outp = new BoardSurface
            {
                src = srcKey, rect = new[] { x, y, w, h }, rot = rotOk ? (int)(double)rotV : 0,
                flipX = Truthy(Get(o, "flipX")), hasRot = true, hasFlipX = true,
            };
            var tint = Get(o, "tint");
            if (tint is string ts && IsHex6(ts)) { outp.tint = ts; outp.hasTint = true; }
            return outp;
        }

        /// <summary>默认面表 + tiles.json `board3d` 覆盖（非法条目忽略）。</summary>
        public static Dictionary<string, BoardSurface> ResolveUvTable(object tiles)
        {
            var outp = new Dictionary<string, BoardSurface>(StringComparer.Ordinal);
            foreach (var kv in SURFACES) outp[kv.Key] = CleanSurface(kv.Value);
            var extra = IsObj(tiles) ? Get((Dictionary<string, object>)tiles, "board3d") : null;
            if (IsObj(extra))
                foreach (var kv in (Dictionary<string, object>)extra)
                {
                    var c = CleanSurface(kv.Value);
                    if (c != null) outp[kv.Key] = c;
                }
            return outp;
        }

        /// <summary>
        /// 一个面在四角 [BL, BR, TR, TL] 上的 UV（8 个数）。`sub` = [u0,v0,u1,v1]（矩形分数，v 向下）先裁切。
        /// </summary>
        public static double[] SurfaceUV(BoardSurface surface, double[] sub = null, double inset = 2)
        {
            BoardSource src = surface.src != null && SOURCES.TryGetValue(surface.src, out var s) ? s : SOURCES["D"];
            double x = surface.rect[0], y = surface.rect[1], w = surface.rect[2], h = surface.rect[3];
            if (sub != null && sub.Length == 4)
            {
                x += w * sub[0]; y += h * sub[1];
                w = w * (sub[2] - sub[0]); h = h * (sub[3] - sub[1]);
            }
            double ix = Math.Min(inset, w / 4), iy = Math.Min(inset, h / 4);
            double u0 = (x + ix) / src.w, u1 = (x + w - ix) / src.w;
            double vTop = 1 - (y + iy) / src.h, vBot = 1 - (y + h - iy) / src.h;
            var c = new[] { new[] { u0, vBot }, new[] { u1, vBot }, new[] { u1, vTop }, new[] { u0, vTop } };
            if (surface.flipX) c = new[] { c[1], c[0], c[3], c[2] };
            int turns = (surface.rot / 90) & 3;
            for (int t = 0; t < turns; t++) c = new[] { c[1], c[2], c[3], c[0] };
            return new[]
            {
                c[0][0], c[0][1], c[1][0], c[1][1], c[2][0], c[2][1], c[3][0], c[3][1],
            };
        }

        /// <summary>侧面面板的分数子矩形（保持 `width` × `height` 格的脸不被拉伸）。</summary>
        public static double[] SideRect(BoardSurface surface, double width, double height)
        {
            double w = surface.rect[2], h = surface.rect[3];
            double faceAspect = Math.Max(1e-3, height / Math.Max(1e-3, width));
            double texAspect = h / w;
            if (faceAspect >= texAspect) return new[] { 0.0, 0.0, 1.0, 1.0 };
            double frac = faceAspect / texAspect;
            return new[] { 0.0, 0.0, 1.0, frac };
        }

        /// <summary>'#rrggbb' → [r,g,b]（0..1）；非法 → 白色。</summary>
        public static double[] TintRgb(object hex)
        {
            if (!(hex is string s) || !IsHex6(s)) return new[] { 1.0, 1.0, 1.0 };
            int n = int.Parse(s.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new[] { ((n >> 16) & 255) / 255.0, ((n >> 8) & 255) / 255.0, (n & 255) / 255.0 };
        }
    }
}
