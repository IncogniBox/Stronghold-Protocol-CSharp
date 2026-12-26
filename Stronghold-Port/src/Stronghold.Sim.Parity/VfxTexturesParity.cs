// Stronghold.Sim.Parity / VfxTexturesParity.cs
//
// public/js/render/textures.js 的纯数据对拍（图集单元/材质顺序/状态键/元素环/HUD 圆盘/环帧索引/标签样式）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareVfxTextures(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var fracs = new List<object>();
            foreach (var el in spec.GetProperty("fracs").EnumerateArray()) fracs.Add(el.GetDouble());
            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["CELL"] = (double)VfxTextures.CELL,
                ["GUTTER"] = (double)VfxTextures.GUTTER,
                ["materials"] = VfxTextures.MATERIALS.Select(x => (object)x).ToList(),
                ["statusKeys"] = VfxTextures.STATUS_KEYS.Select(x => (object)x).ToList(),
                ["RING_STEPS"] = (double)VfxTextures.RING_STEPS,
                ["elementRing"] = VfxTextures.ELEMENT_RING,
                ["HUD_DISC"] = VfxTextures.HUD_DISC,
                ["downLabelStyle"] = VfxTextures.DOWN_LABEL_STYLE,
                ["ring"] = fracs.Select(x => (object)(double)VfxTextures.RingArcIndex((double)x)).ToList(),
            };
            CheckStr("vxtextures", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx textures pure: " + n + " 项");
        return n;
    }
}
