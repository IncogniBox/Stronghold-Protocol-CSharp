// Stronghold.Sim.Parity / VfxBoardThemesParity.cs
//
// public/js/render/board3d/themes.js 的纯数据对拍（BOARD_THEMES / BOARD_THEME_IDS / boardTheme）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxBoardThemes(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var ids = FromJson(c.GetProperty("spec").GetProperty("ids")) as List<object>;
            var themes = ids.Select(id => (object)VfxBoardThemes.BoardTheme(id)).ToList();
            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["DEFAULT_BOARD_THEME"] = VfxBoardThemes.DEFAULT_BOARD_THEME,
                ["BOARD_THEME_IDS"] = VfxBoardThemes.BOARD_THEME_IDS.Cast<object>().ToList(),
                ["BOARD_THEMES"] = VfxBoardThemes.BOARD_THEMES.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["themes"] = themes,
            };
            CheckStr("vxboardthemes", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx board themes pure: " + n + " 项");
        return n;
    }
}
