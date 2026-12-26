// Stronghold.Sim / TitleHexagon.cs
//
// 逐行移植自原工程 public/js/ui/titleHexagon.js（称号六边形：扇区顺序与按计数缩放的 polygon 裁切）。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class TitleHexagon
    {
        /// <summary>官方统计模板的扇区顺序与旋转。</summary>
        public static readonly List<object> TITLE_HEX_SECTORS = new List<object>
        {
            new List<object> { "comment_4", 180.0 },
            new List<object> { "comment_5", 240.0 },
            new List<object> { "comment_6", 300.0 },
            new List<object> { "comment_1", 0.0 },
            new List<object> { "comment_2", 60.0 },
            new List<object> { "comment_3", 120.0 },
        };

        static double NumStrict(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is string s && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var r)) return r;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            return double.NaN;
        }

        /// <summary>扇区裁切（计数 0 没有可填区域 → null）。</summary>
        public static string TitleSectorClip(object count)
        {
            double c = NumStrict(count);
            double scale = Math.Min(1.0, Math.Max(0.0, c) / 20.0);
            if (!(scale > 0)) return null;
            var xs = new[]
            {
                new[] { 47.0, 0.0 },
                new[] { 47.0 * (1 - scale), 93.0 * scale },
                new[] { 47.0 - 43.0 * scale, 100.0 * scale },
                new[] { 53.0 + 43.0 * scale, 100.0 * scale },
                new[] { 53.0 + 47.0 * scale, 93.0 * scale },
                new[] { 53.0, 0.0 },
            };
            var parts = new List<string>();
            foreach (var p in xs)
                parts.Add(GameLogicShared.JsNum(p[0]) + "% " + GameLogicShared.JsNum(p[1]) + "%");
            return "polygon(" + string.Join(",", parts) + ")";
        }
    }
}
